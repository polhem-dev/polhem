using Microsoft.AspNetCore.Components;
using Polhem.Definition.Identity;
using Polhem.UI.Core.Operators;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the operator console's tenant page, which a UI package draws: the tenants with a search box, dialogs
    /// that add or edit one, and a command that shows a tenant's companies. A tenant cannot be deleted.
    /// </summary>
    /// <remarks>The console offers it only on a deployment that serves several tenants.</remarks>
    public abstract class ShellTenantsBase : ShellOperatorPageBase
    {
        private List<ShellTenantRow> _tenants = [];

        /// <summary>Gets or sets whether the list is drawn as cards.</summary>
        [Parameter]
        public bool IsNarrow { get; set; }

        /// <summary>Gets or sets the search text.</summary>
        internal string? Search { get; set; }

        /// <summary>Gets the tenants that match the search text.</summary>
        internal IEnumerable<ShellTenantRow> Rows => _tenants.Where(row => OperatorConsoleRules.Matches(row.Tenant, Search));

        /// <summary>Gets whether the dialog that adds a tenant is open.</summary>
        internal bool IsAdding { get; private set; }

        /// <summary>Gets the tenant being edited.</summary>
        internal ShellTenantRow? Editing { get; private set; }

        /// <summary>Gets the companies of the tenant being edited.</summary>
        internal IReadOnlyList<CompanySummary> EditingCompanies { get; private set; } = [];

        /// <inheritdoc/>
        protected override Task OnInitializedAsync() => RunAsync(LoadAsync);

        /// <summary>Opens the add dialog.</summary>
        internal void OpenAdd()
        {
            if (!IsBusy && Editing is null) { IsAdding = true; }
        }

        /// <summary>Reads the tenants and companies again, so the dialog starts from what the server holds, and opens it.</summary>
        /// <param name="row">The tenant.</param>
        internal async Task OpenEditAsync(ShellTenantRow row)
        {
            if (IsAdding || Editing is not null) { return; }
            await RunAsync(async cancellationToken =>
            {
                await LoadAsync(cancellationToken).ConfigureAwait(true);
                var companies = (await Client.System.ListCompaniesAsync(cancellationToken).ConfigureAwait(true)).Companies ?? [];
                EditingCompanies = OperatorTenantRules.CompaniesOf(companies, row.Tenant.TenantId);
                Editing = _tenants.Find(current => OperatorTenantRules.IsSameId(current.Tenant.TenantId, row.Tenant.TenantId));
            }).ConfigureAwait(true);
        }

        /// <summary>Shows the companies of a tenant on the company page.</summary>
        /// <param name="row">The tenant.</param>
        internal void ShowCompanies(ShellTenantRow row) => Console?.ShowCompaniesOf(row.Tenant.TenantId);

        /// <summary>Closes the open dialog and reads the tenants again.</summary>
        internal async Task CloseDialogAsync()
        {
            IsAdding = false;
            Editing = null;
            await RunAsync(LoadAsync).ConfigureAwait(true);
        }

        private async Task LoadAsync(CancellationToken cancellationToken)
        {
            var response = await Client.System.ListTenantsAsync(cancellationToken).ConfigureAwait(true);
            _tenants = response.IsMultiTenant ? [.. (response.Tenants ?? []).Select(tenant => new ShellTenantRow(tenant))] : [];
            Console?.SetDeployment(response.IsMultiTenant);
        }
    }
}
