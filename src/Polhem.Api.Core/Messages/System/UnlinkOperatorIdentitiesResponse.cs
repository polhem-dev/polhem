using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API response for unlinking all of an operator's external identities on the host.
    /// </summary>
    public sealed class UnlinkOperatorIdentitiesResponse : ApiResponse, IUnlinkOperatorIdentitiesResponse
    {
        /// <summary>
        /// Gets or sets how many identities were unlinked.
        /// </summary>
        public int UnlinkedCount { get; set; }
    }
}
