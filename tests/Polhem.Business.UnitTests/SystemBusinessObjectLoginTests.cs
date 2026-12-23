using System.ComponentModel;
using Polhem.Core.Security;
using Polhem.Business.System;
using Polhem.Business.UnitTests.Fakes;
using Polhem.Definition.Identity;
using Polhem.Definition.Database;
using Polhem.Definition.Security;
using Polhem.Tests.Shared;
using Polhem.Core.Exceptions;
using Polhem.Definition;
using Polhem.Definition.Language;

namespace Polhem.Business.UnitTests
{
    /// <summary>
    /// Branch tests for <see cref="SystemBusinessObject.Login"/>, using <see cref="TestableSystemBusinessObject"/>
    /// to override AuthenticateUser and trigger the success, failure and lockout paths.
    /// </summary>
    public class SystemBusinessObjectLoginTests : IClassFixture<SharedDbFixture>
    {
        private readonly SharedDbFixture _fx;

        public SystemBusinessObjectLoginTests(SharedDbFixture fx) { _fx = fx; }
        private sealed class RecordingTracker : ILoginAttemptTracker
        {
            public bool LockedOut { get; set; }
            public int LookupCount { get; private set; }
            public int FailureCount { get; private set; }
            public int ResetCount { get; private set; }

            public List<(string CompanyId, string UserId)> FailureKeys { get; } = [];

            public bool IsLockedOut(string companyId, string userId)
            {
                LookupCount++;
                return LockedOut;
            }
            public bool TryBeginAttempt(string companyId, string userId) => !IsLockedOut(companyId, userId);
            public void EndAttempt(string companyId, string userId) { }
            public void RecordFailure(string companyId, string userId)
            {
                FailureCount++;
                FailureKeys.Add((companyId, userId));
            }
            public void Reset(string companyId, string userId) => ResetCount++;
        }

        private const string SeedCompanyId = SharedDatabaseState.SeedCompanyId;

