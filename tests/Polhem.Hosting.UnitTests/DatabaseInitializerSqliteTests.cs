using System.ComponentModel;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Db.Schema;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.Hosting.Database;
using Polhem.ObjectCaching;
using Polhem.Tests.Shared;

namespace Polhem.Hosting.UnitTests
{
    /// <summary>
    /// The planning and failure paths of <see cref="DatabaseInitializer"/>, run against SQLite files in a
    /// temporary directory so each test starts from nothing.
    /// </summary>
    public sealed class DatabaseInitializerSqliteTests : IClassFixture<SharedDbFixture>, IDisposable
    {
        private readonly string _definePath = Path.Combine(Path.GetTempPath(), $"polhem-init-sqlite-{Guid.NewGuid():N}");
        private readonly CacheDefineAccess _access;
        private readonly DbConnectionManagerService _connectionManager;
        private readonly DatabaseInitializer _initializer;

        public DatabaseInitializerSqliteTests(SharedDbFixture _)
        {
            Defaults.MaterializeTo(_definePath);
            var paths = new PathOptions { DefinePath = _definePath };
            var storage = new FileDefineStorage(paths);
            _access = new CacheDefineAccess(storage, paths, new CacheContainerService(storage, paths, $"init-sqlite-{Guid.NewGuid():N}"), []);
            _connectionManager = new DbConnectionManagerService(new DefineAccessDatabaseSettingsProvider(_access));
            _initializer = new DatabaseInitializer(_access, _connectionManager, () => TestRepositoryFactory.Create(_access, _connectionManager));
        }

        public void Dispose()
        {
            _connectionManager.Dispose();
            try { Directory.Delete(_definePath, recursive: true); } catch (IOException) { /* best effort */ }
        }

