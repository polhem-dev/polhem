using CommunityToolkit.Mvvm.ComponentModel;
using Polhem.UI.Avalonia.Shell.Localization;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>
    /// What the pages and dialogs of the operator console share, and <see cref="GroupAccountsViewModel"/> with them: one
    /// call at a time, whose failure becomes the status line.
    /// </summary>
    internal abstract partial class OperatorPageViewModel : ViewModelBase
    {
        /// <summary>Gets whether a call is running.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsNotBusy))]
        public partial bool IsBusy { get; private set; }

        /// <summary>Gets whether no call is running; inputs and buttons bind to it.</summary>
        public bool IsNotBusy => !IsBusy;

        /// <summary>Gets whether a call that changes something is running, so the console keeps the page.</summary>
        [ObservableProperty]
        public partial bool IsChanging { get; private set; }

        /// <summary>
        /// Gets whether the deployment serves several tenants, or <c>null</c> while the page has no answer of the server that
        /// says so.
        /// </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasTenants))]
        public partial bool? IsMultiTenant { get; protected set; }

        /// <summary>Gets whether tenants are shown. A page mentions none unless it is.</summary>
        public bool HasTenants => IsMultiTenant is true;

        /// <summary>Gets or sets whether the window is narrow, where the lists are drawn as cards.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsWide))]
        public partial bool IsNarrow { get; set; }

        /// <summary>Gets whether the lists are drawn as tables.</summary>
        public bool IsWide => !IsNarrow;

        /// <summary>Gets the dialog open over the page, or <c>null</c>.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasDialog), nameof(HasNoDialog))]
        public partial OperatorPageViewModel? Dialog { get; protected set; }

        /// <summary>Gets whether a dialog is open.</summary>
        public bool HasDialog => Dialog is not null;

        /// <summary>Gets whether the page behind the dialogs can be used.</summary>
        public bool HasNoDialog => Dialog is null;

        /// <summary>
        /// Runs a call to the server and shows its failure. A call while another runs does nothing.
        /// </summary>
        /// <param name="action">The call.</param>
        /// <returns><see langword="true"/> when the call succeeded.</returns>
        protected async Task<bool> RunAsync(Func<Task> action)
        {
            if (IsBusy) { return false; }
            IsBusy = true;
            Show(string.Empty, isError: false);
            try
            {
                await action().ConfigureAwait(true);
                return true;
            }
            catch (Exception ex)
            {
                // Boundary: an exception that leaves a command ends as an unobserved task exception, so the page shows it.
                Show(ex.Message, isError: true);
                return false;
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>
        /// Runs a call that changes something, as <see cref="RunAsync"/> does. The console keeps the page until the call has
        /// ended, so its outcome is seen.
        /// </summary>
        /// <param name="action">The call.</param>
        /// <returns><see langword="true"/> when the call succeeded.</returns>
        protected async Task<bool> RunChangeAsync(Func<Task> action)
        {
            if (IsBusy) { return false; }
            IsChanging = true;
            try
            {
                return await RunAsync(action).ConfigureAwait(true);
            }
            finally
            {
                IsChanging = false;
            }
        }

        /// <summary>Shows a text in the status line.</summary>
        /// <param name="text">The text.</param>
        /// <param name="isError">Whether it reports a failure.</param>
        protected void Show(string text, bool isError)
        {
            Status = text;
            IsError = isError;
        }

        /// <summary>Shows a text of the shell in the status line.</summary>
        /// <param name="key">The key of the text.</param>
        /// <param name="isError">Whether it reports a failure.</param>
        protected void ShowText(string key, bool isError) => Show(ShellLocalizer.Current[key], isError);
    }
}
