namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of moving a company to another tenant.
    /// </summary>
    public interface ISetCompanyTenantRequest
    {
        /// <summary>
        /// Gets the company's id.
        /// </summary>
        string CompanyId { get; }

        /// <summary>
        /// Gets the id of the tenant it is to belong to.
        /// </summary>
        string TenantId { get; }
    }
}
