namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for create session request parameters.
    /// </summary>
    public interface ICreateSessionRequest
    {
        /// <summary>
        /// Gets the id of the company the session is created in.
        /// </summary>
        string CompanyId { get; }

        /// <summary>
        /// Gets the login id of the account the session acts as.
        /// </summary>
        string UserId { get; }

        /// <summary>
        /// Gets the session expiration time in seconds.
        /// </summary>
        int ExpiresIn { get; }
    }
}
