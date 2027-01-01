using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the operator console's identity provider page, which a UI package draws: the address to register at a
    /// provider, the providers, a dialog that adds or changes one, and a command that enables or disables one.
    /// </summary>
    /// <remarks>
    /// Disabling does not ask first: nobody is signed out, every operator can still sign in with the password, and enabling
    /// the provider again restores what was linked.
    /// </remarks>
    public abstract class ShellIdentityProvidersBase : ShellOperatorPageBase
    {
        /// <summary>Gets or sets whether the list is drawn as cards.</summary>
        [Parameter]
        public bool IsNarrow { get; set; }

        [Inject]
        private IJSRuntime JS { get; set; } = default!;

        /// <summary>Gets the providers.</summary>
        internal IReadOnlyList<ShellIdentityProviderRow> Rows { get; private set; } = [];

        /// <summary>Gets whether the server has answered, so what it does not offer can be said.</summary>
        internal bool IsLoaded { get; private set; }

        /// <summary>Gets the address to register at a provider, empty when the server has no external sign-in.</summary>
        internal string CallbackUrl { get; private set; } = string.Empty;

        /// <summary>Gets whether the server can store a client secret. Without that no provider can be added.</summary>
        internal bool CanStoreSecret { get; private set; }

        /// <summary>Gets what the last copy came to.</summary>
        internal string? CopyResult { get; private set; }

        /// <summary>Gets whether the dialog that adds a provider is open.</summary>
        internal bool IsAdding { get; private set; }

        /// <summary>Gets the provider being changed.</summary>
        internal ShellIdentityProviderRow? Editing { get; private set; }

        /// <inheritdoc/>
        protected override Task OnInitializedAsync() => RunAsync(LoadAsync);

        /// <summary>Copies the address to register.</summary>
        internal async Task CopyAsync()
            => CopyResult = PolhemShellText.Get(await ShellClipboard.TryCopyAsync(JS, CallbackUrl).ConfigureAwait(true)
                ? PolhemShellText.OperatorKeyCopied
                : PolhemShellText.OperatorProviderCopyFailed);

        /// <summary>Opens the dialog for a new provider.</summary>
        internal void OpenAdd() => IsAdding = true;

        /// <summary>Opens the dialog for an existing provider, with the settings it has now.</summary>
        /// <param name="row">The provider.</param>
        internal async Task OpenEditAsync(ShellIdentityProviderRow row)
        {
            if (!await RunAsync(LoadAsync).ConfigureAwait(true)) { return; }
            Editing = Rows.FirstOrDefault(r => string.Equals(r.Provider.ProviderId, row.Provider.ProviderId, StringComparison.Ordinal));
        }

        /// <summary>Closes the dialog and reads the providers again.</summary>
        internal async Task CloseDialogAsync()
        {
            IsAdding = false;
            Editing = null;
            await RunAsync(LoadAsync).ConfigureAwait(true);
        }

        /// <summary>Enables a disabled provider, or disables an enabled one.</summary>
        /// <param name="row">The provider as the list shows it.</param>
        internal Task ToggleAsync(ShellIdentityProviderRow row) => RunChangeAsync(async () =>
        {
            await Client.System.SetIdentityProviderEnabledAsync(row.Provider.ProviderId, !row.Provider.Enabled).ConfigureAwait(true);
            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        });

        private async Task LoadAsync(CancellationToken cancellationToken)
        {
            var response = await Client.System.ListIdentityProvidersAsync(cancellationToken).ConfigureAwait(true);
            Rows = [.. (response.Providers ?? []).Select(provider => new ShellIdentityProviderRow(provider))];
            CallbackUrl = response.CallbackUrl ?? string.Empty;
            CanStoreSecret = response.CanStoreSecret;
            IsLoaded = true;
        }
    }
}
