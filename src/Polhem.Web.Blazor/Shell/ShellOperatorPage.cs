namespace Polhem.Web.Blazor.Shell
{
    /// <summary>The pages of the operator console, in the order of its tabs.</summary>
    internal enum ShellOperatorPage
    {
        /// <summary>The API keys.</summary>
        ApiKeys = 0,

        /// <summary>The audit log of every company.</summary>
        AuditLog = 1,

        /// <summary>The operator's own password.</summary>
        ChangePassword = 2,
    }
}
