namespace Polhem.Web.Blazor.Shell
{
    /// <summary>The pages of the operator console, in the order of its tabs.</summary>
    internal enum ShellOperatorPage
    {
        /// <summary>The tenants, on a deployment that serves several.</summary>
        Tenants = 0,

        /// <summary>The companies.</summary>
        Companies = 1,

        /// <summary>The API keys.</summary>
        ApiKeys = 2,

        /// <summary>The audit log of every company.</summary>
        AuditLog = 3,

        /// <summary>The identity providers the operators sign in with.</summary>
        IdentityProviders = 4,

        /// <summary>The operator's own password and linked identities.</summary>
        Account = 5,
    }
}
