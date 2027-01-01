using Microsoft.AspNetCore.Components;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the shell's deployment operator console, which a UI package draws: tabs for the companies, the API
    /// keys, the audit log of every company, the identity providers and the operator's own account, and for the tenants when the
    /// deployment serves several.
    /// </summary>
    /// <remarks>
    /// It opens no form and has no company choice: an operator session belongs to no company, and the server refuses it
    /// a company's data (ADR-071 decision 10).
    /// <para>
    /// The kind of deployment comes with the server's list of companies. <see cref="Polhem.Core.SysInfo.IsMultiTenant"/> holds the
    /// host's own setting instead, which is not the server's when the host calls a remote one.
    /// </para>
    /// </remarks>
    public abstract class ShellOperatorConsoleBase : ComponentBase
    {
        /// <summary>Gets the pages and their captions, in the order of the tabs.</summary>
        internal IEnumerable<(ShellOperatorPage Page, string Caption)> GetPages() =>
        [
            .. IsMultiTenant is true ? [(ShellOperatorPage.Tenants, PolhemShellText.Get(PolhemShellText.OperatorTenants))] : s_noPages,
            (ShellOperatorPage.Companies, PolhemShellText.Get(PolhemShellText.OperatorCompanies)),
            (ShellOperatorPage.ApiKeys, PolhemShellText.Get(PolhemShellText.OperatorApiKeys)),
            (ShellOperatorPage.AuditLog, PolhemShellText.Get(PolhemShellText.OperatorAuditLog)),
            (ShellOperatorPage.IdentityProviders, PolhemShellText.Get(PolhemShellText.OperatorProviders)),
            (ShellOperatorPage.Account, PolhemShellText.Get(PolhemShellText.OperatorMyAccount)),
        ];

        private static readonly (ShellOperatorPage Page, string Caption)[] s_noPages = [];

        [CascadingParameter]
        private ShellLayoutBase? Layout { get; set; }

        /// <summary>Gets the page shown.</summary>
        internal ShellOperatorPage Page { get; private set; } = ShellOperatorPage.Companies;

        /// <summary>Gets whether the deployment serves several tenants, or <c>null</c> until the server has said so.</summary>
        internal bool? IsMultiTenant { get; private set; }

        /// <summary>Gets the line that says which kind of deployment this is, or <c>null</c> until the server has said so.</summary>
        internal string? DeploymentText => IsMultiTenant switch
        {
            true => PolhemShellText.Get(PolhemShellText.OperatorDeploymentHosted),
            false => PolhemShellText.Get(PolhemShellText.OperatorDeploymentSelfHosted),
            null => null,
        };

        /// <summary>Gets the tenant the company page starts filtered by, or <c>null</c> for every tenant.</summary>
        internal string? CompanyTenantId { get; private set; }

        /// <summary>
        /// Gets the key of the company page. It changes when the tab is clicked on that page, which starts it again without its
        /// filters.
        /// </summary>
        internal int CompanyPageKey { get; private set; }

        /// <summary>Gets whether the screen is narrow, where the lists are drawn as cards.</summary>
        internal bool IsNarrow { get; private set; }

        /// <summary>Shows a page.</summary>
        /// <param name="page">The page.</param>
        internal void Show(ShellOperatorPage page)
        {
            if (IsPageHeld) { return; }
            if (page == ShellOperatorPage.Companies && Page == page) { CompanyPageKey++; }
            Page = page;
            CompanyTenantId = null;
        }

        /// <summary>Shows the companies of a tenant.</summary>
        /// <param name="tenantId">The tenant's id.</param>
        internal void ShowCompaniesOf(string tenantId)
        {
            if (IsPageHeld) { return; }
            Page = ShellOperatorPage.Companies;
            CompanyTenantId = tenantId;
            StateHasChanged();
        }

        /// <summary>Takes the kind of deployment from an answer of the server.</summary>
        /// <param name="isMultiTenant">Whether the deployment serves several tenants.</param>
        internal void SetDeployment(bool isMultiTenant)
        {
            if (IsMultiTenant == isMultiTenant) { return; }
            IsMultiTenant = isMultiTenant;
            // The tenant of a deployment for one organization is never shown.
            if (!isMultiTenant && Page == ShellOperatorPage.Tenants) { Page = ShellOperatorPage.Companies; }
            StateHasChanged();
        }

        /// <summary>Gets whether the page is changing something on the server, so neither the tabs nor signing out can be used.</summary>
        internal bool IsPageHeld { get; private set; }

        /// <summary>Keeps the page on the screen, or lets it go.</summary>
        /// <param name="held">Whether the page is changing something on the server.</param>
        internal void HoldPage(bool held)
        {
            IsPageHeld = held;
            Layout?.HoldOperator(held);
            StateHasChanged();
        }

        /// <summary>Follows a change of width.</summary>
        /// <param name="compact">Whether the screen is now narrow.</param>
        internal void OnCompactChanged(bool compact) => IsNarrow = compact;
    }
}
