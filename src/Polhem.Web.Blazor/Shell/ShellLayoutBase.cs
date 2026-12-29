using System.Diagnostics;
using Microsoft.AspNetCore.Components;
using Polhem.Api.Client;
using Polhem.Definition.Language;
using Polhem.Web.Blazor.Components;
using Polhem.Web.Blazor.Identity;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the shell's layout, which a UI package draws: the sign-in screen until the user has signed in to
    /// a company, then a top bar, the server's menu and the routed page.
    /// </summary>
    /// <remarks>
    /// On the operator page (<see cref="PolhemShellOperatorHome.Route"/>) it draws the deployment operator's sign-in
    /// instead, then a top bar with the operator and the routed page, with no company and no menu. The regular sign-in
    /// screen has no link to it.
    /// <para>
    /// The menu button collapses the menu on a wide screen and slides it over the page on a narrow one; picking a form
    /// closes the narrow overlay.
    /// </para>
    /// <para>
    /// The user changes their own password from the menu under their name; on a narrow screen, which has no room for the
    /// name, the command is at the bottom of the menu. The operator's shell has its own page for that.
    /// </para>
    /// </remarks>
    public abstract class ShellLayoutBase : LayoutComponentBase, IDisposable
    {
        /// <summary>Gets or sets how long signing out waits for the server. Tests shorten it.</summary>
        internal TimeSpan SignOutTimeout { get; set; } = TimeSpan.FromSeconds(5);

        /// <summary>Gets whether signing out waits for the server; the button is disabled meanwhile.</summary>
        internal bool IsSigningOut { get; private set; }

        /// <summary>Gets the user context the layout follows.</summary>
        [Inject]
        internal BlazorUserContext UserContext { get; private set; } = default!;

        /// <summary>Gets the shell's options.</summary>
        [Inject]
        internal PolhemShellOptions Options { get; private set; } = default!;

        [Inject]
        private NavigationManager Navigation { get; set; } = default!;

        [Inject]
        private PolhemApiClient Client { get; set; } = default!;

        [Inject]
        private IServiceProvider? Services { get; set; }

        /// <summary>
        /// Gets whether the menu is toggled. One switch for both widths: a wide screen shows the menu until it is
        /// toggled, a narrow one hides it until it is toggled. Picking a form clears it, which closes the narrow overlay
        /// and changes nothing on a wide screen, where a collapsed menu has nothing to pick.
        /// </summary>
        internal bool IsMenuToggled { get; private set; }

        /// <summary>
        /// Gets whether the screen is narrow, as the compact viewport observer last reported. The threshold is the form
        /// page's, so the menu and the page switch together.
        /// </summary>
        internal bool IsNarrow { get; private set; }

        /// <summary>
        /// Gets whether the menu is shown: on a wide screen unless it is toggled, on a narrow one only while it is toggled.
        /// </summary>
        internal bool IsDrawerOpen => IsNarrow ? IsMenuToggled : !IsMenuToggled;

        /// <summary>Gets whether the routed page is the operator page.</summary>
        internal bool IsOperatorRoute => IsOperatorPath(Navigation.ToBaseRelativePath(Navigation.Uri));

        /// <summary>Gets the top bar's caption of the signed-in operator.</summary>
        internal string OperatorCaption => PolhemShellText.Format(PolhemShellText.OperatorUser, UserContext.User?.UserName);

        /// <summary>Gets whether the operator console is changing something on the server, so signing out waits.</summary>
        internal bool IsOperatorHeld { get; private set; }

        /// <summary>Keeps the operator signed in, or lets the operator sign out again.</summary>
        /// <param name="held">Whether the console is changing something on the server.</param>
        internal void HoldOperator(bool held)
        {
            IsOperatorHeld = held;
            StateHasChanged();
        }

        /// <summary>Returns whether a base-relative path, query and fragment included, is the operator page.</summary>
        /// <param name="relativePath">The path relative to the application's base address.</param>
        /// <returns><see langword="true"/> for the operator page.</returns>
        internal static bool IsOperatorPath(string relativePath)
        {
            var end = relativePath.IndexOfAny(['?', '#']);
            var path = (end < 0 ? relativePath : relativePath[..end]).TrimEnd('/');
            return string.Equals(path, PolhemShellOperatorHome.Route.TrimStart('/'), StringComparison.OrdinalIgnoreCase);
        }

        // Signing out, or a session the server ended, returns to the sign-in screen of the page the user was on.
        private string SignInUri => IsOperatorRoute ? PolhemShellOperatorHome.Route.TrimStart('/') : string.Empty;

        /// <summary>Gets the top bar's caption of the signed-in user and the company.</summary>
        internal string UserCaption => $"{UserContext.User?.UserName} · {UserContext.Company?.CompanyName}";

        /// <summary>
        /// Gets or sets whether the menu under the user's name is open, for a UI package whose menu does not keep it itself.
        /// </summary>
        internal bool IsUserMenuOpen { get; set; }

        /// <summary>Gets whether the dialog that changes the user's own password is open.</summary>
        internal bool IsChangingPassword { get; private set; }

        /// <summary>Gets the localized text of <paramref name="key"/>.</summary>
        /// <param name="key">A <see cref="PolhemUIText"/> key.</param>
        internal string Text(string key) => PolhemUIText.Get(PolhemBlazorText.GetLocalizer(Services), key);

        /// <summary>Opens the dialog that changes the user's own password.</summary>
        internal void OpenChangePassword()
        {
            IsChangingPassword = true;
            // The menu lies over the page on a narrow screen, and the command is in it there.
            if (IsNarrow) { CloseMenu(); }
        }

        /// <summary>Closes the dialog.</summary>
        internal void CloseChangePassword() => IsChangingPassword = false;

        /// <summary>Changes the user's own password. The server keeps this session and ends the others.</summary>
        /// <param name="currentPassword">The current password.</param>
        /// <param name="newPassword">The new password.</param>
        internal Task ChangePasswordAsync(string currentPassword, string newPassword)
            => Client.System.ChangePasswordAsync(currentPassword, newPassword);

        /// <summary>Follows a change of width and clears the toggle, so the menu starts in its default state.</summary>
        /// <param name="compact">Whether the screen is now narrow.</param>
        internal void OnCompactChanged(bool compact)
        {
            IsNarrow = compact;
            IsUserMenuOpen = false;
            CloseMenu();
        }

        /// <summary>Follows a menu that opened or closed itself, such as a drawer closed by a click outside it.</summary>
        /// <param name="open">Whether the menu is now shown.</param>
        internal void OnDrawerOpenChanged(bool open)
        {
            if (open != IsDrawerOpen) ToggleMenu();
        }

        /// <summary>Toggles the menu.</summary>
        internal void ToggleMenu() => IsMenuToggled = !IsMenuToggled;

        /// <summary>Clears the toggle.</summary>
        internal void CloseMenu() => IsMenuToggled = false;

        /// <inheritdoc/>
        protected override void OnInitialized()
        {
            base.OnInitialized();
            UserContext.SessionRejected += OnSessionRejected;
        }

        // The server ended the session, so the layout signs out and goes back to its sign-in screen. The context is
        // cleared here, on the dispatcher, because a render reads it. A sign-out in progress returns there by itself; doing
        // it here as well would let that one end a sign-in made in between.
        private void OnSessionRejected(object? sender, EventArgs e) => _ = InvokeAsync(() =>
        {
            if (IsSigningOut) { return; }
            ReturnToSignIn();
            StateHasChanged();
        });

        /// <inheritdoc/>
        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Stops following the user context. A derived layout that holds resources of its own overrides it and calls
        /// the base.
        /// </summary>
        /// <param name="disposing"><c>true</c> when called from <see cref="Dispose()"/>.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposing) UserContext.SessionRejected -= OnSessionRejected;
        }

        /// <summary>
        /// Ends the session on the server, then signs out here and returns to the sign-in screen, for a company account and
        /// for a deployment operator.
        /// </summary>
        /// <remarks>
        /// The client and the context are the circuit's, so another browser tab, which has a session of its own, stays
        /// signed in. The user is signed out here even when the server does not answer; the session then ends at its expiry.
        /// </remarks>
        internal async Task SignOutAsync()
        {
            if (IsSigningOut || (UserContext.IsOperator && IsOperatorHeld)) { return; }
            var credentials = Client.Session.Credentials;
            if (credentials.AccessToken == Guid.Empty)
            {
                // There is no session to end. Over a slow link the second click of a double click arrives here after the
                // first sign-out completed, and then the user is cleared as well.
                if (UserContext.User is not null) { ReturnToSignIn(); }
                return;
            }
            IsSigningOut = true;
            using var timeout = new CancellationTokenSource(SignOutTimeout);
            try
            {
                // NOTE: an in-process call runs on the caller's thread and does not see a cancellation while it runs, so it
                // gets a thread of its own and the wait is what ends. A server that does not answer must not keep the
                // user on the screen.
                var logout = Task.Run(() => Client.System.LogoutAsync(timeout.Token), timeout.Token);
                TraceFailure(logout);
                await logout.WaitAsync(timeout.Token).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                // Boundary: an escaped exception ends the circuit, and the user is signed out here either way.
                Trace.TraceWarning("Sign-out was not confirmed by the server: {0}", ex.Message);
            }
            finally
            {
                IsSigningOut = false;
            }
            // The page stays usable during the wait, so the user may have signed in again, as an operator for example.
            // Clearing that sign-in would leave its session alive on the server.
            var current = Client.Session.Credentials;
            if (ReferenceEquals(current, credentials) || current.AccessToken == Guid.Empty) { ReturnToSignIn(); }
        }

        // The wait may end before the call does; its failure is then seen only here.
        private static void TraceFailure(Task logout) => _ = logout.ContinueWith(
            task => Trace.TraceWarning("Sign-out failed: {0}", task.Exception!.GetBaseException().Message),
            CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

        private void ReturnToSignIn()
        {
            var signInUri = SignInUri;
            UserContext.SignOut();
            IsMenuToggled = false;
            IsUserMenuOpen = false;
            IsChangingPassword = false;
            Navigation.NavigateTo(signInUri);
        }
    }
}
