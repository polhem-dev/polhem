using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API request for changing the signed-in company account's own password.
    /// </summary>
    public sealed class ChangePasswordRequest : ApiRequest, IChangePasswordRequest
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
