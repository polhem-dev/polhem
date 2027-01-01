using System.ComponentModel;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Polhem.Definition;
using Polhem.Web.Blazor.Components;

namespace Polhem.Web.Blazor.BehaviorTests
{
    // The tenants of a deployment that serves several, and the head company of one that serves a single organization.
    public abstract partial class OperatorConsoleBehaviorTests
    {
        private const string TenantFilter = "polhem-operator__tenant-filter";
        private const string TenantSelect = "polhem-operator-dialog__tenant";
        private const string HeadSelect = "polhem-operator-dialog__head";
        private const string TenantCompaniesSelector = ".polhem-operator-dialog__companies";

        private IRenderedComponent<ContainerFragment> RenderHosted()
        {
            _backend.ServeSeveralTenants();
            var cut = RenderCompanies();
            cut.WaitForAssertion(() => Assert.Equal(6, cut.FindAll(TabSelector).Count));
            return cut;
        }

        private IRenderedComponent<ContainerFragment> RenderTenants()
        {
            var cut = RenderHosted();
            ShowTab(cut, 0);
            cut.WaitForAssertion(() => Assert.Contains("Fabrikam", cut.Find(".polhem-operator-table").TextContent, StringComparison.Ordinal));
            return cut;
        }

        private static List<string> CompanyIds(IRenderedComponent<ContainerFragment> cut)
            => [.. cut.FindAll(RowSelector).Select(r => r.QuerySelectorAll("td")[1].TextContent.Trim())];

        private static IRenderedComponent<ContainerFragment> Open(IRenderedComponent<ContainerFragment> cut, IElement button, string dialog)
        {
            button.Click();
            cut.WaitForAssertion(() => cut.Find($".polhem-operator-{dialog}-dialog"));
            return cut;
        }

        private static string DialogError(IRenderedComponent<ContainerFragment> cut)
            => cut.Find(".polhem-operator__error").TextContent;

        [Fact]
        [DisplayName("With several tenants the console says it is hosted and offers the tenants first, and still opens on the companies")]
        public void Hosted_Console_OffersTenants()
        {
            var cut = RenderHosted();

            Assert.Equal(["Tenants", "Companies", "API keys", "Audit log", "Sign-in providers", "My account"], cut.FindAll(TabSelector).Select(t => t.TextContent.Trim()));
            Assert.Equal("Companies", cut.Find($"{TabSelector}[aria-current=page]").TextContent.Trim());
            Assert.Equal("Deployment: hosted", cut.Find(".polhem-operator__deployment").TextContent.Trim());
        }

        [Fact]
        [DisplayName("For one organization nothing mentions a tenant, neither the page nor its dialogs, and the tenants are never read")]
        public void SelfHosted_ShowsNoTenant()
        {
            var cut = RenderAddDialog();

            Assert.Equal("Deployment: self-hosted", cut.Find(".polhem-operator__deployment").TextContent.Trim());
            Assert.DoesNotContain("tenant", cut.Markup, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("default", cut.Find(".polhem-operator-table").TextContent, StringComparison.OrdinalIgnoreCase);
            cut.Find(".polhem-operator-dialog__cancel").Click();
            cut.WaitForAssertion(() => Assert.False(IsDisabled(cut.Find(".polhem-operator__set-head"))));
            Open(cut, cut.Find(".polhem-operator__set-head"), "head-company");
            Assert.DoesNotContain("tenant", cut.Markup, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, _backend.TenantReads);
        }

        [Fact]
        [DisplayName("The tenants show how many companies they have, their head company, and which are groups")]
        public void Tenants_ListsAndSearches()
        {
            var cut = RenderTenants();

            var rows = cut.FindAll(RowSelector);
            Assert.Equal(["northwind", "Northwind GroupGroup", "2", "hq"], Cells(rows[0]));
            Assert.Equal(["acme", "Acme Inc.", "1", "None"], Cells(rows[1]));
            Assert.Equal(["fabrikam", "Fabrikam", "0", "None"], Cells(rows[2]));
            Assert.Empty(cut.FindAll(".polhem-operator__toggle"));

            Input(cut, "polhem-operator__search").Input("ACME");
            Assert.Single(cut.FindAll(RowSelector));

            static IEnumerable<string> Cells(IElement row) => row.QuerySelectorAll("td").Take(4).Select(c => c.TextContent.Trim());
        }

        [Fact]
        [DisplayName("A tenant is added with an id and a name, both needed")]
        public void Tenants_Add_SendsIdAndName()
        {
            var cut = RenderTenants();
            Open(cut, cut.Find(".polhem-operator__add"), "add-tenant");
            Input(cut, "polhem-operator-dialog__id").Input(" contoso ");
            Assert.True(IsDisabled(cut.Find(".polhem-operator-dialog__accept")));
            Input(cut, "polhem-operator-dialog__name").Input(" Contoso ");
            Accept(cut);

            cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll(RowSelector).Count));
            Assert.Empty(cut.FindAll(".polhem-operator-add-tenant-dialog"));
            Assert.Equal(("contoso", "Contoso"), (_backend.Tenants[3].TenantId, _backend.Tenants[3].TenantName));
        }

