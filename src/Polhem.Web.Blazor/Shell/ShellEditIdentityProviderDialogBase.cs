using Microsoft.AspNetCore.Components;
using Polhem.Api.Core.Messages.System;
using Polhem.Definition.Identity;
using Polhem.UI.Core.Operators;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the dialog that adds or changes an identity provider, which a UI package draws. The fields follow the
    /// kind: Microsoft Entra asks for the directory, Google for no address, any other provider for its address.
    /// </summary>
    /// <remarks>
    /// The stored client secret never comes back from the server, so its input starts empty. Staying empty keeps it,
    /// except with another address, which takes the secret again. The
    /// other rules are the server's; its message is shown.
    /// </remarks>
    public abstract class ShellEditIdentityProviderDialogBase : ShellOperatorPageBase
    {
        private (IdentityProviderKind Kind, string Issuer)? _tested;
        private string _testMessage = string.Empty;

        /// <summary>Gets or sets the provider to change, or <c>null</c> to add one.</summary>
        [Parameter]
        public ShellIdentityProviderRow? Row { get; set; }

        /// <summary>Gets or sets the callback raised when the dialog closes, whether or not it saved.</summary>
        [Parameter]
        public EventCallback OnClosed { get; set; }

        /// <summary>Gets whether a provider is added.</summary>
        internal bool IsNew => Row is null;

        /// <summary>Gets the title.</summary>
        internal string Title => PolhemShellText.Get(IsNew ? PolhemShellText.OperatorProviderAdd : PolhemShellText.OperatorProviderEditTitle);

        /// <summary>Gets or sets the kind of provider.</summary>
        internal IdentityProviderKind Kind { get; set; } = OperatorIdentityProviderRules.Kinds[0];

        /// <summary>Gets or sets the id.</summary>
        internal string? ProviderId { get; set; }

        /// <summary>Gets or sets the name.</summary>
        internal string? ProviderName { get; set; }

        /// <summary>Gets or sets the directory id of Microsoft Entra.</summary>
        internal string? DirectoryId { get; set; }

        /// <summary>Gets or sets the address of a provider that is neither Microsoft Entra nor Google.</summary>
        internal string? Address { get; set; }

        /// <summary>Gets or sets the client id.</summary>
        internal string? ClientId { get; set; }

        /// <summary>Gets or sets a new client secret.</summary>
        internal string? ClientSecret { get; set; }

        /// <summary>Gets the caption of the client id, as the provider's own administration calls it.</summary>
        internal string ClientIdLabel => PolhemShellText.Get(Kind == IdentityProviderKind.MicrosoftEntra
            ? PolhemShellText.OperatorProviderApplicationId
            : PolhemShellText.OperatorProviderClientId);

        /// <summary>Gets the note in the empty secret box when one is stored.</summary>
        internal string? SecretHint
            => Row is { Provider.HasClientSecret: true } && !NeedsSecret ? PolhemShellText.Get(PolhemShellText.OperatorProviderSecretKept) : null;

        /// <summary>Gets how many linked identities the change may strand, while the operator is asked about it.</summary>
        internal int AffectedIdentities { get; private set; }

        /// <summary>Gets the question about those identities.</summary>
        internal string ImpactMessage => !NeedsSecret
            ? PolhemShellText.Format(PolhemShellText.OperatorProviderImpactClient, AffectedIdentities)
            : AffectedIdentities == 1
            ? PolhemShellText.Get(PolhemShellText.OperatorProviderImpactOne)
            : PolhemShellText.Format(PolhemShellText.OperatorProviderImpact, AffectedIdentities);

        /// <summary>
        /// Gets what the test of the address came to: <c>null</c> without a test, or after the address has changed since.
        /// </summary>
        internal (bool Succeeded, string Message)? TestResult
            => _tested != (Kind, Issuer) ? null
                : _testMessage.Length == 0 ? (true, PolhemShellText.Get(PolhemShellText.OperatorProviderReached))
                : (false, PolhemShellText.Format(PolhemShellText.OperatorProviderTestFailed, _testMessage));

        /// <summary>Gets whether the values can be sent.</summary>
        internal bool CanSave => CanTest && !string.IsNullOrWhiteSpace(ProviderId) && !string.IsNullOrWhiteSpace(ProviderName)
            && !string.IsNullOrWhiteSpace(ClientId) && (!NeedsSecret || !string.IsNullOrWhiteSpace(ClientSecret));

        /// <summary>Gets whether there is an address to test.</summary>
        internal bool CanTest => !IsBusy && Issuer.Length > 0;

        // The server sends a stored secret only to the address it was entered for.
        private bool NeedsSecret => !string.Equals(Issuer, Row?.Provider.Issuer, StringComparison.Ordinal);

        private string Issuer => OperatorIdentityProviderRules.BuildIssuer(Kind,
            Kind == IdentityProviderKind.MicrosoftEntra ? DirectoryId : Address, Row?.Provider.Issuer);

        /// <inheritdoc/>
        protected override void OnInitialized()
        {
            if (Row?.Provider is not { } provider) { return; }
            Kind = provider.Kind;
            ProviderId = provider.ProviderId;
            ProviderName = provider.ProviderName;
            ClientId = provider.ClientId;
            if (provider.Kind == IdentityProviderKind.MicrosoftEntra)
                DirectoryId = OperatorIdentityProviderRules.ReadDirectoryId(provider.Issuer);
            else if (provider.Kind == IdentityProviderKind.OpenIdConnect)
                Address = provider.Issuer;
        }

        /// <summary>Has the server read the provider's discovery document.</summary>
        internal async Task TestAsync()
        {
            if (!CanTest) { return; }
            _tested = null;
            var tested = (Kind, Issuer);
            await RunAsync(async cancellationToken =>
            {
                var response = await Client.System.TestIdentityProviderAsync(tested.Kind, tested.Issuer, cancellationToken).ConfigureAwait(true);
                _testMessage = response.Succeeded ? string.Empty : response.ErrorMessage;
                _tested = tested;
            }).ConfigureAwait(true);
        }

        /// <summary>Saves the provider and closes the dialog, or asks first when linked identities may stop working.</summary>
        internal Task SaveAsync() => SaveAsync(confirmed: false);

        /// <summary>Saves the provider although linked identities may stop working.</summary>
        internal Task ConfirmImpactAsync()
        {
            AffectedIdentities = 0;
            return SaveAsync(confirmed: true);
        }

        /// <summary>Returns to the dialog without saving.</summary>
        internal void CancelImpact() => AffectedIdentities = 0;

        /// <summary>Closes the dialog without saving.</summary>
        internal Task CancelAsync() => IsBusy ? Task.CompletedTask : OnClosed.InvokeAsync();

        private async Task SaveAsync(bool confirmed)
        {
            if (!CanSave || AffectedIdentities > 0) { return; }
            SaveIdentityProviderResponse? response = null;
            var request = new SaveIdentityProviderRequest
            {
                ProviderId = ProviderId!.Trim(),
                IsNew = IsNew,
                ProviderName = ProviderName!.Trim(),
                Kind = Kind,
                Issuer = Issuer,
                ClientId = ClientId!.Trim(),
                ClientSecret = ClientSecret?.Trim() ?? string.Empty,
                ClientAuthentication = Row?.Provider.ClientAuthentication ?? IdentityProviderClientAuthentication.Automatic,
                Enabled = true,
                ConfirmIdentityImpact = confirmed,
                PreviousIssuer = Row?.Provider.Issuer ?? string.Empty,
                PreviousClientId = Row?.Provider.ClientId ?? string.Empty,
            };
            await RunChangeAsync(async () => response = await Client.System.SaveIdentityProviderAsync(request).ConfigureAwait(true))
                .ConfigureAwait(true);
            if (response is null) { return; }
            if (response.Saved)
            {
                ClientSecret = null;
                await OnClosed.InvokeAsync().ConfigureAwait(true);
                return;
            }
            AffectedIdentities = response.AffectedIdentityCount;
        }
    }
}
