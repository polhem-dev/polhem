using Microsoft.AspNetCore.Components;
using Polhem.Api.Client;
using Polhem.Web.Blazor.Identity;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// What the pages and dialogs of the operator console share: one call at a time, whose failure is shown on the page.
    /// </summary>
    public abstract class ShellOperatorPageBase : ComponentBase, IDisposable
    {
        private readonly CancellationTokenSource _disposal = new();

        /// <summary>Gets the client of the circuit, signed in as the operator.</summary>
        [Inject]
        internal PolhemApiClient Client { get; private set; } = default!;

        [Inject]
        private BlazorUserContext UserContext { get; set; } = default!;

        [CascadingParameter]
        private protected ShellOperatorConsoleBase? Console { get; private set; }

        /// <summary>Gets whether a call is running.</summary>
        internal bool IsBusy { get; private set; }

        /// <summary>Gets the message of the last call or check that failed.</summary>
        internal string? Error { get; private protected set; }

        /// <summary>Gets the operator's time zone; empty means UTC.</summary>
        internal string TimeZone => UserContext.User?.TimeZone ?? string.Empty;

        /// <summary>
        /// Runs a call to the server and records its failure in <see cref="Error"/>. A call while another runs does
        /// nothing.
        /// </summary>
        /// <param name="action">The call, given a token that is cancelled when the page leaves.</param>
        /// <returns><see langword="true"/> when the call succeeded.</returns>
        internal async Task<bool> RunAsync(Func<CancellationToken, Task> action)
        {
            if (IsBusy) { return false; }
            IsBusy = true;
            Error = null;
            try
            {
                await action(_disposal.Token).ConfigureAwait(true);
                return true;
            }
            catch (OperationCanceledException) when (_disposal.IsCancellationRequested)
            {
                // The page has left the screen, so nobody waits for the answer.
                return false;
            }
            catch (Exception ex)
            {
                // Boundary: an escaped exception ends the circuit; the failure is shown on the page instead. A session
                // the server ended also returns the layout to its sign-in screen.
                Error = ex.Message;
                return false;
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>
        /// Runs a call that changes something, as <see cref="RunAsync"/> does. The console keeps the page until the call
        /// has ended, and leaving anyway does not cancel it: nobody could tell whether the server made the change.
        /// </summary>
        /// <param name="action">The call.</param>
        /// <returns><see langword="true"/> when the call succeeded.</returns>
        internal async Task<bool> RunChangeAsync(Func<Task> action)
        {
            if (IsBusy) { return false; }
            Console?.HoldPage(true);
            try
            {
                return await RunAsync(_ => action()).ConfigureAwait(true);
            }
            finally
            {
                Console?.HoldPage(false);
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        /// <summary>Cancels a running call. A derived component that holds resources overrides it and calls the base.</summary>
        /// <param name="disposing"><c>true</c> when called from <see cref="Dispose()"/>.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (!disposing) { return; }
            // Disposal of the source waits for nothing: a running call only observes the token it was given.
            _disposal.Cancel();
            _disposal.Dispose();
        }
    }
}
