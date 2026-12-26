using System.Data;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Definition;
using Polhem.Definition.Forms;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Business.Form
{
    /// <summary>
    /// Checks the account an employee is linked to (<c>st_employee.user_rowid</c>) when a save sets it.
    /// </summary>
    /// <remarks>
    /// The link decides the account's own and department record scope, so it may name only an account that can enter
    /// the company: one the company owns, or one the group's head company granted to it. An account is linked to at most one employee of the company. A link that is stored already is not checked again:
    /// an employee linked before this check existed can still be edited.
    /// <para>
    /// The table has no unique index on the column, so two saves at the same moment can still link one account twice.
    /// </para>
    /// </remarks>
    internal static class EmployeeAccountLink
    {
        private const string EmployeeTable = "st_employee";
        private const string UserRowIdField = "user_rowid";

        /// <summary>Checks every link a save adds or changes.</summary>
        /// <param name="services">Resolves the company and its repositories.</param>
        /// <param name="companyId">The company the save runs in.</param>
        /// <param name="schema">The form being saved. A form without the employee table is not checked.</param>
        /// <param name="dataSet">The data set about to be persisted.</param>
        /// <exception cref="UserMessageException">An account cannot enter the company, or is linked to another employee.</exception>
        internal static void Check(IServiceProvider services, string? companyId, FormSchema schema, DataSet dataSet)
        {
            var links = (schema.Tables ?? Enumerable.Empty<FormTable>())
                .Where(table => StringUtilities.IsEquals(AccountTableGuard.WrittenTableName(table), EmployeeTable) && dataSet.Tables.Contains(table.TableName))
                .Select(table => dataSet.Tables[table.TableName]!)
                .Where(table => table.Columns.Contains(UserRowIdField) && table.Columns.Contains(SysFields.RowId))
                .SelectMany(table => table.Rows.Cast<DataRow>())
                .Where(row => row.RowState is DataRowState.Added or DataRowState.Modified)
                .Select(row => (EmployeeRowId: ValueUtilities.CGuid(row[SysFields.RowId]), UserRowId: ValueUtilities.CGuid(row[UserRowIdField])))
                .Where(link => link.UserRowId != Guid.Empty)
                .ToList();
            if (links.Count == 0) { return; }

            var company = string.IsNullOrEmpty(companyId) ? null : services.GetRequiredService<ICompanyInfoService>().Get(companyId);
            if (company is null) { throw UnknownAccount(); }
            var factory = services.GetRequiredService<IRepositoryFactory>();
            var employees = factory.Create<IEmployeeRepository>();
            var users = factory.Create<ICompanyUserRepository>();

            var linked = new HashSet<Guid>();
            foreach (var (employeeRowId, userRowId) in links)
            {
                var stored = employees.ListRowIdsByUser(company.CompanyDatabaseId, company.CompanyId, userRowId);
                if (stored.Contains(employeeRowId)) { continue; }

                var account = users.FindAccount(company.CompanyDatabaseId, company.CompanyId, userRowId);
                if (account is null) { throw UnknownAccount(); }
                if (stored.Count > 0 || !linked.Add(userRowId))
                {
                    throw new UserMessageException(PolhemMessages.EmployeeUserLinked,
                        "The login account '{0}' is already linked to another employee.", account.UserId);
                }
            }
        }

        private static UserMessageException UnknownAccount()
            => new(PolhemMessages.EmployeeUserUnknown, "The selected login account cannot enter this company.");
    }
}
