using System.ComponentModel;
using Polhem.Business.System;
using Polhem.Business.UnitTests.Fakes;
using Polhem.Core.Exceptions;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Tests.Shared;

namespace Polhem.Business.UnitTests
{
    /// <summary>
    /// Integration tests of the SystemBO session lifecycle with the company chosen at sign-in (ADR-012): a sign-in to
    /// the account's own company, a sign-in to another company through an enabled <c>st_user_access</c> grant, the
    /// refusals of a disabled grant and a disabled account, and Logout.
    /// </summary>
    /// <remarks>
    /// Signing in goes through <see cref="TestableSystemBusinessObject"/> so the tests do not depend on a stored
    /// password hash; the built-in credential check is covered by <c>SystemBusinessObjectAuthenticationTests</c>.
    /// The second company shares the seed company's database, which is how a group of companies keeps one account
    /// that works in several of them.
    /// </remarks>
    public class SystemBusinessObjectLifecycleTests : IClassFixture<SharedDbFixture>
    {
        private const string SeedCompanyId = SharedDatabaseState.SeedCompanyId;
        private static readonly string s_companyDbId = TestDbConventions.GetDatabaseId(DatabaseType.SQLServer, DbCategoryIds.Company);
        private readonly SharedDbFixture _fx;

        public SystemBusinessObjectLifecycleTests(SharedDbFixture fx) { _fx = fx; }

        private static string UniqueCompanyId() => "c" + Guid.NewGuid().ToString("N")[..9];

