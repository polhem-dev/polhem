namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// What a change to a tenant, or to the tenant of a company, did (<see cref="ITenantRepository"/>).
    /// </summary>
    public enum TenantChangeOutcome
    {
        /// <summary>The change was stored, or what was asked for already held.</summary>
        Changed = 0,

        /// <summary>No tenant has the id.</summary>
        TenantNotFound = 1,

        /// <summary>No company has the id.</summary>
        CompanyNotFound = 2,

        /// <summary>The company named as the head company belongs to another tenant or to none.</summary>
        CompanyNotInTenant = 3,

        /// <summary>The company is the head company of the tenant it would leave.</summary>
        CompanyIsHead = 4,

        /// <summary>Accounts are granted across the change, the disabled grants included.</summary>
        GrantsExist = 5,

        /// <summary>
        /// The database of a head company did not answer, so whether grants exist cannot be told.
        /// </summary>
        HeadCompanyUnavailable = 6,
    }
}
