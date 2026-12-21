using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Input arguments for creating a user session.
    /// </summary>
    public sealed class CreateSessionArgs : BusinessArgs, ICreateSessionRequest
    {
        /// <summary>
        /// Gets or sets the id of the company the session is created in.
        /// </summary>
        public string CompanyId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the login id of the account the session acts as.
        /// </summary>
        public string UserId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the expiration time in seconds. Defaults to 3600.
        /// </summary>
        public int ExpiresIn { get; set; } = 3600;
    }
}
