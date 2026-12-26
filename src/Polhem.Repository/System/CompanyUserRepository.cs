using System.Data;
using System.Security.Cryptography;
using Polhem.Core;
using Polhem.Core.Security;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Repository.System
{
    /// <summary>
    /// Reads a company database's <c>st_user</c>, confined to one company and the group accounts granted to it
    /// through <c>st_user_access</c>.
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
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);

            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            string company = CommandTextVariable.CompanyId;

            // WARNING: both branches name the current company. The grant branch must never match a grant to
            // another company, or one customer of a shared database would list another's accounts.
            // Without a group that honours grants only the owned accounts are read, whatever the table holds.
            if (GroupAccountGrants.HeadCompanyOf(Context) is not { } headCompanyId) { return ListOwned(databaseId, companyId); }
            string sql =
                $"SELECT {Columns(Q, "u")} FROM {Q(UserTable)} u " +
                $"WHERE u.{Q(SysFields.CompanyId)} = {company} OR {GrantedAccount(Q, 0)} " +
                $"ORDER BY u.{Q(SysFields.Id)}, u.{Q(SysFields.CompanyId)}";
            return Read(databaseId, companyId, new DbCommandSpec(DbCommandKind.DataTable, sql, true, headCompanyId));
        }

        /// <inheritdoc/>
        public IReadOnlyList<CompanyUserRow> ListOwned(string databaseId, string companyId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);

            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);

            string sql =
                $"SELECT {Columns(Q, "u")} FROM {Q(UserTable)} u " +
                $"WHERE u.{Q(SysFields.CompanyId)} = {CommandTextVariable.CompanyId} " +
                $"ORDER BY u.{Q(SysFields.Id)}";
            return Read(databaseId, companyId, new DbCommandSpec(DbCommandKind.DataTable, sql));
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
                         $"WHERE {dbType.QuoteIdentifier(SysFields.RowId)} = {{0}}";
            var scalar = CreateDbAccess(databaseId).Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, userRowId)).Scalar;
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
                         $"FROM {dbType.QuoteIdentifier(UserTable)} WHERE {dbType.QuoteIdentifier(SysFields.RowId)} = {{0}}";
            var table = CreateDbAccess(databaseId).Execute(new DbCommandSpec(DbCommandKind.DataTable, sql, userRowId)).Table;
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
                         $"WHERE {dbType.QuoteIdentifier(SysFields.RowId)} = {{0}}";
            var scalar = CreateDbAccess(databaseId).Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, userRowId)).Scalar;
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
                         $"WHERE {dbType.QuoteIdentifier(SysFields.RowId)} = {{1}} AND {password} = {{2}}";
            return CreateDbAccess(databaseId)
                .Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, newHash, userRowId, verifiedHash)).RowsAffected > 0;
        }

        private CompanyUserRow? FindOne(string databaseId, string companyId, string keyColumn, object key)
        {
            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            string company = CommandTextVariable.CompanyId;

            // WARNING: the same confinement as ListAccessible. Without the company condition on both branches, a
            // customer of a shared database could sign in to another customer's company.
            string? headCompanyId = GroupAccountGrants.HeadCompanyOf(Context);
            string owned = $"u.{Q(SysFields.CompanyId)} = {company}";
            string sql =
                $"SELECT {Columns(Q, "u")}, u.{Q(ProtectedFields.Password)} FROM {Q(UserTable)} u " +
                $"WHERE u.{Q(keyColumn)} = {{0}} AND ({(headCompanyId == null ? owned : $"{owned} OR {GrantedAccount(Q, 1)}")})";
            object[] values = headCompanyId == null ? [key] : [key, true, headCompanyId];
            var rows = Read(databaseId, companyId, new DbCommandSpec(DbCommandKind.DataTable, sql, values));
            // NOTE: the unique index covers only the owner company, so nothing in the database keeps an owned account and a
            // granted one from sharing a login id; the writers check it (ADR-071). Two such rows written by other means
            // match no account rather than either.
            return rows.Count == 1 ? rows[0] : null;
        }

        // Matches an account of the head company with an enabled grant to the current company. Expects `true` and the head
        // company as the parameters `firstParameter` and the one after it.
        private static string GrantedAccount(Func<string, string> quote, int firstParameter)
            => $"(u.{quote(SysFields.CompanyId)} = {{{firstParameter + 1}}} AND EXISTS (SELECT 1 FROM {quote(GroupAccountGrants.AccessTable)} a " +
               $"WHERE a.{quote(GroupAccountGrants.UserRowIdColumn)} = u.{quote(SysFields.RowId)} " +
               $"AND a.{quote(SysFields.CompanyId)} = {CommandTextVariable.CompanyId} AND a.{quote(EnabledColumn)} = {{{firstParameter}}}))";

        private static string Columns(Func<string, string> quote, string alias)
            => string.Join(", ",
                new[] { SysFields.RowId, SysFields.CompanyId, SysFields.Id, SysFields.Name, EnabledColumn, ProtectedFields.Projection }
                    .Select(column => $"{alias}.{quote(column)}"));

        private List<CompanyUserRow> Read(string databaseId, string companyId, DbCommandSpec command)
        {
            var table = CreateDbAccess(databaseId, companyId).Execute(command).Table!;
            bool hasPassword = table.Columns.Count > 6;
            var rows = new List<CompanyUserRow>(table.Rows.Count);
            foreach (DataRow row in table.Rows)
            {
                rows.Add(new CompanyUserRow(
                    ValueUtilities.CGuid(row[0]),
                    ValueUtilities.CStr(row[1]).Trim(),
                    ValueUtilities.CStr(row[2]).Trim(),
                    ValueUtilities.CStr(row[3]).Trim(),
                    ValueUtilities.CBool(row[4]))
                {
                    IsProjection = ValueUtilities.CBool(row[5]),
                    SessionStamp = hasPassword ? PasswordHasher.ComputeStamp(ValueUtilities.CStr(row[6])) : string.Empty,
                });
            }
            return rows;
        }
    }
}
