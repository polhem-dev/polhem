namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the page where a deployment operator changes their own password, which a UI package draws.
    /// </summary>
    /// <remarks>
    /// The server ends the operator's other sessions and keeps this one, so the console stays open. The length rule and
    /// the check of the current password are the server's; its message is shown.
    /// </remarks>
    public abstract class ShellChangePasswordBase : ShellOperatorPageBase
    {
        /// <summary>Gets or sets the current password.</summary>
        internal string CurrentPassword { get; set; } = string.Empty;

        /// <summary>Gets or sets the new password.</summary>
        internal string NewPassword { get; set; } = string.Empty;

        /// <summary>Gets or sets the new password again.</summary>
        internal string ConfirmPassword { get; set; } = string.Empty;

        /// <summary>Gets whether the last change succeeded.</summary>
        internal bool IsChanged { get; private set; }

        /// <summary>Changes the password.</summary>
        internal async Task ChangeAsync()
        {
            if (IsBusy) { return; }
            IsChanged = false;
            if (CurrentPassword.Length == 0 || NewPassword.Length == 0)
            {
                Error = PolhemShellText.Get(PolhemShellText.OperatorPasswordRequired);
                return;
            }
            if (!string.Equals(NewPassword, ConfirmPassword, StringComparison.Ordinal))
            {
                Error = PolhemShellText.Get(PolhemShellText.OperatorPasswordMismatch);
                return;
            }

            IsChanged = await RunChangeAsync(() => Client.System.ChangeOperatorPasswordAsync(CurrentPassword, NewPassword))
                .ConfigureAwait(true);
            if (!IsChanged) { return; }
            CurrentPassword = string.Empty;
            NewPassword = string.Empty;
            ConfirmPassword = string.Empty;
        }
    }
}
