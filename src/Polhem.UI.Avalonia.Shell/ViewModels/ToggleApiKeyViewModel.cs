using CommunityToolkit.Mvvm.Input;
using Polhem.UI.Avalonia.Shell.Localization;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>The question before an API key is enabled or disabled.</summary>
    /// <param name="sysId">The key's id.</param>
    /// <param name="enable">Whether the key is to be enabled.</param>
    /// <param name="message">What the change does.</param>
    /// <param name="answered">Invoked with whether to make the change.</param>
    internal sealed partial class ToggleApiKeyViewModel(string sysId, bool enable, string message, Func<bool, Task> answered) : OperatorPageViewModel
    {
        /// <summary>Gets the title.</summary>
        public string Title => ShellLocalizer.Current.Format(enable ? "Operator_KeyEnableTitle" : "Operator_KeyDisableTitle", sysId);

        /// <summary>Gets what the change does.</summary>
        public string Message => message;

        /// <summary>Gets the caption of the button that makes the change.</summary>
        public string ConfirmText => ShellLocalizer.Current[enable ? "Operator_KeyEnable" : "Operator_KeyDisable"];

        [RelayCommand]
        private Task ConfirmAsync() => answered(true);

        [RelayCommand]
        private Task CancelAsync() => answered(false);
    }
}
