namespace Polhem.Definition.Security
{
    /// <summary>
    /// Tracks login attempts and enforces account lockout policies to mitigate brute-force attacks.
    /// </summary>
    /// <remarks>
    /// An account is named by the company signed in to and the login id, because a login id is unique only within its
    /// owner company (ADR-071): two companies' accounts with the same id are counted apart and never lock each other
    /// out.
    /// </remarks>
    public interface ILoginAttemptTracker
    {
        /// <summary>
        /// Determines whether the specified account is currently locked out due to excessive failed login attempts.
        /// </summary>
        /// <param name="companyId">The company the sign-in names.</param>
        /// <param name="userId">The login id.</param>
        /// <returns><c>true</c> if the account is locked out; otherwise, <c>false</c>.</returns>
        bool IsLockedOut(string companyId, string userId);

        /// <summary>
        /// Records a failed login attempt for the specified account.
        /// </summary>
        /// <param name="companyId">The company the sign-in names.</param>
        /// <param name="userId">The login id.</param>
        void RecordFailure(string companyId, string userId);

        /// <summary>
        /// Resets the failed login attempt counter for the specified account (e.g., after a successful login).
        /// </summary>
        /// <param name="companyId">The company the sign-in names.</param>
        /// <param name="userId">The login id.</param>
        void Reset(string companyId, string userId);
    }
}
