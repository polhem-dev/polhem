namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// Writes a new deployment's first company to the common database, and its administrator account and role to the
    /// company's database.
    /// </summary>
    /// <remarks>
    /// A framework repository: obtained through <see cref="Polhem.Repository.Abstractions.Factories.IRepositoryFactory.Create{T}(Guid)"/>. The columns it writes are the
    /// framework's own <c>st_company</c>, <c>st_user</c>, <c>st_role</c>, <c>st_user_role</c> and
    /// <c>st_role_grant</c> definitions, so a column added
    /// to one of them is written here, next to the other statements on the same tables.
    /// </remarks>
    public interface IAdministratorSeedRepository
    {
        /// <summary>
        /// Writes whichever of the company and its account is missing, and leaves what exists as it is.
        /// </summary>
        /// <param name="record">The administrator and the company to write.</param>
        /// <returns>Which of the two were written.</returns>
        /// <remarks>
        /// The account belongs to the company (<c>st_user.sys_company_id</c>), so it needs no grant to sign in to it.
        /// The company and the account are in different databases, so the two writes commit separately; each is
        /// written only when missing, so running the seed again completes one that stopped in between.
        /// </remarks>
        AdministratorSeedOutcome SeedAdministrator(AdministratorSeedRecord record);

        /// <summary>
        /// Writes the administrator role to the company's database, in one transaction: the role and its assignment
        /// to the user when they are missing, and each grant the role does not hold yet for its model and action. A
        /// grant the role already holds is left as it is, its record scope included.
        /// </summary>
        /// <param name="record">The role, the user and the grants.</param>
        /// <returns>What was written.</returns>
        /// <exception cref="InvalidOperationException">The account <see cref="AdministratorRoleRecord.UserId"/> names
        /// does not exist.</exception>
        /// <remarks>
        /// The user role names the user by row id (<c>user_rowid</c>), which this method reads from the account, so
        /// <see cref="SeedAdministrator"/> runs first.
        /// <para>
        /// The company's role permissions are cached by every process that serves it, so a write also bumps the
        /// company's row of the common cache-notify table, which those processes poll.
        /// </para>
        /// </remarks>
        AdministratorRoleOutcome SeedAdministratorRole(AdministratorRoleRecord record);

        /// <summary>
        /// Adds a company that does not exist yet, with its administrator account and the administrator role.
        /// </summary>
        /// <param name="record">The administrator and the company to write.</param>
        /// <param name="role">The role to give the administrator; it names the same company and account.</param>
        /// <param name="requiresOwnDatabase">Whether to refuse a company database that another company uses, as a group in
        /// <see cref="Polhem.Definition.Settings.GroupDatabaseMode.Multiple"/> mode requires.</param>
        /// <returns>What was done.</returns>
        /// <remarks>
        /// The company is written first, disabled, so that of several concurrent calls for one id only one goes on. The
        /// account and the role follow in one transaction of the company database, and then the company is enabled, so
        /// nobody can sign in to a half-built one.
        /// <para>
        /// When a later step fails, the disabled company is removed, and adding it again with the same
        /// login id completes it with the password of the later call. When the process ends in between, or the common database
        /// cannot be reached, the company stays disabled: <see cref="SeedAdministrator"/> and <see cref="SeedAdministratorRole"/> complete its
        /// administrator, and it can then be enabled.
        /// </para>
        /// <para>
        /// <see cref="SeedAdministrator"/> is not coordinated with this call: running at the same time, the two can put two
        /// companies on one database, or take away a company the other relies on.
        /// </para>
        /// <para>
        /// The company is announced on the cache-notify channel, so a server that has looked the id up and found nothing
        /// sees it once it polls.
        /// </para>
        /// </remarks>
        CompanyAddOutcome AddCompany(AdministratorSeedRecord record, AdministratorRoleRecord role, bool requiresOwnDatabase);
    }
}
