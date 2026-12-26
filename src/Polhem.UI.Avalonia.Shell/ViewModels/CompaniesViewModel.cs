using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.Api.Core.Messages.System;
using Polhem.Definition.Settings;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Operators;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>
    /// The operator console's company page: the companies with a search box, and dialogs that add a company with its first
    /// administrator, rename one, or ask before one is disabled.
    /// </summary>
    /// <remarks>
    /// The group settings are shown and cannot be changed here: they belong to the host's configuration. Disabling asks
    /// first, because it signs out everyone who is signed in to the company.
    /// </remarks>
    internal sealed partial class CompaniesViewModel : OperatorPageViewModel
    {
        private readonly IOperatorConsoleServer _server;
        private IReadOnlyList<CompanyRow> _companies = [];
        private IReadOnlyList<string> _databaseIds = [];

        /// <summary>Initializes the page and starts reading the companies.</summary>
        /// <param name="server">The server.</param>
        public CompaniesViewModel(IOperatorConsoleServer server)
        {
            ArgumentNullException.ThrowIfNull(server);
            _server = server;
            Loaded = RunAsync(LoadAsync);
        }

        /// <summary>Gets the first read of the companies, so tests can wait for it.</summary>
        internal Task Loaded { get; }

        /// <summary>Gets or sets the search text.</summary>
        [ObservableProperty]
        public partial string Search { get; set; } = string.Empty;

        /// <summary>Gets the companies that match the search text.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEmpty))]
        public partial IReadOnlyList<CompanyRow> Rows { get; private set; } = [];

        /// <summary>Gets whether no company is listed.</summary>
        public bool IsEmpty => Rows.Count == 0;

        /// <summary>Gets the line that describes the company group, empty without one.</summary>
        [ObservableProperty]
        public partial string GroupText { get; private set; } = string.Empty;

        partial void OnSearchChanged(string value) => ApplySearch();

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
                Dialog = new AddCompanyViewModel(_server, _databaseIds, CloseDialogAsync);
        }

        [RelayCommand]
        private void Rename(CompanyRow row) => Dialog = new RenameCompanyViewModel(_server, row, CloseDialogAsync);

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
            _companies = [.. (response.Companies ?? []).Select(company => new CompanyRow(company))];
            _databaseIds = response.AvailableDatabaseIds ?? [];
            GroupText = DescribeGroup(response);
            ApplySearch();
        }

        private static string DescribeGroup(ListCompaniesResponse response)
        {
            if (!response.IsGroupDeployment) { return string.Empty; }
            var key = response.GroupDatabaseMode == GroupDatabaseMode.Multiple ? "Operator_CompanyGroupMultiple" : "Operator_CompanyGroupSingle";
            return ShellLocalizer.Current.Format(key, response.HeadCompanyId);
        }

        private void ApplySearch() => Rows = [.. _companies.Where(row => OperatorConsoleRules.Matches(row.Company, Search))];
    }
}
