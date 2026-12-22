using System.ComponentModel;
using Microsoft.Playwright;
using Polhem.Web.Blazor.BehaviorTests;

namespace Polhem.Web.Blazor.BrowserTests
{
    /// <summary>
    /// What the operator console does only in a real browser: a date input that is filled in halfway reports an empty
    /// value, which must not be taken for "never expires".
    /// </summary>
    public abstract class OperatorConsoleTests
    {
        private const string ExpiryDialog = ".polhem-operator-expiry-dialog";
        private readonly BrowserSiteFixture _fixture;
        private readonly OperatorConsoleTestBackend _backend;

        /// <summary>
        /// Initializes a new instance of <see cref="OperatorConsoleTests"/>.
        /// </summary>
        /// <param name="fixture">The site and the browser.</param>
        /// <param name="backend">What the console asks.</param>
        protected OperatorConsoleTests(BrowserSiteFixture fixture, OperatorConsoleTestBackend backend)
        {
            _fixture = fixture;
            _backend = backend;
        }

        [BrowserFact]
        [DisplayName("A key's expiry is not saved from a date filled in halfway, and is saved from a complete one")]
        public async Task Expiry_IncompleteDate_IsNotSaved()
        {
            var page = await _fixture.Browser.NewPageAsync(new BrowserNewPageOptions { Locale = "en-US", ViewportSize = new ViewportSize { Width = 1100, Height = 800 } });
            await page.GotoAsync(_fixture.Address + "/operator/sign-in");
            await page.Locator("body[data-interactive]").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached });
            await page.Locator(".polhem-shell-signin--operator input:not([type=password])").FillAsync(ShellTestBackend.OperatorId);
            await page.Locator("input[type=password]").FillAsync("secret");
            await page.Keyboard.PressAsync("Enter");
            var before = _backend.Keys[0].ExpiredAt;
            await page.Locator(".polhem-operator-table tbody tr").First.Locator(".polhem-operator__expiry").ClickAsync();
            var input = page.Locator($"{ExpiryDialog} input[type=date]");
            await Assertions.Expect(input).ToHaveValueAsync("2027-06-30");

            // Only the month is typed, so the browser holds a partial date and reports no value.
            await input.FillAsync(string.Empty);
            await input.FocusAsync();
            await page.Keyboard.TypeAsync("12");
            Assert.True(await input.EvaluateAsync<bool>("e => e.validity.badInput"));
            await page.Locator($"{ExpiryDialog} .polhem-operator-dialog__accept").ClickAsync();
            await page.WaitForTimeoutAsync(500);

            await Assertions.Expect(input).ToBeVisibleAsync();
            Assert.Equal(before, _backend.Keys[0].ExpiredAt);

            await input.FillAsync("2030-01-31");
            await page.Locator($"{ExpiryDialog} .polhem-operator-dialog__accept").ClickAsync();

            await Assertions.Expect(page.Locator(ExpiryDialog)).ToHaveCountAsync(0);
            Assert.Equal(new DateTime(2030, 1, 31, 23, 59, 59), _backend.Keys[0].ExpiredAt);
        }
    }
}
