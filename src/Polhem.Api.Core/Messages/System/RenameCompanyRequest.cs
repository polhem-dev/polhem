using Polhem.Api.Contracts.System;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API request for renaming a company.
    /// </summary>
    public sealed class RenameCompanyRequest : ApiRequest, IRenameCompanyRequest
    {
        /// <summary>
        /// Gets or sets the company's id.
        /// </summary>
        public string CompanyId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the new name.
        /// </summary>
        public string CompanyName { get; set; } = string.Empty;
    }
}
