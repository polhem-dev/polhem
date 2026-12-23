using Polhem.Business.Form;
using Polhem.Business.Permission;
using Polhem.Definition;

namespace Polhem.Northwind.Blazor.Demo;

/// <summary>
/// The permission model form of the demo site, which is read-only.
/// </summary>
/// <remarks>
/// A company model replaces the shipped one for the forms it lists, and the seeded roles hold no grant on it, so any
/// new model can close a form to every visitor. See <see cref="SharedAccounts"/>.
/// </remarks>
internal sealed class DemoPermissionModelBusinessObject(IBusinessObjectContext ctx, Guid accessToken, string progId, bool isLocalCall = false)
    : PermissionModelBusinessObject(ctx, accessToken, progId, isLocalCall)
{
    /// <inheritdoc/>
    protected override void DoBeforeSave(SaveContext context) => throw SharedAccounts.PermissionModelRefused();

    /// <inheritdoc/>
    protected override void DoBeforeDelete(DeleteContext context) => throw SharedAccounts.PermissionModelRefused();
}
