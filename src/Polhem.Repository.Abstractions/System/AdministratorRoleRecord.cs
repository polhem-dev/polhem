using Polhem.Definition.Identity;

namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// The administrator role a seed writes to a company database: the role, its assignment to the administrator and
    /// the grants it holds.
    /// </summary>
    public sealed class AdministratorRoleRecord
    {
        /// <summary>Gets the database item the company's data lives in.</summary>
        public required string CompanyDatabaseId { get; init; }

        /// <summary>Gets the company id, in its stored lowercase form.</summary>
        public required string CompanyId { get; init; }

        /// <summary>
        /// Gets the login id of the account the role is assigned to (<c>st_user.sys_id</c>). The seed resolves it to the
        /// account's row id, which the user role stores.
        /// </summary>
        public required string UserId { get; init; }

        /// <summary>Gets the role id (<c>st_role.sys_id</c>).</summary>
        public required string RoleId { get; init; }

        /// <summary>Gets the role's display name.</summary>
        public required string RoleName { get; init; }

        /// <summary>
        /// Gets the grants the role must hold. Each one's <see cref="RoleGrantRow.RoleId"/> is ignored: the grants are
        /// written for <see cref="RoleId"/>.
        /// </summary>
        public required IReadOnlyList<RoleGrantRow> Grants { get; init; }
    }
}
