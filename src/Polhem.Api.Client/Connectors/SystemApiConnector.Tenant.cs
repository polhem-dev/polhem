using Polhem.Api.Core.Messages.System;
using Polhem.Definition;

namespace Polhem.Api.Client.Connectors
{
    /// <summary>
    /// Tenant management calls of <see cref="SystemApiConnector"/>. Each needs the session of a deployment operator
    /// (<see cref="OperatorLoginAsync"/>); the server refuses a session signed in to a company. Split out for file size
    /// only.
    /// </summary>
    public partial class SystemApiConnector
    {
        /// <summary>
        /// Asynchronously lists the tenants with their head company and how many companies each has.
        /// </summary>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<ListTenantsResponse> ListTenantsAsync(CancellationToken cancellationToken = default)
        {
            var request = new ListTenantsRequest();
            return await ExecuteAsync<ListTenantsResponse>(SystemActions.ListTenants, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously adds a tenant without companies.
        /// </summary>
        /// <param name="tenantId">The new tenant's id: ASCII letters and digits.</param>
        /// <param name="tenantName">The new tenant's name.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<AddTenantResponse> AddTenantAsync(string tenantId, string tenantName, CancellationToken cancellationToken = default)
        {
            var request = new AddTenantRequest { TenantId = tenantId, TenantName = tenantName };
            return await ExecuteAsync<AddTenantResponse>(SystemActions.AddTenant, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously changes a tenant's name.
        /// </summary>
        /// <param name="tenantId">The tenant id; blank for the only tenant of a deployment that serves one organization.</param>
        /// <param name="tenantName">The new name.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<RenameTenantResponse> RenameTenantAsync(string tenantId, string tenantName, CancellationToken cancellationToken = default)
        {
            var request = new RenameTenantRequest { TenantId = tenantId, TenantName = tenantName };
            return await ExecuteAsync<RenameTenantResponse>(SystemActions.RenameTenant, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously names the head company of a tenant, which makes its companies a group, or none.
        /// </summary>
        /// <param name="tenantId">The tenant id; blank for the only tenant of a deployment that serves one organization.</param>
        /// <param name="headCompanyId">The head company, one of the tenant; blank for none.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>The server refuses it while accounts of the present or the new head company are granted to other companies.</remarks>
        public virtual async Task<SetTenantHeadCompanyResponse> SetTenantHeadCompanyAsync(string tenantId, string headCompanyId,
            CancellationToken cancellationToken = default)
        {
            var request = new SetTenantHeadCompanyRequest { TenantId = tenantId, HeadCompanyId = headCompanyId };
            return await ExecuteAsync<SetTenantHeadCompanyResponse>(SystemActions.SetTenantHeadCompany, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously moves a company to another tenant.
        /// </summary>
        /// <param name="companyId">The company id.</param>
        /// <param name="tenantId">The tenant it is to belong to.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>
        /// The server refuses it for the head company of a tenant, and while accounts of a head company are granted to the company.
        /// </remarks>
        public virtual async Task<SetCompanyTenantResponse> SetCompanyTenantAsync(string companyId, string tenantId, CancellationToken cancellationToken = default)
        {
            var request = new SetCompanyTenantRequest { CompanyId = companyId, TenantId = tenantId };
            return await ExecuteAsync<SetCompanyTenantResponse>(SystemActions.SetCompanyTenant, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }
}
