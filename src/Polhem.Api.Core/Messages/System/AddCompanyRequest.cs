using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API request for adding a company.
    /// </summary>
    public sealed class AddCompanyRequest : ApiRequest, IAddCompanyRequest
    {
        /// <summary>
        /// Gets or sets the new company's id: ASCII letters and digits, stored in lowercase.
        /// </summary>
        public string CompanyId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the new company's name.
        /// </summary>
        public string CompanyName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the database item the company's data lives in; one <c>ListCompanies</c> offers.
        /// </summary>
        public string CompanyDatabaseId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the tenant the company is to belong to, an existing one. Blank in a deployment that serves one
        /// organization, where every company belongs to the same tenant.
        /// </summary>
        public string TenantId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the login id of the company's first administrator.
        /// </summary>
        public string AdministratorId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the administrator's name; blank means the login id.
        /// </summary>
        public string AdministratorName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the administrator's password. Stored hashed and never logged.
        /// </summary>
        public string AdministratorPassword { get; set; } = string.Empty;
    }
}
