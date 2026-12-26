using System.ComponentModel;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Definition.Settings;
using Polhem.Web.Blazor.Identity;

namespace Polhem.Web.Blazor.BehaviorTests
{
    // The head company's Company access dialog, and the page on which another company of the group manages the accounts
    // that were let in.
    public abstract partial class AccountFormBehaviorTests
    {
        private const string Access = ".polhem-form-page__company-access";
        private const string AccessRow = ".polhem-company-access__row";
        private const string AccessBox = ".polhem-company-access__row input[type=checkbox]";
        private const string AccessSave = ".polhem-company-access__save";
        private const string Toggle = ".polhem-group-accounts__toggle";

        private async Task<IRenderedComponent<ContainerFragment>> OpenCompanyAccessAsync()
        {
            Backend.IsHeadCompany = true;
            var cut = await RenderListAsync();
            cut.FindAll(Row)[1].Click();
            cut.Find(Access).Click();
            cut.WaitForAssertion(() => Assert.Equal(4, FindInDialogs(cut, AccessRow).Count));
            return cut;
        }

        private async Task<IRenderedComponent<ContainerFragment>> RenderGroupAccountsAsync(bool compact = false)
        {
            Backend.Register(Services);
            OnServicesRegistered();
            var login = await Services.GetRequiredService<Polhem.Api.Client.PolhemApiClient>().System.LoginAsync("a", "admin", "secret");
            Services.GetRequiredService<BlazorUserContext>().ApplyLoginResult(login);
            var cut = Render(builder =>
            {
                builder.OpenComponent(0, PageType);
                builder.AddAttribute(1, "ProgId", "User-GroupAccounts");
                builder.AddAttribute(2, "IsCompact", (bool?)compact);
                builder.CloseComponent();
            });
            var item = compact ? ".polhem-operator-card" : ".polhem-operator-table tbody tr";
            cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(item).Count));
            return cut;
        }

        private static string Text(IElement element) => element.TextContent.Trim();

        [Fact]
        [DisplayName("Only the head company offers Company access, and only to a user who may update accounts")]
        public async Task CompanyAccess_OtherCompany_NotOffered()
        {
            var cut = await RenderListAsync();

            Assert.Empty(cut.FindAll(Access));
        }

        [Fact]
        [DisplayName("A user of the head company who may only read accounts has no Company access")]
        public async Task CompanyAccess_WithoutUpdate_NotOffered()
        {
            Backend.IsHeadCompany = true;
            Backend.Granted = PermissionActions.Read;

            var cut = await RenderListAsync();

            Assert.Empty(cut.FindAll(Access));
        }

        [Fact]
        [DisplayName("The dialog locks the head company, ticks the granted ones and marks the one that shut the account out")]
        public async Task CompanyAccess_ShowsState()
        {
            var cut = await OpenCompanyAccessAsync();

            var boxes = FindInDialogs(cut, AccessBox);
            Assert.Equal([true, true, true, false], boxes.Select(box => box.HasAttribute("checked")));
            Assert.Equal([true, false, false, false], boxes.Select(box => box.HasAttribute("disabled")));
            Assert.Equal(["Head company, always", "Can enter", "Disabled by the company", ""],
                FindInDialogs(cut, ".polhem-company-access__status").Select(Text));
        }

        [Fact]
        [DisplayName("Ticking a company sends only that company, without a question")]
        public async Task CompanyAccess_Tick_SavesWithoutAsking()
        {
            var cut = await OpenCompanyAccessAsync();

            FindInDialogs(cut, AccessBox)[3].Change(true);
            FindInDialogs(cut, AccessSave)[0].Click();

            cut.WaitForAssertion(() => Assert.Empty(FindInDialogs(cut, AccessRow)));
            var change = Assert.Single(Backend.AccessChanges);
            Assert.Equal(AccountFormTestBackend.AmyId, change.RowId);
            Assert.Equal(["c"], change.Added);
            Assert.Empty(change.Removed);
        }

        [Fact]
        [DisplayName("Clearing a company asks first: backing out sends nothing, going ahead deletes the grant")]
        public async Task CompanyAccess_Clear_AsksFirst()
        {
            var cut = await OpenCompanyAccessAsync();
            FindInDialogs(cut, AccessBox)[1].Change(false);

            FindInDialogs(cut, AccessSave)[0].Click();
            cut.WaitForAssertion(() => Assert.Contains("a Subsidiary A",
                FindInDialogs(cut, ".polhem-confirm-dialog__message")[0].TextContent, StringComparison.Ordinal));
            FindInDialogs(cut, ".polhem-confirm-dialog__cancel")[0].Click();
            cut.WaitForAssertion(() => Assert.Empty(FindInDialogs(cut, ".polhem-confirm-dialog__message")));
            Assert.Empty(Backend.AccessChanges);

            FindInDialogs(cut, AccessSave)[0].Click();
            cut.WaitForAssertion(() => Assert.Single(FindInDialogs(cut, ".polhem-confirm-dialog__confirm")));
            FindInDialogs(cut, ".polhem-confirm-dialog__confirm")[0].Click();

            cut.WaitForAssertion(() => Assert.Empty(FindInDialogs(cut, AccessRow)));
            Assert.Equal(["a"], Assert.Single(Backend.AccessChanges).Removed);
        }

        [Fact]
        [DisplayName("A refused change keeps the dialog open with the server's message")]
        public async Task CompanyAccess_Refused_ShowsReason()
        {
            Backend.AccessFailure = "The login id is taken there.";
            var cut = await OpenCompanyAccessAsync();

            FindInDialogs(cut, AccessBox)[3].Change(true);
            FindInDialogs(cut, AccessSave)[0].Click();

            cut.WaitForAssertion(() => Assert.Contains("is taken there",
                FindInDialogs(cut, ".polhem-company-access__error")[0].TextContent, StringComparison.Ordinal));
            Assert.Equal(4, FindInDialogs(cut, AccessRow).Count);
        }

        [Fact]
        [DisplayName("The group accounts page lists the accounts with their roles here and their status")]
        public async Task GroupAccounts_ListsRolesAndStatus()
        {
            var cut = await RenderGroupAccountsAsync();

            Assert.Equal("Acme (a)", Text(cut.Find(".polhem-group-accounts__company")));
            var cells = cut.FindAll(".polhem-operator-table tbody td").Select(Text).ToArray();
            Assert.Equal(["amy", "Amy Chen", "Sales, Buyer", "Can enter", "Disable", "bob", "Bob Lin", "None", "Disabled", "Enable"], cells);
        }

        [Fact]
        [DisplayName("The page turns an account's access off and on again")]
        public async Task GroupAccounts_Toggle_ChangesAccess()
        {
            var cut = await RenderGroupAccountsAsync();

            cut.FindAll(Toggle)[0].Click();
            cut.WaitForAssertion(() => Assert.Equal("Enable", Text(cut.FindAll(Toggle)[0])));
            Assert.False(Backend.GroupAccounts[0].Enabled);

            cut.FindAll(Toggle)[0].Click();
            cut.WaitForAssertion(() => Assert.Equal("Disable", Text(cut.FindAll(Toggle)[0])));
        }

        [Fact]
        [DisplayName("A user who may only read accounts sees the page without the buttons, as cards on a phone")]
        public async Task GroupAccounts_WithoutUpdate_HasNoButtons()
        {
            Backend.Granted = PermissionActions.Read;

            var cut = await RenderGroupAccountsAsync(compact: true);

            Assert.Empty(cut.FindAll(Toggle));
        }

        [Fact]
        [DisplayName("A refused change is shown on the page, which keeps its list")]
        public async Task GroupAccounts_Refused_ShowsReason()
        {
            Backend.AccessFailure = "Not in this mode.";
            var cut = await RenderGroupAccountsAsync();

            cut.FindAll(Toggle)[0].Click();

            cut.WaitForAssertion(() => Assert.Contains("Not in this mode.", cut.Find(".polhem-group-accounts__error").TextContent, StringComparison.Ordinal));
            Assert.Equal(2, cut.FindAll(Toggle).Count);
            Assert.Equal(["Disable amy", "Enable bob"], cut.FindAll(Toggle).Select(button => button.GetAttribute("aria-label")));
        }

        [Fact]
        [DisplayName("An account whose grant was deleted meanwhile leaves the page, and the reason stays")]
        public async Task GroupAccounts_GrantDeleted_LeavesTheList()
        {
            Backend.AccessFailure = "Not granted any more.";
            Backend.DeletedGrant = Backend.GroupAccounts[0].RowId;
            var cut = await RenderGroupAccountsAsync();

            cut.FindAll(Toggle)[0].Click();

            cut.WaitForAssertion(() => Assert.Equal("Enable", Text(Assert.Single(cut.FindAll(Toggle)))));
            Assert.Contains("Not granted any more.", cut.Find(".polhem-group-accounts__error").TextContent, StringComparison.Ordinal);
        }
    }
}
