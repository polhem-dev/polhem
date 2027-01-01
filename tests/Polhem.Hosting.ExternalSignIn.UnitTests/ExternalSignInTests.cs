using System.ComponentModel;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Business.Security;
using Polhem.Definition.Identity;

namespace Polhem.Hosting.ExternalSignIn.UnitTests
{
    /// <summary>
    /// Tests of the endpoints, the one-time codes and the tickets of external sign-in against a provider in memory.
    /// </summary>
    public class ExternalSignInTests
    {
        private static IdentityProviderInfo With(IdentityProviderInfo info, bool enabled = true, string? issuer = null, string? secret = null,
            IdentityProviderClientAuthentication authentication = IdentityProviderClientAuthentication.Automatic) => new()
            {
                ProviderId = info.ProviderId, ProviderName = info.ProviderName, Issuer = issuer ?? info.Issuer, ClientId = info.ClientId,
                ProtectedClientSecret = secret ?? info.ProtectedClientSecret, ClientAuthentication = authentication, Enabled = enabled,
            };

        private static void AssertLogsHoldNoSecret(SignInHost host, string code)
        {
            string logs = string.Join("\n", host.Logs);
            foreach (string secret in new[] { SignInHost.ClientSecret, host.Verifier, FakeProvider.AccessToken, "provider-code", code })
            {
                if (secret.Length > 0) { Assert.DoesNotContain(secret, logs, StringComparison.Ordinal); }
            }
        }

        [Fact]
        [DisplayName("A sign-in returns a one-time code that gives the verified identity once, to whoever has the verifier")]
        public async Task SignIn_ReturnsCodeForIdentity()
        {
            await using var host = await SignInHost.StartAsync();

            var response = await host.SignInAsync();

            Assert.Equal("https://erp.example.com/auth/external/callback", host.Service.CallbackUrl);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.StartsWith(SignInHost.ReturnUrl + "?code=", response.Headers.Location!.ToString(), StringComparison.Ordinal);
            Assert.True(response.Headers.CacheControl!.NoStore);
            Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
            Assert.DoesNotContain(FakeProvider.AccessToken, response.Headers.Location.ToString(), StringComparison.Ordinal);
            string code = SignInHost.ReadReturned(response, "code");
            var identity = await host.Service.RedeemOperatorCodeAsync("google", code, host.Verifier);
            Assert.Equal(new ExternalIdentity("google", FakeProvider.Issuer, "subject-1", "Pat Example"), identity);
            Assert.Null(await host.Service.RedeemOperatorCodeAsync("google", code, host.Verifier));
            AssertLogsHoldNoSecret(host, code);
        }

        [Fact]
        [DisplayName("A code is refused with another verifier or for another provider")]
        public async Task Redeem_AnotherVerifierOrProvider_IsNull()
        {
            await using var host = await SignInHost.StartAsync();
            string first = SignInHost.ReadReturned(await host.SignInAsync(), "code");
            string second = SignInHost.ReadReturned(await host.SignInAsync(), "code");

            Assert.Null(await host.Service.RedeemOperatorCodeAsync("google", first, new string('a', 43)));
            Assert.Null(await host.Service.RedeemOperatorCodeAsync("other", second, host.Verifier));
            Assert.Null(await host.Service.RedeemOperatorCodeAsync("google", string.Empty, string.Empty));
        }

        [Fact]
        [DisplayName("An expired code is refused")]
        public async Task Redeem_ExpiredCode_IsNull()
        {
            await using var host = await SignInHost.StartAsync(options => options.CodeLifetime = TimeSpan.FromMilliseconds(50));
            string code = SignInHost.ReadReturned(await host.SignInAsync(), "code");

            await Task.Delay(300);

            Assert.Null(await host.Service.RedeemOperatorCodeAsync("google", code, host.Verifier));
        }

