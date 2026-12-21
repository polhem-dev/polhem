namespace Polhem.Definition.Identity
{
    /// <summary>
    /// Resolves the current user's record-scope identity (<see cref="EmployeeContext"/>) by linking the account in the
    /// company database's <c>st_user</c> to its <c>st_employee</c> record in the same database. Invoked once at sign-in
    /// and on session rebuild; the result is snapshotted onto the session.
    /// </summary>
    public interface IEmployeeContextResolver
    {
        /// <summary>
        /// Resolves the account's <see cref="EmployeeContext"/> within the given company. Returns
        /// <see cref="EmployeeContext.Empty"/> when <paramref name="userRowId"/> is empty, and a context with an empty
        /// employee and department when the account has no linked employee in the company.
        /// </summary>
        /// <param name="userRowId">The account's row id (<c>st_user.sys_rowid</c>).</param>
        /// <param name="databaseId">The company database id (where <c>st_employee</c> lives).</param>
        /// <param name="companyId">The company whose employee is resolved; a company database may hold several companies.</param>
        EmployeeContext Resolve(Guid userRowId, string databaseId, string companyId);
    }
}
