using CommunityToolkit.Mvvm.Input;
using Polhem.UI.Avalonia.Shell.Localization;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>The question before an API key is disabled.</summary>
    /// <param name="sysId">The key's id.</param>
    /// <param name="message">What disabling it does.</param>
    /// <param name="answered">Invoked with whether to disable it.</param>
    internal sealed partial class DisableApiKeyViewModel(string sysId, string message, Func<bool, Task> answered) : OperatorPageViewModel
    {
        /// <summary>Gets the title.</summary>
        public string Title => ShellLocalizer.Current.Format("Operator_KeyDisableTitle", sysId);

        /// <summary>Gets what disabling the key does.</summary>
        public string Message => message;

        [RelayCommand]
        private Task ConfirmAsync() => answered(true);

        [RelayCommand]
        private Task CancelAsync() => answered(false);
    }
}
