using Polhem.Definition.Identity;

namespace Polhem.Api.Contracts.System
{
    /// <summary>
    /// Contract interface for the response of listing the companies.
    /// </summary>
    public interface IListCompaniesResponse
    {
        /// <summary>
        /// Gets the companies, enabled and disabled alike, ordered by id.
        /// </summary>
        IReadOnlyList<CompanySummary> Companies { get; }

        /// <summary>
        /// Gets whether the deployment serves several tenants.
        /// </summary>
        bool IsMultiTenant { get; }

        /// <summary>
        /// Gets the company databases a new company may use.
        /// </summary>
        IReadOnlyList<string> AvailableDatabaseIds { get; }
    }
}
