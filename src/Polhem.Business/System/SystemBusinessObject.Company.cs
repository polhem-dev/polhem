using Polhem.Business.AuditLog;
using Polhem.Business.Security;
using Polhem.Core.Exceptions;
using Polhem.Core.Security;
using Polhem.Definition;
using Polhem.Definition.Attributes;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Logging;
using Polhem.Definition.Security;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Business.System
{
    /// <summary>
    /// Company management half of <see cref="SystemBusinessObject"/>: what a deployment operator does with the
    /// companies of the installation. Split out for file size only.
    /// </summary>
    public partial class SystemBusinessObject
    {
        /// <summary>The common-database table holding the companies.</summary>
        private const string CompanyTableName = "st_company";

        /// <summary>
        /// Lists the companies, enabled and disabled alike, with the databases a new company may use.
        /// </summary>
        /// <param name="args">The input arguments; carries no criteria.</param>
        /// <remarks>For a signed-in deployment operator only, whatever a replaced authorization service grants.</remarks>
        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated)]
        public virtual ListCompaniesResult ListCompanies(ListCompaniesArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireCompanyManagement();

            var companies = CompanyRepository.GetCompanySummaries();
            return new ListCompaniesResult
            {
                Companies = [.. companies],
                IsMultiTenant = IsMultiTenant,
                AvailableDatabaseIds = [.. CompanyDatabaseIds],
            };
        }

        /// <summary>
        /// Adds a company with its first administrator, who gets the administrator role.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// Without an administrator nobody could assign a role in the new company, so the two are created together. The
        /// company is listed as disabled until its administrator is written, and is removed again when that fails, so adding
        /// it again with the same login id completes it. When the server stops in between, the company stays disabled:
        /// <c>db seed-admin</c> completes its administrator, and it can then be enabled. The database and its tables have to exist; the host's <c>db</c> commands create them.
        /// <para>
        /// The password is stored hashed, and appears in no message, log or audit entry.
        /// </para>
        /// <para>For a signed-in deployment operator only, whatever a replaced authorization service grants.</para>
        /// </remarks>
        /// <exception cref="UserMessageException">The caller is no operator, or an argument is not acceptable.</exception>
        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual AddCompanyResult AddCompany(AddCompanyArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireCompanyManagement();

            string companyId = CompanyInfo.NormalizeId((args.CompanyId ?? string.Empty).Trim());
            if (!CompanyInfo.IsValidId(companyId))
            {
                throw new UserMessageException(PolhemMessages.CompanyInvalidId,
                    "Invalid company id. Use 1-{0} letters and digits.", CompanyInfo.CompanyIdMaxLength);
            }
            string companyName = RequireCompanyName(args.CompanyName);
            // Sign-in reads a stored id without the spaces around it, so an id stored with them could not sign in.
            string userId = (args.AdministratorId ?? string.Empty).Trim();
            if (userId.Length is 0 or > UserInfo.UserIdMaxLength)
            {
                throw new UserMessageException(PolhemMessages.CompanyAdministratorIdInvalid,
                    "The administrator's login id must have 1 to {0} characters.", UserInfo.UserIdMaxLength);
            }
            string userName = (args.AdministratorName ?? string.Empty).Trim();
            if (userName.Length == 0) { userName = userId; }
            if (userName.Length > CompanySetup.UserNameMaxLength)
            {
                throw new UserMessageException(PolhemMessages.CompanyAdministratorNameTooLong,
                    "The administrator's name may be at most {0} characters long.", CompanySetup.UserNameMaxLength);
            }
            PasswordPolicy.Require(args.AdministratorPassword);
            if (!CompanySetup.IsUsableCurrency(DefineAccess, CompanySetup.DefaultCurrency))
            {
                throw new UserMessageException(PolhemMessages.CompanyCurrencyNotListed,
                    "A new company uses the currency '{0}', which the currency settings do not list. " +
                    "Create the company on the server with 'db seed-admin --currency'.", CompanySetup.DefaultCurrency);
            }

            var companies = CompanyRepository.GetCompanySummaries();
            if (companies.Any(company => string.Equals(company.CompanyId, companyId, StringComparison.OrdinalIgnoreCase)))
                throw CompanyAlreadyExists(companyId);
            string requested = (args.CompanyDatabaseId ?? string.Empty).Trim();
            // The settings' own spelling, which the company row then stores.
            string databaseId = CompanyDatabaseIds
                .FirstOrDefault(id => string.Equals(id, requested, StringComparison.OrdinalIgnoreCase))
                ?? throw CompanyDatabaseNotAvailable(requested);

            string tenantId = ResolveTenantForNewCompany(args.TenantId);

            var outcome = Services.GetRequiredService<IRepositoryFactory>().Create<IAdministratorSeedRepository>().AddCompany(
                new AdministratorSeedRecord
                {
                    UserId = userId,
                    UserName = userName,
                    PasswordHash = PasswordHasher.HashPassword(args.AdministratorPassword),
                    CompanyId = companyId,
                    CompanyName = companyName,
                    CompanyDatabaseId = databaseId,
                    TenantId = tenantId,
                    DefaultCurrency = CompanySetup.DefaultCurrency,
                },
                new AdministratorRoleRecord
                {
                    CompanyDatabaseId = databaseId,
                    CompanyId = companyId,
                    UserId = userId,
                    RoleId = CompanySetup.AdministratorRoleId,
                    RoleName = CompanySetup.AdministratorRoleId,
                    Grants = CompanySetup.ComposeAdministratorGrants(DefineAccess),
                });
            if (outcome == CompanyAddOutcome.AlreadyExists) { throw CompanyAlreadyExists(companyId); }
            if (outcome == CompanyAddOutcome.TenantNotFound) { throw TenantNotFound(tenantId); }
            if (outcome == CompanyAddOutcome.DatabaseHoldsAccounts)
            {
                throw new UserMessageException(PolhemMessages.CompanyDatabaseHoldsAccounts,
                    "The database '{0}' already holds accounts of a company '{1}'. Use another company id.", databaseId, companyId);
            }

            // A sign-in that named the id before it existed left a "no such company" in the cache.
            Services.GetRequiredService<ICompanyInfoService>().Remove(companyId);
            WriteCompanyAudit(companyId, ChangeKind.Insert, SystemActions.AddCompany, () => AuditDiffGram.ForInsert(CompanyTableName,
            [
                // IMPORTANT: neither the password nor its hash belongs here; the log has its own readership.
                (SysFields.Id, companyId),
                (SysFields.Name, companyName),
                ("company_database_id", databaseId),
                ("tenant_id", tenantId),
                ("default_currency", CompanySetup.DefaultCurrency),
                ("administrator_id", userId),
                ("administrator_name", userName),
            ]));
            return new AddCompanyResult { CompanyId = companyId };
        }

        /// <summary>
        /// Changes a company's name, the only thing about a company that can be edited once it exists.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>For a signed-in deployment operator only, whatever a replaced authorization service grants.</remarks>
        /// <exception cref="UserMessageException">The caller is no operator, the name is not acceptable, or no company has the id.</exception>
        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual RenameCompanyResult RenameCompany(RenameCompanyArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireCompanyManagement();
            string companyName = RequireCompanyName(args.CompanyName);
            var company = RequireCompany(args.CompanyId);

            if (!CompanyRepository.SetName(company.CompanyId, companyName)) { throw CompanyNotFound(company.CompanyId); }
            Services.GetRequiredService<ICompanyInfoService>().Remove(company.CompanyId);
            WriteCompanyAudit(company.CompanyId, ChangeKind.Update, SystemActions.RenameCompany,
                () => AuditDiffGram.ForFieldUpdate(CompanyTableName, company.CompanyId, SysFields.Name, company.CompanyName, companyName,
                    [(SysFields.Id, company.CompanyId)]));
            return new RenameCompanyResult();
        }

        /// <summary>
        /// Enables or disables a company. Disabling refuses sign-in to it and ends every session signed in to it.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// This server stops at once. The change and each ended session are announced on the cache-notify channel, so
        /// the other servers follow once they poll.
        /// <para>
        /// While the head company of a group is disabled, its accounts cannot sign in to the companies they were granted to, and
        /// their sessions there end as well. The other companies keep working with their own accounts.
        /// </para>
        /// <para>For a signed-in deployment operator only, whatever a replaced authorization service grants.</para>
        /// </remarks>
        /// <exception cref="UserMessageException">
        /// The caller is no operator, or no company has the id.
        /// </exception>
        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual SetCompanyEnabledResult SetCompanyEnabled(SetCompanyEnabledArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireCompanyManagement();
            var company = RequireCompany(args.CompanyId);

            if (!CompanyRepository.SetEnabled(company.CompanyId, args.Enabled)) { throw CompanyNotFound(company.CompanyId); }
            // IMPORTANT: the cached company goes before the sessions. A sign-in under way either finds the company gone, or
            // has stored its seed, which is deleted below, or stores it later and reads the company again
            // (`IsCompanyEnabled`).
            Services.GetRequiredService<ICompanyInfoService>().Remove(company.CompanyId);
            WriteCompanyAudit(company.CompanyId, ChangeKind.Update, SystemActions.SetCompanyEnabled,
                () => AuditDiffGram.ForFieldUpdate(CompanyTableName, company.CompanyId, "enabled", company.Enabled, args.Enabled,
                    [(SysFields.Id, company.CompanyId)]));
            if (!args.Enabled)
            {
                SessionRepository.DeleteCompanySessions(company.CompanyId, SessionInfoService.RemoveByStorageKey);
                if (company.IsHeadCompany) { EndGrantedSessions(company.CompanyId); }
            }
            return new SetCompanyEnabledResult();
        }

        private ICompanyRepository CompanyRepository
            => Services.GetRequiredService<IRepositoryFactory>().Create<ICompanyRepository>();

        private void EndGrantedSessions(string headCompanyId)
        {
            foreach (var other in CompanyRepository.GetTenantCompanies(headCompanyId)
                .Where(item => !string.Equals(item.CompanyId, headCompanyId, StringComparison.OrdinalIgnoreCase)))
            {
                SessionRepository.DeleteGrantedSessions(other.CompanyId, headCompanyId, SessionInfoService.RemoveByStorageKey);
            }
        }

        private IReadOnlyList<string> CompanyDatabaseIds
            => DefineAccess.GetDatabaseSettings().GetDatabaseIds(DbCategoryIds.Company);

        /// <summary>
        /// Rejects a call that does not come from a signed-in operator with the authorization, or from the host's own code.
        /// </summary>
        /// <remarks>
        /// IMPORTANT: <see cref="RequireOperatorOrHost"/> lets a business object without an access token pass, which is right
        /// for the host's own code only. A remote call never gets here without one, because the methods are declared
        /// <see cref="ApiAccessRequirement.Authenticated"/>; it is refused here all the same.
        /// </remarks>
        private void RequireCompanyManagement()
        {
            if (!IsLocalCall && AccessToken == Guid.Empty)
                throw new AuthenticationRequiredException(PolhemMessages.SessionAccessTokenRequired, "Access token is required.");
            RequireOperatorOrHost(DeploymentAction.ManageCompany);
        }

        private static string RequireCompanyName(string? value)
        {
            string companyName = (value ?? string.Empty).Trim();
            if (companyName.Length is 0 or > CompanySetup.CompanyNameMaxLength)
            {
                throw new UserMessageException(PolhemMessages.CompanyNameInvalid,
                    "The company name must have 1 to {0} characters.", CompanySetup.CompanyNameMaxLength);
            }
            return companyName;
        }

        private CompanySummary RequireCompany(string? companyId)
        {
            string requested = (companyId ?? string.Empty).Trim();
            return CompanyRepository.GetCompanySummaries()
                .FirstOrDefault(company => string.Equals(company.CompanyId, requested, StringComparison.OrdinalIgnoreCase))
                ?? throw CompanyNotFound(requested);
        }

        private static UserMessageException CompanyNotFound(string companyId)
            => new(PolhemMessages.CompanyNotFound, "No company with id '{0}' exists.", companyId);

        private static UserMessageException CompanyDatabaseNotAvailable(string databaseId)
            => new(PolhemMessages.CompanyDatabaseNotAvailable, "The database '{0}' cannot be used for a new company.", databaseId);

        private static UserMessageException CompanyAlreadyExists(string companyId)
            => new(PolhemMessages.CompanyAlreadyExists, "A company with id '{0}' already exists.", companyId);

        private void WriteCompanyAudit(string companyId, ChangeKind changeKind, string action, Func<string> changes)
            => WriteTableAudit(CompanyTableName, companyId, changeKind, action, changes);

        private void WriteTableAudit(string tableName, string rowKey, ChangeKind changeKind, string action, Func<string> changes,
            (string UserId, string UserName)? actor = null)
        {
            if (!DeploymentAuditEnabled()) { return; }
            WriteAuditBestEffort(action, rowKey, () => WriteDeploymentAudit(tableName, rowKey, changeKind, changes(), action, actor));
        }
    }
}
