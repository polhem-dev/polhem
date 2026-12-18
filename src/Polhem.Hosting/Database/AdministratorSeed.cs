namespace Polhem.Hosting.Database
{
    /// <summary>
    /// The first administrator, company and access grant that
    /// <see cref="IDatabaseInitializer.SeedAdministrator"/> creates.
    /// </summary>
    public sealed class AdministratorSeed
    {
        /// <summary>
        /// Gets or sets the user id the administrator signs in with.
        /// </summary>
        public string UserId { get; set; } = "admin";

        /// <summary>
        /// Gets or sets the administrator's display name; empty means the user id.
        /// </summary>
        public string UserName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the password. The initializer stores only its hash, and the <c>db</c> commands keep it
        /// out of their output (checked by <c>DatabaseCommandLineTests</c>).
        /// </summary>
        public string Password { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the company id, at most <see cref="Polhem.Definition.Identity.CompanyInfo.CompanyIdMaxLength"/>
        /// characters.
        /// </summary>
        public string CompanyId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the company's display name; empty means the company id.
        /// </summary>
        public string CompanyName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the id of the database item that holds the company's data. Empty means the
        /// only database item in the <c>company</c> category.
        /// </summary>
        public string CompanyDatabaseId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the company's default currency code.
        /// </summary>
        public string DefaultCurrency { get; set; } = "USD";

        /// <summary>
        /// Gets or sets whether the user is created as a deployment administrator, who may manage
        /// installation-wide assets such as API keys.
        /// </summary>
        public bool DeploymentAdmin { get; set; } = true;

        /// <summary>
        /// The id of the role <see cref="AdministratorRole"/> creates.
        /// </summary>
        public const string AdministratorRoleId = "Administrator";

        /// <summary>
        /// Gets or sets whether the seed gives the user the <see cref="AdministratorRoleId"/> role in the company, holding
        /// every action of every permission model the definitions compose with the <c>All</c> record scope.
        /// </summary>
        /// <remarks>
        /// Every call on a form needs a role that holds the action, so without this role the administrator can sign in
        /// but use nothing. The role, its assignment and each grant are written only when missing: running the seed
        /// again after registering more forms adds their grants and leaves everything else as it is.
        /// </remarks>
        public bool AdministratorRole { get; set; } = true;
    }
}
