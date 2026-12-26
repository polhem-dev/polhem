namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// A head-company account granted to a company, as that company sees it.
    /// </summary>
    public sealed class GroupAccountRow
    {
        /// <summary>
        /// Initializes a new <see cref="GroupAccountRow"/>.
        /// </summary>
        /// <param name="account">The account.</param>
        /// <param name="grantEnabled">Whether the company still accepts the grant.</param>
        /// <param name="roleNames">The names of the roles the account holds in the company.</param>
        public GroupAccountRow(CompanyUserRow account, bool grantEnabled, IReadOnlyList<string> roleNames)
        {
            Account = account;
            GrantEnabled = grantEnabled;
            RoleNames = roleNames;
        }

        /// <summary>Gets the account; <see cref="CompanyUserRow.Enabled"/> is the head company's switch.</summary>
        public CompanyUserRow Account { get; }

        /// <summary>Gets whether the company still accepts the grant, which is the company's own switch.</summary>
        public bool GrantEnabled { get; }

        /// <summary>Gets the names of the roles the account holds in the company; a role without a name gives its id.</summary>
        public IReadOnlyList<string> RoleNames { get; }
    }
}
