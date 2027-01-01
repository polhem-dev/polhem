using Polhem.Definition.Identity;

namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the response of listing the external identity providers.
    /// </summary>
    public interface IListIdentityProvidersResponse
    {
        /// <summary>
        /// Gets the providers, ordered by id.
        /// </summary>
        IReadOnlyList<IdentityProviderSummary> Providers { get; }

        /// <summary>
        /// Gets whether the deployment has the configuration encryption key that storing a client secret needs.
        /// </summary>
        bool CanStoreSecret { get; }

        /// <summary>
        /// Gets the redirect address to register at a provider, empty when external sign-in is off on this host.
        /// </summary>
        string CallbackUrl { get; }
    }
}
