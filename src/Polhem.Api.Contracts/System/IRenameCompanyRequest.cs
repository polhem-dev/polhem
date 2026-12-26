namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of renaming a company.
    /// </summary>
    public interface IRenameCompanyRequest
    {
        /// <summary>
        /// Gets the company's id.
        /// </summary>
        string CompanyId { get; }

        /// <summary>
        /// Gets the new name.
        /// </summary>
        string CompanyName { get; }
    }
}
