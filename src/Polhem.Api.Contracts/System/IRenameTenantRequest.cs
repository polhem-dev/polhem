namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of renaming a tenant.
    /// </summary>
    public interface IRenameTenantRequest
    {
        /// <summary>
        /// Gets the tenant's id; blank for the only tenant of a deployment that serves one organization.
        /// </summary>
        string TenantId { get; }

        /// <summary>
        /// Gets the new name.
        /// </summary>
        string TenantName { get; }
    }
}
