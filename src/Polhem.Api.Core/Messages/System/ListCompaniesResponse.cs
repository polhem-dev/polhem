using Polhem.Api.Contracts.System;
using Polhem.Definition.Identity;

namespace Polhem.Api.Core.Messages.System
{
    /// <summary>
    /// API response for listing the companies.
    /// </summary>
    public sealed class ListCompaniesResponse : ApiResponse, IListCompaniesResponse
    {
        /// <summary>
        /// Gets or sets the companies, enabled and disabled alike, ordered by id.
        /// </summary>
        public List<CompanySummary> Companies { get; set; } = [];

        /// <summary>
        /// Gets or sets whether the deployment is a company group.
        /// </summary>
        public bool IsGroupDeployment { get; set; }

        /// <summary>
        /// Gets or sets the head company's id; empty when the deployment is not a group.
        /// </summary>
        public string HeadCompanyId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the company databases a new company may use.
        /// </summary>
        public string[] AvailableDatabaseIds { get; set; } = [];

        /// <inheritdoc/>
        IReadOnlyList<CompanySummary> IListCompaniesResponse.Companies => Companies;

        /// <inheritdoc/>
        IReadOnlyList<string> IListCompaniesResponse.AvailableDatabaseIds => AvailableDatabaseIds;
    }
}
