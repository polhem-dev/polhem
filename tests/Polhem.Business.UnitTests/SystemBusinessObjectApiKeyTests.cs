using System.ComponentModel;
using Polhem.Core.Exceptions;
using Polhem.Core.Security;
using Polhem.Business.System;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Security;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;
using Polhem.Tests.Shared;

using Polhem.Definition;
namespace Polhem.Business.UnitTests
{
    /// <summary>
    /// Integration tests for <see cref="SystemBusinessObject.CreateApiKey"/>: an issued key can be verified,
    /// the plaintext appears only once (the server stores only the hash), invalid input is rejected, and calls with a session pass the deployment-level authorization gate.
    /// </summary>
    /// <remarks>
    /// Each test uses a unique <c>sys_id</c> and cleans up in finally, because the physical database is shared by several parallel test processes.
    /// Tests that need a user row create their own (see <see cref="TestUsers"/>) and leave seed user '001' untouched.
    /// These BOs use <c>DbScope.Common</c>, and the test fixture binds <c>common</c> to SQL Server,
    /// so the gate must be <c>SQLServer</c>. When it was marked <c>SQLite</c>, skipping depended on
    /// <c>POLHEM_TEST_CONNSTR_SQLITE</c> while the test actually ran against SQL Server.
    /// </remarks>
    public class SystemBusinessObjectApiKeyTests : IClassFixture<SharedDbFixture>
    {
        private readonly SharedDbFixture _fx;

        public SystemBusinessObjectApiKeyTests(SharedDbFixture fx) { _fx = fx; }

        /// <summary>
        /// A local caller (<c>isLocalCall: true</c>), the call path used on the host at deployment time.
        /// </summary>
        private SystemBusinessObject CreateBo()
            // `isLocalCall: true` is the point here, not boilerplate: these tests verify exactly the path where a local call can mint a key
            // without deployment authorization. Since the default changed to false it must be written out.
            => new SystemBusinessObject(TestBusinessObjectContext.Create(_fx), Guid.Empty, SysProgIds.System, isLocalCall: true);

        private static string NewSysId() => "bo-" + Guid.NewGuid().ToString("N");

        private IDbConnectionManager ConnectionManager => _fx.GetRequiredService<IDbConnectionManager>();

        private ISessionInfoService SessionInfoService => _fx.GetRequiredService<ISessionInfoService>();

