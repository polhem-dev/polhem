namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// One company a head-company account was granted access to, read from <c>st_user_access</c>.
    /// </summary>
    public sealed class CompanyGrantRow
    {
        /// <summary>
        /// Initializes a new <see cref="CompanyGrantRow"/>.
        /// </summary>
        /// <param name="companyId">The company the grant opens (<c>sys_company_id</c>).</param>
        /// <param name="enabled">Whether the company still accepts the grant.</param>
        public CompanyGrantRow(string companyId, bool enabled)
        {
            CompanyId = companyId;
            Enabled = enabled;
        }

        /// <summary>Gets the company the grant opens (<c>sys_company_id</c>).</summary>
        public string CompanyId { get; }

        /// <summary>Gets whether the company still accepts the grant; a company turns it off without deleting it.</summary>
        public bool Enabled { get; }
    }
}
