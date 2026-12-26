using System.Data;
using System.Data.Common;
using Polhem.Core;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Repository.System
{
    /// <summary>
    /// Default <see cref="ICompanyUserAccessRepository"/> over <c>st_user_access</c> of a company database.
    /// </summary>
    internal sealed class CompanyUserAccessRepository : RepositoryBase, ICompanyUserAccessRepository
    {
        private const string UserTable = GroupAccountGrants.UserTable;
        private const string AccessTable = GroupAccountGrants.AccessTable;
        private const string UserRowIdColumn = GroupAccountGrants.UserRowIdColumn;
        private const string EnabledColumn = GroupAccountGrants.EnabledColumn;
        private const string UserRoleTable = "st_user_role";
        private const string RoleTable = "st_role";
        private const string RoleIdColumn = "role_id";

        /// <summary>
        /// Initializes a new <see cref="CompanyUserAccessRepository"/>.
        /// </summary>
        /// <param name="ctx">The shared repository context.</param>
        /// <param name="accessToken">The current request's access token.</param>
        /// <param name="progId">Unused on the framework axis; accepted for signature uniformity.</param>
        /// <remarks>
        /// Declares no scope, like <see cref="CompanyUserRepository"/>: the caller names the company database.
        /// </remarks>
        public CompanyUserAccessRepository(IRepositoryContext ctx, Guid accessToken, string progId)
            : base(ctx, accessToken, progId, null)
        {
        }

        /// <inheritdoc/>
        public IReadOnlyList<CompanyGrantRow> ListGrants(string databaseId, Guid userRowId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            if (GroupAccountGrants.HeadCompanyOf(Context) is not { } headCompanyId || userRowId == Guid.Empty) { return []; }

            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            string sql =
                $"SELECT a.{Q(SysFields.CompanyId)}, a.{Q(EnabledColumn)} FROM {Q(AccessTable)} a " +
                $"INNER JOIN {Q(UserTable)} u ON u.{Q(SysFields.RowId)} = a.{Q(UserRowIdColumn)} " +
                $"WHERE a.{Q(UserRowIdColumn)} = {{0}} AND u.{Q(SysFields.CompanyId)} = {{1}} ORDER BY a.{Q(SysFields.CompanyId)}";
            var table = CreateDbAccess(databaseId).Execute(new DbCommandSpec(DbCommandKind.DataTable, sql, userRowId, headCompanyId)).Table!;
            return [.. table.Rows.Cast<DataRow>().Select(row => new CompanyGrantRow(ValueUtilities.CStr(row[0]).Trim(), ValueUtilities.CBool(row[1])))];
        }

        /// <inheritdoc/>
        public CompanyGrantChange ChangeGrants(string databaseId, Guid userRowId,
            IReadOnlyCollection<string> addedCompanyIds, IReadOnlyCollection<string> removedCompanyIds)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentNullException.ThrowIfNull(addedCompanyIds);
            ArgumentNullException.ThrowIfNull(removedCompanyIds);
            string headCompanyId = RequireHeadCompany();
            if (addedCompanyIds.Concat(removedCompanyIds).Any(id =>
                    string.IsNullOrWhiteSpace(id) || string.Equals(id, headCompanyId, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ArgumentException("A grant names a company of the group other than the head company.", nameof(addedCompanyIds));
            }

            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            long? lockRow = GroupAccountGrants.ReadLockRow(CreateDbAccess(databaseId), dbType, headCompanyId);

            using var connection = Context.ConnectionManager.CreateConnection(databaseId);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            var dbAccess = new DbAccess(connection, dbType);
            GroupAccountGrants.Lock(dbAccess, dbType, lockRow, transaction);

            string? userId = ReadOwnedLoginId(dbAccess, dbType, headCompanyId, userRowId, transaction);
            if (userId == null) { return new CompanyGrantChange(); }

            var granted = ReadGrantedCompanies(dbAccess, dbType, userRowId, transaction);
            string[] added = [.. addedCompanyIds.Distinct(StringComparer.OrdinalIgnoreCase).Where(id => !granted.Contains(id))];
            string[] conflicts = [.. added.Where(id =>
                GroupAccountGrants.IsOwnedLoginId(dbAccess, dbType, id, userId, transaction)
                || GroupAccountGrants.IsGrantedLoginId(dbAccess, dbType, id, userId, userRowId, transaction))];
            if (conflicts.Length > 0) { return new CompanyGrantChange { AccountFound = true, ConflictingCompanies = conflicts }; }

            string[] removed = [.. removedCompanyIds.Distinct(StringComparer.OrdinalIgnoreCase)];
            foreach (string companyId in removed)
            {
                DeleteRow(dbAccess, dbType, AccessTable, companyId, userRowId, transaction);
                DeleteRow(dbAccess, dbType, UserRoleTable, companyId, userRowId, transaction);
            }
            foreach (string companyId in added)
            {
                // A role assignment left from before the grant would give the account rights nobody handed out now.
                DeleteRow(dbAccess, dbType, UserRoleTable, companyId, userRowId, transaction);
                InsertGrant(dbAccess, dbType, companyId, userRowId, transaction);
            }
            transaction.Commit();
            return new CompanyGrantChange { AccountFound = true, Added = added, Removed = [.. removed.Where(granted.Contains)] };
        }

        /// <inheritdoc/>
        public IReadOnlyList<GroupAccountRow> ListGroupAccounts(string databaseId, string companyId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
            if (GroupAccountGrants.HeadCompanyOf(Context) is not { } headCompanyId) { return []; }

            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            string sql =
                $"SELECT u.{Q(SysFields.RowId)}, u.{Q(SysFields.CompanyId)}, u.{Q(SysFields.Id)}, u.{Q(SysFields.Name)}, " +
                $"u.{Q(EnabledColumn)} AS {Q("account_enabled")}, a.{Q(EnabledColumn)} AS {Q("grant_enabled")} " +
                $"FROM {Q(AccessTable)} a INNER JOIN {Q(UserTable)} u ON u.{Q(SysFields.RowId)} = a.{Q(UserRowIdColumn)} " +
                $"WHERE a.{Q(SysFields.CompanyId)} = {CommandTextVariable.CompanyId} AND u.{Q(SysFields.CompanyId)} = {{0}} " +
                $"ORDER BY u.{Q(SysFields.Id)}";
            var dbAccess = CreateDbAccess(databaseId, companyId);
            var table = dbAccess.Execute(new DbCommandSpec(DbCommandKind.DataTable, sql, headCompanyId)).Table!;
            if (table.Rows.Count == 0) { return []; }

            var roles = ReadRoleNames(dbAccess, dbType);
            var rows = new List<GroupAccountRow>(table.Rows.Count);
            foreach (DataRow row in table.Rows)
            {
                var account = new CompanyUserRow(
                    ValueUtilities.CGuid(row[0]),
                    ValueUtilities.CStr(row[1]).Trim(),
                    ValueUtilities.CStr(row[2]).Trim(),
                    ValueUtilities.CStr(row[3]).Trim(),
                    ValueUtilities.CBool(row[4]));
                rows.Add(new GroupAccountRow(account, ValueUtilities.CBool(row[5]), [.. roles[account.RowId]]));
            }
            return rows;
        }

        /// <inheritdoc/>
        public bool SetGrantEnabled(string databaseId, string companyId, Guid userRowId, bool enabled)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
            RequireHeadCompany();

            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            string sql = $"UPDATE {Q(AccessTable)} SET {Q(EnabledColumn)} = {{0}} " +
                         $"WHERE {Q(SysFields.CompanyId)} = {CommandTextVariable.CompanyId} AND {Q(UserRowIdColumn)} = {{1}}";
            return CreateDbAccess(databaseId, companyId)
                .Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, enabled, userRowId)).RowsAffected > 0;
        }

        private string RequireHeadCompany()
            => GroupAccountGrants.HeadCompanyOf(Context)
               ?? throw new InvalidOperationException("This deployment is not a company group that keeps its companies in one database, so it has no account grants to change.");

        private static string? ReadOwnedLoginId(DbAccess dbAccess, DatabaseType dbType, string headCompanyId, Guid userRowId, DbTransaction transaction)
        {
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            var scalar = dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar,
                $"SELECT {Q(SysFields.Id)} FROM {Q(UserTable)} WHERE {Q(SysFields.RowId)} = {{0}} AND {Q(SysFields.CompanyId)} = {{1}} " +
                $"AND {Q(ProtectedFields.Projection)} = {{2}}", userRowId, headCompanyId, false), transaction).Scalar;
            return scalar is null or DBNull ? null : ValueUtilities.CStr(scalar);
        }

        private static HashSet<string> ReadGrantedCompanies(DbAccess dbAccess, DatabaseType dbType, Guid userRowId, DbTransaction transaction)
        {
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            var table = dbAccess.Execute(new DbCommandSpec(DbCommandKind.DataTable,
                $"SELECT {Q(SysFields.CompanyId)} FROM {Q(AccessTable)} WHERE {Q(UserRowIdColumn)} = {{0}}", userRowId), transaction).Table!;
            return new HashSet<string>(table.Rows.Cast<DataRow>().Select(row => ValueUtilities.CStr(row[0]).Trim()), StringComparer.OrdinalIgnoreCase);
        }

        // Both tables name the company and the account with the same columns.
        private static void DeleteRow(DbAccess dbAccess, DatabaseType dbType, string table, string companyId, Guid userRowId, DbTransaction transaction)
        {
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                $"DELETE FROM {Q(table)} WHERE {Q(SysFields.CompanyId)} = {{0}} AND {Q(UserRowIdColumn)} = {{1}}", companyId, userRowId), transaction);
        }

        private static void InsertGrant(DbAccess dbAccess, DatabaseType dbType, string companyId, Guid userRowId, DbTransaction transaction)
        {
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                $"INSERT INTO {Q(AccessTable)} ({Q(SysFields.RowId)}, {Q(SysFields.CompanyId)}, {Q(UserRowIdColumn)}, {Q(EnabledColumn)}) " +
                "VALUES ({0}, {1}, {2}, {3})", Guid.NewGuid(), companyId, userRowId, true), transaction);
        }

        private static ILookup<Guid, string> ReadRoleNames(DbAccess dbAccess, DatabaseType dbType)
        {
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            string company = CommandTextVariable.CompanyId;
            string sql =
                $"SELECT ur.{Q(UserRowIdColumn)}, ur.{Q(RoleIdColumn)}, r.{Q(SysFields.Name)} FROM {Q(UserRoleTable)} ur " +
                $"LEFT JOIN {Q(RoleTable)} r ON r.{Q(SysFields.CompanyId)} = ur.{Q(SysFields.CompanyId)} AND r.{Q(SysFields.Id)} = ur.{Q(RoleIdColumn)} " +
                $"WHERE ur.{Q(SysFields.CompanyId)} = {company} AND EXISTS (SELECT 1 FROM {Q(AccessTable)} a " +
                $"WHERE a.{Q(UserRowIdColumn)} = ur.{Q(UserRowIdColumn)} AND a.{Q(SysFields.CompanyId)} = {company}) " +
                $"ORDER BY ur.{Q(RoleIdColumn)}";
            var table = dbAccess.Execute(new DbCommandSpec(DbCommandKind.DataTable, sql)).Table!;
            return table.Rows.Cast<DataRow>().ToLookup(row => ValueUtilities.CGuid(row[0]), row =>
            {
                string name = ValueUtilities.CStr(row[2]).Trim();
                return name.Length > 0 ? name : ValueUtilities.CStr(row[1]).Trim();
            });
        }
    }
}
