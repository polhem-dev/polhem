using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.Api.Client;
using Polhem.Core;
using Polhem.Definition.Language;
using Polhem.UI.ApiBridge;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Navigation;
using Polhem.UI.Core;
using Polhem.UI.Core.Accounts;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>
    /// Last step: the navigation menu and the pane state. The paired view opens each form of the menu in a tab.
    /// </summary>
    /// <remarks>
    /// The menu is the server's <see cref="Polhem.Definition.Settings.MenuSettings"/>, fetched once after sign-in
    /// through <see cref="ClientInfo.DefineAccess"/>, so adding a form to the menu is a definition change, not a code
    /// change. Captions come from the <c>Menu</c> language namespace in the account's language when the client-wide
    /// definition loader is on (<see cref="MenuLocalizer"/>), and from the menu file otherwise.
    /// <para>
    /// Signing out returns to the sign-in step. The next sign-in fetches every definition again
    /// (<see cref="ClientInfo.ApplyLoginResult"/> discards the client's definition cache), so a definition changed
    /// while the application runs shows after signing out and in again; the server notices the changed files itself.
    /// </para>
    /// <para>
    /// A session that ended on the server returns to the sign-in step as well.
    /// </para>
    /// </remarks>
    internal sealed partial class FormsViewModel : ViewModelBase
    {
        private readonly PolhemShellOptions _options;
        private readonly Func<Task> _signOut;
        private readonly Action _onSignedOut;
        private readonly PolhemApiClient? _client;
        private bool _hasLeft;

        /// <summary>Gets or sets whether the navigation pane is open.</summary>
        [ObservableProperty]
        public partial bool IsPaneOpen { get; set; } = true;

        /// <summary>Initializes the forms screen, signing out through <see cref="ClientInfo.ApiClient"/>.</summary>
        /// <param name="options">The application's options.</param>
        /// <param name="onSignedOut">Invoked after signing out.</param>
        public FormsViewModel(PolhemShellOptions options, Action onSignedOut)
            : this(options, LoadMenuAsync, SignOutOfServerAsync, onSignedOut, ClientInfo.ApiClient)
        {
        }

        /// <summary>
        /// Initializes the forms screen with the calls that load the menu and sign out, so tests need no server.
        /// </summary>
        /// <param name="options">The application's options.</param>
        /// <param name="loadMenu">Loads the menu rows.</param>
        /// <param name="signOut">Ends the session.</param>
        /// <param name="onSignedOut">Invoked after signing out, whether or not the server answered.</param>
        /// <param name="client">The client whose ended session leaves the forms; <c>null</c> follows none.</param>
        internal FormsViewModel(PolhemShellOptions options, Func<Task<IReadOnlyList<NavItem>>> loadMenu, Func<Task> signOut,
            Action onSignedOut, PolhemApiClient? client = null)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(loadMenu);
            ArgumentNullException.ThrowIfNull(signOut);
            ArgumentNullException.ThrowIfNull(onSignedOut);
            _options = options;
            _signOut = signOut;
            _onSignedOut = onSignedOut;
            _client = client;
            if (_client is not null) { _client.SessionRejected += OnSessionRejected; }
            MenuLoaded = FillNavItemsAsync(loadMenu);
        }

        /// <summary>Gets the application title.</summary>
        public string AppTitle => _options.AppTitle;

        /// <summary>Gets the top bar's caption of the signed-in user and the company.</summary>
        public string UserCaption { get; } = $"{ClientInfo.UserInfo?.UserName} · {ClientInfo.Company?.CompanyName}";

        /// <summary>Gets the caption of the command that changes the user's own password.</summary>
        public string ChangePasswordText { get; } = UIText.Get(PolhemUIText.ChangePassword);

        /// <summary>
        /// Gets or sets whether the screen has no room for the user's name, so the command moves to the bottom of the menu.
        /// </summary>
        [ObservableProperty]
        public partial bool IsNarrow { get; set; }

        /// <summary>Changes the user's own password. The server keeps this session and ends the others.</summary>
        /// <param name="currentPassword">The current password.</param>
        /// <param name="newPassword">The new password.</param>
        internal Task ChangePasswordAsync(string currentPassword, string newPassword)
            => (_client ?? ClientInfo.ApiClient).System.ChangePasswordAsync(currentPassword, newPassword);

        /// <summary>Gets the menu rows.</summary>
        public ObservableCollection<NavItem> NavItems { get; } = [];

        /// <summary>
        /// Gets a task that completes once <see cref="NavItems"/> holds the menu. A failed fetch does not fault it; the
        /// failure shows as a menu row instead.
        /// </summary>
        public Task MenuLoaded { get; }

        private async Task FillNavItemsAsync(Func<Task<IReadOnlyList<NavItem>>> loadMenu)
        {
            IReadOnlyList<NavItem> items;
            try
            {
                items = await loadMenu().ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                // Boundary: a failed menu load must not end as an unobserved task exception; an empty menu would hide it.
                NavItems.Add(NavItem.Header(ShellLocalizer.Current.Format("Forms_MenuLoadFailed", ex.Message)));
                return;
            }

            foreach (var item in items)
                NavItems.Add(item);
        }

        private static async Task<IReadOnlyList<NavItem>> LoadMenuAsync()
        {
            var lang = CultureInfo.CurrentUICulture.Name;
            var settings = await ClientInfo.DefineAccess.GetMenuSettingsAsync().ConfigureAwait(true);
            MenuLocalizer? localizer = ClientInfo.DefinitionLoader is { } loader
                ? await loader.GetMenuLocalizerAsync(lang).ConfigureAwait(true)
                : null;
            return NavMenuBuilder.WithGroupAccounts(NavMenuBuilder.Build(settings, localizer, lang),
                GroupAccountRules.IsOffered(SysInfo.IsGroupDeployment, UIServices.Get<IUserContext>()));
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
                // LogoutAsync signs the client out only when the server answers. A server that was restarted no longer
                // knows the token and answers with an error, and the viewer still expects to be signed out.
                client.SignOut();
                ClientInfo.ClearCompanyContext();
            }
        }

        [RelayCommand]
        private void TogglePane() => IsPaneOpen = !IsPaneOpen;

        // The event comes on the thread of the refused call.
        private void OnSessionRejected(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() => _ = SignOutAsync());

        [RelayCommand]
        private async Task SignOutAsync()
        {
            // Two refused calls, or the sign-out of a session that has ended, would otherwise leave twice.
            if (_hasLeft) { return; }
            _hasLeft = true;
            if (_client is not null) { _client.SessionRejected -= OnSessionRejected; }
            try
            {
                await _signOut().ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                // Boundary: the local session is discarded either way, so a server that did not answer is no reason to
                // keep the forms on screen. Rethrowing from a command would end as an unobserved task exception.
                Trace.TraceWarning("Sign-out did not reach the server: {0}", ex.Message);
            }

            _onSignedOut();
        }
    }
}