        [Fact]
        [DisplayName("A tenant the server refuses shows the message in the dialog and keeps what was typed")]
        public void Tenants_AddRefused_KeepsDialog()
        {
            var cut = RenderTenants();
            Open(cut, cut.Find(".polhem-operator__add"), "add-tenant");
            Input(cut, "polhem-operator-dialog__id").Input("taken");
            Input(cut, "polhem-operator-dialog__name").Input("Contoso");

            Accept(cut);

            cut.WaitForAssertion(() => Assert.Contains("The tenant exists.", DialogError(cut), StringComparison.Ordinal));
            Assert.Equal("taken", Input(cut, "polhem-operator-dialog__id").GetAttribute("value"));
        }

        [Fact]
        [DisplayName("Editing a tenant sends only what changed, and its head company can be cleared")]
        public async Task Tenants_Edit_SendsOnlyChanges()
        {
            var cut = RenderTenants();
            Open(cut, RowButton(cut, "northwind", "polhem-operator__edit"), "edit-tenant");
            Assert.Equal("Northwind Group", Input(cut, "polhem-operator-dialog__name").GetAttribute("value"));
            Input(cut, "polhem-operator-dialog__name").Input("Northwind");
            Accept(cut);
            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".polhem-operator-edit-tenant-dialog")));
            Assert.Equal(["name northwind=Northwind"], _backend.TenantChanges);

            cut.WaitForAssertion(() => Assert.False(IsDisabled(RowButton(cut, "northwind", "polhem-operator__edit"))));
            Open(cut, RowButton(cut, "northwind", "polhem-operator__edit"), "edit-tenant");
            await ChooseAsync(cut, HeadSelect, string.Empty);
            Accept(cut);
            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".polhem-operator-edit-tenant-dialog")));
            Assert.Equal(["name northwind=Northwind", "head northwind="], _backend.TenantChanges);
        }

        [Fact]
        [DisplayName("A head company refused because of grants shows the server's message and leaves the name unchanged too")]
        public async Task Tenants_EditHeadRefused_ChangesNothing()
        {
            _backend.HeadRefusal = "The head company has to remove the grants first.";
            var cut = RenderTenants();
            Open(cut, RowButton(cut, "northwind", "polhem-operator__edit"), "edit-tenant");
            Input(cut, "polhem-operator-dialog__name").Input("Northwind");
            await ChooseAsync(cut, HeadSelect, "a");

            Accept(cut);

            cut.WaitForAssertion(() => Assert.Contains("remove the grants first", DialogError(cut), StringComparison.Ordinal));
            Assert.Empty(_backend.TenantChanges);
            Assert.NotEmpty(cut.FindAll(".polhem-operator-edit-tenant-dialog"));
        }

        [Fact]
        [DisplayName("Viewing a tenant's companies opens the company page filtered by it, and the tab shows every company again")]
        public async Task Tenants_ViewCompanies_FiltersCompanies()
        {
            var cut = RenderTenants();
            RowButton(cut, "northwind", "polhem-operator__view-companies").Click();
            cut.WaitForAssertion(() => Assert.Equal(["hq", "a"], CompanyIds(cut)));

            await ChooseAsync(cut, TenantFilter, "acme");
            Assert.Equal(["b"], CompanyIds(cut));

            ShowTab(cut, 1);
            cut.WaitForAssertion(() => Assert.Equal(["hq", "a", "b"], CompanyIds(cut)));
            await ChooseAsync(cut, TenantFilter, "acme");
            ShowTab(cut, 0);
            cut.WaitForAssertion(() => cut.Find(".polhem-operator__view-companies"));
            ShowTab(cut, 1);
            cut.WaitForAssertion(() => Assert.Equal(["hq", "a", "b"], CompanyIds(cut)));
        }

        [Fact]
        [DisplayName("A company without a tenant is listed, and only while no tenant is filtered by")]
        public async Task HostedCompanies_WithoutTenant_IsListedUnfiltered()
        {
            _backend.ServeSeveralTenants();
            _backend.Companies[2].TenantId = string.Empty;
            var cut = RenderCompanies();
            Assert.Equal(["hq", "a", "b"], CompanyIds(cut));

            await ChooseAsync(cut, TenantFilter, "acme");

            Assert.Empty(cut.FindAll(RowSelector));
        }

        [Fact]
        [DisplayName("A new company needs a tenant, which is not chosen beforehand even with a filter, and shows the companies it has")]
        public async Task HostedCompanies_Add_NeedsTenant()
        {
            var cut = RenderHosted();
            await ChooseAsync(cut, TenantFilter, "acme");
            Open(cut, cut.Find(".polhem-operator__add"), "add-company");
            FillCompany(cut, "c");
            Assert.True(IsDisabled(cut.Find(".polhem-operator-dialog__accept")));
            Assert.Empty(cut.FindAll(TenantCompaniesSelector));

            await ChooseAsync(cut, TenantSelect, "northwind");
            var shown = cut.Find(TenantCompaniesSelector).TextContent;
            Assert.Contains("hq – Sample Group (head company)", shown, StringComparison.Ordinal);
            Assert.Contains("a – Subsidiary A", shown, StringComparison.Ordinal);
            Assert.DoesNotContain("Subsidiary B", shown, StringComparison.Ordinal);
            Accept(cut);

            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(AddDialog)));
            Assert.Equal("northwind", _backend.LastAdded!.TenantId);
            // Filtered by `acme` still, the new company would be missing from the list.
            cut.WaitForAssertion(() => Assert.Equal(["hq", "a", "b", "c"], CompanyIds(cut)));
        }

        [Fact]
        [DisplayName("Without a tenant the add dialog says to add one first and offers no input")]
        public void HostedCompanies_AddWithoutTenants_SaysSo()
        {
            _backend.ServeSeveralTenants();
            _backend.Tenants.Clear();
            var cut = RenderCompanies();
            Open(cut, cut.Find(".polhem-operator__add"), "add-company");

            Assert.Contains("no tenant yet", cut.Find(".polhem-operator-dialog__no-database").TextContent, StringComparison.Ordinal);
            Assert.Empty(cut.FindAll($"{AddDialog} input"));
        }

        [Fact]
        [DisplayName("A company moves to the chosen tenant, and its own tenant cannot be saved again")]
        public async Task HostedCompanies_ChangeTenant_SendsChoice()
        {
            var cut = RenderHosted();
            Open(cut, RowButton(cut, "Subsidiary A", "polhem-operator__change-tenant"), "change-tenant");
            Assert.True(IsDisabled(cut.Find(".polhem-operator-dialog__accept")));
            Assert.Contains("Subsidiary A", cut.Find(TenantCompaniesSelector).TextContent, StringComparison.Ordinal);

            await ChooseAsync(cut, TenantSelect, "fabrikam");
            Assert.Contains("no companies yet", cut.Find(TenantCompaniesSelector).TextContent, StringComparison.Ordinal);
            Accept(cut);

            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".polhem-operator-change-tenant-dialog")));
            Assert.Equal(["tenant a=fabrikam"], _backend.TenantChanges);
            cut.WaitForAssertion(() => Assert.Equal("fabrikam", cut.FindAll(RowSelector)[1].QuerySelector("td")!.TextContent.Trim()));
        }

        [Fact]
        [DisplayName("Moving a head company shows the server's refusal in the dialog")]
        public async Task HostedCompanies_ChangeTenantRefused_KeepsDialog()
        {
            var cut = RenderHosted();
            Open(cut, RowButton(cut, "Sample Group", "polhem-operator__change-tenant"), "change-tenant");
            await ChooseAsync(cut, TenantSelect, "acme");

            Accept(cut);

            cut.WaitForAssertion(() => Assert.Contains("It is a head company.", DialogError(cut), StringComparison.Ordinal));
        }

        [Fact]
        [DisplayName("While a tenant is being changed the operator cannot sign out or change the page")]
        public async Task HostedCompanies_ChangeRunning_HoldsPage()
        {
            var cut = RenderHosted();
            Open(cut, RowButton(cut, "Subsidiary A", "polhem-operator__change-tenant"), "change-tenant");
            await ChooseAsync(cut, TenantSelect, "acme");
            var answer = new TaskCompletionSource();
            _shell.Server.Hold($"{SysProgIds.System}.{SystemActions.SetCompanyTenant}", answer.Task);

            Accept(cut);

            cut.WaitForAssertion(() => Assert.All(cut.FindAll(TabSelector), tab => Assert.True(IsDisabled(tab))));
            answer.SetResult();
            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".polhem-operator-change-tenant-dialog")));
        }

        [Fact]
        [DisplayName("The head company of a group can be disabled, after the same question")]
        public void HostedCompanies_DisableHead_AsksFirst()
        {
            var cut = RenderHosted();
            RowButton(cut, "Sample Group", "polhem-operator__toggle").Click();
            cut.WaitForAssertion(() => cut.Find(".polhem-confirm-dialog__confirm"));
            cut.Find(".polhem-confirm-dialog__confirm").Click();

            cut.WaitForAssertion(() => Assert.False(_backend.Companies[0].Enabled));
        }

        [Fact]
        [DisplayName("For one organization the head company is set without naming a tenant, and can be cleared")]
        public async Task SelfHosted_SetHead_SendsNoTenant()
        {
            var cut = RenderCompanies();
            Open(cut, cut.Find(".polhem-operator__set-head"), "head-company");
            Assert.True(IsDisabled(cut.Find(".polhem-operator-dialog__accept")));
            await ChooseAsync(cut, HeadSelect, "a");
            Accept(cut);
            cut.WaitForAssertion(() => Assert.Contains("a – Subsidiary A", cut.Find(".polhem-operator__group-text").TextContent, StringComparison.Ordinal));

            cut.WaitForAssertion(() => Assert.False(IsDisabled(cut.Find(".polhem-operator__set-head"))));
            Open(cut, cut.Find(".polhem-operator__set-head"), "head-company");
            await ChooseAsync(cut, HeadSelect, string.Empty);
            Accept(cut);

            cut.WaitForAssertion(() => Assert.Contains("None", cut.Find(".polhem-operator__group-text").TextContent, StringComparison.Ordinal));
            Assert.Equal(["head =a", "head ="], _backend.TenantChanges);
        }

        [Fact]
        [DisplayName("A narrow screen draws the tenants as cards with their buttons")]
        public async Task Tenants_Narrow_ShowsCards()
        {
            var cut = RenderTenants();

            await cut.InvokeAsync(() => cut.FindComponent<CompactViewportObserver>().Instance.CompactChanged.InvokeAsync(true));

            Assert.Equal(3, cut.FindAll(".polhem-operator-card .polhem-operator__edit").Count);
        }
    }
}
