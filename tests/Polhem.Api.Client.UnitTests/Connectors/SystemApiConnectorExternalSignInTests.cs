using System.ComponentModel;
using Polhem.Api.Client.Connectors;
using Polhem.Api.Core.Messages.System;
using Polhem.Definition;
using Polhem.Definition.Identity;

namespace Polhem.Api.Client.UnitTests.Connectors
{
    /// <summary>
    /// Tests of the external sign-in methods of <see cref="SystemApiConnector"/>: what each sends, and when the client ends
    /// up signed in.
    /// </summary>
    public class SystemApiConnectorExternalSignInTests
    {
        private static (SystemApiConnector Connector, FakeApiTransport Transport) Create(object resultValue)
        {
            var transport = new FakeApiTransport(call => FakeApiTransport.Answer(call, resultValue));
            return (new SystemApiConnector(TestClients.Fake(transport)), transport);
        }

        private static void AssertMethod(FakeApiTransport transport, string action)
            => Assert.Equal($"{SysProgIds.System}.{action}", transport.LastCall!.Method);

        [Fact]
        [DisplayName("OperatorExternalLoginAsync sends the code and signs the client in when the result has a session")]
        public async Task OperatorExternalLoginAsync_Session_SignsIn()
        {
            var token = Guid.NewGuid();
            var (connector, transport) = Create(new OperatorExternalLoginResponse { AccessToken = token, TimeZone = "Asia/Taipei" });

            await connector.OperatorExternalLoginAsync("corp", "the-code", "the-verifier");

            AssertMethod(transport, SystemActions.OperatorExternalLogin);
            var sent = transport.LastCall!.SentValue<OperatorExternalLoginRequest>();
            Assert.Equal(("corp", "the-code", "the-verifier"), (sent.ProviderId, sent.Code, sent.CodeVerifier));
            Assert.NotEmpty(sent.ClientPublicKey);
            Assert.Equal(token, connector.Client.Session.Credentials.AccessToken);
        }

        [Fact]
        [DisplayName("OperatorExternalLoginAsync leaves the credentials as they were when the result is a link ticket")]
        public async Task OperatorExternalLoginAsync_Ticket_KeepsCredentials()
        {
            var (connector, _) = Create(new OperatorExternalLoginResponse { LinkTicket = "ticket" });
            var before = connector.Client.Session.Credentials.AccessToken;

            var result = await connector.OperatorExternalLoginAsync("corp", "the-code", "the-verifier");

            Assert.Equal("ticket", result.LinkTicket);
            Assert.Equal(before, connector.Client.Session.Credentials.AccessToken);
        }

        [Fact]
        [DisplayName("LinkOperatorIdentityAsync sends the ticket and the credentials and signs the client in")]
        public async Task LinkOperatorIdentityAsync_SignsIn()
        {
            var token = Guid.NewGuid();
            var (connector, transport) = Create(new LinkOperatorIdentityResponse { AccessToken = token });

            await connector.LinkOperatorIdentityAsync("ticket", "the-verifier", "ops1", "secret");

            AssertMethod(transport, SystemActions.LinkOperatorIdentity);
            var sent = transport.LastCall!.SentValue<LinkOperatorIdentityRequest>();
            Assert.Equal(("ticket", "the-verifier", "ops1", "secret"), (sent.LinkTicket, sent.CodeVerifier, sent.OperatorId, sent.Password));
            Assert.Equal(token, connector.Client.Session.Credentials.AccessToken);
        }

        [Fact]
        [DisplayName("The calls about the operator's own identities send their arguments")]
        public async Task OwnIdentities_SendArguments()
        {
            var (signIn, signInTransport) = Create(new ListSignInProvidersResponse { StartUrl = "https://erp.example.com/start" });
            Assert.Equal("https://erp.example.com/start", (await signIn.ListSignInProvidersAsync()).StartUrl);
            AssertMethod(signInTransport, SystemActions.ListSignInProviders);

            var (list, listTransport) = Create(new ListOperatorIdentitiesResponse());
            await list.ListOperatorIdentitiesAsync();
            AssertMethod(listTransport, SystemActions.ListOperatorIdentities);

            var rowId = Guid.NewGuid();
            var (unlink, unlinkTransport) = Create(new UnlinkOperatorIdentityResponse());
            await unlink.UnlinkOperatorIdentityAsync(rowId, "secret");
            AssertMethod(unlinkTransport, SystemActions.UnlinkOperatorIdentity);
            var sent = unlinkTransport.LastCall!.SentValue<UnlinkOperatorIdentityRequest>();
            Assert.Equal((rowId, "secret"), (sent.IdentityRowId, sent.CurrentPassword));
        }

        [Fact]
        [DisplayName("The calls about another operator's identities send the operator id")]
        public async Task OperatorIdentities_SendOperatorId()
        {
            var (get, getTransport) = Create(new GetOperatorIdentitiesResponse());
            await get.GetOperatorIdentitiesAsync("ops1");
            AssertMethod(getTransport, SystemActions.GetOperatorIdentities);
            Assert.Equal("ops1", getTransport.LastCall!.SentValue<GetOperatorIdentitiesRequest>().OperatorId);

            var (unlink, unlinkTransport) = Create(new UnlinkOperatorIdentitiesResponse());
            await unlink.UnlinkOperatorIdentitiesAsync("ops1");
            AssertMethod(unlinkTransport, SystemActions.UnlinkOperatorIdentities);
            Assert.Equal("ops1", unlinkTransport.LastCall!.SentValue<UnlinkOperatorIdentitiesRequest>().OperatorId);
        }

        [Fact]
        [DisplayName("The identity provider calls send their arguments")]
        public async Task IdentityProviders_SendArguments()
        {
            var (list, listTransport) = Create(new ListIdentityProvidersResponse());
            await list.ListIdentityProvidersAsync();
            AssertMethod(listTransport, SystemActions.ListIdentityProviders);

            var (save, saveTransport) = Create(new SaveIdentityProviderResponse { Saved = true });
            await save.SaveIdentityProviderAsync(new SaveIdentityProviderRequest { ProviderId = "corp", ClientSecret = "secret" });
            AssertMethod(saveTransport, SystemActions.SaveIdentityProvider);
            Assert.Equal("secret", saveTransport.LastCall!.SentValue<SaveIdentityProviderRequest>().ClientSecret);

            var (enable, enableTransport) = Create(new SetIdentityProviderEnabledResponse());
            await enable.SetIdentityProviderEnabledAsync("corp", true);
            AssertMethod(enableTransport, SystemActions.SetIdentityProviderEnabled);
            var enabled = enableTransport.LastCall!.SentValue<SetIdentityProviderEnabledRequest>();
            Assert.Equal(("corp", true), (enabled.ProviderId, enabled.Enabled));

            var (test, testTransport) = Create(new TestIdentityProviderResponse());
            await test.TestIdentityProviderAsync(IdentityProviderKind.Google, "https://accounts.google.com");
            AssertMethod(testTransport, SystemActions.TestIdentityProvider);
            var tested = testTransport.LastCall!.SentValue<TestIdentityProviderRequest>();
            Assert.Equal((IdentityProviderKind.Google, "https://accounts.google.com"), (tested.Kind, tested.Issuer));
        }
    }
}
