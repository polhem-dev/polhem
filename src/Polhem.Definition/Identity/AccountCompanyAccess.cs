namespace Polhem.Definition.Identity
{
    /// <summary>
    /// One company of the group and whether an account of the head company may enter it.
    /// </summary>
    /// <remarks>
    /// It is what the head company sees of another company here: none of that company's own data, the account's roles there
    /// included.
    /// </remarks>
    public sealed class AccountCompanyAccess
    {
        /// <summary>Gets or sets the company id (<c>st_company.sys_id</c>).</summary>
        public string CompanyId { get; set; } = string.Empty;

        /// <summary>Gets or sets the company name.</summary>
        public string CompanyName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets whether this is the head company, which owns the account and which the account can always enter.
        /// </summary>
        public bool IsHeadCompany { get; set; }

        /// <summary>Gets or sets whether the account has a grant to the company.</summary>
        public bool Granted { get; set; }

        /// <summary>
        /// Gets or sets whether the company accepts the grant. Only the company itself turns this on or off.
        /// </summary>
        public bool Enabled { get; set; }
    }
}
