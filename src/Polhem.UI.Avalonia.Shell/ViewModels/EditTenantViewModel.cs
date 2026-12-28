using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.Definition.Identity;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Operators;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>The dialog that changes a tenant's name and head company. The id cannot be changed.</summary>
    internal sealed partial class EditTenantViewModel : OperatorPageViewModel
    {
        private readonly IOperatorConsoleServer _server;
        private readonly string _tenantId;
        private readonly OperatorTenantEdit _edit;
        private readonly Func<Task> _closed;

        /// <summary>Initializes the dialog with what the tenant has.</summary>
        /// <param name="server">The server.</param>
        /// <param name="tenant">The tenant.</param>
        /// <param name="companies">The tenant's companies, one of which can be its head company.</param>
        /// <param name="closed">Invoked when the dialog closes, whether or not it saved.</param>
        public EditTenantViewModel(IOperatorConsoleServer server, TenantSummary tenant, IReadOnlyList<CompanySummary> companies, Func<Task> closed)
        {
            _server = server;
            _tenantId = tenant.TenantId;
            _edit = new OperatorTenantEdit(tenant);
            _closed = closed;
            TenantName = tenant.TenantName;
            HeadChoices = OperatorChoice.From(OperatorTenantRules.HeadCompanyChoices(companies, tenant.HeadCompanyId, ShellLocalizer.Current["Operator_HeadNone"]));
            Head = HeadChoices.First(c => OperatorTenantRules.IsSameId(c.Value, tenant.HeadCompanyId));
        }

        /// <summary>Gets the title.</summary>
        public string Title => ShellLocalizer.Current.Format("Operator_TenantEditTitle", _tenantId);

        /// <summary>Gets or sets the tenant's name.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
        public partial string TenantName { get; set; }

        /// <summary>Gets the head companies to choose from.</summary>
        public IReadOnlyList<OperatorChoice> HeadChoices { get; }

        /// <summary>Gets or sets the head company.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
        public partial OperatorChoice? Head { get; set; }

        private bool CanSave() => Head is not null && !string.IsNullOrWhiteSpace(TenantName);

        [RelayCommand(CanExecute = nameof(CanSave))]
        private async Task SaveAsync()
        {
            var saved = await RunAsync(() => _edit.SaveAsync(TenantName.Trim(), Head!.Value,
                headCompanyId => _server.SetTenantHeadCompanyAsync(_tenantId, headCompanyId),
                tenantName => _server.RenameTenantAsync(_tenantId, tenantName))).ConfigureAwait(true);
            if (saved) { await _closed().ConfigureAwait(true); }
        }

        [RelayCommand]
        private Task CancelAsync() => IsBusy ? Task.CompletedTask : _closed();
    }
}
