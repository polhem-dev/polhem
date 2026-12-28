using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Input arguments for renaming a tenant.
    /// </summary>
    public sealed class RenameTenantArgs : BusinessArgs, IRenameTenantRequest
    {
        /// <summary>
        /// Gets or sets the tenant's id; blank for the only tenant of a deployment that serves one organization.
        /// </summary>
        public string TenantId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the new name.
        /// </summary>
        public string TenantName { get; set; } = string.Empty;
    }
}
