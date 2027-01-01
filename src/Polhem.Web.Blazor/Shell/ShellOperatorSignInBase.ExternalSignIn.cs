using System.Diagnostics;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Api.Client;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.UI.Core.Operators;
using Polhem.Web.Blazor.Components;
using Polhem.Web.Blazor.Identity;

namespace Polhem.Web.Blazor.Shell
{
    // The external sign-in: the buttons, the way back from the provider, and the step that links a new identity.
    public abstract partial class ShellOperatorSignInBase
    {
        private readonly CancellationTokenSource _disposal = new();
        private CancellationToken _left;
        private string _startUrl = string.Empty;
        private string _linkTicket = string.Empty;
        private ShellExternalSignIn? _signIn;

        [Inject]
        private PolhemApiClient Client { get; set; } = default!;

        [Inject]
        private BlazorUserContext UserContext { get; set; } = default!;

        [Inject]
        private NavigationManager Navigation { get; set; } = default!;

        private IShellExternalSignInStore? Store => Services.GetService<IShellExternalSignInStore>();

        /// <summary>Gets the identity providers to offer, empty when there is no external sign-in.</summary>
        internal IReadOnlyList<SignInProvider> Providers { get; private set; } = [];

        /// <summary>Gets whether the browser has just come back from a provider and the sign-in is being completed.</summary>
        internal bool IsCompleting { get; private set; }

        /// <summary>Gets whether a button was clicked or the account is being linked, so nothing else can be started.</summary>
        internal bool IsExternalBusy { get; private set; }

        /// <summary>Gets why the last step of an external sign-in failed.</summary>
        internal string? ExternalError { get; private set; }

        /// <summary>Gets whether the screen asks for the operator account to link a new identity to.</summary>
        internal bool IsLinking => _linkTicket.Length > 0;

        /// <summary>Gets the line that says which identity the provider verified.</summary>
        internal string VerifiedText { get; private set; } = string.Empty;

        /// <summary>Gets or sets the operator id to link the identity to.</summary>
        internal string LinkOperatorId { get; set; } = string.Empty;

        /// <summary>Gets or sets the password of that operator.</summary>
        internal string LinkPassword { get; set; } = string.Empty;

        /// <summary>Gets the caption of the password input.</summary>
        internal string LinkPasswordLabel => PolhemUIText.Get(PolhemBlazorText.GetLocalizer(Services), PolhemUIText.Password);

        /// <summary>Returns the caption of a provider's button.</summary>
        /// <param name="provider">The provider.</param>
        internal static string ButtonText(SignInProvider provider)
            => PolhemShellText.Format(PolhemShellText.OperatorSignInWith, provider.ProviderName);

        /// <inheritdoc/>
        protected override void OnInitialized()
        {
            _left = _disposal.Token;
            IsCompleting = IsSupported && Store is not null && OperatorExternalSignInRules.TryReadReturn(Navigation.Uri, out _);
        }

        /// <inheritdoc/>
        /// <remarks>
        /// The work starts after the first render because the browser's storage cannot be read while the page is prerendered,
        /// and a one-time code must not be used by a render that is thrown away.
        /// </remarks>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (!firstRender || !IsSupported || Store is not { } store) { return; }
            try
            {
                if (IsCompleting && await CompleteAsync(store).ConfigureAwait(true)) { return; }
                // Shows the refusal without waiting for the providers.
                StateHasChanged();
                if (!IsLinking) { await LoadProvidersAsync().ConfigureAwait(true); }
            }
            catch (OperationCanceledException) when (_left.IsCancellationRequested)
            {
                // The screen is gone, so there is nothing to show.
                return;
            }
            StateHasChanged();
        }

        /// <summary>Sends the browser to a provider.</summary>
        /// <param name="provider">The provider.</param>
        internal async Task StartAsync(SignInProvider provider)
        {
            if (IsExternalBusy || Store is not { } store) { return; }
            // It stays busy until the browser has left: a second click would replace the verifier of the first.
            IsExternalBusy = true;
            ExternalError = null;
            try
            {
                string verifier = OperatorExternalSignInRules.CreateVerifier();
                await store.SaveAsync(new ShellExternalSignIn(provider.ProviderId, provider.ProviderName, verifier)).ConfigureAwait(true);
                string returnUrl = Navigation.ToAbsoluteUri(ReturnPath).AbsoluteUri;
                Navigation.NavigateTo(
                    OperatorExternalSignInRules.BuildStartAddress(_startUrl, provider.ProviderId, returnUrl, verifier), forceLoad: true);
            }
            catch (Exception ex)
            {
                // Boundary: an escaped exception ends the circuit, and the operator can still sign in with the password.
                ExternalError = ex.Message;
                IsExternalBusy = false;
            }
        }

