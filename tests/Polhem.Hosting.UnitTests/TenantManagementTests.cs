using System.ComponentModel;
using Polhem.Business.System;
using Polhem.Core.Exceptions;
using Polhem.Db;
using Polhem.Db.CacheNotify;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Logging;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.Hosting.CacheNotify;
using Polhem.ObjectCaching;
using Polhem.ObjectCaching.Services;
using Polhem.Tests.Shared;

namespace Polhem.Hosting.UnitTests
{
    /// <summary>
    /// The operator's tenant actions over the real database: what they refuse, what they write to the audit trail, and how
    /// another server learns of a change.
    /// </summary>
    /// <remarks>
    /// Each test has two tenants and three companies of its own: <c>_hq</c> and <c>_sub</c> in <c>_tenant</c>, and
    /// <c>_other</c> in <c>_second</c>.
    /// </remarks>
    [Collection(CacheNotifyVersionsCollection.Name)]
    public sealed class TenantManagementTests : IClassFixture<SharedDbFixture>, IDisposable
    {
        private readonly SharedDbFixture _fx;
        private readonly string _commonId = TestDbConventions.GetDatabaseId(DatabaseType.SQLServer, DbCategoryIds.Common);
        private readonly string _tenant = NewId(), _second = NewId(), _hq = NewId(), _sub = NewId(), _other = NewId();
        private readonly Guid _account = Guid.NewGuid();

        public TenantManagementTests(SharedDbFixture fx) { _fx = fx; }

        private static string NewId() => "q" + Guid.NewGuid().ToString("N")[..8];

        private DbAccess Common => _fx.NewDbAccess(_commonId);

        private SystemBusinessObject Bo(bool isMultiTenant = true, params (Type ServiceType, object? Instance)[] overrides)
            => new(TestBusinessObjectContext.CreateWithOverrides(_fx,
                [(typeof(DeploymentTenancy), new DeploymentTenancy(isMultiTenant)), .. overrides]), Guid.Empty, SysProgIds.System, isLocalCall: true);

        private void Arrange()
        {
            foreach (string id in new[] { _hq, _sub, _other })
            {
                Run(Common, "INSERT INTO st_company (sys_rowid, sys_id, sys_name, company_database_id, number_formats_xml, default_currency, " +
                    "cash_rounding_xml, allowed_currencies_xml, enabled, sys_insert_time) VALUES ({0}, {1}, {1}, {2}, '', 'USD', '', '', 1, GETUTCDATE())",
                    Guid.NewGuid(), id, TestUsers.DefaultDatabaseId);
            }
            TestGroup.Form(Common, _tenant, _hq, _hq, _sub);
            TestGroup.Form(Common, _second, string.Empty, _other);
        }

        private void Grant(bool enabled)
            => Run(_fx.NewDbAccess(TestUsers.DefaultDatabaseId),
                "INSERT INTO st_user (sys_rowid, sys_company_id, sys_id, sys_name, password, email, note, enabled, sys_insert_time) " +
                "VALUES ({0}, {1}, {2}, {2}, '', '', '', 1, GETUTCDATE()); " +
                "INSERT INTO st_user_access (sys_rowid, sys_company_id, user_rowid, enabled) VALUES ({3}, {4}, {0}, {5})",
                _account, _hq, "granted", Guid.NewGuid(), _sub, enabled);

