using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Input arguments for changing the signed-in operator's own password.
    /// </summary>
    public sealed class ChangeOperatorPasswordArgs : BusinessArgs, IChangeOperatorPasswordRequest
    {
        /// <summary>
        /// Gets or sets the current password.
        /// </summary>
        public string CurrentPassword { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the new password.
        /// </summary>
        public string NewPassword { get; set; } = string.Empty;
    }
}
