using System.Data;
using Polhem.Business.Permission;
using Polhem.Core;
using Polhem.Definition.Forms;

namespace Polhem.Business.Form
{
    /// <summary>
    /// Keeps the account table (<c>st_user</c>) from being written by a form whose business object does not hold the rules
    /// of an account.
    /// </summary>
    /// <remarks>
    /// Those rules are in <see cref="UserBusinessObject"/>. A form of the deployment's own over the table would otherwise
    /// delete accounts, change login ids and disable an account while its sessions go on, with nothing to show for it.
    /// </remarks>
    internal static class AccountTableGuard
    {
        /// <summary>The account table.</summary>
        internal const string TableName = "st_user";

        /// <summary>Refuses a save that carries changed account rows.</summary>
        /// <param name="businessObject">The business object that saves.</param>
        /// <param name="schema">The form being saved.</param>
        /// <param name="dataSet">The data set to be saved.</param>
        /// <exception cref="InvalidOperationException">The business object is not an account form's.</exception>
        internal static void CheckSave(FormBusinessObject businessObject, FormSchema schema, DataSet dataSet)
        {
            if (UnguardedTables(businessObject, schema).Any(table => dataSet.Tables.Contains(table.TableName)
                && dataSet.Tables[table.TableName]!.Rows.Cast<DataRow>().Any(row => row.RowState != DataRowState.Unchanged)))
            {
                throw Refused(schema);
            }
        }

        /// <summary>Refuses a delete that would remove account rows.</summary>
        /// <param name="businessObject">The business object that deletes.</param>
        /// <param name="schema">The form the record belongs to.</param>
        /// <exception cref="InvalidOperationException">The business object is not an account form's.</exception>
        internal static void CheckDelete(FormBusinessObject businessObject, FormSchema schema)
        {
            if (UnguardedTables(businessObject, schema).Any()) { throw Refused(schema); }
        }

        /// <summary>Gets the database table a form table is written to: its own name when it declares no other.</summary>
        /// <param name="table">The form table.</param>
        internal static string WrittenTableName(FormTable table)
            => string.IsNullOrWhiteSpace(table.DbTableName) ? table.TableName : table.DbTableName;

        // The rules read the master row, so accounts as a detail table are unguarded even under an account form.
        private static IEnumerable<FormTable> UnguardedTables(FormBusinessObject businessObject, FormSchema schema)
            => (schema.Tables ?? Enumerable.Empty<FormTable>())
                .Where(table => StringUtilities.IsEquals(WrittenTableName(table), TableName)
                    && !(businessObject is UserBusinessObject && ReferenceEquals(table, schema.MasterTable)));

        // A mistake in the deployment's definitions, not of the user, so the text goes to the log and not to the client.
        private static InvalidOperationException Refused(FormSchema schema)
            => new($"Form '{schema.ProgId}' writes '{TableName}', which only a form may do that has it as the master table "
                + $"and a business object derived from {nameof(UserBusinessObject)}.");
    }
}
