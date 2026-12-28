using Polhem.Definition.Identity;

namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the response of listing the tenants.
    /// </summary>
    public interface IListTenantsResponse
    {
        /// <summary>
        /// Gets the tenants, ordered by id.
        /// </summary>
        IReadOnlyList<TenantSummary> Tenants { get; }

        /// <summary>
        /// Gets whether the deployment serves several tenants.
        /// </summary>
        bool IsMultiTenant { get; }
    }
}
