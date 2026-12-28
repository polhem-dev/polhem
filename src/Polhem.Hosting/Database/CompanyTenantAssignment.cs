namespace Polhem.Hosting.Database
{
    /// <summary>
    /// A company that belonged to no tenant and was given one, during <see cref="IDatabaseInitializer.UpgradeTables"/>.
    /// </summary>
    public sealed class CompanyTenantAssignment
    {
        /// <summary>Gets the common database the company is in.</summary>
        public string DatabaseId { get; init; } = string.Empty;

        /// <summary>Gets the company.</summary>
        public string CompanyId { get; init; } = string.Empty;

        /// <summary>Gets the tenant the company was given, or would be in a dry run.</summary>
        public string TenantId { get; init; } = string.Empty;
    }
}