        private void DeleteKey(string sysId)
        {
            var dbType = ConnectionManager.GetConnectionInfo(DbCategoryIds.Common).DatabaseType;
            string sql = $"DELETE FROM {dbType.QuoteIdentifier("st_api_key")} " +
                         $"WHERE {dbType.QuoteIdentifier("sys_id")} = {{0}}";
            new DbAccess(DbCategoryIds.Common, ConnectionManager)
                .Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, sysId));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("CreateApiKey returns a two-part plaintext key whose secret matches the stored hash")]
        public void CreateApiKey_ReturnsPlaintextKeyMatchingStoredHash()
        {
            string sysId = NewSysId();
            try
            {
                var result = CreateBo().CreateApiKey(new CreateApiKeyArgs
                {
                    SysId = sysId,
                    SysName = "Issued app",
                    KeyType = ApiKeyType.ThirdParty,
                    Contact = "ops@example.com",
                });

                Assert.Equal(sysId, result.SysId);
                Assert.True(ApiKeyFormat.TryParse(result.ApiKey, out string parsedId, out string secret));
                Assert.Equal(sysId, parsedId);

                var stored = _fx.GetRequiredService<IRepositoryFactory>()
                    .Create<IApiKeyRepository>().GetEnabledById(sysId);
                Assert.NotNull(stored);
                Assert.Equal("Issued app", stored!.SysName);
                Assert.Equal(ApiKeyType.ThirdParty, stored.KeyType);
                // Only the hash is persisted: the plaintext must never be recoverable from storage.
                Assert.DoesNotContain(secret, stored.HashedKey, StringComparison.Ordinal);
                Assert.True(ApiKeyHasher.VerifySecret(secret, stored.HashedKey));
            }
            finally
            {
                DeleteKey(sysId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("CreateApiKey rejects a second key with the same sys_id with a readable message instead of a unique index error")]
        public void CreateApiKey_DuplicateSysId_ThrowsUserMessage()
        {
            string sysId = NewSysId();
            var bo = CreateBo();
            try
            {
                bo.CreateApiKey(new CreateApiKeyArgs { SysId = sysId, SysName = "First" });

                var ex = Assert.Throws<UserMessageException>(() =>
                    bo.CreateApiKey(new CreateApiKeyArgs { SysId = sysId, SysName = "Second" }));

                Assert.Contains(sysId, ex.Message, StringComparison.Ordinal);
            }
            finally
            {
                DeleteKey(sysId);
            }
        }

        [Theory]
        [DisplayName("CreateApiKey rejects an invalid sys_id (no separator characters, no uppercase)")]
        [InlineData("")]
        [InlineData("ab")]
        [InlineData("Has-Upper")]
        [InlineData("has.dot")]
        [InlineData("-leading")]
        public void CreateApiKey_InvalidSysId_ThrowsUserMessage(string sysId)
        {
            var args = new CreateApiKeyArgs { SysId = sysId, SysName = "App" };

            Assert.Throws<UserMessageException>(() => CreateBo().CreateApiKey(args));
        }

        [Fact]
        [DisplayName("CreateApiKey rejects a missing application name")]
        public void CreateApiKey_MissingSysName_ThrowsUserMessage()
        {
            var args = new CreateApiKeyArgs { SysId = NewSysId(), SysName = string.Empty };

            Assert.Throws<UserMessageException>(() => CreateBo().CreateApiKey(args));
        }

        [Fact]
        [DisplayName("CreateApiKey rejects an expiry that has already passed")]
        public void CreateApiKey_PastExpiry_ThrowsUserMessage()
        {
            var args = new CreateApiKeyArgs
            {
                SysId = NewSysId(),
                SysName = "App",
                ExpiredAt = DateTime.UtcNow.AddMinutes(-1),
            };

            Assert.Throws<UserMessageException>(() => CreateBo().CreateApiKey(args));
        }

        [Fact]
        [DisplayName("CreateApiKey throws ArgumentNullException for null args")]
        public void CreateApiKey_NullArgs_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => CreateBo().CreateApiKey(null!));
        }

        #region Deployment-level authorization of calls with a session

        [Fact]
        [DisplayName("CreateApiKey rejects a remote call from a caller who is not a deployment-level administrator")]
        public void CreateApiKey_RemoteNonAdmin_ThrowsUnauthorized()
        {
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx,
                (typeof(IDeploymentAuthorizationService), new FakeDeploymentAuthorization(allowed: false)));
            var bo = new SystemBusinessObject(ctx, Guid.NewGuid(), SysProgIds.System, isLocalCall: false);

            // Authorization comes before input validation: even valid args are blocked, so an input error cannot mask the reason for the rejection.
            Assert.Throws<UserMessageException>(() =>
                bo.CreateApiKey(new CreateApiKeyArgs { SysId = NewSysId(), SysName = "App" }));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("CreateApiKey issues a key for a remote call from a deployment-level administrator")]
        public void CreateApiKey_RemoteDeploymentAdmin_IssuesKey()
        {
            string userId = TestUsers.Create(ConnectionManager, "apikey-adm");
            string sysId = NewSysId();
            Guid token = Guid.Empty;
            try
            {
                token = NewSession(userId);
                // No account can be a deployment administrator until operators sign in (#772), so the decision is
                // supplied here; the path after it is what this test covers.
                var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx,
                    (typeof(IDeploymentAuthorizationService), new FakeDeploymentAuthorization(allowed: true)));

                var result = new SystemBusinessObject(ctx, token, SysProgIds.System, isLocalCall: false).CreateApiKey(new CreateApiKeyArgs
                {
                    SysId = sysId,
                    SysName = "Remotely issued",
                });

                Assert.Equal(sysId, result.SysId);
                Assert.True(ApiKeyFormat.TryParse(result.ApiKey, out _, out _));
            }
            finally
            {
                Cleanup(token, userId, sysId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("CreateApiKey rejects a remote call from an ordinary user who is merely logged in")]
        public void CreateApiKey_RemoteAuthenticatedUserWithoutFlag_ThrowsUnauthorized()
        {
            string userId = TestUsers.Create(ConnectionManager, "apikey-usr");
            string sysId = NewSysId();
            Guid token = Guid.Empty;
            try
            {
                // A valid company session, which must never reach a deployment-level operation remotely.
                token = NewSession(userId);

                Assert.Throws<UserMessageException>(() =>
                    RemoteBo(token).CreateApiKey(new CreateApiKeyArgs { SysId = sysId, SysName = "App" }));
            }
            finally
            {
                Cleanup(token, userId, sysId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("CreateApiKey needs no operator for a local call without an access token, keeping the bootstrap path for the first key")]
        public void CreateApiKey_LocalCallWithoutToken_IssuesKey()
        {
            string sysId = NewSysId();
            try
            {
                var result = CreateBo().CreateApiKey(new CreateApiKeyArgs { SysId = sysId, SysName = "Bootstrap" });

                Assert.Equal(sysId, result.SysId);
            }
            finally
            {
                DeleteKey(sysId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A local call with a company session manages no API key, like a remote one")]
        public void ApiKeyMethods_LocalCallOfCompanySession_Refused()
        {
            string userId = TestUsers.Create(ConnectionManager, "apikey-loc");
            string sysId = NewSysId();
            Guid token = Guid.Empty;
            try
            {
                CreateBo().CreateApiKey(new CreateApiKeyArgs { SysId = sysId, SysName = "App" });
                token = NewSession(userId);
                var bo = new SystemBusinessObject(TestBusinessObjectContext.Create(_fx), token, SysProgIds.System, isLocalCall: true);

                Action[] calls =
                [
                    () => bo.CreateApiKey(new CreateApiKeyArgs { SysId = NewSysId(), SysName = "App" }),
                    () => bo.ListApiKeys(new ListApiKeysArgs()),
                    () => bo.SetApiKeyEnabled(new SetApiKeyEnabledArgs { SysId = sysId, Enabled = false }),
                    () => bo.SetApiKeyExpiry(new SetApiKeyExpiryArgs { SysId = sysId, ExpiredAt = DateTime.UtcNow.AddDays(1) }),
                ];
                Assert.All(calls, call => Assert.Equal(PolhemMessages.ApiKeyManagementDenied,
                    Assert.Throws<UserMessageException>(call).MessageKey));

                var key = CreateBo().ListApiKeys(new ListApiKeysArgs()).ApiKeys!.Single(k => k.SysId == sysId);
                Assert.True(key.Enabled);
                Assert.Null(key.ExpiredAt);
            }
            finally
            {
                Cleanup(token, userId, sysId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A local call whose session has ended is sent to sign in again rather than told it is not authorized")]
        public void CreateApiKey_LocalCallOfEndedSession_ThrowsAuthenticationRequired()
        {
            var bo = new SystemBusinessObject(TestBusinessObjectContext.Create(_fx), Guid.NewGuid(), SysProgIds.System, isLocalCall: true);

            Assert.Throws<AuthenticationRequiredException>(() =>
                bo.CreateApiKey(new CreateApiKeyArgs { SysId = NewSysId(), SysName = "App" }));
        }

        /// <summary>
        /// A remote caller (<c>isLocalCall: false</c>) that goes through the real <see cref="IDeploymentAuthorizationService"/>.
        /// </summary>
        private SystemBusinessObject RemoteBo(Guid accessToken)
            => new SystemBusinessObject(TestBusinessObjectContext.Create(_fx), accessToken, SysProgIds.System, isLocalCall: false);

        private Guid NewSession(string userId)
            => CreateBo().CreateSession(new CreateSessionArgs { CompanyId = SharedDatabaseState.SeedCompanyId, UserId = userId, ExpiresIn = 600 }).AccessToken;

        private void Cleanup(Guid token, string userId, string sysId)
        {
            if (token != Guid.Empty)
                SessionInfoService.Remove(token);
            TestUsers.Delete(ConnectionManager, userId);
            DeleteKey(sysId);
        }

        private sealed class FakeDeploymentAuthorization : IDeploymentAuthorizationService
        {
            private readonly bool _allowed;

            public FakeDeploymentAuthorization(bool allowed) { _allowed = allowed; }

            public bool Can(Guid accessToken, DeploymentAction action) => _allowed;
        }

        #endregion
    }
}
