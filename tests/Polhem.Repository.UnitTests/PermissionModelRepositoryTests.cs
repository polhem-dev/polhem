using System.ComponentModel;
using System.Data.Common;
using Polhem.Db;
using Polhem.Db.CacheNotify;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Repository.System;
using Polhem.Tests.Shared;

namespace Polhem.Repository.UnitTests
{
    /// <summary>
    /// Round-trip tests of the company permission model reads of RolePermissionRepository across the database
    /// providers: insert rows into st_permission_model, st_permission_model_rule and st_permission_model_member, then
    /// read them back for their company and not for another. A database without the tables reads as no rows.
    /// </summary>
    /// <remarks>
    /// The missing-table case reads the <b>common</b> database, where these company tables never exist, so the test
    /// keeps its meaning whatever the test definitions register (see <c>AuditRuleRepositoryTests</c>).
    /// </remarks>
    public class PermissionModelRepositoryTests : IClassFixture<SharedDbFixture>
    {
        private const string OtherCompanyId = "c002";
        private static readonly string[] s_keyColumns = { "sys_rowid", SysFields.CompanyId };

        private readonly SharedDbFixture _fx;
        public PermissionModelRepositoryTests(SharedDbFixture fx) { _fx = fx; }

        private RolePermissionRepository CreateRepo()
            => new RolePermissionRepository(TestRepositoryContext.Create(_fx.GetRequiredService<IDbConnectionManager>()), Guid.Empty, string.Empty);

        private static string NowExpression(DatabaseType dbType)
            => dbType == DatabaseType.PostgreSQL || dbType == DatabaseType.SQLite ? "CURRENT_TIMESTAMP"
             : dbType == DatabaseType.SQLServer ? "GETDATE()"
             : dbType == DatabaseType.MySQL ? "CURRENT_TIMESTAMP(6)"
             : "SYSTIMESTAMP";

