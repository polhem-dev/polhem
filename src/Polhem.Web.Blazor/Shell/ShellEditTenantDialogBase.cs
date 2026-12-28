using Microsoft.AspNetCore.Components;
using Polhem.Definition.Identity;
using Polhem.UI.Core.Operators;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the dialog that changes a tenant's name and head company, which a UI package draws. The id cannot be
    /// changed.
    /// </summary>
    public abstract class ShellEditTenantDialogBase : ShellOperatorPageBase
    {
        private OperatorTenantEdit _edit = default!;

        /// <summary>Gets or sets the tenant.</summary>
        [Parameter]
        [EditorRequired]
        public ShellTenantRow Row { get; set; } = default!;

        /// <summary>Gets or sets the tenant's companies, one of which can be its head company.</summary>
        [Parameter]
        [EditorRequired]
        public IReadOnlyList<CompanySummary> Companies { get; set; } = [];

        /// <summary>Gets or sets the callback raised when the dialog closes, whether or not it saved.</summary>
        [Parameter]
        public EventCallback OnClosed { get; set; }

        /// <summary>Gets or sets the tenant's name.</summary>
        internal string? TenantName { get; set; }

        /// <summary>Gets or sets the head company, blank for none.</summary>
        internal string HeadCompanyId { get; set; } = string.Empty;

        /// <summary>Gets the head companies to choose from.</summary>
        internal IReadOnlyList<KeyValuePair<string, string>> HeadChoices { get; private set; } = [];

        /// <summary>Gets the title.</summary>
        internal string Title => PolhemShellText.Format(PolhemShellText.OperatorTenantEditTitle, Row.Tenant.TenantId);

        /// <summary>Gets whether the values can be sent.</summary>
        internal bool CanSave => !IsBusy && !string.IsNullOrWhiteSpace(TenantName);

        /// <inheritdoc/>
        protected override void OnInitialized()
        {
            _edit = new OperatorTenantEdit(Row.Tenant);
            TenantName = Row.Tenant.TenantName;
            HeadChoices = OperatorTenantRules.HeadCompanyChoices(Companies, Row.Tenant.HeadCompanyId, PolhemShellText.Get(PolhemShellText.OperatorHeadNone));
            HeadCompanyId = OperatorTenantRules.FindChoice(HeadChoices, Row.Tenant.HeadCompanyId) ?? string.Empty;
        }

        /// <summary>Saves what changed and closes the dialog.</summary>
        internal async Task SaveAsync()
        {
            if (!CanSave) { return; }
            var tenantId = Row.Tenant.TenantId;
            var saved = await RunChangeAsync(() => _edit.SaveAsync(TenantName!.Trim(), HeadCompanyId,
                headCompanyId => Client.System.SetTenantHeadCompanyAsync(tenantId, headCompanyId),
                tenantName => Client.System.RenameTenantAsync(tenantId, tenantName))).ConfigureAwait(true);
            if (saved) { await OnClosed.InvokeAsync().ConfigureAwait(true); }
        }

        /// <summary>Closes the dialog without saving.</summary>
        internal Task CancelAsync() => IsBusy ? Task.CompletedTask : OnClosed.InvokeAsync();
    }
}
