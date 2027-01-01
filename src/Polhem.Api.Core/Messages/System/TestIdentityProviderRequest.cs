using Polhem.Api.Contracts.System;
using Polhem.Definition.Identity;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API request for testing the address of an external identity provider.
    /// </summary>
    public sealed class TestIdentityProviderRequest : ApiRequest, ITestIdentityProviderRequest
    {
        /// <summary>
        /// Gets or sets the kind of provider.
        /// </summary>
        public IdentityProviderKind Kind { get; set; }

        /// <summary>
        /// Gets or sets the provider address.
        /// </summary>
        public string Issuer { get; set; } = string.Empty;
    }
}
