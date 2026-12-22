using Polhem.Definition.Organization;

namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// Data access for a company's employee table (<c>st_employee</c>). Lives in a company database,
    /// so methods take the company database id explicitly (resolved by the caller via the
    /// company-DB router).
    /// </summary>
    public interface IEmployeeRepository
    {
        /// <summary>
        /// Reads the employee linked to the given user (<c>user_rowid</c>) from the company database,
        /// or <c>null</c> when the user has no employee record there.
        /// </summary>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="companyId">The company whose rows are read; a company database may hold several companies.</param>
        /// <param name="userRowId">The user row id (common <c>st_user.sys_rowid</c>).</param>
        EmployeeRow? GetByUserRowId(string databaseId, string companyId, Guid userRowId);

        /// <summary>
        /// Lists the row ids of the employees of a company linked to the given user. A company links an account to at
        /// most one employee, which the save of an employee checks with this list.
        /// </summary>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="companyId">The company whose rows are read; a company database may hold several companies.</param>
        /// <param name="userRowId">The user row id (<c>st_user.sys_rowid</c>).</param>
        /// <returns>The row ids, empty when no employee is linked.</returns>
        IReadOnlyList<Guid> ListRowIdsByUser(string databaseId, string companyId, Guid userRowId);
    }
}
