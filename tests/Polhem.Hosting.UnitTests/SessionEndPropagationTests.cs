using System.ComponentModel;
using Polhem.Business.Form;
using Polhem.Business.Permission;
using Polhem.Business.System;
using Polhem.Business.Validator;
using Polhem.Core.Exceptions;
using Polhem.Core.Security;
using Polhem.Db;
using Polhem.Db.CacheNotify;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Security;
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
    /// Two servers over one database, each with a session cache of its own: a session ended on the first is refused by
    /// the second once it polls.
    /// </summary>
    /// <remarks>
    /// The first server is the fixture. The second is a cache container under another prefix that reads the same database,
    /// with a poll session of its own. The versions a poll publishes are process-wide, so the first server would see them
    /// as well; it never needs them, because it drops the session itself.
    /// </remarks>
    [Collection(CacheNotifyVersionsCollection.Name)]
    public class SessionEndPropagationTests : IClassFixture<SharedDbFixture>
    {
        private const string Password = "operator pass phrase";
        private const string CompanyId = SharedDatabaseState.SeedCompanyId;

        private readonly SharedDbFixture _fx;
        private readonly string _commonId = TestDbConventions.GetDatabaseId(DatabaseType.SQLServer, DbCategoryIds.Common);

        public SessionEndPropagationTests(SharedDbFixture fx) { _fx = fx; }

        /// <summary>A server that shares the database with the fixture and nothing else.</summary>
        private sealed class OtherServer
        {
            private readonly CacheNotifyPollSession _poller;
            private readonly AccessTokenValidator _validator;

            public OtherServer(SharedDbFixture fx, string databaseId, ICacheDataSourceProvider? dataSource = null)
            {
                var paths = new PathOptions { DefinePath = Path.GetTempPath() };
                var container = new CacheContainerService(new FileDefineStorage(paths), paths,
                    "other_" + Guid.NewGuid().ToString("N"), () => dataSource ?? fx.GetRequiredService<ICacheDataSourceProvider>());
                Sessions = new SessionInfoService(container);
                Providers = new IdentityProviderService(container);
                _validator = new AccessTokenValidator(Sessions, new OperatorInfoService(container));
                _poller = new CacheNotifyPollSession(databaseId, fx.GetRequiredService<ICacheNotifyReader>(), marginSeconds: 5);
                _poller.Poll();
            }

            public SessionInfoService Sessions { get; }

            public IdentityProviderService Providers { get; }

            public void Poll() => _poller.Poll();

            public bool Accepts(Guid accessToken)
            {
                try { return _validator.Validate(accessToken); }
                catch (AuthenticationRequiredException) { return false; }
            }
        }

        /// <summary>Runs one action the first time a session is loaded, after the seed was read.</summary>
        private sealed class InterruptedDataSource(ICacheDataSourceProvider inner) : ICacheDataSourceProvider
        {
            public Action? AfterRead { get; set; }

            public SessionInfo? GetSessionInfo(Guid accessToken)
            {
                var session = inner.GetSessionInfo(accessToken);
                var action = AfterRead;
                AfterRead = null;
                action?.Invoke();
                return session;
            }

            public OperatorInfo? GetOperatorInfo(Guid rowId) => inner.GetOperatorInfo(rowId);
            public IdentityProviderSet GetIdentityProviders(string scope) => inner.GetIdentityProviders(scope);
            public CompanyInfo? GetCompanyInfo(string companyId) => inner.GetCompanyInfo(companyId);
            public CompanyRolePermissions? GetCompanyRolePermissions(string companyId) => inner.GetCompanyRolePermissions(companyId);
            public Polhem.Definition.Organization.DepartmentTree? GetDepartmentTree(string companyId) => inner.GetDepartmentTree(companyId);
            public Polhem.Definition.Logging.CompanyAuditRules? GetCompanyAuditRules(string companyId) => inner.GetCompanyAuditRules(companyId);
            public ApiKeyInfo? GetApiKey(string sysId) => inner.GetApiKey(sysId);
            public ApiKeyGateState GetApiKeyGateState() => inner.GetApiKeyGateState();
        }

        private ISessionRepository Repository => _fx.GetRequiredService<IRepositoryFactory>().Create<ISessionRepository>();

        private ISessionInfoService LocalSessions => _fx.GetRequiredService<ISessionInfoService>();

        private bool LocalAccepts(Guid accessToken)
        {
            try { return _fx.GetRequiredService<IAccessTokenValidator>().Validate(accessToken); }
            catch (AuthenticationRequiredException) { return false; }
        }

        private SystemBusinessObject NewBo(Guid accessToken = default, bool isLocalCall = false)
            => new(TestBusinessObjectContext.Create(_fx), accessToken, SysProgIds.System, isLocalCall);

        /// <summary>Stores a session of the seeded account, which either server rebuilds on its first request.</summary>
        private Guid StoreSeedUserSession()
        {
            var company = _fx.GetRequiredService<ICompanyInfoService>().Get(CompanyId)!;
            var account = _fx.GetRequiredService<IRepositoryFactory>().Create<ICompanyUserRepository>()
                .FindAccount(company.CompanyDatabaseId, CompanyId, "001")!;
            return Store(account.RowId, CompanyId);
        }

        private Guid Store(Guid userRowId, string companyId)
        {
            var seed = new SessionUser
            {
                AccessToken = Guid.NewGuid(),
                UserId = "001",
                UserName = "001",
                EndTime = DateTime.UtcNow.AddHours(1),
                CompanyId = companyId,
                OwnerCompanyId = companyId,
                UserRowId = userRowId,
            };
            Repository.InsertSession(seed);
            return seed.AccessToken;
        }

        /// <summary>
        /// Stores a session of an account that exists in no company and puts it in both caches, so that its company
        /// needs no setup. Once dropped it cannot be rebuilt.
        /// </summary>
        private Guid StoreAndCache(OtherServer other, Guid userRowId, string companyId)
        {
            Guid accessToken = Store(userRowId, companyId);
            foreach (var sessions in new[] { LocalSessions, other.Sessions })
            {
                sessions.Set(new SessionInfo
                {
                    AccessToken = accessToken,
                    UserId = "001",
                    ExpiredAt = DateTime.UtcNow.AddHours(1),
                    CompanyScope = new SessionCompanyScope(companyId, string.Empty, [], userRowId, Guid.Empty, Guid.Empty),
                });
            }
            return accessToken;
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Signing out on one server ends the session on the other after a poll, and leaves another session of the account alone")]
        public void Logout_OtherServer_RefusesAfterPoll()
        {
            var other = new OtherServer(_fx, _commonId);
            Guid ended = StoreSeedUserSession();
            Guid kept = StoreSeedUserSession();
            try
            {
                Assert.True(other.Accepts(ended));
                Assert.True(other.Accepts(kept));
                var keptInstance = other.Sessions.Get(kept);

                NewBo(ended).Logout(new LogoutArgs());

                Assert.False(LocalAccepts(ended));
                Assert.True(other.Accepts(ended)); // Not polled yet, which also shows the caches are separate.
                other.Poll();
                Assert.False(other.Accepts(ended));
                Assert.Same(keptInstance, other.Sessions.Get(kept));

                // The next poll reads the same rows again and must not bring the session back.
                other.Poll();
                Assert.False(other.Accepts(ended));
            }
            finally
            {
                Repository.DeleteSession(ended);
                Repository.DeleteSession(kept);
            }
        }

        [DbTheory(DatabaseType.SQLServer)]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("A session loaded while another server ends it does not stay cached")]
        public void Logout_WhileOtherServerLoads_DoesNotStayCached(bool polledDuringLoad)
        {
            var dataSource = new InterruptedDataSource(_fx.GetRequiredService<ICacheDataSourceProvider>());
            var other = new OtherServer(_fx, _commonId, dataSource);
            Guid accessToken = StoreSeedUserSession();
            dataSource.AfterRead = () =>
            {
                Repository.DeleteSession(accessToken);
                if (polledDuringLoad) { other.Poll(); }
            };

            Assert.NotNull(other.Sessions.Get(accessToken)); // The seed was read before the session ended.
            if (!polledDuringLoad) { other.Poll(); }

            Assert.False(other.Accepts(accessToken));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Ending an account's sessions ends them in every company on both servers, and no other account's")]
        public void DeleteUserSessions_OtherServer_RefusesAfterPoll()
        {
            var other = new OtherServer(_fx, _commonId);
            Guid account = Guid.NewGuid(), otherAccount = Guid.NewGuid();
            Guid first = StoreAndCache(other, account, "propa");
            Guid second = StoreAndCache(other, account, "propb");
            Guid kept = StoreAndCache(other, otherAccount, "propa");
            try
            {
                Repository.DeleteUserSessions(account, LocalSessions.RemoveByStorageKey);

                Assert.False(LocalAccepts(first));
                Assert.False(LocalAccepts(second));
                Assert.True(LocalAccepts(kept));
                Assert.True(other.Accepts(first));
                other.Poll();
                Assert.False(other.Accepts(first));
                Assert.False(other.Accepts(second));
                Assert.True(other.Accepts(kept));
            }
            finally
            {
                Repository.DeleteUserSessions(account, _ => { });
                Repository.DeleteUserSessions(otherAccount, _ => { });
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Ending an account's sessions in one company leaves its session in another company and other accounts alone")]
        public void DeleteUserSessions_OneCompany_OtherServer_RefusesAfterPoll()
        {
            var other = new OtherServer(_fx, _commonId);
            Guid account = Guid.NewGuid(), otherAccount = Guid.NewGuid();
            Guid ended = StoreAndCache(other, account, "propa");
            Guid otherCompany = StoreAndCache(other, account, "propb");
            Guid otherUser = StoreAndCache(other, otherAccount, "propa");
            try
            {
                Repository.DeleteUserSessions(account, "PROPA", LocalSessions.RemoveByStorageKey);

                Assert.False(LocalAccepts(ended));
                other.Poll();
                Assert.False(other.Accepts(ended));
                foreach (var kept in new[] { otherCompany, otherUser })
                {
                    Assert.True(LocalAccepts(kept));
                    Assert.True(other.Accepts(kept));
                }
            }
            finally
            {
                Repository.DeleteUserSessions(account, _ => { });
                Repository.DeleteUserSessions(otherAccount, _ => { });
            }
        }

        [DbTheory(DatabaseType.SQLServer)]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("Disabling an operator or resetting its password ends its sessions on the other server, and no other operator's")]
        public void EndOperator_OtherServer_RefusesAfterPoll(bool disable)
        {
            WithOperators((operatorId, otherId) =>
            {
                var other = new OtherServer(_fx, _commonId);
                Guid ended = SignIn(operatorId);
                Guid kept = SignIn(otherId);
                Assert.True(other.Accepts(ended));
                Assert.True(other.Accepts(kept));

                var bo = NewBo(isLocalCall: true);
                if (disable) { bo.DisableOperator(new DisableOperatorArgs { OperatorId = operatorId }); }
                else { bo.ResetOperatorPassword(new ResetOperatorPasswordArgs { OperatorId = operatorId, Password = Password + " new" }); }

                Assert.False(LocalAccepts(ended));
                Assert.True(other.Accepts(ended));
                other.Poll();
                Assert.Null(other.Sessions.Get(ended)); // Announced by itself, not only refused by the operator's stamp.
                Assert.False(other.Accepts(ended));
                Assert.True(other.Accepts(kept));
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An operator who changes the password keeps the calling session on both servers and loses the others")]
        public void ChangeOperatorPassword_OtherServer_KeepsCallingSession()
        {
            WithOperators((operatorId, _) =>
            {
                var other = new OtherServer(_fx, _commonId);
                Guid calling = SignIn(operatorId);
                Guid ended = SignIn(operatorId);
                Assert.True(other.Accepts(calling));
                Assert.True(other.Accepts(ended));

                NewBo(calling).ChangeOperatorPassword(new ChangeOperatorPasswordArgs
                {
                    CurrentPassword = Password,
                    NewPassword = Password + " new",
                });
                other.Poll();

                Assert.True(LocalAccepts(calling));
                Assert.True(other.Accepts(calling));
                Assert.False(LocalAccepts(ended));
                Assert.False(other.Accepts(ended));
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An operator who unlinks an identity keeps the calling session on both servers and loses the others")]
        public void UnlinkOperatorIdentity_OtherServer_KeepsCallingSession()
        {
            WithOperators((operatorId, _) =>
            {
                var factory = _fx.GetRequiredService<IRepositoryFactory>();
                Guid rowId = factory.Create<IOperatorRepository>().FindById(operatorId)!.RowId;
                var identities = factory.Create<IOperatorIdentityRepository>();
                var link = identities.Link(rowId, "https://login.example.com", Guid.NewGuid().ToString("N"), "Pat");
                try
                {
                    var other = new OtherServer(_fx, _commonId);
                    Guid calling = SignIn(operatorId), ended = SignIn(operatorId);
                    Assert.True(other.Accepts(calling));
                    Assert.True(other.Accepts(ended));

                    NewBo(calling).UnlinkOperatorIdentity(new UnlinkOperatorIdentityArgs { IdentityRowId = link.RowId, CurrentPassword = Password });

                    Assert.False(LocalAccepts(ended));
                    Assert.True(other.Accepts(ended));
                    other.Poll();
                    Assert.False(other.Accepts(ended));
                    Assert.True(LocalAccepts(calling));
                    Assert.True(other.Accepts(calling));
                }
                finally
                {
                    identities.UnlinkAll(rowId);
                }
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A provider disabled on one server is disabled on the other after a poll")]
        public void DisableIdentityProvider_OtherServer_SeesItAfterPoll()
        {
            var providers = _fx.GetRequiredService<IRepositoryFactory>().Create<IIdentityProviderRepository>();
            string id = "s" + Guid.NewGuid().ToString("N")[..16];
            try
            {
                providers.Insert(new IdentityProviderInfo { ProviderId = id, ProviderName = "Corp", Issuer = "https://login.example.com", ClientId = "c", ProtectedClientSecret = "enc:x", Enabled = true });
                var other = new OtherServer(_fx, _commonId);
                Assert.NotNull(other.Providers.Get(IdentityProviderSet.OperatorScope).FindEnabled(id));

                NewBo(isLocalCall: true).SetIdentityProviderEnabled(new SetIdentityProviderEnabledArgs { ProviderId = id, Enabled = false });

                Assert.NotNull(other.Providers.Get(IdentityProviderSet.OperatorScope).FindEnabled(id));
                other.Poll();
                Assert.Null(other.Providers.Get(IdentityProviderSet.OperatorScope).FindEnabled(id));
            }
            finally
            {
                _fx.NewDbAccess(_commonId).Execute(new DbCommandSpec(DbCommandKind.NonQuery, "DELETE FROM st_identity_provider WHERE sys_id = {0}", id));
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A company account that changes the password keeps the calling session on both servers and loses the others")]
        public void ChangePassword_OtherServer_KeepsCallingSession()
        {
            var connections = _fx.GetRequiredService<Polhem.Db.Manager.IDbConnectionManager>();
            string userId = TestUsers.Create(connections, "prop");
            Guid rowId = TestUsers.GetRowId(connections, userId);
            try
            {
                TestUsers.SetPasswordHash(connections, userId, PasswordHasher.HashPassword(Password));
                var login = new LoginArgs { CompanyId = CompanyId, UserId = userId, Password = Password };
                Guid calling = NewBo().Login(login).AccessToken, ended = NewBo().Login(login).AccessToken;
                var other = new OtherServer(_fx, _commonId);
                Assert.True(other.Accepts(calling));
                Assert.True(other.Accepts(ended));

                NewBo(calling).ChangePassword(new ChangePasswordArgs { CurrentPassword = Password, NewPassword = Password + " new" });
                other.Poll();

                Assert.True(LocalAccepts(calling));
                Assert.True(other.Accepts(calling));
                other.Sessions.Remove(calling);
                Assert.True(other.Accepts(calling));
                Assert.False(LocalAccepts(ended));
                Assert.False(other.Accepts(ended));
            }
            finally
            {
                Repository.DeleteUserSessions(rowId, LocalSessions.RemoveByStorageKey);
                TestUsers.Delete(connections, userId);
            }
        }

        [DbTheory(DatabaseType.SQLServer)]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("Shutting a head-company account out of a company, by either side, ends its session there on the other server and keeps the one elsewhere")]
        public void CompanyAccessEnded_OtherServer_RefusesAfterPoll(bool byHeadCompany)
        {
            const string OtherCompany = "propb";
            string head = "hq" + Guid.NewGuid().ToString("N")[..8], databaseId = TestDbConventions.GetDatabaseId(DatabaseType.SQLServer, DbCategoryIds.Company);
            Guid account = Guid.NewGuid();
            var company = _fx.NewDbAccess(databaseId);
            void Run(DbAccess dbAccess, string sql, params object[] values) => dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, values));
            Run(_fx.NewDbAccess(_commonId), "INSERT INTO st_company (sys_rowid, sys_id, sys_name, company_database_id, number_formats_xml, default_currency, cash_rounding_xml, allowed_currencies_xml, enabled, sys_insert_time) " +
                "VALUES ({0}, {1}, {1}, {2}, '', 'USD', '', '', 1, GETUTCDATE())", Guid.NewGuid(), head, databaseId);
            // The seed company joins the tenant, which only one test at a time can have it do.
            using var held = TestGroup.HoldDatabase(DatabaseType.SQLServer);
            TestGroup.Form(_fx.NewDbAccess(_commonId), head, head, head, CompanyId);
            _fx.GetRequiredService<ICompanyInfoService>().Remove(CompanyId);
            Run(company, "INSERT INTO st_user (sys_rowid, sys_company_id, sys_id, sys_name, password, email, note, time_zone, culture) VALUES ({0}, {1}, {1}, {1}, '', '', '', '', '')", account, head);
            Run(company, "INSERT INTO st_user_access (sys_rowid, sys_company_id, user_rowid, enabled) VALUES ({0}, {1}, {2}, 1)", Guid.NewGuid(), CompanyId, account);
            Guid caller = Guid.NewGuid();
            LocalSessions.Set(new SessionInfo
            {
                AccessToken = caller, UserId = "admin", ExpiredAt = DateTime.UtcNow.AddHours(1),
                CompanyScope = new SessionCompanyScope(byHeadCompany ? head : CompanyId, string.Empty, [], Guid.NewGuid(), Guid.Empty, Guid.Empty),
            });
            try
            {
                var other = new OtherServer(_fx, _commonId);
                Guid ended = StoreAndCache(other, account, CompanyId), kept = StoreAndCache(other, account, OtherCompany);
                var bo = new UserBusinessObject(TestBusinessObjectContext.CreateWithOverrides(_fx,
                    PermitAllPermissions.Overrides(_fx, SysProgIds.User)),
                    caller, SysProgIds.User);

                if (byHeadCompany) { bo.SetCompanyAccess(new SetCompanyAccessArgs { RowId = account, RemovedCompanyIds = [CompanyId] }); }
                else { bo.SetGroupAccountEnabled(new SetGroupAccountEnabledArgs { RowId = account, Enabled = false }); }

                Assert.False(LocalAccepts(ended));
                other.Poll();
                Assert.False(other.Accepts(ended));
                Assert.True(other.Accepts(kept));
            }
            finally
            {
                Repository.DeleteUserSessions(account, LocalSessions.RemoveByStorageKey);
                LocalSessions.Remove(caller);
                Run(company, "DELETE FROM st_user_access WHERE user_rowid = {0}", account);
                Run(company, "DELETE FROM st_user WHERE sys_rowid = {0}", account);
                TestGroup.Dissolve(_fx.NewDbAccess(_commonId), head);
                Run(_fx.NewDbAccess(_commonId), "DELETE FROM st_company WHERE sys_id = {0}", head);
                _fx.GetRequiredService<ICompanyInfoService>().Remove(CompanyId);
                _fx.GetRequiredService<ICompanyInfoService>().Remove(head);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The announcement of an ended session carries the storage key and never the token")]
        public void Logout_Announcement_HoldsNoToken()
        {
            Guid accessToken = StoreSeedUserSession();
            NewBo(accessToken).Logout(new LogoutArgs());

            string storageKey = AccessTokenHasher.ComputeStorageKey(accessToken).ToString("N");
            Assert.Equal(1, CountAnnouncements(storageKey));
            Assert.Equal(0, CountAnnouncements(accessToken.ToString("N")));
            Assert.Equal(0, CountAnnouncements(accessToken.ToString("D")));
        }

        private int CountAnnouncements(string text)
            => Convert.ToInt32(_fx.NewDbAccess(_commonId).Execute(new DbCommandSpec(DbCommandKind.Scalar,
                "SELECT COUNT(*) FROM st_cache_notify WHERE cache_key LIKE {0}", "%" + text + "%")).Scalar,
                global::System.Globalization.CultureInfo.InvariantCulture);

        private Guid SignIn(string operatorId)
            => NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password }).AccessToken;

        private void WithOperators(Action<string, string> test)
        {
            string[] ids = ["sp" + Guid.NewGuid().ToString("N")[..16], "sp" + Guid.NewGuid().ToString("N")[..16]];
            var operators = _fx.GetRequiredService<IRepositoryFactory>().Create<IOperatorRepository>();
            try
            {
                foreach (string id in ids)
                    NewBo(isLocalCall: true).AddOperator(new AddOperatorArgs { OperatorId = id, OperatorName = "Ops", Password = Password });
                test(ids[0], ids[1]);
            }
            finally
            {
                foreach (string id in ids)
                {
                    if (operators.FindById(id) is { } account) { Repository.DeleteOperatorSessions(account.RowId, string.Empty, _ => { }); }
                    _fx.NewDbAccess(_commonId).Execute(new DbCommandSpec(DbCommandKind.NonQuery, "DELETE FROM st_operator WHERE sys_id = {0}", id));
                }
            }
        }
    }
}
