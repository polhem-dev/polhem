using Polhem.Core;

namespace Polhem.Definition.Identity
{
    /// <summary>
    /// Backend session info that records runtime data for the connection established between a user and the server.
    /// </summary>
    public sealed class SessionInfo : IKeyObject, IUserInfo
    {
        private SessionCompanyScope _companyScope = SessionCompanyScope.None;

        #region IKeyObject Interface

        /// <summary>
        /// Gets the item key value.
        /// </summary>
        public string GetKey()
        {
            return this.AccessToken.ToString();
        }

        #endregion

        /// <summary>
        /// Gets or sets the access token.
        /// </summary>
        public Guid AccessToken { get; set; } = Guid.Empty;

        /// <summary>
        /// Gets or sets the expiration time (UTC) of the access token after a successful login.
        /// </summary>
        public DateTime ExpiredAt { get; set; }

        /// <summary>
        /// Gets or sets the user account ID.
        /// </summary>
        public string UserId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user name.
        /// </summary>
        public string UserName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the company that owns the account (<c>st_user.sys_company_id</c>).
        /// </summary>
        /// <remarks>
        /// The same as <see cref="CompanyId"/> unless a group account signed in to another company of its group
        /// through a grant. <see cref="UserId"/> is unique only within this company.
        /// </remarks>
        public string OwnerCompanyId { get; set; } = string.Empty;

        /// <summary>
        /// Gets the row id of the operator account (<c>st_operator.sys_rowid</c>) when this is a deployment operator's
        /// session; otherwise <see cref="Guid.Empty"/>.
        /// </summary>
        /// <remarks>
        /// Set when the session is created by <c>OperatorLogin</c> or rebuilt from its seed, and never changed. An
        /// operator session enters no company: <see cref="CompanyId"/> stays <c>null</c> (ADR-071 decision 10).
        /// </remarks>
        public Guid OperatorRowId { get; init; } = Guid.Empty;

