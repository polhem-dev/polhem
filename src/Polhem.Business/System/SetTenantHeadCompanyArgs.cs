using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Input arguments for naming a tenant's head company.
    /// </summary>
    public sealed class SetTenantHeadCompanyArgs : BusinessArgs, ISetTenantHeadCompanyRequest
    {
        /// <summary>
        /// Gets or sets the tenant's id; blank for the only tenant of a deployment that serves one organization.
        /// </summary>
        public string TenantId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the head company, one of the tenant; blank for none.
        /// </summary>
        public string HeadCompanyId { get; set; } = string.Empty;
    }
}
