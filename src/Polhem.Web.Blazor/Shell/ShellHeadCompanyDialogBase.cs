using Microsoft.AspNetCore.Components;
using Polhem.Definition.Identity;
using Polhem.UI.Core.Operators;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the dialog that sets the head company of a deployment for one organization, which a UI package draws.
    /// </summary>
    /// <remarks>The server keeps the group on the deployment's only tenant, which the dialog does not mention.</remarks>
    public abstract class ShellHeadCompanyDialogBase : ShellOperatorPageBase
    {
        private string _current = string.Empty;

        /// <summary>Gets or sets every company.</summary>
        [Parameter]
        [EditorRequired]
        public IReadOnlyList<CompanySummary> Companies { get; set; } = [];

        /// <summary>Gets or sets the callback raised when the dialog closes, whether or not it saved.</summary>
        [Parameter]
        public EventCallback OnClosed { get; set; }

        /// <summary>Gets or sets the head company, blank for none.</summary>
        internal string HeadCompanyId { get; set; } = string.Empty;

        /// <summary>Gets the head companies to choose from.</summary>
        internal IReadOnlyList<KeyValuePair<string, string>> HeadChoices { get; private set; } = [];

        /// <summary>Gets whether another head company is chosen.</summary>
        internal bool CanSave => !IsBusy && !OperatorTenantRules.IsSameId(HeadCompanyId, _current);

        /// <inheritdoc/>
        protected override void OnInitialized()
        {
            _current = Companies.FirstOrDefault(company => company.IsHeadCompany)?.CompanyId ?? string.Empty;
            HeadChoices = OperatorTenantRules.HeadCompanyChoices(OperatorTenantRules.HeadCompanyCandidates(Companies), _current,
                PolhemShellText.Get(PolhemShellText.OperatorHeadNone));
            HeadCompanyId = OperatorTenantRules.FindChoice(HeadChoices, _current) ?? string.Empty;
        }

        /// <summary>Sets the head company and closes the dialog.</summary>
        internal async Task SaveAsync()
        {
            if (!CanSave) { return; }
            // A blank tenant is the only one the deployment has.
            var saved = await RunChangeAsync(() => Client.System.SetTenantHeadCompanyAsync(string.Empty, HeadCompanyId)).ConfigureAwait(true);
            if (saved) { await OnClosed.InvokeAsync().ConfigureAwait(true); }
        }

        /// <summary>Closes the dialog without saving.</summary>
        internal Task CancelAsync() => IsBusy ? Task.CompletedTask : OnClosed.InvokeAsync();
    }
}
