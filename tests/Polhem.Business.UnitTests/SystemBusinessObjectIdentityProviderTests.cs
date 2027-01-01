using System.ComponentModel;
using Polhem.Business.Security;
using Polhem.Business.System;
using Polhem.Business.UnitTests.Security;
using Polhem.Core.Exceptions;
using Polhem.Core.Security;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Logging;
using Polhem.Definition.Security;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;
using Polhem.Tests.Shared;

namespace Polhem.Business.UnitTests
{
    /// <summary>
    /// Tests of the identity provider methods of <see cref="SystemBusinessObject"/>. Each test uses a provider id and an
    /// issuer of its own and removes them.
    /// </summary>
    public class SystemBusinessObjectIdentityProviderTests : IClassFixture<SharedDbFixture>, IDisposable
    {
        private const string Secret = "client-secret-in-the-clear";

        private readonly SharedDbFixture _fx;
        private readonly StubExternalSignInService _service = new();
        private readonly ConfigSecretProtector _protector = new(AesCbcHmacKeyGenerator.GenerateCombinedKey());
        private readonly ChangeRecorder _audit = new();
        private readonly string _providerId = "p" + Guid.NewGuid().ToString("N")[..16];
        private readonly string _issuer = $"https://{Guid.NewGuid():N}.example.com";
        private readonly InMemoryOperatorInfoService _operators = new();
        private readonly InMemorySessionInfoService _sessions = new();
        private readonly Guid _operatorToken = Guid.NewGuid();

        public SystemBusinessObjectIdentityProviderTests(SharedDbFixture fx) { _fx = fx; }

        private sealed class ChangeRecorder : IAuditLogWriter
        {
            public List<ChangeAuditEntry> Changes { get; } = [];
            public void Write(AuditEntry entry)
            {
                if (entry is ChangeAuditEntry change) { Changes.Add(change); }
            }
        }

        private SystemBusinessObject NewBo(IConfigSecretProtector? protector = null)
            => new(TestBusinessObjectContext.CreateWithOverrides(_fx,
                (typeof(IExternalSignInService), _service), (typeof(IConfigSecretProtector), protector ?? _protector),
                (typeof(IAuditLogWriter), _audit), (typeof(AuditLogOptions), new AuditLogOptions { Enabled = true })),
                Guid.Empty, SysProgIds.System, isLocalCall: true);

        private IIdentityProviderRepository Providers => _fx.GetRequiredService<IRepositoryFactory>().Create<IIdentityProviderRepository>();

        private IOperatorIdentityRepository Identities => _fx.GetRequiredService<IRepositoryFactory>().Create<IOperatorIdentityRepository>();

        private IdentityProviderInfo? Stored() => Providers.GetAll().FirstOrDefault(provider => provider.ProviderId == _providerId);

        private SaveIdentityProviderArgs Args(bool isNew = false) => new()
        {
            ProviderId = _providerId, IsNew = isNew, ProviderName = "Corp", Issuer = _issuer, ClientId = "client", Enabled = true,
        };

