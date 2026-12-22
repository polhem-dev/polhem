using System.Diagnostics;
using Microsoft.AspNetCore.Components;
using Polhem.Api.Client;
using Polhem.Web.Blazor.Identity;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the shell's layout, which a UI package draws: the sign-in screen until the user has entered a
    /// company, then a top bar, the server's menu and the routed page.
    /// </summary>
    /// <remarks>
    /// On the operator page (<see cref="PolhemShellOperatorHome.Route"/>) it draws the deployment operator's sign-in
    /// instead, then a top bar with the operator and the routed page, with no company and no menu. The regular sign-in
    /// screen has no link to it.
    /// <para>
    /// The menu button collapses the menu on a wide screen and slides it over the page on a narrow one; picking a form
    /// closes the narrow overlay.
    /// </para>
    /// </remarks>
    public abstract class ShellLayoutBase : LayoutComponentBase, IDisposable
    {
        private static readonly TimeSpan s_signOutTimeout = TimeSpan.FromSeconds(5);

        private bool _isSigningOut;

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

        /// <summary>Follows a change of width and clears the toggle, so the menu starts in its default state.</summary>
        /// <param name="compact">Whether the screen is now narrow.</param>
        internal void OnCompactChanged(bool compact)
        {
            IsNarrow = compact;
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
        // cleared here, on the dispatcher, because a render reads it.
        private void OnSessionRejected(object? sender, EventArgs e) => _ = InvokeAsync(() =>
        {
            var signInUri = SignInUri;
            UserContext.SignOut();
            IsMenuToggled = false;
            Navigation.NavigateTo(signInUri);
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

        /// <summary>Signs out and returns to the sign-in screen.</summary>
        /// <remarks>The client and the context are the circuit's, so signing out is local to this browser tab.</remarks>
        internal void SignOut()
        {
            var signInUri = SignInUri;
            UserContext.SignOut();
            IsMenuToggled = false;
            Navigation.NavigateTo(signInUri);
        }

        /// <summary>
        /// Ends the deployment operator's session on the server, then signs out here. The session holds the deployment's
        /// privileges, so signing out does not leave it to expire.
        /// </summary>
        internal async Task SignOutOperatorAsync()
        {
            if (_isSigningOut || IsOperatorHeld) { return; }
            _isSigningOut = true;
            // A server that does not answer must not keep the console on the screen.
            using var timeout = new CancellationTokenSource(s_signOutTimeout);
            try
            {
                await Client.System.LogoutAsync(timeout.Token).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                // Boundary: an escaped exception ends the circuit, and the operator is signed out here either way.
                Trace.TraceWarning("Operator sign-out did not reach the server: {0}", ex.Message);
            }
            finally
            {
                _isSigningOut = false;
            }
            SignOut();
        }
    }
}
