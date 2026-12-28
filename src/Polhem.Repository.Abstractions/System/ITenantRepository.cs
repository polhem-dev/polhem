using Polhem.Definition.Identity;

namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// Reads and writes the tenants (<c>st_tenant</c>) and which one each company belongs to
    /// (<c>st_company.tenant_id</c>).
    /// </summary>
    /// <remarks>
    /// Accounts are granted, and companies listed, within one tenant only, and the tenant names the head company that may grant
    /// them (ADR-071). A tenant is never deleted.
    /// <para>
    /// IMPORTANT: this repository does not know who is asking. The caller checks that it is a deployment operator.
    /// </para>
    /// </remarks>
    public interface ITenantRepository
    {
        /// <summary>
        /// Returns every tenant, ordered by id.
        /// </summary>
        IReadOnlyList<TenantSummary> GetTenants();

        /// <summary>
        /// Adds a tenant without companies.
        /// </summary>
        /// <param name="tenantId">The tenant id, in its stored lowercase form.</param>
        /// <param name="tenantName">The tenant name.</param>
        /// <returns><c>false</c> when a tenant already has the id; it is left as it is.</returns>
        bool AddTenant(string tenantId, string tenantName);

        /// <summary>
        /// Gets the id of the only tenant of a deployment that serves one organization, and adds it when there is none yet.
        /// </summary>
        /// <exception cref="InvalidOperationException">There are several tenants.</exception>
        string EnsureOnlyTenant();

        /// <summary>
        /// Changes a tenant's name.
        /// </summary>
        /// <param name="tenantId">The tenant id.</param>
        /// <param name="tenantName">The new name.</param>
        /// <returns><c>true</c> when the tenant exists; otherwise, <c>false</c>.</returns>
        bool SetName(string tenantId, string tenantName);

        /// <summary>
        /// Names another head company for a tenant, or none, and announces the change of its companies to the other servers.
        /// </summary>
        /// <param name="tenantId">The tenant id.</param>
        /// <param name="headCompanyId">A company of the tenant, or an empty string for none.</param>
        /// <returns>What was done.</returns>
        /// <remarks>
        /// Refused while the present head company, or the new one, has granted any of its accounts to a company, also when
        /// the grant is disabled: the grants would end, or start to count, without anyone deciding so.
        /// </remarks>
        TenantChangeOutcome SetHeadCompany(string tenantId, string headCompanyId);

        /// <summary>
        /// Moves a company to another tenant and announces the change to the other servers.
        /// </summary>
        /// <param name="companyId">The company id.</param>
        /// <param name="tenantId">The tenant it is to belong to.</param>
        /// <returns>What was done.</returns>
        /// <remarks>
        /// Refused for the head company of its tenant, and while the head company of either tenant has granted an account to
        /// the company, also when the grant is disabled.
        /// </remarks>
        TenantChangeOutcome SetCompanyTenant(string companyId, string tenantId);

        /// <summary>
        /// Gives the companies that have no tenant one, for a database upgraded from a version without tenants.
        /// </summary>
        /// <param name="request">The database, and how to choose the tenant.</param>
        /// <returns>What was assigned and what was not.</returns>
        TenantAssignmentResult AssignTenants(TenantAssignmentRequest request);
    }
}
