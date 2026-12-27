using System.Data.Common;
using System.Net.Sockets;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Core.Security;
using Polhem.Definition;
using Polhem.Definition.Attributes;
using Polhem.Definition.Logging;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;
using Polhem.Business.Permission;
using Polhem.Business.Security;
using Polhem.Business.Session;
using Polhem.Definition.Identity;
using Polhem.Definition.Security;
using Polhem.Definition.Language;

namespace Polhem.Business.System
{
    /// <summary>
    /// Session / authentication half of <see cref="SystemBusinessObject"/> (sign-in to a company, logout and session
    /// creation). Split out for file size only.
    /// </summary>
    public partial class SystemBusinessObject
    {
        /// <summary>
        /// Signs in to a company: verifies the account in the company's database and binds the new session to the
        /// company for its lifetime.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// The account is looked up in the company database's <c>st_user</c>, and when the company owns none with the login id,
        /// among the accounts of the group's head company with an enabled grant to it, in that company's database (ADR-071).
        /// A wrong password for the company's own account ends there. A disabled account, a disabled grant, an unknown or disabled
        /// company and a wrong password all fail with the same
        /// <see cref="PolhemMessages.LoginInvalidCredentials"/> message, so a caller learns neither which company ids
        /// exist nor which accounts a company has.
        /// <para>
        /// A session belongs to one company (ADR-012). Working in another company means signing in again, which
        /// issues a separate session.
        /// </para>
        /// </remarks>
        [ApiAccessControl(ApiProtectionLevel.Public, ApiAccessRequirement.Anonymous)]
        public virtual LoginResult Login(LoginArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            string companyId = CompanyInfo.NormalizeId(args.CompanyId ?? string.Empty);

            // IMPORTANT: refused before the tracker and the key derivation see the input, and audited with the ids cut
            // to their limits. Login is anonymous, and an id of any length was kept as a tracker key for minutes and
            // queued for the audit whole.
            if (!IsAcceptableCredential(args) || !CompanyInfo.IsValidId(companyId))
            {
                WriteLoginAudit(LoginEvent.LoginFailed, Truncate(args.UserId, MaxLoginUserIdLength),
                    AuditedCompanyId(companyId), null, null, null, "Credentials not accepted.", LoginSource);
                throw new UserMessageException(PolhemMessages.LoginInvalidCredentials, "Invalid username or password.");
            }

            // 0. Take a place among the attempts the lockout allows before the slow password check, so requests sent
            // together cannot all pass a check made ahead of it. The place is given back when the method leaves.
            // `AddPolhemFramework` registers a tracker by default; a host that removes it runs without lockout.
            using var attempt = LoginAttempt.TryBegin(Services.GetService<ILoginAttemptTracker>(), companyId, args.UserId);
            if (attempt is null)
            {
                WriteLoginAudit(LoginEvent.LockedOut, args.UserId, companyId, null, null, null, "Account temporarily locked.", LoginSource);
                throw new UserMessageException(PolhemMessages.LoginAccountLocked,
                    "Account is temporarily locked due to too many failed login attempts. Please try again later.");
            }

            // 1. Authenticate the credentials in the company's database, then bind a session to the company. Binding
            // re-reads the account, so a disabled account or grant fails here whatever an override answered.
            var company = Services.GetRequiredService<ICompanyInfoService>().Get(companyId);
            Guid userRowId;
            if (company is null)
            {
                // An unknown company spends the same key derivation a wrong password does.
                PasswordHasher.VerifyPassword(args.Password ?? string.Empty, s_timingDecoyHash.Value);
                userRowId = Guid.Empty;
            }
            else
            {
                userRowId = AuthenticateUser(args, company);
            }
            var session = userRowId == Guid.Empty
                ? null
                : CreateSessionInfo(company!.CompanyId, userRowId, s_defaultSessionLifetime);
            if (session is null)
            {
                attempt.RecordFailure();
                WriteLoginAudit(_isGrantLocked ? LoginEvent.LockedOut : LoginEvent.LoginFailed, args.UserId, companyId,
                    company?.CompanyName, null, null,
                    _isGrantLocked ? "Account temporarily locked." : "Invalid username or password.", LoginSource);
                throw new UserMessageException(PolhemMessages.LoginInvalidCredentials, "Invalid username or password.");
            }

            // Clear failed attempt history on successful login
            attempt.Succeed();

            var (sessionInfo, binding) = session.Value;
            byte[] encryptionKey = sessionInfo.ApiEncryptionKey;
            WriteLoginAudit(LoginEvent.LoginSucceeded, sessionInfo.UserId, binding.Company.CompanyId, binding.Company.CompanyName,
                sessionInfo.UserName, sessionInfo.AccessToken, null, LoginSource);

            // 2. Return the encrypted key, the access token and the company context
            string encryptedKey = string.Empty;
            if (StringUtilities.IsNotEmpty(args.ClientPublicKey))
            {
                encryptedKey = RsaCryptor.EncryptWithPublicKey(
                    Convert.ToBase64String(encryptionKey),
                    args.ClientPublicKey
                );
            }

            return new LoginResult
            {
                AccessToken = sessionInfo.AccessToken,
                ExpiredAt = sessionInfo.ExpiredAt,
                ApiEncryptionKey = encryptedKey,
                UserId = sessionInfo.UserId,
                UserName = sessionInfo.UserName,
                TimeZone = sessionInfo.TimeZone,
                Culture = sessionInfo.Culture,
                Company = binding.Company,
                Capabilities = new Dictionary<string, PermissionActions>(binding.Capabilities, StringComparer.Ordinal),
                ProgramCapabilities = new Dictionary<string, PermissionActions>(binding.ProgramCapabilities, StringComparer.Ordinal),
                UserRowId = binding.UserRowId,
                EmployeeRowId = binding.EmployeeRowId,
            };
        }

