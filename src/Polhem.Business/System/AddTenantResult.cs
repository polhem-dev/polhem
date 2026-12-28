using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Output result for adding a tenant.
    /// </summary>
    public sealed class AddTenantResult : BusinessResult, IAddTenantResponse
    {
        /// <summary>
        /// Gets or sets the id as it was stored.
        /// </summary>
        public string TenantId { get; set; } = string.Empty;
    }
}