        private void Add()
        {
            var args = Args(isNew: true);
            args.ClientSecret = Secret;
            Assert.True(NewBo().SaveIdentityProvider(args).Saved);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (Environment.GetEnvironmentVariable("POLHEM_TEST_CONNSTR_SQLSERVER") is not { Length: > 0 }) { return; }
            var db = _fx.NewDbAccess(TestDbConventions.GetDatabaseId(DatabaseType.SQLServer, DbCategoryIds.Common));
            db.Execute(new Polhem.Db.DbCommandSpec(Polhem.Db.DbCommandKind.NonQuery, "DELETE FROM st_identity_provider WHERE sys_id = {0}", _providerId));
            db.Execute(new Polhem.Db.DbCommandSpec(Polhem.Db.DbCommandKind.NonQuery, "DELETE FROM st_operator_identity WHERE issuer = {0}", _issuer));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A saved secret is stored encrypted, and neither the list nor the audit entry holds it")]
        public void Save_New_ProtectsSecret()
        {
            Add();

            var stored = Stored()!;
            Assert.StartsWith("enc:", stored.ProtectedClientSecret, StringComparison.Ordinal);
            Assert.Equal(Secret, _protector.Unprotect(stored.ProtectedClientSecret));
            var result = NewBo().ListIdentityProviders(new ListIdentityProvidersArgs());
            Assert.True(result.CanStoreSecret);
            Assert.Equal(_service.CallbackUrl, result.CallbackUrl);
            Assert.True(result.Providers.Single(provider => provider.ProviderId == _providerId).HasClientSecret);
            Assert.NotEmpty(_audit.Changes);
            Assert.All(_audit.Changes, AssertHoldsNoSecret);
        }

        private static void AssertHoldsNoSecret(ChangeAuditEntry entry)
        {
            Assert.DoesNotContain(Secret, entry.ChangesXml, StringComparison.Ordinal);
            Assert.DoesNotContain("enc:", entry.ChangesXml, StringComparison.Ordinal);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A blank secret keeps the stored one, except when the address changes")]
        public void Save_BlankSecret_KeepsUnlessIssuerChanges()
        {
            Add();
            string before = Stored()!.ProtectedClientSecret;
            var args = Args();
            args.ProviderName = "Renamed";

            Assert.True(NewBo().SaveIdentityProvider(args).Saved);
            Assert.Equal(before, Stored()!.ProtectedClientSecret);
            Assert.Equal("Renamed", Stored()!.ProviderName);

            args.Issuer = "https://attacker.example.com";
            args.ConfirmIdentityImpact = true;
            var ex = Assert.Throws<UserMessageException>(() => NewBo().SaveIdentityProvider(args));
            Assert.Equal(PolhemMessages.IdentityProviderSecretRequired, ex.MessageKey);
            Assert.Equal(_issuer, Stored()!.Issuer);
        }

        [DbTheory(DatabaseType.SQLServer)]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("Changing the client id or the address of a provider with linked identities is saved only once confirmed")]
        public void Save_LinkedIdentities_NeedsConfirmation(bool changeIssuer)
        {
            Add();
            // The token's issuer may end with a slash that the saved address does not have.
            Identities.Link(Guid.NewGuid(), _issuer + "/", "subject", "Pat");
            try
            {
                var args = Args();
                args.ClientSecret = Secret;
                if (changeIssuer) { args.Issuer = _issuer + "/tenant"; }
                else { args.ClientId = "another"; }

                var refused = NewBo().SaveIdentityProvider(args);
                Assert.Equal((false, 1), (refused.Saved, refused.AffectedIdentityCount));
                Assert.Equal((_issuer, "client"), (Stored()!.Issuer, Stored()!.ClientId));

                args.ConfirmIdentityImpact = true;
                Assert.True(NewBo().SaveIdentityProvider(args).Saved);
                Assert.Equal((args.Issuer, args.ClientId), (Stored()!.Issuer, Stored()!.ClientId));
            }
            finally
            {
                _fx.NewDbAccess(TestDbConventions.GetDatabaseId(DatabaseType.SQLServer, DbCategoryIds.Common)).Execute(
                    new Polhem.Db.DbCommandSpec(Polhem.Db.DbCommandKind.NonQuery, "DELETE FROM st_operator_identity WHERE issuer = {0}", _issuer + "/"));
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Saving without a configuration encryption key is refused")]
        public void Save_NoKey_Refused()
        {
            var args = Args(isNew: true);
            args.ClientSecret = Secret;

            var ex = Assert.Throws<UserMessageException>(() => NewBo(new ConfigSecretProtector(null)).SaveIdentityProvider(args));

            Assert.Equal(PolhemMessages.IdentityProviderKeyMissing, ex.MessageKey);
            Assert.Null(Stored());
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An existing id, an unknown id and unacceptable values are refused with their own messages")]
        public void Save_InvalidArguments_Refused()
        {
            Add();
            void Expect(string key, Action<SaveIdentityProviderArgs> change, bool isNew = false)
            {
                var args = Args(isNew);
                args.ClientSecret = Secret;
                change(args);
                Assert.Equal(key, Assert.Throws<UserMessageException>(() => NewBo().SaveIdentityProvider(args)).MessageKey);
            }

            Expect(PolhemMessages.IdentityProviderAlreadyExists, _ => { }, isNew: true);
            Expect(PolhemMessages.IdentityProviderInvalidId, args => args.ProviderId = "Corp", isNew: true);
            Expect(PolhemMessages.IdentityProviderNotFound, args => args.ProviderId = "no-such-provider");
            Expect(PolhemMessages.IdentityProviderNameInvalid, args => args.ProviderName = " ");
            Expect(PolhemMessages.IdentityProviderIssuerInvalid, args => args.Issuer = "http://login.example.com");
            Expect(PolhemMessages.IdentityProviderClientIdInvalid, args => args.ClientId = string.Empty);
            Expect(PolhemMessages.IdentityProviderSecretRequired, args => args.ClientSecret = new string('x', 501));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Disabling a provider reaches the process's own cache at once")]
        public void SetEnabled_UpdatesCache()
        {
            Add();
            var service = _fx.GetRequiredService<IIdentityProviderService>();
            Assert.NotNull(service.Get(IdentityProviderSet.OperatorScope).FindEnabled(_providerId));

            NewBo().SetIdentityProviderEnabled(new SetIdentityProviderEnabledArgs { ProviderId = _providerId, Enabled = false });

            Assert.Null(service.Get(IdentityProviderSet.OperatorScope).FindEnabled(_providerId));
            var ex = Assert.Throws<UserMessageException>(() => NewBo().SetIdentityProviderEnabled(new SetIdentityProviderEnabledArgs { ProviderId = "nobody" }));
            Assert.Equal(PolhemMessages.IdentityProviderNotFound, ex.MessageKey);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Saving a disabled provider does not enable it again")]
        public void Save_DisabledProvider_StaysDisabled()
        {
            Add();
            NewBo().SetIdentityProviderEnabled(new SetIdentityProviderEnabledArgs { ProviderId = _providerId, Enabled = false });
            var args = Args();
            args.ProviderName = "Renamed";

            Assert.True(NewBo().SaveIdentityProvider(args).Saved);

            Assert.Equal(("Renamed", false), (Stored()!.ProviderName, Stored()!.Enabled));
        }

        [Fact]
        [DisplayName("TestIdentityProvider returns what the service reports and refuses an unacceptable address")]
        public async Task Test_ReportsServiceResult()
        {
            var args = new TestIdentityProviderArgs { Issuer = _issuer };
            Assert.True((await NewBo().TestIdentityProvider(args)).Succeeded);

            _service.TestError = "The provider cannot be reached from the server.";
            var failed = await NewBo().TestIdentityProvider(args);
            Assert.Equal((false, _service.TestError), (failed.Succeeded, failed.ErrorMessage));

            args.Kind = IdentityProviderKind.Google;
            await Assert.ThrowsAsync<UserMessageException>(() => NewBo().TestIdentityProvider(args));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("Every identity provider method refuses a company session, a remote call without a session included, even when the host's authorization service allows it")]
        public async Task NotAnOperator_Refused(bool withSession)
        {
            var token = withSession ? _operatorToken : Guid.Empty;
            _sessions.Set(new SessionInfo { AccessToken = _operatorToken, UserId = "u", ExpiredAt = DateTime.UtcNow.AddHours(1) });
            var ctx = new BusinessObjectContext
            {
                DefineAccess = _fx.GetRequiredService<Polhem.Definition.Storage.IDefineAccess>(),
                SessionInfoService = _sessions,
                LanguageService = _fx.GetRequiredService<ILanguageService>(),
                BoFactory = _fx.GetRequiredService<IBusinessObjectFactory>(),
                Services = new TestOverrideServiceProvider(_fx.Provider,
                    (typeof(ISessionInfoService), _sessions), (typeof(IOperatorInfoService), _operators),
                    (typeof(IDeploymentAuthorizationService), new AllowAll())),
            };
            var bo = new SystemBusinessObject(ctx, token, SysProgIds.System, isLocalCall: false);

            Assert.ThrowsAny<Exception>(() => bo.ListIdentityProviders(new ListIdentityProvidersArgs()));
            Assert.ThrowsAny<Exception>(() => bo.SaveIdentityProvider(Args(isNew: true)));
            Assert.ThrowsAny<Exception>(() => bo.SetIdentityProviderEnabled(new SetIdentityProviderEnabledArgs { ProviderId = _providerId }));
            var ex = await Record.ExceptionAsync(() => bo.TestIdentityProvider(new TestIdentityProviderArgs { Issuer = _issuer }));
            Assert.True(ex is UserMessageException or AuthenticationRequiredException or UnauthorizedAccessException, ex?.ToString());
        }

        private sealed class AllowAll : IDeploymentAuthorizationService
        {
            public bool Can(Guid accessToken, DeploymentAction action) => true;
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A form that was opened before somebody else changed the client id is refused and changes nothing")]
        public void SaveIdentityProvider_StaleForm_IsRefused()
        {
            Add();
            var other = Args();
            (other.ClientId, other.ClientSecret, other.ConfirmIdentityImpact) = ("client-2", "other-secret", true);
            Assert.True(NewBo().SaveIdentityProvider(other).Saved);

            var stale = Args();
            (stale.ProviderName, stale.PreviousIssuer, stale.PreviousClientId) = ("Renamed", _issuer, "client");
            var ex = Assert.Throws<UserMessageException>(() => NewBo().SaveIdentityProvider(stale));

            Assert.Equal(PolhemMessages.IdentityProviderChanged, ex.MessageKey);
            Assert.Equal(("Corp", "client-2"), (Stored()!.ProviderName, Stored()!.ClientId));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A deployment that has neither external sign-in nor its table lists no provider instead of failing")]
        public void ListIdentityProviders_TableNotRegistered_ReturnsEmpty()
        {
            Add();
            var context = TestBusinessObjectContext.CreateWithDefineAccess(_fx, new Fakes.FakeDefineAccess { DbCategorySettings = new() });

            var result = new SystemBusinessObject(context, Guid.Empty, SysProgIds.System, isLocalCall: true)
                .ListIdentityProviders(new ListIdentityProvidersArgs());

            Assert.Empty(result.Providers);
            Assert.Empty(result.CallbackUrl);
        }
    }
}
