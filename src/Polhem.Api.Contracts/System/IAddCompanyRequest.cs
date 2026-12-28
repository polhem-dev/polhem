namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of adding a company.
    /// </summary>
    public interface IAddCompanyRequest
    {
        /// <summary>
        /// Gets the new company's id: ASCII letters and digits, stored in lowercase.
        /// </summary>
        string CompanyId { get; }

        /// <summary>
        /// Gets the new company's name.
        /// </summary>
        string CompanyName { get; }

        /// <summary>
        /// Gets the database item the company's data lives in; one <c>ListCompanies</c> offers.
        /// </summary>
        string CompanyDatabaseId { get; }

        /// <summary>
        /// Gets the tenant the company is to belong to, an existing one. Blank in a deployment that serves one
        /// organization, where every company belongs to the same tenant.
        /// </summary>
        string TenantId { get; }

        /// <summary>
        /// Gets the login id of the company's first administrator.
        /// </summary>
        string AdministratorId { get; }

        /// <summary>
        /// Gets the administrator's name; blank means the login id.
        /// </summary>
        string AdministratorName { get; }

        /// <summary>
        /// Gets the administrator's password. Stored hashed and never logged.
        /// </summary>
        string AdministratorPassword { get; }
    }
}
