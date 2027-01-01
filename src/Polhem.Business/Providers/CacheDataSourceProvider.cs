using Polhem.Core;
using Polhem.Business.Permission;
using Polhem.Business.Session;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Logging;
using Polhem.Definition.Organization;
using Polhem.Definition.Security;
using Polhem.Definition.Storage;
using Polhem.Repository.Abstractions.AuditLog;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Business.Providers
{
    /// <summary>
    /// Default <see cref="ICacheDataSourceProvider"/>: reads each cache's data from the system
    /// repositories and shapes it into the definition-layer type the cache stores.
    /// </summary>
    /// <remarks>
    /// Repositories are obtained from <see cref="IRepositoryFactory"/> per call rather than
    /// injected one by one, mirroring how <see cref="Polhem.Business.Form.FormBusinessObject"/> obtains its form repository.
    /// A new database-backed cache therefore adds a method here and leaves this constructor alone.
    /// <para>
    /// The per-company snapshots resolve the company database themselves — the permission and
    /// department tables live in a company database, so the company record must be read first to
    /// obtain its <c>CompanyDatabaseId</c>.
    /// </para>
    /// </remarks>
    public sealed class CacheDataSourceProvider : ICacheDataSourceProvider
    {
        private readonly IRepositoryFactory _repositoryFactory;
        private readonly IServiceProvider _services;

        /// <summary>
        /// Initializes a new instance of the <see cref="CacheDataSourceProvider"/> class.
        /// </summary>
        /// <param name="repositoryFactory">Factory that builds framework repositories on demand.</param>
        /// <param name="services">
        /// Service provider used to resolve session-rebuild collaborators on first use.
        /// </param>
        public CacheDataSourceProvider(IRepositoryFactory repositoryFactory, IServiceProvider services)
        {
            _repositoryFactory = repositoryFactory ?? throw new ArgumentNullException(nameof(repositoryFactory));
            _services = services ?? throw new ArgumentNullException(nameof(services));
        }

        /// <inheritdoc/>
        /// <remarks>
        /// Rebuilding re-runs the derivations sign-in performed rather than restoring a snapshot:
        /// the seed carries only the token, the account, the expiry and the company, and roles, customization code
        /// and record-scope identity are recomputed here. That is what keeps a permission revoked
        /// after sign-in from surviving in the rebuilt session. An account whose password was changed since does not
        /// come back either, unless this session changed it.
        /// </remarks>
        public SessionInfo? GetSessionInfo(Guid accessToken)
        {
            // Resolved per call, not in the constructor: this provider is itself built lazily on a
            // cache miss, and the key provider can depend on the session service, which would close
            // a construction cycle back onto the cache container.
            var keyProvider = _services.GetRequiredService<IApiEncryptionKeyProvider>();
            // A provider whose key lives only inside the session cannot supply one for a session
            // that is no longer cached. Rebuilding anyway would produce a session that looks signed
            // in but fails every encrypted call, so the token is treated as dead instead.
            if (!keyProvider.SupportsSessionRebuild) { return null; }

            // No `common` database configured means there is no seed store to read, which is the
            // normal state for an in-process host that never wired one up. A session lookup must
            // answer "not a session" there rather than surfacing a connection-manager failure —
            // the caller is `AccessTokenValidator`, whose only question is whether the token
            // authenticates.
            if (!HasCommonDatabase()) { return null; }

            var seed = _repositoryFactory.Create<ISessionRepository>().GetSession(accessToken);
            if (seed != null && seed.OperatorRowId != Guid.Empty) { return RebuildOperatorSession(seed, keyProvider); }
            // A seed that names no company or no account row cannot say whose session it is. A row written before
            // sign-in chose the company (ADR-071) reads back that way.
            if (seed == null || StringUtilities.IsEmpty(seed.CompanyId) || seed.UserRowId == Guid.Empty) { return null; }

            var sessionInfo = new SessionInfo
            {
                AccessToken = seed.AccessToken,
                UserId = seed.UserId,
                UserName = seed.UserName,
                ExpiredAt = seed.EndTime,
                ApiEncryptionKey = keyProvider.GetKey(seed.AccessToken),
            };

            // Access is re-checked here, so an account disabled or a grant revoked after sign-in does not come back
            // into the company on the next rebuild.
            var binding = _services.GetRequiredService<SessionCompanyBinder>().Bind(sessionInfo, seed.CompanyId!, seed.UserRowId);
            if (binding == null) { return null; }
            if (!seed.MatchesAccountStamp(sessionInfo.AccountStamp))
            {
                // Either the account was given another password since this session signed in, or this session is changing
                // it right now and the seed was read just before. The second read tells the two apart.
                var latest = _repositoryFactory.Create<ISessionRepository>().GetSession(accessToken);
                if (latest == null || latest.UserRowId != seed.UserRowId
                    || !latest.MatchesAccountStamp(sessionInfo.AccountStamp)) { return null; }
            }

            var locale = _repositoryFactory.Create<ICompanyUserRepository>()
                .GetLocale(GroupAccounts.DatabaseOf(_services, binding.Company, sessionInfo.OwnerCompanyId), seed.UserRowId);
            var settings = _services.GetRequiredService<IDefineAccess>().GetSystemSettings();
            sessionInfo.TimeZone = StringUtilities.IsNotEmpty(locale.TimeZone) ? locale.TimeZone : settings.BackendConfiguration.DefaultTimeZone;
            sessionInfo.Culture = StringUtilities.IsNotEmpty(locale.Culture) ? locale.Culture : settings.CommonConfiguration.DefaultLanguage;

            return sessionInfo;
        }

        /// <summary>
        /// Rebuilds a deployment operator's session from its seed, if the account is still enabled and has the
        /// same password.
        /// </summary>
        /// <remarks>
        /// IMPORTANT: a seed that names a company or a company account as well is not rebuilt. An operator session
        /// enters no company (ADR-071 decision 10), and no write path produces a seed with both, so one that has them
        /// was not written by sign-in.
        /// </remarks>
        private SessionInfo? RebuildOperatorSession(SessionUser seed, IApiEncryptionKeyProvider keyProvider)
        {
            if (StringUtilities.IsNotEmpty(seed.CompanyId) || seed.UserRowId != Guid.Empty) { return null; }

            var repository = _repositoryFactory.Create<IOperatorRepository>();
            var account = repository.FindByRowId(seed.OperatorRowId);
            if (account is not { Enabled: true }) { return null; }
            if (!string.Equals(seed.OperatorStamp, account.SessionStamp, StringComparison.Ordinal))
            {
                // Either the password changed since this session signed in, or this session is changing it right now and
                // the seed was read just before the change committed. The second read tells the two apart.
                var latest = _repositoryFactory.Create<ISessionRepository>().GetSession(seed.AccessToken);
                if (latest == null || latest.OperatorRowId != seed.OperatorRowId
                    || !string.Equals(latest.OperatorStamp, account.SessionStamp, StringComparison.Ordinal)) { return null; }
                seed = latest;
            }
            if (StringUtilities.IsEmpty(seed.OperatorStamp)) { return null; }

            var locale = repository.GetLocale(account.RowId);
            var settings = _services.GetRequiredService<IDefineAccess>().GetSystemSettings();
            return new SessionInfo
            {
                AccessToken = seed.AccessToken,
                OperatorRowId = account.RowId,
                OperatorStamp = seed.OperatorStamp,
                UserId = account.OperatorId,
                UserName = StringUtilities.IsNotEmpty(account.OperatorName) ? account.OperatorName : account.OperatorId,
                ExpiredAt = seed.EndTime,
                ApiEncryptionKey = keyProvider.GetKey(seed.AccessToken),
                TimeZone = StringUtilities.IsNotEmpty(locale.TimeZone) ? locale.TimeZone : settings.BackendConfiguration.DefaultTimeZone,
                Culture = StringUtilities.IsNotEmpty(locale.Culture) ? locale.Culture : settings.CommonConfiguration.DefaultLanguage,
            };
        }

        /// <inheritdoc/>
        public OperatorInfo? GetOperatorInfo(Guid rowId)
        {
            if (!HasCommonDatabase()) { return null; }
            var account = _repositoryFactory.Create<IOperatorRepository>().FindByRowId(rowId);
            return account is { Enabled: true }
                ? new OperatorInfo(account.RowId, account.OperatorId, account.OperatorName, account.SessionStamp)
                : null;
        }

        /// <inheritdoc/>
        public IdentityProviderSet GetIdentityProviders(string scope)
        {
            // Only the operators have providers of their own, and a host without a common database has no store for them.
            return string.Equals(scope, IdentityProviderSet.OperatorScope, StringComparison.Ordinal) && HasCommonDatabase()
                ? new IdentityProviderSet(scope, _repositoryFactory.Create<IIdentityProviderRepository>().GetAll())
                : new IdentityProviderSet(scope, []);
        }

        /// <inheritdoc/>
        public CompanyInfo? GetCompanyInfo(string companyId)
        {
            return _repositoryFactory.Create<ICompanyRepository>().GetById(companyId);
        }

        /// <inheritdoc/>
        public CompanyRolePermissions? GetCompanyRolePermissions(string companyId)
        {
            var company = GetCompanyInfo(companyId);
            if (company == null) { return null; }

            string databaseId = company.CompanyDatabaseId;
            var repository = _repositoryFactory.Create<IRolePermissionRepository>();
            var grants = repository.GetRoleGrants(databaseId, company.CompanyId);
            var userRoles = repository.GetUserRoles(databaseId, company.CompanyId);
            var models = repository.GetPermissionModels(databaseId, company.CompanyId);
            var modelRules = repository.GetPermissionModelRules(databaseId, company.CompanyId);
            var modelMembers = repository.GetPermissionModelMembers(databaseId, company.CompanyId);
            return new CompanyRolePermissions(companyId, grants, userRoles, models, modelRules, modelMembers);
        }

        /// <inheritdoc/>
        public DepartmentTree? GetDepartmentTree(string companyId)
        {
            var company = GetCompanyInfo(companyId);
            if (company == null) { return null; }

            var rows = _repositoryFactory.Create<IDepartmentRepository>().GetDepartments(company.CompanyDatabaseId, company.CompanyId);
            return new DepartmentTree(companyId, rows);
        }

        /// <inheritdoc/>
        public CompanyAuditRules? GetCompanyAuditRules(string companyId)
        {
            var company = GetCompanyInfo(companyId);
            if (company == null) { return null; }

            var rules = _repositoryFactory.Create<IAuditRuleRepository>().GetRules(company.CompanyDatabaseId, company.CompanyId);
            return new CompanyAuditRules(companyId, rules);
        }

        /// <inheritdoc/>
        public ApiKeyInfo? GetApiKey(string sysId)
        {
            // Same guard as the session lookup: an in-process host with no `common` database has no
            // key store, and "no store" has to read as "no such key" rather than a connection-manager
            // failure.
            if (!HasCommonDatabase()) { return null; }

            return _repositoryFactory.Create<IApiKeyRepository>().GetEnabledById(sysId);
        }

        /// <inheritdoc/>
        /// <remarks>
        /// WARNING: no try/catch here, and none in the caller. A database failure must reach the
        /// validator so it can reject the call; turning it into a not-in-force state would silently
        /// reopen the key gate for the duration of an outage. Only the two definitive answers —
        /// no configured store, and a store whose table is absent or empty — report not-in-force.
        /// </remarks>
        public ApiKeyGateState GetApiKeyGateState()
        {
            if (!HasCommonDatabase()) { return new ApiKeyGateState { InForce = false }; }

            return _repositoryFactory.Create<IApiKeyRepository>().GetGateState();
        }

        /// <summary>
        /// Returns whether a <c>common</c> database is configured for this host.
        /// </summary>
        private bool HasCommonDatabase()
        {
            var databaseItems = _services.GetRequiredService<IDatabaseSettingsProvider>().Get().Items;
            return databaseItems?.GetOrDefault(DbCategoryIds.Common) != null;
        }
    }
}
