using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Output result for saving an external identity provider.
    /// </summary>
    public sealed class SaveIdentityProviderResult : BusinessResult, ISaveIdentityProviderResponse
    {
        /// <summary>
        /// Gets or sets whether the provider was saved.
        /// </summary>
        public bool Saved { get; set; }

        /// <summary>
        /// Gets or sets how many linked identities may stop working; when this is not zero and nothing was saved, the caller has to confirm.
        /// </summary>
        public int AffectedIdentityCount { get; set; }
    }
}
