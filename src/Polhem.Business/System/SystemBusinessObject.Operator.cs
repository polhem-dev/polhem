using System.Data.Common;
using Microsoft.Extensions.Logging;
using Polhem.Business.AuditLog;
using Polhem.Business.Security;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Core.Security;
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
    /// Deployment operator half of <see cref="SystemBusinessObject"/>: the operator sign-in, an operator changing their
    /// own password, and the local-only account maintenance. Split out for file size only.
    /// </summary>
    /// <remarks>
    /// Operators sign in with accounts of their own (<c>st_operator</c> in the common database) and enter no company
    /// (ADR-071 decision 10). An operator account and a company account never cross: <see cref="Login"/> reads only a
    /// company's <c>st_user</c>, and <see cref="OperatorLogin"/> only <c>st_operator</c>.
    /// </remarks>
    public partial class SystemBusinessObject
    {
        /// <summary>
        /// The shortest operator password <see cref="AddOperator"/>, <see cref="ResetOperatorPassword"/> and
        /// <see cref="ChangeOperatorPassword"/> accept, in characters.
        /// </summary>
        public const int MinOperatorPasswordLength = 8;

        private const string OperatorLoginSource = "System.OperatorLogin";
        private const string ChangeOperatorPasswordSource = "System.ChangeOperatorPassword";
        private const string OperatorTableName = "st_operator";

        /// <summary>
        /// Signs a deployment operator in. The session enters no company and carries the operator's account, which is
        /// what <see cref="IDeploymentAuthorizationService"/> checks.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// Only <c>st_operator</c> is read: a company account's id and password do not sign in here, whatever company
        /// owns it. An unknown id, a disabled account and a wrong password fail with the same
        /// <see cref="PolhemMessages.LoginInvalidCredentials"/> message, and each spends a key derivation.
        /// <para>
        /// Failures count towards a lockout under <see cref="OperatorInfo.CompanyPlaceholder"/> and the operator id,
        /// a key no company account shares. The audit entries carry the same placeholder as their company.
        /// </para>
        /// <para>
        /// The session it issues has no company, so a call that needs one is refused the way it is for any session
        /// without a company: the company authorization grants it nothing, and the repositories refuse a company scope
        /// with <see cref="CompanyNotEnteredException"/>.
        /// </para>
        /// </remarks>
        [ApiAccessControl(ApiProtectionLevel.Public, ApiAccessRequirement.Anonymous)]
        public virtual OperatorLoginResult OperatorLogin(OperatorLoginArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            var tracker = Services.GetService<ILoginAttemptTracker>();
            const string scope = OperatorInfo.CompanyPlaceholder;
            string operatorId = args.OperatorId ?? string.Empty;

            // IMPORTANT: as in Login, an oversized id is refused before the tracker keeps it as a key and before the
            // audit queues it whole.
            if (!WithinCharacters(operatorId, OperatorInfo.OperatorIdMaxLength)
                || !WithinCharacters(args.Password, MaxLoginPasswordLength))
            {
                WriteLoginAudit(LoginEvent.LoginFailed, Truncate(operatorId, OperatorInfo.OperatorIdMaxLength), scope, scope,
                    null, null, "Credentials not accepted.", OperatorLoginSource);
                throw new UserMessageException(PolhemMessages.LoginInvalidCredentials, "Invalid username or password.");
            }

            if (tracker != null && tracker.IsLockedOut(scope, operatorId))
            {
                WriteLoginAudit(LoginEvent.LockedOut, operatorId, scope, scope, null, null, "Account temporarily locked.",
                    OperatorLoginSource);
                throw new UserMessageException(PolhemMessages.LoginAccountLocked,
                    "Account is temporarily locked due to too many failed login attempts. Please try again later.");
            }

            var repository = OperatorRepository;
            var account = StringUtilities.IsEmpty(operatorId) ? null : repository.FindById(operatorId);
            // WARNING: the database may match an id the tracker counts as another one (SQL Server ignores trailing
            // spaces, and some collations ignore width and accents). Accepting such a match would give each spelling
            // its own failure count and defeat the lockout.
            if (account is not null && !string.Equals(account.OperatorId, operatorId, StringComparison.OrdinalIgnoreCase))
            {
                account = null;
            }
            // A disabled account verifies against the decoy, so it costs what a wrong password costs.
            var candidate = account is { Enabled: true } ? account.RowId : Guid.Empty;
            var sessionInfo = repository.VerifyPassword(candidate, args.Password ?? string.Empty, out string sessionStamp)
                ? CreateOperatorSessionInfo(account!, sessionStamp, s_defaultSessionLifetime)
                : null;
            if (sessionInfo is null)
            {
                tracker?.RecordFailure(scope, operatorId);
                WriteLoginAudit(LoginEvent.LoginFailed, operatorId, scope, scope, null, null,
                    "Invalid username or password.", OperatorLoginSource);
                throw new UserMessageException(PolhemMessages.LoginInvalidCredentials, "Invalid username or password.");
            }

            tracker?.Reset(scope, operatorId);
            WriteLoginAudit(LoginEvent.LoginSucceeded, sessionInfo.UserId, scope, scope, sessionInfo.UserName,
                sessionInfo.AccessToken, null, OperatorLoginSource);

            string encryptedKey = StringUtilities.IsNotEmpty(args.ClientPublicKey)
                ? RsaCryptor.EncryptWithPublicKey(Convert.ToBase64String(sessionInfo.ApiEncryptionKey), args.ClientPublicKey)
                : string.Empty;

            return new OperatorLoginResult
            {
                AccessToken = sessionInfo.AccessToken,
                ExpiredAt = sessionInfo.ExpiredAt,
                ApiEncryptionKey = encryptedKey,
                OperatorId = sessionInfo.UserId,
                OperatorName = sessionInfo.UserName,
                TimeZone = sessionInfo.TimeZone,
                Culture = sessionInfo.Culture,
            };
        }

        /// <summary>
        /// Changes the signed-in operator's own password.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// Open only to an operator session, and only for its own account: the account is the session's, never one the
        /// caller names. The current password is checked first, and wrong ones count towards a lockout of their own, so
        /// whoever holds a stolen token can neither guess on nor lock the operator's sign-in.
        /// <para>
        /// A changed password ends the operator's other sessions, on every node. The session the change is made through
        /// goes on: its seed moves to the new password in the same transaction. The new password replaces the old one or
        /// nothing changes; the change never succeeds with this session ended.
        /// </para>
        /// </remarks>
        /// <exception cref="UserMessageException">
        /// Thrown when the session is not an operator's, the current password is wrong or was given wrongly too often, or
        /// the new one is too short or too long.
        /// </exception>
        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual ChangeOperatorPasswordResult ChangeOperatorPassword(ChangeOperatorPasswordArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireLiveSession();
            var session = SessionInfoService.Get(AccessToken);
            if (session is not { IsOperator: true })
            {
                throw new UserMessageException(PolhemMessages.OperatorSessionRequired,
                    "This operation is only available to a signed-in operator.");
            }
            RequireOperatorPasswordLength(args.NewPassword);

            const string scope = OperatorInfo.CompanyPlaceholder;
            var tracker = Services.GetService<ILoginAttemptTracker>();
            // Longer than any operator id, so it is never the key a sign-in counts under.
            string trackerId = "password:" + session.OperatorRowId.ToString();
            if (tracker != null && tracker.IsLockedOut(scope, trackerId))
            {
                WriteLoginAudit(LoginEvent.LockedOut, session.UserId, scope, scope, session.UserName, AccessToken,
                    "Password change temporarily locked.", ChangeOperatorPasswordSource);
                throw new UserMessageException(PolhemMessages.LoginAccountLocked,
                    "Account is temporarily locked due to too many failed login attempts. Please try again later.");
            }

            var repository = OperatorRepository;
            string verifiedStamp = string.Empty;
            if (!WithinCharacters(args.CurrentPassword, MaxLoginPasswordLength)
                || !repository.VerifyPassword(session.OperatorRowId, args.CurrentPassword ?? string.Empty, out verifiedStamp))
            {
                tracker?.RecordFailure(scope, trackerId);
                WriteLoginAudit(LoginEvent.LoginFailed, session.UserId, scope, scope, session.UserName, AccessToken,
                    "The current password is incorrect.", ChangeOperatorPasswordSource);
                throw new UserMessageException(PolhemMessages.OperatorPasswordIncorrect, "The current password is incorrect.");
            }
            string newStamp = repository.ChangePassword(CreateOperatorSeed(session), verifiedStamp,
                PasswordHasher.HashPassword(args.NewPassword));
            if (newStamp.Length == 0)
            {
                // Disabled, reset on the host or signed out between the two statements: the session has ended either way.
                throw new UserMessageException(PolhemMessages.OperatorSessionRequired,
                    "This operation is only available to a signed-in operator.");
            }

            // IMPORTANT: changed on the cached session itself, not stored through `Set`, which would bring back a session
            // that signed out meanwhile. It comes before the cached account is dropped, so this node does not find the
            // session outdated in between.
            session.OperatorStamp = newStamp;
            tracker?.Reset(scope, trackerId);
            WriteOperatorAudit(session.UserId, SystemActions.ChangeOperatorPassword, ChangeKind.Update, null, null);
            EndOperatorSessions(session.OperatorRowId, verifiedStamp);
            return new ChangeOperatorPasswordResult();
        }

        /// <summary>
        /// Creates an enabled deployment operator account. Restricted to local calls.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// For a command run on the server itself (<c>db operator add</c>), which carries no access token. A call that
        /// carries one needs the session of an operator. The password is stored hashed and never logged.
        /// </remarks>
        /// <exception cref="NotSupportedException">Thrown when the business object was not constructed for a local call.</exception>
        /// <exception cref="AuthenticationRequiredException">Thrown when the call carries a token whose session has ended.</exception>
        /// <exception cref="UserMessageException">Thrown when the call carries a token whose session is not an operator's, or whose operator the deployment authorization denies.</exception>
        /// <exception cref="ArgumentException">Thrown when the id, the name or the password is not acceptable.</exception>
        /// <exception cref="InvalidOperationException">Thrown when an operator already has the id.</exception>
        [ApiAccessControl(ApiProtectionLevel.LocalOnly, ApiAccessRequirement.Anonymous)]
        public virtual AddOperatorResult AddOperator(AddOperatorArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireOperatorManagement(nameof(AddOperator));
            string operatorId = RequireOperatorId(args.OperatorId);
            string operatorName = (args.OperatorName ?? string.Empty).Trim();
            if (operatorName.Length > OperatorInfo.OperatorNameMaxLength)
                throw new ArgumentException($"The operator name may be at most {OperatorInfo.OperatorNameMaxLength} characters long.", nameof(args));
            RequireLocalPasswordLength(args.Password);

            if (OperatorRepository.Insert(operatorId, operatorName, PasswordHasher.HashPassword(args.Password)) == Guid.Empty)
                throw new InvalidOperationException($"An operator with id '{operatorId}' already exists.");

            WriteOperatorAudit(operatorId, SystemActions.AddOperator, ChangeKind.Insert, "enabled", true);
            return new AddOperatorResult();
        }

        /// <summary>
        /// Disables a deployment operator account and ends its sessions. Restricted to local calls.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// The change is announced on the cache-notify channel, so every node stops accepting the operator's sessions
        /// once it polls; this process stops at once. <see cref="ResetOperatorPassword"/> enables the account again.
        /// <para>
        /// A call that carries an access token needs the session of an operator, as in <see cref="AddOperator"/>. An
        /// operator may disable their own account, the last one included; the session the call was made through ends
        /// with it, and a call without a token on the host is the way back.
        /// </para>
        /// </remarks>
        /// <exception cref="NotSupportedException">Thrown when the business object was not constructed for a local call.</exception>
        /// <exception cref="AuthenticationRequiredException">Thrown when the call carries a token whose session has ended.</exception>
        /// <exception cref="UserMessageException">Thrown when the call carries a token whose session is not an operator's, or whose operator the deployment authorization denies.</exception>
        /// <exception cref="InvalidOperationException">Thrown when no operator has the id.</exception>
        [ApiAccessControl(ApiProtectionLevel.LocalOnly, ApiAccessRequirement.Anonymous)]
        public virtual DisableOperatorResult DisableOperator(DisableOperatorArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireOperatorManagement(nameof(DisableOperator));
            string operatorId = RequireOperatorId(args.OperatorId);

            var rowId = OperatorRepository.Disable(operatorId);
            if (rowId == Guid.Empty)
                throw new InvalidOperationException($"No operator has id '{operatorId}'.");

            WriteOperatorAudit(operatorId, SystemActions.DisableOperator, ChangeKind.Update, "enabled", false);
            EndOperatorSessions(rowId, string.Empty);
            return new DisableOperatorResult();
        }

        /// <summary>
        /// Sets a new password on a deployment operator account and enables it. Restricted to local calls.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// The way back in for an operator who lost the password, and for an account that was disabled. It ends every
        /// session the operator holds, the one the call was made through included when operators reset their own password;
        /// <see cref="ChangeOperatorPassword"/> keeps that one. A call that carries an access token needs the session of
        /// an operator, as in <see cref="AddOperator"/>.
        /// <para>
        /// Failed sign-ins are counted in memory by each process, so a command run in a process of its own does not clear
        /// a lockout on the running server; that one lapses by itself (<see cref="ILoginAttemptTracker"/>).
        /// </para>
        /// </remarks>
        /// <exception cref="NotSupportedException">Thrown when the business object was not constructed for a local call.</exception>
        /// <exception cref="AuthenticationRequiredException">Thrown when the call carries a token whose session has ended.</exception>
        /// <exception cref="UserMessageException">Thrown when the call carries a token whose session is not an operator's, or whose operator the deployment authorization denies.</exception>
        /// <exception cref="ArgumentException">Thrown when the id or the password is not acceptable.</exception>
        /// <exception cref="InvalidOperationException">Thrown when no operator has the id.</exception>
        [ApiAccessControl(ApiProtectionLevel.LocalOnly, ApiAccessRequirement.Anonymous)]
        public virtual ResetOperatorPasswordResult ResetOperatorPassword(ResetOperatorPasswordArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireOperatorManagement(nameof(ResetOperatorPassword));
            string operatorId = RequireOperatorId(args.OperatorId);
            RequireLocalPasswordLength(args.Password);

            var rowId = OperatorRepository.ResetPassword(operatorId, PasswordHasher.HashPassword(args.Password));
            if (rowId == Guid.Empty)
                throw new InvalidOperationException($"No operator has id '{operatorId}'.");

            WriteOperatorAudit(operatorId, SystemActions.ResetOperatorPassword, ChangeKind.Update, "enabled", true);
            Services.GetService<ILoginAttemptTracker>()?.Reset(OperatorInfo.CompanyPlaceholder, operatorId);
            EndOperatorSessions(rowId, string.Empty);
            return new ResetOperatorPasswordResult();
        }

        /// <summary>
        /// Drops the cached account and deletes the seeds of its ended sessions, after the account change has committed.
        /// </summary>
        /// <param name="rowId">The operator account's row id.</param>
        /// <param name="endedStamp">The stamp whose sessions ended, or an empty string when all of them did.</param>
        /// <remarks>
        /// The stamp is what ends the sessions, so the delete is only a tidy-up: when it fails, the change still stands
        /// and is not reported as failed.
        /// </remarks>
        private void EndOperatorSessions(Guid rowId, string endedStamp)
        {
            Services.GetRequiredService<IOperatorInfoService>().Remove(rowId);
            try
            {
                SessionRepository.DeleteOperatorSessions(rowId, endedStamp);
            }
            catch (DbException ex)
            {
                Services.GetService<ILoggerFactory>()?.CreateLogger<SystemBusinessObject>()
                    .LogWarning(ex, "The ended sessions of operator '{OperatorRowId}' could not be deleted; they stay unusable until they expire.", rowId);
            }
        }

        private IOperatorRepository OperatorRepository
            => Services.GetRequiredService<IRepositoryFactory>().Create<IOperatorRepository>();

        /// <summary>
        /// Builds an operator's session, persists its seed and puts it in the cache, in the order and for the reasons
        /// <see cref="CreateSessionInfo"/> gives.
        /// </summary>
        /// <param name="account">The enabled account whose password was verified.</param>
        /// <param name="sessionStamp">The stamp of the password that was verified.</param>
        /// <param name="lifetime">How long the session stays valid.</param>
        private SessionInfo CreateOperatorSessionInfo(OperatorRow account, string sessionStamp, TimeSpan lifetime)
        {
            var accessToken = Guid.NewGuid();
            var locale = OperatorRepository.GetLocale(account.RowId);
            var settings = DefineAccess.GetSystemSettings();
            var sessionInfo = new SessionInfo
            {
                AccessToken = accessToken,
                ExpiredAt = DateTime.UtcNow.Add(lifetime),
                OperatorRowId = account.RowId,
                OperatorStamp = sessionStamp,
                UserId = account.OperatorId,
                UserName = StringUtilities.IsNotEmpty(account.OperatorName) ? account.OperatorName : account.OperatorId,
                TimeZone = StringUtilities.IsNotEmpty(locale.TimeZone) ? locale.TimeZone : settings.BackendConfiguration.DefaultTimeZone,
                Culture = StringUtilities.IsNotEmpty(locale.Culture) ? locale.Culture : settings.CommonConfiguration.DefaultLanguage,
            };
            sessionInfo.ApiEncryptionKey = Services.GetRequiredService<IApiEncryptionKeyProvider>().GenerateKeyForLogin(accessToken);

            SessionRepository.InsertSession(CreateOperatorSeed(sessionInfo));
            SessionInfoService.Set(sessionInfo);
            return sessionInfo;
        }

        private static SessionUser CreateOperatorSeed(SessionInfo session) => new()
        {
            AccessToken = session.AccessToken,
            UserId = session.UserId,
            UserName = session.UserName,
            EndTime = session.ExpiredAt,
            OperatorRowId = session.OperatorRowId,
            OperatorStamp = session.OperatorStamp,
        };

        /// <summary>
        /// Rejects a caller who may not manage operator accounts.
        /// </summary>
        /// <param name="method">The method called, as it reads in the message that refuses a remote call.</param>
        /// <remarks>
        /// WARNING: a local call without an access token passes, and that is deliberate: the first operator account and
        /// a lost password both depend on a command run on the host.
        /// <para>
        /// A local call that carries a token is a front end hosting the backend in its own process. Its user must be an
        /// operator, whatever a replaced <see cref="IDeploymentAuthorizationService"/> grants a company session, since
        /// whoever manages these accounts can sign in as an operator.
        /// </para>
        /// </remarks>
        private void RequireOperatorManagement(string method)
        {
            // Defence in depth, as in CreateSession: the access validator only runs on the JSON-RPC dispatch path.
            if (!IsLocalCall)
                throw new NotSupportedException($"{method} is restricted to local calls.");
            if (AccessToken == Guid.Empty) { return; }

            RequireLiveSession();
            var session = SessionInfoService.Get(AccessToken);
            // IMPORTANT: checked here and not left to the authorization service, which a host may replace with one that
            // knows nothing of the account. The access token validator does not run for these methods either, since they
            // allow anonymous calls, and a disabled operator could enable their own account again.
            if (session is { IsOperator: true } && !OperatorSessionCheck.TryGetCurrent(session, SessionInfoService,
                    Services.GetRequiredService<IOperatorInfoService>(), out session))
            {
                throw new AuthenticationRequiredException(PolhemMessages.SessionNotFound, "Session key not found or expired.");
            }
            if (session is not { IsOperator: true }
                || !Services.GetRequiredService<IDeploymentAuthorizationService>().Can(AccessToken, DeploymentAction.ManageOperator))
            {
                throw new UserMessageException(PolhemMessages.OperatorSessionRequired,
                    "This operation is only available to a signed-in operator.");
            }
        }

        private static string RequireOperatorId(string? operatorId)
        {
            string id = (operatorId ?? string.Empty).Trim();
            if (id.Length == 0)
                throw new ArgumentException("An operator id is required.", nameof(operatorId));
            if (id.Length > OperatorInfo.OperatorIdMaxLength)
                throw new ArgumentException($"The operator id may be at most {OperatorInfo.OperatorIdMaxLength} characters long.", nameof(operatorId));
            return id;
        }

        // IMPORTANT: no message here may include the password, not even a prefix of it.
        private static void RequireLocalPasswordLength(string? password)
        {
            if (string.IsNullOrEmpty(password) || password.Length < MinOperatorPasswordLength || password.Length > MaxLoginPasswordLength)
            {
                throw new ArgumentException(
                    $"The operator password must be between {MinOperatorPasswordLength} and {MaxLoginPasswordLength} characters long.",
                    nameof(password));
            }
        }

        private static void RequireOperatorPasswordLength(string? password)
        {
            if (string.IsNullOrEmpty(password) || password.Length < MinOperatorPasswordLength || password.Length > MaxLoginPasswordLength)
            {
                throw new UserMessageException(PolhemMessages.OperatorPasswordLength,
                    "The password must be between {0} and {1} characters long.", MinOperatorPasswordLength, MaxLoginPasswordLength);
            }
        }

        /// <summary>
        /// Records a change to an operator account in the change log, when deployment auditing is on.
        /// </summary>
        /// <remarks>
        /// WARNING: a password, or its hash, must not reach the log database. A password change is recorded by its
        /// action alone (<paramref name="column"/> is <c>null</c>), and the entry lists no password value.
        /// </remarks>
        private void WriteOperatorAudit(string operatorId, string action, ChangeKind kind, string? column, object? after)
        {
            if (!DeploymentAuditEnabled()) { return; }
            WriteAuditBestEffort(action, operatorId, () =>
            {
                string changes;
                if (column is null)
                {
                    changes = AuditDiffGram.ForInsert(OperatorTableName, [(SysFields.Id, operatorId)]);
                }
                else if (kind == ChangeKind.Insert)
                {
                    changes = AuditDiffGram.ForInsert(OperatorTableName, [(SysFields.Id, operatorId), (column, after)]);
                }
                else
                {
                    changes = AuditDiffGram.ForFieldUpdate(OperatorTableName, operatorId, column, null, after,
                        [(SysFields.Id, operatorId)]);
                }
                WriteDeploymentAudit(OperatorTableName, operatorId, kind, changes, action);
            });
        }
    }
}
