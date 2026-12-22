using Polhem.Api.Contracts.AuditLog;
using Polhem.Definition.Identity;

namespace Polhem.Api.Core.Messages.AuditLog
{
    /// <summary>
    /// API response with the companies whose logs a deployment operator can read.
    /// </summary>
    public sealed class GetAuditCompaniesResponse : ApiResponse, IGetAuditCompaniesResponse
    {
        /// <summary>
        /// Gets or sets the companies, enabled and disabled alike, ordered by id.
        /// </summary>
        public List<CompanyListItem> Companies { get; set; } = [];

        /// <inheritdoc/>
        IReadOnlyList<CompanyListItem> IGetAuditCompaniesResponse.Companies => Companies;
    }
}
