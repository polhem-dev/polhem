using System.Buffers.Text;
using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Playwright;
using Polhem.Web.Blazor.BehaviorTests;

namespace Polhem.Web.Blazor.BrowserTests
{
    /// <summary>
    /// What an operator's external sign-in does only in a real browser: the redirect ends the circuit, and the page that
    /// comes back finds the sign-in in the storage of its tab.
    /// </summary>
    public abstract class ExternalSignInTests
    {
        private const string SignInPath = "/operator/sign-in";

        // Coming back loads the whole page and its scripts again, which takes seconds over the slow link.
        private const float ReturnTimeout = 25000;
        private readonly BrowserSiteFixture _fixture;
        private readonly ShellTestBackend _backend;
        private readonly FakeIdentityProvider _provider;

        /// <summary>
        /// Initializes a new instance of <see cref="ExternalSignInTests"/>.
        /// </summary>
        /// <param name="fixture">The site and the browser.</param>
        /// <param name="backend">What the shell asks.</param>
        /// <param name="provider">Where the browser is sent.</param>
        protected ExternalSignInTests(BrowserSiteFixture fixture, ShellTestBackend backend, FakeIdentityProvider provider)
        {
            _fixture = fixture;
            _backend = backend;
            _provider = provider;
        }

        [BrowserTheory]
        [InlineData(false)]
        [InlineData(true)]
        [DisplayName("An operator leaves for the provider and comes back to the console, and a reload does not send the code again")]
        public async Task SignIn_LinkedIdentity_OpensConsole(bool slow)
        {
            var page = await OpenAsync(slow, "code=" + ShellTestBackend.LinkedCode);
            int sent = _backend.ExternalLogins.Count;

            await ProviderButton(page).ClickAsync();

            await Assertions.Expect(page.Locator(".polhem-shell__user")).ToHaveTextAsync("Ops (operator)", new() { Timeout = ReturnTimeout });
            Assert.EndsWith(SignInPath, page.Url, StringComparison.Ordinal);
            var (provider, _, verifier) = Assert.Single(_backend.ExternalLogins.Skip(sent));
            Assert.Equal("entra", provider);
            Assert.Equal(_provider.Challenge, Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))));

            await page.ReloadAsync();
            await Assertions.Expect(ProviderButton(page)).ToBeVisibleAsync();
            Assert.Equal(sent + 1, _backend.ExternalLogins.Count);
        }

        [BrowserTheory]
        [InlineData(false)]
        [InlineData(true)]
        [DisplayName("A new identity is linked with the operator's password, and Enter right after the password sends what was typed")]
        public async Task SignIn_NewIdentity_LinksAccount(bool slow)
        {
            var page = await OpenAsync(slow, "code=" + ShellTestBackend.NewIdentityCode);
            await ProviderButton(page).ClickAsync();
            var form = page.Locator("form.polhem-shell-signin__link");
            await Assertions.Expect(page.Locator(".polhem-shell-signin__verified")).ToContainTextAsync("pat@example.com", new() { Timeout = ReturnTimeout });

            await form.Locator("input:not([type=password])").FillAsync(ShellTestBackend.OperatorId);
            await form.Locator("input[type=password]").FillAsync(ShellTestBackend.CurrentPassword);
            await page.Keyboard.PressAsync("Enter");

            await Assertions.Expect(page.Locator(".polhem-shell__user")).ToHaveTextAsync("Ops (operator)", new() { Timeout = ReturnTimeout });
            Assert.Equal(ShellTestBackend.OperatorId, _backend.Links[^1].OperatorId);
        }

        [BrowserTheory]
        [InlineData(false)]
        [InlineData(true)]
        [DisplayName("A sign-in the provider refused returns to a usable password form with the message")]
        public async Task SignIn_Refused_ReturnsToForm(bool slow)
        {
            var page = await OpenAsync(slow, "error=access_denied");

            await ProviderButton(page).ClickAsync();

            await Assertions.Expect(page.Locator(".polhem-shell-signin__external-error")).ToContainTextAsync("was not accepted", new() { Timeout = ReturnTimeout });
            await page.Locator(".polhem-shell-signin--operator input:not([type=password])").FillAsync(ShellTestBackend.OperatorId);
            await page.Locator("input[type=password]").FillAsync("secret");
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(page.Locator(".polhem-shell__user")).ToHaveTextAsync("Ops (operator)", new() { Timeout = ReturnTimeout });
        }

        [BrowserFact]
        [DisplayName("A tab that started no sign-in does not use a code from its address")]
        public async Task ReturnAddress_OtherTab_IsRefused()
        {
            var page = await OpenAsync(slow: false, "code=" + ShellTestBackend.LinkedCode);
            int sent = _backend.ExternalLogins.Count;

            await page.GotoAsync($"{_fixture.Address}{SignInPath}?code={ShellTestBackend.LinkedCode}");

            await Assertions.Expect(page.Locator(".polhem-shell-signin__external-error")).ToBeVisibleAsync();
            Assert.Equal(sent, _backend.ExternalLogins.Count);
        }

        private static ILocator ProviderButton(IPage page) => page.Locator(".polhem-shell-signin__provider").First;

        private async Task<IPage> OpenAsync(bool slow, string answer)
        {
            string address = slow ? _fixture.SlowAddress : _fixture.Address;
            _provider.Answer = answer;
            _backend.StartUrl = address + FakeIdentityProvider.StartPath;
            var page = await _fixture.Browser.NewPageAsync(new BrowserNewPageOptions { Locale = "en-US", ViewportSize = new ViewportSize { Width = 1100, Height = 800 } });
            await page.GotoAsync(address + SignInPath);
            return page;
        }
    }
}
