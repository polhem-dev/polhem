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
        /// </remarks>
        private Action<DbTransaction>? BuildLoginIdCheck(DbAccess dbAccess, FormTable masterTable, DataSet dataSet)
        {
            if (!IsCompanyForm || !StringUtilities.IsEquals(DbTableNameOf(masterTable), GroupAccountGrants.UserTable)) { return null; }
            if (GroupAccountGrants.HeadCompanyOf(Context) is not { } headCompanyId
                || string.Equals(headCompanyId, CompanyId, StringComparison.OrdinalIgnoreCase)
                || dataSet.Tables[masterTable.TableName] is not { } table || !table.Columns.Contains(SysFields.Id))
            {
                return null;
            }

            string[] userIds = [.. table.Rows.Cast<DataRow>()
                .Where(row => row.RowState == DataRowState.Added)
                .Select(row => ValueUtilities.CStr(row[SysFields.Id]).Trim())];
            if (userIds.Length == 0) { return null; }

            var dbType = dbAccess.DatabaseType;
            long? lockRow = GroupAccountGrants.ReadLockRow(dbAccess, dbType, headCompanyId);
            return transaction =>
            {
                GroupAccountGrants.Lock(dbAccess, dbType, lockRow, transaction);
                foreach (string userId in userIds)
                {
                    if (GroupAccountGrants.IsGrantedLoginId(dbAccess, dbType, CompanyId, userId, Guid.Empty, transaction))
                        throw new UserMessageException(PolhemMessages.UserIdDuplicated, "The login id '{0}' is already taken.", userId);
                }
            };
        }

        private static string DbTableNameOf(FormTable table)
            => StringUtilities.IsEmpty(table.DbTableName) ? table.TableName : table.DbTableName;
    }
}
