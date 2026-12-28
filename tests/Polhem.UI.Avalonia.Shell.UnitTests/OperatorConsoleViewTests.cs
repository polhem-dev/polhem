using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.ViewModels;
using Polhem.UI.Avalonia.Shell.Views;

namespace Polhem.UI.Avalonia.Shell.UnitTests;

/// <summary>The operator console's views: their bindings, the dialogs over the page, and the cards of a narrow window.</summary>
[Collection(AvaloniaControlsCollection.Name)]
public class OperatorConsoleViewTests(HeadlessSessionFixture session)
{
    private static Window Show(OperatorConsoleViewModel vm, double width)
    {
        var view = new OperatorConsoleView { DataContext = vm };
        view.DataTemplates.Add(new ShellViewLocator());
        var window = new Window { Width = width, Height = 700, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static OperatorConsoleViewModel CreateConsole(FakeOperatorConsoleServer? server = null)
        => new(new PolhemShellOptions { AppTitle = "Demo" }, "Ops", () => Task.CompletedTask, () => { }, server ?? new FakeOperatorConsoleServer());

    private static OperatorConsoleViewModel CreateApiKeysConsole(FakeOperatorConsoleServer? server = null)
    {
        var vm = CreateConsole(server);
        vm.ShowApiKeysCommand.Execute(null);
        return vm;
    }

    private static List<string> VisibleTexts(Window window) =>
        [.. window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? string.Empty)];

    [Theory]
    [InlineData(1000, true)]
    [InlineData(400, false)]
    [DisplayName("The companies are a table in a wide window and cards in a narrow one, and the head company has no disable button")]
    public Task Companies_Width_ChoosesTableOrCards(double width, bool table) => session.RunAsync(() =>
    {
        var window = Show(CreateConsole(), width);
        var view = window.GetVisualDescendants().OfType<CompaniesView>().Single();

        var shown = window.GetVisualDescendants().OfType<ItemsControl>().Where(c => c.IsEffectivelyVisible).ToList();
        Assert.Equal(table, shown.Contains(view.CompanyTable));
        Assert.Equal(!table, shown.Contains(view.CompanyCards));
        var texts = VisibleTexts(window);
        Assert.Contains("Subsidiary A", texts);
        Assert.Single(texts, ShellLocalizer.Current["Operator_CompanyHead"]);
        Assert.Equal(ShellLocalizer.Current.Format("Operator_CompanyGroup", "hq – Sample Group"), view.GroupLine.Text);
        var buttons = window.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible).ToList();
        Assert.Equal(3, buttons.Count(b => b.Classes.Contains("rename")));
        Assert.Equal(3, buttons.Count(b => b.Classes.Contains("toggle")));
        Assert.DoesNotContain(buttons, b => b.Classes.Contains("changetenant"));
        Assert.DoesNotContain(texts, t => t.Contains("tenant", StringComparison.OrdinalIgnoreCase) || t == "default");
        window.Close();
    });

    [Theory]
    [InlineData(1000, true)]
    [InlineData(400, false)]
    [DisplayName("With several tenants the tenants and their companies are a table in a wide window and cards in a narrow one")]
    public Task Tenants_Width_ChoosesTableOrCards(double width, bool table) => session.RunAsync(() =>
    {
        var server = new FakeOperatorConsoleServer();
        server.ServeSeveralTenants();
        var vm = CreateConsole(server);
        var window = Show(vm, width);
        var companies = window.GetVisualDescendants().OfType<CompaniesView>().Single();
        Assert.False(companies.GroupBar.IsEffectivelyVisible);
        Assert.Contains("northwind", VisibleTexts(window));
        Assert.Equal(3, window.GetVisualDescendants().OfType<Button>().Count(b => b.IsEffectivelyVisible && b.Classes.Contains("changetenant")));
        Assert.Equal("Tenant: all", companies.TenantFilter.SelectedItem?.ToString());

        vm.ShowTenantsCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var view = window.GetVisualDescendants().OfType<TenantsView>().Single();
        var shown = window.GetVisualDescendants().OfType<ItemsControl>().Where(c => c.IsEffectivelyVisible).ToList();
        Assert.Equal(table, shown.Contains(view.TenantTable));
        Assert.Equal(!table, shown.Contains(view.TenantCards));
        Assert.Single(VisibleTexts(window), ShellLocalizer.Current["Operator_TenantGroup"]);
        window.Close();
    });

    [Fact]
    [DisplayName("The filter still names its tenant after the companies are read again")]
    public Task Companies_Reload_KeepsFilterSelection() => session.RunAsync(() =>
    {
        var server = new FakeOperatorConsoleServer();
        server.ServeSeveralTenants();
        var vm = CreateConsole(server);
        var window = Show(vm, 1000);
        var view = window.GetVisualDescendants().OfType<CompaniesView>().Single();
        view.TenantFilter.SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();
        var page = Assert.IsType<CompaniesViewModel>(vm.Page);
        Assert.Equal(2, page.Rows.Count);

        page.RenameCommand.Execute(page.Rows[0]);
        Assert.IsType<RenameCompanyViewModel>(page.Dialog).CancelCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("northwind", page.Tenant!.Value);
        Assert.Equal(1, view.TenantFilter.SelectedIndex);
        Assert.Equal(2, page.Rows.Count);
        window.Close();
    });

