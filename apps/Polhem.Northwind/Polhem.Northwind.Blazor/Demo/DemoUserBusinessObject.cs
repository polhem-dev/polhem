using Polhem.Business.Form;
using Polhem.Business.Permission;
using Polhem.Definition;

namespace Polhem.Northwind.Blazor.Demo;

/// <summary>
/// The account form of the demo site: the seeded accounts are read-only, any other account works as in the framework.
/// </summary>
/// <remarks>See <see cref="SharedAccounts"/> for the reason.</remarks>
internal sealed class DemoUserBusinessObject(IBusinessObjectContext ctx, Guid accessToken, string progId, bool isLocalCall = false)
    : UserBusinessObject(ctx, accessToken, progId, isLocalCall)
{
    /// <inheritdoc/>
    public override ResetUserPasswordResult ResetUserPassword(ResetUserPasswordArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        // Asked before the framework checks the permission. It tells the caller nothing new: the accounts are published.
        if (SharedAccounts.IsAccount(Services, CompanyScope, args.RowId)) { throw SharedAccounts.AccountRefused(); }
        return base.ResetUserPassword(args);
    }

    /// <inheritdoc/>
    public override SetCompanyAccessResult SetCompanyAccess(SetCompanyAccessArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (SharedAccounts.IsAccount(Services, CompanyScope, args.RowId)) { throw SharedAccounts.AccountRefused(); }
        return base.SetCompanyAccess(args);
    }

    /// <inheritdoc/>
    public override SetGroupAccountEnabledResult SetGroupAccountEnabled(SetGroupAccountEnabledArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (SharedAccounts.IsAccount(Services, CompanyScope, args.RowId)) { throw SharedAccounts.AccountRefused(); }
        return base.SetGroupAccountEnabled(args);
    }

    /// <inheritdoc/>
    protected override void DoBeforeSave(SaveContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.DataSet.Tables[context.Schema.MasterTable!.TableName] is { } accounts
            && SharedAccounts.RowIdsOf(accounts).Any(rowId => SharedAccounts.IsAccount(Services, CompanyScope, rowId)))
        {
            throw SharedAccounts.AccountRefused();
        }
        base.DoBeforeSave(context);
    }
}
