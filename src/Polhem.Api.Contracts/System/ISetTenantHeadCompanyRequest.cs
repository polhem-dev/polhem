namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of naming a tenant's head company.
    /// </summary>
    public interface ISetTenantHeadCompanyRequest
    {
        /// <summary>
        /// Gets the tenant's id; blank for the only tenant of a deployment that serves one organization.
        /// </summary>
        string TenantId { get; }

        /// <summary>
        /// Gets the head company, one of the tenant; blank for none.
        /// </summary>
        string HeadCompanyId { get; }
    }
}