        private TestableSystemBusinessObject LoginBo()
            => new(TestBusinessObjectContext.Create(_fx), Guid.Empty, _ => (true, "ignored"));

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Signing in to the account's own company binds the session to it, and Logout removes the session")]
        public void Login_OwnCompany_BindsSessionAndLogoutRemovesIt()
        {
            var sessionService = _fx.GetRequiredService<ISessionInfoService>();

            var result = LoginBo().Login(new LoginArgs { CompanyId = SeedCompanyId, UserId = "001", Password = "pwd" });
            var session = sessionService.Get(result.AccessToken);
            Assert.NotNull(session);
            Assert.Equal(SeedCompanyId, session!.CompanyId);
            Assert.Equal(SeedCompanyId, session.OwnerCompanyId);

            var bo = new SystemBusinessObject(TestBusinessObjectContext.Create(_fx), result.AccessToken, SysProgIds.System);
            bo.Logout(new LogoutArgs());

            Assert.Null(sessionService.Get(result.AccessToken));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An account with an enabled grant signs in to the other company as a separate session, keeping its owner company")]
        public void Login_EnabledGrant_SignsInToOtherCompany()
        {
            var sessionService = _fx.GetRequiredService<ISessionInfoService>();
            WithGrantedCompany(grantEnabled: true, companyB =>
            {
                var inA = LoginBo().Login(new LoginArgs { CompanyId = SeedCompanyId, UserId = "001", Password = "pwd" });
                var inB = LoginBo().Login(new LoginArgs { CompanyId = companyB, UserId = "001", Password = "pwd" });
                try
                {
                    Assert.NotEqual(inA.AccessToken, inB.AccessToken);
                    Assert.Equal(companyB, inB.Company.CompanyId);
                    Assert.Equal(inA.UserRowId, inB.UserRowId);

                    var sessionB = sessionService.Get(inB.AccessToken);
                    Assert.Equal(companyB, sessionB!.CompanyId);
                    Assert.Equal(SeedCompanyId, sessionB.OwnerCompanyId);
                    // Each session keeps its own company; signing in to B does not move the session in A.
                    Assert.Equal(SeedCompanyId, sessionService.Get(inA.AccessToken)!.CompanyId);
                }
                finally
                {
                    sessionService.Remove(inA.AccessToken);
                    sessionService.Remove(inB.AccessToken);
                }
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A disabled grant refuses the sign-in to the other company with the invalid-credentials message")]
        public void Login_DisabledGrant_Throws()
            => WithGrantedCompany(grantEnabled: false, companyB =>
            {
                var ex = Assert.Throws<UserMessageException>(
                    () => LoginBo().Login(new LoginArgs { CompanyId = companyB, UserId = "001", Password = "pwd" }));
                Assert.Equal(PolhemMessages.LoginInvalidCredentials, ex.MessageKey);
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A stored grant lets nobody sign in to a company of another tenant, of a tenant that does not exist, or of none")]
        public void Login_GrantOutsideTenant_Throws()
            => WithGrantedCompany(grantEnabled: true, companyB =>
            {
                // The tenants of the two companies, each time: none, one of its own for the other company, and one that does not exist.
                var common = _fx.NewDbAccess(DbCategoryIds.Common);
                foreach (string tenantId in new[] { string.Empty, companyB, "nosuch" })
                {
                    if (tenantId == companyB) { TestGroup.Form(common, companyB, companyB); }
                    TestGroup.Move(common, companyB, tenantId);
                    var ex = Assert.Throws<UserMessageException>(
                        () => LoginBo().Login(new LoginArgs { CompanyId = companyB, UserId = "001", Password = "pwd" }));
                    Assert.Equal(PolhemMessages.LoginInvalidCredentials, ex.MessageKey);
                }
                TestGroup.Dissolve(common, companyB);
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A company without a grant does not let another company's account sign in")]
        public void Login_NoGrant_Throws()
            => WithCompany(companyB =>
            {
                var ex = Assert.Throws<UserMessageException>(
                    () => LoginBo().Login(new LoginArgs { CompanyId = companyB, UserId = "001", Password = "pwd" }));
                Assert.Equal(PolhemMessages.LoginInvalidCredentials, ex.MessageKey);
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A disabled account cannot sign in even when the authentication accepts it")]
        public void Login_DisabledAccount_Throws()
        {
            var connectionManager = _fx.GetRequiredService<IDbConnectionManager>();
            string userId = TestUsers.Create(connectionManager, "disabled");
            try
            {
                _fx.NewDbAccess(s_companyDbId).Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    "UPDATE st_user SET enabled = 0 WHERE sys_id = {0}", userId));

                var ex = Assert.Throws<UserMessageException>(
                    () => LoginBo().Login(new LoginArgs { CompanyId = SeedCompanyId, UserId = userId, Password = "pwd" }));
                Assert.Equal(PolhemMessages.LoginInvalidCredentials, ex.MessageKey);
            }
            finally
            {
                TestUsers.Delete(connectionManager, userId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("After Logout the access token resolves to no session, neither from the cache nor from st_session")]
        public void AfterLogout_TokenResolvesToNoSession()
        {
            var accessToken = LoginBo().Login(new LoginArgs { CompanyId = SeedCompanyId, UserId = "001", Password = "p" }).AccessToken;
            var bo = new SystemBusinessObject(TestBusinessObjectContext.Create(_fx), accessToken, SysProgIds.System);
            bo.Logout(new LogoutArgs());

            Assert.Null(_fx.GetRequiredService<ISessionInfoService>().Get(accessToken));
        }

        // A second company in the seed company's database, created in common and removed with its grant afterwards.
        private void WithCompany(Action<string> test)
        {
            var companyId = UniqueCompanyId();
            var common = _fx.NewDbAccess(DbCategoryIds.Common);
            var companyRowId = Guid.NewGuid();
            string tenantId = "t" + companyId[1..];
            // The seed company leads the tenant, which only one test at a time can have it do.
            using var held = TestGroup.HoldDatabase(DatabaseType.SQLServer);
            common.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                "INSERT INTO st_company (sys_rowid, sys_id, sys_name, company_database_id, number_formats_xml, default_currency, cash_rounding_xml, allowed_currencies_xml, enabled, sys_insert_time) " +
                "VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7}, 1, GETUTCDATE())",
                companyRowId, companyId, "Lifecycle B", s_companyDbId, string.Empty, "USD", string.Empty, string.Empty));
            try
            {
                TestGroup.Form(common, tenantId, SeedCompanyId, SeedCompanyId, companyId);
                test(companyId);
            }
            finally
            {
                _fx.NewDbAccess(s_companyDbId).Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    "DELETE FROM st_user_access WHERE sys_company_id = {0}", companyId));
                TestGroup.Dissolve(common, tenantId);
                common.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    "DELETE FROM st_company WHERE sys_rowid = {0}", companyRowId));
                _fx.GetRequiredService<ICompanyInfoService>().Remove(companyId);
                _fx.GetRequiredService<ICompanyInfoService>().Remove(SeedCompanyId);
            }
        }

        private void WithGrantedCompany(bool grantEnabled, Action<string> test)
            => WithCompany(companyId =>
            {
                var connectionManager = _fx.GetRequiredService<IDbConnectionManager>();
                var userRowId = TestUsers.GetRowId(connectionManager, "001");
                _fx.NewDbAccess(s_companyDbId).Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    "INSERT INTO st_user_access (sys_rowid, sys_company_id, user_rowid, enabled, sys_insert_time) " +
                    "VALUES ({0}, {1}, {2}, {3}, GETUTCDATE())",
                    Guid.NewGuid(), companyId, userRowId, grantEnabled));
                test(companyId);
            });
    }
}
