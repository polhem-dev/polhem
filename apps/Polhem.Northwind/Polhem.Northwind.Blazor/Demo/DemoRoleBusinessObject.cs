using System.Data;
using System.Globalization;
using Polhem.Business.Form;
using Polhem.Business.Permission;
using Polhem.Core;
using Polhem.Definition;

namespace Polhem.Northwind.Blazor.Demo;

/// <summary>
/// The role form of the demo site: the seeded roles are read-only, and no other role may list a seeded account.
/// </summary>
/// <remarks>
/// Without the second rule a visitor could hand the read-only account the right to write, for everyone. See
/// <see cref="SharedAccounts"/> for the reason of both.
/// </remarks>
internal sealed class DemoRoleBusinessObject(IBusinessObjectContext ctx, Guid accessToken, string progId, bool isLocalCall = false)
    : RoleBusinessObject(ctx, accessToken, progId, isLocalCall)
{
    private const string GrantTableName = "RoleGrant";
    private const string ActionField = "action";
    private const string ScopeField = "scope";
    private const string UserTableName = "RoleUser";
    private const string UserRowIdField = "user_rowid";

    /// <inheritdoc/>
    protected override void DoBeforeSave(SaveContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        string masterTableName = context.Schema.MasterTable!.TableName;
        // IMPORTANT: the framework checks grants and users, and names their role, only for a role row in the payload.
        // Without one, a grant that claims a seeded role's id would be stored as it stands.
        if (context.DataSet.Tables[masterTableName] is not { Rows.Count: 1 } roles || !LiveRows(roles).Any())
        {
            throw SharedAccounts.RolePayloadRefused();
        }
        CheckStoredRoles(context.Repository.GetRowsByRowId(masterTableName, SysFields.Id, SharedAccounts.RowIdsOf(roles)));
        // A new role that takes a seeded role's id would add its grants to that role: grants name it by the id.
        if (LiveRows(roles).Any(row => SharedAccounts.IsRole(ValueUtilities.CStr(row[SysFields.Id])))) { throw SharedAccounts.RoleRefused(); }
        CheckGrantNumbers(context.DataSet);

        // The framework resolves each login id the caller typed to the account's row id.
        base.DoBeforeSave(context);
        if (context.DataSet.Tables[UserTableName] is { } users
            && LiveRows(users).Any(row => SharedAccounts.IsAccount(Services, CompanyScope, ValueUtilities.CGuid(row[UserRowIdField]))))
        {
            throw SharedAccounts.RoleUserRefused();
        }
    }

    /// <inheritdoc/>
    protected override void DoBeforeDelete(DeleteContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        CheckStoredRoles(context.Repository.GetRowsByRowId(
            context.Schema.MasterTable!.TableName, SysFields.Id, [context.Args.RowId]));
        base.DoBeforeDelete(context);
    }

    /// <summary>
    /// Refuses a grant whose action or scope is not a whole number.
    /// </summary>
    /// <remarks>
    /// The payload chooses its column types, the framework reads text that is no number as zero, and SQLite stores the
    /// text. Sign-in then fails for the whole company, because it reads every grant.
    /// </remarks>
    private static void CheckGrantNumbers(DataSet dataSet)
    {
        if (dataSet.Tables[GrantTableName] is not { } grants) { return; }
        if (LiveRows(grants).Any(row => !IsWholeNumber(row, ActionField) || !IsWholeNumber(row, ScopeField)))
        {
            throw SharedAccounts.RolePayloadRefused();
        }
    }

    // A column the payload leaves out, or an empty one, takes its default in the framework.
    private static bool IsWholeNumber(DataRow row, string fieldName)
        => !row.Table.Columns.Contains(fieldName)
            || row[fieldName] is DBNull or int or long or short or byte
            || (row[fieldName] is string text && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out _));

    private static void CheckStoredRoles(DataTable stored)
    {
        if (LiveRows(stored).Any(row => SharedAccounts.IsRole(ValueUtilities.CStr(row[SysFields.Id])))) { throw SharedAccounts.RoleRefused(); }
    }

    private static IEnumerable<DataRow> LiveRows(DataTable table)
        => table.Rows.Cast<DataRow>().Where(row => row.RowState != DataRowState.Deleted);
}
