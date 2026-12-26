namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// Reads and writes the grants that let accounts of a group's head company enter its other companies
    /// (<c>st_user_access</c>, ADR-071).
    /// </summary>
    /// <remarks>
    /// Grants exist only in a company group whose companies share one database
    /// (<see cref="Polhem.Definition.Identity.GroupDeployment"/>). Anywhere else a read answers nothing, whatever the table
    /// holds, and a write throws <see cref="InvalidOperationException"/>. The head company is taken from the deployment's
    /// settings and never from the caller.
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
        /// <param name="databaseId">The company database id.</param>
        /// <param name="userRowId">The account's row id.</param>
        /// <returns>The grants ordered by company id; empty when the head company does not own the account.</returns>
        IReadOnlyList<CompanyGrantRow> ListGrants(string databaseId, Guid userRowId);

        /// <summary>
        /// Adds and deletes grants of a head-company account in one transaction.
        /// </summary>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="userRowId">The account's row id.</param>
        /// <param name="addedCompanyIds">The companies to let the account into.</param>
        /// <param name="removedCompanyIds">The companies to shut the account out of.</param>
        /// <returns>What was written, or why nothing was.</returns>
        /// <remarks>
        /// A company that already has a grant is left as it is, so adding it again does not undo that the company disabled
        /// it. A new grant starts without roles, and a deleted one takes the account's roles in that company with it.
        /// <para>
        /// The login id check and the insert hold a lock that creating an account in the company also takes, so the two
        /// cannot pass each other.
        /// </para>
        /// </remarks>
        CompanyGrantChange ChangeGrants(string databaseId, Guid userRowId,
            IReadOnlyCollection<string> addedCompanyIds, IReadOnlyCollection<string> removedCompanyIds);

        /// <summary>
        /// Lists the head-company accounts granted to a company with the roles they hold there, those whose grant the company
        /// disabled included.
        /// </summary>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="companyId">The company the accounts were granted to.</param>
        /// <returns>The accounts ordered by login id.</returns>
        IReadOnlyList<GroupAccountRow> ListGroupAccounts(string databaseId, string companyId);

        /// <summary>
        /// Turns a grant to a company on or off.
        /// </summary>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="companyId">The company the grant opens.</param>
        /// <param name="userRowId">The account's row id.</param>
        /// <param name="enabled">Whether the company accepts the grant.</param>
        /// <returns><c>false</c> when the company has no such grant.</returns>
        bool SetGrantEnabled(string databaseId, string companyId, Guid userRowId, bool enabled);
    }
}
