using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API request for adding a tenant.
    /// </summary>
    public sealed class AddTenantRequest : ApiRequest, IAddTenantRequest
    {
        /// <summary>
        /// Gets or sets the new tenant's id: ASCII letters and digits, stored in lowercase.
        /// </summary>
        public string TenantId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the new tenant's name.
        /// </summary>
        public string TenantName { get; set; } = string.Empty;
    }
}
