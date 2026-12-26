using System.Data.Common;
using Polhem.Core;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Repository.System
{
    /// <summary>
    /// Default <see cref="IAdministratorSeedRepository"/>. It is bound to the common database, which holds the company;
    /// the account and the administrator role go to the company database the record names.
    /// </summary>
    internal sealed class AdministratorSeedRepository : RepositoryBase, IAdministratorSeedRepository
    {
        private const string UserTable = "st_user";
        private const string CompanyTable = "st_company";
        private const string RoleTable = "st_role";
        private const string UserRoleTable = "st_user_role";
        private const string GrantTable = "st_role_grant";
        private const string UserRowIdColumn = "user_rowid";
        private const string RoleIdColumn = "role_id";

        // The cache group and key of a company's role permissions, which every process serving the company polls for.
        private const string RolePermissionsNotifyGroup = nameof(CompanyRolePermissions);

        // A row of the cache-notify table that no cache entry uses; it is only locked.
        private const string DatabaseChoiceLockKey = "AddCompany:DatabaseChoice";

        public AdministratorSeedRepository(IRepositoryContext ctx, Guid accessToken, string progId)
            : base(ctx, accessToken, progId, DbScope.Common)
        {
        }

        /// <inheritdoc/>
        public AdministratorSeedOutcome SeedAdministrator(AdministratorSeedRecord record)
        {
            ArgumentNullException.ThrowIfNull(record);
            ArgumentException.ThrowIfNullOrWhiteSpace(record.CompanyDatabaseId);

            var commonType = Context.ConnectionManager.GetConnectionInfo(DatabaseId).DatabaseType;
            var commonAccess = CreateDbAccess();
            var companyRowId = FindRowId(commonAccess, commonType, CompanyTable, record.CompanyId);
            bool companyCreated = companyRowId == Guid.Empty;
            if (companyCreated)
                InsertCompany(commonType, record);

            // The account belongs to the company it is seeded for and lives in that company's database, where the
            // owner company signs in without a grant (ADR-071).
            var companyType = Context.ConnectionManager.GetConnectionInfo(record.CompanyDatabaseId).DatabaseType;
            var companyAccess = CreateDbAccess(record.CompanyDatabaseId, record.CompanyId);
            bool userCreated = FindUserRowId(companyAccess, companyType, record.UserId) == Guid.Empty;
            if (userCreated)
                InsertUniqueUser(companyAccess, companyType, record);

            return new AdministratorSeedOutcome(userCreated, companyCreated);
        }

        // An account granted by the head company signs in to this company too, so the new one cannot take its login id.
        private void InsertUniqueUser(DbAccess companyAccess, DatabaseType companyType, AdministratorSeedRecord record)
        {
            if (GroupAccountGrants.HeadCompanyOf(Context) is not { } headCompanyId)
            {
                companyAccess.Execute(InsertUser(companyType, Guid.NewGuid(), record));
                return;
            }

            long? lockRow = GroupAccountGrants.ReadLockRow(CreateDbAccess(record.CompanyDatabaseId), companyType, headCompanyId);
            using var connection = Context.ConnectionManager.CreateConnection(record.CompanyDatabaseId);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            var dbAccess = new DbAccess(connection, companyType);
            GroupAccountGrants.Lock(dbAccess, companyType, lockRow, transaction);
            if (GroupAccountGrants.IsGrantedLoginId(dbAccess, companyType, record.CompanyId, record.UserId, Guid.Empty, transaction))
            {
                throw new InvalidOperationException(
                    $"The head company already lets an account named '{record.UserId}' into the company '{record.CompanyId}'; " +
                    "seed the administrator under another login id, or have the head company delete that grant first.");
            }
            companyAccess.Execute(InsertUser(companyType, Guid.NewGuid(), record), transaction);
            transaction.Commit();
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

            // The user role names the user by row id, read from the account the seed's first step wrote in the same
            // company database.
            var databaseType = Context.ConnectionManager.GetConnectionInfo(record.CompanyDatabaseId).DatabaseType;
            var dbAccess = CreateDbAccess(record.CompanyDatabaseId, record.CompanyId);
            var userRowId = FindUserRowId(dbAccess, databaseType, record.UserId);
            if (userRowId == Guid.Empty)
                throw new InvalidOperationException(
                    $"The administrator account '{record.UserId}' does not exist; seed it before its role.");

            var batch = new DbBatchSpec { UseTransaction = true };
            var outcome = AddRoleCommands(batch, dbAccess, databaseType, record, userRowId);
            if (batch.Commands.Count > 0)
            {
                dbAccess.ExecuteBatch(batch);
                NotifyRolePermissionsChanged(record.CompanyId);
            }
            return outcome;
        }

        /// <inheritdoc/>
        public CompanyAddOutcome AddCompany(AdministratorSeedRecord record, AdministratorRoleRecord role, bool requiresOwnDatabase)
        {
            ArgumentNullException.ThrowIfNull(record);
            ArgumentNullException.ThrowIfNull(role);
            ArgumentException.ThrowIfNullOrWhiteSpace(record.CompanyDatabaseId);

            var commonType = Context.ConnectionManager.GetConnectionInfo(DatabaseId).DatabaseType;
            if (FindRowId(CreateDbAccess(), commonType, CompanyTable, record.CompanyId) != Guid.Empty) { return CompanyAddOutcome.AlreadyExists; }
            // Asked before the company row exists as well, so that this refusal normally writes nothing at all.
            if (HoldsOtherAccounts(record))
            {
                // The accounts may be those of another call that has added the company since the id was looked up.
                return FindRowId(CreateDbAccess(), commonType, CompanyTable, record.CompanyId) != Guid.Empty
                    ? CompanyAddOutcome.AlreadyExists
                    : CompanyAddOutcome.DatabaseHoldsAccounts;
            }

            var companyRowId = Guid.NewGuid();
            var reserved = ReserveCompany(commonType, companyRowId, record, requiresOwnDatabase);
            if (reserved != CompanyAddOutcome.Added) { return reserved; }

            CompanyAddOutcome written;
            try
            {
                written = WriteAdministrator(record, role);
            }
            catch
            {
                TryWithdrawCompany(commonType, companyRowId, record.CompanyId);
                throw;
            }
            if (written != CompanyAddOutcome.Added)
            {
                WithdrawCompany(commonType, companyRowId, record.CompanyId);
                return written;
            }

            try
            {
                EnableCompany(commonType, companyRowId, record.CompanyId);
            }
            catch (DbException)
            {
                // Asked here and not in an exception filter, which would run while the failed transaction still holds its
                // lock on the row. An enabled company means that only the answer was lost.
                if (!IsEnabled(commonType, companyRowId))
                {
                    TryWithdrawCompany(commonType, companyRowId, record.CompanyId);
                    throw;
                }
            }
            return CompanyAddOutcome.Added;
        }

        // IMPORTANT: the disabled company row is written before the account, because the unique index on its id is what
        // lets only one of several concurrent calls go on. A call that wrote the account first could replace the password
        // of the administrator another call has just been told it created.
        internal CompanyAddOutcome ReserveCompany(DatabaseType commonType, Guid companyRowId, AdministratorSeedRecord record, bool requiresOwnDatabase)
            => TryReserveCompany(commonType, companyRowId, record, requiresOwnDatabase, canRetry: requiresOwnDatabase);

        private CompanyAddOutcome TryReserveCompany(DatabaseType commonType, Guid companyRowId, AdministratorSeedRecord record,
            bool requiresOwnDatabase, bool canRetry)
        {
            try
            {
                using var connection = Context.ConnectionManager.CreateConnection(DatabaseId);
                connection.Open();
                using var transaction = connection.BeginTransaction();
                var dbAccess = new DbAccess(connection, commonType);
                if (requiresOwnDatabase)
                {
                    // The touched row stays locked until the commit, so concurrent calls check and insert one after the
                    // other. Two rows on one database would keep the host of a group from starting.
                    Context.CacheNotify?.Touch(DatabaseChoiceLockKey, transaction, commonType);
                    if (SharesDatabase(dbAccess, transaction, commonType, record)) { return CompanyAddOutcome.DatabaseInUse; }
                }
                dbAccess.Execute(BuildInsertCompany(commonType, companyRowId, record, enabled: false), transaction);
                transaction.Commit();
                return CompanyAddOutcome.Added;
            }
            catch (DbException)
            {
                // Either another call took the id, or the row was written and only the answer was lost.
                var stored = FindRowId(CreateDbAccess(), commonType, CompanyTable, record.CompanyId);
                if (stored == Guid.Empty)
                {
                    // On Oracle, concurrent calls that create the lock row fail on its key instead of waiting. The row
                    // exists from then on, so a second try waits for it.
                    if (!canRetry) { throw; }
                    return TryReserveCompany(commonType, companyRowId, record, requiresOwnDatabase, canRetry: false);
                }
                return stored == companyRowId ? CompanyAddOutcome.Added : CompanyAddOutcome.AlreadyExists;
            }
        }

        private static bool SharesDatabase(DbAccess dbAccess, DbTransaction transaction, DatabaseType commonType, AdministratorSeedRecord record)
        {
            string Q(string identifier) => commonType.QuoteIdentifier(identifier);
            var rows = dbAccess.Execute(new DbCommandSpec(DbCommandKind.DataTable,
                $"SELECT {Q("company_database_id")} FROM {Q(CompanyTable)} WHERE {Q(SysFields.Id)} <> {{0}}", record.CompanyId), transaction).Table!.Rows;
            return rows.Cast<global::System.Data.DataRow>().Any(row => string.Equals(
                ValueUtilities.CStr(row["company_database_id"]), record.CompanyDatabaseId, StringComparison.OrdinalIgnoreCase));
        }

        private bool IsEnabled(DatabaseType commonType, Guid companyRowId)
        {
            string Q(string identifier) => commonType.QuoteIdentifier(identifier);
            return Count(CreateDbAccess(),
                $"SELECT COUNT(*) FROM {Q(CompanyTable)} WHERE {Q(SysFields.RowId)} = {{0}} AND {Q("enabled")} = {{1}}", companyRowId, true) > 0;
        }

        private bool HoldsOtherAccounts(AdministratorSeedRecord record)
            => HoldsAccounts(CreateDbAccess(record.CompanyDatabaseId, record.CompanyId),
                Context.ConnectionManager.GetConnectionInfo(record.CompanyDatabaseId).DatabaseType, record.UserId);

        // In a group a grant counts as well: one left under the id would let its account into the new company, and could
        // hold the administrator's login id.
        private bool HoldsAccounts(DbAccess dbAccess, DatabaseType databaseType, string userId)
            => HoldsOtherAccounts(dbAccess, databaseType, userId)
               || (GroupAccountGrants.HeadCompanyOf(Context) != null && HoldsGrants(dbAccess, databaseType));

        private static bool HoldsGrants(DbAccess dbAccess, DatabaseType databaseType)
            => Count(dbAccess,
                $"SELECT COUNT(*) FROM {databaseType.QuoteIdentifier(GroupAccountGrants.AccessTable)} " +
                $"WHERE {databaseType.QuoteIdentifier(SysFields.CompanyId)} = {CommandTextVariable.CompanyId}") > 0;

        private CompanyAddOutcome WriteAdministrator(AdministratorSeedRecord record, AdministratorRoleRecord role)
        {
            var companyType = Context.ConnectionManager.GetConnectionInfo(record.CompanyDatabaseId).DatabaseType;
            var companyAccess = CreateDbAccess(record.CompanyDatabaseId, record.CompanyId);
            if (HoldsAccounts(companyAccess, companyType, record.UserId)) { return CompanyAddOutcome.DatabaseHoldsAccounts; }

            var storedRowId = FindUserRowId(companyAccess, companyType, record.UserId);
            var userRowId = storedRowId == Guid.Empty ? Guid.NewGuid() : storedRowId;
            var batch = new DbBatchSpec { UseTransaction = true };
            batch.Commands.Add(storedRowId == Guid.Empty
                ? InsertUser(companyType, userRowId, record)
                : RestoreUser(companyType, userRowId, record));
            AddRoleCommands(batch, companyAccess, companyType, role, userRowId);
            companyAccess.ExecuteBatch(batch);
            return CompanyAddOutcome.Added;
        }

        private void EnableCompany(DatabaseType commonType, Guid companyRowId, string companyId)
        {
            string Q(string identifier) => commonType.QuoteIdentifier(identifier);
            WriteCompany(commonType, new DbCommandSpec(DbCommandKind.NonQuery,
                $"UPDATE {Q(CompanyTable)} SET {Q("enabled")} = {{0}} WHERE {Q(SysFields.RowId)} = {{1}}", true, companyRowId),
                CompanyRepository.NotifyKey(companyId), $"{RolePermissionsNotifyGroup}:{companyId}");
        }

        // By row id alone: the add is reported as refused or failed, so the row goes even when another operator enabled it
        // meanwhile. It is announced because a sign-in may have cached the company by then.
        private void WithdrawCompany(DatabaseType commonType, Guid companyRowId, string companyId)
        {
            string Q(string identifier) => commonType.QuoteIdentifier(identifier);
            WriteCompany(commonType, new DbCommandSpec(DbCommandKind.NonQuery,
                $"DELETE FROM {Q(CompanyTable)} WHERE {Q(SysFields.RowId)} = {{0}}", companyRowId),
                CompanyRepository.NotifyKey(companyId));
        }

        private void TryWithdrawCompany(DatabaseType commonType, Guid companyRowId, string companyId)
        {
            try
            {
                WithdrawCompany(commonType, companyRowId, companyId);
            }
            catch (Exception ex) when (ex is DbException or InvalidOperationException)
            {
                // The caller rethrows the failure that led here, which says more. The company stays listed as disabled.
            }
        }

        // Whatever is stored under the id of a company that does not exist would belong to the new one. Only the account a
        // call that stopped half way left behind is expected there.
        private static bool HoldsOtherAccounts(DbAccess dbAccess, DatabaseType databaseType, string userId)
        {
            string Q(string identifier) => databaseType.QuoteIdentifier(identifier);
            // One statement: with two counts, an account another call writes in between would look like a foreign one.
            return Count(dbAccess,
                $"SELECT COUNT(*) FROM {Q(UserTable)} WHERE {Q(SysFields.CompanyId)} = {CommandTextVariable.CompanyId} " +
                $"AND ({Q(SysFields.Id)} <> {{0}} OR {Q("is_projection")} = {{1}})", userId, true) > 0;
        }

        private static DbCommandSpec RestoreUser(DatabaseType databaseType, Guid rowId, AdministratorSeedRecord record)
        {
            string Q(string identifier) => databaseType.QuoteIdentifier(identifier);
            return new DbCommandSpec(DbCommandKind.NonQuery,
                $"UPDATE {Q(UserTable)} SET {Q(SysFields.Name)} = {{0}}, {Q("password")} = {{1}}, {Q("enabled")} = {{2}} " +
                $"WHERE {Q(SysFields.CompanyId)} = {CommandTextVariable.CompanyId} AND {Q(SysFields.RowId)} = {{3}}",
                record.UserName, record.PasswordHash, true, rowId);
        }

        /// <summary>
        /// Adds the statements that write the role, its assignment to the account and the grants it does not hold yet.
        /// </summary>
        private static AdministratorRoleOutcome AddRoleCommands(DbBatchSpec batch, DbAccess dbAccess, DatabaseType databaseType,
            AdministratorRoleRecord record, Guid userRowId)
        {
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

        private static Guid FindUserRowId(DbAccess dbAccess, DatabaseType databaseType, string userId)
        {
            string Q(string identifier) => databaseType.QuoteIdentifier(identifier);
            var sql = $"SELECT {Q(SysFields.RowId)} FROM {Q(UserTable)} " +
                      $"WHERE {Q(SysFields.CompanyId)} = {CommandTextVariable.CompanyId} AND {Q(SysFields.Id)} = {{0}}";
            var scalar = dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, userId)).Scalar;
            return scalar is null or DBNull ? Guid.Empty : ValueUtilities.CGuid(scalar);
        }

        private static DbCommandSpec InsertUser(DatabaseType databaseType, Guid rowId, AdministratorSeedRecord record)
        {
            // time_zone and culture are left empty so the user follows the deployment defaults. The owner company is
            // the one the database access is bound to, so the statement names it with the company variable.
            string Q(string identifier) => databaseType.QuoteIdentifier(identifier);
            var sql = $"INSERT INTO {Q(UserTable)} ({Q(SysFields.RowId)}, {Q(SysFields.CompanyId)}, {Q(SysFields.Id)}, " +
                      $"{Q(SysFields.Name)}, {Q("password")}, {Q("email")}, {Q("note")}, {Q("time_zone")}, {Q("culture")}, " +
                      $"{Q("enabled")}, {Q("is_projection")}) " +
                      $"VALUES ({{0}}, {CommandTextVariable.CompanyId}, {{1}}, {{2}}, {{3}}, {{4}}, {{5}}, {{6}}, {{7}}, {{8}}, {{9}})";
            return new DbCommandSpec(DbCommandKind.NonQuery, sql,
                rowId, record.UserId, record.UserName, record.PasswordHash,
                string.Empty, string.Empty, string.Empty, string.Empty, true, false);
        }

        // The write and its announcement commit together: a server that has looked the id up holds "no such company" in
        // its cache, and drops it only when told.
        private void InsertCompany(DatabaseType databaseType, AdministratorSeedRecord record)
            => WriteCompany(databaseType, BuildInsertCompany(databaseType, Guid.NewGuid(), record, enabled: true),
                CompanyRepository.NotifyKey(record.CompanyId));

        private void WriteCompany(DatabaseType databaseType, DbCommandSpec command, params string[] touchedKeys)
        {
            using var connection = Context.ConnectionManager.CreateConnection(DatabaseId);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            new DbAccess(connection, databaseType).Execute(command, transaction);
            foreach (var key in touchedKeys)
                Context.CacheNotify?.Touch(key, transaction, databaseType);
            transaction.Commit();
        }

        private static DbCommandSpec BuildInsertCompany(DatabaseType databaseType, Guid rowId, AdministratorSeedRecord record, bool enabled)
        {
            // The three XML columns are Text, which MySQL gives no default, so they are written
            // explicitly as empty strings.
            var sql = BuildInsert(databaseType, CompanyTable,
                SysFields.RowId, SysFields.Id, SysFields.Name, "company_database_id", "customize_id",
                "number_formats_xml", "default_currency", "cash_rounding_xml", "allowed_currencies_xml", "enabled");
            return new DbCommandSpec(DbCommandKind.NonQuery, sql,
                rowId, record.CompanyId, record.CompanyName, record.CompanyDatabaseId, string.Empty,
                string.Empty, record.DefaultCurrency, string.Empty, string.Empty, enabled);
        }

        private static string BuildInsert(DatabaseType databaseType, string table, params string[] columns)
        {
            var columnList = string.Join(", ", columns.Select(column => databaseType.QuoteIdentifier(column)));
            var valueList = string.Join(", ", columns.Select((_, index) => $"{{{index}}}"));
            return $"INSERT INTO {databaseType.QuoteIdentifier(table)} ({columnList}) VALUES ({valueList})";
        }
    }
}
