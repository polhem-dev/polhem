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
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;
using Polhem.Tests.Shared;

namespace Polhem.Hosting.UnitTests
{
    /// <summary>
    /// The operator's company actions over the real database: who may call them, what they refuse, and how a disabled
    /// company loses its sessions and its sign-in on two servers.
    /// </summary>
    /// <remarks>
    /// The second server is a cache container of its own over the same database, as in <see cref="SessionEndPropagationTests"/>.
    /// Each test adds its own company and deletes it in finally.
    /// </remarks>
    [Collection(CacheNotifyVersionsCollection.Name)]
    public class CompanyChangePropagationTests : IClassFixture<SharedDbFixture>
    {
        // The tests of the shared database have a tenant each, so the deployment serves several.
        private static readonly (Type, object?) s_tenancy = (typeof(DeploymentTenancy), new DeploymentTenancy(true));
        private const string Password = "company pass phrase";
        private static readonly string[] s_companyTables = ["st_role_grant", "st_user_role", "st_role", "st_user"];
        private readonly SharedDbFixture _fx;
        private readonly string _commonId = TestDbConventions.GetDatabaseId(DatabaseType.SQLServer, DbCategoryIds.Common);

        public CompanyChangePropagationTests(SharedDbFixture fx) { _fx = fx; }

        private static string NewCompanyId() => "p" + Guid.NewGuid().ToString("N")[..8];

        private IRepositoryFactory Repositories => _fx.GetRequiredService<IRepositoryFactory>();

        private SystemBusinessObject Host(params (Type ServiceType, object? Instance)[] overrides)
            => Bo(Guid.Empty, isLocalCall: true, overrides);

        private SystemBusinessObject Bo(Guid token, bool isLocalCall = false, params (Type ServiceType, object? Instance)[] overrides)
            => new(TestBusinessObjectContext.CreateWithOverrides(_fx, [s_tenancy, .. overrides]), token, SysProgIds.System, isLocalCall);

        private static AddCompanyArgs NewCompany(string companyId) => new()
        {
            CompanyId = companyId.ToUpperInvariant(),
            CompanyName = "Propagated",
            CompanyDatabaseId = TestUsers.DefaultDatabaseId,
            TenantId = companyId,
            AdministratorId = "admin",
            AdministratorName = "Administrator",
            AdministratorPassword = Password,
        };

        private Guid SignIn(string companyId, params (Type ServiceType, object? Instance)[] overrides)
            => Bo(Guid.Empty, false, overrides)
                .Login(new LoginArgs { CompanyId = companyId, UserId = "admin", Password = Password }).AccessToken;

        private void WithCompany(Action<string> test)
        {
            string id = NewCompanyId();
            try
            {
                AddTenant(id);
                Host().AddCompany(NewCompany(id));
                test(id);
            }
            finally
            {
                Delete(id);
            }
        }

        // Each company gets a tenant of its own with the same id, and no head company.
        private void AddTenant(string tenantId) => TestGroup.Form(_fx.NewDbAccess(_commonId), tenantId, string.Empty);

        private void Delete(string companyId)
        {
            Repositories.Create<ISessionRepository>().DeleteCompanySessions(companyId, _fx.GetRequiredService<ISessionInfoService>().RemoveByStorageKey);
            foreach (var table in s_companyTables)
                NonQuery(TestUsers.DefaultDatabaseId, $"DELETE FROM {table} WHERE sys_company_id = {{0}}", companyId);
            NonQuery(_commonId, "DELETE FROM st_company WHERE sys_id = {0}", companyId);
            TestGroup.Dissolve(_fx.NewDbAccess(_commonId), companyId);
            _fx.GetRequiredService<ICompanyInfoService>().Remove(companyId);
        }

