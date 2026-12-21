namespace Polhem.Definition.Identity
{
    /// <summary>
    /// A flattened user-role assignment row loaded from <c>st_user_role</c>: the user's row id and the role's business
    /// id assigned to that user (within one company DB).
    /// </summary>
    /// <remarks>
    /// The user is named by row id because a login id is unique only within its owner company (ADR-071); the role is
    /// named by its business id, which is unique within the company.
    /// </remarks>
    /// <param name="UserRowId">The user's row id (<c>st_user_role.user_rowid</c> = <c>st_user.sys_rowid</c>).</param>
    /// <param name="RoleId">The role business id (<c>st_user_role.role_id</c> = <c>st_role.sys_id</c>).</param>
    public sealed record UserRoleRow(Guid UserRowId, string RoleId);
}
