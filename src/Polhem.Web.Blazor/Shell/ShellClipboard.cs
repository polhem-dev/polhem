using Microsoft.JSInterop;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>Copies a text to the browser's clipboard.</summary>
    internal static class ShellClipboard
    {
        /// <summary>Copies a text.</summary>
        /// <param name="js">The circuit's script runtime.</param>
        /// <param name="text">The text.</param>
        /// <returns><see langword="false"/> when the browser refused.</returns>
        public static async Task<bool> TryCopyAsync(IJSRuntime js, string? text)
        {
            try
            {
                await js.InvokeVoidAsync("navigator.clipboard.writeText", text).ConfigureAwait(true);
                return true;
            }
            catch (Exception ex) when (ex is JSException or TaskCanceledException)
            {
                // A browser has no clipboard on a page served over plain HTTP, and the user can refuse access to it.
                return false;
            }
        }
    }
}
