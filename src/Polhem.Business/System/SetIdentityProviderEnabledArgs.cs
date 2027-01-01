using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Input arguments for enabling or disabling an external identity provider.
    /// </summary>
    public sealed class SetIdentityProviderEnabledArgs : BusinessArgs, ISetIdentityProviderEnabledRequest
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
