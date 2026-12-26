namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the response of adding a company.
    /// </summary>
    public interface IAddCompanyResponse
    {
        /// <summary>
        /// Gets the id the company is stored under.
        /// </summary>
        string CompanyId { get; }
    }
}
