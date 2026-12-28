using Polhem.Business.System;

namespace Polhem.Hosting.Database
{
    /// <summary>
    /// The company and the first administrator account it owns that
    /// <see cref="IDatabaseInitializer.SeedAdministrator"/> creates.
    /// </summary>
    public sealed class AdministratorSeed
    {
        /// <summary>
        /// Gets or sets the user id the administrator signs in with; spaces around it are not stored.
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
        /// Gets or sets the tenant the company belongs to, which is added when it does not exist. Required for a new company
        /// when the deployment serves several tenants (<see cref="Polhem.Definition.Settings.CommonConfiguration.IsMultiTenant"/>), and to be left
        /// empty when it serves one organization.
        /// </summary>
        public string TenantId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the name of a tenant that is added; empty means the tenant id.
        /// </summary>
        public string TenantName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets whether the company becomes the head company of its tenant, whose accounts can be let into the tenant's
        /// other companies. The seed is refused when the tenant already has another one.
        /// </summary>
        public bool IsHeadCompany { get; set; }

        /// <summary>
        /// Gets or sets the company's default currency code.
        /// </summary>
        public string DefaultCurrency { get; set; } = CompanySetup.DefaultCurrency;

        /// <summary>
        /// The id of the role <see cref="AdministratorRole"/> creates.
        /// </summary>
        public const string AdministratorRoleId = CompanySetup.AdministratorRoleId;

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
