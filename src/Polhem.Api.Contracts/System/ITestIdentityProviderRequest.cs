using Polhem.Definition.Identity;

namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of testing the address of an external identity provider.
    /// </summary>
    public interface ITestIdentityProviderRequest
    {
        /// <summary>
        /// Gets the kind of provider.
        /// </summary>
        IdentityProviderKind Kind { get; }

        /// <summary>
        /// Gets the provider address.
        /// </summary>
        string Issuer { get; }
    }
}
