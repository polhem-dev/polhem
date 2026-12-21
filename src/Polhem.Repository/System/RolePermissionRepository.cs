using System.Data;
using Polhem.Core;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Repository.System
{
    /// <summary>
    /// Data access for the per-company permission tables (<c>st_role</c> / <c>st_role_grant</c>
    /// / <c>st_user_role</c>, and the permission model tables <c>st_permission_model</c> /
    /// <c>st_permission_model_rule</c> / <c>st_permission_model_member</c>). These tables live in a company database, so every method takes the
    /// company database id explicitly (resolved by the caller via the company-DB router). Roles are
    /// named by their <c>sys_id</c> business key; users by their row id (<c>user_rowid</c>), because a
    /// login id is unique only within its owner company (ADR-071).
    /// </summary>
    internal sealed class RolePermissionRepository : RepositoryBase, IRolePermissionRepository
    {
        private const string ColRoleId = "role_id";
        private const string ColModelId = "model_id";
        private const string ColAction = "action";
        private const string ColScope = "scope";
        private const string ColUserRowId = "user_rowid";

        /// <summary>
        /// Initializes a new <see cref="RolePermissionRepository"/>.
        /// </summary>
        /// <param name="ctx">The shared repository context.</param>
        /// <param name="accessToken">The current request's access token.</param>
        /// <param name="progId">Unused on the framework axis; accepted for signature uniformity.</param>
        /// <remarks>
        /// Declares no scope: its tables live in a company database, but its callers are cache
        /// providers and session bootstrap, which are told which company to read and hold no token
        /// to route with. Routing by session here would read the caller's company instead of the
        /// requested one.
        /// </remarks>
        public RolePermissionRepository(IRepositoryContext ctx, Guid accessToken, string progId)
            : base(ctx, accessToken, progId, null)
        {
        }

        /// <inheritdoc/>
        public IReadOnlyList<RoleGrantRow> GetRoleGrants(string databaseId, string companyId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);

            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string tbl = dbType.QuoteIdentifier("st_role_grant");
            string colRoleId = dbType.QuoteIdentifier(ColRoleId);
            string colModelId = dbType.QuoteIdentifier("model_id");
            string colAction = dbType.QuoteIdentifier("action");
            string colScope = dbType.QuoteIdentifier("scope");
            string colCompany = dbType.QuoteIdentifier(SysFields.CompanyId);

            string sql = $"SELECT {colRoleId}, {colModelId}, {colAction}, {colScope} FROM {tbl} " +
                         $"WHERE {colCompany} = {CommandTextVariable.CompanyId}";
            var dbAccess = CreateDbAccess(databaseId, companyId);
            var table = dbAccess.Execute(new DbCommandSpec(DbCommandKind.DataTable, sql)).Table!;

            var list = new List<RoleGrantRow>(table.Rows.Count);
            foreach (DataRow row in table.Rows)
            {
                list.Add(new RoleGrantRow(
                    ValueUtilities.CStr(row[ColRoleId]),
                    ValueUtilities.CStr(row["model_id"]),
                    (PermissionActions)ValueUtilities.CInt(row["action"]),
                    (ScopeStrategy)ValueUtilities.CInt(row["scope"])));
            }
            return list;
        }

        /// <inheritdoc/>
        public IReadOnlyList<UserRoleRow> GetUserRoles(string databaseId, string companyId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);

            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string tbl = dbType.QuoteIdentifier("st_user_role");
            string colUserRowId = dbType.QuoteIdentifier(ColUserRowId);
            string colRoleId = dbType.QuoteIdentifier(ColRoleId);
            string colCompany = dbType.QuoteIdentifier(SysFields.CompanyId);

            string sql = $"SELECT {colUserRowId}, {colRoleId} FROM {tbl} " +
                         $"WHERE {colCompany} = {CommandTextVariable.CompanyId}";
            var dbAccess = CreateDbAccess(databaseId, companyId);
            var table = dbAccess.Execute(new DbCommandSpec(DbCommandKind.DataTable, sql)).Table!;

            var list = new List<UserRoleRow>(table.Rows.Count);
            foreach (DataRow row in table.Rows)
            {
                list.Add(new UserRoleRow(
                    ValueUtilities.CGuid(row[ColUserRowId]),
                    ValueUtilities.CStr(row[ColRoleId])));
            }
            return list;
        }

        /// <inheritdoc/>
        public IReadOnlyList<PermissionModelRow> GetPermissionModels(string databaseId, string companyId)
        {
            var rows = ReadCompanyRows(databaseId, companyId, "st_permission_model", ColModelId, "display_name");
            var list = new List<PermissionModelRow>(rows.Count);
            foreach (var row in rows)
            {
                list.Add(new PermissionModelRow(
                    ValueUtilities.CStr(row[ColModelId]),
                    ValueUtilities.CStr(row["display_name"])));
            }
            return list;
        }

        /// <inheritdoc/>
        public IReadOnlyList<PermissionModelRuleRow> GetPermissionModelRules(string databaseId, string companyId)
        {
            var rows = ReadCompanyRows(databaseId, companyId, "st_permission_model_rule", ColModelId, ColAction, ColScope);
            var list = new List<PermissionModelRuleRow>(rows.Count);
            foreach (var row in rows)
            {
                list.Add(new PermissionModelRuleRow(
                    ValueUtilities.CStr(row[ColModelId]),
                    (PermissionActions)ValueUtilities.CInt(row[ColAction]),
                    (ScopeStrategy)ValueUtilities.CInt(row[ColScope])));
            }
            return list;
        }

        /// <inheritdoc/>
        public IReadOnlyList<PermissionModelMemberRow> GetPermissionModelMembers(string databaseId, string companyId)
        {
            var rows = ReadCompanyRows(databaseId, companyId, "st_permission_model_member", ColModelId, "prog_id");
            var list = new List<PermissionModelMemberRow>(rows.Count);
            foreach (var row in rows)
            {
                list.Add(new PermissionModelMemberRow(
                    ValueUtilities.CStr(row[ColModelId]),
                    ValueUtilities.CStr(row["prog_id"])));
            }
            return list;
        }

        /// <inheritdoc/>
        public void NotifyPermissionsChanged(string companyId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
            if (Context.CacheNotify == null) { return; }

            var dbType = Context.ConnectionManager.GetConnectionInfo(DbCategoryIds.Common).DatabaseType;
            using var connection = Context.ConnectionManager.CreateConnection(DbCategoryIds.Common);
            connection.Open();
            using var transaction = connection.BeginTransaction();

            // WARNING: the key must match the one the cached snapshot carries, which the cache derives from the
            // cached type's name; `AdministratorSeedRepository` bumps the same key.
            Context.CacheNotify.Touch($"{nameof(CompanyRolePermissions)}:{companyId}", transaction, dbType);

            transaction.Commit();
        }

        // The table and column names are constants of this class, never input; only the company id is a value,
        // and it is passed as a parameter. A missing table reads as no rows (see below).
        private List<DataRow> ReadCompanyRows(string databaseId, string companyId, string tableName, params string[] columns)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);

            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;

            // An application whose DbCategorySettings predates the permission model tables has none of them, and
            // its companies must still load their snapshot (without it nobody can sign in to the company). Probing the
            // schema rather than catching a provider exception keeps a genuine connection failure visible, as in
            // `AuditRuleRepository`.
            var schemaProvider = DbDialectRegistry.Get(dbType)
                .CreateTableSchemaProvider(databaseId, Context.ConnectionManager);
            if (schemaProvider.GetTableSchema(tableName) == null)
            {
                return [];
            }
            string columnList = string.Join(", ", columns.Select(column => dbType.QuoteIdentifier(column)));
            string sql = $"SELECT {columnList} FROM {dbType.QuoteIdentifier(tableName)} " +
                         $"WHERE {dbType.QuoteIdentifier(SysFields.CompanyId)} = {CommandTextVariable.CompanyId}";
            var dbAccess = CreateDbAccess(databaseId, companyId);
            return [.. dbAccess.Execute(new DbCommandSpec(DbCommandKind.DataTable, sql)).Table!.Rows.Cast<DataRow>()];
        }
    }
}