        /// <summary>
        /// Gets or sets the stamp of the operator password this session vouches for (<see cref="OperatorInfo.SessionStamp"/>),
        /// or an empty string for a company account's session. The session is refused once the account's stamp differs.
        /// </summary>
        /// <remarks>
        /// Set at sign-in, and again when the operator changes the password through this very session, which is how that
        /// session outlives the change while the others end.
        /// </remarks>
        public string OperatorStamp { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the stamp of the company account's password this session vouches for
        /// (<see cref="SessionUser.AccountStamp"/>), or an empty string for an account with no password and for an
        /// operator's session.
        /// </summary>
        /// <remarks>
        /// It is compared when the session is created and when it is rebuilt from its seed, not on every call: a password
        /// reset ends the account's sessions by deleting them. Set again when the user changes the password through this
        /// very session.
        /// </remarks>
        public string AccountStamp { get; set; } = string.Empty;

        /// <summary>
        /// Gets whether this is a deployment operator's session (<see cref="OperatorRowId"/> is set).
        /// </summary>
        public bool IsOperator => OperatorRowId != Guid.Empty;

        /// <summary>
        /// Gets or sets the company-scoped values of this session as one snapshot.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Set by <c>SessionCompanyBinder</c> when the session is created at sign-in or rebuilt, and reset to
        /// <see cref="SessionCompanyScope.None"/> by <c>Logout</c>, always as one reference write. The instance is shared by
        /// every concurrent request carrying the access token, so a reader that needs more than one of
        /// the company-scoped values reads this property once and takes them all from the snapshot;
        /// reading <see cref="CompanyId"/> and then <see cref="Roles"/> can straddle a replacement.
        /// </para>
        /// <para>
        /// The individual properties below are views of this snapshot. They can be given in an object
        /// initializer, before the session is shared, but not assigned afterwards.
        /// </para>
        /// </remarks>
        public SessionCompanyScope CompanyScope
        {
            get => Volatile.Read(ref _companyScope);
            set => Volatile.Write(ref _companyScope, value ?? throw new ArgumentNullException(nameof(value)));
        }

        /// <summary>
        /// Gets the ID of the company this session signed in to.
        /// </summary>
        /// <remarks>
        /// <c>null</c> means the session has no company (it was signed out).
        /// Business operations that depend on a company context (FormBO, ReportBO, etc.)
        /// must reject requests with a <c>null</c> value via <c>CompanyNotEntered</c>.
        /// The value is set at sign-in, never changes for the life of the session (ADR-012), and is
        /// cleared by <c>Logout</c>.
        /// </remarks>
        public string? CompanyId
        {
            get => CompanyScope.CompanyId;
            init => _companyScope = Rebuild(companyId: value);
        }

        /// <summary>
        /// Gets the tenant customization code currently in effect for this session.
        /// </summary>
        /// <remarks>
        /// Empty means the standard (non-customized) deployment — every customization overlay
        /// short-circuits to the base layer. The value is derived from
        /// <see cref="CompanyInfo.CustomizeId"/> at sign-in and cleared by
        /// <c>Logout</c> (in step with <see cref="CompanyId"/>).
        /// </remarks>
        public string CustomizeId
        {
            get => CompanyScope.CustomizeId;
            init => _companyScope = Rebuild(customizeId: value);
        }

        /// <summary>
        /// Gets or sets the user culture (e.g., zh-TW, en-US). An empty value starts the language
        /// fall-back chain at the system default language.
        /// </summary>
        /// <remarks>
        /// The default is deliberately empty rather than a named culture, for the same reason as
        /// <see cref="TimeZone"/>: hard-coding <c>zh-TW</c> made the language service's fallback
        /// path unreachable for every logged-in call and silently bound the framework to one
        /// region. Login fills this from <c>st_user.culture</c>, falling back to
        /// <see cref="Polhem.Definition.Settings.CommonConfiguration.DefaultLanguage"/>, and returns it to
        /// the client in the login response.
        /// </remarks>
        public string Culture { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user time zone (IANA format recommended, e.g., Asia/Taipei).
        /// An empty value means UTC.
        /// </summary>
        /// <remarks>
        /// The default is deliberately empty rather than a named zone. Every layer that consumes
        /// this value — <see cref="Polhem.Core.FrameworkClock"/>, <c>DateTimeZoneConverter</c> and
        /// <c>PayloadZoneConverter</c> — already treats a blank zone as UTC, and hard-coding a
        /// zone here made that path unreachable while silently binding the framework to a single
        /// region. Login fills this from <c>st_user.time_zone</c>, falling back to
        /// <see cref="Polhem.Definition.Settings.BackendConfiguration.DefaultTimeZone"/>.
        /// </remarks>
        public string TimeZone { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the API encryption key used for bidirectional data encryption between the client and server.
        /// This key is dynamically generated by the server and returned to the client at login.
        /// </summary>
        public byte[] ApiEncryptionKey { get; set; } = Array.Empty<byte>();

        /// <summary>
        /// Gets the role ids assigned to the user within the current company.
        /// </summary>
        /// <remarks>
        /// Populated at sign-in (each id is an <c>st_role.sys_id</c>); the layer-1 permission check
        /// OR-merges these roles' grants. Cleared by <c>Logout</c> in step with <see cref="CompanyId"/>.
        /// </remarks>
        public IReadOnlyList<string> Roles
        {
            get => CompanyScope.Roles;
            init => _companyScope = Rebuild(roles: value);
        }

        /// <summary>
        /// Gets the current user's row id (<c>st_user.sys_rowid</c>) in the company database.
        /// </summary>
        /// <remarks>
        /// Resolved and snapshotted at sign-in, for record-scope <c>Own</c> filtering and for reading the
        /// account when the session is rebuilt. Cleared by <c>Logout</c> in step with <see cref="CompanyId"/>.
        /// </remarks>
        public Guid UserRowId
        {
            get => CompanyScope.UserRowId;
            init => _companyScope = Rebuild(userRowId: value);
        }

        /// <summary>
        /// Gets the current user's linked employee row id (<c>st_employee.sys_rowid</c>) in
        /// the session's company.
        /// </summary>
        /// <remarks>
        /// Resolved and snapshotted at sign-in for record-scope <c>Own</c> filtering;
        /// <see cref="System.Guid.Empty"/> when the user has no employee in this company (or the
        /// session has no company). Cleared by <c>Logout</c>.
        /// </remarks>
        public Guid EmployeeRowId
        {
            get => CompanyScope.EmployeeRowId;
            init => _companyScope = Rebuild(employeeRowId: value);
        }

        /// <summary>
        /// Gets the current user's department row id (<c>st_employee.dept_rowid</c>) in the
        /// session's company.
        /// </summary>
        /// <remarks>
        /// Resolved and snapshotted at sign-in for record-scope <c>Dept</c> /
        /// <c>DeptAndSub</c> filtering; <see cref="System.Guid.Empty"/> when the user has no employee
        /// or no department (or the session has no company). Cleared by <c>Logout</c>.
        /// </remarks>
        public Guid DeptRowId
        {
            get => CompanyScope.DeptRowId;
            init => _companyScope = Rebuild(deptRowId: value);
        }

        /// <summary>
        /// Returns the current scope with the given values replaced; used by the init accessors only.
        /// </summary>
        private SessionCompanyScope Rebuild(
            string? companyId = null, string? customizeId = null, IEnumerable<string>? roles = null,
            Guid? userRowId = null, Guid? employeeRowId = null, Guid? deptRowId = null)
        {
            var current = _companyScope;
            return new SessionCompanyScope(
                companyId ?? current.CompanyId,
                customizeId ?? current.CustomizeId,
                roles ?? current.Roles,
                userRowId ?? current.UserRowId,
                employeeRowId ?? current.EmployeeRowId,
                deptRowId ?? current.DeptRowId);
        }

        /// <summary>
        /// Returns a string representation of this object.
        /// </summary>
        public override string ToString()
        {
            return $"{UserId} : {UserName}";
        }
    }
}
