using Microsoft.AspNetCore.Components;
using Polhem.Definition.Identity;
using Polhem.UI.Core.Operators;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the operator console's company page, which a UI package draws: the companies with a search box, a
    /// dialog that adds one with its first administrator, and commands that rename, enable or disable a company. A
    /// deployment for several tenants adds a tenant filter and a command that changes a company's tenant; one for a single
    /// organization shows the head company of its group instead, with a command that sets it.
    /// </summary>
    /// <remarks>
    /// Disabling asks first, because it signs out everyone who is signed in to the company.
    /// </remarks>
    public abstract class ShellCompaniesBase : ShellOperatorPageBase
    {
        private List<ShellCompanyRow> _companies = [];

        /// <summary>Gets or sets whether the list is drawn as cards.</summary>
        [Parameter]
        public bool IsNarrow { get; set; }

        /// <summary>Gets or sets the search text.</summary>
        internal string? Search { get; set; }

        /// <summary>Gets or sets the tenant the list is filtered by, blank for every tenant.</summary>
        internal string TenantId { get; set; } = string.Empty;

        /// <summary>Gets the companies that match the search text and the tenant filter.</summary>
        internal IEnumerable<ShellCompanyRow> Rows => _companies.Where(row
            => OperatorTenantRules.MatchesTenant(row.Company, TenantId) && OperatorConsoleRules.Matches(row.Company, Search));

        /// <summary>Gets whether the deployment serves several tenants. Nothing here mentions a tenant unless it does.</summary>
        internal bool IsMultiTenant { get; private set; }

        /// <summary>Gets every tenant, empty unless the deployment serves several.</summary>
        internal IReadOnlyList<TenantSummary> Tenants { get; private set; } = [];

        /// <summary>Gets the choices of the tenant filter.</summary>
        internal IReadOnlyList<KeyValuePair<string, string>> TenantChoices { get; private set; } = [];

        /// <summary>Gets every company.</summary>
        internal IReadOnlyList<CompanySummary> GetCompanies() => [.. _companies.Select(row => row.Company)];

        /// <summary>
        /// Gets the line that names the head company of the one organization, or <see langword="null"/> with several tenants.
        /// </summary>
        internal string? GroupText { get; private set; }

        /// <summary>Gets the databases a new company can use.</summary>
        internal IReadOnlyList<string> AvailableDatabaseIds { get; private set; } = [];

        /// <summary>Gets whether the dialog that adds a company is open.</summary>
        internal bool IsAdding { get; private set; }

        /// <summary>Gets the company being renamed.</summary>
        internal ShellCompanyRow? Renaming { get; private set; }

        /// <summary>Gets the company whose tenant is being changed.</summary>
        internal ShellCompanyRow? Moving { get; private set; }

        /// <summary>Gets whether the dialog that sets the head company of the one organization is open.</summary>
        internal bool IsSettingHead { get; private set; }

        /// <summary>Gets the company the user is asked about before it is disabled.</summary>
        internal ShellCompanyRow? Disabling { get; private set; }

        /// <summary>Gets the title of the question before a company is disabled.</summary>
        internal string DisableTitle => PolhemShellText.Format(PolhemShellText.OperatorKeyDisableTitle, Disabling?.Company.CompanyId);

        /// <inheritdoc/>
        protected override Task OnInitializedAsync()
        {
            TenantId = Console?.CompanyTenantId ?? string.Empty;
            return RunAsync(LoadAsync);
        }

        /// <summary>Enables a disabled company, or asks before an enabled one is disabled.</summary>
        /// <param name="row">The company.</param>
        internal async Task ToggleAsync(ShellCompanyRow row)
        {
            if (IsBusy) { return; }
            if (row.Company.Enabled)
                Disabling = row;
            else
                await SetEnabledAsync(row.Company.CompanyId, enabled: true).ConfigureAwait(true);
        }

        /// <summary>Disables the company the user was asked about.</summary>
        internal async Task ConfirmDisableAsync()
        {
            if (Disabling is not { } row) { return; }
            Disabling = null;
            await SetEnabledAsync(row.Company.CompanyId, enabled: false).ConfigureAwait(true);
        }

        /// <summary>Leaves the company enabled.</summary>
        internal void CancelDisable() => Disabling = null;

        /// <summary>Reads the companies again, so the databases offered are the current ones, and opens the add dialog.</summary>
        internal async Task OpenAddAsync()
        {
            if (!HasDialog && await RunAsync(LoadAsync).ConfigureAwait(true)) { IsAdding = true; }
        }

        /// <summary>Opens the rename dialog.</summary>
        /// <param name="row">The company.</param>
        internal void OpenRename(ShellCompanyRow row)
        {
            // Over a slow link the click can arrive while the add dialog is being opened.
            if (!IsBusy && !HasDialog) { Renaming = row; }
        }

        /// <summary>Reads the companies and tenants again and opens the dialog that changes a company's tenant.</summary>
        /// <param name="row">The company.</param>
        internal async Task OpenMoveAsync(ShellCompanyRow row)
        {
            if (HasDialog || !await RunAsync(LoadAsync).ConfigureAwait(true)) { return; }
            Moving = _companies.Find(current => OperatorTenantRules.IsSameId(current.Company.CompanyId, row.Company.CompanyId));
        }

        /// <summary>Reads the companies again and opens the dialog that sets the head company.</summary>
        internal async Task OpenHeadAsync()
        {
            if (HasDialog || !await RunAsync(LoadAsync).ConfigureAwait(true)) { return; }
            IsSettingHead = !IsMultiTenant;
        }

        private bool HasDialog => IsAdding || IsSettingHead || Renaming is not null || Moving is not null || Disabling is not null;

        /// <summary>Closes the open dialog and reads the companies again.</summary>
        internal async Task CloseDialogAsync()
        {
            var before = IsAdding ? GetCompanies() : null;
            IsAdding = false;
            Renaming = null;
            Moving = null;
            IsSettingHead = false;
            // The new company would not be listed, as if it had not been added.
            if (await RunAsync(LoadAsync).ConfigureAwait(true) && before is not null && OperatorTenantRules.HidesNewCompany(before, GetCompanies(), TenantId))
                TenantId = string.Empty;
        }

        private Task<bool> SetEnabledAsync(string companyId, bool enabled) => RunChangeAsync(async () =>
        {
            await Client.System.SetCompanyEnabledAsync(companyId, enabled).ConfigureAwait(true);
            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        });

        private async Task LoadAsync(CancellationToken cancellationToken)
        {
            var response = await Client.System.ListCompaniesAsync(cancellationToken).ConfigureAwait(true);
            // Asked for only where they are shown: the tenant of a deployment for one organization is not.
            var tenants = response.IsMultiTenant
                ? (await Client.System.ListTenantsAsync(cancellationToken).ConfigureAwait(true)).Tenants ?? []
                : [];
            _companies = [.. (response.Companies ?? []).Select(company => new ShellCompanyRow(company))];
            AvailableDatabaseIds = response.AvailableDatabaseIds ?? [];
            IsMultiTenant = response.IsMultiTenant;
            Tenants = tenants;
            TenantChoices =
                [KeyValuePair.Create(string.Empty, PolhemShellText.Get(PolhemShellText.OperatorTenantAll)), .. OperatorTenantRules.TenantChoices(tenants)];
            // A filter that is no longer among the choices would empty the list with nothing on the screen to say why.
            TenantId = OperatorTenantRules.FindChoice(TenantChoices, TenantId) ?? string.Empty;
            GroupText = response.IsMultiTenant ? null : DescribeHead();
            Console?.SetDeployment(response.IsMultiTenant);
        }

        private string DescribeHead()
        {
            var head = _companies.Find(row => row.Company.IsHeadCompany)?.Company;
            return PolhemShellText.Format(PolhemShellText.OperatorCompanyGroup,
                head is null ? PolhemShellText.Get(PolhemShellText.OperatorHeadNone) : OperatorTenantRules.Describe(head.CompanyId, head.CompanyName));
        }
    }
}