        [Fact]
        [DisplayName("UpgradeTables refuses a null request")]
        public void UpgradeTables_NullRequest_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => _initializer.UpgradeTables(null!));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Category settings kept from 1.17.0 still list the two retired group tables, and the upgrade passes over them")]
        public void UpgradeTables_RetiredGroupTables_AreSkipped()
        {
            SaveSqliteItems();
            var settings = _access.GetDbCategorySettings();
            foreach (string name in new[] { "st_group_user", "st_group_user_access" })
                settings.Categories![DbCategoryIds.Common].Tables!.Add(new TableItem { TableName = name, DisplayName = name });
            _access.SaveDbCategorySettings(settings);

            var report = _initializer.UpgradeTables(new TableUpgradeRequest());

            Assert.True(report.Succeeded);
            Assert.DoesNotContain(report.Tables, table => table.TableName.StartsWith("st_group_user", StringComparison.Ordinal));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A dry run plans every missing table with its statements and creates nothing")]
        public void UpgradeTables_DryRun_PlansWithoutCreating()
        {
            SaveSqliteItems();
            var completed = new List<TableUpgradeEntry>();

            var report = _initializer.UpgradeTables(new TableUpgradeRequest { DryRun = true, TableCompleted = completed.Add });

            Assert.True(report.Succeeded);
            Assert.All(report.Tables, t => Assert.Equal(TableUpgradeOutcome.Planned, t.Outcome));
            Assert.Contains("CREATE TABLE", report.Tables.First(t => t.TableName == "st_user").CommandText, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(report.Tables.Count, completed.Count);
            Assert.All(_initializer.UpgradeTables(new TableUpgradeRequest { DryRun = true }).Tables, t => Assert.Equal(TableUpgradeOutcome.Planned, t.Outcome));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Naming tables processes only those, and a name no category registers is reported")]
        public void UpgradeTables_TableNames_ProcessesOnlyThose()
        {
            SaveSqliteItems();

            var report = _initializer.UpgradeTables(new TableUpgradeRequest { DryRun = true, TableNames = ["ST_USER", "st_company", "ft_missing"] });

            Assert.Equal(["st_company", "st_user"], report.Tables.Select(t => t.TableName).Order(StringComparer.Ordinal));
            var problem = Assert.Single(report.Problems);
            Assert.Contains("ft_missing", problem, StringComparison.Ordinal);
            Assert.False(report.Succeeded);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A registered table without a TableSchema fails on its own while the other tables are built")]
        public void UpgradeTables_MissingDefinition_FailsOnlyThatTable()
        {
            SaveSqliteItems();
            File.Delete(Path.Combine(_definePath, "TableSchema", "log", "st_log_login.TableSchema.xml"));

            var report = _initializer.UpgradeTables(new TableUpgradeRequest());

            Assert.False(report.Succeeded);
            var failed = Assert.Single(report.Tables, t => t.Outcome == TableUpgradeOutcome.Failed);
            Assert.Equal("st_log_login", failed.TableName);
            Assert.NotNull(failed.Error);
            Assert.Contains(report.Tables, t => t.TableName == "st_user" && t.Outcome == TableUpgradeOutcome.Created);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("SeedAdministrator accepts a company database named explicitly")]
        public void SeedAdministrator_ExplicitCompanyDatabase_Seeds()
        {
            SaveSqliteItems();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);

            var result = _initializer.SeedAdministrator(new AdministratorSeed
            {
                Password = "Long-Enough-1",
                CompanyId = "ACME",
                CompanyDatabaseId = DbCategoryIds.Company,
            });

            Assert.True(result.UserCreated);
            Assert.Equal(DbCategoryIds.Company, result.CompanyDatabaseId);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("In a group, SeedAdministrator adds a company to a database another company of the group uses")]
        public void SeedAdministrator_Group_AcceptsSharedDatabase()
        {
            SaveSqliteItems();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);
            var system = _access.GetSystemSettings();
            system.CommonConfiguration.IsGroupDeployment = true;
            system.BackendConfiguration.HeadCompanyId = "hq";
            _access.SaveSystemSettings(system);
            _initializer.SeedAdministrator(new AdministratorSeed { Password = "Long-Enough-1", CompanyId = "hq" });

            var result = _initializer.SeedAdministrator(new AdministratorSeed { Password = "Long-Enough-1", CompanyId = "sub" });

            Assert.True(result.UserCreated);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("SeedAdministrator stores the user id without the spaces around it, which sign-in would refuse")]
        public void SeedAdministrator_SpacesAroundUserId_Trimmed()
        {
            SaveSqliteItems();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);

            var result = _initializer.SeedAdministrator(
                new AdministratorSeed { UserId = " boss ", Password = "Long-Enough-1", CompanyId = "acme" });

            Assert.True(result.AdministratorRoleAssigned);
            Assert.Equal(1, CompanyCount("SELECT COUNT(*) FROM st_user WHERE sys_id = 'boss' AND sys_name = 'boss'"));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("SeedAdministrator gives the user an Administrator role holding every action of every composed model with the All scope")]
        public void SeedAdministrator_AdministratorRole_GrantsEveryModelAction()
        {
            SaveSqliteItems();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);

            var result = _initializer.SeedAdministrator(new AdministratorSeed { Password = "Long-Enough-1", CompanyId = "acme" });

            Assert.True(result.AdministratorRoleCreated);
            Assert.True(result.AdministratorRoleAssigned);
            // The default definitions declare the AuditRule, PermissionModel, Role, Department and Employee models,
            // each with Create, Read, Update and Delete, and the User model without Delete.
            Assert.Equal(23, result.AdministratorRoleGrantsAdded);
            Assert.Equal(1, CompanyCount("SELECT COUNT(*) FROM st_role WHERE sys_id = 'Administrator' AND sys_company_id = 'acme'"));
            Assert.Equal(1, CompanyCount($"SELECT COUNT(*) FROM st_user_role WHERE lower(user_rowid) = '{AdminRowId()}' AND role_id = 'Administrator'"));
            Assert.Equal(23, CompanyCount("SELECT COUNT(*) FROM st_role_grant WHERE role_id = 'Administrator' AND scope = 1"));
            Assert.Equal(4, CompanyCount("SELECT COUNT(*) FROM st_role_grant WHERE model_id = 'Employee'"));
            Assert.Equal(3, CompanyCount("SELECT COUNT(*) FROM st_role_grant WHERE model_id = 'User' AND action <> 8"));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Running SeedAdministrator again adds only the grants of forms registered since and leaves the rest unchanged")]
        public void SeedAdministrator_RunAgain_AddsOnlyNewGrants()
        {
            SaveSqliteItems();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);
            var seed = new AdministratorSeed { Password = "Long-Enough-1", CompanyId = "acme" };
            _initializer.SeedAdministrator(seed);
            Sql(DbCategoryIds.Company, "UPDATE st_role_grant SET scope = 2 WHERE model_id = 'Department' AND action = 2");

            var programs = _access.GetProgramSettings();
            programs.Items!.Add(new ProgramItem("Order", "Order") { Actions = PermissionActions.Read | PermissionActions.Update });
            _access.SaveProgramSettings(programs);
            var again = _initializer.SeedAdministrator(seed);

            Assert.False(again.AdministratorRoleCreated);
            Assert.False(again.AdministratorRoleAssigned);
            Assert.Equal(2, again.AdministratorRoleGrantsAdded);
            Assert.Equal(25, CompanyCount("SELECT COUNT(*) FROM st_role_grant WHERE role_id = 'Administrator'"));
            Assert.Equal(2, CompanyCount("SELECT COUNT(*) FROM st_role_grant WHERE model_id = 'Order'"));
            Assert.Equal(1, CompanyCount("SELECT COUNT(*) FROM st_role_grant WHERE model_id = 'Department' AND action = 2 AND scope = 2"));
            Assert.Equal(1, CompanyCount("SELECT COUNT(*) FROM st_role"));
            Assert.Equal(25, CompanyCount(LinkedToAdministrator("st_role_grant")));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("SeedAdministrator links the role's grants and user role to the role, so the Role form reads them")]
        public void SeedAdministrator_LinksDetailsToTheRole()
        {
            SaveSqliteItems();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);