        /// <summary>Links the verified identity to the operator account that was entered, and signs in.</summary>
        internal async Task LinkAsync()
        {
            if (IsExternalBusy || _signIn is not { } signIn) { return; }
            IsExternalBusy = true;
            ExternalError = null;
            try
            {
                var response = await Client.System.LinkOperatorIdentityAsync(_linkTicket, signIn.Verifier,
                    LinkOperatorId?.Trim() ?? string.Empty, LinkPassword ?? string.Empty).ConfigureAwait(true);
                LinkPassword = string.Empty;
                UserContext.ApplyOperator(response.OperatorId, response.OperatorName, response.TimeZone, response.Culture);
                await OnSignedIn.InvokeAsync().ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                // Boundary: as on the login panel, the refusal is shown instead of ending the circuit.
                ExternalError = ex.Message;
            }
            finally
            {
                IsExternalBusy = false;
            }
        }

        /// <summary>Leaves the identity unlinked and returns to the sign-in screen.</summary>
        internal async Task CancelLinkAsync()
        {
            if (IsExternalBusy) { return; }
            _linkTicket = string.Empty;
            _signIn = null;
            LinkOperatorId = string.Empty;
            LinkPassword = string.Empty;
            ExternalError = null;
            try
            {
                await LoadProvidersAsync().ConfigureAwait(true);
            }
            catch (OperationCanceledException) when (_left.IsCancellationRequested)
            {
                // The screen is gone, so there is nothing to show.
            }
        }

        private static string ReturnPath => PolhemShellOperatorHome.Route.TrimStart('/');

        // Returns whether the operator is signed in. A refusal does not say why: the server's sign-in log does.
        private async Task<bool> CompleteAsync(IShellExternalSignInStore store)
        {
            OperatorExternalSignInRules.TryReadReturn(Navigation.Uri, out string? code);
            try
            {
                // The code leaves the address first, so a reload or a bookmark does not send it again.
                Navigation.NavigateTo(ReturnPath, replace: true);
                var signIn = await store.TakeAsync().ConfigureAwait(true);
                if (signIn is null || code is null)
                {
                    ExternalError = PolhemShellText.Get(PolhemShellText.OperatorExternalRefused);
                    return false;
                }

                var response = await Client.System.OperatorExternalLoginAsync(signIn.ProviderId, code, signIn.Verifier, _left)
                    .ConfigureAwait(true);
                if (response.AccessToken != Guid.Empty)
                {
                    UserContext.ApplyOperator(response.OperatorId, response.OperatorName, response.TimeZone, response.Culture);
                    await OnSignedIn.InvokeAsync().ConfigureAwait(true);
                    return true;
                }
                if (string.IsNullOrEmpty(response.LinkTicket))
                {
                    ExternalError = PolhemShellText.Get(PolhemShellText.OperatorExternalRefused);
                    return false;
                }
                _signIn = signIn;
                _linkTicket = response.LinkTicket;
                VerifiedText = PolhemShellText.Format(PolhemShellText.OperatorLinkVerified, signIn.ProviderName, response.IdentityName);
                return false;
            }
            catch (OperationCanceledException) when (_left.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Boundary: the refusal is shown instead of ending the circuit, and the password sign-in stays usable.
                ExternalError = ex.Message;
                return false;
            }
            finally
            {
                IsCompleting = false;
            }
        }

        private async Task LoadProvidersAsync()
        {
            try
            {
                var response = await Client.System.ListSignInProvidersAsync(_left).ConfigureAwait(true);
                _startUrl = response.StartUrl ?? string.Empty;
                Providers = _startUrl.Length == 0 ? [] : response.Providers ?? [];
            }
            catch (OperationCanceledException) when (_left.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Boundary: an older server does not know the call, and the password sign-in works without the buttons.
                Trace.TraceWarning("The identity providers could not be read: {0}", ex.Message);
                Providers = [];
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        /// <summary>Cancels a running call. A derived screen that holds resources overrides it and calls the base.</summary>
        /// <param name="disposing"><c>true</c> when called from <see cref="Dispose()"/>.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (!disposing) { return; }
            _disposal.Cancel();
            _disposal.Dispose();
        }
    }
}
