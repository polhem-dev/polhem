namespace Polhem.Definition.Identity
{
    /// <summary>
    /// A company's id and name, for choosing one from a list.
    /// </summary>
    /// <remarks>
    /// Unlike <see cref="CompanyInfo"/> it says nothing about where the company's data lives or how it is configured.
    /// </remarks>
    public sealed class CompanyListItem
    {
        /// <summary>Gets or sets the company id (<c>st_company.sys_id</c>).</summary>
        public string CompanyId { get; set; } = string.Empty;

        /// <summary>Gets or sets the company name.</summary>
        public string CompanyName { get; set; } = string.Empty;
    }
}
