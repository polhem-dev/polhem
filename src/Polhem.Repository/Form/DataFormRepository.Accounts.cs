using System.Data;
using System.Data.Common;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Forms;
using Polhem.Definition.Language;
using Polhem.Repository.System;

namespace Polhem.Repository.Form
{
    /// <summary>
    /// Keeping login ids unique in a company when a form adds accounts to it.
    /// </summary>
    public partial class DataFormRepository
    {
        /// <summary>
        /// Builds the check that runs in the transaction of a save that adds accounts to a company of a group, or
        /// <c>null</c> when the save adds none.
        /// </summary>
        /// <param name="dbAccess">The database access the save uses.</param>
        /// <param name="masterTable">The form's master table.</param>
        /// <param name="dataSet">The data to save.</param>
        /// <remarks>
        /// IMPORTANT: the business object has already looked for the login id, but the head company can grant an account with
        /// the same one between that and the insert. No index covers the pair (ADR-071), so the lock and this check do. The
        /// head company itself gets no grants, so its own accounts need no check.
        /// <para>
        /// For a company in another database than the head company's the check runs here, before the transaction, and without
        /// the lock: waiting for the head company's lock while holding this database's could deadlock across the two, which
        /// neither notices. A grant that passes it loses to the account created here (<see cref="CompanyUserRepository"/>).
        /// </para>
        /// </remarks>
        private Action<DbTransaction>? BuildLoginIdCheck(DbAccess dbAccess, FormTable masterTable, DataSet dataSet)
        {
            if (!IsCompanyForm || !StringUtilities.IsEquals(DbTableNameOf(masterTable), GroupAccountGrants.UserTable)) { return null; }
            if (GroupAccountGrants.HeadForUniqueness(Context, CompanyId) is not { } head
                || string.Equals(head.CompanyId, CompanyId, StringComparison.OrdinalIgnoreCase)
                || dataSet.Tables[masterTable.TableName] is not { } table || !table.Columns.Contains(SysFields.Id))
            {
                return null;
            }

            DataRow[] added = [.. table.Rows.Cast<DataRow>().Where(row => row.RowState == DataRowState.Added)];
            string[] userIds = [.. added.Select(row => ValueUtilities.CStr(row[SysFields.Id]).Trim())];
            if (userIds.Length == 0) { return null; }

            if (!GroupAccountGrants.IsSameDatabase(head.DatabaseId, DatabaseId))
            {
                var headAccess = Context.DbAccessFactory.Create(head.DatabaseId);
                RequireNotGranted(headAccess, head.CompanyId, userIds, null);
                RequireOwnRowIds(headAccess, head.CompanyId, added);
                return null;
            }

            long? lockRow = GroupAccountGrants.ReadLockRow(dbAccess, dbAccess.DatabaseType, head.CompanyId);
            return transaction =>
            {
                GroupAccountGrants.Lock(dbAccess, dbAccess.DatabaseType, lockRow, transaction);
                RequireNotGranted(dbAccess, head.CompanyId, userIds, transaction);
            };
        }

        private void RequireNotGranted(DbAccess headAccess, string headCompanyId, string[] userIds, DbTransaction? transaction)
        {
            string? taken = Array.Find(userIds, userId => GroupAccountGrants.IsGrantedLoginId(
                headAccess, headAccess.DatabaseType, headCompanyId, CompanyId, userId, Guid.Empty, transaction));
            if (taken is not null)
                throw new UserMessageException(PolhemMessages.UserIdDuplicated, "The login id '{0}' is already taken.", taken);
        }

        // The caller chooses the row id. One of a head-company account would take the place its projection needs, and the account
        // could then be granted to no company in this database. In one database the unique index refuses it.
        private static void RequireOwnRowIds(DbAccess headAccess, string headCompanyId, DataRow[] added)
        {
            if (added.Any(row => row.Table.Columns.Contains(SysFields.RowId)
                && ValueUtilities.CGuid(row[SysFields.RowId]) is var rowId && rowId != Guid.Empty
                && GroupAccountGrants.IsHeadAccount(headAccess, headCompanyId, rowId)))
            {
                throw new InvalidOperationException("The row id of the new account is already in use.");
            }
        }

        private static string DbTableNameOf(FormTable table)
            => StringUtilities.IsEmpty(table.DbTableName) ? table.TableName : table.DbTableName;
    }
}
