using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API request for disabling a deployment operator account and ending its sessions. Restricted to local calls.
    /// </summary>
    public sealed class DisableOperatorRequest : ApiRequest, IDisableOperatorRequest
    {
        /// <summary>
        /// Gets or sets the operator's login id.
        /// </summary>
        public string OperatorId { get; set; } = string.Empty;
    }
}