        private static Guid Insert(DbAccess dbAccess, DatabaseType dbType, string table, string[] columns, params object[] values)
        {
            var rowId = Guid.NewGuid();
            string columnList = string.Join(", ", s_keyColumns.Concat(columns)
                .Select(column => dbType.QuoteIdentifier(column)));
            string placeholders = string.Join(", ", Enumerable.Range(0, columns.Length + 2).Select(i => $"{{{i}}}"));
            var arguments = new object[] { rowId, SharedDatabaseState.SeedCompanyId }.Concat(values).ToArray();
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                $"INSERT INTO {dbType.QuoteIdentifier(table)} ({columnList}, {dbType.QuoteIdentifier("sys_insert_time")}) " +
                $"VALUES ({placeholders}, {NowExpression(dbType)})",
                arguments));
            return rowId;
        }

        private static void Delete(DbAccess dbAccess, DatabaseType dbType, string table, Guid rowId)
        {
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                $"DELETE FROM {dbType.QuoteIdentifier(table)} WHERE {dbType.QuoteIdentifier("sys_rowid")} = {{0}}", rowId));
        }

        private void RunRoundTrip(DatabaseType dbType)
        {
            var databaseId = TestDbConventions.GetDatabaseId(dbType, "company");
            var dbAccess = _fx.NewDbAccess(databaseId);
            var modelId = string.Concat("PM_", Guid.NewGuid().ToString("N").AsSpan(0, 8));
            var progId = string.Concat("P_", Guid.NewGuid().ToString("N").AsSpan(0, 8));

            var modelRowId = Insert(dbAccess, dbType, "st_permission_model",
                ["model_id", "display_name"], modelId, "Sales documents");
            var ruleRowId = Insert(dbAccess, dbType, "st_permission_model_rule",
                ["model_id", "action", "scope"], modelId, (int)PermissionActions.Update, (int)ScopeStrategy.Own);
            var memberRowId = Insert(dbAccess, dbType, "st_permission_model_member",
                ["model_id", "prog_id"], modelId, progId);

            try
            {
                var repo = CreateRepo();
                string companyId = SharedDatabaseState.SeedCompanyId;

                var model = repo.GetPermissionModels(databaseId, companyId).Single(m => m.ModelId == modelId);
                Assert.Equal("Sales documents", model.DisplayName);
                Assert.DoesNotContain(repo.GetPermissionModels(databaseId, OtherCompanyId), m => m.ModelId == modelId);

                var rule = repo.GetPermissionModelRules(databaseId, companyId).Single(r => r.ModelId == modelId);
                Assert.Equal(PermissionActions.Update, rule.Action);
                Assert.Equal(ScopeStrategy.Own, rule.Scope);
                Assert.DoesNotContain(repo.GetPermissionModelRules(databaseId, OtherCompanyId), r => r.ModelId == modelId);

                var member = repo.GetPermissionModelMembers(databaseId, companyId).Single(m => m.ModelId == modelId);
                Assert.Equal(progId, member.ProgId);
                Assert.DoesNotContain(repo.GetPermissionModelMembers(databaseId, OtherCompanyId), m => m.ModelId == modelId);
            }
            finally
            {
                Delete(dbAccess, dbType, "st_permission_model_member", memberRowId);
                Delete(dbAccess, dbType, "st_permission_model_rule", ruleRowId);
                Delete(dbAccess, dbType, "st_permission_model", modelRowId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Company permission models round-trip on SQL Server")]
        public void RoundTrip_SqlServer() => RunRoundTrip(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("Company permission models round-trip on PostgreSQL")]
        public void RoundTrip_PostgreSql() => RunRoundTrip(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Company permission models round-trip on SQLite")]
        public void RoundTrip_Sqlite() => RunRoundTrip(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("Company permission models round-trip on MySQL")]
        public void RoundTrip_MySql() => RunRoundTrip(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("Company permission models round-trip on Oracle")]
        public void RoundTrip_Oracle() => RunRoundTrip(DatabaseType.Oracle);

        private void RunMissingTables(DatabaseType dbType)
        {
            var databaseId = TestDbConventions.GetDatabaseId(dbType, "common");
            var repo = CreateRepo();
            string companyId = SharedDatabaseState.SeedCompanyId;

            Assert.Empty(repo.GetPermissionModels(databaseId, companyId));
            Assert.Empty(repo.GetPermissionModelRules(databaseId, companyId));
            Assert.Empty(repo.GetPermissionModelMembers(databaseId, companyId));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A database without the permission model tables reads as no rows on SQL Server")]
        public void MissingTables_SqlServer() => RunMissingTables(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("A database without the permission model tables reads as no rows on PostgreSQL")]
        public void MissingTables_PostgreSql() => RunMissingTables(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A database without the permission model tables reads as no rows on SQLite")]
        public void MissingTables_Sqlite() => RunMissingTables(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("A database without the permission model tables reads as no rows on MySQL")]
        public void MissingTables_MySql() => RunMissingTables(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("A database without the permission model tables reads as no rows on Oracle")]
        public void MissingTables_Oracle() => RunMissingTables(DatabaseType.Oracle);

        private sealed class RecordingCacheNotify : ICacheNotifyService
        {
            public List<(string Key, DatabaseType DatabaseType)> Touched { get; } = [];
            public void Touch(string cacheKey, DbTransaction transaction, DatabaseType databaseType)
                => Touched.Add((cacheKey, databaseType));
            public Task TouchAsync(string cacheKey, DbTransaction transaction, DatabaseType databaseType,
                CancellationToken cancellationToken = default)
            {
                Touch(cacheKey, transaction, databaseType);
                return Task.CompletedTask;
            }
        }

        // The announcement goes to the common database, which the shared fixture binds to SQL Server.
        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("NotifyPermissionsChanged bumps the company's permission snapshot key on the common database")]
        public void NotifyPermissionsChanged_TouchesTheCompanySnapshotKey()
        {
            var notify = new RecordingCacheNotify();
            var repo = new RolePermissionRepository(
                TestRepositoryContext.Create(_fx.GetRequiredService<IDbConnectionManager>(), cacheNotify: notify),
                Guid.Empty, string.Empty);

            repo.NotifyPermissionsChanged("co1");

            var touched = Assert.Single(notify.Touched);
            Assert.Equal($"{nameof(CompanyRolePermissions)}:co1", touched.Key);
            Assert.Equal(DatabaseType.SQLServer, touched.DatabaseType);
        }

        [Fact]
        [DisplayName("NotifyPermissionsChanged does nothing when no cache-notify service is configured")]
        public void NotifyPermissionsChanged_NoCacheNotify_DoesNothing()
        {
            var repo = new RolePermissionRepository(TestRepositoryContext.Create(), Guid.Empty, string.Empty);

            var ex = Record.Exception(() => repo.NotifyPermissionsChanged("co1"));

            Assert.Null(ex);
        }

        [Fact]
        [DisplayName("NotifyPermissionsChanged refuses an empty company id")]
        public void NotifyPermissionsChanged_EmptyCompanyId_Throws()
        {
            var repo = new RolePermissionRepository(TestRepositoryContext.Create(), Guid.Empty, string.Empty);

            Assert.Throws<ArgumentException>(() => repo.NotifyPermissionsChanged(" "));
        }
    }
}
