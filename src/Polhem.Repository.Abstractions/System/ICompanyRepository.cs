using Polhem.Definition.Identity;

namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// Data access interface for company master records (<c>st_company</c>).
    /// </summary>
    /// <remarks>
    /// Used by <see cref="ICompanyInfoService"/> to fall back to the database when the
    /// in-memory cache misses. The returned <see cref="CompanyInfo"/> is the same
    /// shape that <c>Login</c> hands back to clients.
    /// </remarks>
    public interface ICompanyRepository
    {
        /// <summary>
        /// Gets the enabled company by its business id (<c>st_company.sys_id</c>); returns <c>null</c> when no row
        /// matches or the company is disabled, so to sign-in a disabled company looks like one that does not exist.
        /// </summary>
        /// <param name="companyId">The company business id.</param>
        CompanyInfo? GetById(string companyId);

        /// <summary>
        /// Returns every company recorded in the common database <paramref name="databaseId"/>, enabled or not, with
        /// the database item its data lives in.
        /// </summary>
        /// <param name="databaseId">A database item of the common category.</param>
        IReadOnlyList<CompanyDatabase> GetCompanyDatabases(string databaseId);

        /// <summary>
        /// Returns the id and name of every company, enabled or not, ordered by id.
        /// </summary>
        IReadOnlyList<CompanyListItem> GetCompanies();

        /// <summary>
        /// Returns every company, enabled or not, with what an operator manages about it, ordered by id.
        /// </summary>
        IReadOnlyList<CompanySummary> GetCompanySummaries();

        /// <summary>
        /// Changes a company's name and announces the change to the other servers.
        /// </summary>
        /// <param name="companyId">The company id.</param>
        /// <param name="companyName">The new name.</param>
        /// <returns><c>true</c> when the company exists; otherwise, <c>false</c>.</returns>
        bool SetName(string companyId, string companyName);

        /// <summary>
        /// Enables or disables a company and announces the change to the other servers.
        /// </summary>
        /// <param name="companyId">The company id.</param>
        /// <param name="enabled">Whether the company is enabled.</param>
        /// <returns><c>true</c> when the company exists; otherwise, <c>false</c>.</returns>
        /// <remarks>
        /// Sessions of the company are not ended here; see <see cref="ISessionRepository.DeleteCompanySessions"/>.
        /// </remarks>
        bool SetEnabled(string companyId, bool enabled);
    }
}
