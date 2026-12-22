using Polhem.Core;
using Polhem.Core.Data;
using Polhem.Core.Security;
using Polhem.Core.Serialization;
using Polhem.Db;
using Polhem.Definition;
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

            string xml = XmlCodec.Serialize(sessionUser);
            string sql = "INSERT INTO st_session \n" +
                                 "(access_token, session_user_xml, sys_insert_time, sys_invalid_time) \n" +
                                 "VALUES (" + CommandTextVariable.Parameters + ")";
            var command = new DbCommandSpec(DbCommandKind.NonQuery, sql,
                AccessTokenHasher.ComputeStorageKey(sessionUser.AccessToken), xml, DateTime.UtcNow, sessionUser.EndTime);
            var dbAccess = CreateDbAccess();
            dbAccess.Execute(command);
        }

        /// <inheritdoc/>
        public void UpdateSession(SessionUser sessionUser)
        {
            ArgumentNullException.ThrowIfNull(sessionUser);
            CreateDbAccess().Execute(BuildUpdate(sessionUser));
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
            string sql = "UPDATE st_session \n" +
                                 "SET session_user_xml={1}, sys_invalid_time={2} \n" +
                                 "WHERE access_token={0}";
            return new DbCommandSpec(DbCommandKind.NonQuery, sql,
                AccessTokenHasher.ComputeStorageKey(sessionUser.AccessToken), xml, sessionUser.EndTime);
        }

        /// <inheritdoc/>
        public void DeleteSession(Guid accessToken)
        {
            string sql = "DELETE FROM st_session \n" +
                                 "WHERE access_token={0}";
            var command = new DbCommandSpec(DbCommandKind.NonQuery, sql, AccessTokenHasher.ComputeStorageKey(accessToken));
            var dbAccess = CreateDbAccess();
            dbAccess.Execute(command);
        }

        /// <inheritdoc/>
        public int DeleteExpiredSessions()
        {
            string sql = "DELETE FROM st_session \n" +
                                 "WHERE sys_invalid_time <= {0}";
            var command = new DbCommandSpec(DbCommandKind.NonQuery, sql, DateTime.UtcNow);
            var dbAccess = CreateDbAccess();
            var result = dbAccess.Execute(command);
            return result.RowsAffected;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// The seed is one XML column and the table has no operator column, so the rows are found by the element the
        /// serializer writes for <see cref="SessionUser.OperatorRowId"/>. A row id is a GUID in its "D" format, which
        /// holds no <c>LIKE</c> wildcard, and it is passed as a parameter.
        /// <para>
        /// The stamp is a digest in hexadecimal, so it holds no wildcard either.
        /// </para>
        /// <para>
        /// WARNING: renaming <see cref="SessionUser.OperatorRowId"/> or <see cref="SessionUser.OperatorStamp"/>, or changing how the serializer writes a GUID breaks
        /// this match, and the ended sessions of an operator would then stay in the table until they expire.
        /// <c>SessionRepositoryOperatorTests</c> covers the round trip.
        /// </para>
        /// </remarks>
        public int DeleteOperatorSessions(Guid operatorRowId, string endedStamp)
        {
            if (operatorRowId == Guid.Empty) { return 0; }
            string owner = ElementPattern(nameof(SessionUser.OperatorRowId), operatorRowId.ToString("D"));
            const string sql = "DELETE FROM st_session \n" +
                               "WHERE session_user_xml LIKE {0}";
            var command = StringUtilities.IsEmpty(endedStamp)
                ? new DbCommandSpec(DbCommandKind.NonQuery, sql, owner)
                : new DbCommandSpec(DbCommandKind.NonQuery, sql + " AND session_user_xml LIKE {1}", owner,
                    ElementPattern(nameof(SessionUser.OperatorStamp), endedStamp));
            return CreateDbAccess().Execute(command).RowsAffected;
        }

        private static string ElementPattern(string element, string value) => $"%<{element}>{value}</{element}>%";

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
