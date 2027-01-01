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

        /// <inheritdoc/>
        IReadOnlyList<IdentityProviderSummary> IListIdentityProvidersResponse.Providers => Providers;
    }
}
