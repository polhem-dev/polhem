namespace Polhem.UI.Core.Operators
{
    /// <summary>
    /// The audit records the operator console reads. The change and access logs are not among them: they hold a
    /// company's own data, and the server refuses them to an operator session.
    /// </summary>
    internal enum AuditLogView
    {
        /// <summary>Sign-ins, failed sign-ins and sign-outs.</summary>
        SignIn = 0,

        /// <summary>API calls that failed, were slow or were rejected.</summary>
        ApiAnomaly = 1,

        /// <summary>Database commands that failed, were slow or moved too many rows. They name no company and no user.</summary>
        DatabaseAnomaly = 2,
    }
}
