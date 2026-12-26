using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.UI.ApiBridge;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Operators;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>
    /// The step after a deployment operator signed in: a top bar with the operator and a sign-out command, and tabs for the
    /// companies, the API keys, the audit log of every company and the operator's password.
    /// </summary>
    /// <remarks>
    /// An operator session belongs to no company, so there is no menu and no form. Signing out returns to the operator
    /// sign-in, and so does a call the server refuses because the session has ended.
    /// </remarks>
    internal sealed partial class OperatorConsoleViewModel : ViewModelBase
    {
        private readonly Func<Task> _signOut;
        private readonly Action _onSignedOut;
        private readonly string _operatorName;
        private readonly IOperatorConsoleServer _server;
        private bool _hasLeft;

        /// <summary>Initializes the console, signing out through <see cref="ClientInfo.ApiClient"/>.</summary>
        /// <param name="options">The application's options.</param>
        /// <param name="onSignedOut">Invoked after signing out.</param>
        public OperatorConsoleViewModel(PolhemShellOptions options, Action onSignedOut)
            : this(options, ClientInfo.UserInfo?.UserName ?? string.Empty, SignOutOfServerAsync, onSignedOut, new OperatorConsoleServer())
        {
        }

        /// <summary>Initializes the console with the call that signs out, so tests need no server.</summary>
        /// <param name="options">The application's options.</param>
        /// <param name="operatorName">The signed-in operator's display name.</param>
        /// <param name="signOut">Ends the session.</param>
        /// <param name="onSignedOut">Invoked after signing out, whether or not the server answered.</param>
        /// <param name="server">The server the pages ask.</param>
        internal OperatorConsoleViewModel(PolhemShellOptions options, string operatorName, Func<Task> signOut, Action onSignedOut,
            IOperatorConsoleServer server)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(operatorName);
            ArgumentNullException.ThrowIfNull(signOut);
            ArgumentNullException.ThrowIfNull(onSignedOut);
            ArgumentNullException.ThrowIfNull(server);
            AppTitle = options.AppTitle;
            _operatorName = operatorName;
            _signOut = signOut;
            _onSignedOut = onSignedOut;
            _server = server;
            _server.SessionRejected += OnSessionRejected;
            Page = new CompaniesViewModel(server);
        }

        /// <summary>Gets the application title.</summary>
        public string AppTitle { get; }

        /// <summary>Gets the top bar's caption of the signed-in operator, in the interface language.</summary>
        public string OperatorCaption => ShellLocalizer.Current.Format("Operator_User", _operatorName);

        /// <summary>Gets the page shown. Each visit starts a new one, which reads the server again.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsCompanies), nameof(IsApiKeys), nameof(IsAuditLog), nameof(IsChangePassword), nameof(CanLeavePage))]
        public partial OperatorPageViewModel Page { get; private set; }

        /// <summary>Gets whether the companies are shown.</summary>
        public bool IsCompanies => Page is CompaniesViewModel;

        /// <summary>Gets whether the API keys are shown.</summary>
        public bool IsApiKeys => Page is ApiKeysViewModel;

        /// <summary>Gets whether the audit log is shown.</summary>
        public bool IsAuditLog => Page is AuditLogViewModel;

        /// <summary>Gets whether the password page is shown.</summary>
        public bool IsChangePassword => Page is ChangePasswordViewModel;

        /// <summary>
        /// Gets whether the tabs and the sign-out can be used. An open dialog blocks them: it may show an issued key that
        /// nothing can show again. So does a change still running, whose outcome would be lost.
        /// </summary>
        public bool CanLeavePage => Page is { IsChanging: false, HasDialog: false };

        /// <summary>Gets or sets whether the window is narrow, where the lists are drawn as cards.</summary>
        [ObservableProperty]
        public partial bool IsNarrow { get; set; }

        partial void OnIsNarrowChanged(bool value) => Page.IsNarrow = value;

        [RelayCommand]
        private void ShowCompanies() => Page = new CompaniesViewModel(_server) { IsNarrow = IsNarrow };

        [RelayCommand]
        private void ShowApiKeys() => Page = new ApiKeysViewModel(_server) { IsNarrow = IsNarrow };

        [RelayCommand]
        private void ShowAuditLog() => Page = new AuditLogViewModel(_server) { IsNarrow = IsNarrow };

        [RelayCommand]
        private void ShowChangePassword() => Page = new ChangePasswordViewModel(_server) { IsNarrow = IsNarrow };

        partial void OnPageChanged(OperatorPageViewModel oldValue, OperatorPageViewModel newValue)
        {
            // The first page replaces none, although the generated signature says otherwise.
            if (oldValue is not null) { oldValue.PropertyChanged -= OnPagePropertyChanged; }
            newValue.PropertyChanged += OnPagePropertyChanged;
        }

        private void OnPagePropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(OperatorPageViewModel.HasDialog) or nameof(OperatorPageViewModel.IsChanging))
                OnPropertyChanged(nameof(CanLeavePage));
        }

        // The event comes on the thread of the refused call.
        private void OnSessionRejected(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() => _ = SignOutAsync());

        /// <inheritdoc/>
        public override void RefreshText()
        {
            base.RefreshText();
            OnPropertyChanged(nameof(OperatorCaption));
        }

        private static async Task SignOutOfServerAsync()
        {
            var client = ClientInfo.ApiClient;
            // A server that does not answer must not keep the user on this screen.
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try
            {
                await client.System.LogoutAsync(timeout.Token).ConfigureAwait(true);
            }
            finally
            {
                // As on the forms screen: a server that no longer knows the token still leaves the viewer signed out.
                client.SignOut();
                ClientInfo.ClearCompanyContext();
            }
        }

        [RelayCommand]
        private async Task SignOutAsync()
        {
            // Two refused calls, or the sign-out of a session that has ended, would otherwise leave twice.
            if (_hasLeft) { return; }
            _hasLeft = true;
            _server.SessionRejected -= OnSessionRejected;
            try
            {
                await _signOut().ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                // Boundary: the local session is discarded either way; rethrowing from a command would end as an
                // unobserved task exception.
                Trace.TraceWarning("Sign-out did not reach the server: {0}", ex.Message);
            }

            _onSignedOut();
        }
    }
}
