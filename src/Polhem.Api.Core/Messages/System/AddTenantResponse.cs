using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API response for adding a tenant.
    /// </summary>
    public sealed class AddTenantResponse : ApiResponse, IAddTenantResponse
    {
        /// <summary>
        /// Gets or sets the id as it was stored.
        /// </summary>
        public string TenantId { get; set; } = string.Empty;
    }
}