        /// <summary>
        /// Destroys the current session.
        /// </summary>
        /// <param name="args">The input arguments (currently carries no fields).</param>
        /// <remarks>
        /// The method requires authentication, so a call through the API with an unknown or expired access token is
        /// refused before it runs; the client's <c>SystemApiConnector.LogoutAsync</c> treats that
        /// refusal as already signed out. Called directly, it succeeds on such a token without error. The clean-up
        /// sequence is: clear the company context on the cached session (so a consumer still holding the instance
        /// sees it signed out), delete the seed from <c>st_session</c>, then remove the session entry from the cache.
        /// Deleting the seed announces the ended session on the cache-notify channel, so another server that has cached
        /// it stops accepting the token once it polls.
        /// </remarks>
        [ApiAccessControl(ApiProtectionLevel.Public, ApiAccessRequirement.Authenticated)]
        public virtual LogoutResult Logout(LogoutArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);

            // Get-and-clear company context first so any consumer holding a SessionInfo
            // reference sees the clean state before the cache entry disappears.
            var sessionInfo = SessionInfoService.Get(AccessToken);
            // Read before the scope is cleared, so the audit entry names the company the user signs out of.
            string? companyId = sessionInfo?.CompanyId;
            string? companyName = string.IsNullOrEmpty(companyId)
                ? null
                : Services.GetService<ICompanyInfoService>()?.Get(companyId)?.CompanyName;
            if (sessionInfo != null && companyId != null)
            {
                sessionInfo.CompanyScope = SessionCompanyScope.None;
                SessionInfoService.Set(sessionInfo);
            }

            // An operator's session has no company; its entries carry the placeholder in its place.
            bool isOperator = sessionInfo is { IsOperator: true };
            WriteLoginAudit(LoginEvent.Logout, sessionInfo?.UserId,
                isOperator ? OperatorInfo.CompanyPlaceholder : companyId,
                isOperator ? OperatorInfo.CompanyPlaceholder : companyName, sessionInfo?.UserName,
                AccessToken, null, LogoutSource);
            // WARNING: the seed must go before the cache entry, and it must go at all. Sessions are
            // rebuilt from `st_session`, so clearing only the cache would let the very next request
            // restore this token from its row — sign-out would do nothing. Deleting the row first
            // also means a failure here surfaces as a failed sign-out rather than a silent one.
            SessionRepository.DeleteSession(AccessToken);
            SessionInfoService.Remove(AccessToken);
            return new LogoutResult();
        }

