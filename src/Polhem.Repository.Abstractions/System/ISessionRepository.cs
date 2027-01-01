using Polhem.Definition.Identity;

namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// Data access interface for the session seed stored in <c>st_session</c>.
    /// </summary>
    /// <remarks>
    /// The row is a seed, not a snapshot of the session: it holds only what cannot be derived
    /// again (token, user, expiry, company). Everything else is recomputed when the session is
    /// rebuilt, so a permission revoked after sign-in does not survive in a stale copy.
    /// </remarks>
    public interface ISessionRepository
    {
        /// <summary>
        /// Gets the session seed for the specified access token, or <c>null</c> when no live
        /// session exists for it.
        /// </summary>
        /// <param name="accessToken">The access token.</param>
        SessionUser? GetSession(Guid accessToken);

        /// <summary>
        /// Writes the seed for a newly issued session.
        /// </summary>
        /// <param name="sessionUser">The seed to persist.</param>
        /// <remarks>
        /// Called before the session enters the cache. The order matters: a row with no cache
        /// entry is rebuilt on the next request, whereas a cache entry with no row is a session
        /// that dies at the next restart and does not exist at all on another node.
        /// </remarks>
        void InsertSession(SessionUser sessionUser);

        /// <summary>
        /// Overwrites the seed of an existing session, matched by
        /// <see cref="SessionUser.AccessToken"/>. A no-op when the row is gone.
        /// </summary>
        /// <param name="sessionUser">The seed to write.</param>
        void UpdateSession(SessionUser sessionUser);

        /// <summary>
        /// Overwrites the seed of an existing session, provided that it still carries the given account stamps.
        /// </summary>
        /// <param name="sessionUser">The seed to write.</param>
        /// <param name="expectedStamp">The <see cref="SessionUser.AccountStamp"/> the stored seed must have.</param>
        /// <param name="expectedReplacedStamp">The <see cref="SessionUser.ReplacedAccountStamp"/> the stored seed must have.</param>
        /// <returns><c>false</c> when the session is gone or its stamps differ, and nothing was written.</returns>
        /// <remarks>
        /// The comparison and the write hold the row's lock, so of two password changes made through one session at the
        /// same time, one sees what the other wrote.
        /// </remarks>
        bool TryUpdateSession(SessionUser sessionUser, string expectedStamp, string expectedReplacedStamp);

        /// <summary>
        /// Deletes the seed for the specified access token and announces it, so the other servers drop the session they
        /// have cached. Idempotent.
        /// </summary>
        /// <param name="accessToken">The access token.</param>
        /// <remarks>
        /// Required for logout to mean anything once sessions are rebuilt from this table:
        /// clearing only the cache would let the next request restore the token from the row.
        /// </remarks>
        void DeleteSession(Guid accessToken);

        /// <summary>
        /// Deletes every seed whose expiry has passed, returning how many rows went.
        /// </summary>
        /// <returns>The number of rows deleted.</returns>
        /// <remarks>
        /// Idempotent and safe to run concurrently on several nodes: the predicate is the expiry
        /// time, so two passes simply find nothing left to do. Reads no longer reclaim expired rows
        /// themselves, which is why this exists.
        /// </remarks>
        int DeleteExpiredSessions();

        /// <summary>
        /// Deletes the seeds of every session a company account holds, in any company, and announces them to the other
        /// servers.
        /// </summary>
        /// <param name="userRowId">The account's row id (<c>st_user.sys_rowid</c>).</param>
        /// <param name="ended">
        /// Called with the storage key (<see cref="Polhem.Core.Security.AccessTokenHasher.ComputeStorageKey"/>) of each session
        /// right after it ended; normally <see cref="ISessionInfoService.RemoveByStorageKey"/>.
        /// </param>
        /// <returns>The number of sessions ended.</returns>
        /// <remarks>
        /// The other servers follow at their next cache-notify poll. The caller drops the sessions from its own server
        /// through <paramref name="ended"/>, which does not wait for the poll and works where cache-notify is turned off.
        /// <para>
        /// Each session is deleted and announced in a transaction of its own. When a failure stops the call half way, the
        /// sessions deleted so far stay ended, <paramref name="ended"/> has been called for each of them, and the others
        /// stay valid; call it again to end those. The exception is a connection lost while a commit was being answered: that
        /// session may have ended without being reported, and the calling server drops it at its next poll.
        /// </para>
        /// <para>
        /// The account is matched by its row id alone, so two company databases must not hold different accounts under the
        /// same row id, as a database made by copying another does. The overload with a company tells them apart.
        /// </para>
        /// </remarks>
        int DeleteUserSessions(Guid userRowId, Action<Guid> ended);

        /// <summary>
        /// Deletes the seeds of the sessions a company account holds in one company and announces them, as
        /// <see cref="DeleteUserSessions(Guid, Action{Guid})"/> does for every company.
        /// </summary>
        /// <param name="userRowId">The account's row id (<c>st_user.sys_rowid</c>).</param>
        /// <param name="companyId">The company the sessions signed in to.</param>
        /// <param name="ended">Called with the storage key of each session right after it ended.</param>
        /// <returns>The number of sessions ended.</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="companyId"/> is blank.</exception>
        int DeleteUserSessions(Guid userRowId, string companyId, Action<Guid> ended);

        /// <summary>
        /// Deletes the seeds of the sessions a company account holds in one company, except those that vouch for its
        /// present password, and announces them.
        /// </summary>
        /// <param name="userRowId">The account's row id (<c>st_user.sys_rowid</c>).</param>
        /// <param name="companyId">The company the sessions signed in to.</param>
        /// <param name="currentStamp">
        /// Reads the stamp of the password the account has now. It is asked for each session while that session's row is
        /// locked, and not once before: the password can change again meanwhile, and a session signed in with the newest
        /// one must not end.
        /// </param>
        /// <param name="ended">Called with the storage key of each session right after it ended.</param>
        /// <returns>The number of sessions ended.</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="companyId"/> is blank.</exception>
        int DeleteOutdatedUserSessions(Guid userRowId, string companyId, Func<string> currentStamp, Action<Guid> ended);

        /// <summary>
        /// Deletes the seeds of every session signed in to a company and announces them to the other servers.
        /// </summary>
        /// <param name="companyId">The company the sessions are signed in to. An operator's session belongs to none.</param>
        /// <param name="ended">Called with the storage key of each session right after it ended.</param>
        /// <returns>The number of sessions ended.</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="companyId"/> is not a company id.</exception>
        int DeleteCompanySessions(string companyId, Action<Guid> ended);

        /// <summary>
        /// Deletes the seeds of the sessions in a company whose account another company owns, and announces them to the other
        /// servers.
        /// </summary>
        /// <param name="companyId">The company the sessions are signed in to.</param>
        /// <param name="ownerCompanyId">The company that owns the accounts, normally the head company.</param>
        /// <param name="ended">Called with the storage key of each session right after it ended.</param>
        /// <returns>The number of sessions ended.</returns>
        /// <remarks>
        /// For a head company that was disabled: its accounts may no longer work in the companies they were granted to.
        /// </remarks>
        /// <exception cref="ArgumentException">Thrown when <paramref name="companyId"/> or <paramref name="ownerCompanyId"/> is blank.</exception>
        int DeleteGrantedSessions(string companyId, string ownerCompanyId, Action<Guid> ended);

        /// <summary>
        /// Deletes the seeds of the sessions a deployment operator holds and announces them to the other servers.
        /// </summary>
        /// <param name="operatorRowId">The operator account's row id (<c>st_operator.sys_rowid</c>).</param>
        /// <param name="endedStamp">
        /// The stamp whose sessions ended, or an empty string to delete them all. After a password change it is the
        /// replaced password's, which no later sign-in can carry, so a late call deletes no session that is still valid.
        /// </param>
        /// <param name="ended">Called with the storage key of each session right after it ended.</param>
        /// <returns>The number of sessions ended.</returns>
        /// <remarks>
        /// Clears away sessions that ended when the account was disabled or its password changed. The seeds are already
        /// unusable by then: <see cref="Polhem.Definition.Identity.SessionUser.OperatorStamp"/> no longer matches the
        /// account.
        /// </remarks>
        int DeleteOperatorSessions(Guid operatorRowId, string endedStamp, Action<Guid> ended);

        /// <summary>
        /// Deletes the seeds of the sessions a deployment operator holds, except one, and announces them to the other servers.
        /// </summary>
        /// <param name="operatorRowId">The operator account's row id (<c>st_operator.sys_rowid</c>).</param>
        /// <param name="keptToken">The access token of the session that goes on.</param>
        /// <param name="ended">Called with the storage key of each session right after it ended.</param>
        /// <returns>The number of sessions ended.</returns>
        /// <remarks>
        /// For an operator who removed a way to sign in. The account and its password are unchanged, so deleting the
        /// seed is what ends each session, on this server and, through the announcement, on the others.
        /// </remarks>
        int DeleteOtherOperatorSessions(Guid operatorRowId, Guid keptToken, Action<Guid> ended);
    }
}
