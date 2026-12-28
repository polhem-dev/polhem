using System.ComponentModel;
using Polhem.Definition.Settings;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.ViewModels;

namespace Polhem.UI.Avalonia.Shell.UnitTests;

/// <summary>The company page of the operator console.</summary>
public class CompaniesViewModelTests
{
    private readonly FakeOperatorConsoleServer _server = new();

    private async Task<CompaniesViewModel> CreateAsync(string tenantId = "")
    {
        var vm = new CompaniesViewModel(_server, tenantId);
        await vm.Loaded;
        return vm;
    }

    private static async Task<AddCompanyViewModel> OpenAddAsync(CompaniesViewModel vm)
    {
        await vm.AddCommand.ExecuteAsync(null);
        var dialog = Assert.IsType<AddCompanyViewModel>(vm.Dialog);
        dialog.CompanyId = " c ";
        dialog.CompanyName = " Subsidiary C ";
        dialog.AdministratorId = "admin";
        dialog.AdministratorName = "Administrator";
        dialog.Password = "company pass";
        dialog.ConfirmPassword = "company pass";
        return dialog;
    }

    [Fact]
    [DisplayName("The search narrows the companies by id or name")]
    public async Task Search_Narrows()
    {
        var vm = await CreateAsync();
        Assert.Equal(3, vm.Rows.Count);

        vm.Search = "SUBSIDIARY b";

        Assert.Equal("b", Assert.Single(vm.Rows).Company.CompanyId);
    }

    [Fact]
    [DisplayName("The group line names the head company of the one organization or says there is none, and is empty with several tenants")]
    public async Task GroupText_FollowsHeadCompany()
    {
        Assert.Equal(ShellLocalizer.Current.Format("Operator_CompanyGroup", "hq – Sample Group"), (await CreateAsync()).GroupText);

        // One line cannot name the head companies of several tenants.
        _server.Companies.IsMultiTenant = true;
        Assert.Empty((await CreateAsync()).GroupText);

        _server.Companies.IsMultiTenant = false;
        _server.Companies.Companies[0].IsHeadCompany = false;
        Assert.Equal(ShellLocalizer.Current.Format("Operator_CompanyGroup", ShellLocalizer.Current["Operator_HeadNone"]), (await CreateAsync()).GroupText);
    }

    [Fact]
    [DisplayName("Disabling a company asks first, and enabling does not")]
    public async Task Toggle_DisableAsks_EnableDoesNot()
    {
        var vm = await CreateAsync();
        await vm.ToggleCommand.ExecuteAsync(vm.Rows[1]);
        await Assert.IsType<ConfirmToggleViewModel>(vm.Dialog).CancelCommand.ExecuteAsync(null);
        Assert.Empty(_server.CompanyToggles);

        await vm.ToggleCommand.ExecuteAsync(vm.Rows[1]);
        await Assert.IsType<ConfirmToggleViewModel>(vm.Dialog).ConfirmCommand.ExecuteAsync(null);
        Assert.False(vm.HasDialog);
        await vm.ToggleCommand.ExecuteAsync(vm.Rows[2]);

        Assert.Equal([("a", false), ("b", true)], _server.CompanyToggles);
    }

    [Fact]
    [DisplayName("Adding sends the company with its administrator and the only database, then closes and forgets the password")]
    public async Task Add_SendsCompanyAndAdministrator()
    {
        var vm = await CreateAsync();
        var dialog = await OpenAddAsync(vm);

        await dialog.AddCommand.ExecuteAsync(null);

        var sent = _server.LastAdded!;
        Assert.Equal(("c", "Subsidiary C", "company01"), (sent.CompanyId, sent.CompanyName, sent.CompanyDatabaseId));
        Assert.Equal(("admin", "Administrator", "company pass"), (sent.AdministratorId, sent.AdministratorName, sent.AdministratorPassword));
        Assert.False(vm.HasDialog);
        Assert.Empty(dialog.Password);
    }

    [Fact]
    [DisplayName("Two different passwords are reported and nothing is sent")]
    public async Task Add_PasswordMismatch_IsNotSent()
    {
        var dialog = await OpenAddAsync(await CreateAsync());
        dialog.ConfirmPassword = "another pass";

        await dialog.AddCommand.ExecuteAsync(null);

        Assert.Equal(ShellLocalizer.Current["Operator_CompanyPasswordMismatch"], dialog.Status);
        Assert.Null(_server.LastAdded);
    }

    [Fact]
    [DisplayName("A refused company keeps the dialog open with the server's message")]
    public async Task Add_Refused_KeepsDialog()
    {
        var vm = await CreateAsync();
        var dialog = await OpenAddAsync(vm);
        _server.Failure = new InvalidOperationException("The company exists.");

        await dialog.AddCommand.ExecuteAsync(null);

        Assert.Equal("The company exists.", dialog.Status);
        Assert.Same(dialog, vm.Dialog);
        Assert.Equal("company pass", dialog.Password);
    }

    [Fact]
    [DisplayName("With several databases the operator has to choose one before adding, and with none nothing can be added")]
    public async Task Add_Databases_HaveToBeChosen()
    {
        _server.Companies.AvailableDatabaseIds = ["company01", "company02"];
        var dialog = await OpenAddAsync(await CreateAsync());
        Assert.False(dialog.AddCommand.CanExecute(null));
        dialog.DatabaseId = "company02";
        Assert.True(dialog.AddCommand.CanExecute(null));

        _server.Companies.AvailableDatabaseIds = [];
        dialog = await OpenAddAsync(await CreateAsync());
        Assert.True(dialog.HasNoDatabases);
        Assert.False(dialog.AddCommand.CanExecute(null));
    }

    [Fact]
    [DisplayName("Renaming starts with the company's name, needs a name and sends it trimmed")]
    public async Task Rename_SendsName()
    {
        var vm = await CreateAsync();
        vm.RenameCommand.Execute(vm.Rows[0]);
        var dialog = Assert.IsType<RenameCompanyViewModel>(vm.Dialog);
        Assert.Equal("Sample Group", dialog.CompanyName);
        dialog.CompanyName = " ";
        Assert.False(dialog.SaveCommand.CanExecute(null));

        dialog.CompanyName = " New Group ";
        await dialog.SaveCommand.ExecuteAsync(null);

        Assert.Equal(("hq", "New Group"), Assert.Single(_server.Renames));
        Assert.False(vm.HasDialog);
    }
}
