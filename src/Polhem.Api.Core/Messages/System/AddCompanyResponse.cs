using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API response for adding a company.
    /// </summary>
    public sealed class AddCompanyResponse : ApiResponse, IAddCompanyResponse
    {
        /// <summary>
        /// Gets or sets the id the company is stored under.
        /// </summary>
        public string CompanyId { get; set; } = string.Empty;
    }
}
