namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of adding a tenant.
    /// </summary>
    public interface IAddTenantRequest
    {
        /// <summary>
        /// Gets the new tenant's id: ASCII letters and digits, stored in lowercase.
        /// </summary>
        string TenantId { get; }

        /// <summary>
        /// Gets the new tenant's name.
        /// </summary>
        string TenantName { get; }
    }
}
