namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// What a seed of the administrator role wrote: the role and its assignment only when they were missing, and the
    /// grants the role did not hold yet.
    /// </summary>
    /// <param name="RoleCreated">Whether the role was created.</param>
    /// <param name="RoleAssigned">Whether the role was assigned to the user.</param>
    /// <param name="GrantsAdded">How many grants were added to the role.</param>
    public readonly record struct AdministratorRoleOutcome(bool RoleCreated, bool RoleAssigned, int GrantsAdded);
}
