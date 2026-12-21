namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// Writes a new deployment's first administrator, company and access to the common database, and the administrator
    /// role to the company's database.
    /// </summary>
    /// <remarks>
    /// A framework repository: obtained through <see cref="Polhem.Repository.Abstractions.Factories.IRepositoryFactory.Create{T}(Guid)"/>. The columns it writes are the
    /// framework's own <c>st_user</c>, <c>st_company</c>, <c>st_user_company</c>, <c>st_role</c>, <c>st_user_role</c> and
    /// <c>st_role_grant</c> definitions, so a column added
    /// to one of them is written here, next to the other statements on the same tables.
    /// </remarks>
    public interface IAdministratorSeedRepository
    {
        /// <summary>
        /// Writes whichever of the user, the company and the access between them is missing, in one transaction,
        /// and leaves what exists as it is.
        /// </summary>
        /// <param name="record">The administrator, company and access to write.</param>
        /// <returns>Which of the three were written.</returns>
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
    }
}
