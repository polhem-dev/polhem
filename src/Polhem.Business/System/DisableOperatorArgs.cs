using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Input arguments for disabling a deployment operator account.
    /// </summary>
    public sealed class DisableOperatorArgs : BusinessArgs, IDisableOperatorRequest
    {
        /// <summary>
        /// Gets or sets the operator's login id.
        /// </summary>
        public string OperatorId { get; set; } = string.Empty;
    }
}
