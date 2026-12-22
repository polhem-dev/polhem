using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Input arguments for resetting a deployment operator account's password.
    /// </summary>
    public sealed class ResetOperatorPasswordArgs : BusinessArgs, IResetOperatorPasswordRequest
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
