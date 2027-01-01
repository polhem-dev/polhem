using Polhem.Api.Contracts.System;
using Polhem.Definition.Identity;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API response for listing an operator's external identities on the host.
    /// </summary>
    public sealed class GetOperatorIdentitiesResponse : ApiResponse, IGetOperatorIdentitiesResponse
    {
        /// <summary>
        /// Gets or sets the linked identities, the oldest first.
        /// </summary>
        public List<OperatorIdentitySummary> Identities { get; set; } = [];

        /// <inheritdoc/>
        IReadOnlyList<OperatorIdentitySummary> IGetOperatorIdentitiesResponse.Identities => Identities;
    }
}
