using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API request for listing an operator's external identities on the host.
    /// </summary>
    public sealed class GetOperatorIdentitiesRequest : ApiRequest, IGetOperatorIdentitiesRequest
    {
        /// <summary>
        /// Gets or sets the operator's login id.
        /// </summary>
        public string OperatorId { get; set; } = string.Empty;
    }
}
