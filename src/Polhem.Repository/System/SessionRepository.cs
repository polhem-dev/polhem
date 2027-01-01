using System.Data;
using System.Data.Common;
using Polhem.Core;
using Polhem.Core.Data;
using Polhem.Core.Security;
using Polhem.Core.Serialization;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Repository.Abstractions.System;
using Polhem.Definition.Identity;

namespace Polhem.Repository.System
{
    /// <summary>
    /// Data access object for the session seed stored in <c>st_session</c>, using
    /// <see cref="SessionUser"/> as the data model.
    /// </summary>
    /// <remarks>
    /// Writes are driven by the session lifecycle in <c>SystemBusinessObject</c>: sign-in inserts
    /// the seed, and sign-out deletes it.
    /// <para>
    /// IMPORTANT: the token itself is never stored. The <c>access_token</c> column holds
    /// <see cref="AccessTokenHasher.ComputeStorageKey"/> of it, every statement here hashes the token
    /// the caller presents before using it, and <see cref="SessionUser.AccessToken"/> is left out of
    /// <c>session_user_xml</c>. Read access to <c>st_session</c> therefore yields no usable bearer token.
    /// <c>SessionRepositoryTests</c> checks the stored row on every provider.
    /// </para>
    /// <para>
    /// Ending a session deletes its row and announces it on <see cref="IRepositoryContext.CacheNotify"/> in the same
    /// transaction, so a server either sees both or neither. With no channel in the context the row is still deleted, and
    /// another server follows once its cached session lapses.
    /// </para>
    /// </remarks>
    internal sealed class SessionRepository : RepositoryBase, ISessionRepository
    {
        /// <summary>
        /// Initializes a new <see cref="SessionRepository"/>.
        /// </summary>
        /// <param name="ctx">The shared repository context.</param>
        /// <param name="accessToken">The current request's access token.</param>
        /// <param name="progId">Unused on the framework axis; accepted for signature uniformity.</param>
        public SessionRepository(IRepositoryContext ctx, Guid accessToken, string progId)
            : base(ctx, accessToken, progId, DbScope.Common)
        {
        }

        /// <inheritdoc/>
        public void InsertSession(SessionUser sessionUser)
        {
            ArgumentNullException.ThrowIfNull(sessionUser);

            var (userRowId, companyId) = AccountOf(sessionUser);
            string xml = XmlCodec.Serialize(sessionUser);
            string sql = "INSERT INTO st_session \n" +
                                 "(access_token, user_rowid, company_id, session_user_xml, sys_insert_time, sys_invalid_time) \n" +
                                 "VALUES (" + CommandTextVariable.Parameters + ")";
            var command = new DbCommandSpec(DbCommandKind.NonQuery, sql,
                AccessTokenHasher.ComputeStorageKey(sessionUser.AccessToken), userRowId, companyId, xml,
                DateTime.UtcNow, sessionUser.EndTime);
            var dbAccess = CreateDbAccess();
            dbAccess.Execute(command);
        }

        /// <inheritdoc/>
        public void UpdateSession(SessionUser sessionUser)
        {
            ArgumentNullException.ThrowIfNull(sessionUser);
            CreateDbAccess().Execute(BuildUpdate(sessionUser));
        }

        /// <inheritdoc/>
        public bool TryUpdateSession(SessionUser sessionUser, string expectedStamp, string expectedReplacedStamp)
        {
            ArgumentNullException.ThrowIfNull(sessionUser);
            using var connection = Context.ConnectionManager.CreateConnection(DatabaseId);
            connection.Open();
            var dbAccess = new DbAccess(connection, DatabaseType);
            using DbTransaction transaction = connection.BeginTransaction();

            var stored = LockAndReadSeed(dbAccess, AccessTokenHasher.ComputeStorageKey(sessionUser.AccessToken), transaction);
            if (stored is null
                || !string.Equals(stored.AccountStamp, expectedStamp, StringComparison.Ordinal)
                || !string.Equals(stored.ReplacedAccountStamp, expectedReplacedStamp, StringComparison.Ordinal))
            {
                return false;
            }
            dbAccess.Execute(BuildUpdate(sessionUser), transaction);
            transaction.Commit();
            return true;
        }

