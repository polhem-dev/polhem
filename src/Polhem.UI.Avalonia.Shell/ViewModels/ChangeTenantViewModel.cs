using CommunityToolkit.Mvvm.Input;
using Polhem.Definition.Identity;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Operators;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>The dialog that moves a company to another tenant.</summary>
    /// <remarks>The server refuses a head company, and a company that accounts of its group can enter; its message is shown.</remarks>
    internal sealed partial class ChangeTenantViewModel : OperatorPageViewModel
    {
        private readonly IOperatorConsoleServer _server;
        private readonly CompanySummary _company;
        private readonly Func<Task> _closed;

        /// <summary>Initializes the dialog with the company's own tenant chosen.</summary>
        /// <param name="server">The server.</param>
        /// <param name="company">The company.</param>
        /// <param name="tenant">The choice of the tenant.</param>
        /// <param name="closed">Invoked when the dialog closes, whether or not it saved.</param>
        public ChangeTenantViewModel(IOperatorConsoleServer server, CompanySummary company, TenantChoiceViewModel tenant, Func<Task> closed)
        {
            _server = server;
            _company = company;
            _closed = closed;
            Tenant = tenant;
            tenant.Selected = tenant.Choices.FirstOrDefault(c => OperatorTenantRules.IsSameId(c.Value, company.TenantId));
            tenant.PropertyChanged += (_, _) => SaveCommand.NotifyCanExecuteChanged();
        }

        /// <summary>Gets the title.</summary>
        public string Title => ShellLocalizer.Current.Format("Operator_TenantChangeTitle", _company.CompanyId);

        /// <summary>Gets the choice of the tenant.</summary>
        public TenantChoiceViewModel Tenant { get; }

        private bool CanSave() => Tenant.TenantId is { } tenantId && !OperatorTenantRules.IsSameId(tenantId, _company.TenantId);

        [RelayCommand(CanExecute = nameof(CanSave))]
        private async Task SaveAsync()
        {
            if (await RunAsync(() => _server.SetCompanyTenantAsync(_company.CompanyId, Tenant.TenantId!)).ConfigureAwait(true))
                await _closed().ConfigureAwait(true);
        }

        [RelayCommand]
        private Task CancelAsync() => IsBusy ? Task.CompletedTask : _closed();
    }
}
