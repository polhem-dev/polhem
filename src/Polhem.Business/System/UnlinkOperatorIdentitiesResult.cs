using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Output result for unlinking all of an operator's external identities on the host.
    /// </summary>
    public sealed class UnlinkOperatorIdentitiesResult : BusinessResult, IUnlinkOperatorIdentitiesResponse
    {
        /// <summary>
        /// Gets or sets how many identities were unlinked.
        /// </summary>
        public int UnlinkedCount { get; set; }
    }
}
