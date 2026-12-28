namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// What <see cref="ITenantRepository.AssignTenants"/> did, or would do in a dry run.
    /// </summary>
    public sealed class TenantAssignmentResult
    {
        /// <summary>Gets the tenant each company was given, by company id.</summary>
        public IReadOnlyDictionary<string, string> Assignments { get; init; } = new Dictionary<string, string>();

        /// <summary>Gets what kept companies from being given a tenant.</summary>
        public IReadOnlyList<string> Problems { get; init; } = [];
    }
}
