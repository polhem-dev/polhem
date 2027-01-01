using System.ComponentModel;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Definition.Logging;
using Polhem.Definition.Security;
using Polhem.Tests.Shared;
using Polhem.Web.Blazor.Components;
using Polhem.Web.Blazor.Shell;

namespace Polhem.Web.Blazor.BehaviorTests
{
    /// <summary>
    /// What every UI package's operator console must do. A UI package derives from this class and supplies what its
    /// controls render differently; the console's own class names are common to all of them.
    /// </summary>
    public abstract partial class OperatorConsoleBehaviorTests : BunitContext, IAsyncLifetime
    {
        private const string TabSelector = ".polhem-operator__tab";
        private const string ViewSelector = ".polhem-operator__view";
        private const string RowSelector = ".polhem-operator-table tbody tr";
        private const string IssueDialog = ".polhem-operator-issue-dialog";

        private readonly ShellTestBackend _shell = new();
        private readonly OperatorConsoleTestBackend _backend;
        private readonly CultureScope _culture = new("en-US");

        /// <summary>Initializes a new instance of <see cref="OperatorConsoleBehaviorTests"/>.</summary>
        protected OperatorConsoleBehaviorTests()
        {
            _backend = new OperatorConsoleTestBackend(_shell);
            JSInterop.Mode = JSRuntimeMode.Loose;
        }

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

        /// <summary>Chooses a value in one of the console's selects.</summary>
        /// <param name="cut">The rendered shell.</param>
        /// <param name="cssClass">The class of the select.</param>
        /// <param name="value">The value.</param>
        protected abstract Task ChooseAsync(IRenderedComponent<ContainerFragment> cut, string cssClass, string value);

        /// <summary>Determines whether a button is disabled.</summary>
        /// <param name="button">The button.</param>
        /// <returns>Whether it is.</returns>
        protected virtual bool IsDisabled(IElement button) => button.HasAttribute("disabled");

        private IRenderedComponent<ContainerFragment> RenderSignIn(Action<PolhemShellOptions>? configure = null)
        {
            _shell.Register(Services, configure);
            Services.GetRequiredService<NavigationManager>().NavigateTo(PolhemShellOperatorHome.Route.TrimStart('/'));
            return Render(builder =>
            {
                builder.OpenComponent(0, LayoutType);
                builder.AddAttribute(1, "Body", (RenderFragment)(b =>
                {
                    b.OpenComponent<PolhemShellOperatorHome>(0);
                    b.CloseComponent();
                }));
                builder.CloseComponent();
            });
        }

