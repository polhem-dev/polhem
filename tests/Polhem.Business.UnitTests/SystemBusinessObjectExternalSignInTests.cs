using System.ComponentModel;
using Polhem.Business.Security;
using Polhem.Business.System;
using Polhem.Business.UnitTests.Security;
using Polhem.Core.Exceptions;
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
    /// Tests of the external sign-in methods of <see cref="SystemBusinessObject"/>: who gets a session, how an identity is
    /// linked, and every refusal.
    /// </summary>
    /// <remarks>
    /// The identity provider is <see cref="StubExternalSignInService"/>; the accounts and the links are in the common
    /// database, which DI binds to SQL Server. Each test removes its own operator, links and sessions.
    /// </remarks>
    public class SystemBusinessObjectExternalSignInTests : IClassFixture<SharedDbFixture>
    {
        private const string Password = "operator pass phrase";
        private const string Verifier = "the-verifier";
        private const string Issuer = "https://login.example.com";
        private const string ProviderId = "corp";

        private readonly SharedDbFixture _fx;
        private readonly StubExternalSignInService _service = new();
        private readonly StubIdentityProviderService _providers = new();
        private readonly RecordingAuditLogWriter _audit = new();
        private readonly string _subject = "Subject-" + Guid.NewGuid().ToString("N");

        public SystemBusinessObjectExternalSignInTests(SharedDbFixture fx)
        {
            _fx = fx;
            SetProvider(enabled: true, Issuer);
        }

        private sealed class RecordingAuditLogWriter : IAuditLogWriter
        {
            public List<LoginAuditEntry> Logins { get; } = [];
            public void Write(AuditEntry entry)
            {
                if (entry is LoginAuditEntry login) { Logins.Add(login); }
            }
        }

        private void SetProvider(bool enabled, string issuer)
        {
            _providers.Providers.Clear();
            _providers.Providers.Add(new IdentityProviderInfo
            {
                ProviderId = ProviderId, ProviderName = "Corp", Issuer = issuer, ClientId = "secret-client-id",
                ProtectedClientSecret = "enc:x", Enabled = enabled,
            });
        }

        private SystemBusinessObject NewBo(Guid accessToken = default, bool isLocalCall = false)
            => new(TestBusinessObjectContext.CreateWithOverrides(_fx,
                (typeof(IExternalSignInService), _service), (typeof(IIdentityProviderService), _providers),
                (typeof(ILoginAttemptTracker), new LoginAttemptTracker()),
                (typeof(IAuditLogWriter), _audit), (typeof(AuditLogOptions), new AuditLogOptions { Enabled = true, LoginEnabled = true })),
                accessToken, SysProgIds.System, isLocalCall);

        private T Repository<T>() where T : class => _fx.GetRequiredService<IRepositoryFactory>().Create<T>();

        private ExternalIdentity Identity(string? issuer = Issuer, string? subject = null)
            => new(ProviderId, issuer!, subject ?? _subject, "Pat Example");

        private string Code(ExternalIdentity? identity = null) => _service.AddCode(identity ?? Identity(), Verifier);

        private Task<OperatorExternalLoginResult> SignIn(string code, string verifier = Verifier)
            => NewBo().OperatorExternalLogin(new OperatorExternalLoginArgs { ProviderId = ProviderId, Code = code, CodeVerifier = verifier });

        private Task<LinkOperatorIdentityResult> Link(string ticket, string operatorId, string password = Password, string verifier = Verifier)
            => NewBo().LinkOperatorIdentity(new LinkOperatorIdentityArgs { LinkTicket = ticket, CodeVerifier = verifier, OperatorId = operatorId, Password = password });

        private async Task AssertRefused(Func<Task> call)
        {
            _audit.Logins.Clear();
            var ex = await Assert.ThrowsAsync<UserMessageException>(call);
            Assert.Equal(PolhemMessages.ExternalSignInRefused, ex.MessageKey);
            Assert.Equal("The external sign-in was not accepted.", ex.Message);
            var entry = Assert.Single(_audit.Logins);
            Assert.Equal(LoginEvent.LoginFailed, entry.Event);
            Assert.DoesNotContain(_subject, entry.FailReason, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("code-", entry.FailReason, StringComparison.Ordinal);
            Assert.DoesNotContain(Verifier, entry.FailReason, StringComparison.Ordinal);
        }

        private async Task WithOperator(Func<string, Guid, Task> test)
        {
            string operatorId = "ex" + Guid.NewGuid().ToString("N")[..16];
            NewBo(isLocalCall: true).AddOperator(new AddOperatorArgs { OperatorId = operatorId, OperatorName = "Ops", Password = Password });
            Guid rowId = Repository<IOperatorRepository>().FindById(operatorId)!.RowId;
            try
            {
                await test(operatorId, rowId);
            }
            finally
            {
                Repository<IOperatorIdentityRepository>().UnlinkAll(rowId);
                Repository<ISessionRepository>().DeleteOperatorSessions(rowId, string.Empty, _fx.GetRequiredService<ISessionInfoService>().RemoveByStorageKey);
                _fx.GetRequiredService<IOperatorInfoService>().Remove(rowId);
                _fx.NewDbAccess(TestDbConventions.GetDatabaseId(DatabaseType.SQLServer, DbCategoryIds.Common)).Execute(
                    new Polhem.Db.DbCommandSpec(Polhem.Db.DbCommandKind.NonQuery, "DELETE FROM st_operator WHERE sys_id = {0}", operatorId));
            }
        }

        private bool IsLive(Guid accessToken)
        {
            try { return _fx.GetRequiredService<IAccessTokenValidator>().Validate(accessToken); }
            catch (AuthenticationRequiredException) { return false; }
        }

        [Fact]
        [DisplayName("ListSignInProviders returns the enabled providers by id and name, and the start address")]
        public void ListSignInProviders_ReturnsEnabledOnly()
        {
            _providers.Providers.Add(new IdentityProviderInfo { ProviderId = "off", ProviderName = "Off" });

            var result = NewBo().ListSignInProviders(new ListSignInProvidersArgs());

            var provider = Assert.Single(result.Providers);
            Assert.Equal((ProviderId, "Corp"), (provider.ProviderId, provider.ProviderName));
            Assert.Equal(_service.OperatorStartUrl, result.StartUrl);
        }

        [Fact]
        [DisplayName("Without an external sign-in service the list is empty, reads nothing, and a sign-in is refused")]
        public async Task NoService_IsOff()
        {
            var bo = new SystemBusinessObject(TestBusinessObjectContext.CreateWithOverrides(_fx,
                (typeof(IExternalSignInService), null), (typeof(IIdentityProviderService), _providers)), Guid.Empty, SysProgIds.System, false);

            var result = bo.ListSignInProviders(new ListSignInProvidersArgs());

            Assert.Empty(result.Providers);
            Assert.Empty(result.StartUrl);
            Assert.Equal(0, _providers.Reads);
            await Assert.ThrowsAsync<UserMessageException>(() => bo.OperatorExternalLogin(new OperatorExternalLoginArgs { ProviderId = ProviderId }));
            await Assert.ThrowsAsync<UserMessageException>(() => bo.LinkOperatorIdentity(new LinkOperatorIdentityArgs { LinkTicket = "x" }));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An unlinked identity gets a ticket and no session; linking it signs in, and the next sign-in needs no password")]
        public async Task FirstSignIn_LinksThenSignsInDirectly()
        {
            await WithOperator(async (operatorId, rowId) =>
            {
                var first = await SignIn(Code());
                Assert.Equal(Guid.Empty, first.AccessToken);
                Assert.Empty(first.ApiEncryptionKey);
                Assert.NotEmpty(first.LinkTicket);
                Assert.Equal("Pat Example", first.IdentityName);

                var linked = await Link(first.LinkTicket, operatorId);
                Assert.Equal(operatorId, linked.OperatorId);
                Assert.True(IsLive(linked.AccessToken));
                Assert.Empty(_service.Tickets);

                var second = await SignIn(Code());
                Assert.Empty(second.LinkTicket);
                Assert.True(IsLive(second.AccessToken));
                var session = _fx.GetRequiredService<ISessionInfoService>().Get(second.AccessToken);
                Assert.True(session.IsOperator);
                Assert.Equal(rowId, session.OperatorRowId);
                Assert.Null(session.CompanyId);
                Assert.DoesNotContain(_audit.Logins, entry => (entry.FailReason ?? string.Empty).Contains(_subject, StringComparison.Ordinal));
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A wrong password leaves the ticket usable, and a used ticket, another verifier or an unknown ticket is refused before the password is checked")]
        public async Task Link_TicketRules()
        {
            await WithOperator(async (operatorId, _) =>
            {
                string ticket = (await SignIn(Code())).LinkTicket;

                var wrong = await Assert.ThrowsAsync<UserMessageException>(() => Link(ticket, operatorId, "wrong " + Password));
                Assert.Equal(PolhemMessages.LoginInvalidCredentials, wrong.MessageKey);
                var stolen = await Assert.ThrowsAsync<UserMessageException>(() => Link(ticket, operatorId, verifier: "another"));
                Assert.Equal(PolhemMessages.ExternalSignInLinkExpired, stolen.MessageKey);

                await Link(ticket, operatorId);

                var used = await Assert.ThrowsAsync<UserMessageException>(() => Link(ticket, operatorId, "wrong " + Password));
                Assert.Equal(PolhemMessages.ExternalSignInLinkExpired, used.MessageKey);
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An identity linked to one operator cannot be linked to another")]
        public async Task Link_IdentityOfAnotherOperator_Refused()
        {
            await WithOperator(async (_, rowId) => await WithOperator(async (otherId, otherRowId) =>
            {
                string ticket = (await SignIn(Code())).LinkTicket;
                Repository<IOperatorIdentityRepository>().Link(rowId, Issuer, _subject, "Pat");

                await AssertRefused(() => Link(ticket, otherId));

                Assert.Empty(Repository<IOperatorIdentityRepository>().GetByOperator(otherRowId));
            }));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An external sign-in is refused for a reused code, another verifier, an unknown code, and an issuer or a subject that is missing, too long or not the provider's")]
        public async Task SignIn_UnacceptableCodeOrIdentity_Refused()
        {
            await WithOperator(async (_, rowId) =>
            {
                Repository<IOperatorIdentityRepository>().Link(rowId, Issuer, _subject, "Pat");
                string code = Code();
                Assert.True(IsLive((await SignIn(code)).AccessToken));

                await AssertRefused(() => SignIn(code));
                await AssertRefused(() => SignIn(Code(), "another"));
                await AssertRefused(() => SignIn("unknown"));
                await AssertRefused(() => SignIn(Code(Identity(issuer: string.Empty))));
                await AssertRefused(() => SignIn(Code(Identity(issuer: "https://other.example.com"))));
                await AssertRefused(() => SignIn(Code(Identity(subject: string.Empty))));
                await AssertRefused(() => SignIn(Code(Identity(subject: new string('s', 256)))));
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A provider disabled or given another address after the callback signs nobody in and links nobody")]
        public async Task ProviderChangedMeanwhile_Refused()
        {
            await WithOperator(async (operatorId, rowId) =>
            {
                string ticket = (await SignIn(Code())).LinkTicket;
                SetProvider(enabled: false, Issuer);
                await AssertRefused(() => Link(ticket, operatorId));
                await AssertRefused(() => SignIn(Code()));
                SetProvider(enabled: true, "https://other.example.com");
                await AssertRefused(() => Link(ticket, operatorId));

                SetProvider(enabled: true, Issuer);
                Repository<IOperatorIdentityRepository>().Link(rowId, Issuer, _subject, "Pat");
                _service.AfterRedeem = () => SetProvider(enabled: false, Issuer);
                await AssertRefused(() => SignIn(Code()));
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A disabled operator account is refused, and the sign-in log names the account")]
        public async Task SignIn_DisabledAccount_Refused()
        {
            await WithOperator(async (operatorId, rowId) =>
            {
                Repository<IOperatorIdentityRepository>().Link(rowId, Issuer, _subject, "Pat");
                NewBo(isLocalCall: true).DisableOperator(new DisableOperatorArgs { OperatorId = operatorId });

                await AssertRefused(() => SignIn(Code()));

                Assert.Equal(operatorId, _audit.Logins[0].UserId);
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An identity whose subject differs only in case is another person")]
        public async Task SignIn_SubjectInOtherCase_IsNotLinked()
        {
            await WithOperator(async (_, rowId) =>
            {
                Repository<IOperatorIdentityRepository>().Link(rowId, Issuer, _subject, "Pat");

                var result = await SignIn(Code(Identity(subject: _subject.ToUpperInvariant())));

                Assert.Equal(Guid.Empty, result.AccessToken);
                Assert.NotEmpty(result.LinkTicket);
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The identities are not read in a deployment that has neither external sign-in nor its table")]
        public async Task ListIdentities_TableNotRegistered_ReturnsEmpty()
        {
            await WithOperator((operatorId, rowId) =>
            {
                Repository<IOperatorIdentityRepository>().Link(rowId, Issuer, _subject, "Pat");
                Guid token = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password }).AccessToken;
                var context = TestBusinessObjectContext.CreateWithDefineAccess(_fx, new Fakes.FakeDefineAccess { DbCategorySettings = new() });

                Assert.Empty(new SystemBusinessObject(context, token, SysProgIds.System).ListOperatorIdentities(new ListOperatorIdentitiesArgs()).Identities);
                return Task.CompletedTask;
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Unlinking needs the current password, ends the operator's other sessions and keeps the calling one")]
        public async Task Unlink_EndsOtherSessions()
        {
            await WithOperator(async (operatorId, rowId) =>
            {
                var link = Repository<IOperatorIdentityRepository>().Link(rowId, Issuer, _subject, "Pat");
                Guid external = (await SignIn(Code())).AccessToken;
                Guid calling = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password }).AccessToken;
                var listed = Assert.Single(NewBo(calling).ListOperatorIdentities(new ListOperatorIdentitiesArgs()).Identities);
                Assert.Equal((link.RowId, Issuer, "Pat"), (listed.RowId, listed.Issuer, listed.DisplayName));

                var wrong = Assert.Throws<UserMessageException>(() => NewBo(calling).UnlinkOperatorIdentity(
                    new UnlinkOperatorIdentityArgs { IdentityRowId = link.RowId, CurrentPassword = "wrong " + Password }));
                Assert.Equal(PolhemMessages.PasswordIncorrect, wrong.MessageKey);
                Assert.True(IsLive(external));

                NewBo(calling).UnlinkOperatorIdentity(new UnlinkOperatorIdentityArgs { IdentityRowId = link.RowId, CurrentPassword = Password });

                Assert.False(IsLive(external));
                Assert.True(IsLive(calling));
                Assert.Empty(NewBo(calling).ListOperatorIdentities(new ListOperatorIdentitiesArgs()).Identities);
                Assert.Equal(Guid.Empty, (await SignIn(Code())).AccessToken);
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Unlinking an identity that is already gone still ends the other sessions, so a retry completes a failed call")]
        public async Task Unlink_Retry_EndsOtherSessions()
        {
            await WithOperator((operatorId, _) =>
            {
                Guid SignInWithPassword() => NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password }).AccessToken;
                Guid other = SignInWithPassword(), calling = SignInWithPassword();

                Assert.Throws<UserMessageException>(() => NewBo(calling).UnlinkOperatorIdentity(
                    new UnlinkOperatorIdentityArgs { IdentityRowId = Guid.NewGuid(), CurrentPassword = Password }));

                Assert.False(IsLive(other));
                Assert.True(IsLive(calling));
                return Task.CompletedTask;
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Resetting an operator's password unlinks its identities")]
        public async Task ResetPassword_UnlinksIdentities()
        {
            await WithOperator(async (operatorId, rowId) =>
            {
                Repository<IOperatorIdentityRepository>().Link(rowId, Issuer, _subject, "Pat");

                NewBo(isLocalCall: true).ResetOperatorPassword(new ResetOperatorPasswordArgs { OperatorId = operatorId, Password = "another " + Password });

                Assert.Null(Repository<IOperatorIdentityRepository>().Find(Issuer, _subject));
                Assert.Equal(Guid.Empty, (await SignIn(Code())).AccessToken);
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An account reset while an identity is being linked keeps no link")]
        public async Task Link_AccountResetMeanwhile_LeavesNoLink()
        {
            await WithOperator(async (operatorId, _) =>
            {
                string ticket = (await SignIn(Code())).LinkTicket;
                // The ticket is removed after the password check and before the link.
                _service.AfterRemoveTicket = () => NewBo(isLocalCall: true).ResetOperatorPassword(
                    new ResetOperatorPasswordArgs { OperatorId = operatorId, Password = "another " + Password });

                await AssertRefused(() => Link(ticket, operatorId));

                Assert.Null(Repository<IOperatorIdentityRepository>().Find(Issuer, _subject));
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An operator cannot unlink another operator's identity")]
        public async Task Unlink_IdentityOfAnotherOperator_NotFound()
        {
            await WithOperator(async (_, rowId) => await WithOperator((otherId, _) =>
            {
                var link = Repository<IOperatorIdentityRepository>().Link(rowId, Issuer, _subject, "Pat");
                Guid calling = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = otherId, Password = Password }).AccessToken;

                var ex = Assert.Throws<UserMessageException>(() => NewBo(calling).UnlinkOperatorIdentity(
                    new UnlinkOperatorIdentityArgs { IdentityRowId = link.RowId, CurrentPassword = Password }));

                Assert.Equal(PolhemMessages.OperatorIdentityNotFound, ex.MessageKey);
                Assert.NotNull(Repository<IOperatorIdentityRepository>().Find(Issuer, _subject));
                return Task.CompletedTask;
            }));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A company session neither lists nor unlinks operator identities")]
        public void CompanySession_Refused()
        {
            Guid company = TestSessionFactory.CreateAccessToken(_fx);

            Assert.Throws<UserMessageException>(() => NewBo(company).ListOperatorIdentities(new ListOperatorIdentitiesArgs()));
            Assert.Throws<UserMessageException>(() => NewBo(company).UnlinkOperatorIdentity(new UnlinkOperatorIdentityArgs()));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The host lists and removes all identities of an operator, which ends its sessions, and a remote call cannot")]
        public async Task HostCommands_ListAndUnlinkAll()
        {
            await WithOperator(async (operatorId, rowId) =>
            {
                Repository<IOperatorIdentityRepository>().Link(rowId, Issuer, _subject, "Pat");
                Guid external = (await SignIn(Code())).AccessToken;
                var host = NewBo(isLocalCall: true);

                Assert.Single(host.GetOperatorIdentities(new GetOperatorIdentitiesArgs { OperatorId = operatorId }).Identities);
                Assert.Equal(1, host.UnlinkOperatorIdentities(new UnlinkOperatorIdentitiesArgs { OperatorId = operatorId }).UnlinkedCount);

                Assert.False(IsLive(external));
                Assert.Throws<NotSupportedException>(() => NewBo().GetOperatorIdentities(new GetOperatorIdentitiesArgs { OperatorId = operatorId }));
                Assert.Throws<NotSupportedException>(() => NewBo().UnlinkOperatorIdentities(new UnlinkOperatorIdentitiesArgs { OperatorId = operatorId }));
                Assert.Throws<InvalidOperationException>(() => host.GetOperatorIdentities(new GetOperatorIdentitiesArgs { OperatorId = "no-such-operator" }));
            });
        }
    }
}
