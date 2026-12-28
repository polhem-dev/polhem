namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the response of adding a tenant.
    /// </summary>
    public interface IAddTenantResponse
    {
        /// <summary>
        /// Gets the id as it was stored.
        /// </summary>
        string TenantId { get; }
    }
}