        // The console opens on the companies; most tests start from the API keys.
        private IRenderedComponent<ContainerFragment> RenderConsole()
        {
            var cut = RenderCompanies();
            ShowTab(cut, 1);
            cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(RowSelector).Count));
            return cut;
        }

        private IRenderedComponent<ContainerFragment> RenderCompanies()
        {
            var cut = RenderSignIn();
            cut.Find(".polhem-shell-signin--operator input:not([type=password])").Change(ShellTestBackend.OperatorId);
            cut.Find("input[type=password]").Change("secret");
            cut.Find("form.polhem-login-panel").Submit();
            cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(RowSelector).Count));
            return cut;
        }

        // The accept button sits outside the form and names it in its `form` attribute, so the form is submitted directly.
        private static void Accept(IRenderedComponent<ContainerFragment> cut)
        {
            var form = cut.Find(".polhem-operator-dialog__accept").GetAttribute("form");
            cut.Find($"form#{form}").Submit();
        }

        private static void ShowTab(IRenderedComponent<ContainerFragment> cut, int index) => cut.FindAll(TabSelector)[index].Click();

        private IRenderedComponent<ContainerFragment> RenderAuditLog()
        {
            var cut = RenderConsole();
            ShowTab(cut, 2);
            cut.WaitForAssertion(() => Assert.Contains("alice", cut.Find(".polhem-operator-table").TextContent, StringComparison.Ordinal));
            return cut;
        }

        private static IElement Input(IRenderedComponent<ContainerFragment> cut, string cssClass)
            => cut.Find($".{cssClass} input, input.{cssClass}");

        private static IElement RowButton(IRenderedComponent<ContainerFragment> cut, string sysId, string cssClass)
            => cut.FindAll(RowSelector).Single(r => r.TextContent.Contains(sysId, StringComparison.Ordinal)).QuerySelector($".{cssClass}")!;

        [Fact]
        [DisplayName("The console has its pages, starting with the companies, and no company choice, no menu and no form")]
        public void Console_ShowsPages()
        {
            var cut = RenderCompanies();

            Assert.Equal(["Companies", "API keys", "Audit log", "Sign-in providers", "My account"], cut.FindAll(TabSelector).Select(t => t.TextContent.Trim()));
            Assert.Empty(cut.FindAll(".polhem-shell__nav"));
        }

        [Fact]
        [DisplayName("A client without an encrypted channel says so before sign-in and offers no input")]
        public void SignIn_UnsupportedClient_ShowsNoteAndNoInput()
        {
            var cut = RenderSignIn(options => options.SupportsOperatorConsole = false);

            Assert.Contains("Blazor Server", cut.Find(".polhem-shell-signin__unsupported").TextContent, StringComparison.Ordinal);
            Assert.Empty(cut.FindAll("input"));
        }

        [Fact]
        [DisplayName("The key list shows type, status and expiry, and the search narrows it")]
        public void ApiKeys_ListsAndSearches()
        {
            var cut = RenderConsole();
            var first = cut.FindAll(RowSelector)[0].TextContent;
            Assert.Contains("Internal", first, StringComparison.Ordinal);
            Assert.Contains("Enabled", first, StringComparison.Ordinal);
            Assert.Contains("2027-06-30", first, StringComparison.Ordinal);

            Input(cut, "polhem-operator__search").Input("PARTNER");

            Assert.Contains("External", Assert.Single(cut.FindAll(RowSelector)).TextContent, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("Disabling the last enabled key warns that the API key gate stops being in force")]
        public void ApiKeys_DisableLast_WarnsAndDisables()
        {
            var cut = RenderConsole();

            RowButton(cut, "erp-sync", "polhem-operator__toggle").Click();

            cut.WaitForAssertion(() => Assert.Contains("any non-empty X-Api-Key", cut.Find(".polhem-confirm-dialog__message").TextContent, StringComparison.Ordinal));
            Assert.True(_backend.Keys[0].Enabled);

            cut.Find(".polhem-confirm-dialog__confirm").Click();

            cut.WaitForAssertion(() => Assert.False(_backend.Keys[0].Enabled));
            cut.WaitForAssertion(() => Assert.Equal("Enable", RowButton(cut, "erp-sync", "polhem-operator__toggle").TextContent.Trim()));
        }

        [Fact]
        [DisplayName("Disabling a key while another stays enabled asks without the gate warning, and cancelling keeps it")]
        public void ApiKeys_DisableOneOfTwo_AsksWithoutWarning()
        {
            var cut = RenderConsole();
            RowButton(cut, "partner-x", "polhem-operator__toggle").Click();
            cut.WaitForAssertion(() => Assert.True(_backend.Keys[1].Enabled));
            cut.WaitForAssertion(() => Assert.False(IsDisabled(RowButton(cut, "erp-sync", "polhem-operator__toggle"))));

            RowButton(cut, "erp-sync", "polhem-operator__toggle").Click();

            cut.WaitForAssertion(() => Assert.DoesNotContain("X-Api-Key", cut.Find(".polhem-confirm-dialog__message").TextContent, StringComparison.Ordinal));
            cut.Find(".polhem-confirm-dialog__cancel").Click();
            Assert.True(_backend.Keys[0].Enabled);
        }

        [Fact]
        [DisplayName("The question before a disable counts a key that was disabled after the list was read")]
        public void ApiKeys_Disable_ReadsTheKeysAgain()
        {
            _backend.Keys[1].Enabled = true;
            var cut = RenderConsole();
            _backend.Keys[1].Enabled = false;

            RowButton(cut, "erp-sync", "polhem-operator__toggle").Click();

            cut.WaitForAssertion(() => Assert.Contains("last enabled key", cut.Find(".polhem-confirm-dialog__message").TextContent, StringComparison.Ordinal));
        }

        [Fact]
        [DisplayName("Enabling a key while none is enabled warns that the API key gate comes in force, and enables after the answer")]
        public void ApiKeys_EnableFirst_WarnsAndEnables()
        {
            var cut = RenderConsole();
            _backend.Keys[0].Enabled = false;

            RowButton(cut, "partner-x", "polhem-operator__toggle").Click();

            cut.WaitForAssertion(() => Assert.Contains("refuses every application", cut.Find(".polhem-confirm-dialog__message").TextContent, StringComparison.Ordinal));
            Assert.Equal("Enable", cut.Find(".polhem-confirm-dialog__confirm").TextContent.Trim());
            Assert.False(_backend.Keys[1].Enabled);

            cut.Find(".polhem-confirm-dialog__confirm").Click();

            cut.WaitForAssertion(() => Assert.True(_backend.Keys[1].Enabled));
        }

        [Theory]
        [InlineData(true, 0)]
        [InlineData(false, 1)]
        [DisplayName("The issue dialog warns about the API key gate only while no key is enabled")]
        public void ApiKeys_Issue_WarnsForFirstKey(bool enabled, int warnings)
        {
            var cut = RenderConsole();
            _backend.Keys[0].Enabled = enabled;

            cut.Find(".polhem-operator__issue").Click();

            cut.WaitForAssertion(() => cut.Find(IssueDialog));
            Assert.Equal(warnings, cut.FindAll(".polhem-operator-dialog__first").Count);
        }

        [Fact]
        [DisplayName("Issuing a key shows it once, and the dialog closes only after the key is confirmed as stored")]
        public void ApiKeys_Issue_ClosesOnlyAfterStored()
        {
            var cut = RenderConsole();
            cut.Find(".polhem-operator__issue").Click();
            cut.WaitForAssertion(() => cut.Find(IssueDialog));
            Assert.True(IsDisabled(cut.Find(".polhem-operator-dialog__accept")));

            Input(cut, "polhem-operator-dialog__id").Input(" new-key ");
            Input(cut, "polhem-operator-dialog__name").Input("New app");
            Input(cut, "polhem-operator-dialog__contact").Change("me@acme");
            Input(cut, "polhem-operator-dialog__expiry").Change("2030-01-31");
            Accept(cut);

            cut.WaitForAssertion(() => Assert.Equal(OperatorConsoleTestBackend.IssuedKey,
                cut.Find(".polhem-operator-dialog__secret input").GetAttribute("value")));
            var navigation = Services.GetRequiredService<NavigationManager>();
            var address = navigation.Uri;
            navigation.NavigateTo("elsewhere");
            Assert.Equal(address, navigation.Uri);
            Assert.Equal(("new-key", "New app", ApiKeyType.Internal, "me@acme"),
                (_backend.LastCreated!.SysId, _backend.LastCreated.SysName, _backend.LastCreated.KeyType, _backend.LastCreated.Contact));
            Assert.Equal(new DateTime(2030, 1, 31, 23, 59, 59), _backend.LastCreated.ExpiredAt);
            Assert.True(IsDisabled(cut.Find(".polhem-operator-dialog__close")));

            cut.Find(".polhem-operator-dialog__stored input").Change(true);
            cut.Find(".polhem-operator-dialog__close").Click();

            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(IssueDialog)));
            cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(RowSelector).Count));
            Assert.DoesNotContain(OperatorConsoleTestBackend.IssuedKey, cut.Markup, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("While a key is being issued nothing leaves the page, since the answer holds the only copy of the key")]
        public void ApiKeys_IssueRunning_KeepsPage()
        {
            var cut = RenderConsole();
            var answer = new TaskCompletionSource();
            _shell.Server.Hold($"{SysProgIds.System}.{SystemActions.CreateApiKey}", answer.Task);
            cut.Find(".polhem-operator__issue").Click();
            cut.WaitForAssertion(() => cut.Find(IssueDialog));
            Input(cut, "polhem-operator-dialog__id").Input("new-key");
            Input(cut, "polhem-operator-dialog__name").Input("New app");
            Accept(cut);

            cut.WaitForAssertion(() => Assert.NotNull(_backend.LastCreated));
            var navigation = Services.GetRequiredService<NavigationManager>();
            var address = navigation.Uri;
            navigation.NavigateTo("elsewhere");
            Assert.Equal(address, navigation.Uri);
            Assert.All(cut.FindAll(TabSelector), tab => Assert.True(IsDisabled(tab)));

            answer.SetResult();
            cut.WaitForAssertion(() => Assert.Equal(OperatorConsoleTestBackend.IssuedKey,
                cut.Find(".polhem-operator-dialog__secret input").GetAttribute("value")));
        }

        [Fact]
        [DisplayName("A key the server refuses shows the message in the dialog and keeps what was typed")]
        public void ApiKeys_IssueRefused_KeepsDialog()
        {
            var cut = RenderConsole();
            cut.Find(".polhem-operator__issue").Click();
            cut.WaitForAssertion(() => cut.Find(IssueDialog));
            Input(cut, "polhem-operator-dialog__id").Input("taken");
            Input(cut, "polhem-operator-dialog__name").Input("Name");

            Accept(cut);

            cut.WaitForAssertion(() => Assert.Contains("The id is taken.", cut.Find($"{IssueDialog} .polhem-operator__error").TextContent, StringComparison.Ordinal));
            Assert.Equal("taken", Input(cut, "polhem-operator-dialog__id").GetAttribute("value"));
        }

        [Fact]
        [DisplayName("The expiry dialog starts with the key's day and clears it when left empty")]
        public void ApiKeys_Expiry_Clears()
        {
            var cut = RenderConsole();
            RowButton(cut, "erp-sync", "polhem-operator__expiry").Click();
            cut.WaitForAssertion(() => Assert.Equal("2027-06-30", Input(cut, "polhem-operator-dialog__expiry").GetAttribute("value")));

            Input(cut, "polhem-operator-dialog__expiry").Change(string.Empty);
            Accept(cut);

            cut.WaitForAssertion(() => Assert.Null(_backend.Keys[0].ExpiredAt));
            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".polhem-operator-expiry-dialog")));
        }

        [Fact]
        [DisplayName("A date that is not a day is refused and does not clear the expiry")]
        public void ApiKeys_ExpiryInvalid_KeepsTheExpiry()
        {
            var expiry = _backend.Keys[0].ExpiredAt;
            var cut = RenderConsole();
            RowButton(cut, "erp-sync", "polhem-operator__expiry").Click();
            cut.WaitForAssertion(() => cut.Find(".polhem-operator-expiry-dialog"));

            Input(cut, "polhem-operator-dialog__expiry").Change("20271-12-31");
            Accept(cut);

            cut.WaitForAssertion(() => Assert.Contains("complete date", cut.Find(".polhem-operator-expiry-dialog .polhem-operator__error").TextContent, StringComparison.Ordinal));
            Assert.Equal(expiry, _backend.Keys[0].ExpiredAt);
        }

        [Fact]
        [DisplayName("The date inputs of the dialogs have a last day, so a browser takes no year of more than four digits")]
        public void ApiKeys_ExpiryInput_HasMaximum()
        {
            var cut = RenderConsole();
            RowButton(cut, "erp-sync", "polhem-operator__expiry").Click();

            cut.WaitForAssertion(() => Assert.Equal("9999-12-31", Input(cut, "polhem-operator-dialog__expiry").GetAttribute("max")));
        }

        [Fact]
        [DisplayName("The audit log starts with the sign-ins of every company and offers only the three logs without business data")]
        public void AuditLog_StartsWithSignInsOfEveryCompany()
        {
            var cut = RenderAuditLog();

            Assert.Equal(["Sign-in", "API anomalies", "Database anomalies"], cut.FindAll(ViewSelector).Select(t => t.TextContent.Trim()));
            var query = Assert.Single(_backend.LoginQueries);
            Assert.True(string.IsNullOrEmpty(query.CompanyId));
            Assert.Equal(TimeSpan.FromDays(31), query.ToUtc!.Value.AddMicroseconds(1) - query.FromUtc!.Value);
            Assert.Contains("acme Acme", cut.FindAll(RowSelector)[0].TextContent, StringComparison.Ordinal);
            Assert.Contains("Sign-in failed", cut.FindAll(RowSelector)[1].TextContent, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("The filters reach the server with the search, and paging keeps the filters of that search")]
        public async Task AuditLog_FiltersAndPaging()
        {
            var cut = RenderAuditLog();
            Input(cut, "polhem-operator__from").Change("2026-12-01");
            Input(cut, "polhem-operator__to").Change("2026-12-02");
            await ChooseAsync(cut, "polhem-operator__company", OperatorInfo.CompanyPlaceholder);
            await ChooseAsync(cut, "polhem-operator__kind", nameof(LoginEvent.LockedOut));
            Input(cut, "polhem-operator__user").Change(" ops01 ");
            Assert.Single(_backend.LoginQueries);

            await cut.Find("form.polhem-operator__toolbar").SubmitAsync();

            cut.WaitForAssertion(() => Assert.Equal(2, _backend.LoginQueries.Count));
            var query = _backend.LoginQueries[1];
            Assert.Equal(("*", "ops01", LoginEvent.LockedOut), (query.CompanyId, query.UserId, query.Event));
            Assert.Equal(new DateTime(2026, 12, 1), query.FromUtc);
            Assert.Equal(new DateTime(2026, 12, 3).AddMicroseconds(-1), query.ToUtc);

            Input(cut, "polhem-operator__user").Change("typed but not searched");
            await cut.Find(".polhem-operator__next").ClickAsync(new());

            cut.WaitForAssertion(() => Assert.Equal("Page 2", cut.Find(".polhem-operator__page").TextContent.Trim()));
            Assert.Equal((2, "ops01", LoginEvent.LockedOut), (_backend.LoginQueries[2].Paging!.Page, _backend.LoginQueries[2].UserId, _backend.LoginQueries[2].Event));
            Assert.True(IsDisabled(cut.Find(".polhem-operator__next")));
        }

        [Fact]
        [DisplayName("A period that ends before it starts is reported and not sent")]
        public void AuditLog_InvalidPeriod_IsNotSent()
        {
            var cut = RenderAuditLog();
            Input(cut, "polhem-operator__from").Change("2026-12-02");
            Input(cut, "polhem-operator__to").Change("2026-12-01");

            cut.Find("form.polhem-operator__toolbar").Submit();

            cut.WaitForAssertion(() => Assert.Contains("after the end date", cut.Find(".polhem-operator__error").TextContent, StringComparison.Ordinal));
            Assert.Single(_backend.LoginQueries);
        }

        [Fact]
        [DisplayName("A sign-in opens its source and reason, and one without either has no button and does not open")]
        public void AuditLog_SignIn_ExpandsSourceAndReason()
        {
            var cut = RenderAuditLog();
            Assert.Single(cut.FindAll(".polhem-operator-table__toggle button"));
            cut.FindAll(RowSelector)[0].Click();
            Assert.Empty(cut.FindAll(".polhem-operator-details"));

            cut.FindAll(RowSelector)[1].Click();

            string[] expected = ["Source", "System.OperatorLogin", "Reason", "Credentials not accepted."];
            Assert.Equal(expected, cut.FindAll(".polhem-operator-details > *").Select(d => d.TextContent.Trim()));

            // A row that cannot open leaves the open one as it is.
            cut.FindAll(RowSelector)[0].Click();
            Assert.Single(cut.FindAll(".polhem-operator-details"));
        }

        [Fact]
        [DisplayName("On a narrow screen a sign-in card opens its source and reason")]
        public async Task AuditLog_SignInNarrow_ExpandsSourceAndReason()
        {
            var cut = RenderAuditLog();
            await cut.InvokeAsync(() => cut.FindComponent<CompactViewportObserver>().Instance.CompactChanged.InvokeAsync(true));

            Assert.Equal(2, cut.FindAll(".polhem-operator-card").Count);
            await Assert.Single(cut.FindAll(".polhem-operator-card__toggle")).ClickAsync(new());

            Assert.Contains("System.OperatorLogin", cut.Find(".polhem-operator-details").TextContent, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A row of an anomaly opens the complete error, and a second click closes it")]
        public void AuditLog_ApiAnomaly_ExpandsDetails()
        {
            var cut = RenderAuditLog();
            cut.FindAll(ViewSelector)[1].Click();
            cut.WaitForAssertion(() => Assert.Contains("Order.Save", cut.Find(RowSelector).TextContent, StringComparison.Ordinal));
            Assert.DoesNotContain("The operation timed out.", cut.Markup, StringComparison.Ordinal);

            cut.Find(RowSelector).Click();
            Assert.Contains("The operation timed out.", cut.Find(".polhem-operator-details").TextContent, StringComparison.Ordinal);

            // The button is what the keyboard reaches; its click bubbles to the row and must toggle once.
            cut.Find(".polhem-operator-table__toggle button").Click();
            Assert.Empty(cut.FindAll(".polhem-operator-details"));
        }

        [Fact]
        [DisplayName("The database anomalies filter by period and kind only, since they name no company and no user")]
        public void AuditLog_DatabaseAnomaly_HasNoCompanyFilter()
        {
            var cut = RenderAuditLog();
            cut.FindAll(ViewSelector)[2].Click();
            cut.WaitForAssertion(() => Assert.Contains("company_acme", cut.Find(RowSelector).TextContent, StringComparison.Ordinal));

            Assert.Empty(cut.FindAll(".polhem-operator__company"));
            Assert.Empty(cut.FindAll(".polhem-operator__user"));
            cut.Find(RowSelector).Click();
            Assert.Contains("sys_id = {0}", cut.Find(".polhem-operator-details").TextContent, StringComparison.Ordinal);
            Assert.Null(Assert.Single(_backend.DatabaseQueries).Kind);
        }

        [Fact]
        [DisplayName("A narrow screen draws the keys as cards with their buttons")]
        public async Task ApiKeys_Narrow_ShowsCards()
        {
            var cut = RenderConsole();

            await cut.InvokeAsync(() => cut.FindComponent<CompactViewportObserver>().Instance.CompactChanged.InvokeAsync(true));

            Assert.Empty(cut.FindAll(".polhem-operator-table"));
            Assert.Equal(2, cut.FindAll(".polhem-operator-card .polhem-operator__toggle").Count);
        }

        [Fact]
        [DisplayName("Two different new passwords are reported and not sent")]
        public void Password_Mismatch_IsNotSent()
        {
            var cut = RenderConsole();
            ShowTab(cut, 4);

            ChangePassword(cut, OperatorConsoleTestBackend.CurrentPassword, "new-secret", "other-secret");

            cut.WaitForAssertion(() => Assert.Contains("do not match", cut.Find(".polhem-operator__error").TextContent, StringComparison.Ordinal));
            Assert.Empty(_backend.PasswordChanges);
        }

        [Fact]
        [DisplayName("A changed password keeps the operator signed in and clears the inputs")]
        public void Password_Changed_StaysSignedIn()
        {
            var cut = RenderConsole();
            ShowTab(cut, 4);

            ChangePassword(cut, OperatorConsoleTestBackend.CurrentPassword, "new-secret", "new-secret");

            cut.WaitForAssertion(() => cut.Find(".polhem-operator__success"));
            Assert.Equal("new-secret", Assert.Single(_backend.PasswordChanges));
            Assert.All(cut.FindAll("input[type=password]"), i => Assert.True(string.IsNullOrEmpty(i.GetAttribute("value"))));
            Assert.NotEmpty(cut.FindAll(".polhem-shell__signout"));
        }

        [Fact]
        [DisplayName("While the password is being changed the operator cannot sign out or change the page")]
        public void Password_ChangeRunning_HoldsSignOut()
        {
            var cut = RenderConsole();
            ShowTab(cut, 4);
            var answer = new TaskCompletionSource();
            _shell.Server.Hold($"{SysProgIds.System}.{SystemActions.ChangeOperatorPassword}", answer.Task);

            ChangePassword(cut, OperatorConsoleTestBackend.CurrentPassword, "new-secret", "new-secret");

            cut.WaitForAssertion(() => Assert.True(IsDisabled(cut.Find(".polhem-shell__signout"))));
            Assert.All(cut.FindAll(TabSelector), tab => Assert.True(IsDisabled(tab)));

            answer.SetResult();
            cut.WaitForAssertion(() => cut.Find(".polhem-operator__success"));
            Assert.False(IsDisabled(cut.Find(".polhem-shell__signout")));
        }

        [Fact]
        [DisplayName("A wrong current password shows the server's message")]
        public void Password_WrongCurrent_ShowsMessage()
        {
            var cut = RenderConsole();
            ShowTab(cut, 4);

            ChangePassword(cut, "guess", "new-secret", "new-secret");

            cut.WaitForAssertion(() => Assert.Contains("The current password is wrong.", cut.Find(".polhem-operator__error").TextContent, StringComparison.Ordinal));
            Assert.Empty(cut.FindAll(".polhem-operator__success"));
        }

        private static void ChangePassword(IRenderedComponent<ContainerFragment> cut, string current, string next, string confirm)
        {
            Input(cut, "polhem-operator-password__current").Change(current);
            Input(cut, "polhem-operator-password__new").Change(next);
            Input(cut, "polhem-operator-password__confirm").Change(confirm);
            cut.Find("form.polhem-operator-password").Submit();
        }
    }
}
