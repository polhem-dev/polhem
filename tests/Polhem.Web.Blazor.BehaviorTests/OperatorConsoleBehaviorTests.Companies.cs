using System.ComponentModel;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Polhem.Definition;
using Polhem.Web.Blazor.Components;

namespace Polhem.Web.Blazor.BehaviorTests
{
    // The company page.
    public abstract partial class OperatorConsoleBehaviorTests
    {
        private const string AddDialog = ".polhem-operator-add-company-dialog";

        private static IElement? CompanyButton(IRenderedComponent<ContainerFragment> cut, string companyId, string cssClass)
            => cut.FindAll(RowSelector).Single(r => r.QuerySelector("td")!.TextContent.Trim() == companyId).QuerySelector($".{cssClass}");

        private static void FillCompany(IRenderedComponent<ContainerFragment> cut, string companyId, string confirm = "company pass")
        {
            Input(cut, "polhem-operator-dialog__id").Input(companyId);
            Input(cut, "polhem-operator-dialog__name").Input(" Subsidiary C ");
            Input(cut, "polhem-operator-dialog__administrator").Input("admin");
            Input(cut, "polhem-operator-dialog__administrator-name").Input("Administrator");
            Input(cut, "polhem-operator-dialog__password").Input("company pass");
            Input(cut, "polhem-operator-dialog__confirm").Input(confirm);
        }

        private IRenderedComponent<ContainerFragment> RenderAddDialog()
        {
            var cut = RenderCompanies();
            cut.Find(".polhem-operator__add").Click();
            cut.WaitForAssertion(() => cut.Find(AddDialog));
            return cut;
        }

        [Fact]
        [DisplayName("The company list shows database and status, marks the head company, and offers to disable each enabled one")]
        public void Companies_ListsAndSearches()
        {
            var cut = RenderCompanies();

            Assert.Equal("Head company of the group: hq – Sample Group", cut.Find(".polhem-operator__group-text").TextContent.Trim());
            Assert.Contains("Head company", cut.FindAll(RowSelector)[0].TextContent, StringComparison.Ordinal);
            Assert.Contains("company01", cut.FindAll(RowSelector)[0].TextContent, StringComparison.Ordinal);
            Assert.Single(cut.FindAll(".polhem-operator__head"));
            Assert.NotNull(CompanyButton(cut, "hq", "polhem-operator__rename"));
            Assert.Equal("Disable", CompanyButton(cut, "hq", "polhem-operator__toggle")!.TextContent.Trim());
            Assert.Equal("Disable", CompanyButton(cut, "a", "polhem-operator__toggle")!.TextContent.Trim());
            Assert.Equal("Enable", CompanyButton(cut, "b", "polhem-operator__toggle")!.TextContent.Trim());

            Input(cut, "polhem-operator__search").Input("SUBSIDIARY b");

            Assert.Contains("Disabled", Assert.Single(cut.FindAll(RowSelector)).TextContent, StringComparison.Ordinal);
        }

        [Theory]
        [InlineData(true, false, "Head company of the group: hq – Sample Group")]
        [InlineData(false, false, "Head company of the group: None")]
        [InlineData(true, true, null)]
        [DisplayName("The group line names the head company of the one organization or says there is none, and is absent with several tenants")]
        public void Companies_GroupLine_FollowsHeadCompany(bool hasHead, bool isMultiTenant, string? expected)
        {
            _backend.Companies[0].IsHeadCompany = hasHead;
            if (isMultiTenant) { _backend.ServeSeveralTenants(); }

            var cut = RenderCompanies();

            var line = cut.FindAll(".polhem-operator__group");
            if (expected is null) { Assert.Empty(line); }
            else { Assert.Contains(expected, Assert.Single(line).TextContent, StringComparison.Ordinal); }
        }

