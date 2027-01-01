using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Input arguments for listing an operator's external identities on the host.
    /// </summary>
    public sealed class GetOperatorIdentitiesArgs : BusinessArgs, IGetOperatorIdentitiesRequest
    {
        /// <summary>
        /// Gets or sets the operator's login id.
        /// </summary>
        public string OperatorId { get; set; } = string.Empty;
    }
}
