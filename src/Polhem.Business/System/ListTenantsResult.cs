using Polhem.Api.Contracts.System;
using Polhem.Definition.Identity;

namespace Polhem.Business.System
{
    /// <summary>
    /// Output result for listing the tenants.
    /// </summary>
    public sealed class ListTenantsResult : BusinessResult, IListTenantsResponse
    {
        /// <summary>
        /// Gets or sets the tenants, ordered by id.
        /// </summary>
        public List<TenantSummary> Tenants { get; set; } = [];

        /// <summary>
        /// Gets or sets whether the deployment serves several tenants.
        /// </summary>
        public bool IsMultiTenant { get; set; }

        /// <inheritdoc/>
        IReadOnlyList<TenantSummary> IListTenantsResponse.Tenants => Tenants;
    }
}
