using System.ComponentModel;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.ViewModels;

namespace Polhem.UI.Avalonia.Shell.UnitTests;

/// <summary>The tenants of the operator console, on its tenant page and on the company page.</summary>
public class TenantsViewModelTests
{
    private readonly FakeOperatorConsoleServer _server = new();
    private readonly List<string> _shown = [];

    private async Task<TenantsViewModel> CreateAsync()
    {
        _server.ServeSeveralTenants();
        var vm = new TenantsViewModel(_server, _shown.Add);
        await vm.Loaded;
        return vm;
    }

    private async Task<CompaniesViewModel> CreateCompaniesAsync(string tenantId = "")
    {
        var vm = new CompaniesViewModel(_server, tenantId);
        await vm.Loaded;
        return vm;
    }

    private static async Task<EditTenantViewModel> OpenEditAsync(TenantsViewModel vm)
    {
        await vm.EditCommand.ExecuteAsync(vm.Rows[0]);
        return Assert.IsType<EditTenantViewModel>(vm.Dialog);
    }

    [Fact]
    [DisplayName("The tenants show their company count and head company, and the search narrows them")]
    public async Task Rows_ShowGroupAndSearch()
    {
        var vm = await CreateAsync();
        Assert.Equal([("northwind", "2", "hq"), ("acme", "1", ShellLocalizer.Current["Operator_HeadNone"]), ("fabrikam", "0", ShellLocalizer.Current["Operator_HeadNone"])],
            vm.Rows.Select(r => (r.Tenant.TenantId, r.CompanyCountText, r.HeadText)));
        Assert.True(vm.Rows[0].IsGroup);

        vm.Search = "ACME";
        Assert.Equal("acme", Assert.Single(vm.Rows).Tenant.TenantId);

        vm.ShowCompaniesCommand.Execute(vm.Rows[0]);
        Assert.Equal(["acme"], _shown);
    }

    [Fact]
    [DisplayName("The lists are called empty only after the server has answered, not when they cannot be read")]
    public async Task IsEmpty_NeedsAnswer()
    {
        _server.Failure = new InvalidOperationException("offline");
        var tenants = await CreateAsync();
        var companies = await CreateCompaniesAsync();
        Assert.True(tenants.IsError);
        Assert.False(tenants.IsEmpty);
        Assert.False(companies.IsEmpty);

        _server.Failure = null;
        _server.Tenants.Clear();
        _server.Companies.Companies!.Clear();
        Assert.True((await CreateEmptyTenantsAsync()).IsEmpty);
        Assert.True((await CreateCompaniesAsync()).IsEmpty);

        async Task<TenantsViewModel> CreateEmptyTenantsAsync()
        {
            var vm = new TenantsViewModel(_server, _shown.Add);
            await vm.Loaded;
            return vm;
        }
    }

    [Fact]
    [DisplayName("Adding a tenant needs an id and a name and sends them trimmed")]
    public async Task Add_SendsIdAndName()
    {
        var vm = await CreateAsync();
        vm.AddCommand.Execute(null);
        var dialog = Assert.IsType<AddTenantViewModel>(vm.Dialog);
        dialog.TenantId = " contoso ";
        Assert.False(dialog.AddCommand.CanExecute(null));
        dialog.TenantName = " Contoso ";

        await dialog.AddCommand.ExecuteAsync(null);

        Assert.Equal(["add contoso=Contoso"], _server.TenantChanges);
        Assert.False(vm.HasDialog);
    }

    [Fact]
    [DisplayName("Editing offers only the tenant's companies and none as head company, and sends only what changed")]
    public async Task Edit_SendsOnlyChanges()
    {
        var vm = await CreateAsync();
        var dialog = await OpenEditAsync(vm);
        Assert.Equal(["", "hq", "a"], dialog.HeadChoices.Select(c => c.Value));
        Assert.Equal("hq", dialog.Head!.Value);

        dialog.Head = dialog.HeadChoices[0];
        await dialog.SaveCommand.ExecuteAsync(null);

        Assert.Equal(["head northwind="], _server.TenantChanges);
        Assert.False(vm.HasDialog);
    }

    [Fact]
    [DisplayName("A refused head company keeps the dialog with the server's message, and the name is not sent")]
    public async Task Edit_HeadRefused_ChangesNothing()
    {
        var vm = await CreateAsync();
        var dialog = await OpenEditAsync(vm);
        dialog.TenantName = "Northwind";
        dialog.Head = dialog.HeadChoices[2];
        _server.Failure = new InvalidOperationException("Remove the grants first.");

        await dialog.SaveCommand.ExecuteAsync(null);

        Assert.Equal("Remove the grants first.", dialog.Status);
        Assert.Same(dialog, vm.Dialog);
        Assert.Empty(_server.TenantChanges);
    }

