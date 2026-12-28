using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Input arguments for adding a tenant.
    /// </summary>
    public sealed class AddTenantArgs : BusinessArgs, IAddTenantRequest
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
