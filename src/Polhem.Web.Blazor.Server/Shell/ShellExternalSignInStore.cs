using System.Security.Cryptography;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace Polhem.Web.Blazor.Server.Shell
{
    /// <summary>
    /// Keeps an external sign-in in the browser tab's <c>sessionStorage</c>, encrypted with the site's data protection keys.
    /// </summary>
    /// <remarks>
    /// The circuit ends when the browser leaves for the provider, and the one it comes back to may be on another server. The
    /// servers of one site therefore share their data protection keys, as the antiforgery tokens of a Blazor site need too.
    /// </remarks>
    internal sealed class ShellExternalSignInStore(ProtectedSessionStorage storage) : IShellExternalSignInStore
    {
        private const string Key = "polhem.external-sign-in";

        public Task SaveAsync(ShellExternalSignIn signIn) => storage.SetAsync(Key, signIn).AsTask();

        public async Task<ShellExternalSignIn?> TakeAsync()
        {
            ShellExternalSignIn? signIn = null;
            try
            {
                var result = await storage.GetAsync<ShellExternalSignIn>(Key).ConfigureAwait(false);
                if (result.Success) { signIn = result.Value; }
            }
            catch (CryptographicException)
            {
                // The keys changed while the browser was away. The sign-in starts over, as if this tab had started none.
                signIn = null;
            }
            await storage.DeleteAsync(Key).ConfigureAwait(false);
            return signIn;
        }
    }
}
