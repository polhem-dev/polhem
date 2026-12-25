namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// What <see cref="IAdministratorSeedRepository.AddCompany"/> did.
    /// </summary>
    public enum CompanyAddOutcome
    {
        /// <summary>The company, its administrator and the administrator role were written.</summary>
        Added = 0,

        /// <summary>A company already has the id; it was left as it is.</summary>
        AlreadyExists = 1,

        /// <summary>
        /// No company has the id, but the company database holds accounts under it that are not the new administrator's.
        /// Nothing is kept, because the new company would take those accounts over.
        /// </summary>
        DatabaseHoldsAccounts = 2,

        /// <summary>Another company uses the company database, and the caller required one of its own. Nothing is kept.</summary>
        DatabaseInUse = 3
    }
}
