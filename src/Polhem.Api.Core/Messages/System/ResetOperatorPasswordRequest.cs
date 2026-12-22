using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API request for setting a new password on a deployment operator account and enabling it. Restricted to local calls.
    /// </summary>
    public sealed class ResetOperatorPasswordRequest : ApiRequest, IResetOperatorPasswordRequest
    {
        /// <summary>
        /// Gets or sets the operator's login id.
        /// </summary>
        public string OperatorId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the new password.
        /// </summary>
        public string Password { get; set; } = string.Empty;
    }
}
