namespace Polhem.Definition.Logging
{
    /// <summary>
    /// The kind of login-related event recorded in <c>st_log_login</c>. The value encodes the
    /// outcome directly (success / failure / lockout / logout), so no separate result column is
    /// needed — aligning with how SAP Security Audit Log message ids and Odoo <c>res.users.log</c>
    /// model login events.
    /// </summary>
    public enum LoginEvent
    {
        /// <summary>A successful login that created a session.</summary>
        LoginSucceeded,

        /// <summary>
        /// A login rejected because the credentials were invalid, or a session request without a credential
        /// (<c>SystemBusinessObject.CreateSession</c>) that was refused. The entry's source tells them apart.
        /// </summary>
        LoginFailed,

        /// <summary>
        /// A login rejected because the account was temporarily locked, or because the attempts still being verified could
        /// already use up the failures it has left.
        /// </summary>
        LockedOut,

        /// <summary>A logout that destroyed the session.</summary>
        Logout,

        /// <summary>
        /// A session created for a trusted local caller without a credential check
        /// (<c>SystemBusinessObject.CreateSession</c>), acting on behalf of the recorded user.
        /// </summary>
        /// <remarks>
        /// Appended at the end of the enum on purpose: the values are persisted in
        /// <c>st_log_login</c>, so inserting one in the middle would reinterpret existing rows.
        /// </remarks>
        ServiceSessionCreated,
    }
}
