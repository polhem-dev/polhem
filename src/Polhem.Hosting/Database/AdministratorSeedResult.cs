namespace Polhem.Hosting.Database
{
    /// <summary>
    /// The result of <see cref="IDatabaseInitializer.SeedAdministrator"/>. A <c>false</c> flag means
    /// the row already existed and was left unchanged.
    /// </summary>
    public sealed class AdministratorSeedResult
    {
        /// <summary>
        /// Gets whether the user was created.
        /// </summary>
        public bool UserCreated { get; init; }

        /// <summary>
        /// Gets whether the company was created.
        /// </summary>
        public bool CompanyCreated { get; init; }

        /// <summary>
        /// Gets the tenant the company belongs to.
        /// </summary>
        public string TenantId { get; init; } = string.Empty;

        /// <summary>
        /// Gets whether the tenant was created.
        /// </summary>
        public bool TenantCreated { get; init; }

        /// <summary>
        /// Gets the id of the database item the company's data lives in.
        /// </summary>
        public string CompanyDatabaseId { get; init; } = string.Empty;

        /// <summary>
        /// Gets whether the administrator role was created in the company.
        /// </summary>
        public bool AdministratorRoleCreated { get; init; }

        /// <summary>
        /// Gets whether the administrator role was assigned to the user.
        /// </summary>
        public bool AdministratorRoleAssigned { get; init; }

        /// <summary>
        /// Gets how many grants were added to the administrator role; <c>0</c> when it held them all already, or when
        /// <see cref="AdministratorSeed.AdministratorRole"/> is off.
        /// </summary>
        public int AdministratorRoleGrantsAdded { get; init; }
    }
}
