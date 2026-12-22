using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.UI.Avalonia.Shell.Operators;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>The page where a deployment operator changes their own password.</summary>
    /// <remarks>
    /// The server ends the operator's other sessions and keeps this one, so the console stays open. The length rule and
    /// the check of the current password are the server's; its message is shown.
    /// </remarks>
    /// <param name="server">The server.</param>
    internal sealed partial class ChangePasswordViewModel(IOperatorConsoleServer server) : OperatorPageViewModel
    {
        /// <summary>Gets or sets the current password.</summary>
        [ObservableProperty]
        public partial string CurrentPassword { get; set; } = string.Empty;

        /// <summary>Gets or sets the new password.</summary>
        [ObservableProperty]
        public partial string NewPassword { get; set; } = string.Empty;

        /// <summary>Gets or sets the new password again.</summary>
        [ObservableProperty]
        public partial string ConfirmPassword { get; set; } = string.Empty;

        [RelayCommand]
        private async Task ChangeAsync()
        {
            if (CurrentPassword.Length == 0 || NewPassword.Length == 0)
            {
                ShowText("Operator_PasswordRequired", isError: true);
                return;
            }
            if (!string.Equals(NewPassword, ConfirmPassword, StringComparison.Ordinal))
            {
                ShowText("Operator_PasswordMismatch", isError: true);
                return;
            }

            if (!await RunChangeAsync(() => server.ChangePasswordAsync(CurrentPassword, NewPassword)).ConfigureAwait(true)) { return; }
            CurrentPassword = string.Empty;
            NewPassword = string.Empty;
            ConfirmPassword = string.Empty;
            ShowText("Operator_PasswordChanged", isError: false);
        }
    }
}