        public void Dispose()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(TestDbConventions.GetConnectionStringEnvVar(DatabaseType.SQLServer)))) { return; }
            var company = _fx.NewDbAccess(TestUsers.DefaultDatabaseId);
            Run(company, "DELETE FROM st_user_access WHERE user_rowid = {0}", _account);
            Run(company, "DELETE FROM st_user WHERE sys_rowid = {0}", _account);
            foreach (string id in new[] { _hq, _sub, _other })
            {
                Run(Common, "DELETE FROM st_company WHERE sys_id = {0}", id);
                _fx.GetRequiredService<ICompanyInfoService>().Remove(id);
            }
            TestGroup.Dissolve(Common, _tenant);
            TestGroup.Dissolve(Common, _second);
        }

        private static void Run(DbAccess dbAccess, string sql, params object[] values)
            => dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, values));

        private static string Refusal(Action call) => Assert.Throws<UserMessageException>(call).MessageKey;

        private TenantSummary Tenant(string tenantId)
            => Bo().ListTenants(new ListTenantsArgs()).Tenants.Single(tenant => tenant.TenantId == tenantId);

        private void SetHead(string tenantId, string headCompanyId)
            => Bo().SetTenantHeadCompany(new SetTenantHeadCompanyArgs { TenantId = tenantId, HeadCompanyId = headCompanyId });

        private void Move(string companyId, string tenantId)
            => Bo().SetCompanyTenant(new SetCompanyTenantArgs { CompanyId = companyId, TenantId = tenantId });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A tenant is added without companies and renamed, and an unacceptable id or name is refused")]
        public void AddAndRename_ValidateArguments()
        {
            string id = NewId();
            try
            {
                Assert.Equal(id, Bo().AddTenant(new AddTenantArgs { TenantId = $" {id.ToUpperInvariant()} ", TenantName = " Acme " }).TenantId);
                Assert.Equal(("Acme", string.Empty, 0), (Tenant(id).TenantName, Tenant(id).HeadCompanyId, Tenant(id).CompanyCount));
                Bo().RenameTenant(new RenameTenantArgs { TenantId = id, TenantName = "Acme Group" });
                Assert.Equal("Acme Group", Tenant(id).TenantName);

                Assert.Equal(PolhemMessages.TenantAlreadyExists, Refusal(() => Bo().AddTenant(new AddTenantArgs { TenantId = id, TenantName = "x" })));
                Assert.All(new[] { "", "a_b", new string('a', 11) }, bad =>
                    Assert.Equal(PolhemMessages.TenantInvalidId, Refusal(() => Bo().AddTenant(new AddTenantArgs { TenantId = bad, TenantName = "x" }))));
                Assert.All(new[] { " ", new string('n', 51) }, bad =>
                    Assert.Equal(PolhemMessages.TenantNameInvalid, Refusal(() => Bo().RenameTenant(new RenameTenantArgs { TenantId = id, TenantName = bad }))));
                Assert.Equal(PolhemMessages.TenantNotFound, Refusal(() => Bo().RenameTenant(new RenameTenantArgs { TenantId = "nosuch", TenantName = "x" })));
            }
            finally
            {
                TestGroup.Dissolve(Common, id);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The head company belongs to the tenant, and a company that is one stays until another is named")]
        public void HeadCompany_BelongsToTenant()
        {
            Arrange();

            Assert.Equal(PolhemMessages.TenantCompanyNotInTenant, Refusal(() => SetHead(_tenant, _other)));
            Assert.Equal(PolhemMessages.CompanyNotFound, Refusal(() => SetHead(_tenant, "nosuch")));
            Assert.Equal(PolhemMessages.TenantCompanyIsHead, Refusal(() => Move(_hq, _second)));
            Assert.Equal(PolhemMessages.TenantNotFound, Refusal(() => Move(_sub, "nosuch")));
            Assert.Equal(PolhemMessages.TenantRequired, Refusal(() => Move(_sub, " ")));
            Assert.Equal((_hq, 2), (Tenant(_tenant).HeadCompanyId, Tenant(_tenant).CompanyCount));

            SetHead(_tenant, string.Empty);
            Move(_hq, _second);
            SetHead(_second, _hq);

            Assert.Equal((string.Empty, 1), (Tenant(_tenant).HeadCompanyId, Tenant(_tenant).CompanyCount));
            Assert.Equal((_hq, 2), (Tenant(_second).HeadCompanyId, Tenant(_second).CompanyCount));
        }

        [DbTheory(DatabaseType.SQLServer)]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("A grant, also a disabled one, keeps the head company and the granted company where they are")]
        public void Changes_WithGrants_Refused(bool enabled)
        {
            Arrange();
            Grant(enabled);

            Assert.Equal(PolhemMessages.TenantGrantsExist, Refusal(() => SetHead(_tenant, _sub)));
            Assert.Equal(PolhemMessages.TenantGrantsExist, Refusal(() => SetHead(_tenant, string.Empty)));
            Assert.Equal(PolhemMessages.TenantGrantsExist, Refusal(() => Move(_sub, _second)));

            Assert.Equal((_hq, 2), (Tenant(_tenant).HeadCompanyId, Tenant(_tenant).CompanyCount));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A head company whose database does not answer keeps the tenant as it is")]
        public void Changes_HeadDatabaseUnavailable_Refused()
        {
            Arrange();
            Run(Common, "UPDATE st_company SET company_database_id = 'missing' WHERE sys_id = {0}", _hq);

            Assert.Equal(PolhemMessages.TenantHeadUnavailable, Refusal(() => SetHead(_tenant, _sub)));
            Assert.Equal(PolhemMessages.TenantHeadUnavailable, Refusal(() => Move(_sub, _second)));

            Assert.Equal((_hq, 2), (Tenant(_tenant).HeadCompanyId, Tenant(_tenant).CompanyCount));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A deployment for one organization adds no tenant and moves no company, and a new company of a shared one names an existing tenant")]
        public void Deployment_DecidesAboutTenants()
        {
            Arrange();

            Assert.Equal(PolhemMessages.TenantSingleOnly, Refusal(() => Bo(false).AddTenant(new AddTenantArgs { TenantId = NewId(), TenantName = "x" })));
            Assert.Equal(PolhemMessages.TenantSingleOnly, Refusal(() => Bo(false).SetCompanyTenant(new SetCompanyTenantArgs { CompanyId = _sub, TenantId = _second })));
            Assert.False(Bo(false).ListTenants(new ListTenantsArgs()).IsMultiTenant);

            AddCompanyArgs Company(string tenantId) => new()
            {
                CompanyId = NewId(),
                CompanyName = "New",
                CompanyDatabaseId = TestUsers.DefaultDatabaseId,
                TenantId = tenantId,
                AdministratorId = "admin",
                AdministratorPassword = "company pass phrase",
            };
            Assert.Equal(PolhemMessages.TenantRequired, Refusal(() => Bo().AddCompany(Company(" "))));
            Assert.Equal(PolhemMessages.TenantNotFound, Refusal(() => Bo().AddCompany(Company("nosuch"))));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A changed head company and a moved company reach another server with the next poll")]
        public void Changes_ReachOtherServer()
        {
            Arrange();
            var paths = new PathOptions { DefinePath = Path.GetTempPath() };
            var other = new CompanyInfoService(new CacheContainerService(new FileDefineStorage(paths), paths,
                "other_" + Guid.NewGuid().ToString("N"), _fx.GetRequiredService<ICacheDataSourceProvider>));
            var local = _fx.GetRequiredService<ICompanyInfoService>();
            var poller = new CacheNotifyPollSession(_commonId, _fx.GetRequiredService<ICacheNotifyReader>(), marginSeconds: 5);
            poller.Poll();
            static (bool, bool) Group(ICompanyInfoService service, string id) => (service.Get(id)!.IsInGroup, service.Get(id)!.IsHeadCompany);
            Assert.Equal((true, true), Group(other, _hq));
            Assert.Equal((true, false), Group(other, _sub));
            Assert.Equal((true, false), Group(local, _sub));

            SetHead(_tenant, _sub);

            Assert.Equal((true, true), Group(local, _sub));
            poller.Poll();
            Assert.Equal((true, false), Group(other, _hq));
            Assert.Equal((true, true), Group(other, _sub));

            Move(_hq, _second);

            Assert.Equal((false, false), Group(local, _hq));
            poller.Poll();
            Assert.Equal((false, false), Group(other, _hq));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Every tenant change writes an audit entry of its table")]
        public void Changes_WriteAudit()
        {
            Arrange();
            string id = NewId();
            var writer = new RecordingWriter();
            var bo = Bo(true, (typeof(AuditLogOptions), new AuditLogOptions { Enabled = true, ChangeEnabled = false }), (typeof(IAuditLogWriter), writer));
            try
            {
                bo.AddTenant(new AddTenantArgs { TenantId = id, TenantName = "Acme" });
                bo.RenameTenant(new RenameTenantArgs { TenantId = id, TenantName = "Acme Group" });
                bo.SetCompanyTenant(new SetCompanyTenantArgs { CompanyId = _other, TenantId = id });
                bo.SetTenantHeadCompany(new SetTenantHeadCompanyArgs { TenantId = id, HeadCompanyId = _other });

                Assert.Equal(
                    [("System.AddTenant", "st_tenant", id), ("System.RenameTenant", "st_tenant", id),
                        ("System.SetCompanyTenant", "st_company", _other), ("System.SetTenantHeadCompany", "st_tenant", id)],
                    writer.Changes.Select(entry => (entry.Source, entry.ChangeTableName, entry.RowKey)));
                Assert.Contains(_other, writer.Changes[3].ChangesXml, StringComparison.Ordinal);
            }
            finally
            {
                TestGroup.Dissolve(Common, id);
            }
        }

        private sealed class RecordingWriter : IAuditLogWriter
        {
            public List<ChangeAuditEntry> Changes { get; } = [];

            public void Write(AuditEntry entry)
            {
                if (entry is ChangeAuditEntry change) { Changes.Add(change); }
            }
        }
    }
}
