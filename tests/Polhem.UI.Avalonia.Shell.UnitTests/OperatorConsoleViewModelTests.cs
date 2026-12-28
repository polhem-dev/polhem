using System.ComponentModel;
using Polhem.Definition.Logging;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.ViewModels;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.UnitTests;

/// <summary>
/// The pages of the operator console: the API keys, the audit log of every company, and the operator's password.
/// </summary>
public class OperatorConsoleViewModelTests
{
    private readonly FakeOperatorConsoleServer _server = new();

    private OperatorConsoleViewModel CreateConsole()
        => new(new PolhemShellOptions { AppTitle = "Demo" }, "Ops", () => Task.CompletedTask, () => { }, _server);

    private async Task<ApiKeysViewModel> CreateApiKeysAsync()
    {
        var vm = new ApiKeysViewModel(_server);
        await vm.Loaded;
        return vm;
    }

    [Fact]
    [DisplayName("The console starts with the companies and shows the other pages on request")]
    public void Console_Tabs_SwitchPages()
    {
        var vm = CreateConsole();
        Assert.True(vm.IsCompanies);

        vm.ShowApiKeysCommand.Execute(null);
        Assert.True(vm.IsApiKeys);

        vm.ShowAuditLogCommand.Execute(null);
        Assert.True(vm.IsAuditLog);

        vm.IsNarrow = true;
        vm.ShowChangePasswordCommand.Execute(null);
        Assert.True(vm.IsChangePassword);
        Assert.True(vm.Page.IsNarrow);
    }

    [Fact]
    [DisplayName("The tenants have a tab only when the deployment serves several, and lead to a tenant's companies")]
    public void Console_Tenants_OnlyWithSeveral()
    {
        var selfHosted = CreateConsole();
        Assert.False(selfHosted.HasTenants);
        Assert.Equal(ShellLocalizer.Current["Operator_DeploymentSelfHosted"], selfHosted.DeploymentText);

        _server.ServeSeveralTenants();
        var hosted = CreateConsole();
        Assert.True(hosted.IsCompanies);
        Assert.Equal(ShellLocalizer.Current["Operator_DeploymentHosted"], hosted.DeploymentText);
        hosted.ShowTenantsCommand.Execute(null);
        var tenants = Assert.IsType<TenantsViewModel>(hosted.Page);
        Assert.True(hosted.HasTenants);

        tenants.ShowCompaniesCommand.Execute(tenants.Rows[1]);

        Assert.Equal("b", Assert.Single(Assert.IsType<CompaniesViewModel>(hosted.Page).Rows).Company.CompanyId);
    }

    [Fact]
    [DisplayName("A server that turns out to serve one organization takes the tenants away")]
    public void Console_TenantsOfOneOrganization_AreNotShown()
    {
        _server.ServeSeveralTenants();
        var vm = CreateConsole();
        _server.Companies.IsMultiTenant = false;

        vm.ShowTenantsCommand.Execute(null);

        Assert.True(vm.IsCompanies);
        Assert.False(vm.HasTenants);
    }

    [Fact]
    [DisplayName("An open dialog blocks the tabs and the sign-out until it closes")]
    public async Task Console_DialogOpen_BlocksLeavingThePage()
    {
        var vm = CreateConsole();
        vm.ShowApiKeysCommand.Execute(null);
        var keys = Assert.IsType<ApiKeysViewModel>(vm.Page);
        await keys.Loaded;

        keys.IssueCommand.Execute(null);
        Assert.False(vm.CanLeavePage);

        await Assert.IsType<IssueApiKeyViewModel>(keys.Dialog).CloseCommand.ExecuteAsync(null);
        Assert.True(vm.CanLeavePage);
    }

