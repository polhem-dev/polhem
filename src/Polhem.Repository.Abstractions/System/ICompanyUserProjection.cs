namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// Copies accounts of a group's head company into the <c>st_user</c> of companies in other databases, so that their data can
    /// join the accounts (ADR-071). Such a copy is called a projection.
    /// </summary>
    /// <remarks>
    /// A projection has the row id and the owner company of the account, its login id, name and enabled state, and
    /// <c>is_projection</c> set. It has no password. IMPORTANT: it serves to show names only. Signing in, the grants and the
    /// roles never read it, so a missing or outdated one lets nobody in and keeps nobody out.
    /// <para>
    /// A company in the head company's own database needs no projection, and neither does one whose tenant has no head company: the
    /// methods write nothing there.
    /// </para>
    /// </remarks>
    public interface ICompanyUserProjection
    {
        /// <summary>
        /// Writes the projection of an account, or brings the existing one up to date.
        /// </summary>
        /// <param name="company">
        /// The company whose data needs the names, and the database to write the projection to. The head company of its tenant
        /// has to own the account.
        /// </param>
        /// <param name="userRowId">The account's row id.</param>
        /// <returns><c>true</c> when something was written; <c>false</c> when nothing differed or the head company does not own the account.</returns>
        /// <exception cref="InvalidOperationException">The database holds a row with the account's row id that is no projection.</exception>
        bool Upsert(CompanyDatabase company, Guid userRowId);

        /// <summary>
        /// Brings the projection of an account up to date where there is one.
        /// </summary>
        /// <param name="company">A company of the same tenant and the database that may hold the projection.</param>
        /// <param name="userRowId">The account's row id.</param>
        /// <returns><c>true</c> when something was written.</returns>
        bool Refresh(CompanyDatabase company, Guid userRowId);

        /// <summary>
        /// Writes the projections a company needs from the head company's accounts: one for each account granted to it, and
        /// every other one its database already holds.
        /// </summary>
        /// <param name="company">The company and its database.</param>
        /// <returns>The number of projections written.</returns>
        /// <remarks>
        /// A projection is never deleted: one whose grant is gone still names the person in the company's older data.
        /// </remarks>
        /// <exception cref="InvalidOperationException">The database holds a row with the row id of an account that is no projection.</exception>
        int Rebuild(CompanyDatabase company);
    }
}
