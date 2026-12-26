using System.ComponentModel;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Api.Client;
using Polhem.Api.Core.Messages.System;
using Polhem.Core.Exceptions;
using Polhem.Definition;
using Polhem.Definition.Settings;
using Polhem.Tests.Shared;
using Polhem.Web.Blazor.Identity;
using Polhem.Web.Blazor.Shell;

namespace Polhem.Web.Blazor.BehaviorTests
{
    /// <summary>
    /// What every UI package's shell must do. A UI package derives from this class and supplies what its controls render
    /// differently; the shell's own class names are common to all of them.
    /// </summary>
    public abstract partial class ShellBehaviorTests : BunitContext, IAsyncLifetime
    {
        private const string Company = "input[id^='polhem-shell-company-']";
        private const string Password = "input[type=password]";
        /// <summary>Gets the selector of a language button on the sign-in page.</summary>
        protected virtual string Language => "button.polhem-shell-signin__language";
        private readonly ShellTestBackend _backend = new();
        private static readonly string s_logoutMethod = $"{SysProgIds.System}.{SystemActions.Logout}";

        private readonly CultureScope _culture = new("en-US");

        /// <inheritdoc />
        Task IAsyncLifetime.InitializeAsync() => Task.CompletedTask;

        /// <inheritdoc />
        async Task IAsyncLifetime.DisposeAsync()
        {
            _culture.Dispose();
            await DisposeAsync().ConfigureAwait(true);
        }

        /// <summary>Gets the shell's layout component.</summary>
        protected abstract Type LayoutType { get; }

        /// <summary>Gets the selector of a menu link's anchor.</summary>
        protected abstract string LinkSelector { get; }

        /// <summary>Determines whether the menu's switch is on: hidden on a wide screen.</summary>
        /// <param name="cut">The rendered layout.</param>
        /// <returns>Whether it is toggled.</returns>
        protected abstract bool IsMenuToggled(IRenderedComponent<ContainerFragment> cut);

        /// <summary>
        /// Initializes a new instance of <see cref="ShellBehaviorTests"/>. The sign-in screen reads and writes the last
        /// company in <c>localStorage</c>; unplanned script calls answer with nothing, as a browser without a stored
        /// company does.
        /// </summary>
        protected ShellBehaviorTests() => JSInterop.Mode = JSRuntimeMode.Loose;

        private IRenderedComponent<ContainerFragment> RenderLayout(Action<PolhemShellOptions>? configure = null, bool withSwitcher = true)
        {
            _backend.Register(Services, configure, withSwitcher);
            return Render(builder =>
            {
                builder.OpenComponent(0, LayoutType);
                builder.AddAttribute(1, "Body", (RenderFragment)(b => b.AddContent(0, "the page")));
                builder.CloseComponent();
            });
        }

        private static void SignIn(IRenderedComponent<ContainerFragment> cut, string? companyId = null)
        {
            if (companyId is not null) cut.Find(Company).Change(companyId);
            cut.Find(Password).Change("secret");
            cut.Find("form.polhem-login-panel").Submit();
        }

        private void SignInToMenu(IRenderedComponent<ContainerFragment> cut)
        {
            SignIn(cut);
            cut.WaitForAssertion(() => cut.Find(LinkSelector));
        }