        [Fact]
        [DisplayName("Disabling a company asks first, cancelling keeps it, and enabling does not ask")]
        public void Companies_Disable_AsksFirst()
        {
            var cut = RenderCompanies();
            CompanyButton(cut, "a", "polhem-operator__toggle")!.Click();
            cut.WaitForAssertion(() => Assert.Contains("signed out", cut.Find(".polhem-confirm-dialog__message").TextContent, StringComparison.Ordinal));
            cut.Find(".polhem-confirm-dialog__cancel").Click();
            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".polhem-confirm-dialog__message")));
            Assert.True(_backend.Companies[1].Enabled);

            CompanyButton(cut, "a", "polhem-operator__toggle")!.Click();
            cut.WaitForAssertion(() => cut.Find(".polhem-confirm-dialog__confirm"));
            cut.Find(".polhem-confirm-dialog__confirm").Click();
            cut.WaitForAssertion(() => Assert.Equal("Enable", CompanyButton(cut, "a", "polhem-operator__toggle")!.TextContent.Trim()));
            Assert.False(_backend.Companies[1].Enabled);

            CompanyButton(cut, "a", "polhem-operator__toggle")!.Click();
            cut.WaitForAssertion(() => Assert.True(_backend.Companies[1].Enabled));
        }

        [Fact]
        [DisplayName("Adding a company sends it with its administrator and the only database, and the list shows it")]
        public void Companies_Add_SendsCompanyAndAdministrator()
        {
            var cut = RenderAddDialog();
            Assert.True(IsDisabled(cut.Find(".polhem-operator-dialog__accept")));
            FillCompany(cut, " c ");
            Assert.False(IsDisabled(cut.Find(".polhem-operator-dialog__accept")));

            Accept(cut);

            cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll(RowSelector).Count));
            Assert.Empty(cut.FindAll(AddDialog));
            var sent = _backend.LastAdded!;
            Assert.Equal(("c", "Subsidiary C", "company01"), (sent.CompanyId, sent.CompanyName, sent.CompanyDatabaseId));
            Assert.Equal(("admin", "Administrator", "company pass"), (sent.AdministratorId, sent.AdministratorName, sent.AdministratorPassword));
        }

        [Fact]
        [DisplayName("Two different passwords are reported in the add dialog and nothing is sent")]
        public void Companies_AddPasswordMismatch_IsNotSent()
        {
            var cut = RenderAddDialog();
            FillCompany(cut, "c", confirm: "another pass");

            Accept(cut);

            cut.WaitForAssertion(() => Assert.Contains("do not match", cut.Find($"{AddDialog} .polhem-operator__error").TextContent, StringComparison.Ordinal));
            Assert.Null(_backend.LastAdded);
        }

        [Fact]
        [DisplayName("A company the server refuses shows the message in the dialog and keeps what was typed")]
        public void Companies_AddRefused_KeepsDialog()
        {
            var cut = RenderAddDialog();
            FillCompany(cut, "taken");

            Accept(cut);

            cut.WaitForAssertion(() => Assert.Contains("The company exists.", cut.Find($"{AddDialog} .polhem-operator__error").TextContent, StringComparison.Ordinal));
            Assert.Equal("taken", Input(cut, "polhem-operator-dialog__id").GetAttribute("value"));
        }

        [Fact]
        [DisplayName("With several databases the operator has to choose one before a company can be added")]
        public void Companies_AddSeveralDatabases_HasToChoose()
        {
            _backend.AvailableDatabaseIds.Add("company02");
            var cut = RenderAddDialog();
            FillCompany(cut, "c");

            Assert.True(IsDisabled(cut.Find(".polhem-operator-dialog__accept")));
        }

        [Fact]
        [DisplayName("Without a free database the add dialog says so and offers no input")]
        public void Companies_AddWithoutDatabase_SaysSo()
        {
            _backend.AvailableDatabaseIds.Clear();
            var cut = RenderAddDialog();

            Assert.Contains("No company database", cut.Find(".polhem-operator-dialog__no-database").TextContent, StringComparison.Ordinal);
            Assert.Empty(cut.FindAll($"{AddDialog} input"));
            Assert.True(IsDisabled(cut.Find(".polhem-operator-dialog__accept")));
        }

        [Fact]
        [DisplayName("While a company is being added the operator cannot sign out or change the page")]
        public void Companies_AddRunning_HoldsPage()
        {
            var cut = RenderAddDialog();
            var answer = new TaskCompletionSource();
            _shell.Server.Hold($"{SysProgIds.System}.{SystemActions.AddCompany}", answer.Task);
            FillCompany(cut, "c");

            Accept(cut);

            cut.WaitForAssertion(() => Assert.True(IsDisabled(cut.Find(".polhem-shell__signout"))));
            Assert.All(cut.FindAll(TabSelector), tab => Assert.True(IsDisabled(tab)));

            answer.SetResult();
            cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(AddDialog)));
        }

        [Fact]
        [DisplayName("The rename dialog starts with the company's name and changes only the name, for the head company too")]
        public void Companies_Rename_ChangesName()
        {
            var cut = RenderCompanies();
            CompanyButton(cut, "hq", "polhem-operator__rename")!.Click();
            cut.WaitForAssertion(() => Assert.Equal("Sample Group", Input(cut, "polhem-operator-dialog__name").GetAttribute("value")));
            Input(cut, "polhem-operator-dialog__name").Input(" ");
            Assert.True(IsDisabled(cut.Find(".polhem-operator-dialog__accept")));

            Input(cut, "polhem-operator-dialog__name").Input("New Group");
            Accept(cut);

            cut.WaitForAssertion(() => Assert.Contains("New Group", cut.FindAll(RowSelector)[0].TextContent, StringComparison.Ordinal));
            Assert.Empty(cut.FindAll(".polhem-operator-rename-company-dialog"));
        }

        [Fact]
        [DisplayName("A narrow screen draws the companies as cards with their buttons")]
        public async Task Companies_Narrow_ShowsCards()
        {
            var cut = RenderCompanies();

            await cut.InvokeAsync(() => cut.FindComponent<CompactViewportObserver>().Instance.CompactChanged.InvokeAsync(true));

            Assert.Equal(3, cut.FindAll(".polhem-operator-card .polhem-operator__rename").Count);
            Assert.Equal(3, cut.FindAll(".polhem-operator-card .polhem-operator__toggle").Count);
        }
    }
}
