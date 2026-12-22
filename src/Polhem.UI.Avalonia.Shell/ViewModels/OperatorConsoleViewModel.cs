using System.Diagnostics;
using CommunityToolkit.Mvvm.Input;
using Polhem.UI.ApiBridge;
using Polhem.UI.Avalonia.Shell.Localization;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>
    /// The step after a deployment operator signed in: a top bar with the operator and a sign-out command, and a page
    /// that says the console has nothing to show yet.
    /// </summary>
    /// <remarks>
    /// An operator session belongs to no company, so there is no menu and no form. Signing out returns to the operator
    /// sign-in.
    /// </remarks>
    internal sealed partial class OperatorConsoleViewModel : ViewModelBase
    {
        private readonly Func<Task> _signOut;
        private readonly Action _onSignedOut;
        private readonly string _operatorName;

        /// <summary>Initializes the console, signing out through <see cref="ClientInfo.ApiClient"/>.</summary>
        /// <param name="options">The application's options.</param>
        /// <param name="onSignedOut">Invoked after signing out.</param>
        public OperatorConsoleViewModel(PolhemShellOptions options, Action onSignedOut)
            : this(options, ClientInfo.UserInfo?.UserName ?? string.Empty, SignOutOfServerAsync, onSignedOut)
        {
        }

        /// <summary>Initializes the console with the call that signs out, so tests need no server.</summary>
        /// <param name="options">The application's options.</param>
        /// <param name="operatorName">The signed-in operator's display name.</param>
        /// <param name="signOut">Ends the session.</param>
        /// <param name="onSignedOut">Invoked after signing out, whether or not the server answered.</param>
        internal OperatorConsoleViewModel(PolhemShellOptions options, string operatorName, Func<Task> signOut, Action onSignedOut)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(operatorName);
            ArgumentNullException.ThrowIfNull(signOut);
            ArgumentNullException.ThrowIfNull(onSignedOut);
            AppTitle = options.AppTitle;
            _operatorName = operatorName;
            _signOut = signOut;
            _onSignedOut = onSignedOut;
        }

        /// <summary>Gets the application title.</summary>
        public string AppTitle { get; }

        /// <summary>Gets the top bar's caption of the signed-in operator, in the interface language.</summary>
        public string OperatorCaption => ShellLocalizer.Current.Format("Operator_User", _operatorName);

        /// <inheritdoc/>
        public override void RefreshText()
        {
            base.RefreshText();
            OnPropertyChanged(nameof(OperatorCaption));
        }

        private static async Task SignOutOfServerAsync()
        {
            var client = ClientInfo.ApiClient;
            try
            {
                await client.System.LogoutAsync().ConfigureAwait(true);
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
