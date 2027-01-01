using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API response for signing an operator in with an external identity.
    /// </summary>
    public sealed class OperatorExternalLoginResponse : ApiResponse, IOperatorExternalLoginResponse
    {
        /// <summary>
        /// Gets or sets the access token of the new session.
        /// </summary>
        public Guid AccessToken { get; set; } = Guid.Empty;

        /// <summary>
        /// Gets or sets when the session expires (UTC).
        /// </summary>
        public DateTime ExpiredAt { get; set; }

        /// <summary>
        /// Gets or sets the session's API encryption key, encrypted with the client's public key; empty when the request carried no public key.
        /// </summary>
        public string ApiEncryptionKey { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the operator's login id.
        /// </summary>
        public string OperatorId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the operator's display name.
        /// </summary>
        public string OperatorName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the session's time zone: the account's, or the deployment default.
        /// </summary>
        public string TimeZone { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the session's culture: the account's, or the deployment default.
        /// </summary>
        public string Culture { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets a short-lived ticket when the identity is linked to no operator yet, and then no session was issued; empty otherwise.
        /// </summary>
        public string LinkTicket { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the name the provider gave for the identity; for display only.
        /// </summary>
        public string IdentityName { get; set; } = string.Empty;
    }
}
