using Polhem.Api.Contracts.System;
using Polhem.Definition.Identity;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API response for listing the external identity providers.
    /// </summary>
    public sealed class ListIdentityProvidersResponse : ApiResponse, IListIdentityProvidersResponse
    {
        /// <summary>
        /// Gets or sets the providers, ordered by id.
        /// </summary>
        public List<IdentityProviderSummary> Providers { get; set; } = [];

        /// <summary>
        /// Gets or sets whether the deployment has the configuration encryption key that storing a client secret needs.
        /// </summary>
        public bool CanStoreSecret { get; set; }

        /// <summary>
        /// Gets or sets the redirect address to register at a provider, empty when external sign-in is off on this host.
        /// </summary>
        public string CallbackUrl { get; set; } = string.Empty;

        /// <inheritdoc/>
        IReadOnlyList<IdentityProviderSummary> IListIdentityProvidersResponse.Providers => Providers;
    }
}
