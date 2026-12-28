namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// What <see cref="ICompanyUserAccessRepository.ChangeGrants"/> did.
    /// </summary>
    public sealed class CompanyGrantChange
    {
        /// <summary>
        /// Gets whether the head company owns the account. When it does not, nothing was written.
        /// </summary>
        public bool AccountFound { get; init; }

        /// <summary>
        /// Gets the companies where another account already signs in with the same login id. When there are any, nothing
        /// was written.
        /// </summary>
        public IReadOnlyList<string> ConflictingCompanies { get; init; } = [];

        /// <summary>
        /// Gets the companies that got a new grant, without those that already had one.
        /// </summary>
        public IReadOnlyList<string> Added { get; init; } = [];

        /// <summary>
        /// Gets the companies whose new grant was deleted again, because the tenant changed while it was stored or could not be asked.
        /// The account may have signed in to one of them meanwhile, so end its sessions there.
        /// </summary>
        public IReadOnlyList<string> TakenBack { get; init; } = [];

        /// <summary>
        /// Gets the companies whose grant was deleted, without those that had none.
        /// </summary>
        public IReadOnlyList<string> Removed { get; init; } = [];

        /// <summary>
        /// Gets the companies to shut the account out of that are in another database than the head company's, those that had
        /// no grant included. Call <see cref="ICompanyUserAccessRepository.DeleteRoles"/> for each once the account's sessions
        /// there have ended.
        /// </summary>
        public IReadOnlyList<CompanyDatabase> RolesToDelete { get; init; } = [];
    }
}
