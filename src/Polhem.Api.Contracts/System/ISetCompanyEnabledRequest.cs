namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the request of enabling or disabling a company.
    /// </summary>
    public interface ISetCompanyEnabledRequest
    {
        /// <summary>
        /// Gets the company's id.
        /// </summary>
        string CompanyId { get; }

        /// <summary>
        /// Gets whether users can sign in to the company from now on.
        /// </summary>
        bool Enabled { get; }
    }
}
