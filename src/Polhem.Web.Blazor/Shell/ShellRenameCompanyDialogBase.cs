using Microsoft.AspNetCore.Components;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the dialog that changes a company's name, which a UI package draws. The id and the database cannot be
    /// changed.
    /// </summary>
    public abstract class ShellRenameCompanyDialogBase : ShellOperatorPageBase
    {
        /// <summary>Gets or sets the company.</summary>
        [Parameter]
        [EditorRequired]
        public ShellCompanyRow Row { get; set; } = default!;

        /// <summary>Gets or sets the callback raised when the dialog closes, whether or not it saved.</summary>
        [Parameter]
        public EventCallback OnClosed { get; set; }

        /// <summary>Gets or sets the company's name.</summary>
        internal string? CompanyName { get; set; }

        /// <summary>Gets the title.</summary>
        internal string Title => PolhemShellText.Format(PolhemShellText.OperatorCompanyRenameTitle, Row.Company.CompanyId);

        /// <summary>Gets whether the name can be sent.</summary>
        internal bool CanSave => !IsBusy && !string.IsNullOrWhiteSpace(CompanyName);

        /// <inheritdoc/>
        protected override void OnInitialized() => CompanyName = Row.Company.CompanyName;

        /// <summary>Saves the name and closes the dialog.</summary>
        internal async Task SaveAsync()
        {
            if (!CanSave) { return; }
            var saved = await RunChangeAsync(() => Client.System.RenameCompanyAsync(Row.Company.CompanyId, CompanyName!.Trim()))
                .ConfigureAwait(true);
            if (saved) { await OnClosed.InvokeAsync().ConfigureAwait(true); }
        }

        /// <summary>Closes the dialog without saving.</summary>
        internal Task CancelAsync() => IsBusy ? Task.CompletedTask : OnClosed.InvokeAsync();
    }
}
