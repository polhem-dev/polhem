using Polhem.Core;
using Polhem.Business.AuditLog;
using Polhem.Business.Form;
using Polhem.Business.Permission;
using Polhem.Business.System;
using Polhem.Definition;
using Polhem.Definition.Settings;

namespace Polhem.Business
{
    /// <summary>
    /// The progIds the framework owns. Unlike an application progId, a reserved one has a business
    /// object the framework ships and an API surface callers depend on, so it is held to stricter
    /// rules on both registration and resolution.
    /// </summary>
    public static class ReservedProgIds
    {
        /// <summary>
        /// Gets every reserved progId binding.
        /// </summary>
        public static IReadOnlyList<ReservedProgIdBinding> All { get; } =
        [
            new(SysProgIds.System, typeof(SystemBusinessObject), typeof(SystemBusinessObject)),
            new(SysProgIds.AuditLog, typeof(AuditLogBusinessObject), typeof(AuditLogBusinessObject)),
            new(SysProgIds.AuditRule, typeof(AuditRuleBusinessObject), typeof(FormBusinessObject))
            {
                Actions = PermissionActions.Create | PermissionActions.Read | PermissionActions.Update | PermissionActions.Delete,
            },
            new(SysProgIds.PermissionModel, typeof(PermissionModelBusinessObject), typeof(FormBusinessObject))
            {
                Actions = PermissionActions.Create | PermissionActions.Read | PermissionActions.Update | PermissionActions.Delete,
            },
            new(SysProgIds.Role, typeof(RoleBusinessObject), typeof(FormBusinessObject))
            {
                Actions = PermissionActions.Create | PermissionActions.Read | PermissionActions.Update | PermissionActions.Delete,
            },
            // No Delete: an account is disabled, never deleted.
            new(SysProgIds.User, typeof(UserBusinessObject), typeof(FormBusinessObject))
            {
                Actions = PermissionActions.Create | PermissionActions.Read | PermissionActions.Update,
            },
        ];

        /// <summary>
        /// Returns the binding for the supplied progId, or <c>null</c> when it is an ordinary
        /// application progId.
        /// </summary>
        /// <param name="progId">The program identifier.</param>
        public static ReservedProgIdBinding? Find(string progId)
            => All.FirstOrDefault(binding => StringUtilities.IsEquals(binding.ProgId, progId));
    }
}
