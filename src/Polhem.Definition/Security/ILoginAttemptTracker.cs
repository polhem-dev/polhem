namespace Polhem.Definition.Security
{
    /// <summary>
    /// Tracks login attempts and enforces account lockout policies to mitigate brute-force attacks.
    /// </summary>
    /// <remarks>
    /// An account is named by the company signed in to and the login id, because a login id is unique only within its
    /// owner company (ADR-071): two companies' accounts with the same id are counted apart and never lock each other
    /// out.
    /// <para>
    /// The framework also counts under ids that are no login id: the wrong current passwords of password changes, and, in the
    /// account's owner company, the sign-ins to every company the account was granted to. A sign-in through a grant therefore
    /// holds two attempts at once. These ids are longer than a login id, a prefix and a GUID, so a tracker that stores them
    /// allows for at least 64 characters.
    /// </para>
    /// <para>
    /// IMPORTANT: an implementation compares both ids with <see cref="StringComparison.OrdinalIgnoreCase"/>, as the
    /// framework's tracker does. Sign-in accepts a login id in any letter case where the database does, so a tracker
    /// that tells letter cases apart gives each of them failure attempts of its own.
    /// </para>
    /// </remarks>
    public interface ILoginAttemptTracker
    {
        /// <summary>
        /// Determines whether the specified account is currently locked out due to excessive failed login attempts.
        /// </summary>
        /// <param name="companyId">The company the attempt counts under: the one signed in to, or the account's owner.</param>
        /// <param name="userId">The login id, or another id the framework counts under.</param>
        /// <returns><c>true</c> if the account is locked out; otherwise, <c>false</c>.</returns>
        bool IsLockedOut(string companyId, string userId);

        /// <summary>
        /// Begins an attempt to verify the account's password, unless the account is locked out or the attempts still
        /// being verified could already use up the failures it has left.
        /// </summary>
        /// <param name="companyId">The company the attempt counts under: the one signed in to, or the account's owner.</param>
        /// <param name="userId">The login id, or another id the framework counts under.</param>
        /// <returns><c>true</c> if the password may be verified; <c>false</c> if the attempt must be refused.</returns>
        /// <remarks>
        /// IMPORTANT: the check and the count of attempts under way are one atomic step. A tracker that only answers
        /// whether the account is locked lets every request sent at the same time through, since none has failed yet.
        /// <para>
        /// The caller passes every attempt that began to <see cref="EndAttempt"/>, also when the verification throws. A
        /// wrong password calls <see cref="RecordFailure"/> and a completed operation calls <see cref="Reset"/> before that;
        /// an attempt that ends with neither, such as one that threw, counts as nothing. An attempt under way is not a
        /// failure: it can refuse other attempts until it ends, but it does not start a lockout.
        /// </para>
        /// <para>
        /// A tracker that keeps its counts outside the process lets an attempt under way expire by itself, because a process
        /// that stops between the two calls never ends it.
        /// </para>
        /// </remarks>
        bool TryBeginAttempt(string companyId, string userId);

        /// <summary>
        /// Ends an attempt that <see cref="TryBeginAttempt"/> let through, whatever its outcome.
        /// </summary>
        /// <param name="companyId">The company the attempt counts under: the one signed in to, or the account's owner.</param>
        /// <param name="userId">The login id, or another id the framework counts under.</param>
        void EndAttempt(string companyId, string userId);

        /// <summary>
        /// Records a failed login attempt for the specified account.
        /// </summary>
        /// <param name="companyId">The company the attempt counts under: the one signed in to, or the account's owner.</param>
        /// <param name="userId">The login id, or another id the framework counts under.</param>
        void RecordFailure(string companyId, string userId);

        /// <summary>
        /// Resets the failed login attempt counter for the specified account (e.g., after a successful login). Attempts
        /// under way stay counted until <see cref="EndAttempt"/>.
        /// </summary>
        /// <param name="companyId">The company the attempt counts under: the one signed in to, or the account's owner.</param>
        /// <param name="userId">The login id, or another id the framework counts under.</param>
        void Reset(string companyId, string userId);
    }
}
