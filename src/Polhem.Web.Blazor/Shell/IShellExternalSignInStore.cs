namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// Keeps an operator's external sign-in while the browser is at the provider, the part of it that depends on the host.
    /// </summary>
    /// <remarks>
    /// The redirect ends the page, and on Blazor Server the circuit with it. The sign-in is kept for the browser tab that
    /// started it, so a code that another browser or tab obtained cannot be used. A host that registers none offers no
    /// external sign-in.
    /// </remarks>
    internal interface IShellExternalSignInStore
    {
        /// <summary>Keeps a sign-in, in place of one kept before.</summary>
        /// <param name="signIn">The sign-in.</param>
        Task SaveAsync(ShellExternalSignIn signIn);

        /// <summary>Returns the sign-in and forgets it.</summary>
        /// <returns>The sign-in, or <c>null</c> when this tab started none.</returns>
        Task<ShellExternalSignIn?> TakeAsync();
    }
}
