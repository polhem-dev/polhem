using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Polhem.Core;
using Polhem.Core.Security;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Repository.System
{
    /// <summary>
    /// Reads and writes the deployment operator accounts in the common database's <c>st_operator</c>.
    /// </summary>
    internal sealed class OperatorRepository : RepositoryBase, IOperatorRepository
    {
        private const string TableName = "st_operator";
        private const string EnabledColumn = "enabled";

        /// <summary>
        /// Initializes a new <see cref="OperatorRepository"/>.
        /// </summary>
        /// <param name="ctx">
        /// The shared repository context. Its <see cref="IRepositoryContext.CacheNotify"/> is the channel the writes
        /// announce a change on; <c>null</c> means other processes see it once their cached account lapses.
        /// </param>
        /// <param name="accessToken">The current request's access token.</param>
        /// <param name="progId">Unused on the framework axis; accepted for signature uniformity.</param>
        public OperatorRepository(IRepositoryContext ctx, Guid accessToken, string progId)
            : base(ctx, accessToken, progId, DbScope.Common)
        {
        }

        /// <inheritdoc/>
        public OperatorRow? FindById(string operatorId)
        {
            if (StringUtilities.IsEmpty(operatorId)) { return null; }
            return FindOne(SysFields.Id, operatorId);
        }

        /// <inheritdoc/>
        public OperatorRow? FindByRowId(Guid rowId)
        {
            if (rowId == Guid.Empty) { return null; }
            return FindOne(SysFields.RowId, rowId);
        }

        /// <inheritdoc/>
        public bool VerifyPassword(Guid rowId, string password, out string sessionStamp)
        {
            password ??= string.Empty;
            sessionStamp = string.Empty;

            string? hash = ReadPasswordHash(rowId);

            // A blank stored hash is an account with no password set, not one that accepts any password. Whitespace
            // counts as blank: Oracle cannot store '' in a NOT NULL column, so a single space is how such a row reads.
            if (string.IsNullOrWhiteSpace(hash))
            {
                PasswordHasher.VerifyPassword(password, s_timingDecoyHash.Value);
                return false;
            }

            if (!PasswordHasher.VerifyPassword(password, hash)) { return false; }

            if (PasswordHasher.NeedsRehash(hash))
            {
                string upgraded = PasswordHasher.HashPassword(password);
                if (!UpgradePasswordHash(rowId, hash, upgraded))
                {
                    // Another sign-in upgraded the hash first, or the password was changed: go by what is stored now.
                    upgraded = ReadPasswordHash(rowId) ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(upgraded) || !PasswordHasher.VerifyPassword(password, upgraded)) { return false; }
                }
                hash = upgraded;
            }
            sessionStamp = DeriveStamp(hash);
            return true;
        }

        private string? ReadPasswordHash(Guid rowId)
        {
            if (rowId == Guid.Empty) { return null; }

            var dbType = DatabaseType;
            string sql = $"SELECT {dbType.QuoteIdentifier(ProtectedFields.Password)} FROM {dbType.QuoteIdentifier(TableName)} " +
                         $"WHERE {dbType.QuoteIdentifier(SysFields.RowId)} = {{0}}";
            var scalar = CreateDbAccess().Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, rowId)).Scalar;
            return scalar is null or DBNull ? null : ValueUtilities.CStr(scalar);
        }

        /// <inheritdoc/>
        public UserLocale GetLocale(Guid rowId)
        {
            if (rowId == Guid.Empty) { return UserLocale.Empty; }

            var dbType = DatabaseType;
            string sql = $"SELECT {dbType.QuoteIdentifier("time_zone")}, {dbType.QuoteIdentifier("culture")} " +
                         $"FROM {dbType.QuoteIdentifier(TableName)} WHERE {dbType.QuoteIdentifier(SysFields.RowId)} = {{0}}";
            var table = CreateDbAccess().Execute(new DbCommandSpec(DbCommandKind.DataTable, sql, rowId)).Table;
            if (table == null || table.Rows.Count == 0) { return UserLocale.Empty; }

            // Null is also how Oracle reads back a stored empty string; both mean no preference.
            var row = table.Rows[0];
            return new UserLocale(ReadText(row[0]), ReadText(row[1]));

            static string ReadText(object? value)
                => value is null or DBNull ? string.Empty : ValueUtilities.CStr(value).Trim();
        }

        /// <inheritdoc/>
        public Guid Insert(string operatorId, string operatorName, string passwordHash)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operatorId);
            ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
            if (FindById(operatorId) is not null) { return Guid.Empty; }

            var dbType = DatabaseType;
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            string sql = $"INSERT INTO {Q(TableName)} \n" +
                         $"({Q(SysFields.RowId)}, {Q(SysFields.Id)}, {Q(SysFields.Name)}, {Q(ProtectedFields.Password)}, " +
                         $"{Q("email")}, {Q("culture")}, {Q("time_zone")}, {Q(EnabledColumn)}, {Q("sys_insert_time")})\n" +
                         " VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7}, {8})";
            var rowId = Guid.NewGuid();
            var command = new DbCommandSpec(DbCommandKind.NonQuery, sql, rowId, operatorId, operatorName ?? string.Empty,
                passwordHash, string.Empty, string.Empty, string.Empty, true, DateTime.UtcNow);
            CreateDbAccess().Execute(command);
            return rowId;
        }

        /// <inheritdoc/>
        public Guid Disable(string operatorId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operatorId);
            var dbType = DatabaseType;
            string sql = $"UPDATE {dbType.QuoteIdentifier(TableName)} SET {dbType.QuoteIdentifier(EnabledColumn)} = {{0}} " +
                         $"WHERE {dbType.QuoteIdentifier(SysFields.Id)} = {{1}}";
            return UpdateAndAnnounce(operatorId, new DbCommandSpec(DbCommandKind.NonQuery, sql, false, operatorId));
        }

        /// <inheritdoc/>
        public Guid ResetPassword(string operatorId, string passwordHash)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operatorId);
            ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
            var dbType = DatabaseType;
            string sql = $"UPDATE {dbType.QuoteIdentifier(TableName)} SET {dbType.QuoteIdentifier(ProtectedFields.Password)} = {{0}}, " +
                         $"{dbType.QuoteIdentifier(EnabledColumn)} = {{1}} WHERE {dbType.QuoteIdentifier(SysFields.Id)} = {{2}}";
            return UpdateAndAnnounce(operatorId, new DbCommandSpec(DbCommandKind.NonQuery, sql, passwordHash, true, operatorId));
        }

        /// <inheritdoc/>
        public string ChangePassword(SessionUser currentSession, string verifiedStamp, string passwordHash)
        {
            ArgumentNullException.ThrowIfNull(currentSession);
            ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
            var rowId = currentSession.OperatorRowId;
            if (rowId == Guid.Empty || StringUtilities.IsEmpty(verifiedStamp)) { return string.Empty; }

            var dbType = DatabaseType;
            string password = dbType.QuoteIdentifier(ProtectedFields.Password);
            string rowIdColumn = dbType.QuoteIdentifier(SysFields.RowId);
            string select = $"SELECT {password} FROM {dbType.QuoteIdentifier(TableName)} WHERE {rowIdColumn} = {{0}}";
            string update = $"UPDATE {dbType.QuoteIdentifier(TableName)} SET {password} = {{0}} " +
                            $"WHERE {rowIdColumn} = {{1}} AND {dbType.QuoteIdentifier(EnabledColumn)} = {{2}} AND {password} = {{3}}";

            using var connection = Context.ConnectionManager.CreateConnection(DatabaseId);
            connection.Open();
            using DbTransaction transaction = connection.BeginTransaction();
            var dbAccess = new DbAccess(connection, dbType);

            // Matching the stored hash in the update as well closes the gap between the two statements.
            var scalar = dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar, select, rowId), transaction).Scalar;
            string stored = scalar is null or DBNull ? string.Empty : ValueUtilities.CStr(scalar);
            if (!string.Equals(DeriveStamp(stored), verifiedStamp, StringComparison.Ordinal)
                || dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, update, passwordHash, rowId, true, stored),
                    transaction).RowsAffected == 0)
            {
                transaction.Rollback();
                return string.Empty;
            }

            string newStamp = DeriveStamp(passwordHash);
            currentSession.OperatorStamp = newStamp;
            if (dbAccess.Execute(SessionRepository.BuildUpdate(currentSession), transaction).RowsAffected == 0)
            {
                transaction.Rollback();
                return string.Empty;
            }

            Context.CacheNotify?.Touch(NotifyKey(rowId), transaction, dbType);
            transaction.Commit();
            return newStamp;
        }

        /// <summary>
        /// Builds the cache-notify key of an operator account.
        /// </summary>
        /// <param name="rowId">The account's row id.</param>
        /// <remarks>
        /// WARNING: it must match the key the operator cache derives, its group (the <see cref="OperatorInfo"/> type
        /// name) and <see cref="OperatorInfo.GetKey"/>. A key that does not match leaves a disabled operator's sessions
        /// alive on the other nodes until the cached account lapses.
        /// </remarks>
        internal static string NotifyKey(Guid rowId) => nameof(OperatorInfo) + ":" + rowId.ToString();

        private DatabaseType DatabaseType => Context.ConnectionManager.GetConnectionInfo(DatabaseId).DatabaseType;

        // The row id is read in the same transaction as the update, so the announcement names the row that changed.
        private Guid UpdateAndAnnounce(string operatorId, DbCommandSpec update)
        {
            var dbType = DatabaseType;
            string select = $"SELECT {dbType.QuoteIdentifier(SysFields.RowId)} FROM {dbType.QuoteIdentifier(TableName)} " +
                            $"WHERE {dbType.QuoteIdentifier(SysFields.Id)} = {{0}}";

            using var connection = Context.ConnectionManager.CreateConnection(DatabaseId);
            connection.Open();
            using DbTransaction transaction = connection.BeginTransaction();
            var dbAccess = new DbAccess(connection, dbType);

            var scalar = dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar, select, operatorId), transaction).Scalar;
            var rowId = scalar is null or DBNull ? Guid.Empty : ValueUtilities.CGuid(scalar);
            if (rowId == Guid.Empty || dbAccess.Execute(update, transaction).RowsAffected == 0)
            {
                transaction.Rollback();
                return Guid.Empty;
            }

            Context.CacheNotify?.Touch(NotifyKey(rowId), transaction, dbType);
            transaction.Commit();
            return rowId;
        }

        private OperatorRow? FindOne(string keyColumn, object key)
        {
            var dbType = DatabaseType;
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            string sql = $"SELECT {Q(SysFields.RowId)}, {Q(SysFields.Id)}, {Q(SysFields.Name)}, {Q(EnabledColumn)}, " +
                         $"{Q(ProtectedFields.Password)} FROM {Q(TableName)} WHERE {Q(keyColumn)} = {{0}}";
            var table = CreateDbAccess().Execute(new DbCommandSpec(DbCommandKind.DataTable, sql, key)).Table!;
            if (table.Rows.Count == 0) { return null; }

            DataRow row = table.Rows[0];
            return new OperatorRow(
                ValueUtilities.CGuid(row[0]),
                ValueUtilities.CStr(row[1]).Trim(),
                ValueUtilities.CStr(row[2]).Trim(),
                ValueUtilities.CBool(row[3]),
                DeriveStamp(ValueUtilities.CStr(row[4])));
        }

        // The stored hash is salted, so each stored password gives a new stamp. The digest is what leaves this class;
        // the hash itself does not.
        private static string DeriveStamp(string? passwordHash)
            => string.IsNullOrWhiteSpace(passwordHash)
                ? string.Empty
                : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)));

        // Hashing a random secret gives a hash no password matches, at the current iteration count, so a failed lookup
        // spends the same work as a wrong password.
        private static readonly Lazy<string> s_timingDecoyHash =
            new(() => PasswordHasher.HashPassword(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))));

        // Matching the verified hash makes the rehash a no-op when another sign-in changed the password meanwhile.
        private bool UpgradePasswordHash(Guid rowId, string verifiedHash, string newHash)
        {
            var dbType = DatabaseType;
            string password = dbType.QuoteIdentifier(ProtectedFields.Password);
            string sql = $"UPDATE {dbType.QuoteIdentifier(TableName)} SET {password} = {{0}} " +
                         $"WHERE {dbType.QuoteIdentifier(SysFields.RowId)} = {{1}} AND {password} = {{2}}";
            return CreateDbAccess().Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, newHash, rowId, verifiedHash)).RowsAffected > 0;
        }
    }
}
