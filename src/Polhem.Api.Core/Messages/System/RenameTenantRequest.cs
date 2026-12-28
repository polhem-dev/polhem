using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API request for renaming a tenant.
    /// </summary>
    public sealed class RenameTenantRequest : ApiRequest, IRenameTenantRequest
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