        /// <summary>
        /// Builds the statement that rewrites a session's seed, for a caller that runs it in its own transaction.
        /// </summary>
        /// <param name="sessionUser">The seed to store. The statement affects no row when the session has none.</param>
        internal static DbCommandSpec BuildUpdate(SessionUser sessionUser)
        {
            // The whole seed is rewritten rather than one column patched: the caller holds the
            // current session and the seed lives inside a single XML column, so a read-modify-write
            // would cost an extra round trip to reach the same state.
            string xml = XmlCodec.Serialize(sessionUser);
            var (userRowId, companyId) = AccountOf(sessionUser);
            string sql = "UPDATE st_session \n" +
                                 "SET session_user_xml={1}, sys_invalid_time={2}, user_rowid={3}, company_id={4} \n" +
                                 "WHERE access_token={0}";
            return new DbCommandSpec(DbCommandKind.NonQuery, sql,
                AccessTokenHasher.ComputeStorageKey(sessionUser.AccessToken), xml, sessionUser.EndTime, userRowId, companyId);
        }

        /// <summary>
        /// Gets the account and the company a session is stored under, which is what the sessions of an account are
        /// found by.
        /// </summary>
        /// <remarks>
        /// An operator's session belongs to no company, so the placeholder that no company id can equal stands in.
        /// </remarks>
        private static (Guid UserRowId, string CompanyId) AccountOf(SessionUser sessionUser)
            => sessionUser.OperatorRowId != Guid.Empty
                ? (sessionUser.OperatorRowId, OperatorInfo.CompanyPlaceholder)
                : (sessionUser.UserRowId, CompanyInfo.NormalizeId(sessionUser.CompanyId ?? string.Empty));

        /// <inheritdoc/>
        public void DeleteSession(Guid accessToken)
        {
            using var connection = Context.ConnectionManager.CreateConnection(DatabaseId);
            connection.Open();
            EndSession(connection, AccessTokenHasher.ComputeStorageKey(accessToken), null);
        }

        /// <inheritdoc/>
        /// <remarks>
        /// Also deletes the announcements of ended sessions older than <see cref="NotifyRetention"/>. Each ended session
        /// leaves a row of its own in <c>st_cache_notify</c>, which nothing else reclaims.
        /// </remarks>
        public int DeleteExpiredSessions()
        {
            var now = DateTime.UtcNow;
            string sql = "DELETE FROM st_session \n" +
                                 "WHERE sys_invalid_time <= {0}";
            var dbAccess = CreateDbAccess();
            int deleted = dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, now)).RowsAffected;

