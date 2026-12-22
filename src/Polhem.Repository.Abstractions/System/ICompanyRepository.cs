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
        /// Gets the company by its business id (<c>st_company.sys_id</c>); returns
        /// <c>null</c> when no row matches. Disabled companies are still returned —
        /// callers (e.g. permission checks) decide whether the <c>enabled</c> flag
        /// matters.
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
    }
}
