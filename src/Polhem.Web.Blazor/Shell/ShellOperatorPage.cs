namespace Polhem.Web.Blazor.Shell
{
    /// <summary>The pages of the operator console, in the order of its tabs.</summary>
    internal enum ShellOperatorPage
    {
        /// <summary>The companies.</summary>
        Companies = 0,

        /// <summary>The API keys.</summary>
        ApiKeys = 1,

        /// <summary>The audit log of every company.</summary>
        AuditLog = 2,

        /// <summary>The operator's own password.</summary>
        ChangePassword = 3,
    }
}
