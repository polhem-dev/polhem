using Polhem.Api.Contracts.System;
using Polhem.Definition.Identity;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API response for listing the signed-in operator's external identities.
    /// </summary>
    public sealed class ListOperatorIdentitiesResponse : ApiResponse, IListOperatorIdentitiesResponse
    {
        /// <summary>
        /// Gets or sets the linked identities, the oldest first.
        /// </summary>
        public List<OperatorIdentitySummary> Identities { get; set; } = [];

        /// <inheritdoc/>
        IReadOnlyList<OperatorIdentitySummary> IListOperatorIdentitiesResponse.Identities => Identities;
    }
}
