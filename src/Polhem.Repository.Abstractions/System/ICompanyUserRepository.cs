namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// Reads the accounts of a company database's <c>st_user</c> as one company sees them. Lives in a company
    /// database, so methods take the company database id explicitly.
    /// </summary>
    /// <remarks>
    /// IMPORTANT: a company database may hold several unrelated companies, so every read is confined to one
    /// company. The only accounts of another owner a company sees are the accounts of its group's head company granted to
    /// it. They and their grants are read from the head company's database, which may be another one than the company's; in a
    /// deployment that is no group the rows of <c>st_user_access</c> count for nothing.
    /// <para>
    /// No method reads a projection, the copy of a head-company account in another database
    /// (<see cref="ICompanyUserProjection"/>). A method that takes a row id and no company therefore needs the database of the
    /// company that owns the account (<see cref="CompanyUserRow.OwnerCompanyId"/>); elsewhere it finds nothing.
    /// </para>
    /// </remarks>
    public interface ICompanyUserRepository
    {
        /// <summary>
        /// Lists the accounts the company works with: the accounts it owns, and the accounts of the head company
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

        /// <summary>
        /// Finds the account that signs in to the company with a login id: an account the company owns, or the
        /// account of the head company with an enabled grant to it in <c>st_user_access</c>.
        /// </summary>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="companyId">The company being signed in to.</param>
        /// <param name="userId">The login id (<c>sys_id</c>).</param>
        /// <returns>
        /// The account, or <c>null</c> when none matches.
        /// </returns>
        /// <remarks>
        /// The company's own accounts are looked up first, and the head company's database is asked only when none matches.
        /// Keeping login ids unique within one company is the task of the write paths that create accounts and grants
        /// (<see cref="ICompanyUserAccessRepository.ChangeGrants"/>), not of an index. When a company has an account of its
        /// own with the login id of one granted to it, only its own one is found, by row id as well.
        /// <para>
        /// A disabled account is returned with <see cref="CompanyUserRow.Enabled"/> false; the caller decides what a
        /// disabled account may still do.
        /// </para>
        /// </remarks>
        CompanyUserRow? FindAccount(string databaseId, string companyId, string userId);

        /// <summary>
        /// Finds an account by row id, confined like <see cref="FindAccount(string, string, string)"/> to the
        /// accounts the company owns and the accounts with an enabled grant to it.
        /// </summary>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="companyId">The company the account works in.</param>
        /// <param name="userRowId">The account's row id (<c>sys_rowid</c>).</param>
        /// <returns>The account, or <c>null</c> when the company cannot see it.</returns>
        CompanyUserRow? FindAccount(string databaseId, string companyId, Guid userRowId);

        /// <summary>
        /// Verifies a password against an account's stored hash, and rehashes it when the stored hash is weaker than
        /// the current settings.
        /// </summary>
        /// <param name="databaseId">The database of the company that owns the account.</param>
        /// <param name="userRowId">The account's row id; <see cref="Guid.Empty"/> stands for an unknown account.</param>
        /// <param name="password">The password to verify.</param>
        /// <param name="sessionStamp">
        /// The stamp of the password now stored (<see cref="CompanyUserRow.SessionStamp"/>), after a rehash; an empty
        /// string when the password does not match.
        /// </param>
        /// <returns><c>true</c> when the password matches.</returns>
        /// <remarks>
        /// An unknown account, or one with no password set, still runs a key derivation at the current iteration
        /// count, so the two failures take about as long as a wrong password.
        /// </remarks>
        bool VerifyPassword(string databaseId, Guid userRowId, string password, out string sessionStamp);

        /// <summary>
        /// Stores a new password on an account the company owns, without checking the current one.
        /// </summary>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="ownerCompanyId">The company that must own the account.</param>
        /// <param name="userRowId">The account's row id.</param>
        /// <param name="passwordHash">The hash of the new password; never the password itself.</param>
        /// <returns>
        /// <c>false</c> when the company owns no such account or the row is a projection; nothing is changed then.
        /// </returns>
        bool ResetPassword(string databaseId, string ownerCompanyId, Guid userRowId, string passwordHash);

        /// <summary>
        /// Replaces the password of an enabled account whose current password was just verified.
        /// </summary>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="ownerCompanyId">The company that must own the account.</param>
        /// <param name="userRowId">The account's row id.</param>
        /// <param name="verifiedStamp">The stamp <see cref="VerifyPassword"/> returned for the current password.</param>
        /// <param name="passwordHash">The hash of the new password; never the password itself.</param>
        /// <returns>
        /// <c>false</c> when the stored password is no longer the verified one, the account is disabled or not the
        /// company's, or the row is a projection; nothing is changed then.
        /// </returns>
        bool ChangePassword(string databaseId, string ownerCompanyId, Guid userRowId, string verifiedStamp, string passwordHash);

        /// <summary>
        /// Reads an account's time zone and culture.
        /// </summary>
        /// <param name="databaseId">The database of the company that owns the account.</param>
        /// <param name="userRowId">The account's row id.</param>
        /// <returns>The values, empty where the account sets none or does not exist.</returns>
        UserLocale GetLocale(string databaseId, Guid userRowId);

        /// <summary>
        /// Reads an account's login id by row id, for showing a stored row id to a person.
        /// </summary>
        /// <param name="databaseId">The database of the company that owns the account.</param>
        /// <param name="userRowId">The account's row id.</param>
        /// <returns>The login id, or an empty string when there is no such account.</returns>
        /// <remarks>
        /// The read is not confined to a company: it only names the account a row id the company already stores
        /// points to.
        /// </remarks>
        string GetUserId(string databaseId, Guid userRowId);
    }
}
