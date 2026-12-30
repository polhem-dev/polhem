using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.UI.Avalonia.Shell.Operators;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>
    /// The operator console's tenant page: the tenants with a search box, dialogs that add or edit one, and a command that
    /// shows a tenant's companies. A tenant cannot be deleted.
    /// </summary>
    /// <remarks>The console offers it only on a deployment that serves several tenants.</remarks>
    internal sealed partial class TenantsViewModel : OperatorPageViewModel
    {
        private readonly IOperatorConsoleServer _server;
        private readonly Action<string> _showCompanies;
        private IReadOnlyList<TenantRow> _tenants = [];

        /// <summary>Initializes the page and starts reading the tenants.</summary>
        /// <param name="server">The server.</param>
        /// <param name="showCompanies">Shows the companies of the tenant whose id it is given.</param>
        public TenantsViewModel(IOperatorConsoleServer server, Action<string> showCompanies)
        {
            ArgumentNullException.ThrowIfNull(server);
            ArgumentNullException.ThrowIfNull(showCompanies);
            _server = server;
            _showCompanies = showCompanies;
            Loaded = RunAsync(LoadAsync);
        }

        /// <summary>Gets the first read of the tenants, so tests can wait for it.</summary>
        internal Task Loaded { get; }

        /// <summary>Gets or sets the search text.</summary>
        [ObservableProperty]
        public partial string Search { get; set; } = string.Empty;

        /// <summary>Gets the tenants that match the search text.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEmpty))]
        public partial IReadOnlyList<TenantRow> Rows { get; private set; } = [];

        /// <summary>Gets whether the server has answered and no tenant is listed.</summary>
        public bool IsEmpty => IsMultiTenant is not null && Rows.Count == 0;

        partial void OnSearchChanged(string value) => ApplySearch();

        [RelayCommand]
        private void Add() => Dialog = new AddTenantViewModel(_server, CloseDialogAsync);

        [RelayCommand]
        private Task<bool> EditAsync(TenantRow row) => RunAsync(async () =>
        {
            // Read again, so the dialog starts from what the server holds.
            await LoadAsync().ConfigureAwait(true);
            var companies = (await _server.ListCompaniesAsync().ConfigureAwait(true)).Companies ?? [];
            if (_tenants.FirstOrDefault(t => OperatorTenantRules.IsSameId(t.Tenant.TenantId, row.Tenant.TenantId))?.Tenant is { } tenant)
                Dialog = new EditTenantViewModel(_server, tenant, OperatorTenantRules.CompaniesOf(companies, tenant.TenantId), CloseDialogAsync);
        });

        [RelayCommand]
        private void ShowCompanies(TenantRow row) => _showCompanies(row.Tenant.TenantId);

        private async Task CloseDialogAsync()
        {
            Dialog = null;
            await RunAsync(LoadAsync).ConfigureAwait(true);
        }

        private async Task LoadAsync()
        {
            var response = await _server.ListTenantsAsync().ConfigureAwait(true);
            _tenants = response.IsMultiTenant ? [.. (response.Tenants ?? []).Select(tenant => new TenantRow(tenant))] : [];
            IsMultiTenant = response.IsMultiTenant;
            OnPropertyChanged(nameof(IsEmpty));
            ApplySearch();
        }

        private void ApplySearch() => Rows = [.. _tenants.Where(row => OperatorConsoleRules.Matches(row.Tenant, Search))];
    }
}
