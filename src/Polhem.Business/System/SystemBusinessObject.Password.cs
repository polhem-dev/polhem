using Polhem.Business.AuditLog;
using Polhem.Business.Permission;
using Polhem.Business.Security;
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
    /// The part of <see cref="SystemBusinessObject"/> with which a company account changes its own password. An
    /// administrator sets another account's password through
    /// <see cref="Polhem.Business.Permission.UserBusinessObject.ResetUserPassword"/>.
    /// </summary>
    public partial class SystemBusinessObject
    {
        private const string ChangePasswordSource = SysProgIds.System + "." + SystemActions.ChangePassword;
        private const string UserTableName = "st_user";

        /// <summary>
        /// Changes the signed-in company account's own password.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// Open only to a session signed in to a company, and only for its own account: the account is the session's,
        /// never one the caller names. The current password is checked first, and wrong ones count towards a lockout of
        /// their own, so whoever holds a stolen token can neither guess on nor lock the user's sign-in.
        /// <para>
        /// A changed password ends the account's other sessions, on every server. The session the change is made through
        /// goes on.
        /// </para>
        /// <para>
        /// The protection level is <see cref="ApiProtectionLevel.Encoded"/> because a client running in the browser
        /// (WebAssembly) has no session key; HTTPS protects the passwords there, as it does at sign-in. The API client's
        /// connector encrypts the call whenever it has a key.
        /// </para>
        /// </remarks>
        /// <exception cref="UserMessageException">
        /// Thrown when the session is an operator's, the account cannot change its password here, the current password is
        /// wrong or was given wrongly too often, or the new one is too short or too long.
        /// </exception>
        [ApiAccessControl(ApiProtectionLevel.Encoded, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual ChangePasswordResult ChangePassword(ChangePasswordArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireLiveSession();
            var session = SessionInfoService.Get(AccessToken);
            string? companyId = CompanyScope.CompanyId;
            Guid userRowId = CompanyScope.UserRowId;
            var company = string.IsNullOrEmpty(companyId) ? null : Services.GetRequiredService<ICompanyInfoService>().Get(companyId);
            if (session is null || session.IsOperator || company is null || userRowId == Guid.Empty)
                throw PasswordNotChangeable();
            PasswordPolicy.Require(args.NewPassword);

            // Counted under the owner, so an account that may enter several companies gets no further guesses in each.
            using var attempt = LoginAttempt.TryBegin(Services.GetService<ILoginAttemptTracker>(), session.OwnerCompanyId,
                PasswordChangeLockout.IdOf(userRowId));
            if (attempt is null)
            {
                WriteLoginAudit(LoginEvent.LockedOut, session.UserId, company.CompanyId, company.CompanyName, session.UserName,
                    AccessToken, "Password change temporarily locked.", ChangePasswordSource);
                throw new UserMessageException(PolhemMessages.LoginAccountLocked,
                    "Account is temporarily locked due to too many failed login attempts. Please try again later.");
            }

            // Read before the password is verified: another change through this session that comes in between shows.
            var stored = SessionRepository.GetSession(AccessToken) ?? throw PasswordNotChangeable();
            var users = Services.GetRequiredService<IRepositoryFactory>().Create<ICompanyUserRepository>();
            string ownerDatabaseId = GroupAccounts.DatabaseOf(Services, company, session.OwnerCompanyId);
            string verifiedStamp = string.Empty;
            if (!WithinCharacters(args.CurrentPassword, PasswordPolicy.MaxLength)
                || !users.VerifyPassword(ownerDatabaseId, userRowId, args.CurrentPassword ?? string.Empty, out verifiedStamp))
            {
                attempt.RecordFailure();
                WriteLoginAudit(LoginEvent.LoginFailed, session.UserId, company.CompanyId, company.CompanyName, session.UserName,
                    AccessToken, "The current password is incorrect.", ChangePasswordSource);
                throw new UserMessageException(PolhemMessages.PasswordIncorrect, "The current password is incorrect.");
            }

            string newHash = PasswordHasher.HashPassword(args.NewPassword);
            string newStamp = PasswordHasher.ComputeStamp(newHash);
            // IMPORTANT: the seed first, naming both passwords. The account is in another database, so no transaction
            // covers the two, and the other order could leave the new password stored with this session unable to come back.
            // It writes nothing when the session signed out meanwhile.
            if (!TryStamp(stored, newStamp, verifiedStamp)
                || !users.ChangePassword(ownerDatabaseId, session.OwnerCompanyId, userRowId, verifiedStamp, newHash))
            {
                throw PasswordNotChangeable();
            }
            CompleteStamp(newStamp, verifiedStamp);

            // Changed on the cached session itself, not stored through `Set`, which would bring back a session that
            // signed out meanwhile.
            session.AccountStamp = newStamp;
            attempt.Succeed();
            if (DeploymentAuditEnabled())
            {
                // WARNING: a password, or its hash, must not reach the log database; the action alone is recorded.
                string rowKey = userRowId.ToString();
                WriteAuditBestEffort(SystemActions.ChangePassword, rowKey, () => WriteDeploymentAudit(UserTableName, rowKey,
                    ChangeKind.Update, AuditDiffGram.ForInsert(UserTableName, [(SysFields.Id, session.UserId)]), SystemActions.ChangePassword));
            }
            // The owner always finds the account; the company signed in to may withdraw its access at any moment.
            string CurrentStamp() => users.FindAccount(ownerDatabaseId, session.OwnerCompanyId, userRowId)?.SessionStamp ?? string.Empty;
            foreach (string signedInTo in GroupAccounts.CompaniesOf(Services, userRowId, session.OwnerCompanyId, company.CompanyId))
            {
                SessionRepository.DeleteOutdatedUserSessions(userRowId, signedInTo, CurrentStamp, SessionInfoService.RemoveByStorageKey);
            }
            return new ChangePasswordResult();
        }

        /// <summary>
        /// Leaves the new password alone in the seed once the account has it.
        /// </summary>
        /// <remarks>
        /// IMPORTANT: another change of the same password through this session may have written its own stamp after this
        /// one's. It fails, since the account no longer has the password it verified, so its stamp must not stay: the
        /// session could not be rebuilt. The loop ends because no change that still verifies the replaced password starts
        /// any more, and a seed that no longer names it is left alone.
        /// </remarks>
        private void CompleteStamp(string newStamp, string verifiedStamp)
        {
            SessionUser? stored;
            do
            {
                stored = SessionRepository.GetSession(AccessToken);
            }
            while (stored is not null
                && string.Equals(stored.ReplacedAccountStamp, verifiedStamp, StringComparison.Ordinal)
                && !TryStamp(stored, newStamp, string.Empty));
        }

        private bool TryStamp(SessionUser stored, string stamp, string replacedStamp)
        {
            string expectedStamp = stored.AccountStamp, expectedReplacedStamp = stored.ReplacedAccountStamp;
            stored.AccountStamp = stamp;
            stored.ReplacedAccountStamp = replacedStamp;
            return SessionRepository.TryUpdateSession(stored, expectedStamp, expectedReplacedStamp);
        }

        // Disabled, reset by an administrator or signed out between the statements, or an account maintained elsewhere.
        private static UserMessageException PasswordNotChangeable()
            => new(PolhemMessages.UserPasswordNotChangeable,
                "This account cannot change its password here. Sign in again, or ask an administrator.");
    }
}
