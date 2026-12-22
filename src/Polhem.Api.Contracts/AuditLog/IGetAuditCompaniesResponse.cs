using Polhem.Definition.Identity;

namespace Polhem.Api.Contracts.AuditLog
{
    /// <summary>
    /// Contract interface for the response with the companies whose logs can be read.
    /// </summary>
    public interface IGetAuditCompaniesResponse
    {
        /// <summary>
        /// Gets the companies, enabled and disabled alike, ordered by id.
        /// </summary>
        IReadOnlyList<CompanyListItem> Companies { get; }
    }
}
