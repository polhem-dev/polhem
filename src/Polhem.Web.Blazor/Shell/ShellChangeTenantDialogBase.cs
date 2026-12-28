using Microsoft.AspNetCore.Components;
using Polhem.Definition.Identity;
using Polhem.UI.Core.Operators;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the dialog that moves a company to another tenant, which a UI package draws.
    /// </summary>
    /// <remarks>
    /// The server refuses a head company, and a company that accounts of its group can enter; its message is shown.
    /// </remarks>
    public abstract class ShellChangeTenantDialogBase : ShellOperatorPageBase
    {
        /// <summary>Gets or sets the company.</summary>
        [Parameter]
        [EditorRequired]
        public ShellCompanyRow Row { get; set; } = default!;

        /// <summary>Gets or sets the tenants to choose from.</summary>
        [Parameter]
        [EditorRequired]
        public IReadOnlyList<TenantSummary> Tenants { get; set; } = [];

        /// <summary>Gets or sets every company, to show those the chosen tenant has.</summary>
        [Parameter]
        [EditorRequired]
        public IReadOnlyList<CompanySummary> Companies { get; set; } = [];

        /// <summary>Gets or sets the callback raised when the dialog closes, whether or not it saved.</summary>
        [Parameter]
        public EventCallback OnClosed { get; set; }

        /// <summary>Gets or sets the tenant, at first the company's own.</summary>
        internal string? TenantId { get; set; }

        /// <summary>Gets the tenants to choose from.</summary>
        internal IReadOnlyList<KeyValuePair<string, string>> TenantChoices { get; private set; } = [];

        /// <summary>Gets the companies the chosen tenant has.</summary>
        internal IReadOnlyList<CompanySummary> TenantCompanies => OperatorTenantRules.CompaniesOf(Companies, TenantId);

        /// <summary>Gets the title.</summary>
        internal string Title => PolhemShellText.Format(PolhemShellText.OperatorTenantChangeTitle, Row.Company.CompanyId);

        /// <summary>Gets whether another tenant is chosen.</summary>
        internal bool CanSave => !IsBusy && !string.IsNullOrEmpty(TenantId) && !OperatorTenantRules.IsSameId(TenantId, Row.Company.TenantId);

        /// <inheritdoc/>
        protected override void OnInitialized()
        {
            TenantChoices = OperatorTenantRules.TenantChoices(Tenants);
            TenantId = OperatorTenantRules.FindChoice(TenantChoices, Row.Company.TenantId);
        }

        /// <summary>Moves the company and closes the dialog.</summary>
        internal async Task SaveAsync()
        {
            if (!CanSave) { return; }
            var saved = await RunChangeAsync(() => Client.System.SetCompanyTenantAsync(Row.Company.CompanyId, TenantId!)).ConfigureAwait(true);
            if (saved) { await OnClosed.InvokeAsync().ConfigureAwait(true); }
        }

        /// <summary>Closes the dialog without saving.</summary>
        internal Task CancelAsync() => IsBusy ? Task.CompletedTask : OnClosed.InvokeAsync();
    }
}