    [Fact]
    [DisplayName("The add dialog of a hosted deployment starts in the tenant and shows the companies of the chosen one")]
    public Task HostedCompanies_Add_StartsWithTenant() => session.RunAsync(() =>
    {
        var server = new FakeOperatorConsoleServer();
        server.ServeSeveralTenants();
        var window = Show(CreateConsole(server), 1000);
        var view = window.GetVisualDescendants().OfType<CompaniesView>().Single();
        view.AddButton.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var tenant = Assert.IsType<ComboBox>(TopLevel.GetTopLevel(view)!.FocusManager!.GetFocusedElement());
        tenant.SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("b – Subsidiary B", VisibleTexts(window));
        window.Close();
    });

    [Fact]
    [DisplayName("The add dialog opens over a disabled page with the focus in the company id and masks both passwords")]
    public Task Companies_Add_OpensDialogWithFocus() => session.RunAsync(() =>
    {
        var window = Show(CreateConsole(), 1000);
        var view = window.GetVisualDescendants().OfType<CompaniesView>().Single();

        view.AddButton.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(view.SearchBox.IsEffectivelyEnabled);
        var focused = Assert.IsType<TextBox>(TopLevel.GetTopLevel(view)!.FocusManager!.GetFocusedElement());
        focused.Text = "c";
        Assert.Equal("c", Assert.IsType<AddCompanyViewModel>(focused.DataContext).CompanyId);
        Assert.Equal(2, view.DialogHost.GetVisualDescendants().OfType<TextBox>().Count(t => t.PasswordChar != '\0'));
        window.Close();
    });

    [Theory]
    [InlineData(1000, true)]
    [InlineData(400, false)]
    [DisplayName("The keys are a table in a wide window and cards in a narrow one, with their buttons")]
    public Task ApiKeys_Width_ChoosesTableOrCards(double width, bool table) => session.RunAsync(() =>
    {
        var window = Show(CreateApiKeysConsole(), width);
        var view = window.GetVisualDescendants().OfType<ApiKeysView>().Single();

        // A list under a hidden parent is never laid out, so it does not reach the visual tree.
        var shown = window.GetVisualDescendants().OfType<ItemsControl>().Where(c => c.IsEffectivelyVisible).ToList();
        Assert.Equal(table, shown.Contains(view.KeyTable));
        Assert.Equal(!table, shown.Contains(view.KeyCards));
        Assert.Contains("erp-sync", VisibleTexts(window));
        Assert.Equal(2, window.GetVisualDescendants().OfType<Button>().Count(b => b.Classes.Contains("toggle") && b.IsEffectivelyVisible));
        window.Close();
    });

    [Fact]
    [DisplayName("The issue dialog opens over a disabled page with the focus in its first input")]
    public Task ApiKeys_Issue_OpensDialogWithFocus() => session.RunAsync(() =>
    {
        var vm = CreateApiKeysConsole();
        var window = Show(vm, 1000);
        var view = window.GetVisualDescendants().OfType<ApiKeysView>().Single();

        view.IssueButton.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(view.SearchBox.IsEffectivelyEnabled);
        var focused = Assert.IsType<TextBox>(TopLevel.GetTopLevel(view)!.FocusManager!.GetFocusedElement());
        Assert.IsType<IssueApiKeyViewModel>(focused.DataContext);
        window.Close();
    });

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [DisplayName("The issue dialog shows the API key gate warning only while no key is enabled")]
    public Task ApiKeys_Issue_ShowsWarningForFirstKey(bool enabled, bool warns) => session.RunAsync(() =>
    {
        var server = new FakeOperatorConsoleServer();
        server.Keys[0].Enabled = enabled;
        var window = Show(CreateApiKeysConsole(server), 1000);

        window.GetVisualDescendants().OfType<ApiKeysView>().Single().IssueButton.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(warns, VisibleTexts(window).Contains(ShellLocalizer.Current["Operator_KeyIssueFirst"]));
        window.Close();
    });

    [Fact]
    [DisplayName("A session the server ended returns to the sign-in once, however many calls are refused")]
    public Task SessionRejected_ReturnsToSignInOnce() => session.RunAsync(() =>
    {
        var left = 0;
        var server = new FakeOperatorConsoleServer();
        _ = new OperatorConsoleViewModel(new PolhemShellOptions { AppTitle = "Demo" }, "Ops", () => Task.CompletedTask, () => left++, server);

        server.RejectSession();
        server.RejectSession();
        Dispatcher.UIThread.RunJobs();
        server.RejectSession();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, left);
    });

    [Fact]
    [DisplayName("An opened anomaly shows its message, and the database log hides the company filter")]
    public Task AuditLog_Anomaly_ShowsDetails() => session.RunAsync(() =>
    {
        var vm = CreateConsole();
        var window = Show(vm, 1000);
        vm.ShowAuditLogCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        var page = Assert.IsType<AuditLogViewModel>(vm.Page);
        var view = window.GetVisualDescendants().OfType<AuditLogView>().Single();
        Assert.True(view.CompanyFilter.IsEffectivelyVisible);

        view.DatabaseAnomalyView.Command!.Execute(view.DatabaseAnomalyView.CommandParameter);
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotContain("The operation timed out.", VisibleTexts(window));
        page.Rows[0].ToggleCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(view.CompanyFilter.IsEffectivelyVisible);
        Assert.Contains("The operation timed out.", VisibleTexts(window));
        window.Close();
    });

    [Fact]
    [DisplayName("The password page masks its three inputs")]
    public Task ChangePassword_MasksInputs() => session.RunAsync(() =>
    {
        var vm = CreateConsole();
        var window = Show(vm, 400);
        vm.ShowChangePasswordCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        var inputs = window.GetVisualDescendants().OfType<TextBox>().Where(t => t.IsEffectivelyVisible).ToList();
        Assert.Equal(3, inputs.Count);
        Assert.All(inputs, i => Assert.NotEqual('\0', i.PasswordChar));
        window.Close();
    });
}
