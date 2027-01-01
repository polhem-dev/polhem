using Polhem.Definition.Identity;

namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// Data access interface for the external identity providers of the deployment operators (<c>st_identity_provider</c> in the
    /// common database).
    /// </summary>
    /// <remarks>
    /// Every write announces the change in its own transaction, so the other servers load the providers again.
    /// </remarks>
    public interface IIdentityProviderRepository
    {
        /// <summary>
        /// Gets every provider, disabled ones included, ordered by id.
        /// </summary>
        IReadOnlyList<IdentityProviderInfo> GetAll();

        /// <summary>
        /// Adds a provider.
        /// </summary>
        /// <param name="provider">The provider, with its client secret already encrypted.</param>
        void Insert(IdentityProviderInfo provider);

        /// <summary>
        /// Replaces the settings of the provider with the same id, except whether it is enabled.
        /// </summary>
        /// <param name="provider">The provider, with its client secret already encrypted.</param>
        /// <param name="replaced">
        /// The settings the change was made from. The provider is changed only while it still has this address, client id and
        /// client secret, so that two operators who save at once cannot combine the address of one with the secret of the other.
        /// </param>
        /// <returns><c>false</c> when there is no such provider, or it was changed meanwhile.</returns>
        bool Update(IdentityProviderInfo provider, IdentityProviderInfo replaced);

        /// <summary>
        /// Enables or disables a provider.
        /// </summary>
        /// <param name="providerId">The provider id.</param>
        /// <param name="enabled">The value to store.</param>
        /// <returns><c>false</c> when no provider has the id.</returns>
        bool SetEnabled(string providerId, bool enabled);
    }
}
