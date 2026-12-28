using System.ComponentModel;
using Polhem.Definition.Database;
using Polhem.Hosting.Database;
using Polhem.Tests.Shared;

namespace Polhem.Hosting.UnitTests
{
    /// <content>
    /// The tenant an upgrade gives the companies of a version without tenants, and the one a seeded company gets.
    /// </content>
    public sealed partial class DatabaseInitializerSqliteTests
    {
        private void SetMultiTenant()
        {
            var system = _access.GetSystemSettings();
            system.CommonConfiguration.IsMultiTenant = true;
            _access.SaveSystemSettings(system);
        }

        // What a 1.17 common database looks like: companies, no tenants, and no column naming one.
        private void ArrangeVersionWithoutTenants()
        {
            SaveSqliteItems();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);
            _initializer.SeedAdministrator(new AdministratorSeed { Password = "Long-Enough-1", CompanyId = "a", CompanyName = "Company A" });
            _initializer.SeedAdministrator(new AdministratorSeed { Password = "Long-Enough-1", CompanyId = "b" });
            Sql(DbCategoryIds.Common, "DROP TABLE st_tenant");
            Sql(DbCategoryIds.Common, "ALTER TABLE st_company DROP COLUMN tenant_id");
            Sql(DbCategoryIds.Common, "DELETE FROM st_table_upgrade");
        }

        private string Common(string sql)
        {
            using var connection = _connectionManager.CreateConnection(DbCategoryIds.Common);
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            return Convert.ToString(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture)!;
        }

        private string Tenants() => Common("SELECT group_concat(sys_id || '=' || sys_name || '/' || head_company_id) FROM (SELECT * FROM st_tenant ORDER BY sys_id)");

        private string Companies() => Common("SELECT group_concat(sys_id || '=' || tenant_id) FROM (SELECT * FROM st_company ORDER BY sys_id)");

        [DbTheory(DatabaseType.SQLite)]
        [InlineData(false, "default=Default/", "a=default,b=default")]
        [InlineData(true, "a=Company A/,b=b/", "a=a,b=b")]
        [DisplayName("The upgrade gives the companies of a version without tenants one tenant, or one each when the deployment serves several, and only once")]
        public void UpgradeTables_CompaniesWithoutTenant_GetOne(bool isMultiTenant, string tenants, string companies)
        {
            ArrangeVersionWithoutTenants();
            if (isMultiTenant) { SetMultiTenant(); }

            var planned = _initializer.UpgradeTables(new TableUpgradeRequest { DryRun = true });
            Assert.Equal(companies, string.Join(',', planned.TenantAssignments.Select(item => $"{item.CompanyId}={item.TenantId}")));
            Assert.False(TableExists(DbCategoryIds.Common, "st_tenant"));

            var report = _initializer.UpgradeTables(new TableUpgradeRequest());

            Assert.True(report.Succeeded, string.Join("; ", report.Problems));
            Assert.Equal(companies, string.Join(',', report.TenantAssignments.Select(item => $"{item.CompanyId}={item.TenantId}")));
            Assert.Equal((tenants, companies), (Tenants(), Companies()));

            var again = _initializer.UpgradeTables(new TableUpgradeRequest());
            Assert.Empty(again.TenantAssignments);
            Assert.Equal((tenants, companies), (Tenants(), Companies()));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("The upgrade joins no company to a tenant that is in use under the company's id")]
        public void UpgradeTables_TenantInUse_ReportsProblem()
        {
            ArrangeVersionWithoutTenants();
            SetMultiTenant();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);
            Sql(DbCategoryIds.Common, "UPDATE st_company SET tenant_id = CASE sys_id WHEN 'b' THEN 'a' ELSE '' END");

            var report = _initializer.UpgradeTables(new TableUpgradeRequest());

            Assert.False(report.Succeeded);
            Assert.Contains("'a'", Assert.Single(report.Problems), StringComparison.Ordinal);
            Assert.Equal("a=,b=a", Companies());
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A deployment for one organization that has several tenants gets a problem and no assignment")]
        public void UpgradeTables_SeveralTenantsInSingleDeployment_ReportsProblem()
        {
            ArrangeVersionWithoutTenants();
            SetMultiTenant();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);
            var system = _access.GetSystemSettings();
            system.CommonConfiguration.IsMultiTenant = false;
            _access.SaveSystemSettings(system);
            Sql(DbCategoryIds.Common, "UPDATE st_company SET tenant_id = '' WHERE sys_id = 'a'");

            var report = _initializer.UpgradeTables(new TableUpgradeRequest());

            Assert.Contains("IsMultiTenant", Assert.Single(report.Problems), StringComparison.Ordinal);
            Assert.Equal("a=,b=b", Companies());
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Seeding for one organization uses its only tenant and can name the head company, but not a second one")]
        public void SeedAdministrator_SingleTenant()
        {
            SaveSqliteItems();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);

            var first = _initializer.SeedAdministrator(new AdministratorSeed { Password = "Long-Enough-1", CompanyId = "hq", IsHeadCompany = true });
            var second = _initializer.SeedAdministrator(new AdministratorSeed { Password = "Long-Enough-1", CompanyId = "sub" });

            Assert.Equal(("default", true), (first.TenantId, first.TenantCreated));
            Assert.Equal(("default", false), (second.TenantId, second.TenantCreated));
            Assert.Equal(("default=Default/hq", "hq=default,sub=default"), (Tenants(), Companies()));
            var error = Assert.Throws<InvalidOperationException>(() => _initializer.SeedAdministrator(
                new AdministratorSeed { Password = "Long-Enough-1", CompanyId = "third", IsHeadCompany = true }));
            Assert.Contains("'hq'", error.Message, StringComparison.Ordinal);
            Assert.Equal("hq=default,sub=default", Companies());
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Seeding a deployment for several organizations needs a tenant, adds it when it is missing, and moves no company")]
        public void SeedAdministrator_MultiTenant()
        {
            SaveSqliteItems();
            Assert.True(_initializer.UpgradeTables(new TableUpgradeRequest()).Succeeded);
            SetMultiTenant();
            AdministratorSeed Seed(string company, string tenant) => new()
            {
                Password = "Long-Enough-1",
                CompanyId = company,
                TenantId = tenant,
                TenantName = "Acme",
                IsHeadCompany = company == "hq",
            };

            Assert.ThrowsAny<Exception>(() => _initializer.SeedAdministrator(Seed("hq", string.Empty)));
            Assert.True(_initializer.SeedAdministrator(Seed("hq", "ACME")).TenantCreated);
            Assert.False(_initializer.SeedAdministrator(Seed("sub", "acme")).TenantCreated);
            // Running it again for a stored company needs no tenant, since the company names it.
            Assert.False(_initializer.SeedAdministrator(Seed("sub", string.Empty)).TenantCreated);

            Assert.Throws<InvalidOperationException>(() => _initializer.SeedAdministrator(Seed("sub", "other")));
            Assert.Equal(("acme=Acme/hq", "hq=acme,sub=acme"), (Tenants(), Companies()));
        }
    }
}
