using System.Data;
using System.Security.Cryptography;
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
    /// Reads the accounts of one company: its own from its database, and those of the group's head company granted to it from
    /// the head company's.
    /// </summary>
    internal sealed class CompanyUserRepository : RepositoryBase, ICompanyUserRepository
    {
        private const string UserTable = "st_user";
        private const string EnabledColumn = "enabled";

        /// <summary>
        /// Initializes a new <see cref="CompanyUserRepository"/>.
        /// </summary>
        /// <param name="ctx">The shared repository context.</param>
        /// <param name="accessToken">The current request's access token.</param>
        /// <param name="progId">Unused on the framework axis; accepted for signature uniformity.</param>
        /// <remarks>
        /// Declares no scope, like <see cref="EmployeeRepository"/>: the caller names the company database and the
        /// company, so a read never follows the session to a different company.
        /// </remarks>
        public CompanyUserRepository(IRepositoryContext ctx, Guid accessToken, string progId)
            : base(ctx, accessToken, progId, null)
        {
        }

        /// <inheritdoc/>
        public IReadOnlyList<CompanyUserRow> ListAccessible(string databaseId, string companyId)
        {
            var owned = ListOwned(databaseId, companyId);
            var userIds = new HashSet<string>(owned.Select(account => account.UserId), StringComparer.OrdinalIgnoreCase);
            var granted = ReadGranted(companyId, null, null).Where(account => !userIds.Contains(account.UserId));
            return [.. owned.Concat(granted)
                .OrderBy(account => account.UserId, StringComparer.OrdinalIgnoreCase)
                .ThenBy(account => account.OwnerCompanyId, StringComparer.OrdinalIgnoreCase)];
        }

        /// <inheritdoc/>
        public IReadOnlyList<CompanyUserRow> ListOwned(string databaseId, string companyId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);

            var dbType = TypeOf(databaseId);
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            return Read(databaseId, companyId, new DbCommandSpec(DbCommandKind.DataTable,
                $"SELECT {Columns(Q)} FROM {Q(UserTable)} u WHERE {Owned(Q, 0)} ORDER BY u.{Q(SysFields.Id)}", false));
        }

        /// <inheritdoc/>
        public CompanyUserRow? FindAccount(string databaseId, string companyId, string userId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
            if (string.IsNullOrWhiteSpace(userId)) { return null; }

            return FindOne(databaseId, companyId, SysFields.Id, userId);
        }

        /// <inheritdoc/>
        public CompanyUserRow? FindAccount(string databaseId, string companyId, Guid userRowId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
            if (userRowId == Guid.Empty) { return null; }

            return FindOne(databaseId, companyId, SysFields.RowId, userRowId);
        }

        /// <inheritdoc/>
        public bool VerifyPassword(string databaseId, Guid userRowId, string password, out string sessionStamp)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            password ??= string.Empty;
            sessionStamp = string.Empty;

            string? hash = ReadPasswordHash(databaseId, userRowId);

            // A blank stored hash is an account with no password set, not an account that accepts any password.
            // Whitespace counts as blank: Oracle cannot store '' in a NOT NULL column, so a single space is how such a
            // row is written there.
            if (string.IsNullOrWhiteSpace(hash))
            {
                PasswordHasher.VerifyPassword(password, s_timingDecoyHash.Value);
                return false;
            }

            if (!PasswordHasher.VerifyPassword(password, hash)) { return false; }

            if (PasswordHasher.NeedsRehash(hash))
            {
                string upgraded = PasswordHasher.HashPassword(password);
                if (!UpgradePasswordHash(databaseId, userRowId, hash, upgraded))
                {
                    // Another sign-in upgraded the hash first, or the password was changed: go by what is stored now.
                    upgraded = ReadPasswordHash(databaseId, userRowId) ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(upgraded) || !PasswordHasher.VerifyPassword(password, upgraded)) { return false; }
                }
                hash = upgraded;
            }
            sessionStamp = PasswordHasher.ComputeStamp(hash);
            return true;
        }

        private string? ReadPasswordHash(string databaseId, Guid userRowId)
        {
            if (userRowId == Guid.Empty) { return null; }

            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string sql = $"SELECT {dbType.QuoteIdentifier(ProtectedFields.Password)} FROM {dbType.QuoteIdentifier(UserTable)} " +
                         $"WHERE {dbType.QuoteIdentifier(SysFields.RowId)} = {{0}} AND {dbType.QuoteIdentifier(ProtectedFields.Projection)} = {{1}}";
            var scalar = CreateDbAccess(databaseId).Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, userRowId, false)).Scalar;
            return scalar is null or DBNull ? null : ValueUtilities.CStr(scalar);
        }

        /// <inheritdoc/>
        public bool ResetPassword(string databaseId, string ownerCompanyId, Guid userRowId, string passwordHash)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(ownerCompanyId);
            ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
            if (userRowId == Guid.Empty) { return false; }

            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string sql = $"UPDATE {dbType.QuoteIdentifier(UserTable)} SET {dbType.QuoteIdentifier(ProtectedFields.Password)} = {{0}} " +
                         $"WHERE {OwnedAccount(dbType)}";
            return CreateDbAccess(databaseId, ownerCompanyId)
                .Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, passwordHash, userRowId, false)).RowsAffected > 0;
        }

        /// <inheritdoc/>
        public bool ChangePassword(string databaseId, string ownerCompanyId, Guid userRowId, string verifiedStamp, string passwordHash)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(ownerCompanyId);
            ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
            if (userRowId == Guid.Empty || StringUtilities.IsEmpty(verifiedStamp)) { return false; }

            string stored = ReadPasswordHash(databaseId, userRowId) ?? string.Empty;
            if (!string.Equals(PasswordHasher.ComputeStamp(stored), verifiedStamp, StringComparison.Ordinal)) { return false; }

            // Matching the stored hash in the update closes the gap to the read: a reset in between wins.
            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string password = dbType.QuoteIdentifier(ProtectedFields.Password);
            string sql = $"UPDATE {dbType.QuoteIdentifier(UserTable)} SET {password} = {{0}} " +
                         $"WHERE {OwnedAccount(dbType)} AND {dbType.QuoteIdentifier(EnabledColumn)} = {{3}} AND {password} = {{4}}";
            return CreateDbAccess(databaseId, ownerCompanyId)
                .Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, passwordHash, userRowId, false, true, stored)).RowsAffected > 0;
        }

        // WARNING: the company condition keeps a row id of another company in a shared database out of reach, and a
        // projection is a copy that only its synchronization writes. Expects the row id as {1} and `false` as {2}.
        private static string OwnedAccount(DatabaseType dbType)
            => $"{dbType.QuoteIdentifier(SysFields.RowId)} = {{1}} " +
               $"AND {dbType.QuoteIdentifier(SysFields.CompanyId)} = {CommandTextVariable.CompanyId} " +
               $"AND {dbType.QuoteIdentifier(ProtectedFields.Projection)} = {{2}}";

        /// <inheritdoc/>
        public UserLocale GetLocale(string databaseId, Guid userRowId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            if (userRowId == Guid.Empty) { return UserLocale.Empty; }

            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string sql = $"SELECT {dbType.QuoteIdentifier("time_zone")}, {dbType.QuoteIdentifier("culture")} " +
                         $"FROM {dbType.QuoteIdentifier(UserTable)} WHERE {dbType.QuoteIdentifier(SysFields.RowId)} = {{0}} " +
                         $"AND {dbType.QuoteIdentifier(ProtectedFields.Projection)} = {{1}}";
            var table = CreateDbAccess(databaseId).Execute(new DbCommandSpec(DbCommandKind.DataTable, sql, userRowId, false)).Table;
            if (table == null || table.Rows.Count == 0) { return UserLocale.Empty; }

            // Null covers both "column never populated" and, on Oracle, a stored empty string. Both mean the same thing
            // to the caller: no preference, use the deployment default.
            var row = table.Rows[0];
            return new UserLocale(ReadText(row[0]), ReadText(row[1]));

            static string ReadText(object? value)
                => value is null or DBNull ? string.Empty : ValueUtilities.CStr(value).Trim();
        }

        /// <inheritdoc/>
        public string GetUserId(string databaseId, Guid userRowId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            if (userRowId == Guid.Empty) { return string.Empty; }

            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string sql = $"SELECT {dbType.QuoteIdentifier(SysFields.Id)} FROM {dbType.QuoteIdentifier(UserTable)} " +
                         $"WHERE {dbType.QuoteIdentifier(SysFields.RowId)} = {{0}} AND {dbType.QuoteIdentifier(ProtectedFields.Projection)} = {{1}}";
            var scalar = CreateDbAccess(databaseId).Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, userRowId, false)).Scalar;
            return scalar is null or DBNull ? string.Empty : ValueUtilities.CStr(scalar).Trim();
        }

        // Hashing a random secret gives a hash no password matches, at the current iteration count, so a failed lookup
        // spends the same work as a wrong password.
        private static readonly Lazy<string> s_timingDecoyHash =
            new(() => PasswordHasher.HashPassword(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))));

        // Matching the verified hash makes the rehash a no-op when another sign-in changed the password meanwhile.
        private bool UpgradePasswordHash(string databaseId, Guid userRowId, string verifiedHash, string newHash)
        {
            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string password = dbType.QuoteIdentifier(ProtectedFields.Password);
            string sql = $"UPDATE {dbType.QuoteIdentifier(UserTable)} SET {password} = {{0}} " +
                         $"WHERE {dbType.QuoteIdentifier(SysFields.RowId)} = {{1}} AND {password} = {{2}} " +
                         $"AND {dbType.QuoteIdentifier(ProtectedFields.Projection)} = {{3}}";
            return CreateDbAccess(databaseId)
                .Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, newHash, userRowId, verifiedHash, false)).RowsAffected > 0;
        }

        // IMPORTANT: the company's own account comes first, and the head company's database is asked only when there is none,
        // so that a company goes on signing its own accounts in while that database is unavailable.
        private CompanyUserRow? FindOne(string databaseId, string companyId, string keyColumn, object key)
        {
            var dbType = TypeOf(databaseId);
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            var owned = Read(databaseId, companyId, new DbCommandSpec(DbCommandKind.DataTable,
                $"SELECT {Columns(Q)}, u.{Q(ProtectedFields.Password)} FROM {Q(UserTable)} u WHERE {Owned(Q, 0)} AND u.{Q(keyColumn)} = {{1}}",
                false, key));
            if (owned.Count > 0) { return owned.Count == 1 ? owned[0] : null; }

            var granted = ReadGranted(companyId, keyColumn, key);
            // NOTE: no index keeps an owned account and a granted one from sharing a login id, and no lock spans two
            // databases; the writers check it (ADR-071). When both exist all the same, the granted one does not get in,
            // whichever way it is looked up.
            return granted.Count == 1 && !OwnsUserId(databaseId, companyId, granted[0].UserId) ? granted[0] : null;
        }

        private bool OwnsUserId(string databaseId, string companyId, string userId)
        {
            var dbType = TypeOf(databaseId);
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            return ValueUtilities.CInt(CreateDbAccess(databaseId, companyId).Execute(new DbCommandSpec(DbCommandKind.Scalar,
                $"SELECT COUNT(*) FROM {Q(UserTable)} u WHERE {Owned(Q, 0)} AND LOWER(u.{Q(SysFields.Id)}) = LOWER({{1}})",
                false, userId)).Scalar ?? 0) > 0;
        }

        /// <summary>
        /// Reads the head company's accounts with an enabled grant to a company, from the head company's database.
        /// </summary>
        /// <param name="companyId">The company the grants open.</param>
        /// <param name="keyColumn">The column that picks one account, whose password stamp is then read as well; <c>null</c> for all.</param>
        /// <param name="key">The value of that column.</param>
        /// <returns>The accounts; none for the head company itself or a company that is in no group.</returns>
        private List<CompanyUserRow> ReadGranted(string companyId, string? keyColumn, object? key)
        {
            if (GroupAccountGrants.HeadOf(Context, companyId) is not { } head
                || string.Equals(head.CompanyId, companyId, StringComparison.OrdinalIgnoreCase)) { return []; }

            var headAccess = CreateDbAccess(head.DatabaseId);
            if (keyColumn is not null)
            {
                var dbType = TypeOf(head.DatabaseId);
                string Q(string identifier) => dbType.QuoteIdentifier(identifier);
                var found = Read(head.DatabaseId, head.CompanyId, new DbCommandSpec(DbCommandKind.DataTable,
                    $"SELECT {Columns(Q)}, u.{Q(ProtectedFields.Password)} FROM {Q(UserTable)} u WHERE {Owned(Q, 0)} AND u.{Q(keyColumn)} = {{1}}",
                    false, key!));
                return [.. found.Where(account => IsGranted(headAccess, account.RowId, companyId))];
            }

            object[] granted = [.. GroupAccountGrants.ReadRows(headAccess, null, GroupAccountGrants.AccessTable, SysFields.CompanyId,
                    CompanyInfo.NormalizeId(companyId), GroupAccountGrants.UserRowIdColumn, EnabledColumn)
                .Where(row => ValueUtilities.CBool(row[1]))
                .Select(row => (object)ValueUtilities.CGuid(row[0]))];
            return [.. ToAccounts(GroupAccountGrants.ReadByKeys(headAccess, null, UserTable, SysFields.RowId, granted, s_columns))
                .Where(account => !account.IsProjection && string.Equals(account.OwnerCompanyId, head.CompanyId, StringComparison.OrdinalIgnoreCase))];
        }

        // WARNING: the grant must name the company asked about. Without that condition an account let into one company could sign in
        // to every other one.
        private static bool IsGranted(DbAccess headAccess, Guid userRowId, string companyId)
            => GroupAccountGrants.ReadRows(headAccess, null, GroupAccountGrants.AccessTable, GroupAccountGrants.UserRowIdColumn, userRowId,
                    SysFields.CompanyId, EnabledColumn)
                .Exists(row => ValueUtilities.CBool(row[1])
                    && string.Equals(ValueUtilities.CStr(row[0]).Trim(), companyId, StringComparison.OrdinalIgnoreCase));

        private DatabaseType TypeOf(string databaseId) => Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;

        // WARNING: the company condition keeps the accounts of another company in the database out. A projection is a copy for
        // showing names and must never pass for an account. Expects `false` as the parameter `firstParameter`.
        private static string Owned(Func<string, string> quote, int firstParameter)
            => $"u.{quote(SysFields.CompanyId)} = {CommandTextVariable.CompanyId} AND u.{quote(ProtectedFields.Projection)} = {{{firstParameter}}}";

        private static readonly string[] s_columns =
            [SysFields.RowId, SysFields.CompanyId, SysFields.Id, SysFields.Name, EnabledColumn, ProtectedFields.Projection];

        private static string Columns(Func<string, string> quote)
            => string.Join(", ", s_columns.Select(column => $"u.{quote(column)}"));

        private List<CompanyUserRow> Read(string databaseId, string companyId, DbCommandSpec command)
            => ToAccounts(CreateDbAccess(databaseId, companyId).Execute(command).Table!.Rows.Cast<DataRow>());

        // Expects the columns of `s_columns`, and the password hash after them when the account is to have a stamp.
        private static List<CompanyUserRow> ToAccounts(IEnumerable<DataRow> rows)
            => [.. rows.Select(row => new CompanyUserRow(
                    ValueUtilities.CGuid(row[0]),
                    ValueUtilities.CStr(row[1]).Trim(),
                    ValueUtilities.CStr(row[2]).Trim(),
                    ValueUtilities.CStr(row[3]).Trim(),
                    ValueUtilities.CBool(row[4]))
                {
                    IsProjection = ValueUtilities.CBool(row[5]),
                    SessionStamp = row.Table.Columns.Count > s_columns.Length ? PasswordHasher.ComputeStamp(ValueUtilities.CStr(row[6])) : string.Empty,
                })];
    }
}
