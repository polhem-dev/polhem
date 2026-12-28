namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// How <see cref="ITenantRepository.AssignTenants"/> gives companies without a tenant one.
    /// </summary>
    public sealed class TenantAssignmentRequest
    {
        /// <summary>Gets the common database whose companies are assigned.</summary>
        public required string DatabaseId { get; init; }

        /// <summary>
        /// Gets whether each company gets a tenant of its own; otherwise all of them get the deployment's only one.
        /// </summary>
        public bool IsMultiTenant { get; init; }

        /// <summary>Gets whether nothing is written and the answer says what would be.</summary>
        public bool DryRun { get; init; }

        /// <summary>
        /// Gets whether <c>st_tenant</c> and the tenant column of <c>st_company</c> exist yet. They can be missing in a dry
        /// run alone.
        /// </summary>
        public bool HasTenantTables { get; init; } = true;
    }
}
