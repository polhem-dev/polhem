using Polhem.Api.Contracts.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Output result for adding a company.
    /// </summary>
    public sealed class AddCompanyResult : BusinessResult, IAddCompanyResponse
    {
        /// <summary>
        /// Gets or sets the id the company is stored under.
        /// </summary>
        public string CompanyId { get; set; } = string.Empty;
    }
}