        // Hashing a random secret gives a hash no password matches, at the current iteration count. The company
        // database's account lookup keeps its own decoy for an unknown account.
        private static readonly Lazy<string> s_timingDecoyHash =
            new(() => PasswordHasher.HashPassword(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))));

        private const string LoginSource = "System.Login";

        /// <summary>
        /// Gets the longest user id <see cref="Login"/> accepts, in characters. A longer one is refused as invalid
        /// credentials before the lockout tracker or <see cref="AuthenticateUser"/> sees it, and the failed sign-in is
        /// audited with the id cut to this length.
        /// </summary>
        /// <remarks>
        /// The default is <see cref="UserInfo.UserIdMaxLength"/>, the width of the framework's own account table.
        /// A subclass whose <see cref="AuthenticateUser"/> checks another directory with longer ids raises it.
        /// </remarks>
        protected virtual int MaxLoginUserIdLength => UserInfo.UserIdMaxLength;

        // Counted in Unicode characters, as PostgreSQL and MySQL count a column's width, so a stored id with characters
        // outside the BMP still signs in. The UTF-16 length is checked first and bounds the cost of counting.
        private bool IsAcceptableCredential(LoginArgs args)
            => WithinCharacters(args.UserId, MaxLoginUserIdLength)
               && WithinCharacters(args.Password, PasswordPolicy.MaxLength);

        private static bool WithinCharacters(string? value, int max)
        {
            if (value is null || value.Length <= max) { return true; }
            return value.Length <= 2 * max && value.EnumerateRunes().Count() <= max;
        }

        // Anything that starts with the operator placeholder is left out: a caller naming it as a company must not write
        // an entry that reads as an operator's, which one padded past the cut would. No company id contains it.
        private static string? AuditedCompanyId(string companyId)
            => companyId.Trim().StartsWith(OperatorInfo.CompanyPlaceholder, StringComparison.Ordinal)
                ? null : Truncate(companyId, CompanyInfo.CompanyIdMaxLength);

        private static string? Truncate(string? value, int length)
        {
            if (value is null || value.Length <= length) { return value; }
            return value[..(length > 0 && char.IsHighSurrogate(value[length - 1]) ? length - 1 : length)];
        }
        private const string LogoutSource = "System.Logout";
        private const string CreateSessionSource = "System.CreateSession";

        /// <summary>
        /// How long a session issued by <see cref="Login"/> stays valid.
        /// </summary>
        private static readonly TimeSpan s_defaultSessionLifetime = TimeSpan.FromHours(1);

        /// <summary>
        /// Builds a session for an already-identified account, binds it to the company, persists its seed, and puts it
        /// in the cache. Shared by <see cref="Login"/> and <see cref="CreateSession"/>, which differ only in whether a
        /// credential check preceded them.
        /// </summary>
        /// <param name="companyId">The company the session signs in to.</param>
        /// <param name="userRowId">The account's row id in the company database's <c>st_user</c>.</param>
        /// <param name="lifetime">How long the session stays valid.</param>
        /// <param name="allowList">
        /// The accounts a session may be issued for; <c>null</c> when a credential was checked instead.
        /// </param>
        /// <returns>
        /// The session, already persisted and cached, with its binding; <c>null</c> when the account may not work in
        /// the company (<see cref="SessionCompanyBinder.Bind"/>) or is not listed, or was disabled or given another
        /// password meanwhile, or the company was disabled, in which case no session is left behind.
        /// </returns>
        /// <remarks>
        /// WARNING: the seed is written before the cache entry, and that order is not incidental.
        /// The two inconsistent states are not equally bad — a seed with no cache entry is rebuilt
        /// on the next request, while a cache entry with no seed is a token that dies at the next
        /// restart and does not exist at all on another node, which the client has no way to know.
        ///
        /// A failed seed write therefore fails the whole operation rather than being swallowed:
        /// handing back a token that is already doomed defers the fault to some later request,
        /// where it is far harder to diagnose.
        /// </remarks>
        private (SessionInfo Session, SessionCompanyBinding Binding)? CreateSessionInfo(string companyId, Guid userRowId,
            TimeSpan lifetime, ServiceSessionAllowList? allowList = null)
        {
            // The access token has to exist before the key: a deriving provider takes it as key
            // material, which is what makes the key recoverable when the session is rebuilt.
            var accessToken = Guid.NewGuid();
            var sessionInfo = new SessionInfo
            {
                AccessToken = accessToken,
                ExpiredAt = DateTime.UtcNow.Add(lifetime),
            };
            var binding = Services.GetRequiredService<SessionCompanyBinder>().Bind(sessionInfo, companyId, userRowId);
            if (binding?.Account is null) { return null; }
            // The password was given another value after it was verified: whoever signed in with the old one stays out.
            if (_verifiedAccount is { } verified && verified.UserRowId == userRowId
                && !string.Equals(verified.Stamp, sessionInfo.AccountStamp, StringComparison.Ordinal)) { return null; }
            // The bound account's stored id is checked, not the requested one, which the database may match by its own
            // rules, and not an earlier read, which a rename could have made stale.
            if (allowList is not null && !allowList.Contains(binding.Company.CompanyId, binding.Account.UserId)) { return null; }

            // A user with a blank name is a legitimate row, so the display name falls back to the
            // account id rather than leaving the session's UserName empty.
            sessionInfo.UserName = StringUtilities.IsNotEmpty(binding.Account.UserName)
                ? binding.Account.UserName
                : binding.Account.UserId;
            ApplyUserLocale(sessionInfo, binding.Company);
            sessionInfo.ApiEncryptionKey = Services.GetRequiredService<IApiEncryptionKeyProvider>()
                .GenerateKeyForLogin(accessToken);

            SessionRepository.InsertSession(CreateSeed(sessionInfo));
            SessionInfoService.Set(sessionInfo);
            if (!IsAccountUnchanged(binding, sessionInfo.AccountStamp) || !IsCompanyEnabled(binding.Company.CompanyId))
            {
                SessionRepository.DeleteSession(accessToken);
                SessionInfoService.Remove(accessToken);
                return null;
            }
            GroupAccounts.RepairProjection(Services, binding.Company, binding.Account);
            return (sessionInfo, binding);
        }

        /// <summary>
        /// Reads the account again once its session is stored: still enabled, with the same password.
        /// </summary>
        /// <remarks>
        /// IMPORTANT: the read has to follow the insert of the seed. Disabling an account and resetting its password store
        /// the change first and then end the sessions they find, so a sign-in under way is either found there or sees the
        /// change here. Read any earlier, both could miss each other and leave a session of the old password in the cache.
        /// </remarks>
        private bool IsAccountUnchanged(SessionCompanyBinding binding, string stamp)
        {
            var account = Services.GetRequiredService<IRepositoryFactory>().Create<ICompanyUserRepository>()
                .FindAccount(binding.Company.CompanyDatabaseId, binding.Company.CompanyId, binding.Account!.RowId);
            return account is { Enabled: true } && string.Equals(account.SessionStamp, stamp, StringComparison.Ordinal);
        }

        /// <summary>
        /// Reads the company again once the session is stored.
        /// </summary>
        /// <remarks>
        /// IMPORTANT: read from the database and after the insert of the seed, for the reason
        /// <see cref="IsAccountUnchanged"/> gives. The binding's company comes from a cache, which on another server than
        /// the one that disabled the company is out of date until that server polls.
        /// </remarks>
        private bool IsCompanyEnabled(string companyId)
            => Services.GetRequiredService<IRepositoryFactory>().Create<ICompanyRepository>().GetById(companyId) is not null;

        /// <summary>
        /// Gets the session seed repository.
        /// </summary>
        private ISessionRepository SessionRepository
            => Services.GetRequiredService<IRepositoryFactory>().Create<ISessionRepository>();

        /// <summary>
        /// Projects a session onto the seed persisted in <c>st_session</c>: the values that cannot
        /// be derived again. Everything else is recomputed when the session is rebuilt.
        /// </summary>
        /// <param name="sessionInfo">The live session.</param>
        private static SessionUser CreateSeed(SessionInfo sessionInfo)
        {
            return new SessionUser
            {
                AccessToken = sessionInfo.AccessToken,
                UserId = sessionInfo.UserId,
                UserName = sessionInfo.UserName,
                EndTime = sessionInfo.ExpiredAt,
                CompanyId = sessionInfo.CompanyId,
                OwnerCompanyId = sessionInfo.OwnerCompanyId,
                UserRowId = sessionInfo.UserRowId,
                AccountStamp = sessionInfo.AccountStamp,
            };
        }

        /// <summary>
        /// Writes a login-axis audit entry when audit logging and its login category are both
        /// enabled. Resolved through the <see cref="IBusinessObjectContext.Services"/> escape hatch (same
        /// pattern as <see cref="ILoginAttemptTracker"/>); a no-op when disabled.
        /// </summary>
        /// <remarks>
        /// The company is the one the sign-in named. With the login id it names the account: ADR-071 makes login ids
        /// unique among the accounts that can enter one company, a check that belongs to the write paths that create an
        /// account and add a grant.
        /// </remarks>
        private void WriteLoginAudit(LoginEvent loginEvent, string? userId, string? companyId, string? companyName,
            string? userName, Guid? accessToken, string? failReason, string source)
        {
            var options = Services.GetService<AuditLogOptions>();
            if (options is not { Enabled: true, LoginEnabled: true }) { return; }

            Services.GetService<IAuditLogWriter>()?.Write(new LoginAuditEntry
            {
                Event = loginEvent,
                UserId = userId,
                UserName = userName,
                CompanyId = StringUtilities.IsNotEmpty(companyId) ? companyId : null,
                CompanyName = companyName,
                TokenFingerprint = accessToken.HasValue ? AccessTokenHasher.ComputeFingerprint(accessToken.Value) : null,
                // Which application attempted the sign-in. This is the axis where it matters most:
                // a burst of failures from one application reads very differently from the same
                // burst spread across several.
                ApiKeyId = ApiKeyId,
                ApiKeyName = ApiKeyName,
                FailReason = failReason,
                Source = source,
            });
        }

        /// <summary>
        /// Validates the credentials against the company's accounts.
        /// </summary>
        /// <param name="args">The login arguments.</param>
        /// <param name="company">The company the sign-in names; it exists and is enabled.</param>
        /// <returns>
        /// The row id of the account in <c>st_user</c> of its owner's database, or <see cref="Guid.Empty"/> when authentication
        /// failed.
        /// </returns>
        /// <remarks>
        /// The default implementation finds the account with
        /// <see cref="ICompanyUserRepository.FindAccount(string, string, string)"/> (owned by the company, or a group
        /// account granted to it) and verifies the password against the stored hash with
        /// <see cref="ICompanyUserRepository.VerifyPassword"/>. Override in subclasses that check the credential
        /// against something else (a directory service, an identity provider); the override still returns the row of
        /// the account the person works as, because roles, record scope and the session seed all name
        /// the account by that row.
        /// <para>
        /// Whatever an override returns, <see cref="Login"/> then binds the session through
        /// <see cref="SessionCompanyBinder"/>, which refuses an account that is disabled or that the company cannot
        /// see, with the same message as a wrong password.
        /// </para>
        /// <para>
        /// WARNING: an unknown user and a wrong password must stay indistinguishable to the caller.
        /// <c>Login</c> reports both with the same message (<c>SystemBusinessObjectAuthenticationTests</c>
        /// covers the message). For the timing, the framework's <see cref="ICompanyUserRepository.VerifyPassword"/>
        /// runs a key derivation at the current iteration count for an account it cannot find, which
        /// narrows the difference but does not remove it: an account whose hash was stored with fewer
        /// iterations verifies faster until its next sign-in rehashes it, and nothing measures the
        /// response time. An override that returns early for an unknown account widens the difference.
        /// </para>
        /// <para>
        /// WARNING: <see cref="Login"/> counts failures under the login id as the caller wrote it, and the framework's
        /// <see cref="LoginAttemptTracker"/> tells ids apart by <see cref="StringComparison.OrdinalIgnoreCase"/>. The
        /// default implementation therefore refuses an account whose stored id, read without spaces around it, differs from
        /// the given one by more than letter case, even when the database matches the two (trailing spaces, width, accents). An override whose
        /// directory accepts several spellings of one id has to refuse the others as well, or each spelling gets
        /// failure attempts of its own.
        /// </para>
        /// <para>
        /// WARNING: only the default implementation counts the sign-ins through all grants of an account together. With an
        /// override that does not call it, every company the account was granted to allows failure attempts of its own; an
        /// override that calls it and then checks a second factor finds that count already cleared by the correct password.
        /// Such an override limits the attempts across companies itself.
        /// </para>
        /// </remarks>
        protected virtual Guid AuthenticateUser(LoginArgs args, CompanyInfo company)
        {
            ArgumentNullException.ThrowIfNull(args);
            ArgumentNullException.ThrowIfNull(company);

            var repo = Services.GetRequiredService<IRepositoryFactory>().Create<ICompanyUserRepository>();
            var account = StringUtilities.IsEmpty(args.UserId)
                ? null
                : FindSignInAccount(repo, company, args.UserId);
            // WARNING: as in `OperatorLogin`, the database may match an id the tracker counts as another one. Accepting
            // such a match would give each spelling its own failure count and defeat the lockout. The decoy
            // verification below then runs, as for an unknown account.
            if (account is not null && !string.Equals(account.UserId, args.UserId, StringComparison.OrdinalIgnoreCase))
            {
                account = null;
            }
            // The sign-ins through every grant of an account count together as well (`GrantSignInLockout`). A lock there is
            // answered like a wrong password, so the caller does not learn that the account belongs to another company.
            bool isGranted = account is not null && !StringUtilities.IsEquals(account.OwnerCompanyId, company.CompanyId);
            using var grantAttempt = isGranted
                ? LoginAttempt.TryBegin(Services.GetService<ILoginAttemptTracker>(), account!.OwnerCompanyId, GrantSignInLockout.IdOf(account.RowId))
                : null;
            _isGrantLocked = isGranted && grantAttempt is null;
            var rowId = _isGrantLocked ? Guid.Empty : account?.RowId ?? Guid.Empty;
            string databaseId = account is null ? company.CompanyDatabaseId : GroupAccounts.DatabaseOf(Services, company, account.OwnerCompanyId);
            if (!repo.VerifyPassword(databaseId, rowId, args.Password ?? string.Empty, out string stamp))
            {
                grantAttempt?.RecordFailure();
                return Guid.Empty;
            }
            grantAttempt?.Succeed();
            _verifiedAccount = (rowId, stamp);
            return rowId;
        }

        /// <summary>
        /// Finds the account a login id names in a company, and none when the head company's database, which only granted
        /// accounts need, does not answer.
        /// </summary>
        /// <remarks>
        /// IMPORTANT: that database is asked only for an id the company does not own. An error to the caller would therefore tell
        /// which ids the company owns, and the attempt would be neither counted nor audited. The answer still takes as long as the
        /// connection attempt does, so its time can tell the two apart while the outage lasts.
        /// </remarks>
        private CompanyUserRow? FindSignInAccount(ICompanyUserRepository repository, CompanyInfo company, string userId)
        {
            try
            {
                return repository.FindAccount(company.CompanyDatabaseId, company.CompanyId, userId);
            }
            catch (Exception ex) when (ex is DbException or InvalidOperationException or TimeoutException or KeyNotFoundException
                    or ArgumentException or SocketException
                && Services.GetService<GroupDeployment>() is { IsGroup: true } group && !group.IsHeadCompany(company.CompanyId))
            {
                // This read needs the company's own database alone, so it throws when that one is the cause.
                repository.GetUserId(company.CompanyDatabaseId, Guid.NewGuid());
                Services.GetService<ILoggerFactory>()?.CreateLogger<SystemBusinessObject>().LogError(ex,
                    "The accounts the head company granted to '{CompanyId}' could not be read, so none of them can sign in there.", company.CompanyId);
                return null;
            }
        }

        // The account and the password the default authentication verified. An override that checks another directory
        // leaves it unset, and the session then goes by the password stored when it is bound.
        private (Guid UserRowId, string Stamp)? _verifiedAccount;

        // Whether the default authentication refused a granted account because of its lock; only the audit says so.
        private bool _isGrantLocked;

        /// <summary>
        /// Fills <see cref="SessionInfo.TimeZone"/> and <see cref="SessionInfo.Culture"/> from the account's
        /// <c>st_user</c> row in its owner's database, falling back to
        /// <see cref="BackendConfiguration.DefaultTimeZone"/> and
        /// <see cref="CommonConfiguration.DefaultLanguage"/> respectively.
        /// </summary>
        /// <param name="sessionInfo">The session being created; its <see cref="SessionInfo.UserRowId"/> is set.</param>
        /// <param name="company">The company the session signs in to.</param>
        /// <remarks>
        /// The session's zone is the authority for every user-facing date the framework produces —
        /// neither the device's zone nor the server machine's, so that filing a Taipei leave request
        /// from New York still defaults to the Taipei date (ADR-032 D12). The culture is the
        /// authority for every string the language service resolves for this session.
        ///
        /// An unset or blank account value falls back to the deployment-wide default rather than failing the sign-in.
        /// A deployment that wants UTC sets <c>DefaultTimeZone</c> to an empty string.
        ///
        /// The account row is the one in the database of the company that owns the account, which for an account granted by
        /// the group's head company can be another one than <paramref name="company"/>'s (ADR-071). Both values are read in a single query because both are
        /// needed on every sign-in and live in the same row.
        /// </remarks>
        protected virtual void ApplyUserLocale(SessionInfo sessionInfo, CompanyInfo company)
        {
            ArgumentNullException.ThrowIfNull(sessionInfo);
            ArgumentNullException.ThrowIfNull(company);

            var repo = Services.GetRequiredService<IRepositoryFactory>().Create<ICompanyUserRepository>();
            var locale = repo.GetLocale(GroupAccounts.DatabaseOf(Services, company, sessionInfo.OwnerCompanyId), sessionInfo.UserRowId);
            var settings = DefineAccess.GetSystemSettings();
            sessionInfo.TimeZone = StringUtilities.IsNotEmpty(locale.TimeZone)
                ? locale.TimeZone
                : settings.BackendConfiguration.DefaultTimeZone;
            sessionInfo.Culture = StringUtilities.IsNotEmpty(locale.Culture)
                ? locale.Culture
                : settings.CommonConfiguration.DefaultLanguage;
        }

        private const int MaxExpiresInSeconds = 86400; // 24 hours

        /// <summary>
        /// Creates a session in a company for the account with the given login id. Restricted to local calls without an
        /// access token, and to the accounts the host lists.
        /// </summary>
        /// <remarks>
        /// <para>
        /// This issues an access token from a login id alone — it performs no credential check,
        /// which is what separates it from <see cref="Login"/>. That makes it a trusted-caller
        /// operation, so it is <see cref="ApiProtectionLevel.LocalOnly"/>: a remote caller able to
        /// reach it could mint a token for any account, including an administrator.
        /// </para>
        /// <para>
        /// It is the password-free counterpart of <see cref="Login"/>, for a background service
        /// that needs to run work through a business object on a user's behalf. It therefore takes
        /// exactly the same construction path — account lookup in the company's database, binding to the company,
        /// locale, encryption key, seed, cache — minus the credential check. The session is bound to the company when
        /// it is created, as a signed-in one is.
        /// </para>
        /// <para>
        /// The host names the accounts in its own configuration (<see cref="ServiceSessionAllowList"/>, in a host built
        /// with <c>AddPolhemBackend</c> the <c>Polhem:ServiceSessions</c> section). None is listed by default. Only the
        /// host's own code may call the method: a front end that hosts the backend makes local calls for its users, so a
        /// call that carries an access token is refused, an operator's included, because an operator does not enter a
        /// company.
        /// </para>
        /// <para>
        /// The login audit records an issued session as <see cref="LoginEvent.ServiceSessionCreated"/>, and a local call
        /// refused for its access token or its account as <see cref="LoginEvent.LoginFailed"/> with the reason, which
        /// the exception does not give.
        /// </para>
        /// </remarks>
        /// <param name="args">The input arguments.</param>
        /// <exception cref="NotSupportedException">
        /// Thrown when the business object was not constructed for a local call, or carries an access token.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the company or the account does not exist, the account may not work in the company, or the host
        /// does not list it. The message is the same in every case.
        /// </exception>
        [ApiAccessControl(ApiProtectionLevel.LocalOnly, ApiAccessRequirement.Anonymous)]
        public virtual CreateSessionResult CreateSession(CreateSessionArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            // Defence in depth, as in SaveDefine: ApiAccessValidator only runs on the JSON-RPC
            // dispatch path, so a caller constructing the BO directly never passes through it. This
            // method mints a token for any account without a credential, which makes it the one
            // LocalOnly method that most needs the second line.
            if (!IsLocalCall)
                throw new NotSupportedException("CreateSession is restricted to local calls.");
            string companyId = CompanyInfo.NormalizeId(args.CompanyId ?? string.Empty);
            if (AccessToken != Guid.Empty)
            {
                AuditRefusedServiceSession(companyId, null, args.UserId, "Service session refused: the call carries an access token.");
                throw new NotSupportedException("CreateSession is restricted to calls without an access token.");
            }
            if (args.ExpiresIn <= 0 || args.ExpiresIn > MaxExpiresInSeconds)
                throw new ArgumentOutOfRangeException(nameof(args),
                    $"args.ExpiresIn must be between 1 and {MaxExpiresInSeconds} seconds.");

            // The message deliberately names neither the company nor the user id. A remote caller only ever sees the
            // fixed message the error contract gives InvalidOperationException, but debug mode passes the text
            // through, and there it would confirm whether an account exists.
            var company = CompanyInfo.IsValidId(companyId)
                ? Services.GetRequiredService<ICompanyInfoService>().Get(companyId)
                : null;
            // Reading an account trims its id, so a padded request could find an account stored with the padding and
            // pass it off as the listed one.
            var account = company is null || StringUtilities.IsEmpty(args.UserId) || args.UserId.Trim() != args.UserId
                ? null
                : Services.GetRequiredService<IRepositoryFactory>().Create<ICompanyUserRepository>()
                    .FindAccount(company.CompanyDatabaseId, company.CompanyId, args.UserId);
            var allowList = Services.GetRequiredService<ServiceSessionAllowList>();
            var session = account is null
                ? null
                : CreateSessionInfo(company!.CompanyId, account.RowId, TimeSpan.FromSeconds(args.ExpiresIn), allowList);
            if (session is null)
            {
                // The audit tells the two apart; the caller does not learn which it was.
                bool unlisted = account is not null && !allowList.Contains(company!.CompanyId, account.UserId);
                AuditRefusedServiceSession(companyId, company?.CompanyName, args.UserId, unlisted
                    ? "Service session refused: the host does not list the account's stored login id."
                    : "Service session refused: the account was not found or may not work in the company.");
                throw new InvalidOperationException(
                    "No session was created. The account does not exist, may not work in the company, or is not one the " +
                    "host lists for service sessions (Polhem:ServiceSessions).");
            }

            var (sessionInfo, binding) = session.Value;
            // Issuing a token for someone without their credentials is worth a trail of its own.
            WriteLoginAudit(LoginEvent.ServiceSessionCreated, sessionInfo.UserId, binding.Company.CompanyId,
                binding.Company.CompanyName, sessionInfo.UserName, sessionInfo.AccessToken, null, CreateSessionSource);

            return new CreateSessionResult()
            {
                AccessToken = sessionInfo.AccessToken,
                ExpiredAt = sessionInfo.ExpiredAt
            };
        }

        // The entry names the account that was asked for, not who asked. The token fingerprint, present only when the call carried a
        // token, is the caller's.
        private void AuditRefusedServiceSession(string companyId, string? companyName, string? userId, string reason)
            => WriteLoginAudit(LoginEvent.LoginFailed, Truncate(userId, MaxLoginUserIdLength), AuditedCompanyId(companyId),
                companyName, null, AccessToken == Guid.Empty ? null : AccessToken, reason, CreateSessionSource);
    }
}
