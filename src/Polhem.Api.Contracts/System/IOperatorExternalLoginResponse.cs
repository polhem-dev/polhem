namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the response of signing an operator in with an external identity.
    /// </summary>
    public interface IOperatorExternalLoginResponse
    {
        /// <summary>
        /// Gets the access token of the new session.
        /// </summary>
        Guid AccessToken { get; }

        /// <summary>
        /// Gets when the session expires (UTC).
        /// </summary>
        DateTime ExpiredAt { get; }

        /// <summary>
        /// Gets the session's API encryption key, encrypted with the client's public key; empty when the request carried no public key.
        /// </summary>
        string ApiEncryptionKey { get; }

        /// <summary>
        /// Gets the operator's login id.
        /// </summary>
        string OperatorId { get; }

        /// <summary>
        /// Gets the operator's display name.
        /// </summary>
        string OperatorName { get; }

        /// <summary>
        /// Gets the session's time zone: the account's, or the deployment default.
        /// </summary>
        string TimeZone { get; }

        /// <summary>
        /// Gets the session's culture: the account's, or the deployment default.
        /// </summary>
        string Culture { get; }

        /// <summary>
        /// Gets a short-lived ticket when the identity is linked to no operator yet, and then no session was issued; empty otherwise.
        /// </summary>
        string LinkTicket { get; }

        /// <summary>
        /// Gets the name the provider gave for the identity; for display only.
        /// </summary>
        string IdentityName { get; }
    }
}
