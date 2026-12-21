using Polhem.Core;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Repository.System
{
    /// <summary>
    /// Default <see cref="IAdministratorSeedRepository"/>. It is bound to the common database; the administrator role
    /// goes to the company database its record names.
    /// </summary>
    internal sealed class AdministratorSeedRepository : RepositoryBase, IAdministratorSeedRepository
    {
        private const string UserTable = "st_user";
        private const string CompanyTable = "st_company";
        private const string AccessTable = "st_user_company";
        private const string RoleTable = "st_role";
        private const string UserRoleTable = "st_user_role";
        private const string GrantTable = "st_role_grant";
        private const string UserRowIdColumn = "user_rowid";
        private const string RoleIdColumn = "role_id";

        // The cache group and key of a company's role permissions, which every process serving the company polls for.
        private const string RolePermissionsNotifyGroup = nameof(CompanyRolePermissions);

        public AdministratorSeedRepository(IRepositoryContext ctx, Guid accessToken, string progId)
            : base(ctx, accessToken, progId, DbScope.Common)
        {
        }

        /// <inheritdoc/>
        public AdministratorSeedOutcome SeedAdministrator(AdministratorSeedRecord record)
        {
            ArgumentNullException.ThrowIfNull(record);

            var databaseType = Context.ConnectionManager.GetConnectionInfo(DatabaseId).DatabaseType;
            var dbAccess = CreateDbAccess();

            var userRowId = FindRowId(dbAccess, databaseType, UserTable, record.UserId);
            var companyRowId = FindRowId(dbAccess, databaseType, CompanyTable, record.CompanyId);
            bool userCreated = userRowId == Guid.Empty;
            bool companyCreated = companyRowId == Guid.Empty;
            if (userCreated) userRowId = Guid.NewGuid();
            if (companyCreated) companyRowId = Guid.NewGuid();
            bool accessGranted = userCreated || companyCreated
                || !HasAccess(dbAccess, databaseType, userRowId, companyRowId);

            var batch = new DbBatchSpec { UseTransaction = true };
            if (userCreated)
                batch.Commands.Add(InsertUser(databaseType, userRowId, record));
            if (companyCreated)
                batch.Commands.Add(InsertCompany(databaseType, companyRowId, record));
            if (accessGranted)
                batch.Commands.Add(InsertAccess(databaseType, userRowId, companyRowId));

            if (batch.Commands.Count > 0)
                dbAccess.ExecuteBatch(batch);

            return new AdministratorSeedOutcome(userCreated, companyCreated, accessGranted);
        }

        /// <inheritdoc/>
        public AdministratorRoleOutcome SeedAdministratorRole(AdministratorRoleRecord record)
        {
            ArgumentNullException.ThrowIfNull(record);
            ArgumentException.ThrowIfNullOrWhiteSpace(record.CompanyDatabaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(record.CompanyId);
            ArgumentException.ThrowIfNullOrWhiteSpace(record.UserId);
            ArgumentException.ThrowIfNullOrWhiteSpace(record.RoleId);
            ArgumentNullException.ThrowIfNull(record.Grants);

            // The user role names the user by row id, read from the account the seed's first step wrote in this
            // repository's own (common) database.
            var commonType = Context.ConnectionManager.GetConnectionInfo(DatabaseId).DatabaseType;
            var userRowId = FindRowId(CreateDbAccess(), commonType, UserTable, record.UserId);
            if (userRowId == Guid.Empty)
                throw new InvalidOperationException(
                    $"The administrator account '{record.UserId}' does not exist; seed it before its role.");

            var databaseType = Context.ConnectionManager.GetConnectionInfo(record.CompanyDatabaseId).DatabaseType;
            var dbAccess = CreateDbAccess(record.CompanyDatabaseId, record.CompanyId);
            string Q(string identifier) => databaseType.QuoteIdentifier(identifier);
            string company = $"{Q(SysFields.CompanyId)} = {CommandTextVariable.CompanyId}";

            var storedRoleRowId = dbAccess.ExecuteScalar(
                $"SELECT {Q(SysFields.RowId)} FROM {Q(RoleTable)} WHERE {company} AND {Q(SysFields.Id)} = {{0}}", record.RoleId);
            bool roleCreated = storedRoleRowId is null or DBNull;
            // The grants and the user role link to the role by row id as well as by role id, so the role form reads them.
            var roleRowId = roleCreated ? Guid.NewGuid() : ValueUtilities.CGuid(storedRoleRowId!);
            bool roleAssigned = Count(dbAccess,
                $"SELECT COUNT(*) FROM {Q(UserRoleTable)} WHERE {company} AND {Q(UserRowIdColumn)} = {{0}} AND {Q(RoleIdColumn)} = {{1}}",
                userRowId, record.RoleId) == 0;
            var held = ReadHeldGrants(dbAccess, databaseType, record.RoleId);

            var batch = new DbBatchSpec { UseTransaction = true };
            if (roleCreated)
            {
                batch.Commands.Add(new DbCommandSpec(DbCommandKind.NonQuery,
                    $"INSERT INTO {Q(RoleTable)} ({Q(SysFields.RowId)}, {Q(SysFields.CompanyId)}, {Q(SysFields.Id)}, {Q(SysFields.Name)}) " +
                    $"VALUES ({{0}}, {CommandTextVariable.CompanyId}, {{1}}, {{2}})",
                    roleRowId, record.RoleId, record.RoleName));
            }
            if (roleAssigned)
            {
                batch.Commands.Add(new DbCommandSpec(DbCommandKind.NonQuery,
                    $"INSERT INTO {Q(UserRoleTable)} ({Q(SysFields.RowId)}, {Q(SysFields.MasterRowId)}, {Q(SysFields.CompanyId)}, " +
                    $"{Q(UserRowIdColumn)}, {Q(RoleIdColumn)}) VALUES ({{0}}, {{1}}, {CommandTextVariable.CompanyId}, {{2}}, {{3}})",
                    Guid.NewGuid(), roleRowId, userRowId, record.RoleId));
            }
            int grantsAdded = 0;
            foreach (var grant in record.Grants)
            {
                if (!held.Add((grant.ModelId, (int)grant.Action))) continue;
                batch.Commands.Add(new DbCommandSpec(DbCommandKind.NonQuery,
                    $"INSERT INTO {Q(GrantTable)} ({Q(SysFields.RowId)}, {Q(SysFields.MasterRowId)}, {Q(SysFields.CompanyId)}, " +
                    $"{Q(RoleIdColumn)}, {Q("model_id")}, {Q("action")}, {Q("scope")}) " +
                    $"VALUES ({{0}}, {{1}}, {CommandTextVariable.CompanyId}, {{2}}, {{3}}, {{4}}, {{5}})",
                    Guid.NewGuid(), roleRowId, record.RoleId, grant.ModelId, (int)grant.Action, (int)grant.Scope));
                grantsAdded++;
            }

            if (batch.Commands.Count > 0)
            {
                dbAccess.ExecuteBatch(batch);
                NotifyRolePermissionsChanged(record.CompanyId);
            }
            return new AdministratorRoleOutcome(roleCreated, roleAssigned, grantsAdded);
        }

        private static HashSet<(string ModelId, int Action)> ReadHeldGrants(
            DbAccess dbAccess, DatabaseType databaseType, string roleId)
        {
            string Q(string identifier) => databaseType.QuoteIdentifier(identifier);
            var sql = $"SELECT {Q("model_id")}, {Q("action")} FROM {Q(GrantTable)} " +
                      $"WHERE {Q(SysFields.CompanyId)} = {CommandTextVariable.CompanyId} AND {Q(RoleIdColumn)} = {{0}}";
            var rows = dbAccess.Execute(new DbCommandSpec(DbCommandKind.DataTable, sql, roleId)).Table!.Rows;
            var held = new HashSet<(string, int)>();
            foreach (global::System.Data.DataRow row in rows)
                held.Add((ValueUtilities.CStr(row["model_id"]), ValueUtilities.CInt(row["action"])));
            return held;
        }

        private static int Count(DbAccess dbAccess, string sql, params object[] values)
            => ValueUtilities.CInt(dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, values)).Scalar ?? 0);

        // The cache-notify table is in the common database, which this repository is bound to; the role tables may be in
        // another database, so the bump commits on its own after them.
        private void NotifyRolePermissionsChanged(string companyId)
        {
            if (Context.CacheNotify is null) return;
            var databaseType = Context.ConnectionManager.GetConnectionInfo(DatabaseId).DatabaseType;
            using var connection = Context.ConnectionManager.CreateConnection(DatabaseId);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            Context.CacheNotify.Touch($"{RolePermissionsNotifyGroup}:{companyId}", transaction, databaseType);
            transaction.Commit();
        }

        private static Guid FindRowId(DbAccess dbAccess, DatabaseType databaseType, string table, string sysId)
        {
            var sql = $"SELECT {databaseType.QuoteIdentifier(SysFields.RowId)} FROM {databaseType.QuoteIdentifier(table)} " +
                      $"WHERE {databaseType.QuoteIdentifier(SysFields.Id)} = {{0}}";
            var scalar = dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, sysId)).Scalar;
            return scalar is null || scalar is DBNull ? Guid.Empty : ValueUtilities.CGuid(scalar);
        }

        private static bool HasAccess(DbAccess dbAccess, DatabaseType databaseType, Guid userRowId, Guid companyRowId)
        {
            var sql = $"SELECT COUNT(*) FROM {databaseType.QuoteIdentifier(AccessTable)} " +
                      $"WHERE {databaseType.QuoteIdentifier(UserRowIdColumn)} = {{0}} " +
                      $"AND {databaseType.QuoteIdentifier("company_rowid")} = {{1}}";
            var scalar = dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, userRowId, companyRowId)).Scalar;
            return scalar is not null && ValueUtilities.CInt(scalar) > 0;
        }

        private static DbCommandSpec InsertUser(DatabaseType databaseType, Guid rowId, AdministratorSeedRecord record)
        {
            // time_zone and culture are left empty so the user follows the deployment defaults.
            var sql = BuildInsert(databaseType, UserTable,
                SysFields.RowId, SysFields.Id, SysFields.Name, "password", "email", "note", "time_zone", "culture", "deployment_admin");
            return new DbCommandSpec(DbCommandKind.NonQuery, sql,
                rowId, record.UserId, record.UserName, record.PasswordHash,
                string.Empty, string.Empty, string.Empty, string.Empty, record.DeploymentAdmin);
        }

        private static DbCommandSpec InsertCompany(DatabaseType databaseType, Guid rowId, AdministratorSeedRecord record)
        {
            // The three XML columns are Text, which MySQL gives no default, so they are written
            // explicitly as empty strings.
            var sql = BuildInsert(databaseType, CompanyTable,
                SysFields.RowId, SysFields.Id, SysFields.Name, "company_database_id", "customize_id",
                "number_formats_xml", "default_currency", "cash_rounding_xml", "allowed_currencies_xml", "enabled");
            return new DbCommandSpec(DbCommandKind.NonQuery, sql,
                rowId, record.CompanyId, record.CompanyName, record.CompanyDatabaseId, string.Empty,
                string.Empty, record.DefaultCurrency, string.Empty, string.Empty, true);
        }

        private static DbCommandSpec InsertAccess(DatabaseType databaseType, Guid userRowId, Guid companyRowId)
        {
            var sql = BuildInsert(databaseType, AccessTable, SysFields.RowId, UserRowIdColumn, "company_rowid");
            return new DbCommandSpec(DbCommandKind.NonQuery, sql, Guid.NewGuid(), userRowId, companyRowId);
        }

        private static string BuildInsert(DatabaseType databaseType, string table, params string[] columns)
        {
            var columnList = string.Join(", ", columns.Select(column => databaseType.QuoteIdentifier(column)));
            var valueList = string.Join(", ", columns.Select((_, index) => $"{{{index}}}"));
            return $"INSERT INTO {databaseType.QuoteIdentifier(table)} ({columnList}) VALUES ({valueList})";
        }
    }
}
