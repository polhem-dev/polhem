using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API request for enabling or disabling an external identity provider.
    /// </summary>
    public sealed class SetIdentityProviderEnabledRequest : ApiRequest, ISetIdentityProviderEnabledRequest
    {
        /// <summary>
        /// Gets or sets the provider's id.
        /// </summary>
        public string ProviderId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets whether the provider can be used to sign in from now on.
        /// </summary>
        public bool Enabled { get; set; }
    }
}
