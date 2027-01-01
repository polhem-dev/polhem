using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Input arguments for unlinking all of an operator's external identities on the host.
    /// </summary>
    public sealed class UnlinkOperatorIdentitiesArgs : BusinessArgs, IUnlinkOperatorIdentitiesRequest
    {
        /// <summary>
        /// Gets or sets the operator's login id.
        /// </summary>
        public string OperatorId { get; set; } = string.Empty;
    }
}
