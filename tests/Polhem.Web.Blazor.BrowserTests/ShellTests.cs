using System.ComponentModel;
using Microsoft.Playwright;
using Polhem.Definition;
using Polhem.Web.Blazor.BehaviorTests;

namespace Polhem.Web.Blazor.BrowserTests
{
    /// <summary>
    /// What the shell does only in a real browser: submitting with Enter after typing, what a password manager sees, and
    /// the menu sliding over the page on a narrow screen.
    /// </summary>
    public abstract class ShellTests
    {
        private const string Drawer = ".polhem-shell__nav";
        private readonly BrowserSiteFixture _fixture;
        private readonly ShellTestBackend _shellBackend;

        /// <summary>
        /// Initializes a new instance of <see cref="ShellTests"/>.
        /// </summary>
        /// <param name="fixture">The site and the browser.</param>
        /// <param name="shellBackend">The backend of the site's shell.</param>
        protected ShellTests(BrowserSiteFixture fixture, ShellTestBackend shellBackend)
        {
            _fixture = fixture;
            _shellBackend = shellBackend;
        }

        private async Task<IPage> OpenAsync(int width = 1000, bool slow = false)
        {
            var page = await _fixture.Browser.NewPageAsync(new BrowserNewPageOptions { ViewportSize = new ViewportSize { Width = width, Height = 700 } }).ConfigureAwait(false);
            await page.GotoAsync((slow ? _fixture.SlowAddress : _fixture.Address) + "/shell").ConfigureAwait(false);
            await page.Locator("body[data-interactive]").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached }).ConfigureAwait(false);
            return page;
        }

        private static async Task SignInAsync(IPage page)
        {
            await page.Locator("input[type=password]").FillAsync("secret");
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(page.Locator("#shell-page")).ToBeVisibleAsync();
        }

        [BrowserFact]
        [DisplayName("Enter right after typing signs in with what was typed")]
        public async Task TypeThenEnter_SendsTypedValues()
        {
            var page = await OpenAsync();
            await page.Locator("input[autocomplete=username]").FillAsync("typed-user");

            await SignInAsync(page);

            Assert.Equal((ShellTestBackend.Company, "typed-user", "secret"), _shellBackend.LastLogin);
        }

        [BrowserFact]
        [DisplayName("Over a slow link a double click on Sign out ends the session once and leaves the page")]
        public async Task SlowLink_DoubleClickSignOut_EndsSessionOnce()
        {
            var page = await OpenAsync(slow: true);
            await SignInAsync(page);
            int ended = _shellBackend.LogoutCount;

            await page.Locator(".polhem-shell__signout").DblClickAsync();

            // Signing out goes to the site's root, which in this site is a page outside the shell.
            await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/");
            await Assertions.Expect(page.Locator("#shell-page")).ToHaveCountAsync(0);
            // Longer than the link's round trip, so the second click has arrived.
            await page.WaitForTimeoutAsync(800);
            Assert.Equal(ended + 1, _shellBackend.LogoutCount);
        }

        [BrowserFact]
        [DisplayName("A password manager can tell the user-id and password inputs apart")]
        public async Task Inputs_CarryAutocomplete()
        {
            var page = await OpenAsync();

            await Assertions.Expect(page.Locator("input[autocomplete=username]")).ToHaveCountAsync(1);
            await Assertions.Expect(page.Locator("input[type=password][autocomplete=current-password]")).ToHaveCountAsync(1);
        }

        [BrowserFact]
        [DisplayName("A page taller than the window scrolls with the mouse wheel")]
        public async Task TallPage_ScrollsWithTheWheel()
        {
            var page = await OpenAsync();
            await SignInAsync(page);
            float before = (await page.Locator("#shell-page").BoundingBoxAsync())!.Y;

            // NOTE: The wheel, not a locator: Playwright scrolls an element into view even where the user cannot scroll.
            await page.Mouse.MoveAsync(600, 400);
            await page.Mouse.WheelAsync(0, 800);

            for (int attempt = 0; attempt < 20 && (await page.Locator("#shell-page").BoundingBoxAsync())!.Y >= before - 100; attempt++)
                await page.WaitForTimeoutAsync(100);
            float after = (await page.Locator("#shell-page").BoundingBoxAsync())!.Y;
            Assert.True(after < before - 100, $"The page stayed at {after} after scrolling from {before}.");
        }

        [BrowserFact]
        [DisplayName("On a wide screen the menu shows, and the button hides it")]
        public async Task Wide_ButtonHidesMenu()
        {
            var page = await OpenAsync();
            await SignInAsync(page);
            await Assertions.Expect(page.Locator(".polhem-shell-nav a")).ToBeInViewportAsync();

            await page.Locator(".polhem-shell__menu-button").ClickAsync();

            await Assertions.Expect(page.Locator(".polhem-shell-nav a")).Not.ToBeInViewportAsync();
        }

        [BrowserFact]
        [DisplayName("On a narrow screen the menu starts hidden, the button opens it, and picking a form closes it")]
        public async Task Narrow_PickingFormClosesMenu()
        {
            var page = await OpenAsync(width: 500);
            await SignInAsync(page);
            await Assertions.Expect(page.Locator(".polhem-shell-nav a")).Not.ToBeInViewportAsync();

            await page.Locator(".polhem-shell__menu-button").ClickAsync();
            await Assertions.Expect(page.Locator(".polhem-shell-nav a")).ToBeInViewportAsync();
            await page.Locator(".polhem-shell-nav a").ClickAsync();

            await Assertions.Expect(page.Locator(".polhem-shell-nav a")).Not.ToBeInViewportAsync();
            await page.WaitForURLAsync("**/form/Order");
        }

        [BrowserFact]
        [DisplayName("On a narrow screen a click on the page beside the open menu closes it")]
        public async Task Narrow_OverlayClickClosesMenu()
        {
            var page = await OpenAsync(width: 500);
            await SignInAsync(page);
            await page.Locator(".polhem-shell__menu-button").ClickAsync();
            await Assertions.Expect(page.Locator(Drawer + " a")).ToBeInViewportAsync();

            await page.Mouse.ClickAsync(450, 400);

            await Assertions.Expect(page.Locator(Drawer + " a")).Not.ToBeInViewportAsync();
        }

        private const string CurrentPassword = ".polhem-password-dialog__current input";

        [BrowserTheory]
        [InlineData(false)]
        [InlineData(true)]
        [DisplayName("Change password opens with the focus in the first box, keeps what was typed on Escape, and Enter sends it")]
        public async Task ChangePassword_TypeEscapeEnter_ChangesPassword(bool slow)
        {
            var page = await OpenAsync(slow: slow);
            await SignInAsync(page);
            int changes = _shellBackend.PasswordChanges.Count;
            await page.Locator(".polhem-shell__user").ClickAsync();
            await page.Locator(".polhem-shell__change-password").ClickAsync();
            await Assertions.Expect(page.Locator(CurrentPassword)).ToBeFocusedAsync();

            await page.Keyboard.TypeAsync(ShellTestBackend.CurrentPassword);
            await page.Keyboard.PressAsync("Escape");
            // Longer than the slow link's round trip, so a dialog that closes on Escape would be gone.
            await page.WaitForTimeoutAsync(800);
            await Assertions.Expect(page.Locator(CurrentPassword)).ToHaveValueAsync(ShellTestBackend.CurrentPassword);
            await page.Keyboard.PressAsync("Tab");
            await page.Keyboard.TypeAsync("new-secret");
            await page.Keyboard.PressAsync("Tab");
            await page.Keyboard.TypeAsync("new-secret");
            await page.Keyboard.PressAsync("Enter");

            await Assertions.Expect(page.Locator(CurrentPassword)).ToHaveCountAsync(0);
            Assert.Equal(changes + 1, _shellBackend.PasswordChanges.Count);
            Assert.Equal("new-secret", _shellBackend.PasswordChanges[^1]);
            await Assertions.Expect(page.Locator("#shell-page")).ToBeVisibleAsync();
        }

        [BrowserFact]
        [DisplayName("A refused password change shows the reason and keeps the focus in the dialog's boxes")]
        public async Task ChangePassword_Refused_KeepsFocus()
        {
            var page = await OpenAsync(slow: true);
            await SignInAsync(page);
            await page.Locator(".polhem-shell__user").ClickAsync();
            await page.Locator(".polhem-shell__change-password").ClickAsync();
            await Assertions.Expect(page.Locator(CurrentPassword)).ToBeFocusedAsync();
            await page.Keyboard.TypeAsync("wrong");
            await page.Keyboard.PressAsync("Tab");
            await page.Keyboard.TypeAsync("new-secret");
            await page.Keyboard.PressAsync("Tab");
            await page.Keyboard.TypeAsync("new-secret");
            // The answer comes late, so the dialog is drawn in its busy state in between.
            _shellBackend.Server.Hold($"{SysProgIds.System}.{SystemActions.ChangePassword}", Task.Delay(TimeSpan.FromSeconds(3)));

            await page.Keyboard.PressAsync("Enter");

            await Assertions.Expect(page.Locator(".polhem-password-dialog__error")).ToBeVisibleAsync();
            // Which box has the focus depends on the UI package: MudBlazor's focus trap moves it to the first one.
            await Assertions.Expect(page.Locator(".polhem-password-dialog__form input:focus")).ToHaveCountAsync(1);
        }

        [BrowserFact]
        [DisplayName("On a narrow screen Change password sits at the bottom of the menu, and picking it closes the menu")]
        public async Task ChangePassword_Narrow_IsAtMenuBottom()
        {
            var page = await OpenAsync(width: 390);
            await SignInAsync(page);
            await Assertions.Expect(page.Locator(".polhem-shell__user")).ToHaveCountAsync(0);
            await page.Locator(".polhem-shell__menu-button").ClickAsync();
            var command = page.Locator($"{Drawer} .polhem-shell__change-password");
            await Assertions.Expect(command).ToBeInViewportAsync();
            var box = (await command.BoundingBoxAsync())!;
            Assert.True(box.Y + box.Height > 600, $"The command ends at {box.Y + box.Height} of a 700 pixel screen.");

            await command.ClickAsync();

            await Assertions.Expect(page.Locator(CurrentPassword)).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator(Drawer + " a")).Not.ToBeInViewportAsync();
        }
    }
}
