namespace Polhem.Definition.Identity
{
    /// <summary>
    /// One company as a deployment operator manages it, enabled or not.
    /// </summary>
    /// <remarks>
    /// Unlike <see cref="CompanyInfo"/>, which a session works with, it says whether the company is enabled and carries
    /// none of the company's own configuration.
    /// </remarks>
    public sealed class CompanySummary
    {
        /// <summary>Gets or sets the company id (<c>st_company.sys_id</c>).</summary>
        public string CompanyId { get; set; } = string.Empty;

        /// <summary>Gets or sets the company name.</summary>
        public string CompanyName { get; set; } = string.Empty;

        /// <summary>Gets or sets the database item the company's data lives in.</summary>
        public string CompanyDatabaseId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets whether the company is enabled. Nobody can sign in to a disabled company.
        /// </summary>
        public bool Enabled { get; set; }

        /// <summary>
        /// Gets or sets whether this is the head company of a group deployment.
        /// </summary>
        public bool IsHeadCompany { get; set; }
    }
}
