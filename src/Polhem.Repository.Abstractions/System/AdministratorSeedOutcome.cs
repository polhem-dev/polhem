namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// What a seed wrote: the company and its account are each written only when they were missing.
    /// </summary>
    /// <param name="UserCreated">Whether the account was created.</param>
    /// <param name="CompanyCreated">Whether the company was created.</param>
    public readonly record struct AdministratorSeedOutcome(bool UserCreated, bool CompanyCreated);
}
