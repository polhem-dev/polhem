using Microsoft.AspNetCore.Components;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the list of external identities linked to the signed-in operator's account, which a UI package draws.
    /// </summary>
    /// <remarks>
    /// An identity is added at the sign-in page, where the provider proves who the person is. Unlinking takes the current
    /// password, so an open console is not enough to change how the account signs in.
    /// </remarks>
    public abstract class ShellOperatorIdentitiesBase : ShellOperatorPageBase
    {
        /// <summary>Gets or sets whether the list is drawn as cards.</summary>
        [Parameter]
        public bool IsNarrow { get; set; }

        /// <summary>Gets the identities.</summary>
        internal IReadOnlyList<ShellOperatorIdentityRow> Rows { get; private set; } = [];

        /// <summary>Gets whether the sign-in page offers a provider, so another identity can be added there.</summary>
        internal bool CanAdd { get; private set; }

        /// <summary>Gets the identity being unlinked.</summary>
        internal ShellOperatorIdentityRow? Unlinking { get; private set; }

        /// <inheritdoc/>
        protected override Task OnInitializedAsync() => RunAsync(LoadAsync);

        /// <summary>Opens the dialog that unlinks an identity.</summary>
        /// <param name="row">The identity.</param>
        internal void OpenUnlink(ShellOperatorIdentityRow row) => Unlinking = row;

        /// <summary>Closes the dialog and reads the identities again.</summary>
        internal async Task CloseDialogAsync()
        {
            Unlinking = null;
            await RunAsync(LoadAsync).ConfigureAwait(true);
        }

        private async Task LoadAsync(CancellationToken cancellationToken)
        {
            var response = await Client.System.ListOperatorIdentitiesAsync(cancellationToken).ConfigureAwait(true);
            Rows = [.. (response.Identities ?? []).Select(identity => new ShellOperatorIdentityRow(identity, TimeZone))];
            CanAdd = (await Client.System.ListSignInProvidersAsync(cancellationToken).ConfigureAwait(true)).Providers is { Count: > 0 };
        }
    }
}