    [Fact]
    [DisplayName("A change still running blocks the tabs and the sign-out until its outcome is known")]
    public async Task Console_ChangeRunning_BlocksLeavingThePage()
    {
        var vm = CreateConsole();
        vm.ShowApiKeysCommand.Execute(null);
        var keys = Assert.IsType<ApiKeysViewModel>(vm.Page);
        await keys.Loaded;
        _server.Gate = new TaskCompletionSource();

        var change = keys.ToggleCommand.ExecuteAsync(keys.Rows[1]);
        Assert.False(vm.CanLeavePage);

        _server.Gate.SetResult();
        await change;
        Assert.True(vm.CanLeavePage);
    }

    [Fact]
    [DisplayName("Until the companies are read, each search reads them again and keeps the chosen company")]
    public async Task AuditLog_CompaniesFailed_ReadAgainWithSearch()
    {
        _server.Failure = new InvalidOperationException("offline");
        var vm = new AuditLogViewModel(_server);
        await vm.Loaded;
        Assert.True(vm.IsError);
        Assert.DoesNotContain(vm.Companies, c => c.Value == "acme");

        _server.Failure = null;
        vm.Company = vm.Companies.Single(c => c.Value == "*");
        await vm.SearchCommand.ExecuteAsync(null);

        Assert.Contains(vm.Companies, c => c.Value == "acme");
        Assert.Equal("*", vm.Company?.Value);
        Assert.Equal("*", _server.Queries[^1].Query.CompanyId);
    }

    [Fact]
    [DisplayName("The search narrows the keys by id or name")]
    public async Task ApiKeys_Search_Narrows()
    {
        var vm = await CreateApiKeysAsync();
        Assert.Equal(2, vm.Rows.Count);

        vm.Search = "PARTNER";

        Assert.Equal("partner-x", Assert.Single(vm.Rows).Key.SysId);
    }

    [Fact]
    [DisplayName("Disabling the last enabled key warns about the API key gate and disables only after the answer")]
    public async Task ApiKeys_DisableLast_WarnsFirst()
    {
        var vm = await CreateApiKeysAsync();

        await vm.ToggleCommand.ExecuteAsync(vm.Rows[0]);

        var dialog = Assert.IsType<ConfirmToggleViewModel>(vm.Dialog);
        Assert.Equal(ShellLocalizer.Current["Operator_KeyDisableLast"], dialog.Message);
        Assert.True(_server.Keys[0].Enabled);

        await dialog.ConfirmCommand.ExecuteAsync(null);

        Assert.False(_server.Keys[0].Enabled);
        Assert.False(vm.HasDialog);
    }

    [Fact]
    [DisplayName("Disabling one of two enabled keys asks without the gate warning, and cancelling keeps it")]
    public async Task ApiKeys_DisableOneOfTwo_CancelKeepsIt()
    {
        var vm = await CreateApiKeysAsync();
        await vm.ToggleCommand.ExecuteAsync(vm.Rows[1]);
        Assert.True(_server.Keys[1].Enabled);

        await vm.ToggleCommand.ExecuteAsync(vm.Rows[0]);
        var dialog = Assert.IsType<ConfirmToggleViewModel>(vm.Dialog);
        Assert.Equal(ShellLocalizer.Current["Operator_KeyDisableMessage"], dialog.Message);
        await dialog.CancelCommand.ExecuteAsync(null);

        Assert.True(_server.Keys[0].Enabled);
    }

