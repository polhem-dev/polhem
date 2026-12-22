namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// An account as a company sees it, read from the company database's <c>st_user</c>.
    /// </summary>
    public sealed class CompanyUserRow
    {
        /// <summary>
        /// Initializes a new <see cref="CompanyUserRow"/>.
        /// </summary>
        /// <param name="rowId">The account's row id (<c>sys_rowid</c>).</param>
        /// <param name="ownerCompanyId">The company that owns the account (<c>sys_company_id</c>).</param>
        /// <param name="userId">The login id (<c>sys_id</c>), unique within the owner company.</param>
        /// <param name="userName">The display name (<c>sys_name</c>).</param>
        /// <param name="enabled">Whether the account itself is enabled.</param>
        public CompanyUserRow(Guid rowId, string ownerCompanyId, string userId, string userName, bool enabled)
        {
            RowId = rowId;
            OwnerCompanyId = ownerCompanyId;
            UserId = userId;
            UserName = userName;
            Enabled = enabled;
        }

        /// <summary>Gets the account's row id (<c>sys_rowid</c>).</summary>
        public Guid RowId { get; }

        /// <summary>Gets the company that owns the account (<c>sys_company_id</c>).</summary>
        public string OwnerCompanyId { get; }

        /// <summary>Gets the login id (<c>sys_id</c>), unique within the owner company.</summary>
        public string UserId { get; }

        /// <summary>Gets the display name (<c>sys_name</c>).</summary>
        public string UserName { get; }

        /// <summary>Gets whether the account itself is enabled.</summary>
        public bool Enabled { get; }

        /// <summary>
        /// Gets the stamp of the account's stored password
        /// (<see cref="Polhem.Core.Security.PasswordHasher.ComputeStamp"/>), or an empty string when it has none. Only
        /// a single-account lookup fills it; a listed account leaves it empty.
        /// </summary>
        public string SessionStamp { get; init; } = string.Empty;

        /// <summary>
        /// Gets whether the row is a copy of an account kept in another database (<c>is_projection</c>), which nothing
        /// may edit here.
        /// </summary>
        public bool IsProjection { get; init; }
    }
}
