using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API request for moving a company to another tenant.
    /// </summary>
    public sealed class SetCompanyTenantRequest : ApiRequest, ISetCompanyTenantRequest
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
