using Polhem.Api.Contracts.System;
using Polhem.Definition.Identity;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API request for saving an external identity provider.
    /// </summary>
    public sealed class SaveIdentityProviderRequest : ApiRequest, ISaveIdentityProviderRequest
    {
        /// <summary>
        /// Gets or sets the provider's id.
        /// </summary>
        public string ProviderId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets whether the provider is added; otherwise the one with the id is changed.
        /// </summary>
        public bool IsNew { get; set; }

        /// <summary>
        /// Gets or sets the name the sign-in page shows.
        /// </summary>
        public string ProviderName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the kind of provider.
        /// </summary>
        public IdentityProviderKind Kind { get; set; }

        /// <summary>
        /// Gets or sets the provider address.
        /// </summary>
        public string Issuer { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the client id the provider gave the deployment.
        /// </summary>
        public string ClientId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the client secret; empty keeps the stored one.
        /// </summary>
        public string ClientSecret { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets how the client secret is sent to the provider.
        /// </summary>
        public IdentityProviderClientAuthentication ClientAuthentication { get; set; }

        /// <summary>
        /// Gets or sets whether a new provider can be used to sign in. Ignored for one that exists.
        /// </summary>
        public bool Enabled { get; set; }

        /// <summary>
        /// Gets or sets whether to save even though linked identities may stop working.
        /// </summary>
        public bool ConfirmIdentityImpact { get; set; }

        /// <summary>
        /// Gets or sets the provider address the change started from; empty checks nothing. The change is refused when somebody has
        /// saved another one since.
        /// </summary>
        public string PreviousIssuer { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the client id the change started from, checked like the address.
        /// </summary>
        public string PreviousClientId { get; set; } = string.Empty;
    }
}
