namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of enabling or disabling an external identity provider.
    /// </summary>
    public interface ISetIdentityProviderEnabledRequest
    {
        /// <summary>
        /// Gets the provider's id.
        /// </summary>
        string ProviderId { get; }

        /// <summary>
        /// Gets whether the provider can be used to sign in from now on.
        /// </summary>
        bool Enabled { get; }
    }
}
