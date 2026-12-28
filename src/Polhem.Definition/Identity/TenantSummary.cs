namespace Polhem.Definition.Identity
{
    /// <summary>
    /// One tenant (<c>st_tenant</c>) as a deployment operator manages it.
    /// </summary>
    /// <remarks>
    /// Accounts, grants and company lists stay within one tenant. A tenant with a head company is a group.
    /// </remarks>
    public sealed class TenantSummary
    {
        /// <summary>
        /// The longest tenant name: the width of <c>st_tenant.sys_name</c>.
        /// </summary>
        public const int TenantNameMaxLength = 50;

        /// <summary>
        /// Gets or sets the tenant id (<c>st_tenant.sys_id</c>). It follows the rules of a company id
        /// (<see cref="CompanyInfo.IsValidId"/>).
        /// </summary>
        public string TenantId { get; set; } = string.Empty;

        /// <summary>Gets or sets the tenant name.</summary>
        public string TenantName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the head company, or an empty string when the tenant's companies are no group.
        /// </summary>
        public string HeadCompanyId { get; set; } = string.Empty;

        /// <summary>Gets or sets how many companies belong to the tenant, the disabled ones included.</summary>
        public int CompanyCount { get; set; }
    }
}
