namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// Reads the accounts of a company database's <c>st_user</c> as one company sees them. Lives in a company
    /// database, so methods take the company database id explicitly.
    /// </summary>
    /// <remarks>
    /// IMPORTANT: a company database may hold several unrelated companies, so every read is confined to one
    /// company. The only accounts of another owner a company sees are the group accounts granted to it.
    /// </remarks>
    public interface ICompanyUserRepository
    {
        /// <summary>
        /// Lists the accounts the company works with: the accounts it owns, and the accounts of other companies
        /// with an enabled grant to it in <c>st_user_access</c>. This is the list for user pickers and for
        /// showing who created a record.
        /// </summary>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="companyId">The current company.</param>
        /// <returns>The accounts, ordered by login id and then by owner company.</returns>
        /// <remarks>
        /// A disabled account is listed with <see cref="CompanyUserRow.Enabled"/> false: it can no longer sign in,
        /// but its name still identifies the records it wrote.
        /// </remarks>
        IReadOnlyList<CompanyUserRow> ListAccessible(string databaseId, string companyId);

        /// <summary>
        /// Lists only the accounts the company owns, without the accounts granted to it. This is the list for
        /// account maintenance, since only the owner company manages an account.
        /// </summary>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="companyId">The current company.</param>
        /// <returns>The accounts, ordered by login id.</returns>
        IReadOnlyList<CompanyUserRow> ListOwned(string databaseId, string companyId);
    }
}