    [Fact]
    [DisplayName("Saving again after the name failed does not set the head company twice")]
    public async Task Edit_RenameFailed_RetrySendsOnlyName()
    {
        var dialog = await OpenEditAsync(await CreateAsync());
        dialog.TenantName = "Northwind";
        dialog.Head = dialog.HeadChoices[2];
        _server.RenameFailure = new InvalidOperationException("offline");
        await dialog.SaveCommand.ExecuteAsync(null);
        Assert.Equal("offline", dialog.Status);

        _server.RenameFailure = null;
        await dialog.SaveCommand.ExecuteAsync(null);

        Assert.Equal(["head northwind=a", "name northwind=Northwind"], _server.TenantChanges);
    }

    [Fact]
    [DisplayName("The company page starts filtered by the tenant it is opened for, keeps the filter over a reload, and can drop it")]
    public async Task Companies_TenantFilter_Narrows()
    {
        _server.ServeSeveralTenants();
        var vm = await CreateCompaniesAsync("northwind");
        Assert.Equal(["hq", "a"], vm.Rows.Select(r => r.Company.CompanyId));

        await vm.ToggleCommand.ExecuteAsync(vm.Rows[0]);
        await Assert.IsType<ConfirmToggleViewModel>(vm.Dialog).ConfirmCommand.ExecuteAsync(null);
        Assert.Equal("northwind", vm.Tenant!.Value);
        Assert.Equal([("hq", false)], _server.CompanyToggles);

        vm.Tenant = vm.TenantChoices[0];
        Assert.Equal(3, vm.Rows.Count);
    }

    [Fact]
    [DisplayName("A new company needs a tenant, not chosen beforehand even with a filter, and the choice shows the companies it has")]
    public async Task Companies_Add_NeedsTenant()
    {
        _server.ServeSeveralTenants();
        var vm = await CreateCompaniesAsync("acme");
        await vm.AddCommand.ExecuteAsync(null);
        var dialog = Assert.IsType<AddCompanyViewModel>(vm.Dialog);
        dialog.CompanyId = "c";
        dialog.CompanyName = "Subsidiary C";
        dialog.AdministratorId = "admin";
        dialog.AdministratorName = "Administrator";
        dialog.Password = "company pass";
        dialog.ConfirmPassword = "company pass";
        Assert.Null(dialog.Tenant!.Selected);
        Assert.False(dialog.AddCommand.CanExecute(null));

        dialog.Tenant.Selected = dialog.Tenant.Choices[0];
        Assert.Equal([ShellLocalizer.Current.Format("Operator_TenantCompanyHead", "hq – Sample Group"), "a – Subsidiary A"], dialog.Tenant.Companies);
        await dialog.AddCommand.ExecuteAsync(null);

        Assert.Equal("northwind", _server.LastAdded!.TenantId);
        // Filtered by `acme` still, the new company would be missing from the list.
        Assert.Equal(["hq", "a", "b", "c"], vm.Rows.Select(r => r.Company.CompanyId));
    }

    [Fact]
    [DisplayName("Without a tenant no company can be added, and the dialog says why")]
    public async Task Companies_AddWithoutTenants_SaysSo()
    {
        _server.ServeSeveralTenants();
        _server.Tenants.Clear();
        var vm = await CreateCompaniesAsync();
        await vm.AddCommand.ExecuteAsync(null);
        var dialog = Assert.IsType<AddCompanyViewModel>(vm.Dialog);

        Assert.True(dialog.HasNoTenants);
        Assert.False(dialog.HasNoDatabases);
        Assert.False(dialog.CanFill);
    }

    [Fact]
    [DisplayName("A company moves to another tenant, and its own tenant cannot be saved again")]
    public async Task Companies_ChangeTenant_SendsChoice()
    {
        _server.ServeSeveralTenants();
        var vm = await CreateCompaniesAsync();
        await vm.ChangeTenantCommand.ExecuteAsync(vm.Rows[1]);
        var dialog = Assert.IsType<ChangeTenantViewModel>(vm.Dialog);
        Assert.Equal("northwind", dialog.Tenant.TenantId);
        Assert.False(dialog.SaveCommand.CanExecute(null));

        dialog.Tenant.Selected = dialog.Tenant.Choices[2];
        Assert.Equal(ShellLocalizer.Current["Operator_TenantNoCompanies"], dialog.Tenant.Caption);
        await dialog.SaveCommand.ExecuteAsync(null);

        Assert.Equal(["tenant a=fabrikam"], _server.TenantChanges);
        Assert.False(vm.HasDialog);
    }

    [Fact]
    [DisplayName("For one organization the head company is set without naming a tenant")]
    public async Task Companies_SetHead_SendsNoTenant()
    {
        var vm = await CreateCompaniesAsync();
        await vm.SetHeadCommand.ExecuteAsync(null);
        var dialog = Assert.IsType<HeadCompanyViewModel>(vm.Dialog);
        Assert.Equal("hq", dialog.Head!.Value);
        Assert.False(dialog.SaveCommand.CanExecute(null));

        dialog.Head = dialog.HeadChoices[0];
        await dialog.SaveCommand.ExecuteAsync(null);

        Assert.Equal(["head ="], _server.TenantChanges);
    }
}
