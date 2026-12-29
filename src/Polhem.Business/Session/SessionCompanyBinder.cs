using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Business.Session
{
    /// <summary>
    /// Applies a company context onto a session: checks that the account may work in the company, then snapshots the
    /// customization code, roles and record-scope row ids onto the session.
    /// </summary>
    /// <remarks>
    /// Shared by sign-in (<see cref="Polhem.Business.System.SystemBusinessObject.Login"/> and
    /// <see cref="Polhem.Business.System.SystemBusinessObject.CreateSession"/>) and by session rebuild, which must
    /// arrive at exactly the same session state — a rebuild that derived company context
    /// differently would silently hand the user a different set of permissions than the one they
    /// signed in with. Re-running the access check on rebuild is also what makes a disabled account or a revoked
    /// grant take effect: the session fails to come back rather than living on as a snapshot.
    /// </remarks>
    public sealed class SessionCompanyBinder
    {
        private readonly ICompanyInfoService _companyInfoService;
        private readonly IRepositoryFactory _repositoryFactory;
        private readonly IRolePermissionService _rolePermissionService;
        private readonly IEmployeeContextResolver _employeeContextResolver;
        private readonly IPermissionModelService _permissionModelService;

        /// <summary>
        /// Initializes a new <see cref="SessionCompanyBinder"/>.
        /// </summary>
        /// <param name="companyInfoService">Company record lookup.</param>
        /// <param name="repositoryFactory">Factory for the company account repository.</param>
        /// <param name="rolePermissionService">Per-company role permission snapshot.</param>
        /// <param name="employeeContextResolver">Record-scope identity resolver.</param>
        /// <param name="permissionModelService">The permission models each company runs on, which map a function to
        /// its model.</param>
        public SessionCompanyBinder(
            ICompanyInfoService companyInfoService,
            IRepositoryFactory repositoryFactory,
            IRolePermissionService rolePermissionService,
            IEmployeeContextResolver employeeContextResolver,
            IPermissionModelService permissionModelService)
        {
            _companyInfoService = companyInfoService ?? throw new ArgumentNullException(nameof(companyInfoService));
            _repositoryFactory = repositoryFactory ?? throw new ArgumentNullException(nameof(repositoryFactory));
            _rolePermissionService = rolePermissionService ?? throw new ArgumentNullException(nameof(rolePermissionService));
            _employeeContextResolver = employeeContextResolver ?? throw new ArgumentNullException(nameof(employeeContextResolver));
            _permissionModelService = permissionModelService ?? throw new ArgumentNullException(nameof(permissionModelService));
        }

        /// <summary>
        /// Binds <paramref name="sessionInfo"/> to the given company as the given account, or returns <c>null</c> when
        /// the company is unknown or disabled, or the account may not work in it.
        /// </summary>
        /// <param name="sessionInfo">The session to mutate.</param>
        /// <param name="companyId">The company the session signs in to.</param>
        /// <param name="userRowId">The account's row id in the company database's <c>st_user</c>.</param>
        /// <returns>The binding, or <c>null</c> when access is denied.</returns>
        /// <remarks>
        /// The account may work in the company when it is enabled and the company owns it or has an enabled grant for
        /// it (<see cref="ICompanyUserRepository.FindAccount(string, string, Guid)"/>). The failure modes collapse into
        /// a single <c>null</c> on purpose: distinguishing them would let a caller enumerate companies by probing which
        /// error comes back.
        /// <para>
        /// The account's login id, owner company and password stamp are written onto the session from the row read here.
        /// </para>
        /// </remarks>
        public SessionCompanyBinding? Bind(SessionInfo sessionInfo, string companyId, Guid userRowId)
        {
            ArgumentNullException.ThrowIfNull(sessionInfo);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
            companyId = CompanyInfo.NormalizeId(companyId);

            var companyInfo = _companyInfoService.Get(companyId);
            if (companyInfo == null) { return null; }

            var account = _repositoryFactory.Create<ICompanyUserRepository>()
                .FindAccount(companyInfo.CompanyDatabaseId, companyId, userRowId);
            if (account is not { Enabled: true }) { return null; }
            sessionInfo.UserId = account.UserId;
            sessionInfo.OwnerCompanyId = account.OwnerCompanyId;
            sessionInfo.AccountStamp = account.SessionStamp;

            // WARNING: Everything is resolved into locals first and published at the end as one
            // `SessionCompanyScope`. The same `SessionInfo` instance is shared by every concurrent
            // request carrying this access token, and `CompanyId` and `Roles` are the two inputs
            // `ScopeResolver` authorizes from; writing them one at a time would let a parallel request pair
            // one scope's company with another scope's roles.

            // Snapshot the user's roles for this company so the layer-1 Can check runs from
            // SessionInfo.Roles (sys_id) without re-hitting the database on every request.
            // IMPORTANT: read again for an account granted by another company. This server may still hold the roles of an
            // earlier grant, which were deleted with it, and the session would keep them until it ends.
            if (!string.Equals(account.OwnerCompanyId, companyId, StringComparison.OrdinalIgnoreCase)) { _rolePermissionService.Remove(companyId); }
            var snapshot = _rolePermissionService.Get(companyId);
            // Snapshot the user's record-scope identity (user/employee/department row ids) so
            // layer-2 scope filtering runs from the session without re-hitting the database. The
            // user row id also picks the user's roles: company tables name users by row id (ADR-071).
            var employeeContext = _employeeContextResolver.Resolve(account.RowId, companyInfo.CompanyDatabaseId, companyId);
            var roles = snapshot?.GetUserRoleIds(employeeContext.UserRowId).ToList() ?? [];
            // Compute the per-model capability snapshot once, here, where the roles and the
            // permission snapshot are both in hand — the client caches it to degrade UI elements
            // without any extra round-trip.
            var capabilities = snapshot?.GetAllowedByModel(roles) ?? [];
            // The same per function, from the decision the backend makes on each call: what the function offers, what
            // its model can grant, and what the roles hold on that model.
            var programCapabilities = _permissionModelService.Get(companyId)?.GetAllowedByProgId(capabilities)
                ?? new Dictionary<string, PermissionActions>(StringComparer.Ordinal);
            // The customization code is derived from the company (empty when the company ships no
            // customization); the session-level overlay reads it downstream.
            sessionInfo.CompanyScope = new SessionCompanyScope(
                companyId,
                companyInfo.CustomizeId,
                roles,
                employeeContext.UserRowId,
                employeeContext.EmployeeRowId,
                employeeContext.DeptRowId);

            return new SessionCompanyBinding(companyInfo, capabilities)
            {
                Account = account,
                UserRowId = employeeContext.UserRowId,
                EmployeeRowId = employeeContext.EmployeeRowId,
                ProgramCapabilities = programCapabilities,
            };
        }
    }
}
