using Polhem.Definition.Identity;

namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// Data access for per-company permission tables (<c>st_role</c> / <c>st_role_grant</c> /
    /// <c>st_user_role</c>, and the company's permission models in <c>st_permission_model</c> /
    /// <c>st_permission_model_rule</c> / <c>st_permission_model_member</c>), all resident in a company
    /// database. Loads the raw rows the permission cache builds a company's snapshot from.
    /// </summary>
    public interface IRolePermissionRepository
    {
        /// <summary>
        /// Gets all role grants in the given company database (<c>st_role_grant</c> joined to
        /// <c>st_role</c> for the role business id).
        /// </summary>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="companyId">The company whose rows are read; a company database may hold several companies.</param>
        IReadOnlyList<RoleGrantRow> GetRoleGrants(string databaseId, string companyId);

        /// <summary>
        /// Gets all user-role assignments in the given company database (<c>st_user_role</c>
        /// joined to <c>st_role</c> for the role business id).
        /// </summary>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="companyId">The company whose rows are read; a company database may hold several companies.</param>
        IReadOnlyList<UserRoleRow> GetUserRoles(string databaseId, string companyId);

        /// <summary>
        /// Gets the permission models the company defines (<c>st_permission_model</c>).
        /// </summary>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="companyId">The company whose rows are read; a company database may hold several companies.</param>
        /// <remarks>
        /// The default body returns no rows, so an implementation written before the company models existed keeps
        /// compiling and reports a company without models of its own.
        /// </remarks>
        IReadOnlyList<PermissionModelRow> GetPermissionModels(string databaseId, string companyId) => [];

        /// <summary>
        /// Gets the actions of the company's permission models and their default scopes
        /// (<c>st_permission_model_rule</c>).
        /// </summary>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="companyId">The company whose rows are read; a company database may hold several companies.</param>
        /// <remarks>The default body returns no rows, as <see cref="GetPermissionModels"/> explains.</remarks>
        IReadOnlyList<PermissionModelRuleRow> GetPermissionModelRules(string databaseId, string companyId) => [];

        /// <summary>
        /// Gets the functions the company puts in permission models (<c>st_permission_model_member</c>).
        /// </summary>
        /// <param name="databaseId">The company database id.</param>
        /// <param name="companyId">The company whose rows are read; a company database may hold several companies.</param>
        /// <remarks>The default body returns no rows, as <see cref="GetPermissionModels"/> explains.</remarks>
        IReadOnlyList<PermissionModelMemberRow> GetPermissionModelMembers(string databaseId, string companyId) => [];
    }
}
