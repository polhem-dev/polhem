using Polhem.Definition.Identity;

namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of saving an external identity provider.
    /// </summary>
    public interface ISaveIdentityProviderRequest
    {
        /// <summary>
        /// Gets the provider's id.
        /// </summary>
        string ProviderId { get; }

        /// <summary>
        /// Gets whether the provider is added; otherwise the one with the id is changed.
        /// </summary>
        bool IsNew { get; }

        /// <summary>
        /// Gets the name the sign-in page shows.
        /// </summary>
        string ProviderName { get; }

        /// <summary>
        /// Gets the kind of provider.
        /// </summary>
        IdentityProviderKind Kind { get; }

        /// <summary>
        /// Gets the provider address.
        /// </summary>
        string Issuer { get; }

        /// <summary>
        /// Gets the client id the provider gave the deployment.
        /// </summary>
        string ClientId { get; }

        /// <summary>
        /// Gets the client secret; empty keeps the stored one.
        /// </summary>
        string ClientSecret { get; }

        /// <summary>
        /// Gets how the client secret is sent to the provider.
        /// </summary>
        IdentityProviderClientAuthentication ClientAuthentication { get; }

        /// <summary>
        /// Gets whether a new provider can be used to sign in. Ignored for one that exists.
        /// </summary>
        bool Enabled { get; }

        /// <summary>
        /// Gets whether to save even though linked identities may stop working.
        /// </summary>
        bool ConfirmIdentityImpact { get; }

        /// <summary>
        /// Gets the provider address the change started from; empty checks nothing. The change is refused when somebody has
        /// saved another one since.
        /// </summary>
        string PreviousIssuer { get; }

        /// <summary>
        /// Gets the client id the change started from, checked like the address.
        /// </summary>
        string PreviousClientId { get; }
    }
}