        // A company kept only in the process cache, so a test whose authentication fails reaches `AuthenticateUser`
        // without a database.
        private string CacheOnlyCompany()
        {
            var companyId = "c" + Guid.NewGuid().ToString("N")[..9];
            _fx.GetRequiredService<ICompanyInfoService>().Set(new CompanyInfo { CompanyId = companyId, CompanyName = "Cached" });
            return companyId;
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Login with successful authentication produces an AccessToken and expiry and creates a SessionInfo")]
        public void Login_Authenticated_ReturnsValidSessionToken()
        {
            var sessionService = _fx.GetRequiredService<ISessionInfoService>();
            var bo = new TestableSystemBusinessObject(
                TestBusinessObjectContext.Create(_fx),
                Guid.Empty,
                _ => (true, "ignored"));
            var args = new LoginArgs { CompanyId = SeedCompanyId, UserId = "001", Password = "pwd" };

            var result = bo.Login(args);

            Assert.NotNull(result);
            Assert.NotEqual(Guid.Empty, result.AccessToken);
            Assert.True(result.ExpiredAt > DateTime.UtcNow);
            Assert.Equal("001", result.UserId);
            // The name comes from the account's row, not from the authentication.
            Assert.Equal("測試管理員", result.UserName);
            Assert.Equal(SeedCompanyId, result.Company.CompanyId);
            Assert.NotEqual(Guid.Empty, result.UserRowId);
            // Without a `ClientPublicKey`, the encrypted API encryption key stays an empty string.
            Assert.Equal(string.Empty, result.ApiEncryptionKey);

            var session = sessionService.Get(result.AccessToken);
            try
            {
                Assert.NotNull(session);
                Assert.Equal("001", session!.UserId);
                Assert.Equal(SeedCompanyId, session.CompanyId);
                Assert.Equal(SeedCompanyId, session.OwnerCompanyId);
                Assert.NotEmpty(session.ApiEncryptionKey);
            }
            finally
            {
                sessionService.Remove(result.AccessToken);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Login with a ClientPublicKey encrypts ApiEncryptionKey with RSA")]
        public void Login_WithClientPublicKey_EncryptsApiKey()
        {
            var sessionService = _fx.GetRequiredService<ISessionInfoService>();
            RsaCryptor.GenerateRsaKeyPair(out var publicKey, out var privateKey);
            var bo = new TestableSystemBusinessObject(
                TestBusinessObjectContext.Create(_fx),
                Guid.Empty,
                _ => (true, "RSA User"));
            var args = new LoginArgs
            {
                CompanyId = SeedCompanyId,
                UserId = "001",
                Password = "x",
                ClientPublicKey = publicKey
            };

            var result = bo.Login(args);

            try
            {
                Assert.False(string.IsNullOrWhiteSpace(result.ApiEncryptionKey));
                var sessionKeyBase64 = RsaCryptor.DecryptWithPrivateKey(result.ApiEncryptionKey, privateKey);
                Assert.False(string.IsNullOrWhiteSpace(sessionKeyBase64));

                var session = sessionService.Get(result.AccessToken);
                Assert.NotNull(session);
                Assert.Equal(Convert.ToBase64String(session!.ApiEncryptionKey), sessionKeyBase64);
            }
            finally
            {
                sessionService.Remove(result.AccessToken);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Login takes the user's time zone and locale from st_user")]
        public void Login_SeedUser_AppliesLocaleFromUserRow()
        {
            var sessionService = _fx.GetRequiredService<ISessionInfoService>();
            var bo = new TestableSystemBusinessObject(
                TestBusinessObjectContext.Create(_fx),
                Guid.Empty,
                _ => (true, "測試管理員"));

            var result = bo.Login(new LoginArgs { CompanyId = SeedCompanyId, UserId = "001", Password = "x" });

            try
            {
                var session = sessionService.Get(result.AccessToken);
                Assert.NotNull(session);
                Assert.Equal("Asia/Taipei", session!.TimeZone);
                Assert.Equal("zh-TW", session.Culture);
                // The client renders in the account's culture, so the login result carries it.
                Assert.Equal(session.Culture, result.Culture);
                Assert.Equal(session.TimeZone, result.TimeZone);
            }
            finally
            {
                sessionService.Remove(result.AccessToken);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Login refuses an account the company does not have even when the authentication accepts it")]
        public void Login_AccountNotInCompany_Throws()
        {
            var tracker = new RecordingTracker();
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx, (typeof(ILoginAttemptTracker), tracker));
            var bo = new TestableSystemBusinessObject(ctx, Guid.Empty, _ => (true, "anything"));

            var ex = Assert.Throws<UserMessageException>(
                () => bo.Login(new LoginArgs { CompanyId = SeedCompanyId, UserId = "no-such-user", Password = "x" }));

            Assert.Equal(PolhemMessages.LoginInvalidCredentials, ex.MessageKey);
            Assert.Equal(1, tracker.FailureCount);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Login with an unknown company fails with the invalid-credentials message and never authenticates")]
        public void Login_UnknownCompany_ThrowsInvalidCredentials()
        {
            var tracker = new RecordingTracker();
            var authCalls = 0;
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx, (typeof(ILoginAttemptTracker), tracker));
            var bo = new TestableSystemBusinessObject(ctx, Guid.Empty, _ =>
            {
                authCalls++;
                return (true, "anything");
            });

            var ex = Assert.Throws<UserMessageException>(
                () => bo.Login(new LoginArgs { CompanyId = "nosuchco", UserId = "001", Password = "x" }));

            Assert.Equal(PolhemMessages.LoginInvalidCredentials, ex.MessageKey);
            Assert.Equal(0, authCalls);
            Assert.Equal(("nosuchco", "001"), Assert.Single(tracker.FailureKeys));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [DisplayName("Login without a company fails with the invalid-credentials message before the tracker sees it")]
        public void Login_BlankCompany_RefusedBeforeTracker(string companyId)
        {
            var tracker = new RecordingTracker();
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx, (typeof(ILoginAttemptTracker), tracker));
            var bo = new TestableSystemBusinessObject(ctx, Guid.Empty, _ => (true, "anything"));

            var ex = Assert.Throws<UserMessageException>(
                () => bo.Login(new LoginArgs { CompanyId = companyId, UserId = "001", Password = "x" }));

            Assert.Equal(PolhemMessages.LoginInvalidCredentials, ex.MessageKey);
            Assert.Equal(0, tracker.LookupCount);
        }

        [Fact]
        [DisplayName("Login with failed authentication throws UserMessageException and records the failure in the tracker")]
        public void Login_AuthenticateFails_ThrowsAndRecordsFailure()
        {
            var tracker = new RecordingTracker();
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx, (typeof(ILoginAttemptTracker), tracker));
            var bo = new TestableSystemBusinessObject(
                ctx,
                Guid.Empty,
                _ => (false, string.Empty));
            var companyId = CacheOnlyCompany();
            var args = new LoginArgs { CompanyId = companyId, UserId = "bad", Password = "bad" };

            Assert.Throws<UserMessageException>(() => bo.Login(args));
            Assert.Equal(1, tracker.FailureCount);
            // The lockout is counted per company: the same login id in another company is another account.
            Assert.Equal((companyId, "bad"), Assert.Single(tracker.FailureKeys));
            Assert.Equal(0, tracker.ResetCount);
        }

        [Theory]
        [InlineData(UserInfo.UserIdMaxLength + 1, 8)]
        [InlineData(1_000_000, 8)]
        [InlineData(8, 1025)]
        [DisplayName("Login refuses an over-long user id or password as invalid credentials before the tracker or the authentication sees it")]
        public void Login_OverLongCredential_RefusedBeforeTrackerAndAuthentication(int userIdLength, int passwordLength)
        {
            var tracker = new RecordingTracker();
            var authCalls = 0;
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx, (typeof(ILoginAttemptTracker), tracker));
            var bo = new TestableSystemBusinessObject(ctx, Guid.Empty, _ =>
            {
                authCalls++;
                return (true, "anything");
            });
            var args = new LoginArgs { CompanyId = SeedCompanyId, UserId = new string('u', userIdLength), Password = new string('p', passwordLength) };

            var ex = Assert.Throws<UserMessageException>(() => bo.Login(args));

            Assert.Equal(PolhemMessages.LoginInvalidCredentials, ex.MessageKey);
            Assert.Equal(0, authCalls);
            Assert.Equal(0, tracker.LookupCount);
            Assert.Equal(0, tracker.FailureCount);
        }

        [Fact]
        [DisplayName("Login passes a user id of exactly the maximum length on to the tracker and the authentication")]
        public void Login_UserIdAtMaximum_ReachesAuthentication()
        {
            var tracker = new RecordingTracker();
            var authCalls = 0;
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx, (typeof(ILoginAttemptTracker), tracker));
            var bo = new TestableSystemBusinessObject(ctx, Guid.Empty, _ =>
            {
                authCalls++;
                return (false, string.Empty);
            });
            var args = new LoginArgs { CompanyId = CacheOnlyCompany(), UserId = new string('u', UserInfo.UserIdMaxLength), Password = "x" };

            Assert.Throws<UserMessageException>(() => bo.Login(args));

            Assert.Equal(1, authCalls);
            Assert.Equal(1, tracker.FailureCount);
        }

        [Theory]
        [InlineData(UserInfo.UserIdMaxLength, 1)]
        [InlineData(UserInfo.UserIdMaxLength + 1, 0)]
        [DisplayName("Login counts the user id in Unicode characters, so an id outside the BMP is measured by its characters, not its UTF-16 units")]
        public void Login_UserIdOutsideBmp_CountedInCharacters(int characters, int expectedAuthCalls)
        {
            var authCalls = 0;
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx, (typeof(ILoginAttemptTracker), new RecordingTracker()));
            var bo = new TestableSystemBusinessObject(ctx, Guid.Empty, _ =>
            {
                authCalls++;
                return (false, string.Empty);
            });
            var args = new LoginArgs { CompanyId = CacheOnlyCompany(), UserId = string.Concat(Enumerable.Repeat("\U0001F600", characters)), Password = "x" };

            Assert.Throws<UserMessageException>(() => bo.Login(args));

            Assert.Equal(expectedAuthCalls, authCalls);
        }

        [Fact]
        [DisplayName("A subclass that raises MaxLoginUserIdLength accepts a longer user id")]
        public void Login_SubclassRaisesLimit_AcceptsLongerUserId()
        {
            var tracker = new RecordingTracker();
            var authCalls = 0;
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx, (typeof(ILoginAttemptTracker), tracker));
            var bo = new DirectoryLoginObject(ctx, _ =>
            {
                authCalls++;
                return (false, string.Empty);
            });
            var args = new LoginArgs { CompanyId = CacheOnlyCompany(), UserId = "someone@directory.example.com", Password = "x" };

            Assert.Throws<UserMessageException>(() => bo.Login(args));

            Assert.Equal(1, authCalls);
        }

        private sealed class DirectoryLoginObject(IBusinessObjectContext ctx, Func<LoginArgs, (bool, string)> authenticator)
            : TestableSystemBusinessObject(ctx, Guid.Empty, authenticator)
        {
            protected override int MaxLoginUserIdLength => 256;
        }

        [Fact]
        [DisplayName("Login for a locked-out account throws UserMessageException without authenticating")]
        public void Login_AccountLockedOut_ThrowsBeforeAuthenticate()
        {
            var tracker = new RecordingTracker { LockedOut = true };
            var authCalls = 0;
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx, (typeof(ILoginAttemptTracker), tracker));
            var bo = new TestableSystemBusinessObject(
                ctx,
                Guid.Empty,
                _ =>
                {
                    authCalls++;
                    return (true, "anything");
                });
            var args = new LoginArgs { CompanyId = SeedCompanyId, UserId = "locked", Password = "x" };

            Assert.Throws<UserMessageException>(() => bo.Login(args));
            Assert.Equal(0, authCalls);
            Assert.Equal(0, tracker.FailureCount);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Login with successful authentication and a non-null tracker calls Reset")]
        public void Login_SuccessWithTracker_CallsReset()
        {
            var sessionService = _fx.GetRequiredService<ISessionInfoService>();
            var tracker = new RecordingTracker();
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx, (typeof(ILoginAttemptTracker), tracker));
            var bo = new TestableSystemBusinessObject(
                ctx,
                Guid.Empty,
                _ => (true, "ok"));
            var args = new LoginArgs { CompanyId = SeedCompanyId, UserId = "001", Password = "p" };

            var result = bo.Login(args);
            try
            {
                Assert.Equal(1, tracker.ResetCount);
                Assert.Equal(0, tracker.FailureCount);
            }
            finally
            {
                sessionService.Remove(result.AccessToken);
            }
        }
    }
}
