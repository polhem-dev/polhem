using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Input arguments for moving a company to another tenant.
    /// </summary>
    public sealed class SetCompanyTenantArgs : BusinessArgs, ISetCompanyTenantRequest
    {
        /// <summary>
        /// Gets or sets the company's id.
        /// </summary>
        public string CompanyId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the id of the tenant it is to belong to.
        /// </summary>
        public string TenantId { get; set; } = string.Empty;
    }
}
