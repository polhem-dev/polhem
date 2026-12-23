using Polhem.Business.System;
using Polhem.Definition;

namespace Polhem.Northwind.Blazor.Demo;

/// <summary>
/// The system business object of the demo site: a seeded account cannot change its password.
/// </summary>
/// <remarks>See <see cref="SharedAccounts"/> for the reason.</remarks>
internal sealed class DemoSystemBusinessObject(IBusinessObjectContext ctx, Guid accessToken, string progId, bool isLocalCall = false)
    : SystemBusinessObject(ctx, accessToken, progId, isLocalCall)
{
    /// <inheritdoc/>
    public override ChangePasswordResult ChangePassword(ChangePasswordArgs args)
    {
        if (SharedAccounts.IsAccount(Services, CompanyScope, CompanyScope.UserRowId)) { throw SharedAccounts.AccountRefused(); }
        return base.ChangePassword(args);
    }
}
