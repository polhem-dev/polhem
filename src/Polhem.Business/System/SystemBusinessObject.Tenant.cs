using Polhem.Business.AuditLog;
using Polhem.Core.Exceptions;
using Polhem.Definition;
using Polhem.Definition.Attributes;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Logging;
using Polhem.Definition.Security;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Tenant management half of <see cref="SystemBusinessObject"/>: what a deployment operator does with the tenants and
    /// the head company each has. Split out for file size only.
    /// </summary>
    public partial class SystemBusinessObject
    {
        /// <summary>The common-database table holding the tenants.</summary>
        private const string TenantTableName = "st_tenant";

        /// <summary>
        /// Lists the tenants with their head company and how many companies each has.
        /// </summary>
        /// <param name="args">The input arguments; carries no criteria.</param>
        /// <remarks>For a signed-in deployment operator only, whatever a replaced authorization service grants.</remarks>
        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated)]
        public virtual ListTenantsResult ListTenants(ListTenantsArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireCompanyManagement();
            return new ListTenantsResult { Tenants = [.. TenantRepository.GetTenants()], IsMultiTenant = IsMultiTenant };
        }

        /// <summary>
        /// Adds a tenant without companies.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// The id cannot be changed afterwards and the tenant cannot be deleted. Refused in a deployment that serves one
        /// organization.
        /// <para>For a signed-in deployment operator only, whatever a replaced authorization service grants.</para>
        /// </remarks>
        /// <exception cref="UserMessageException">The caller is no operator, or an argument is not acceptable.</exception>
        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual AddTenantResult AddTenant(AddTenantArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireCompanyManagement();
            RequireMultiTenant();
            string tenantId = CompanyInfo.NormalizeId((args.TenantId ?? string.Empty).Trim());
            if (!CompanyInfo.IsValidId(tenantId))
            {
                throw new UserMessageException(PolhemMessages.TenantInvalidId,
                    "Invalid tenant id. Use 1-{0} letters and digits.", CompanyInfo.CompanyIdMaxLength);
            }
            string tenantName = RequireTenantName(args.TenantName);

            if (!TenantRepository.AddTenant(tenantId, tenantName))
                throw new UserMessageException(PolhemMessages.TenantAlreadyExists, "A tenant with id '{0}' already exists.", tenantId);
            WriteTableAudit(TenantTableName, tenantId, ChangeKind.Insert, SystemActions.AddTenant,
                () => AuditDiffGram.ForInsert(TenantTableName, [(SysFields.Id, tenantId), (SysFields.Name, tenantName)]));
            return new AddTenantResult { TenantId = tenantId };
        }

        /// <summary>
        /// Changes a tenant's name.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>For a signed-in deployment operator only, whatever a replaced authorization service grants.</remarks>
        /// <exception cref="UserMessageException">The caller is no operator, the name is not acceptable, or no tenant has the id.</exception>
        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual RenameTenantResult RenameTenant(RenameTenantArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireCompanyManagement();
            string tenantName = RequireTenantName(args.TenantName);
            var tenant = RequireTenant(args.TenantId);

            if (!TenantRepository.SetName(tenant.TenantId, tenantName)) { throw TenantNotFound(tenant.TenantId); }
            WriteTableAudit(TenantTableName, tenant.TenantId, ChangeKind.Update, SystemActions.RenameTenant,
                () => AuditDiffGram.ForFieldUpdate(TenantTableName, tenant.TenantId, SysFields.Name, tenant.TenantName, tenantName,
                    [(SysFields.Id, tenant.TenantId)]));
            return new RenameTenantResult();
        }

        /// <summary>
        /// Names the head company of a tenant, whose accounts can then be let into the tenant's other companies, or none.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// Refused while accounts of the present head company, or of the new one, are granted to other companies, the disabled
        /// grants included, and also when its database cannot be asked. The change is announced on the cache-notify channel, so
        /// no server has to be restarted.
        /// <para>For a signed-in deployment operator only, whatever a replaced authorization service grants.</para>
        /// </remarks>
        /// <exception cref="UserMessageException">
        /// The caller is no operator, the tenant or the company does not exist, the company belongs to another tenant, or the
        /// change is refused for the grants.
        /// </exception>
        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual SetTenantHeadCompanyResult SetTenantHeadCompany(SetTenantHeadCompanyArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireCompanyManagement();
            var tenant = RequireTenant(args.TenantId);
            string headCompanyId = CompanyInfo.NormalizeId((args.HeadCompanyId ?? string.Empty).Trim());

            RequireChanged(TenantRepository.SetHeadCompany(tenant.TenantId, headCompanyId), headCompanyId, tenant.TenantId);
            var companies = Services.GetRequiredService<ICompanyInfoService>();
            foreach (var company in CompanyRepository.GetCompanySummaries()
                .Where(item => string.Equals(item.TenantId, tenant.TenantId, StringComparison.OrdinalIgnoreCase)))
            {
                companies.Remove(company.CompanyId);
            }
            WriteTableAudit(TenantTableName, tenant.TenantId, ChangeKind.Update, SystemActions.SetTenantHeadCompany,
                () => AuditDiffGram.ForFieldUpdate(TenantTableName, tenant.TenantId, "head_company_id", tenant.HeadCompanyId, headCompanyId,
                    [(SysFields.Id, tenant.TenantId)]));
            return new SetTenantHeadCompanyResult();
        }

        /// <summary>
        /// Moves a company to another tenant.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// Refused for the head company of its tenant, while an account of a head company is granted to the company, the disabled
        /// grants included, and also when the database of that head company cannot be asked. Refused in a deployment that serves
        /// one organization.
        /// <para>For a signed-in deployment operator only, whatever a replaced authorization service grants.</para>
        /// </remarks>
        /// <exception cref="UserMessageException">
        /// The caller is no operator, the company or the tenant does not exist, or the change is refused.
        /// </exception>
        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual SetCompanyTenantResult SetCompanyTenant(SetCompanyTenantArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireCompanyManagement();
            RequireMultiTenant();
            var company = RequireCompany(args.CompanyId);
            string tenantId = CompanyInfo.NormalizeId((args.TenantId ?? string.Empty).Trim());
            if (tenantId.Length == 0) { throw TenantRequired(); }

            RequireChanged(TenantRepository.SetCompanyTenant(company.CompanyId, tenantId), company.CompanyId, tenantId);
            Services.GetRequiredService<ICompanyInfoService>().Remove(company.CompanyId);
            WriteCompanyAudit(company.CompanyId, ChangeKind.Update, SystemActions.SetCompanyTenant,
                () => AuditDiffGram.ForFieldUpdate(CompanyTableName, company.CompanyId, "tenant_id", company.TenantId, tenantId,
                    [(SysFields.Id, company.CompanyId)]));
            return new SetCompanyTenantResult();
        }

        private ITenantRepository TenantRepository
            => Services.GetRequiredService<IRepositoryFactory>().Create<ITenantRepository>();

        private bool IsMultiTenant => Services.GetRequiredService<DeploymentTenancy>().IsMultiTenant;

        private void RequireMultiTenant()
        {
            if (!IsMultiTenant)
                throw new UserMessageException(PolhemMessages.TenantSingleOnly, "This deployment serves one organization and takes no other tenant.");
        }

        private string ResolveTenantForNewCompany(string? requested)
        {
            string tenantId = CompanyInfo.NormalizeId((requested ?? string.Empty).Trim());
            if (IsMultiTenant) { return tenantId.Length > 0 ? tenantId : throw TenantRequired(); }
            string only = TenantRepository.EnsureOnlyTenant();
            if (tenantId.Length > 0 && !string.Equals(tenantId, only, StringComparison.OrdinalIgnoreCase)) { RequireMultiTenant(); }
            return only;
        }

        private TenantSummary RequireTenant(string? tenantId)
        {
            string requested = (tenantId ?? string.Empty).Trim();
            if (requested.Length == 0)
                requested = IsMultiTenant ? throw TenantRequired() : TenantRepository.EnsureOnlyTenant();
            return TenantRepository.GetTenants()
                .FirstOrDefault(tenant => string.Equals(tenant.TenantId, requested, StringComparison.OrdinalIgnoreCase))
                ?? throw TenantNotFound(requested);
        }

        private static string RequireTenantName(string? value)
        {
            string tenantName = (value ?? string.Empty).Trim();
            if (tenantName.Length is 0 or > TenantSummary.TenantNameMaxLength)
            {
                throw new UserMessageException(PolhemMessages.TenantNameInvalid,
                    "The tenant name must have 1 to {0} characters.", TenantSummary.TenantNameMaxLength);
            }
            return tenantName;
        }

        private static void RequireChanged(TenantChangeOutcome outcome, string companyId, string tenantId)
        {
            if (outcome == TenantChangeOutcome.Changed) { return; }
            throw outcome switch
            {
                TenantChangeOutcome.TenantNotFound => TenantNotFound(tenantId),
                TenantChangeOutcome.CompanyNotFound => CompanyNotFound(companyId),
                TenantChangeOutcome.CompanyNotInTenant => new UserMessageException(PolhemMessages.TenantCompanyNotInTenant,
                    "The company '{0}' does not belong to the tenant '{1}' and cannot be its head company.", companyId, tenantId),
                TenantChangeOutcome.CompanyIsHead => new UserMessageException(PolhemMessages.TenantCompanyIsHead,
                    "The company '{0}' is the head company of its tenant. Name another one there, or none, before moving it.", companyId),
                TenantChangeOutcome.GrantsExist => new UserMessageException(PolhemMessages.TenantGrantsExist,
                    "Accounts of the head company are granted to other companies, disabled grants included. The head company has to " +
                    "remove the grants first."),
                TenantChangeOutcome.HeadCompanyUnavailable => new UserMessageException(PolhemMessages.TenantHeadUnavailable,
                    "The database of the head company does not answer, so its grants cannot be checked. Nothing was changed."),
                _ => new InvalidOperationException($"Unexpected outcome '{outcome}'."),
            };
        }

        private static UserMessageException TenantRequired()
            => new(PolhemMessages.TenantRequired, "Name the tenant the company belongs to.");

        private static UserMessageException TenantNotFound(string tenantId)
            => new(PolhemMessages.TenantNotFound, "No tenant with id '{0}' exists.", tenantId);
    }
}