            if (Context.CacheNotify != null)
            {
                const string notifySql = "DELETE FROM st_cache_notify \n" +
                                         "WHERE cache_key LIKE {0} AND sys_update_time < {1}";
                dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, notifySql, NotifyKeyPrefix + "%", now - NotifyRetention));
            }
            return deleted;
        }

        /// <inheritdoc/>
        public int DeleteUserSessions(Guid userRowId, Action<Guid> ended)
        {
            ArgumentNullException.ThrowIfNull(ended);
            if (userRowId == Guid.Empty) { return 0; }
            // Oracle reads a stored empty string back as `NULL`, which no comparison matches.
            return EndSessions("user_rowid = {0} AND (company_id <> {1} OR company_id IS NULL)",
                [userRowId, OperatorInfo.CompanyPlaceholder], null, ended);
        }

        /// <inheritdoc/>
        public int DeleteUserSessions(Guid userRowId, string companyId, Action<Guid> ended)
        {
            ArgumentNullException.ThrowIfNull(ended);
            // Refused rather than answered with nothing: a blank company must not read as "every company".
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
            if (userRowId == Guid.Empty) { return 0; }
            return EndSessions("user_rowid = {0} AND company_id = {1}", [userRowId, CompanyInfo.NormalizeId(companyId)], null, ended);
        }

        /// <inheritdoc/>
        public int DeleteOutdatedUserSessions(Guid userRowId, string companyId, Func<string> currentStamp, Action<Guid> ended)
        {
            ArgumentNullException.ThrowIfNull(ended);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
            ArgumentNullException.ThrowIfNull(currentStamp);
            if (userRowId == Guid.Empty) { return 0; }
            // A seed that cannot be read is ended as well: no session can be rebuilt from it.
            return EndSessions("user_rowid = {0} AND company_id = {1}", [userRowId, CompanyInfo.NormalizeId(companyId)],
                seed => seed?.MatchesAccountStamp(currentStamp()) != true, ended);
        }

        /// <inheritdoc/>
        public int DeleteCompanySessions(string companyId, Action<Guid> ended)
        {
            ArgumentNullException.ThrowIfNull(ended);
            string normalized = CompanyInfo.NormalizeId(companyId);
            // Refused, not answered with nothing: a blank or a placeholder would name the sessions of no company.
            if (!CompanyInfo.IsValidId(normalized))
                throw new ArgumentException("A company id is required.", nameof(companyId));
            return EndSessions("company_id = {0}", [normalized], null, ended);
        }

        /// <inheritdoc/>
        public int DeleteGrantedSessions(string companyId, string ownerCompanyId, Action<Guid> ended)
        {
            ArgumentNullException.ThrowIfNull(ended);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
            ArgumentException.ThrowIfNullOrWhiteSpace(ownerCompanyId);
            // A seed that cannot be read is ended as well: no session can be rebuilt from it.
            return EndSessions("company_id = {0}", [CompanyInfo.NormalizeId(companyId)],
                seed => seed is null || string.Equals(seed.OwnerCompanyId, ownerCompanyId, StringComparison.OrdinalIgnoreCase), ended);
        }

        /// <inheritdoc/>
        public int DeleteOperatorSessions(Guid operatorRowId, string endedStamp, Action<Guid> ended)
        {
            ArgumentNullException.ThrowIfNull(ended);
            if (operatorRowId == Guid.Empty) { return 0; }
            return EndSessions("user_rowid = {0} AND company_id = {1}", [operatorRowId, OperatorInfo.CompanyPlaceholder],
                StringUtilities.IsEmpty(endedStamp)
                    ? null
                    : seed => string.Equals(seed?.OperatorStamp, endedStamp, StringComparison.Ordinal),
                ended);
        }

        /// <inheritdoc/>
        public int DeleteOtherOperatorSessions(Guid operatorRowId, Guid keptToken, Action<Guid> ended)
        {
            ArgumentNullException.ThrowIfNull(ended);
            if (operatorRowId == Guid.Empty) { return 0; }
            return EndSessions("user_rowid = {0} AND company_id = {1} AND access_token <> {2}",
                [operatorRowId, OperatorInfo.CompanyPlaceholder, AccessTokenHasher.ComputeStorageKey(keptToken)], null, ended);
        }

        /// <summary>
        /// Deletes and announces the matching sessions, each in a transaction of its own.
        /// </summary>
        /// <param name="condition">The condition on the account columns; a constant of this class, never input.</param>
        /// <param name="values">The values of the condition's placeholders.</param>
        /// <param name="isEnded">
        /// Decides from the seed whether a session is deleted, or <c>null</c> for any session. The seed is <c>null</c> when
        /// it cannot be read.
        /// </param>
        /// <param name="ended">Called with the storage key of each session once its transaction has committed.</param>
        /// <returns>The number of sessions deleted.</returns>
        /// <remarks>
        /// IMPORTANT: not one transaction for all of them. An announcement is stamped before its commit, and a server
        /// reads back only a few seconds (<c>CacheNotifyOptions.MarginSeconds</c>) behind the newest stamp it has seen.
        /// The transaction of an account with many sessions could outlast that, and the other servers would never read
        /// its announcements. A failure half way leaves the remaining sessions as they were, which is why each ended one is
        /// reported at once and not in the result: the row of a session is gone, so no later call could report it.
        /// </remarks>
        private int EndSessions(string condition, object[] values, Func<SessionUser?, bool>? isEnded, Action<Guid> ended)
        {
            using var connection = Context.ConnectionManager.CreateConnection(DatabaseId);
            connection.Open();
            var rows = new DbAccess(connection, DatabaseType).Execute(new DbCommandSpec(DbCommandKind.DataTable,
                "SELECT access_token FROM st_session WHERE " + condition, values)).Table!.Rows;

            int count = 0;
            foreach (var storageKey in rows.Cast<DataRow>().Select(row => ValueUtilities.CGuid(row["access_token"])))
            {
                if (!EndSession(connection, storageKey, isEnded)) { continue; }
                count++;
                ended(storageKey);
            }
            return count;
        }

        /// <summary>
        /// Deletes one session and announces it, in one transaction.
        /// </summary>
        /// <param name="connection">The open connection.</param>
        /// <param name="storageKey">The session's storage key.</param>
        /// <param name="isEnded">Decides from the seed whether the session is deleted; <c>null</c> for any session.</param>
        /// <returns><c>true</c> when the session was deleted; <c>false</c> when it is gone or <paramref name="isEnded"/> keeps it.</returns>
        private bool EndSession(DbConnection connection, Guid storageKey, Func<SessionUser?, bool>? isEnded)
        {
            var dbType = DatabaseType;
            var dbAccess = new DbAccess(connection, dbType);
            using DbTransaction transaction = connection.BeginTransaction();

            if (isEnded != null && !isEnded(LockAndReadSeed(dbAccess, storageKey, transaction))) { return false; }
            int deleted = dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                "DELETE FROM st_session WHERE access_token = {0}", storageKey), transaction).RowsAffected;
            // Announced only when a row went, so ending a session twice announces it once.
            if (deleted == 0) { return false; }

            Context.CacheNotify?.Touch(NotifyKey(storageKey), transaction, dbType);
            transaction.Commit();
            return true;
        }

        private static SessionUser? LockAndReadSeed(DbAccess dbAccess, Guid storageKey, DbTransaction transaction)
        {
            // IMPORTANT: assigning a column to itself locks the row on every provider before it is read. Whoever changes
            // the password through this session rewrites its stamp, and a stamp read without the lock could be the old one
            // while the delete already hits the session that goes on.
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                "UPDATE st_session SET sys_invalid_time = sys_invalid_time WHERE access_token = {0}", storageKey), transaction);
            string xml = ValueUtilities.CStr(dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar,
                "SELECT session_user_xml FROM st_session WHERE access_token = {0}", storageKey), transaction).Scalar ?? string.Empty);
            if (StringUtilities.IsEmpty(xml)) { return null; }
            try
            {
                return XmlCodec.Deserialize<SessionUser>(xml);
            }
            catch (InvalidOperationException)
            {
                // `XmlSerializer` reports XML it cannot read this way. No session can be rebuilt from such a seed, and it
                // must not keep the others from being ended; the cleanup deletes it when it expires.
                return null;
            }
        }

        private const string NotifyKeyPrefix = nameof(SessionInfo) + ":";

        /// <summary>
        /// How long the announcement of an ended session is kept.
        /// </summary>
        /// <remarks>
        /// Longer than the longest session the framework issues (<c>CreateSession</c> allows 24 hours), so by the time
        /// the row goes, a server that never read it refuses the session because it has expired.
        /// </remarks>
        internal static readonly TimeSpan NotifyRetention = TimeSpan.FromDays(2);

        /// <summary>
        /// Builds the cache-notify key that announces the end of a session.
        /// </summary>
        /// <param name="storageKey">The session's storage key (<see cref="AccessTokenHasher.ComputeStorageKey"/>).</param>
        /// <remarks>
        /// IMPORTANT: it carries the storage key, never the token, which must not be written to a table.
        /// <para>
        /// WARNING: it must match the key <c>SessionInfoCache</c> gives its entries. One that does not match leaves an
        /// ended session alive on the other servers; <c>SessionEndPropagationTests</c> covers the pair.
        /// </para>
        /// </remarks>
        internal static string NotifyKey(Guid storageKey) => NotifyKeyPrefix + storageKey.ToString("N");

        private DatabaseType DatabaseType => Context.ConnectionManager.GetConnectionInfo(DatabaseId).DatabaseType;

        /// <inheritdoc/>
        /// <remarks>
        /// A pure read: expired rows are filtered by the query rather than deleted on the way past.
        /// This runs on the request path, potentially on several nodes at once, and a read that
        /// writes turns every session lookup into a statement that can contend or fail outright on
        /// a read-only replica. Reclaiming those rows belongs to the cleanup schedule; correctness
        /// does not depend on it, since an expired row can no longer be read back through here and
        /// `AccessTokenValidator` checks the expiry again regardless.
        ///
        /// `sys_invalid_time` is a naive column holding UTC (ADR-032 D1), matching the
        /// `DateTime.UtcNow`-based value the write path stores.
        /// </remarks>
        public SessionUser? GetSession(Guid accessToken)
        {
            string sql = "SELECT session_user_xml \n" +
                                 "FROM st_session \n" +
                                 "WHERE access_token={0} AND sys_invalid_time > {1}";
            var command = new DbCommandSpec(DbCommandKind.DataTable, sql, AccessTokenHasher.ComputeStorageKey(accessToken), DateTime.UtcNow);
            var dbAccess = CreateDbAccess();
            var result = dbAccess.Execute(command);
            var table = result.Table!;
            if (table.IsEmpty()) { return null; }

            string xml = ValueUtilities.CStr(table.Rows[0]["session_user_xml"]);
            var seed = XmlCodec.Deserialize<SessionUser>(xml);
            // The token is not part of the stored XML, so the seed gets it back from the request: the
            // row was found by this token's storage key, which is what makes the pairing sound.
            if (seed != null) { seed.AccessToken = accessToken; }
            return seed;
        }
    }
}
