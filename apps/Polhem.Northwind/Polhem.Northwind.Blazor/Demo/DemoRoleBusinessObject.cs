using System.Data;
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
    private const string UserTableName = "RoleUser";
    private const string UserRowIdField = "user_rowid";

    /// <inheritdoc/>
    protected override void DoBeforeSave(SaveContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        string masterTableName = context.Schema.MasterTable!.TableName;
        // Without a role in the payload the framework refuses every grant and user the save would keep.
        if (context.DataSet.Tables[masterTableName] is not { } roles)
        {
            base.DoBeforeSave(context);
            return;
        }
        CheckStoredRoles(context.Repository.GetRowsByRowId(masterTableName, SysFields.Id, SharedAccounts.RowIdsOf(roles)));
        // A new role that takes a seeded role's id would add its grants to that role: grants name it by the id.
        if (LiveRows(roles).Any(row => SharedAccounts.IsRole(ValueUtilities.CStr(row[SysFields.Id])))) { throw SharedAccounts.RoleRefused(); }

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

    private static void CheckStoredRoles(DataTable stored)
    {
        if (LiveRows(stored).Any(row => SharedAccounts.IsRole(ValueUtilities.CStr(row[SysFields.Id])))) { throw SharedAccounts.RoleRefused(); }
    }

    private static IEnumerable<DataRow> LiveRows(DataTable table)
        => table.Rows.Cast<DataRow>().Where(row => row.RowState != DataRowState.Deleted);
}
