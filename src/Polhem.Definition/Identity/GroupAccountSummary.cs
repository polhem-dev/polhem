namespace Polhem.Definition.Identity
{
    /// <summary>
    /// An account of the group's head company that may enter the caller's company, as that company manages it.
    /// </summary>
    public sealed class GroupAccountSummary
    {
        /// <summary>Gets or sets the row id of the account (<c>st_user.sys_rowid</c>).</summary>
        public Guid RowId { get; set; }

        /// <summary>Gets or sets the login id.</summary>
        public string UserId { get; set; } = string.Empty;

        /// <summary>Gets or sets the display name.</summary>
        public string UserName { get; set; } = string.Empty;

        /// <summary>Gets or sets the names of the roles the account holds in the caller's company.</summary>
        public string[] RoleNames { get; set; } = [];

        /// <summary>
        /// Gets or sets whether the account itself is enabled, which only the head company decides. A disabled account
        /// enters no company.
        /// </summary>
        public bool AccountEnabled { get; set; }

        /// <summary>Gets or sets whether the caller's company accepts the account.</summary>
        public bool Enabled { get; set; }
    }
}
