using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API request for unlinking one of the signed-in operator's external identities.
    /// </summary>
    public sealed class UnlinkOperatorIdentityRequest : ApiRequest, IUnlinkOperatorIdentityRequest
    {
        /// <summary>
        /// Gets or sets the row id of the link.
        /// </summary>
        public Guid IdentityRowId { get; set; } = Guid.Empty;

        /// <summary>
        /// Gets or sets the operator's current password.
        /// </summary>
        public string CurrentPassword { get; set; } = string.Empty;
    }
}
