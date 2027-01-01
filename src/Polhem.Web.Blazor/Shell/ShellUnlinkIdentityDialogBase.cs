using Microsoft.AspNetCore.Components;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the dialog that unlinks an external identity from the operator's account, which a UI package draws.
    /// </summary>
    public abstract class ShellUnlinkIdentityDialogBase : ShellOperatorPageBase
    {
        /// <summary>Gets or sets the identity.</summary>
        [Parameter]
        [EditorRequired]
        public ShellOperatorIdentityRow Row { get; set; } = default!;

        /// <summary>Gets or sets the callback raised when the dialog closes, whether or not it unlinked.</summary>
        [Parameter]
        public EventCallback OnClosed { get; set; }

        /// <summary>Gets or sets the operator's current password.</summary>
        internal string? CurrentPassword { get; set; }

        /// <summary>Gets what unlinking does.</summary>
        internal string Message => PolhemShellText.Format(PolhemShellText.OperatorIdentityUnlinkMessage, Row.Identity.DisplayName);

        /// <summary>Gets whether the password can be sent.</summary>
        internal bool CanUnlink => !IsBusy && !string.IsNullOrEmpty(CurrentPassword);

        /// <summary>Unlinks the identity and closes the dialog.</summary>
        internal async Task UnlinkAsync()
        {
            if (!CanUnlink) { return; }
            if (!await RunChangeAsync(() => Client.System.UnlinkOperatorIdentityAsync(Row.Identity.RowId, CurrentPassword!)).ConfigureAwait(true)) { return; }
            CurrentPassword = null;
            await OnClosed.InvokeAsync().ConfigureAwait(true);
        }

        /// <summary>Closes the dialog without unlinking.</summary>
        internal Task CancelAsync() => IsBusy ? Task.CompletedTask : OnClosed.InvokeAsync();
    }
}
