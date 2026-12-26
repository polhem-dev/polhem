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

        // Longer than a round trip over the slow link, so an answer that would overwrite the input has arrived.
        private const int SettleMilliseconds = 1000;

        private const string TypedDay = "1111-11-11";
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

        [BrowserTheory]
        [InlineData(false)]
        [InlineData(true)]
        [DisplayName("A key's expiry is not saved from a date filled in halfway, and is saved from a complete one")]
        public async Task Expiry_IncompleteDate_IsNotSaved(bool slow)
        {
            var page = await OpenConsoleAsync(slow);
            var input = await OpenExpiryAsync(page);
            var before = _backend.Keys[0].ExpiredAt;

            // Only one part is typed, so the browser holds a partial date and reports no value.
            await input.FillAsync(string.Empty);
            await input.FocusAsync();
            await page.Keyboard.TypeAsync("12");
            await page.WaitForTimeoutAsync(SettleMilliseconds);
            Assert.True(await input.EvaluateAsync<bool>("e => e.validity.badInput"));
            await page.Locator($"{ExpiryDialog} .polhem-operator-dialog__accept").ClickAsync();
            await page.WaitForTimeoutAsync(SettleMilliseconds);

            await Assertions.Expect(input).ToBeVisibleAsync();
            Assert.Equal(before, _backend.Keys[0].ExpiredAt);

            await input.FillAsync("2030-01-31");
            await page.Locator($"{ExpiryDialog} .polhem-operator-dialog__accept").ClickAsync();

            await Assertions.Expect(page.Locator(ExpiryDialog)).ToHaveCountAsync(0);
            Assert.Equal(new DateTime(2030, 1, 31, 23, 59, 59), _backend.Keys[0].ExpiredAt);
        }

        [BrowserFact]
        [DisplayName("Over a slow link, the answer to one part of a date does not overwrite the parts typed after it")]
        public async Task SlowLink_TypedExpiry_IsKept()
        {
            var page = await OpenConsoleAsync(slow: true);
            var input = await OpenExpiryAsync(page);

            await TypeDateAsync(page, input);

            await Assertions.Expect(input).ToHaveValueAsync(TypedDay);
        }

        [BrowserFact]
        [DisplayName("Over a slow link, the expiry typed for a new key is kept")]
        public async Task SlowLink_TypedExpiryOfNewKey_IsKept()
        {
            var page = await OpenConsoleAsync(slow: true);
            await page.Locator(".polhem-operator__issue").ClickAsync();
            var input = page.Locator(".polhem-operator-issue-dialog input[type=date]");
            await input.FillAsync("2027-06-30");

            await TypeDateAsync(page, input);

            await Assertions.Expect(input).ToHaveValueAsync(TypedDay);
        }

        [BrowserTheory]
        [InlineData("from")]
        [InlineData("to")]
        [DisplayName("Over a slow link, a date typed into the audit log's period is kept")]
        public async Task SlowLink_TypedAuditLogDay_IsKept(string side)
        {
            var page = await OpenConsoleAsync(slow: true);
            await page.Locator(".polhem-operator__tab", new PageLocatorOptions { HasText = "Audit log" }).ClickAsync();
            var input = page.Locator($".polhem-operator__{side} input[type=date], input[type=date].polhem-operator__{side}");
            await Assertions.Expect(input).Not.ToHaveValueAsync(string.Empty);

            await TypeDateAsync(page, input);

            await Assertions.Expect(input).ToHaveValueAsync(TypedDay);
        }

        // The browser reports a change after every key that leaves a whole date, so the answers to the first keys arrive
        // while the later ones are typed. The digits are all alike because the order of the parts follows the machine.
        private static async Task TypeDateAsync(IPage page, ILocator input)
        {
            // An input that opens with its dialog takes the focus when the server says so, which starts the date over.
            await page.WaitForTimeoutAsync(SettleMilliseconds);
            await input.FocusAsync();
            await page.Keyboard.TypeAsync("11111111", new KeyboardTypeOptions { Delay = 120 });
            await page.WaitForTimeoutAsync(SettleMilliseconds);
        }

        private async Task<IPage> OpenConsoleAsync(bool slow)
        {
            var page = await _fixture.Browser.NewPageAsync(new BrowserNewPageOptions { Locale = "en-US", ViewportSize = new ViewportSize { Width = 1100, Height = 800 } });
            await page.GotoAsync((slow ? _fixture.SlowAddress : _fixture.Address) + "/operator/sign-in");
            await page.Locator("body[data-interactive]").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached });
            await page.Locator(".polhem-shell-signin--operator input:not([type=password])").FillAsync(ShellTestBackend.OperatorId);
            await page.Locator("input[type=password]").FillAsync("secret");
            await page.Keyboard.PressAsync("Enter");
            await page.Locator(".polhem-operator__tab", new PageLocatorOptions { HasText = "API keys" }).ClickAsync();
            await page.Locator(".polhem-operator-table tbody tr").First.WaitForAsync();
            return page;
        }

        private static async Task<ILocator> OpenExpiryAsync(IPage page)
        {
            await page.Locator(".polhem-operator-table tbody tr").First.Locator(".polhem-operator__expiry").ClickAsync();
            var input = page.Locator($"{ExpiryDialog} input[type=date]");
            await Assertions.Expect(input).ToBeVisibleAsync();
            return input;
        }
    }
}
