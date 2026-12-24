using System.ComponentModel;
using Polhem.Business.Security;
using Polhem.Business.System;
using Polhem.Business.UnitTests.Fakes;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Logging;
using Polhem.Definition.Security;
using Polhem.Definition.Settings;
using Polhem.Tests.Shared;
using Polhem.Core.Exceptions;
using Polhem.Core.Security;

namespace Polhem.Business.UnitTests
{
    /// <summary>
    /// Caller identification in the login trail: `st_log_login` must tell which application is trying to log in. A batch
    /// of failures from one application and the same failures spread across several are entirely different signals.
    /// </summary>
    public class SystemBusinessObjectLoginAuditIdentityTests : IClassFixture<SharedDbFixture>
    {
        private readonly SharedDbFixture _fx;

        public SystemBusinessObjectLoginAuditIdentityTests(SharedDbFixture fx) { _fx = fx; }

        private sealed class CapturingAuditLogWriter : IAuditLogWriter
        {
            public List<AuditEntry> Entries { get; } = [];

            public void Write(AuditEntry entry) => Entries.Add(entry);
        }

        private static readonly AuditLogOptions s_loginAuditEnabled = new()
        {
            Enabled = true,
            LoginEnabled = true,
        };

        /// <summary>
        /// Triggers the login trail with a failed authentication. It needs no real credentials, and a failure is exactly where identifying the caller matters most.
        /// </summary>
        private LoginAuditEntry RunFailedLogin(ApiKeyValidationResult validation, CapturingAuditLogWriter writer)
        {
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx,
                (typeof(IAuditLogWriter), writer),
                (typeof(AuditLogOptions), s_loginAuditEnabled));
            var bo = new TestableSystemBusinessObject(ctx, Guid.Empty, _ => (false, string.Empty));
            ((IApiKeyContextAware)bo).ApiKeyValidation = validation;
            // A company kept only in the process cache, so the failed sign-in needs no database.
            var companyId = "c" + Guid.NewGuid().ToString("N")[..9];
            _fx.GetRequiredService<ICompanyInfoService>().Set(new CompanyInfo { CompanyId = companyId, CompanyName = "Cached" });

            Assert.Throws<UserMessageException>(
                () => bo.Login(new LoginArgs { CompanyId = companyId, UserId = "user01", Password = "wrong" }));

            return Assert.IsType<LoginAuditEntry>(Assert.Single(writer.Entries));
        }

        [Fact]
        [DisplayName("The login trail records the calling application's key ID and name")]
        public void Login_WithApiKey_RecordsCallingApplication()
        {
            var writer = new CapturingAuditLogWriter();

            var entry = RunFailedLogin(
                new ApiKeyValidationResult(ApiKeyStatus.Valid, "northwind-desktop", "Northwind Desktop"),
                writer);

            Assert.Equal(LoginEvent.LoginFailed, entry.Event);
            Assert.Equal("northwind-desktop", entry.ApiKeyId);
            Assert.Equal("Northwind Desktop", entry.ApiKeyName);
        }

        [Fact]
        [DisplayName("A login that did not pass the key gate leaves the application identity null rather than an empty string")]
        public void Login_WithoutApiKey_LeavesIdentityNull()
        {
            var writer = new CapturingAuditLogWriter();

            var entry = RunFailedLogin(ApiKeyValidationResult.NotChecked, writer);

            Assert.Null(entry.ApiKeyId);
            Assert.Null(entry.ApiKeyName);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The audit of a sign-out names the company the user signed out of")]
        public void Logout_CompanySession_AuditsCompany()
        {
            var writer = new CapturingAuditLogWriter();
            var companies = new StubCompanyInfoService(new CompanyInfo { CompanyId = "C001", CompanyName = "Company one" });
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx,
                (typeof(IAuditLogWriter), writer),
                (typeof(AuditLogOptions), s_loginAuditEnabled),
                (typeof(ICompanyInfoService), companies));
            var sessions = _fx.GetRequiredService<ISessionInfoService>();
            var token = TestSessionFactory.CreateAccessToken(_fx);
            var session = sessions.Get(token)!;
            session.CompanyScope = new SessionCompanyScope("C001", string.Empty, [], Guid.Empty, Guid.Empty, Guid.Empty);
            sessions.Set(session);

            new SystemBusinessObject(ctx, token, SysProgIds.System).Logout(new LogoutArgs());

            var entry = Assert.IsType<LoginAuditEntry>(Assert.Single(writer.Entries));
            Assert.Equal((LoginEvent.Logout, "C001", "Company one", session.UserId),
                (entry.Event, entry.CompanyId, entry.CompanyName, entry.UserId));
        }

