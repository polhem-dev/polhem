using Polhem.Definition.Identity;

namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// Reads and writes the deployment operator accounts in the common database's <c>st_operator</c> (ADR-071
    /// decision 10).
    /// </summary>
    /// <remarks>
    /// Every write that changes whether an account may sign in, or its password, announces it on the cache-notify channel in the same
    /// transaction, under <c>OperatorInfo:&lt;row id&gt;</c>, so every node drops its cached account and the sessions
    /// that depend on it.
    /// </remarks>
    public interface IOperatorRepository
    {
        /// <summary>
        /// Finds the account with the given login id, enabled or not.
        /// </summary>
        /// <param name="operatorId">The login id.</param>
        /// <returns>The account, or <c>null</c> when none has that id.</returns>
        OperatorRow? FindById(string operatorId);

        /// <summary>
        /// Finds the account with the given row id, enabled or not.
        /// </summary>
        /// <param name="rowId">The account's row id.</param>
        /// <returns>The account, or <c>null</c> when none has that row id.</returns>
        OperatorRow? FindByRowId(Guid rowId);

        /// <summary>
        /// Verifies a password against the stored hash of the account, and upgrades a hash stored at an older
        /// iteration count once the password matched.
        /// </summary>
        /// <param name="rowId">The account's row id; <see cref="Guid.Empty"/> for an account that was not found.</param>
        /// <param name="password">The password to verify.</param>
        /// <param name="sessionStamp">
        /// The stamp of the password that was verified (<see cref="OperatorRow.SessionStamp"/>), after an upgrade of its
        /// hash; an empty string when the result is <c>false</c>. A session carries this one rather than a stamp read
        /// separately, so a password changed meanwhile ends the session instead of vouching for it. An upgrade of the
        /// hash gives a new stamp, which ends the operator's other sessions.
        /// </param>
        /// <returns><c>true</c> when the account exists, has a password set and the password matches.</returns>
        /// <remarks>
        /// An unknown account and one with no password set spend a key derivation at the current iteration count, as
        /// a wrong password does.
        /// </remarks>
        bool VerifyPassword(Guid rowId, string password, out string sessionStamp);

        /// <summary>
        /// Gets the account's time zone and culture.
        /// </summary>
        /// <param name="rowId">The account's row id.</param>
        /// <returns>The values, empty where the account sets none or does not exist.</returns>
        UserLocale GetLocale(Guid rowId);

        /// <summary>
        /// Creates an enabled account.
        /// </summary>
        /// <param name="operatorId">The login id.</param>
        /// <param name="operatorName">The display name.</param>
        /// <param name="passwordHash">The password hash to store.</param>
        /// <returns>The new account's row id, or <see cref="Guid.Empty"/> when an account already has that id.</returns>
        Guid Insert(string operatorId, string operatorName, string passwordHash);

        /// <summary>
        /// Disables the account and announces the change.
        /// </summary>
        /// <param name="operatorId">The login id.</param>
        /// <returns>The account's row id, or <see cref="Guid.Empty"/> when none has that id.</returns>
        Guid Disable(string operatorId);

        /// <summary>
        /// Stores a new password hash on the account, enables it and announces the change.
        /// </summary>
        /// <param name="operatorId">The login id.</param>
        /// <param name="passwordHash">The password hash to store.</param>
        /// <returns>The account's row id, or <see cref="Guid.Empty"/> when none has that id.</returns>
        Guid ResetPassword(string operatorId, string passwordHash);

        /// <summary>
        /// Stores a new password hash on an enabled account whose password is still the verified one, moves the session
        /// the change was made through to the new password, and announces the change.
        /// </summary>
        /// <param name="currentSession">
        /// The seed of the session the operator changes the password through. Its
        /// <see cref="SessionUser.OperatorRowId"/> names the account, and its <see cref="SessionUser.OperatorStamp"/> is
        /// replaced by the new password's.
        /// </param>
        /// <param name="verifiedStamp">The stamp <see cref="VerifyPassword"/> returned for the current password.</param>
        /// <param name="passwordHash">The password hash to store.</param>
        /// <returns>
        /// The stamp of the new password when the account was updated; an empty string, with nothing written, when the
        /// account is not enabled, when its password was changed since it was verified, so a reset on the host is never
        /// overwritten, or when the session's seed is gone, because it signed out meanwhile.
        /// </returns>
        /// <remarks>
        /// The account and the seed change in one transaction, so no failure leaves the new password in place with the
        /// operator's own session ended. Every other session keeps the old stamp and is refused from then on.
        /// </remarks>
        string ChangePassword(SessionUser currentSession, string verifiedStamp, string passwordHash);
    }
}