    [Fact]
    [DisplayName("Enabling a key while none is enabled warns about the API key gate and enables only after the answer")]
    public async Task ApiKeys_EnableFirst_WarnsFirst()
    {
        var vm = await CreateApiKeysAsync();
        _server.Keys[0].Enabled = false;

        await vm.ToggleCommand.ExecuteAsync(vm.Rows[1]);

        var dialog = Assert.IsType<ConfirmToggleViewModel>(vm.Dialog);
        Assert.Equal(ShellLocalizer.Current["Operator_KeyEnableFirst"], dialog.Message);
        Assert.Equal(ShellLocalizer.Current["Operator_KeyEnable"], dialog.ConfirmText);
        Assert.False(_server.Keys[1].Enabled);

        await dialog.ConfirmCommand.ExecuteAsync(null);

        Assert.True(_server.Keys[1].Enabled);
        Assert.False(vm.HasDialog);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [DisplayName("The issue dialog warns only while no key is enabled, counting a change made after the list was read")]
    public async Task ApiKeys_Issue_WarnsForFirstKey(bool enabled, bool warns)
    {
        _server.Keys[0].Enabled = !enabled;
        var vm = await CreateApiKeysAsync();
        _server.Keys[0].Enabled = enabled;

        await vm.IssueCommand.ExecuteAsync(null);

        Assert.Equal(warns, Assert.IsType<IssueApiKeyViewModel>(vm.Dialog).IsFirstKey);
    }

    [Fact]
    [DisplayName("An issued key is shown until it is confirmed as stored, and expires with its last day")]
    public async Task ApiKeys_Issue_ClosesOnlyAfterStored()
    {
        var vm = await CreateApiKeysAsync();
        vm.IssueCommand.Execute(null);
        var dialog = Assert.IsType<IssueApiKeyViewModel>(vm.Dialog);
        Assert.False(dialog.IssueCommand.CanExecute(null));

        dialog.KeyId = " new-key ";
        dialog.KeyName = "New app";
        dialog.Expiry = new DateTime(2030, 1, 31);
        await dialog.IssueCommand.ExecuteAsync(null);

        Assert.Equal(FakeOperatorConsoleServer.IssuedKey, dialog.Secret);
        Assert.Equal(new DateTime(2030, 1, 31, 23, 59, 59, DateTimeKind.Utc), _server.LastExpiry);
        Assert.False(dialog.CloseCommand.CanExecute(null));

        dialog.IsStored = true;
        await dialog.CloseCommand.ExecuteAsync(null);

        Assert.False(vm.HasDialog);
        Assert.Contains(vm.Rows, r => r.Key.SysId == "new-key");
    }

    [Fact]
    [DisplayName("A key the server refuses keeps the dialog open with the message")]
    public async Task ApiKeys_IssueRefused_ShowsMessage()
    {
        var vm = await CreateApiKeysAsync();
        vm.IssueCommand.Execute(null);
        var dialog = Assert.IsType<IssueApiKeyViewModel>(vm.Dialog);
        dialog.KeyId = "taken";
        dialog.KeyName = "Name";
        _server.Failure = new InvalidOperationException("The id is taken.");

        await dialog.IssueCommand.ExecuteAsync(null);

        Assert.Equal(("The id is taken.", true, false), (dialog.Status, dialog.IsError, dialog.IsIssued));
        Assert.True(vm.HasDialog);
    }

    [Fact]
    [DisplayName("The expiry dialog starts with the key's day in the operator's time zone and can clear it")]
    public async Task ApiKeys_Expiry_StartsWithDayAndClears()
    {
        var server = new FakeOperatorConsoleServer { TimeZone = "Asia/Taipei" };
        var vm = new ApiKeysViewModel(server);
        await vm.Loaded;
        vm.ExpiryCommand.Execute(vm.Rows[0]);
        var dialog = Assert.IsType<ApiKeyExpiryViewModel>(vm.Dialog);
        Assert.Equal(new DateTime(2027, 6, 30), dialog.Expiry);

        dialog.Expiry = null;
        await dialog.SaveCommand.ExecuteAsync(null);

        Assert.Null(server.Keys[0].ExpiredAt);
        Assert.False(vm.HasDialog);
    }

    [Fact]
    [DisplayName("The audit log sends the filters of the last search with every page")]
    public async Task AuditLog_Paging_KeepsFilters()
    {
        var vm = new AuditLogViewModel(_server);
        await vm.Loaded;
        Assert.Equal(string.Empty, Assert.Single(_server.Queries).Query.CompanyId);

        vm.FromDay = new DateTime(2026, 12, 1);
        vm.ToDay = new DateTime(2026, 12, 2);
        vm.Company = vm.Companies.Single(c => c.Value == "*");
        vm.Kind = vm.Kinds.Single(k => k.Value == nameof(LoginEvent.LockedOut));
        vm.UserId = " ops01 ";
        await vm.SearchCommand.ExecuteAsync(null);
        vm.UserId = "typed but not searched";
        await vm.NextCommand.ExecuteAsync(null);

        var (view, query, page) = _server.Queries[^1];
        Assert.Equal((AuditLogView.SignIn, 2, "*", "ops01", LoginEvent.LockedOut), (view, page, query.CompanyId, query.UserId, query.Event));
        Assert.Equal(new DateTime(2026, 12, 1), query.FromUtc);
        Assert.Equal(new DateTime(2026, 12, 3).AddMicroseconds(-1), query.ToUtc);
        Assert.False(vm.NextCommand.CanExecute(null));
        Assert.True(vm.PreviousCommand.CanExecute(null));
    }

    [Fact]
    [DisplayName("A sign-in opens its source and reason, and one without either does not open")]
    public async Task AuditLog_SignIn_OpensSourceAndReason()
    {
        var vm = new AuditLogViewModel(_server);
        await vm.Loaded;

        vm.Rows[0].ToggleCommand.Execute(null);
        vm.Rows[1].ToggleCommand.Execute(null);

        Assert.True(vm.Rows[0].IsOpen);
        var text = ShellLocalizer.Current;
        Assert.Equal([(text["Operator_Source"], "System.CreateSession"), (text["Operator_Reason"], "The host does not list the account.")],
            vm.Rows[0].Details.Select(d => (d.Caption, d.Value)));
        Assert.False(vm.Rows[1].HasDetails);
        Assert.False(vm.Rows[1].IsOpen);
    }

    [Fact]
    [DisplayName("An anomaly opens its details, and the database log has no company filter")]
    public async Task AuditLog_Anomalies_OpenDetails()
    {
        var vm = new AuditLogViewModel(_server);
        await vm.Loaded;

        await vm.ShowViewCommand.ExecuteAsync(AuditLogView.DatabaseAnomaly);
        vm.Rows[0].ToggleCommand.Execute(null);

        Assert.False(vm.HasCompanyAndUser);
        Assert.True(vm.Rows[0].IsOpen);
        Assert.Contains(vm.Rows[0].Details, d => d.Value == "The operation timed out.");
    }

    [Fact]
    [DisplayName("A period that ends before it starts is reported and not sent")]
    public async Task AuditLog_InvalidPeriod_IsNotSent()
    {
        var vm = new AuditLogViewModel(_server);
        await vm.Loaded;
        vm.FromDay = new DateTime(2026, 12, 2);
        vm.ToDay = new DateTime(2026, 12, 1);

        await vm.SearchCommand.ExecuteAsync(null);

        Assert.True(vm.IsError);
        Assert.Single(_server.Queries);
    }

    [Fact]
    [DisplayName("Two different new passwords are not sent, and a changed password clears the inputs")]
    public async Task ChangePassword_ChecksThenClears()
    {
        var vm = new ChangePasswordViewModel(_server) { CurrentPassword = "old", NewPassword = "new-secret", ConfirmPassword = "other" };
        await vm.ChangeCommand.ExecuteAsync(null);
        Assert.True(vm.IsError);
        Assert.Null(_server.LastPassword);

        vm.ConfirmPassword = "new-secret";
        await vm.ChangeCommand.ExecuteAsync(null);

        Assert.False(vm.IsError);
        Assert.Equal(ShellLocalizer.Current["Operator_PasswordChanged"], vm.Status);
        Assert.Equal("new-secret", _server.LastPassword);
        Assert.Equal(string.Empty, vm.CurrentPassword + vm.NewPassword + vm.ConfirmPassword);
    }
}
