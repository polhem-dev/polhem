namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// Reads and writes the grants that let accounts of a group's head company enter its other companies
    /// (<c>st_user_access</c>, ADR-071).
    /// </summary>
    /// <remarks>
    /// Every grant is in the head company's database, next to the accounts it is about, also one to a company whose data is in
    /// another database; the roles are in the company's own. Which company is the head company is read from the tenant
    /// (<c>st_tenant.head_company_id</c>) each time; one that a caller names is checked against it. For a company that is in no
    /// group, or while the head company is disabled, a read answers nothing, whatever the table holds, and changing a grant
    /// throws <see cref="InvalidOperationException"/>.
    /// <para>
    /// IMPORTANT: this repository does not know who is asking. The caller checks that the session is in the head company
    /// before it changes grants, and in the company itself before it turns one of them on or off.
    /// </para>
    /// </remarks>
    public interface ICompanyUserAccessRepository
    {
        /// <summary>
        /// Lists the companies a head-company account was granted access to, those that disabled the grant included.
        /// </summary>
        /// <param name="headCompanyId">The head company that owns the account.</param>
        /// <param name="userRowId">The account's row id.</param>
        /// <returns>
        /// The grants ordered by company id; empty when the company leads no group or does not own the account. A grant that
        /// names a company of another tenant is listed as well, so that it can be removed; it opens nothing.
        /// </returns>
        IReadOnlyList<CompanyGrantRow> ListGrants(string headCompanyId, Guid userRowId);

        /// <summary>
        /// Adds and deletes grants of a head-company account. The grants are stored together or not at all.
        /// </summary>
        /// <param name="headCompanyId">The head company that owns the account.</param>
        /// <param name="userRowId">The account's row id.</param>
        /// <param name="addedCompanies">The companies to let the account into; each must be in the head company's tenant.</param>
        /// <param name="removedCompanies">The companies to shut the account out of.</param>
        /// <returns>What was written, or why nothing was.</returns>
        /// <remarks>
        /// A company that already has a grant is left as it is, so adding it again does not undo that the company disabled
        /// it. A new grant starts without roles, and a deleted one takes the account's roles in that company with it.
        /// <para>
        /// IMPORTANT: no transaction covers two databases. For a company in another database than the head company's, a new
        /// grant is stored last: roles left there are deleted and the account's projection is written first
        /// (<see cref="ICompanyUserProjection"/>), and when either fails no grant is stored. A deleted grant is the other way
        /// round: the roles stay until the caller has ended the sessions and calls <see cref="DeleteRoles"/> for each of
        /// <see cref="CompanyGrantChange.RolesToDelete"/>.
        /// </para>
        /// <para>
        /// In the head company's database, the login id check and the insert hold a lock that creating an account there also
        /// takes, so the two cannot pass each other. An account created in another database can; the company's own account
        /// then wins (<see cref="ICompanyUserRepository.FindAccount(string, string, string)"/>).
        /// </para>
        /// <para>
        /// When the tenant changes while new grants are being stored, they are deleted again
        /// (<see cref="CompanyGrantChange.TakenBack"/>); the deleted grants of the call stay deleted.
        /// </para>
        /// </remarks>
        CompanyGrantChange ChangeGrants(string headCompanyId, Guid userRowId,
            IReadOnlyCollection<CompanyDatabase> addedCompanies, IReadOnlyCollection<CompanyDatabase> removedCompanies);

        /// <summary>
        /// Deletes the roles an account holds in a company it was shut out of.
        /// </summary>
        /// <param name="company">The company, other than the head company, and its database.</param>
        /// <param name="userRowId">The account's row id.</param>
        /// <remarks>
        /// The roles give nothing without a grant. When this fails, a later grant to the company deletes them before it is
        /// stored.
        /// </remarks>
        void DeleteRoles(CompanyDatabase company, Guid userRowId);

        /// <summary>
        /// Lists the head-company accounts granted to a company with the roles they hold there, those whose grant the company
        /// disabled included.
        /// </summary>
        /// <param name="databaseId">The database of the company, which holds the roles.</param>
        /// <param name="companyId">The company the accounts were granted to.</param>
        /// <returns>The accounts ordered by login id.</returns>
        IReadOnlyList<GroupAccountRow> ListGroupAccounts(string databaseId, string companyId);

        /// <summary>
        /// Turns a grant to a company on or off.
        /// </summary>
        /// <param name="companyId">The company the grant opens.</param>
        /// <param name="userRowId">The account's row id.</param>
        /// <param name="enabled">Whether the company accepts the grant.</param>
        /// <returns><c>false</c> when the company has no such grant.</returns>
        bool SetGrantEnabled(string companyId, Guid userRowId, bool enabled);
    }
}