            _initializer.SeedAdministrator(new AdministratorSeed { Password = "Long-Enough-1", CompanyId = "acme" });

            Assert.Equal(23, CompanyCount(LinkedToAdministrator("st_role_grant")));
            Assert.Equal(1, CompanyCount(LinkedToAdministrator("st_user_role")));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("UpgradeTables links grants and user roles stored without their role's row id, and leaves a row whose role does not exist")]
        public void UpgradeTables_UnlinkedRoleDetails_AreLinked()
        {
            SaveSqliteItems();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);
            _initializer.SeedAdministrator(new AdministratorSeed { Password = "Long-Enough-1", CompanyId = "acme" });
            // What a 1.16 database holds after the upgrade adds the column: the column's empty default.
            const string empty = "'00000000-0000-0000-0000-000000000000'";
            Sql(DbCategoryIds.Company, $"UPDATE st_role_grant SET sys_master_rowid = {empty}");
            Sql(DbCategoryIds.Company, $"UPDATE st_user_role SET sys_master_rowid = {empty}");
            Sql(DbCategoryIds.Company,
                "INSERT INTO st_user_role (sys_rowid, sys_master_rowid, sys_company_id, user_rowid, role_id) " +
                $"VALUES ('{Guid.NewGuid()}', {empty}, 'acme', '{AdminRowId()}', 'Ghost')");

            var report = _initializer.UpgradeTables(new TableUpgradeRequest());

            Assert.True(report.Succeeded);
            Assert.Equal(23, CompanyCount(LinkedToAdministrator("st_role_grant")));
            Assert.Equal(1, CompanyCount(LinkedToAdministrator("st_user_role")));
            Assert.Equal(1, CompanyCount($"SELECT COUNT(*) FROM st_user_role WHERE role_id = 'Ghost' AND sys_master_rowid = {empty}"));
        }

        // Counts the rows of a role detail table linked to the Administrator role's row.
        private static string LinkedToAdministrator(string table)
            => $"SELECT COUNT(*) FROM {table} d JOIN st_role r ON r.sys_rowid = d.sys_master_rowid " +
               "WHERE r.sys_id = 'Administrator' AND d.role_id = 'Administrator'";

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("SeedAdministrator with the administrator role turned off writes no role, assignment or grant")]
        public void SeedAdministrator_RoleOff_WritesNoRole()
        {
            SaveSqliteItems();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);

            var result = _initializer.SeedAdministrator(new AdministratorSeed
            {
                Password = "Long-Enough-1",
                CompanyId = "acme",
                AdministratorRole = false,
            });

            Assert.True(result.UserCreated);
            Assert.False(result.AdministratorRoleCreated);
            Assert.Equal(0, result.AdministratorRoleGrantsAdded);
            Assert.Equal(0, CompanyCount("SELECT COUNT(*) FROM st_role"));
            Assert.Equal(0, CompanyCount("SELECT COUNT(*) FROM st_user_role"));
            Assert.Equal(0, CompanyCount("SELECT COUNT(*) FROM st_role_grant"));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("CreateDatabases reports a malformed connection string and a missing server as failed items and continues")]
        public void CreateDatabases_BrokenItems_ReportsEachAndContinues()
        {
            var settings = new DatabaseSettings();
            settings.Items!.Add(new DatabaseItem { Id = "broken", DatabaseType = DatabaseType.SQLite, ConnectionString = "Data Source" });
            settings.Items.Add(new DatabaseItem { Id = "orphan", DatabaseType = DatabaseType.SQLite, ServerId = "missing" });
            settings.Items.Add(SqliteItem(DbCategoryIds.Common));
            _access.SaveDatabaseSettings(settings);

            var entries = _initializer.CreateDatabases();

            Assert.NotNull(entries.Single(e => e.DatabaseId == "broken").Error);
            Assert.NotNull(entries.Single(e => e.DatabaseId == "orphan").Error);
            Assert.Equal(DatabaseCreateResult.Created, entries.Single(e => e.DatabaseId == DbCategoryIds.Common).Result);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("CheckConnections opens each database and reports a broken item without stopping at it")]
        public void CheckConnections_BrokenItem_ReportsItAndContinues()
        {
            SaveSqliteItems();
            var settings = _access.GetDatabaseSettings();
            settings.Items!.Add(new DatabaseItem { Id = "orphan", DatabaseType = DatabaseType.SQLite, ServerId = "missing" });
            _access.SaveDatabaseSettings(settings);

            var entries = _initializer.CheckConnections();

            Assert.NotNull(entries.Single(e => e.DatabaseId == "orphan").Error);
            Assert.All(entries.Where(e => e.DatabaseId != "orphan"), e => Assert.True(e.Succeeded, e.Error));
            Assert.Equal(4, entries.Count);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Upgrading records each table it builds, and a second upgrade changes nothing")]
        public void UpgradeTables_RecordsEachBuiltTable()
        {
            SaveSqliteItems();

            var report = _initializer.UpgradeTables(new TableUpgradeRequest());

            Assert.True(report.Succeeded);
            var records = new TableUpgradeRecordStore(DbCategoryIds.Common, _connectionManager);
            var record = records.GetRecord("st_session");
            Assert.NotNull(record);
            Assert.Equal(TableUpgradeStatus.Succeeded, record.Status);
            Assert.Equal(SchemaFormat.Current, record.FormatVersion);
            Assert.Equal(SchemaFormat.Current, records.GetHighestFormatVersion());
            Assert.All(_initializer.UpgradeTables(new TableUpgradeRequest()).Tables, t => Assert.Equal(TableUpgradeOutcome.Unchanged, t.Outcome));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A database upgraded by a newer schema format is reported once and none of its tables is touched")]
        public void UpgradeTables_NewerFormat_ReportedOncePerDatabase()
        {
            SaveSqliteItems();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);
            Sql(DbCategoryIds.Log, "UPDATE st_table_upgrade SET format_version = format_version + 1");

            foreach (bool dryRun in new[] { true, false })
            {
                var report = _initializer.UpgradeTables(new TableUpgradeRequest { DryRun = dryRun });

                var problem = Assert.Single(report.Problems);
                Assert.Contains($"'{DbCategoryIds.Log}'", problem, StringComparison.Ordinal);
                Assert.Contains($"schema format {SchemaFormat.Current + 1}", problem, StringComparison.Ordinal);
                Assert.DoesNotContain(report.Tables, t => t.DatabaseId == DbCategoryIds.Log);
                Assert.Contains(report.Tables, t => t.DatabaseId == DbCategoryIds.Common);
                Assert.False(report.Succeeded);
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A fast compare takes a table its record calls current as unchanged without reading the database, and a full compare finds it missing")]
        public void UpgradeTables_FastCompare_TrustsRecordsUntilFullCompare()
        {
            SaveSqliteItems();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);
            Sql(DbCategoryIds.Common, "DROP TABLE st_session");

            var fast = _initializer.UpgradeTables(new TableUpgradeRequest());

            Assert.Equal(TableUpgradeOutcome.Unchanged, Outcome(fast, "st_session"));
            Assert.False(TableExists(DbCategoryIds.Common, "st_session"));

            var full = _initializer.UpgradeTables(new TableUpgradeRequest { Options = new UpgradeOptions { CompareMode = UpgradeCompareMode.Full } });

            Assert.Equal(TableUpgradeOutcome.Created, Outcome(full, "st_session"));
            Assert.True(TableExists(DbCategoryIds.Common, "st_session"));
        }

        [DbTheory(DatabaseType.SQLite)]
        [InlineData("status = 'Failed'")]
        [InlineData("status = 'Upgrading'")]
        [InlineData("format_version = 0")]
        [InlineData("schema_hash = 'stale'")]
        [DisplayName("A fast compare compares with the database when the record is not a success of this format and definition")]
        public void UpgradeTables_FastCompare_FallsBackToFullCompare(string recordChange)
        {
            SaveSqliteItems();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);
            Sql(DbCategoryIds.Common, $"UPDATE st_table_upgrade SET {recordChange} WHERE table_name = 'st_session'");
            Sql(DbCategoryIds.Common, "DROP TABLE st_session");

            var report = _initializer.UpgradeTables(new TableUpgradeRequest());

            Assert.Equal(TableUpgradeOutcome.Created, Outcome(report, "st_session"));
            Assert.True(TableExists(DbCategoryIds.Common, "st_session"));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A table found to match its definition gets a record, and a dry run writes none")]
        public void UpgradeTables_UnchangedTable_IsRecordedExceptInADryRun()
        {
            SaveSqliteItems();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);
            Sql(DbCategoryIds.Common, "DELETE FROM st_table_upgrade WHERE table_name = 'st_session'");
            var records = () => new TableUpgradeRecordStore(DbCategoryIds.Common, _connectionManager);

            Assert.Equal(TableUpgradeOutcome.Unchanged, Outcome(_initializer.UpgradeTables(new TableUpgradeRequest { DryRun = true }), "st_session"));
            Assert.Null(records().GetRecord("st_session"));

            Assert.Equal(TableUpgradeOutcome.Unchanged, Outcome(_initializer.UpgradeTables(new TableUpgradeRequest()), "st_session"));
            Assert.Equal(TableUpgradeStatus.Verified, records().GetRecord("st_session")?.Status);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("An upgrade that changes no table leaves no record that refuses an older tool")]
        public void UpgradeTables_NothingChanged_DoesNotRefuseOlderTool()
        {
            SaveSqliteItems();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);
            // As if every table had been built by a tool of format 0, before the records existed.
            Sql(DbCategoryIds.Common, "DELETE FROM st_table_upgrade");

            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);

            var records = new TableUpgradeRecordStore(DbCategoryIds.Common, _connectionManager);
            Assert.Equal(TableUpgradeStatus.Verified, records.GetRecord("st_session")?.Status);
            Assert.Equal(0, records.GetHighestFormatVersion());
            Assert.Null(records.DescribeNewerFormat());
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("The report says which tables their records called unchanged and what state each record was in before the run")]
        public void UpgradeTables_ReportsRecordState()
        {
            SaveSqliteItems();
            var first = _initializer.UpgradeTables(new TableUpgradeRequest());
            Assert.All(first.Tables, t => Assert.Null(t.PreviousStatus));
            Sql(DbCategoryIds.Common, "UPDATE st_table_upgrade SET status = 'Failed' WHERE table_name = 'st_session'");

            var report = _initializer.UpgradeTables(new TableUpgradeRequest());

            var user = report.Tables.Single(t => t.TableName == "st_user");
            Assert.True(user.UnchangedByRecord);
            Assert.Equal(TableUpgradeStatus.Succeeded, user.PreviousStatus);
            var session = report.Tables.Single(t => t.TableName == "st_session");
            Assert.False(session.UnchangedByRecord);
            Assert.Equal(TableUpgradeOutcome.Unchanged, session.Outcome);
            Assert.Equal(TableUpgradeStatus.Failed, session.PreviousStatus);
            Assert.All(_initializer.UpgradeTables(new TableUpgradeRequest { Options = new UpgradeOptions { CompareMode = UpgradeCompareMode.Full } }).Tables,
                t => Assert.False(t.UnchangedByRecord));
        }

        private static TableUpgradeOutcome Outcome(TableUpgradeReport report, string tableName)
            => report.Tables.Single(t => t.TableName == tableName).Outcome;

        private void Sql(string databaseId, string sql)
        {
            using var connection = _connectionManager.CreateConnection(databaseId);
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }

        // The row id of the account the seed writes; user roles name it by row id. SQLite stores a Guid as text.
        private Guid AdminRowId()
        {
            using var connection = _connectionManager.CreateConnection(DbCategoryIds.Company);
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT sys_rowid FROM st_user WHERE sys_id = 'admin'";
            return Guid.Parse(Convert.ToString(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture)!);
        }

        private int CompanyCount(string sql)
        {
            using var connection = _connectionManager.CreateConnection(DbCategoryIds.Company);
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        }

        private bool TableExists(string databaseId, string tableName)
            => DbDialectRegistry.Get(DatabaseType.SQLite)
                .CreateTableSchemaProvider(databaseId, _connectionManager)
                .GetTableSchema(tableName) is not null;

        private void SaveSqliteItems()
        {
            var settings = new DatabaseSettings();
            foreach (var category in new[] { DbCategoryIds.Common, DbCategoryIds.Company, DbCategoryIds.Log })
                settings.Items!.Add(SqliteItem(category));
            _access.SaveDatabaseSettings(settings);
            Assert.All(_initializer.CreateDatabases(), entry => Assert.Equal(DatabaseCreateResult.Created, entry.Result));
        }

        private DatabaseItem SqliteItem(string category) => new()
        {
            Id = category,
            CategoryId = category,
            DatabaseType = DatabaseType.SQLite,
            ConnectionString = $"Data Source={Path.Combine(_definePath, "data", category + ".db")};Pooling=False",
        };
    }
}
