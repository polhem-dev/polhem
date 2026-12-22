using System.ComponentModel;
using Polhem.Business.Security;
using Polhem.Business.System;
using Polhem.Business.UnitTests.Security;
using Polhem.Db.Manager;
using Polhem.Tests.Shared;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Storage;

using Polhem.Definition;
namespace Polhem.Business.UnitTests
{
    public class SystemBusinessObjectTests : IClassFixture<SharedDbFixture>
    {
        private readonly SharedDbFixture _fx;

        public SystemBusinessObjectTests(SharedDbFixture fx) { _fx = fx; }

        private IBusinessObjectContext ListedContext(ServiceSessionAccount listed)
            => TestBusinessObjectContext.CreateWithOverrides(_fx,
                (typeof(ServiceSessionAllowList), new ServiceSessionAllowList([listed])));

        private SystemBusinessObject CreateBo(ServiceSessionAccount listed)
            => new(ListedContext(listed), Guid.Empty, SysProgIds.System, isLocalCall: true);
        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("CreateSession with valid arguments returns a result with an AccessToken and an expiry")]
        public void CreateSession_ValidArgs_ReturnsTokenWithExpiry()
        {
            // Arrange
            var business = CreateBo(new ServiceSessionAccount(SharedDatabaseState.SeedCompanyId.ToUpperInvariant(), "001"));
            var args = new CreateSessionArgs
            {
                CompanyId = SharedDatabaseState.SeedCompanyId,
                UserId = "001",
                ExpiresIn = 600
            };

            // Act
            var result = business.CreateSession(args);

            // Assert
            Assert.NotNull(result);
            Assert.NotEqual(Guid.Empty, result.AccessToken);
            Assert.True(result.ExpiredAt > DateTime.UtcNow);

            // It follows the same construction path as Login: resolve the user name, apply the locale, generate the key, write the seed and write the cache.
            // It used to do a single raw INSERT, so the token had no session in the cache and was unusable.
            var session = _fx.GetRequiredService<ISessionInfoService>().Get(result.AccessToken);
            try
            {
                Assert.NotNull(session);
                Assert.Equal("001", session!.UserId);
                Assert.NotEmpty(session.UserName);
                Assert.NotEmpty(session.ApiEncryptionKey);
                Assert.NotEmpty(session.Culture);
            }
            finally
            {
                _fx.GetRequiredService<ISessionInfoService>().Remove(result.AccessToken);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("CreateSession with a user ID that does not exist throws InvalidOperationException")]
        public void CreateSession_NonExistentUserId_ThrowsInvalidOperation()
        {
            var business = CreateBo(new ServiceSessionAccount(SharedDatabaseState.SeedCompanyId, "__nonexistent_user_xyz__"));
            var args = new CreateSessionArgs { CompanyId = SharedDatabaseState.SeedCompanyId, UserId = "__nonexistent_user_xyz__", ExpiresIn = 600 };

            Assert.Throws<InvalidOperationException>(() => business.CreateSession(args));
        }

        [DbTheory(DatabaseType.SQLServer)]
        [InlineData(null, null)]
        [InlineData(SharedDatabaseState.SeedCompanyId, "someone-else")]
        [InlineData("c999", "001")]
        [DisplayName("CreateSession refuses an existing account the host does not list, as it refuses one that does not exist")]
        public void CreateSession_UnlistedAccount_RefusedLikeUnknownAccount(string? listedCompany, string? listedUser)
        {
            var sessions = new InMemorySessionInfoService();
            ServiceSessionAccount[] accounts = listedCompany is null ? [] : [new(listedCompany, listedUser!)];
            var services = new TestOverrideServiceProvider(_fx.Provider,
                (typeof(ServiceSessionAllowList), new ServiceSessionAllowList(accounts)));
            var context = new BusinessObjectContext
            {
                DefineAccess = _fx.GetRequiredService<IDefineAccess>(),
                SessionInfoService = sessions,
                LanguageService = _fx.GetRequiredService<ILanguageService>(),
                BoFactory = _fx.GetRequiredService<IBusinessObjectFactory>(),
                Services = services,
            };
            var business = new SystemBusinessObject(context, Guid.Empty, SysProgIds.System, isLocalCall: true);

            var unlisted = Assert.Throws<InvalidOperationException>(() => business.CreateSession(Args("001")));
            var unknown = Assert.Throws<InvalidOperationException>(() => business.CreateSession(Args("__nonexistent_user_xyz__")));

            Assert.Equal(unknown.Message, unlisted.Message);
            Assert.Equal(0, sessions.Count);

            static CreateSessionArgs Args(string userId)
                => new() { CompanyId = SharedDatabaseState.SeedCompanyId, UserId = userId, ExpiresIn = 600 };
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("CreateSession compares the list with the account that was found, not with the id the caller spelled")]
        public void CreateSession_OtherSpelling_ComparesStoredId()
        {
            // The test database matches ids regardless of case, so the other spelling finds the account.
            var connections = _fx.GetRequiredService<IDbConnectionManager>();
            string stored = TestUsers.Create(connections, "svc");
            string other = stored.ToUpperInvariant();
            try
            {
                Assert.Throws<InvalidOperationException>(() => Issue(listed: other, requested: other));
                Assert.Throws<InvalidOperationException>(() => Issue(listed: stored, requested: stored + " "));

                var token = Issue(listed: stored, requested: other);
                Assert.Equal(stored, _fx.GetRequiredService<ISessionInfoService>().Get(token).UserId);
                _fx.GetRequiredService<ISessionInfoService>().Remove(token);
            }
            finally
            {
                TestUsers.Delete(connections, stored);
            }

            Guid Issue(string listed, string requested)
                => CreateBo(new ServiceSessionAccount(SharedDatabaseState.SeedCompanyId, listed)).CreateSession(
                    new CreateSessionArgs { CompanyId = SharedDatabaseState.SeedCompanyId, UserId = requested, ExpiresIn = 600 }).AccessToken;
        }

        [Fact]
        [DisplayName("CreateSession refuses a local call that carries an access token, even for a listed account")]
        public void CreateSession_WithAccessToken_ThrowsNotSupported()
        {
            // Whose token it is does not matter: a company's user and an operator are refused before any lookup.
            var context = ListedContext(new ServiceSessionAccount(SharedDatabaseState.SeedCompanyId, "001"));
            var business = new SystemBusinessObject(context, Guid.NewGuid(), SysProgIds.System, isLocalCall: true);
            var args = new CreateSessionArgs { CompanyId = SharedDatabaseState.SeedCompanyId, UserId = "001", ExpiresIn = 600 };

            var ex = Assert.Throws<NotSupportedException>(() => business.CreateSession(args));
            Assert.Contains("access token", ex.Message, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("CreateSession on a business object built for a remote call throws NotSupportedException")]
        public void CreateSession_NotLocalCall_ThrowsNotSupported()
        {
            // The LocalOnly attribute is enforced only on the JSON-RPC dispatch path. A business object constructed
            // directly with isLocalCall: false must refuse to mint a token without a credential.
            var business = new SystemBusinessObject(TestBusinessObjectContext.Create(_fx), Guid.Empty, SysProgIds.System, isLocalCall: false);
            var args = new CreateSessionArgs { UserId = "001", ExpiresIn = 600 };

            var ex = Assert.Throws<NotSupportedException>(() => business.CreateSession(args));
            Assert.Contains("local calls", ex.Message);
        }
    }
}
