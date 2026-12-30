using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.Definition.Identity;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Operators;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>
    /// The operator console's company page: the companies with a search box, and dialogs that add a company with its first
    /// administrator, rename one, or ask before one is disabled. A deployment for several tenants adds a tenant filter and a
    /// dialog that changes a company's tenant; one for a single organization shows the head company of its group instead,
    /// with a dialog that sets it.
    /// </summary>
    /// <remarks>
    /// Disabling asks first, because it signs out everyone who is signed in to the company.
    /// </remarks>
    internal sealed partial class CompaniesViewModel : OperatorPageViewModel
    {
        private readonly IOperatorConsoleServer _server;
        private IReadOnlyList<CompanyRow> _companies = [];
        private IReadOnlyList<string> _databaseIds = [];
        private IReadOnlyList<TenantSummary> _tenants = [];
        private string _startTenantId;

        /// <summary>Initializes the page and starts reading the companies.</summary>
        /// <param name="server">The server.</param>
        /// <param name="tenantId">The tenant the list starts filtered by, blank for every tenant.</param>
        public CompaniesViewModel(IOperatorConsoleServer server, string tenantId)
        {
            ArgumentNullException.ThrowIfNull(server);
            ArgumentNullException.ThrowIfNull(tenantId);
            _startTenantId = tenantId;
            _server = server;
            Loaded = RunAsync(LoadAsync);
        }

        /// <summary>Gets the first read of the companies, so tests can wait for it.</summary>
        internal Task Loaded { get; }

        /// <summary>Gets or sets the search text.</summary>
        [ObservableProperty]
        public partial string Search { get; set; } = string.Empty;

        /// <summary>Gets the choices of the tenant filter.</summary>
        [ObservableProperty]
        public partial IReadOnlyList<OperatorChoice> TenantChoices { get; private set; } = [];

        /// <summary>Gets or sets the tenant the list is filtered by.</summary>
        [ObservableProperty]
        public partial OperatorChoice? Tenant { get; set; }

        /// <summary>Gets the width of the buttons of a row, which differ between the two kinds of deployment.</summary>
        public double ActionsWidth => HasTenants ? 300 : 190;

        /// <summary>Gets the companies that match the search text and the tenant filter.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEmpty))]
        public partial IReadOnlyList<CompanyRow> Rows { get; private set; } = [];

        /// <summary>Gets whether the server has answered and no company is listed.</summary>
        public bool IsEmpty => IsMultiTenant is not null && Rows.Count == 0;

        /// <summary>Gets the line that names the head company of the one organization, empty with several tenants.</summary>
        [ObservableProperty]
        public partial string GroupText { get; private set; } = string.Empty;

        partial void OnSearchChanged(string value) => ApplyFilters();

        partial void OnTenantChanged(OperatorChoice? value) => ApplyFilters();

        [RelayCommand]
        private Task ToggleAsync(CompanyRow row)
        {
            if (IsBusy) { return Task.CompletedTask; }
            var companyId = row.Company.CompanyId;
            if (!row.Company.Enabled) { return SetEnabledAsync(companyId, enabled: true); }

            Dialog = new ConfirmToggleViewModel(companyId, enable: false, ShellLocalizer.Current["Operator_CompanyDisableMessage"],
                async confirmed =>
                {
                    Dialog = null;
                    if (confirmed) { await SetEnabledAsync(companyId, enabled: false).ConfigureAwait(true); }
                });
            return Task.CompletedTask;
        }

        [RelayCommand]
        private async Task AddAsync()
        {
            // Read again, so the databases offered are the ones free now.
            if (await RunAsync(LoadAsync).ConfigureAwait(true))
                Dialog = new AddCompanyViewModel(_server, _databaseIds, HasTenants ? new TenantChoiceViewModel(_tenants, GetCompanies()) : null, CloseAddAsync);
        }

        [RelayCommand]
        private void Rename(CompanyRow row) => Dialog = new RenameCompanyViewModel(_server, row, CloseDialogAsync);

        [RelayCommand]
        private async Task ChangeTenantAsync(CompanyRow row)
        {
            // Read again, so the companies shown for a tenant are the ones it has now.
            if (await RunAsync(LoadAsync).ConfigureAwait(true)
                && GetCompanies().FirstOrDefault(c => OperatorTenantRules.IsSameId(c.CompanyId, row.Company.CompanyId)) is { } company)
            {
                Dialog = new ChangeTenantViewModel(_server, company, new TenantChoiceViewModel(_tenants, GetCompanies()), CloseDialogAsync);
            }
        }

        [RelayCommand]
        private async Task SetHeadAsync()
        {
            if (await RunAsync(LoadAsync).ConfigureAwait(true) && !HasTenants)
                Dialog = new HeadCompanyViewModel(_server, GetCompanies(), CloseDialogAsync);
        }

        private IReadOnlyList<CompanySummary> GetCompanies() => [.. _companies.Select(row => row.Company)];

        private async Task CloseAddAsync()
        {
            var before = GetCompanies();
            await CloseDialogAsync().ConfigureAwait(true);
            // The new company would not be listed, as if it had not been added.
            if (OperatorTenantRules.HidesNewCompany(before, GetCompanies(), Tenant?.Value)) { Tenant = TenantChoices[0]; }
        }

        private async Task CloseDialogAsync()
        {
            Dialog = null;
            await RunAsync(LoadAsync).ConfigureAwait(true);
        }

        private Task<bool> SetEnabledAsync(string companyId, bool enabled) => RunChangeAsync(async () =>
        {
            await _server.SetCompanyEnabledAsync(companyId, enabled).ConfigureAwait(true);
            await LoadAsync().ConfigureAwait(true);
        });

        private async Task LoadAsync()
        {
            var response = await _server.ListCompaniesAsync().ConfigureAwait(true);
            // Asked for only where they are shown: the tenant of a deployment for one organization is not.
            _tenants = response.IsMultiTenant ? (await _server.ListTenantsAsync().ConfigureAwait(true)).Tenants ?? [] : [];
            _companies = [.. (response.Companies ?? []).Select(company => new CompanyRow(company))];
            _databaseIds = response.AvailableDatabaseIds ?? [];
            GroupText = response.IsMultiTenant ? string.Empty : DescribeHead();
            OfferTenants();
            IsMultiTenant = response.IsMultiTenant;
            OnPropertyChanged(nameof(ActionsWidth));
            OnPropertyChanged(nameof(IsEmpty));
            ApplyFilters();
        }

        private void OfferTenants()
        {
            // Read before the choices change: a combo box clears its selection with them.
            var selected = Tenant?.Value ?? _startTenantId;
            _startTenantId = string.Empty;
            IReadOnlyList<KeyValuePair<string, string>> choices =
                [KeyValuePair.Create(string.Empty, ShellLocalizer.Current["Operator_TenantAll"]), .. OperatorTenantRules.TenantChoices(_tenants)];
            TenantChoices = OperatorChoice.From(choices);
            // A filter that is no longer among the choices would empty the list with nothing on the screen to say why.
            Tenant = TenantChoices.FirstOrDefault(c => OperatorTenantRules.IsSameId(c.Value, selected)) ?? TenantChoices[0];
        }

        private string DescribeHead()
        {
            var head = GetCompanies().FirstOrDefault(company => company.IsHeadCompany);
            return ShellLocalizer.Current.Format("Operator_CompanyGroup",
                head is null ? ShellLocalizer.Current["Operator_HeadNone"] : OperatorTenantRules.Describe(head.CompanyId, head.CompanyName));
        }

        private void ApplyFilters() => Rows = [.. _companies.Where(row
            => OperatorTenantRules.MatchesTenant(row.Company, Tenant?.Value) && OperatorConsoleRules.Matches(row.Company, Search))];
    }
}