        /// <summary>Makes a refused <c>CreateSession</c> call and returns its audit entry.</summary>
        private LoginAuditEntry RunRefusedCreateSession<TException>(Guid token, string companyId, string userId,
            params ServiceSessionAccount[] listed)
            where TException : Exception
        {
            var writer = new CapturingAuditLogWriter();
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx,
                (typeof(IAuditLogWriter), writer),
                (typeof(AuditLogOptions), s_loginAuditEnabled),
                (typeof(ServiceSessionAllowList), new ServiceSessionAllowList(listed)));
            var bo = new SystemBusinessObject(ctx, token, SysProgIds.System, isLocalCall: true);

            Assert.Throws<TException>(() =>
                bo.CreateSession(new CreateSessionArgs { CompanyId = companyId, UserId = userId, ExpiresIn = 600 }));

            var entry = Assert.IsType<LoginAuditEntry>(Assert.Single(writer.Entries));
            Assert.Equal((LoginEvent.LoginFailed, "System.CreateSession"), (entry.Event, entry.Source));
            return entry;
        }

        [Fact]
        [DisplayName("CreateSession refused for its access token is audited with the requested account and the caller's token fingerprint")]
        public void CreateSession_WithAccessToken_AuditsRefusal()
        {
            var token = Guid.NewGuid();

            var entry = RunRefusedCreateSession<NotSupportedException>(token, SharedDatabaseState.SeedCompanyId, "001");

            Assert.Equal((SharedDatabaseState.SeedCompanyId, "001"), (entry.CompanyId, entry.UserId));
            Assert.Equal(AccessTokenHasher.ComputeFingerprint(token), entry.TokenFingerprint);
            Assert.Contains("access token", entry.FailReason, StringComparison.Ordinal);
        }

        [DbTheory(DatabaseType.SQLServer)]
        [InlineData("001", "does not list")]
        [InlineData("no-such-user", "not found")]
        [DisplayName("The audit of a refused CreateSession tells an account that is not listed from one that was not found")]
        public void CreateSession_Refused_AuditsReason(string userId, string reason)
        {
            var entry = RunRefusedCreateSession<InvalidOperationException>(Guid.Empty, SharedDatabaseState.SeedCompanyId, userId);

            Assert.Equal((SharedDatabaseState.SeedCompanyId, userId), (entry.CompanyId, entry.UserId));
            Assert.Null(entry.TokenFingerprint);
            Assert.False(string.IsNullOrEmpty(entry.CompanyName));
            Assert.Contains(reason, entry.FailReason, StringComparison.Ordinal);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The audit of CreateSession refused for a listed but disabled account does not blame the list")]
        public void CreateSession_ListedDisabledAccount_AuditsThatItMayNotWork()
        {
            var connections = _fx.GetRequiredService<IDbConnectionManager>();
            string userId = TestUsers.Create(connections, "svc");
            try
            {
                new DbAccess(TestUsers.DefaultDatabaseId, connections).Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    "UPDATE st_user SET enabled = {0} WHERE sys_id = {1}", false, userId));

                var entry = RunRefusedCreateSession<InvalidOperationException>(Guid.Empty, SharedDatabaseState.SeedCompanyId, userId,
                    new ServiceSessionAccount(SharedDatabaseState.SeedCompanyId, userId));

                Assert.Contains("may not work", entry.FailReason, StringComparison.Ordinal);
            }
            finally
            {
                TestUsers.Delete(connections, userId);
            }
        }

        [Theory]
        [InlineData("*")]
        [InlineData(" * ")]
        [InlineData("*         x")]
        [DisplayName("A sign-in or session request that names the operators' company placeholder is audited without a company")]
        public void OperatorPlaceholderAsCompany_AuditsNoCompany(string companyId)
        {
            var writer = new CapturingAuditLogWriter();
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx,
                (typeof(IAuditLogWriter), writer),
                (typeof(AuditLogOptions), s_loginAuditEnabled));
            var bo = new SystemBusinessObject(ctx, Guid.Empty, SysProgIds.System);
            Assert.Throws<UserMessageException>(
                () => bo.Login(new LoginArgs { CompanyId = companyId, UserId = "ops", Password = "wrong" }));

            Assert.Null(Assert.IsType<LoginAuditEntry>(Assert.Single(writer.Entries)).CompanyId);
            Assert.Null(RunRefusedCreateSession<InvalidOperationException>(Guid.Empty, companyId, "ops").CompanyId);
        }

        [Fact]
        [DisplayName("The audit of a refused CreateSession cuts the requested ids")]
        public void CreateSession_OversizedIds_AuditsThemCut()
        {
            var cut = RunRefusedCreateSession<InvalidOperationException>(Guid.Empty, new string('c', 500), new string('u', 500));

            Assert.Equal((CompanyInfo.CompanyIdMaxLength, UserInfo.UserIdMaxLength), (cut.CompanyId!.Length, cut.UserId!.Length));
        }
    }
}