        [Fact]
        [DisplayName("A desktop application gets the code on its loopback address, with the state it passed")]
        public async Task SignIn_LoopbackReturnUrl_ReturnsCode()
        {
            await using var host = await SignInHost.StartAsync();
            string returnUrl = "http://127.0.0.1:51234/callback?state=" + new string('s', 43);

            var response = await host.SignInAsync(returnUrl);

            Assert.StartsWith(returnUrl + "&code=", response.Headers.Location!.ToString(), StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A sign-in does not start for a disabled or unknown provider, an unregistered return address or a malformed challenge")]
        public async Task Start_NotAccepted_IsBadRequest()
        {
            await using var host = await SignInHost.StartAsync();

            Assert.Equal(HttpStatusCode.BadRequest, (await host.OpenStartAsync(provider: "other")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await host.OpenStartAsync(provider: string.Empty)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await host.OpenStartAsync(returnUrl: "https://attacker.example.com/")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await host.OpenStartAsync(challenge: "short")).StatusCode);
            host.Info = With(host.Info, enabled: false);
            var disabled = await host.OpenStartAsync();
            Assert.Equal(HttpStatusCode.BadRequest, disabled.StatusCode);
            Assert.Null(disabled.Headers.Location);
        }

        [Fact]
        [DisplayName("A provider that cannot be reached, a secret that cannot be read and a failing database give 503 without details")]
        public async Task Start_Failure_IsUnavailable()
        {
            await using var host = await SignInHost.StartAsync();
            async Task AssertUnavailable()
            {
                var response = await host.OpenStartAsync();
                Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
                Assert.Equal("External sign-in is not available right now. Try again later.", await response.Content.ReadAsStringAsync());
            }

            host.Provider.Unreachable = true;
            await AssertUnavailable();
            // The failure is kept for a moment, so visitors cannot make the server ask an unreachable provider at their pace.
            await AssertUnavailable();
            Assert.Equal(1, host.Provider.Requests);
            host.Provider.Unreachable = false;
            host.Clock.Shift = TimeSpan.FromSeconds(11);
            Assert.Equal(HttpStatusCode.Redirect, (await host.OpenStartAsync()).StatusCode);
            string secret = host.Info.ProtectedClientSecret;
            host.Info = With(host.Info, secret: "stored-in-the-clear");
            await AssertUnavailable();
            Assert.DoesNotContain("stored-in-the-clear", string.Join("\n", host.Logs), StringComparison.Ordinal);
            host.Info = With(host.Info, secret: secret);
            host.ReadFailure = new InvalidOperationException("database down");
            await AssertUnavailable();
        }

        [Fact]
        [DisplayName("An error of the provider, a failure to read the settings and a provider disabled meanwhile reach the front end as an error")]
        public async Task Callback_Failure_ReturnsErrorToFrontEnd()
        {
            await using var host = await SignInHost.StartAsync();

            Assert.Equal("access_denied", SignInHost.ReadReturned(await host.SignInAsync(error: "access_denied"), "error"));
            var failed = await host.SignInAsync(beforeCallback: () => host.ReadFailure = new InvalidOperationException("database down"));
            Assert.Equal("sign_in_failed", SignInHost.ReadReturned(failed, "error"));
            host.ReadFailure = null;
            var disabled = await host.SignInAsync(beforeCallback: () => host.Info = With(host.Info, enabled: false));
            Assert.Empty(SignInHost.ReadReturned(disabled, "code"));
            Assert.NotEmpty(SignInHost.ReadReturned(disabled, "error"));
        }

        [Fact]
        [DisplayName("A provider that returns no ID token signs nobody in")]
        public async Task Callback_NoIdToken_IsRefused()
        {
            await using var host = await SignInHost.StartAsync();
            host.Provider.ReturnIdToken = false;

            var response = await host.SignInAsync();

            Assert.Empty(SignInHost.ReadReturned(response, "code"));
            Assert.Equal("sign_in_failed", SignInHost.ReadReturned(response, "error"));
            AssertLogsHoldNoSecret(host, string.Empty);
        }

        [Fact]
        [DisplayName("A callback without a sign-in of this browser is a bad request that redirects nowhere")]
        public async Task Callback_Unsolicited_IsBadRequest()
        {
            await using var host = await SignInHost.StartAsync();

            var response = await host.SendAsync("/auth/external/callback?code=x&state=y");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Null(response.Headers.Location);
        }

        [Theory]
        [InlineData(IdentityProviderClientAuthentication.Automatic, true)]
        [InlineData(IdentityProviderClientAuthentication.Basic, true)]
        [InlineData(IdentityProviderClientAuthentication.Post, false)]
        [DisplayName("The client secret is sent as the settings say, or as the discovery document says when they leave it open")]
        public async Task SignIn_ClientAuthentication_FollowsSettings(IdentityProviderClientAuthentication authentication, bool inHeader)
        {
            await using var host = await SignInHost.StartAsync();
            host.Info = With(host.Info, authentication: authentication);

            await host.SignInAsync();

            Assert.Equal(inHeader, host.Provider.TokenRequest.Authorization is not null);
            Assert.Equal(!inHeader, host.Provider.TokenRequest.Body.Contains("client_secret=", StringComparison.Ordinal));
            Assert.Contains("redirect_uri=" + Uri.EscapeDataString("https://erp.example.com/auth/external/callback"),
                host.Provider.TokenRequest.Body, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("The discovery document is read once for several sign-ins, and again when the address changes")]
        public async Task Start_DiscoveryDocument_IsCached()
        {
            await using var host = await SignInHost.StartAsync();
            await host.OpenStartAsync();
            await host.SignInAsync();
            Assert.Equal(1, host.Provider.DiscoveryRequests);

            host.Info = With(host.Info, issuer: FakeProvider.Issuer + "/");
            await host.OpenStartAsync();

            Assert.Equal(2, host.Provider.DiscoveryRequests);
        }

        [Fact]
        [DisplayName("TestProviderAsync accepts a document of the address and says what is wrong with another")]
        public async Task TestProvider_ReportsProblem()
        {
            await using var host = await SignInHost.StartAsync();
            var service = host.Service;

            Assert.Empty(await service.TestProviderAsync(FakeProvider.Issuer));
            host.Provider.DocumentIssuer = "https://other.example.com";
            Assert.NotEmpty(await service.TestProviderAsync(FakeProvider.Issuer));
            host.Provider.DiscoveryBody = "<html>";
            Assert.Equal("The address does not return a discovery document.", await service.TestProviderAsync(FakeProvider.Issuer));
            host.Provider.DiscoveryStatus = HttpStatusCode.NotFound;
            Assert.Contains("404", await service.TestProviderAsync(FakeProvider.Issuer), StringComparison.Ordinal);
            host.Provider.Unreachable = true;
            Assert.Equal("The provider cannot be reached from the server.", await service.TestProviderAsync(FakeProvider.Issuer));
        }

        [Fact]
        [DisplayName("A link ticket gives the identity back with its verifier until it is removed")]
        public async Task LinkTicket_BoundToVerifier()
        {
            await using var host = await SignInHost.StartAsync();
            var service = host.Service;
            var identity = new ExternalIdentity("google", FakeProvider.Issuer, "subject-1", "Pat");

            string ticket = await service.CreateLinkTicketAsync(identity, host.Verifier);

            Assert.Equal(identity, await service.FindLinkTicketAsync(ticket, host.Verifier));
            Assert.Equal(identity, await service.FindLinkTicketAsync(ticket, host.Verifier));
            Assert.Null(await service.FindLinkTicketAsync(ticket, "another"));
            Assert.Null(await service.FindLinkTicketAsync(string.Empty, host.Verifier));
            Assert.Null(await service.FindLinkTicketAsync(new string('a', 43), host.Verifier));
            await service.RemoveLinkTicketAsync(ticket);
            Assert.Null(await service.FindLinkTicketAsync(ticket, host.Verifier));
        }

        [Theory]
        [InlineData("")]
        [InlineData("erp.example.com")]
        [InlineData("http://erp.example.com")]
        [InlineData("https://erp.example.com?a=b")]
        [DisplayName("A public address that is missing or not https is refused at registration")]
        public void Add_UnacceptableBaseUrl_Throws(string baseUrl)
            => Assert.Throws<ArgumentException>(() => new ServiceCollection().AddPolhemExternalSignIn(options =>
            {
                options.PublicBaseUrl = baseUrl;
                options.ReturnUrls.Add(SignInHost.ReturnUrl);
            }));

        [Theory]
        [InlineData("auth")]
        [InlineData("/")]
        [InlineData("/auth/")]
        [InlineData("/auth/{id}")]
        [DisplayName("A path prefix that is not a plain path is refused at registration")]
        public void Add_UnacceptablePrefix_Throws(string prefix)
            => Assert.Throws<ArgumentException>(() => new ServiceCollection().AddPolhemExternalSignIn(options =>
            {
                options.PublicBaseUrl = "https://erp.example.com";
                options.PathPrefix = prefix;
                options.ReturnUrls.Add(SignInHost.ReturnUrl);
            }));

        [Fact]
        [DisplayName("Registration without a return address is refused, and so is mapping without registration")]
        public async Task MissingSetup_Throws()
        {
            Assert.Throws<ArgumentException>(() => new ServiceCollection().AddPolhemExternalSignIn(options => options.PublicBaseUrl = "https://erp.example.com"));
            await using var app = WebApplication.CreateSlimBuilder().Build();
            Assert.Throws<InvalidOperationException>(() => app.MapPolhemExternalSignIn());
        }
    }
}