        private void NonQuery(string databaseId, string sql, params object[] values)
            => _fx.NewDbAccess(databaseId).Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, values));

        private CompanySummary? Find(string companyId)
            => Host().ListCompanies(new ListCompaniesArgs()).Companies.SingleOrDefault(company => company.CompanyId == companyId);

        private static Action[] Calls(SystemBusinessObject bo, string companyId) =>
        [
            () => bo.ListCompanies(new ListCompaniesArgs()),
            () => bo.AddCompany(NewCompany(NewCompanyId())),
            () => bo.RenameCompany(new RenameCompanyArgs { CompanyId = companyId, CompanyName = "Taken over" }),
            () => bo.SetCompanyEnabled(new SetCompanyEnabledArgs { CompanyId = companyId, Enabled = false }),
        ];

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The administrator of a new company signs in with every action, and none of the company actions accepts that session, in process or remotely")]
        public void CompanyActions_CompanySession_Refused() => WithCompany(id =>
        {
            Guid token = SignIn(id);

            Assert.All([.. Calls(Bo(token), id), .. Calls(Bo(token, isLocalCall: true), id)], call =>
                Assert.Equal(PolhemMessages.OperatorSessionRequired, Assert.Throws<UserMessageException>(call).MessageKey));
            Assert.All(Calls(Bo(Guid.Empty), id), call => Assert.Throws<AuthenticationRequiredException>(call));
            Assert.All(Calls(Bo(Guid.NewGuid()), id), call => Assert.Throws<AuthenticationRequiredException>(call));

            var company = Find(id)!;
            Assert.Equal("Propagated", company.CompanyName);
            Assert.True(company.Enabled);
        });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A signed-in operator runs the company actions remotely")]
        public void CompanyActions_OperatorSession_Run()
        {
            string operatorId = "cp" + Guid.NewGuid().ToString("N")[..16];
            string id = NewCompanyId();
            try
            {
                Host().AddOperator(new AddOperatorArgs { OperatorId = operatorId, OperatorName = "Ops", Password = Password });
                var bo = Bo(Bo(Guid.Empty).OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password }).AccessToken);

                Assert.Equal(id, bo.AddTenant(new AddTenantArgs { TenantId = id.ToUpperInvariant(), TenantName = "Tenant" }).TenantId);
                Assert.Equal(id, bo.AddCompany(NewCompany(id)).CompanyId);
                bo.RenameCompany(new RenameCompanyArgs { CompanyId = id, CompanyName = " Renamed " });
                bo.SetCompanyEnabled(new SetCompanyEnabledArgs { CompanyId = id, Enabled = false });

                var list = bo.ListCompanies(new ListCompaniesArgs());
                var company = Assert.Single(list.Companies, company => company.CompanyId == id);
                Assert.Equal("Renamed", company.CompanyName);
                Assert.False(company.Enabled);
                Assert.Equal((id, false), (company.TenantId, company.IsHeadCompany));
                Assert.True(list.IsMultiTenant);
                Assert.Contains(TestUsers.DefaultDatabaseId, list.AvailableDatabaseIds);
            }
            finally
            {
                Delete(id);
                if (Repositories.Create<IOperatorRepository>().FindById(operatorId) is { } account)
                    Repositories.Create<ISessionRepository>().DeleteOperatorSessions(account.RowId, string.Empty, _ => { });
                NonQuery(_commonId, "DELETE FROM st_operator WHERE sys_id = {0}", operatorId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Disabling a company ends its sessions and refuses its sign-in here at once and on another server after a poll, and enabling lets it sign in again")]
        public void SetCompanyEnabled_Disabled_EndsSessionsAndSignInOnBothServers() => WithCompany(id =>
        {
            var paths = new PathOptions { DefinePath = Path.GetTempPath() };
            var container = new CacheContainerService(new FileDefineStorage(paths), paths,
                "other_" + Guid.NewGuid().ToString("N"), _fx.GetRequiredService<ICacheDataSourceProvider>);
            var otherSessions = new SessionInfoService(container);
            var otherCompanies = new CompanyInfoService(container);
            var poller = new CacheNotifyPollSession(_commonId, _fx.GetRequiredService<ICacheNotifyReader>(), marginSeconds: 5);
            poller.Poll();
            Guid first = SignIn(id), second = SignIn(id);
            Guid kept = SignInSeedCompany();
            var localSessions = _fx.GetRequiredService<ISessionInfoService>();
            try
            {
                Assert.NotNull(otherSessions.Get(first));
                Assert.NotNull(otherSessions.Get(kept));
                Assert.NotNull(otherCompanies.Get(id));

                Host().SetCompanyEnabled(new SetCompanyEnabledArgs { CompanyId = id, Enabled = false });

                Assert.Null(localSessions.Get(first));
                Assert.Null(localSessions.Get(second));
                Assert.NotNull(localSessions.Get(kept));
                Assert.Throws<UserMessageException>(() => SignIn(id));
                Assert.NotNull(otherCompanies.Get(id)); // Not polled yet, which also shows the caches are separate.
                poller.Poll();
                Assert.Null(otherSessions.Get(first));
                Assert.Null(otherCompanies.Get(id));
                Assert.NotNull(otherSessions.Get(kept));

                Host().SetCompanyEnabled(new SetCompanyEnabledArgs { CompanyId = id, Enabled = true });

                Assert.NotEqual(Guid.Empty, SignIn(id));
                poller.Poll();
                Assert.NotNull(otherCompanies.Get(id));
            }
            finally
            {
                Repositories.Create<ISessionRepository>().DeleteSession(kept);
                localSessions.Remove(kept);
            }
        });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A sign-in on a server that still caches a disabled company as enabled is refused and leaves no session behind")]
        public void Login_StaleCompanyCache_RefusedWithoutSession() => WithCompany(id =>
        {
            var stale = new StaleCompanies(_fx.GetRequiredService<ICompanyInfoService>().Get(id)!);
            Host().SetCompanyEnabled(new SetCompanyEnabledArgs { CompanyId = id, Enabled = false });

            Assert.Throws<UserMessageException>(() => SignIn(id, (typeof(ICompanyInfoService), stale)));

            Assert.True(stale.Reads > 0);
            Assert.Equal(0, Convert.ToInt32(_fx.NewDbAccess(_commonId).Execute(new DbCommandSpec(DbCommandKind.Scalar,
                "SELECT COUNT(*) FROM st_session WHERE company_id = {0}", id)).Scalar, System.Globalization.CultureInfo.InvariantCulture));
        });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The head company of a tenant can be disabled, which ends its sessions")]
        public void SetCompanyEnabled_HeadCompany_Disables() => WithCompany(id =>
        {
            Host().SetTenantHeadCompany(new SetTenantHeadCompanyArgs { TenantId = id, HeadCompanyId = id });
            Guid token = SignIn(id);

            Host().SetCompanyEnabled(new SetCompanyEnabledArgs { CompanyId = id.ToUpperInvariant(), Enabled = false });

            var company = Find(id)!;
            Assert.Equal((false, true), (company.Enabled, company.IsHeadCompany));
            Assert.Null(_fx.GetRequiredService<ISessionInfoService>().Get(token));
        });

        public static TheoryData<string, string, string, string, string, string, string> InvalidCompanies => new()
        {
            { "", "Name", "", "admin", "Administrator", Password, PolhemMessages.CompanyInvalidId },
            { "a_b", "Name", "", "admin", "Administrator", Password, PolhemMessages.CompanyInvalidId },
            { "*", "Name", "", "admin", "Administrator", Password, PolhemMessages.CompanyInvalidId },
            { "new", " ", "", "admin", "Administrator", Password, PolhemMessages.CompanyNameInvalid },
            { "new", new string('n', 51), "", "admin", "Administrator", Password, PolhemMessages.CompanyNameInvalid },
            { "new", "Name", "", " ", "Administrator", Password, PolhemMessages.CompanyAdministratorIdInvalid },
            { "new", "Name", "", "admin", new string('n', 21), Password, PolhemMessages.CompanyAdministratorNameTooLong },
            { "new", "Name", "", "admin", "Administrator", "secret7", PolhemMessages.PasswordLength },
            { "new", "Name", "common", "admin", "Administrator", Password, PolhemMessages.CompanyDatabaseNotAvailable },
            { SharedDatabaseState.SeedCompanyId, "Name", "", "admin", "Administrator", Password, PolhemMessages.CompanyAlreadyExists },
        };

        [DbTheory(DatabaseType.SQLServer)]
        [MemberData(nameof(InvalidCompanies))]
        [DisplayName("AddCompany refuses an unacceptable argument with its reason and never names the password")]
        public void AddCompany_InvalidArgument_Refused(string companyId, string companyName, string databaseId,
            string administratorId, string administratorName, string password, string messageKey)
        {
            var ex = Assert.Throws<UserMessageException>(() => Host().AddCompany(new AddCompanyArgs
            {
                CompanyId = companyId,
                CompanyName = companyName,
                CompanyDatabaseId = databaseId.Length == 0 ? TestUsers.DefaultDatabaseId : databaseId,
                AdministratorId = administratorId,
                AdministratorName = administratorName,
                AdministratorPassword = password,
                TenantId = "nosuch",
            }));

            Assert.Equal(messageKey, ex.MessageKey);
            Assert.DoesNotContain(password, ex.ToString(), StringComparison.Ordinal);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Renaming or disabling a company that does not exist is refused")]
        public void ChangeCompany_Unknown_Refused()
        {
            string id = NewCompanyId();
            Assert.Equal(PolhemMessages.CompanyNotFound, Assert.Throws<UserMessageException>(
                () => Host().RenameCompany(new RenameCompanyArgs { CompanyId = id, CompanyName = "x" })).MessageKey);
            Assert.Equal(PolhemMessages.CompanyNotFound, Assert.Throws<UserMessageException>(
                () => Host().SetCompanyEnabled(new SetCompanyEnabledArgs { CompanyId = id })).MessageKey);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Adding, renaming and disabling a company each write an audit entry, and none holds the password or its hash")]
        public void CompanyActions_WriteAuditWithoutPassword()
        {
            string id = NewCompanyId();
            var writer = new RecordingWriter();
            var bo = Host((typeof(AuditLogOptions), new AuditLogOptions { Enabled = true, ChangeEnabled = false }), (typeof(IAuditLogWriter), writer));
            try
            {
                AddTenant(id);
                bo.AddCompany(NewCompany(id));
                bo.RenameCompany(new RenameCompanyArgs { CompanyId = id, CompanyName = "Renamed" });
                bo.SetCompanyEnabled(new SetCompanyEnabledArgs { CompanyId = id, Enabled = false });

                Assert.Equal(["System.AddCompany", "System.RenameCompany", "System.SetCompanyEnabled"], writer.Changes.Select(entry => entry.Source));
                Assert.All(writer.Changes, entry =>
                {
                    Assert.Equal("st_company", entry.ChangeTableName);
                    Assert.Equal(id, entry.RowKey);
                    Assert.DoesNotContain(Password, entry.ChangesXml, StringComparison.Ordinal);
                    Assert.DoesNotContain("password", entry.ChangesXml, StringComparison.OrdinalIgnoreCase);
                });
                Assert.Contains("admin", writer.Changes[0].ChangesXml, StringComparison.Ordinal);
            }
            finally
            {
                Delete(id);
            }
        }

        private Guid SignInSeedCompany()
        {
            string companyId = SharedDatabaseState.SeedCompanyId;
            var account = Repositories.Create<ICompanyUserRepository>()
                .FindAccount(_fx.GetRequiredService<ICompanyInfoService>().Get(companyId)!.CompanyDatabaseId, companyId, "001")!;
            var seed = new SessionUser
            {
                AccessToken = Guid.NewGuid(),
                UserId = "001",
                UserName = "001",
                EndTime = DateTime.UtcNow.AddHours(1),
                CompanyId = companyId,
                OwnerCompanyId = companyId,
                UserRowId = account.RowId,
            };
            Repositories.Create<ISessionRepository>().InsertSession(seed);
            return seed.AccessToken;
        }

        /// <summary>A company cache another server has not refreshed yet.</summary>
        private sealed class StaleCompanies(CompanyInfo company) : ICompanyInfoService
        {
            public int Reads { get; private set; }

            public CompanyInfo? Get(string companyId)
            {
                Reads++;
                return string.Equals(companyId, company.CompanyId, StringComparison.OrdinalIgnoreCase) ? company : null;
            }

            public void Set(CompanyInfo companyInfo) => throw new NotSupportedException();
            public void Remove(string companyId) { }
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
