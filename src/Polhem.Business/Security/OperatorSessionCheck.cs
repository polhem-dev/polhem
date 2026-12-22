using System.Diagnostics.CodeAnalysis;
using Polhem.Definition.Identity;

namespace Polhem.Business.Security
{
    /// <summary>
    /// Decides whether a deployment operator's session still belongs to its account, for the access token validator and
    /// the deployment authorization.
    /// </summary>
    internal static class OperatorSessionCheck
    {
        /// <summary>
        /// Returns whether the account is enabled and still has the password the session vouches for.
        /// </summary>
        /// <param name="session">An operator session, as cached.</param>
        /// <param name="sessions">The session lookup.</param>
        /// <param name="operators">The enabled operator accounts.</param>
        /// <param name="current">The session to go on with, which may be a freshly loaded one.</param>
        /// <remarks>
        /// IMPORTANT: the stamp is what ends a session for good. Checking only that the account is enabled would revive
        /// an old session once a disabled account is enabled again by a password reset.
        /// <para>
        /// A cached account that does not match is loaded once more before the session is refused, because this node may
        /// not have heard yet of the reset or the rehash the session signed in after. A session that still does not match
        /// is then loaded once more from its seed: the operator may have changed the password through it on another
        /// node, which moves the seed to the new stamp and leaves this node's cached copy with the old one.
        /// </para>
        /// <para>
        /// A refused session is dropped from the cache, so an ended token does not keep causing reads.
        /// </para>
        /// </remarks>
        public static bool TryGetCurrent(SessionInfo session, ISessionInfoService sessions, IOperatorInfoService operators,
            [NotNullWhen(true)] out SessionInfo? current)
        {
            current = session;
            if (IsCurrent(session, operators)) { return true; }

            sessions.Remove(session.AccessToken);
            current = sessions.Get(session.AccessToken);
            // The lookup remembers that it found nothing, which spares the next one a read.
            if (current is null) { return false; }
            if (current.IsOperator && IsCurrent(current, operators)) { return true; }

            sessions.Remove(session.AccessToken);
            current = null;
            return false;
        }

        private static bool IsCurrent(SessionInfo session, IOperatorInfoService operators)
        {
            if (string.IsNullOrEmpty(session.OperatorStamp)) { return false; }
            if (Matches(operators.Get(session.OperatorRowId), session)) { return true; }

            operators.Remove(session.OperatorRowId);
            return Matches(operators.Get(session.OperatorRowId), session);
        }

        private static bool Matches(OperatorInfo? account, SessionInfo session)
            => account is not null && string.Equals(account.SessionStamp, session.OperatorStamp, StringComparison.Ordinal);
    }
}
