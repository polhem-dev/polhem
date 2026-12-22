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
        /// Returns whether the account is enabled and still has the password the session signed in with.
        /// </summary>
        /// <param name="session">An operator session.</param>
        /// <param name="operators">The enabled operator accounts.</param>
        /// <remarks>
        /// IMPORTANT: the stamp is what ends a session for good. Checking only that the account is enabled would revive
        /// an old session once a disabled account is enabled again by a password reset.
        /// <para>
        /// A cached account that does not match is loaded once more before the session is refused, because this node may
        /// not have heard yet of the reset or the rehash the session signed in after. The caller drops a refused
        /// session, so an ended token does not keep causing reads.
        /// </para>
        /// </remarks>
        public static bool IsCurrent(SessionInfo session, IOperatorInfoService operators)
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