        [Fact]
        [DisplayName("Before sign-in the layout shows the configured title, hint and defaults, and not the page")]
        public void NotSignedIn_ShowsSignIn()
        {
            var cut = RenderLayout();

            Assert.Equal("Acme App", cut.Find(".polhem-shell-signin__title").TextContent.Trim());
            Assert.Equal("Use demo / demo.", cut.Find(".polhem-shell-signin__hint").TextContent.Trim());
            Assert.Equal(ShellTestBackend.Company, cut.Find(Company).GetAttribute("value"));
            Assert.DoesNotContain("the page", cut.Markup, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("Signing in sends the company with the inputs and shows the top bar, the menu and the page")]
        public void SignIn_ShowsShell()
        {
            var cut = RenderLayout();

            SignInToMenu(cut);

            Assert.Equal((ShellTestBackend.Company, "demo", "secret"), _backend.LastLogin);
            Assert.Equal(1, _backend.LoginCount);
            Assert.Equal("Acme App", cut.Find(".polhem-shell__title").TextContent.Trim());
            Assert.Equal("Demo User · Acme Corp", cut.Find(".polhem-shell__user").TextContent.Trim());
            Assert.Equal("Sales", cut.Find(".polhem-shell-nav__header").TextContent.Trim());
            Assert.Equal("Orders", cut.Find(LinkSelector).TextContent.Trim());
            Assert.Equal("form/Order", cut.Find(LinkSelector).GetAttribute("href"));
            Assert.Contains("the page", cut.Find(".polhem-shell__main").TextContent, StringComparison.Ordinal);
        }

        [Theory]
        [InlineData(true, false, true, 1)]
        [InlineData(false, false, false, 1)]
        [InlineData(true, true, false, 0)]
        [DisplayName("The menu has the group accounts page after the account form when the server says its companies form a group, except in the head company")]
        public void Menu_GroupAccounts_FollowsServer(bool isGroup, bool isHead, bool expected, int reads)
        {
            _backend.IsGroupDeployment = isGroup;
            _backend.IsHeadCompany = isHead;
            _backend.Menu = new MenuSettings();
            _backend.Menu.Items!.Add(new MenuEntry("user", SysProgIds.User, "Users"));
            _backend.Menu.Items.Add(new MenuEntry("role", SysProgIds.Role, "Roles"));
            var cut = RenderLayout();

            SignInToMenu(cut);

            string[] links = [.. cut.FindAll(LinkSelector).Select(link => link.GetAttribute("href")!)];
            Assert.Equal(expected ? ["form/User", "form/User-GroupAccounts", "form/Role"] : ["form/User", "form/Role"], links);
            Assert.Equal(reads, _backend.ConfigurationReads);
        }

        [Fact]
        [DisplayName("The menu stays when the server does not say whether its companies form a group")]
        public void Menu_ConfigurationFails_KeepsForms()
        {
            _backend.ConfigurationFailure = "Not now.";
            _backend.Menu = new MenuSettings();
            _backend.Menu.Items!.Add(new MenuEntry("user", SysProgIds.User, "Users"));
            var cut = RenderLayout();

            SignInToMenu(cut);

            Assert.Equal(["form/User"], cut.FindAll(LinkSelector).Select(link => link.GetAttribute("href")));
            Assert.Equal(1, _backend.ConfigurationReads);
        }

        [Fact]
        [DisplayName("A company the server refuses shows the error and stays signed out")]
        public void SignIn_Refused_ShowsErrorAndStaysSignedOut()
        {
            var cut = RenderLayout();

            SignIn(cut, "OTHER");

            cut.WaitForAssertion(() => Assert.Contains("Invalid username or password.",
                cut.Find(".polhem-login-panel__error").TextContent, StringComparison.Ordinal));
            Assert.Null(Services.GetRequiredService<BlazorUserContext>().User);
            Assert.Empty(cut.FindAll(".polhem-shell__header"));
        }

        [Fact]
        [DisplayName("An empty company is reported without asking the server")]
        public void SignIn_EmptyCompany_ShowsError()
        {
            var cut = RenderLayout();

            SignIn(cut, "  ");

            cut.WaitForAssertion(() => Assert.Contains("Enter a company ID.",
                cut.Find(".polhem-login-panel__error").TextContent, StringComparison.Ordinal));
            Assert.Equal(0, _backend.LoginCount);
        }

        [Fact]
        [DisplayName("The company field starts with the last company signed in to in this browser")]
        public void CompanyField_RemembersLastCompany()
        {
            JSInterop.Setup<string?>("localStorage.getItem", "polhem.shell.companyId").SetResult(ShellTestBackend.OtherCompany);
            var cut = RenderLayout();

            cut.WaitForAssertion(() => Assert.Equal(ShellTestBackend.OtherCompany, cut.Find(Company).GetAttribute("value")));
            SignInToMenu(cut);

            Assert.Equal(ShellTestBackend.OtherCompany, _backend.LastLogin?.CompanyId);
        }

        [Fact]
        [DisplayName("Signing in stores the company the session is bound to as the last company")]
        public void SignIn_StoresCompany()
        {
            var cut = RenderLayout();

            SignInToMenu(cut);

            var stored = JSInterop.VerifyInvoke("localStorage.setItem");
            Assert.Equal(["polhem.shell.companyId", ShellTestBackend.Company], stored.Arguments);
        }

        [Fact]
        [DisplayName("A hidden company field signs in to the default company and neither reads nor stores the last one")]
        public void HideCompanyField_SignsInToDefault()
        {
            JSInterop.Setup<string?>("localStorage.getItem", "polhem.shell.companyId").SetResult(ShellTestBackend.OtherCompany);
            var cut = RenderLayout(options => options.HideCompanyField = true);

            Assert.Empty(cut.FindAll(Company));
            SignInToMenu(cut);

            Assert.Equal(ShellTestBackend.Company, _backend.LastLogin?.CompanyId);
            JSInterop.VerifyNotInvoke("localStorage.getItem");
            JSInterop.VerifyNotInvoke("localStorage.setItem");
        }

        private IRenderedComponent<ContainerFragment> RenderOperatorPage()
        {
            _backend.Register(Services);
            Services.GetRequiredService<NavigationManager>().NavigateTo(PolhemShellOperatorHome.Route.TrimStart('/'));
            return Render(builder =>
            {
                builder.OpenComponent(0, LayoutType);
                builder.AddAttribute(1, "Body", (RenderFragment)(b => b.AddContent(0, "the operator page")));
                builder.CloseComponent();
            });
        }

        private static void SignInOperator(IRenderedComponent<ContainerFragment> cut, string operatorId)
        {
            cut.Find(".polhem-shell-signin--operator input:not([type=password])").Change(operatorId);
            cut.Find(Password).Change("secret");
            cut.Find("form.polhem-login-panel").Submit();
        }

        [Fact]
        [DisplayName("The regular sign-in page offers no way to the operator page")]
        public void NotSignedIn_HasNoOperatorLink()
        {
            var cut = RenderLayout();

            Assert.DoesNotContain("operator", cut.Markup, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        [DisplayName("The operator page signs in with an id and a password, without a company, and shows the badge")]
        public void OperatorPage_ShowsOperatorSignIn()
        {
            var cut = RenderOperatorPage();

            Assert.NotEmpty(cut.FindAll(".polhem-shell-signin--operator .polhem-shell-operator-badge"));
            Assert.Empty(cut.FindAll(Company));
            Assert.DoesNotContain("the operator page", cut.Markup, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("An operator who signs in sees the console with their name, no menu, and the page")]
        public void OperatorPage_SignIn_ShowsConsole()
        {
            var cut = RenderOperatorPage();

            // The spaces around the id are not sent.
            SignInOperator(cut, $" {ShellTestBackend.OperatorId} ");

            cut.WaitForAssertion(() => Assert.Equal("Ops (operator)", cut.Find(".polhem-shell__user").TextContent.Trim()));
            Assert.Equal((ShellTestBackend.OperatorId, "secret"), _backend.LastOperatorLogin);
            Assert.Equal(0, _backend.LoginCount);
            Assert.True(Services.GetRequiredService<BlazorUserContext>().IsOperator);
            Assert.Empty(cut.FindAll(LinkSelector));
            Assert.Contains("the operator page", cut.Find(".polhem-shell__main").TextContent, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("An operator id the server refuses shows the error and stays signed out")]
        public void OperatorPage_Refused_StaysSignedOut()
        {
            var cut = RenderOperatorPage();

            SignInOperator(cut, "nobody");

            cut.WaitForAssertion(() => Assert.Contains("Invalid username or password.",
                cut.Find(".polhem-login-panel__error").TextContent, StringComparison.Ordinal));
            Assert.False(Services.GetRequiredService<BlazorUserContext>().IsOperator);
        }

        [Fact]
        [DisplayName("Signing out of the operator console returns to the operator sign-in")]
        public void OperatorPage_SignOut_ReturnsToOperatorSignIn()
        {
            var cut = RenderOperatorPage();
            SignInOperator(cut, ShellTestBackend.OperatorId);
            cut.WaitForAssertion(() => cut.Find(".polhem-shell__user"));

            cut.Find("button.polhem-shell__signout").Click();

            cut.WaitForAssertion(() => cut.Find(".polhem-shell-signin--operator"));
            Assert.Equal(1, _backend.LogoutCount);
            Assert.False(Services.GetRequiredService<BlazorUserContext>().IsOperator);
            Assert.EndsWith(PolhemShellOperatorHome.Route, Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("The sign-in screen calls the server for nothing before the user signs in, nor again after signing out")]
        public void SignInScreen_SignedOut_CallsNothing()
        {
            var cut = RenderLayout();
            Assert.Empty(_backend.Server.Calls);

            SignInToMenu(cut);
            Assert.Equal($"{SysProgIds.System}.{SystemActions.Login}", _backend.Server.Calls[0]);
            cut.Find("button.polhem-shell__signout").Click();
            cut.WaitForAssertion(() => cut.Find(".polhem-shell-signin"));

            Assert.Equal($"{SysProgIds.System}.{SystemActions.Logout}", _backend.Server.Calls[^1]);
        }

        [Fact]
        [DisplayName("The operator sign-in page calls the server for nothing before the operator signs in, nor again after signing out")]
        public void OperatorPage_SignedOut_CallsNothing()
        {
            var cut = RenderOperatorPage();
            Assert.Empty(_backend.Server.Calls);

            SignInOperator(cut, ShellTestBackend.OperatorId);
            cut.WaitForAssertion(() => cut.Find(".polhem-shell__user"));
            Assert.Equal($"{SysProgIds.System}.{SystemActions.OperatorLogin}", _backend.Server.Calls[0]);
            cut.Find("button.polhem-shell__signout").Click();
            cut.WaitForAssertion(() => cut.Find(".polhem-shell-signin--operator"));

            Assert.Equal($"{SysProgIds.System}.{SystemActions.Logout}", _backend.Server.Calls[^1]);
        }

        [Fact]
        [DisplayName("Signing out ends the session on the server, returns to the sign-in screen and clears the user")]
        public void SignOut_EndsSessionAndReturnsToSignIn()
        {
            var cut = RenderLayout();
            SignInToMenu(cut);
            var accessToken = Services.GetRequiredService<PolhemApiClient>().Session.Credentials.AccessToken;

            cut.Find("button.polhem-shell__signout").Click();

            cut.WaitForAssertion(() => cut.Find(".polhem-shell-signin"));
            Assert.Equal([accessToken], _backend.LogoutTokens);
            Assert.Null(Services.GetRequiredService<BlazorUserContext>().User);
        }

        [Fact]
        [DisplayName("A server that does not answer does not keep the user signed in, and its late answer leaves the next sign-in alone")]
        public async Task SignOut_ServerDoesNotAnswer_ReturnsToSignIn()
        {
            var answer = new TaskCompletionSource();
            _backend.Server.Hold(s_logoutMethod, answer.Task);
            var cut = RenderLayout();
            SignInToMenu(cut);
            ((ShellLayoutBase)cut.FindComponent<LayoutComponentBase>().Instance).SignOutTimeout = TimeSpan.FromMilliseconds(100);

            cut.Find("button.polhem-shell__signout").Click();

            cut.WaitForAssertion(() => cut.Find(".polhem-shell-signin"));
            Assert.Null(Services.GetRequiredService<BlazorUserContext>().User);
            SignInToMenu(cut);
            answer.SetResult();
            await Task.Delay(100);
            Assert.NotEqual(Guid.Empty, Services.GetRequiredService<PolhemApiClient>().Session.Credentials.AccessToken);
            Assert.NotEmpty(cut.FindAll(LinkSelector));
        }

        [Fact]
        [DisplayName("A server that blocks the calling thread, as an in-process call does, does not keep the user signed in")]
        public void SignOut_CallBlocksItsThread_ReturnsToSignIn()
        {
            using var release = new ManualResetEventSlim();
            var cut = RenderLayout();
            SignInToMenu(cut);
            _backend.Server.On<LogoutRequest>(s_logoutMethod, _ =>
            {
                release.Wait(TimeSpan.FromSeconds(30));
                return new LogoutResponse();
            });
            ((ShellLayoutBase)cut.FindComponent<LayoutComponentBase>().Instance).SignOutTimeout = TimeSpan.FromMilliseconds(100);

            cut.Find("button.polhem-shell__signout").Click();

            try
            {
                cut.WaitForAssertion(() => cut.Find(".polhem-shell-signin"), TimeSpan.FromSeconds(10));
            }
            finally
            {
                release.Set();
            }
        }

        [Fact]
        [DisplayName("A sign-out that ends after an operator signed in leaves the operator signed in")]
        public async Task SignOut_OperatorSignsInMeanwhile_KeepsOperator()
        {
            var answer = new TaskCompletionSource();
            _backend.Server.Hold(s_logoutMethod, answer.Task);
            var cut = RenderLayout();
            SignInToMenu(cut);
            var layout = (ShellLayoutBase)cut.FindComponent<LayoutComponentBase>().Instance;
            var context = Services.GetRequiredService<BlazorUserContext>();
            var client = Services.GetRequiredService<PolhemApiClient>();

            var signingOut = cut.InvokeAsync(layout.SignOutAsync);
            // The call arrives on another thread and draws nothing, so `WaitForAssertion` would not look again.
            Assert.True(SpinWait.SpinUntil(() => _backend.LogoutCount == 1, TimeSpan.FromSeconds(10)));
            await cut.InvokeAsync(async () => context.ApplyOperatorLoginResult(
                await client.System.OperatorLoginAsync(ShellTestBackend.OperatorId, "secret")));
            answer.SetResult();
            await signingOut;

            Assert.True(context.IsOperator);
            Assert.NotEqual(Guid.Empty, client.Session.Credentials.AccessToken);
        }

        [Fact]
        [DisplayName("A server that answers a sign-out with an error does not keep the user signed in")]
        public void SignOut_ServerFails_ReturnsToSignIn()
        {
            var cut = RenderLayout();
            SignInToMenu(cut);
            _backend.Server.On<LogoutRequest>(s_logoutMethod, _ => throw new UserMessageException("The database is not available."));

            cut.Find("button.polhem-shell__signout").Click();

            cut.WaitForAssertion(() => cut.Find(".polhem-shell-signin"));
            Assert.Null(Services.GetRequiredService<BlazorUserContext>().User);
            Assert.Equal(Guid.Empty, Services.GetRequiredService<PolhemApiClient>().Session.Credentials.AccessToken);
        }

        [Fact]
        [DisplayName("Signing out twice before the server answers ends the session once, and a rejection meanwhile changes nothing")]
        public async Task SignOut_Twice_SendsOnce()
        {
            var answer = new TaskCompletionSource();
            _backend.Server.Hold(s_logoutMethod, answer.Task);
            var cut = RenderLayout();
            SignInToMenu(cut);
            var layout = (ShellLayoutBase)cut.FindComponent<LayoutComponentBase>().Instance;
            var client = Services.GetRequiredService<PolhemApiClient>();

            cut.Find("button.polhem-shell__signout").Click();
            cut.WaitForAssertion(() => Assert.True(cut.Find("button.polhem-shell__signout").HasAttribute("disabled")));
            // The second click of a slow link arrives before the button is drawn as disabled.
            await cut.InvokeAsync(layout.SignOutAsync);
            await Task.Run(() => client.OnSessionRejected(client.Session.Credentials));
            await cut.InvokeAsync(() => { });
            Assert.Empty(cut.FindAll(".polhem-shell-signin"));

            answer.SetResult();
            cut.WaitForAssertion(() => cut.Find(".polhem-shell-signin"));
            Assert.Equal(1, _backend.LogoutCount);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        [DisplayName("A second sign-out that arrives after the first one completed does not call the server again")]
        public async Task SignOut_AgainAfterCompletion_SendsOnce(bool asOperator)
        {
            var cut = asOperator ? RenderOperatorPage() : RenderLayout();
            if (asOperator) { SignInOperator(cut, ShellTestBackend.OperatorId); } else { SignIn(cut); }
            cut.WaitForAssertion(() => cut.Find("button.polhem-shell__signout"));
            var layout = (ShellLayoutBase)cut.FindComponent<LayoutComponentBase>().Instance;

            cut.Find("button.polhem-shell__signout").Click();
            cut.WaitForAssertion(() => cut.Find(".polhem-shell-signin"));
            // The second click of a slow link arrives while the browser still shows the button the first one removed.
            await cut.InvokeAsync(layout.SignOutAsync);

            Assert.Equal(1, _backend.LogoutCount);
            Assert.NotEmpty(cut.FindAll(".polhem-shell-signin"));
        }

        [Fact]
        [DisplayName("Signing out when the client holds no session returns to the sign-in screen without calling the server")]
        public async Task SignOut_ClientHasNoSession_ReturnsToSignInLocally()
        {
            var cut = RenderLayout();
            SignInToMenu(cut);
            var layout = (ShellLayoutBase)cut.FindComponent<LayoutComponentBase>().Instance;
            Services.GetRequiredService<PolhemApiClient>().SignOut();

            await cut.InvokeAsync(layout.SignOutAsync);

            Assert.Equal(0, _backend.LogoutCount);
            Assert.Null(Services.GetRequiredService<BlazorUserContext>().User);
        }

        [Fact]
        [DisplayName("A session the server ends returns the shell to the sign-in screen and clears the user")]
        public async Task SessionRejected_ReturnsToSignIn()
        {
            var cut = RenderLayout();
            SignInToMenu(cut);
            var client = Services.GetRequiredService<PolhemApiClient>();

            // The client raises the event on the thread of the refused call, not on the renderer's dispatcher.
            await Task.Run(() => client.OnSessionRejected(client.Session.Credentials));

            cut.WaitForAssertion(() => cut.Find(".polhem-shell-signin"));
            Assert.Null(Services.GetRequiredService<BlazorUserContext>().User);
            Assert.Equal(0, _backend.LogoutCount);
        }

        [Fact]
        [DisplayName("The menu button toggles the menu, and picking a form clears the toggle")]
        public void MenuButton_TogglesAndNavigationClears()
        {
            var cut = RenderLayout();
            SignInToMenu(cut);
            Assert.False(IsMenuToggled(cut));

            cut.Find("button.polhem-shell__menu-button").Click();
            cut.WaitForAssertion(() => Assert.True(IsMenuToggled(cut)));

            cut.Find(LinkSelector).Click();
            cut.WaitForAssertion(() => Assert.False(IsMenuToggled(cut)));
        }

        [Fact]
        [DisplayName("The language switch offers each language and disables the current one")]
        public void Languages_Offered()
        {
            var cut = RenderLayout();

            var buttons = cut.FindAll(Language);
            Assert.Equal(["English", "繁體中文"], buttons.Select(b => b.TextContent.Trim()));
            Assert.True(buttons[0].HasAttribute("disabled"));
            Assert.False(buttons[1].HasAttribute("disabled"));
        }

        [Fact]
        [DisplayName("Picking a language asks the host's switch")]
        public void Languages_Pick_CallsSwitcher()
        {
            var cut = RenderLayout();

            cut.FindAll(Language)[1].Click();

            Assert.Equal(["zh-TW"], _backend.SwitchedTo);
        }

        [Fact]
        [DisplayName("A single language hides the switch")]
        public void Languages_Single_Hidden()
        {
            var cut = RenderLayout(options =>
            {
                options.Languages.Clear();
                options.Languages.Add(new PolhemShellLanguage("en-US", "English"));
            });

            Assert.Empty(cut.FindAll(".polhem-shell-signin__languages"));
        }

        [Fact]
        [DisplayName("A host with no language switch offers none")]
        public void Languages_NoSwitcher_Hidden()
        {
            var cut = RenderLayout(withSwitcher: false);

            Assert.Empty(cut.FindAll(".polhem-shell-signin__languages"));
        }

        [Fact]
        [DisplayName("The sign-in screen shows the configured links under their heading")]
        public void SignInLinks_Shown()
        {
            var cut = RenderLayout(options =>
            {
                options.SignInLinksTitle = "Other front ends";
                options.SignInLinks.Add(new PolhemShellLink("Fluent UI", "/fluent/"));
                options.SignInLinks.Add(new PolhemShellLink("WebAssembly", "/wasm/"));
            });

            var nav = cut.Find("nav.polhem-shell-signin__links");
            Assert.Equal("Other front ends", nav.GetAttribute("aria-label"));
            Assert.Equal("Other front ends", cut.Find(".polhem-shell-signin__links-title").TextContent.Trim());
            var links = cut.FindAll("a.polhem-shell-signin__link");
            Assert.Equal(["Fluent UI", "WebAssembly"], links.Select(a => a.TextContent.Trim()));
            Assert.Equal(["/fluent/", "/wasm/"], links.Select(a => a.GetAttribute("href")));
        }

        [Fact]
        [DisplayName("A link to the application's own base address is left out")]
        public void SignInLinks_Self_LeftOut()
        {
            var cut = RenderLayout(options =>
            {
                options.SignInLinks.Add(new PolhemShellLink("This one", "/"));
                options.SignInLinks.Add(new PolhemShellLink("Also this one", "http://LOCALHOST/"));
                options.SignInLinks.Add(new PolhemShellLink("Fluent UI", "/fluent/"));
            });

            var links = cut.FindAll("a.polhem-shell-signin__link");
            Assert.Equal(["Fluent UI"], links.Select(a => a.TextContent.Trim()));
        }

        [Fact]
        [DisplayName("No links leaves the sign-in screen without the link list")]
        public void SignInLinks_None_Hidden()
        {
            var cut = RenderLayout(options => options.SignInLinksTitle = "Other front ends");

            Assert.Empty(cut.FindAll(".polhem-shell-signin__links"));
        }

        /// <summary>Gets the shell's menu component.</summary>
        protected abstract Type NavMenuType { get; }

        private IRenderedComponent<ContainerFragment> RenderMenu()
        {
            var type = NavMenuType;
            return Render(b =>
            {
                b.OpenComponent(0, type);
                b.CloseComponent();
            });
        }

        [Fact]
        [DisplayName("The home page opens the menu's first form under the configured route")]
        public void Home_OpensFirstForm()
        {
            _backend.Register(Services, options => options.FormRoute = "forms");
            var navigation = Services.GetRequiredService<NavigationManager>();

            Render<PolhemShellHome>();

            Assert.Equal("http://localhost/forms/Order", navigation.Uri);
        }

        [Fact]
        [DisplayName("A menu that cannot be loaded leaves the home page empty and shows the error in the menu")]
        public void Home_MenuFails_ShowsErrorInMenu()
        {
            _backend.MenuFailure = "Menu unavailable";
            _backend.Register(Services);
            var navigation = Services.GetRequiredService<NavigationManager>();

            var home = Render<PolhemShellHome>();
            var menu = RenderMenu();

            Assert.Equal("http://localhost/", navigation.Uri);
            Assert.Empty(home.FindAll(".polhem-shell__loading"));
            Assert.Empty(home.FindAll(".polhem-shell__empty"));
            menu.WaitForAssertion(() => Assert.Contains("Menu unavailable", menu.Find(".polhem-shell-nav__error").TextContent, StringComparison.Ordinal));
        }

        [Fact]
        [DisplayName("A menu with no form shows the empty note on the home page and in the menu, without navigating")]
        public void Home_EmptyMenu_ShowsNote()
        {
            var settings = new Polhem.Definition.Settings.MenuSettings();
            settings.Items!.Add(new Polhem.Definition.Settings.MenuFolder("sales", "Sales"));
            _backend.Menu = settings;
            _backend.Register(Services);
            var navigation = Services.GetRequiredService<NavigationManager>();

            var home = Render<PolhemShellHome>();
            var menu = RenderMenu();

            Assert.Equal("http://localhost/", navigation.Uri);
            Assert.False(string.IsNullOrWhiteSpace(home.Find(".polhem-shell__empty").TextContent));
            Assert.Equal(home.Find(".polhem-shell__empty").TextContent, menu.Find(".polhem-shell-nav__empty").TextContent);
        }
    }
}
