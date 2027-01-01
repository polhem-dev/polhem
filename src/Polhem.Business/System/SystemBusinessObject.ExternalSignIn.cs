using Polhem.Business.AuditLog;
using Polhem.Business.Security;
using Polhem.Core;
using Polhem.Core.Exceptions;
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
    /// External sign-in half of <see cref="SystemBusinessObject"/>: an operator signing in with an external identity, and the
    /// identities linked to an operator account. Split out for file size only.
    /// </summary>
    /// <remarks>
    /// The back end talks to the identity provider (ADR-073). The front end gets a one-time code, never a token of the
    /// provider, and exchanges the code here for an ordinary operator session.
    /// </remarks>
    public partial class SystemBusinessObject
    {
        private const string OperatorExternalLoginSource = "System.OperatorExternalLogin";
        private const string LinkOperatorIdentitySource = "System.LinkOperatorIdentity";
        private const string UnlinkOperatorIdentitySource = "System.UnlinkOperatorIdentity";
        private const string OperatorIdentityTableName = "st_operator_identity";

        // The widths of `st_operator_identity`. OpenID Connect limits a subject to 255 characters.
        private const int SubjectMaxLength = 255;
        private const int IdentityNameMaxLength = 100;

        /// <summary>
        /// Lists the external identity providers an operator can sign in with.
        /// </summary>
        /// <param name="args">The input arguments; carries no criteria.</param>
        /// <remarks>
        /// The sign-in page needs it, so it is open to anyone: it returns the id and the name of each enabled provider, and
        /// the address that starts a sign-in. All are empty on a server where external sign-in is not set up.
        /// </remarks>
        [ApiAccessControl(ApiProtectionLevel.Public, ApiAccessRequirement.Anonymous)]
        public virtual ListSignInProvidersResult ListSignInProviders(ListSignInProvidersArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            if (ExternalSignInService is not { } service) { return new ListSignInProvidersResult(); }

            return new ListSignInProvidersResult
            {
                StartUrl = service.OperatorStartUrl,
                Providers = [.. OperatorIdentityProviders.Providers.Where(provider => provider.Enabled)
                    .Select(provider => new SignInProvider { ProviderId = provider.ProviderId, ProviderName = provider.ProviderName })],
            };
        }

        /// <summary>
        /// Signs a deployment operator in with the one-time code of an external sign-in.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// The session is the one <see cref="OperatorLogin"/> issues. When the identity is linked to no operator, no session
        /// is issued and the result carries a ticket for <see cref="LinkOperatorIdentity"/> instead.
        /// <para>
        /// Anything else that stands in the way is refused with the same message: the provider was disabled, the code was
        /// used or expired, the provider did not say who the person is, or the operator account is disabled. The sign-in log
        /// has the reason.
        /// </para>
        /// </remarks>
        /// <exception cref="UserMessageException">The sign-in is not accepted.</exception>
        [ApiAccessControl(ApiProtectionLevel.Public, ApiAccessRequirement.Anonymous)]
        public virtual async Task<OperatorExternalLoginResult> OperatorExternalLogin(OperatorExternalLoginArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            const string source = OperatorExternalLoginSource;
            // Without the service the providers are not read: a deployment that never set external sign-in up may not have the table.
            var service = ExternalSignInService;
            var provider = service is null ? null : OperatorIdentityProviders.FindEnabled(args.ProviderId);
            if (service is null || provider is null)
                throw RefuseExternalSignIn(null, "The identity provider is unknown or disabled.", source);

            string verifier = args.CodeVerifier ?? string.Empty;
            var identity = await service.RedeemOperatorCodeAsync(provider.ProviderId, args.Code ?? string.Empty, verifier)
                .ConfigureAwait(false);
            if (identity is null)
                throw RefuseExternalSignIn(null, $"The code of provider '{provider.ProviderId}' was not accepted.", source);
            RequireVerifiedIdentity(identity, source);

            var link = OperatorIdentityRepository.Find(identity.Issuer, identity.Subject);
            if (link is null)
            {
                WriteLoginAudit(LoginEvent.LoginFailed, null, OperatorInfo.CompanyPlaceholder, OperatorInfo.CompanyPlaceholder, null,
                    null, $"An identity of provider '{provider.ProviderId}' is linked to no operator.", source);
                return new OperatorExternalLoginResult
                {
                    LinkTicket = await service.CreateLinkTicketAsync(identity, verifier).ConfigureAwait(false),
                    IdentityName = IdentityName(identity),
                };
            }

            var account = OperatorRepository.FindByRowId(link.OperatorRowId);
            // An account without a password has no stamp, and a session without one is never valid.
            if (account is not { Enabled: true } || StringUtilities.IsEmpty(account.SessionStamp))
                throw RefuseExternalSignIn(account?.OperatorId, "The operator account is disabled.", source);

            var session = CreateLinkedSession(account, account.SessionStamp, link, provider, source);
            return new OperatorExternalLoginResult
            {
                AccessToken = session.AccessToken,
                ExpiredAt = session.ExpiredAt,
                ApiEncryptionKey = EncryptSessionKey(session, args.ClientPublicKey),
                OperatorId = session.UserId,
                OperatorName = session.UserName,
                TimeZone = session.TimeZone,
                Culture = session.Culture,
                IdentityName = IdentityName(identity),
            };
        }

        /// <summary>
        /// Links an external identity to the operator account whose id and password are given, and signs in.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// The ticket comes from <see cref="OperatorExternalLogin"/> and works only with the verifier of that sign-in. The
        /// password check is the one of <see cref="OperatorLogin"/>, with the same lockout. A wrong password leaves the ticket
        /// valid until it expires; a right one ends it.
        /// <para>
        /// An identity belongs to one operator. An operator may have several.
        /// </para>
        /// </remarks>
        /// <exception cref="UserMessageException">The ticket is no longer valid, or the credentials are not accepted.</exception>
        [ApiAccessControl(ApiProtectionLevel.Public, ApiAccessRequirement.Anonymous)]
        public virtual async Task<LinkOperatorIdentityResult> LinkOperatorIdentity(LinkOperatorIdentityArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            const string source = LinkOperatorIdentitySource;
            string ticket = args.LinkTicket ?? string.Empty;
            var service = ExternalSignInService;
            // IMPORTANT: the ticket comes before the password, so this is not a second place to guess passwords at.
            var identity = service is null
                ? null
                : await service.FindLinkTicketAsync(ticket, args.CodeVerifier ?? string.Empty).ConfigureAwait(false);
            if (service is null || identity is null)
            {
                throw new UserMessageException(PolhemMessages.ExternalSignInLinkExpired,
                    "The request to link the identity has expired. Sign in with the external identity again.");
            }
            var provider = RequireVerifiedIdentity(identity, source);

            var account = AuthenticateOperator(args.OperatorId, args.Password, source, out string sessionStamp);
            await service.RemoveLinkTicketAsync(ticket).ConfigureAwait(false);

            bool linkedBefore = OperatorIdentityRepository.Find(identity.Issuer, identity.Subject) is not null;
            var link = OperatorIdentityRepository.Link(account.RowId, identity.Issuer, identity.Subject,
                IdentityName(identity));
            if (link.OperatorRowId != account.RowId)
                throw RefuseExternalSignIn(account.OperatorId, "The identity is already linked to another operator.", source);
            if (!linkedBefore)
            {
                RequireUnchangedAccount(account, sessionStamp, link, source);
                WriteTableAudit(OperatorIdentityTableName, link.RowId.ToString(), ChangeKind.Insert, SystemActions.LinkOperatorIdentity,
                    () => AuditDiffGram.ForInsert(OperatorIdentityTableName,
                        [("operator_id", account.OperatorId), ("issuer", link.Issuer), ("display_name", link.DisplayName)]),
                    (account.OperatorId, account.OperatorName));
            }

            var session = CreateLinkedSession(account, sessionStamp, link, provider, source);
            return new LinkOperatorIdentityResult
            {
                AccessToken = session.AccessToken,
                ExpiredAt = session.ExpiredAt,
                ApiEncryptionKey = EncryptSessionKey(session, args.ClientPublicKey),
                OperatorId = session.UserId,
                OperatorName = session.UserName,
                TimeZone = session.TimeZone,
                Culture = session.Culture,
            };
        }

        /// <summary>
        /// Lists the external identities linked to the signed-in operator's own account.
        /// </summary>
        /// <param name="args">The input arguments; carries no criteria.</param>
        /// <exception cref="UserMessageException">The session is not an operator's.</exception>
        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated)]
        public virtual ListOperatorIdentitiesResult ListOperatorIdentities(ListOperatorIdentitiesArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            Guid operatorRowId = RequireOperatorSession().OperatorRowId;
            return new ListOperatorIdentitiesResult
            {
                Identities = HasExternalSignInTable(OperatorIdentityTableName) ? GetIdentitySummaries(operatorRowId) : [],
            };
        }

        /// <summary>
        /// Unlinks an external identity from the signed-in operator's own account.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// It needs the current password, as <see cref="ChangeOperatorPassword"/> does and with the same lockout. The operator's
        /// other sessions end, on every server, since one of them may have been opened with the identity; the session of this
        /// call goes on.
        /// </remarks>
        /// <exception cref="UserMessageException">
        /// The session is not an operator's, the password is wrong, or the account has no such identity.
        /// </exception>
        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual UnlinkOperatorIdentityResult UnlinkOperatorIdentity(UnlinkOperatorIdentityArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            var session = RequireOperatorSession();
            VerifyCurrentPassword(session, args.CurrentPassword, UnlinkOperatorIdentitySource);

            var repository = OperatorIdentityRepository;
            var link = repository.GetByOperator(session.OperatorRowId).FirstOrDefault(row => row.RowId == args.IdentityRowId);
            bool unlinked = link is not null && repository.Unlink(session.OperatorRowId, link.RowId);
            if (unlinked) { WriteUnlinkAudit(session.UserId, link!, SystemActions.UnlinkOperatorIdentity); }
            // Unlike after a password change, the account is unchanged, so deleting the seeds is what ends the sessions and a
            // failure is reported. It also runs when the link is gone, so that a retry after such a failure ends them.
            SessionRepository.DeleteOtherOperatorSessions(session.OperatorRowId, AccessToken, SessionInfoService.RemoveByStorageKey);
            if (!unlinked)
            {
                throw new UserMessageException(PolhemMessages.OperatorIdentityNotFound,
                    "The account has no such linked identity.");
            }
            return new UnlinkOperatorIdentityResult();
        }

        /// <summary>
        /// Lists the external identities linked to an operator account. Restricted to local calls.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>Who may call it is the same as for <see cref="AddOperator"/>.</remarks>
        /// <exception cref="NotSupportedException">Thrown when the business object was not constructed for a local call.</exception>
        /// <exception cref="InvalidOperationException">Thrown when no operator has the id.</exception>
        [ApiAccessControl(ApiProtectionLevel.LocalOnly, ApiAccessRequirement.Authenticated)]
        public virtual GetOperatorIdentitiesResult GetOperatorIdentities(GetOperatorIdentitiesArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireOperatorManagement(nameof(GetOperatorIdentities));
            return new GetOperatorIdentitiesResult { Identities = GetIdentitySummaries(FindOperator(args.OperatorId).RowId) };
        }

        /// <summary>
        /// Unlinks every external identity of an operator account and ends its sessions. Restricted to local calls.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// For an operator whose account at the provider is lost or taken over. Who may call it is the same as for
        /// <see cref="AddOperator"/>. The password keeps working.
        /// </remarks>
        /// <exception cref="NotSupportedException">Thrown when the business object was not constructed for a local call.</exception>
        /// <exception cref="InvalidOperationException">Thrown when no operator has the id.</exception>
        [ApiAccessControl(ApiProtectionLevel.LocalOnly, ApiAccessRequirement.Authenticated)]
        public virtual UnlinkOperatorIdentitiesResult UnlinkOperatorIdentities(UnlinkOperatorIdentitiesArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireOperatorManagement(nameof(UnlinkOperatorIdentities));
            var account = FindOperator(args.OperatorId);

            int count = UnlinkAllIdentities(account.RowId, account.OperatorId, SystemActions.UnlinkOperatorIdentities);
            SessionRepository.DeleteOperatorSessions(account.RowId, string.Empty, SessionInfoService.RemoveByStorageKey);
            return new UnlinkOperatorIdentitiesResult { UnlinkedCount = count };
        }

        private IExternalSignInService? ExternalSignInService => Services.GetService<IExternalSignInService>();

        private IdentityProviderSet OperatorIdentityProviders
            => Services.GetRequiredService<IIdentityProviderService>().Get(IdentityProviderSet.OperatorScope);

        private IOperatorIdentityRepository OperatorIdentityRepository
            => Services.GetRequiredService<IRepositoryFactory>().Create<IOperatorIdentityRepository>();

        /// <summary>
        /// Refuses an identity that no enabled provider vouches for.
        /// </summary>
        /// <param name="identity">The identity.</param>
        /// <param name="source">The action, for the sign-in log.</param>
        /// <returns>The provider of the identity.</returns>
        /// <remarks>
        /// IMPORTANT: the settings are read again, because minutes pass between the callback, the code and the ticket. A
        /// provider that was disabled or given another address meanwhile vouches for nobody.
        /// </remarks>
        private IdentityProviderInfo RequireVerifiedIdentity(ExternalIdentity identity, string source)
        {
            var provider = OperatorIdentityProviders.FindEnabled(identity.ProviderId)
                ?? throw RefuseExternalSignIn(null, "The identity provider is unknown or disabled.", source);
            if (StringUtilities.IsEmpty(identity.Issuer) || identity.Issuer.Length > IdentityProviderInfo.IssuerMaxLength
                || StringUtilities.IsEmpty(identity.Subject) || identity.Subject.Length > SubjectMaxLength)
            {
                throw RefuseExternalSignIn(null, $"Provider '{provider.ProviderId}' did not say who signed in.", source);
            }
            if (!string.Equals(IdentityProviderInfo.NormalizeIssuer(identity.Issuer), provider.Issuer, StringComparison.Ordinal))
                throw RefuseExternalSignIn(null, $"The issuer is not the one of provider '{provider.ProviderId}'.", source);
            return provider;
        }

        /// <summary>
        /// Takes a link back when the account was disabled or given another password while it was being linked.
        /// </summary>
        /// <remarks>
        /// IMPORTANT: a password reset changes the account first and unlinks its identities after, so either it removes the
        /// link, or this sees the changed account. Otherwise a password that is no longer valid would leave a way in.
        /// </remarks>
        private void RequireUnchangedAccount(OperatorRow account, string sessionStamp, OperatorIdentityRow link, string source)
        {
            var current = OperatorRepository.FindByRowId(account.RowId);
            if (current is { Enabled: true } && string.Equals(current.SessionStamp, sessionStamp, StringComparison.Ordinal)) { return; }
            OperatorIdentityRepository.Unlink(account.RowId, link.RowId);
            throw RefuseExternalSignIn(account.OperatorId, "The operator account changed meanwhile.", source);
        }

        private int UnlinkAllIdentities(Guid operatorRowId, string operatorId, string action)
        {
            var links = OperatorIdentityRepository.GetByOperator(operatorRowId);
            int count = OperatorIdentityRepository.UnlinkAll(operatorRowId);
            foreach (var link in links) { WriteUnlinkAudit(operatorId, link, action); }
            return count;
        }

        // A deployment from before external sign-in may not have the table yet.
        private bool HasOperatorIdentityTable => HasCommonTable(OperatorIdentityTableName);

        // With external sign-in set up, a missing table is an error to report rather than an empty list.
        private bool HasExternalSignInTable(string tableName) => ExternalSignInService is not null || HasCommonTable(tableName);

        private bool HasCommonTable(string tableName)
            => DefineAccess.GetDbCategorySettings().Categories?.GetOrDefault(DbCategoryIds.Common)?.Tables?
                .Contains(tableName) == true;

        /// <summary>
        /// Issues the session of an operator who signed in with a linked identity.
        /// </summary>
        private SessionInfo CreateLinkedSession(OperatorRow account, string sessionStamp, OperatorIdentityRow link,
            IdentityProviderInfo provider, string source)
        {
            var session = CreateOperatorSessionInfo(account, sessionStamp, s_defaultSessionLifetime);
            // IMPORTANT: written after the session's seed. Unlinking removes the link first and the seeds after, so either it
            // finds this seed, or this finds the link gone.
            if (!OperatorIdentityRepository.RecordLogin(link.RowId))
            {
                SessionInfoService.Remove(session.AccessToken);
                SessionRepository.DeleteSession(session.AccessToken);
                throw RefuseExternalSignIn(account.OperatorId, "The identity was unlinked meanwhile.", source);
            }
            WriteLoginAudit(LoginEvent.LoginSucceeded, session.UserId, OperatorInfo.CompanyPlaceholder,
                OperatorInfo.CompanyPlaceholder, session.UserName, session.AccessToken, null, $"{source}:{provider.ProviderId}");
            return session;
        }

        /// <summary>
        /// Records why an external sign-in is refused, and returns the exception that does not say it.
        /// </summary>
        /// <param name="operatorId">The operator id, when one is known.</param>
        /// <param name="reason">The reason. It names no subject, code, verifier or token.</param>
        /// <param name="source">The action.</param>
        private UserMessageException RefuseExternalSignIn(string? operatorId, string reason, string source)
        {
            WriteLoginAudit(LoginEvent.LoginFailed, operatorId, OperatorInfo.CompanyPlaceholder, OperatorInfo.CompanyPlaceholder,
                null, null, reason, source);
            return new UserMessageException(PolhemMessages.ExternalSignInRefused, "The external sign-in was not accepted.");
        }

        private static string IdentityName(ExternalIdentity identity)
            => Truncate(identity.DisplayName, IdentityNameMaxLength) ?? string.Empty;

        private OperatorRow FindOperator(string? operatorId)
        {
            string id = RequireOperatorId(operatorId);
            return OperatorRepository.FindById(id) ?? throw new InvalidOperationException($"No operator has id '{id}'.");
        }

        private List<OperatorIdentitySummary> GetIdentitySummaries(Guid operatorRowId)
            => [.. OperatorIdentityRepository.GetByOperator(operatorRowId).Select(row => new OperatorIdentitySummary
            {
                RowId = row.RowId,
                Issuer = row.Issuer,
                DisplayName = row.DisplayName,
                LinkedAt = row.LinkedAt,
                LastLoginAt = row.LastLoginAt,
            })];

        private void WriteUnlinkAudit(string operatorId, OperatorIdentityRow link, string action)
            => WriteTableAudit(OperatorIdentityTableName, link.RowId.ToString(), ChangeKind.Delete, action,
                () => AuditDiffGram.ForFieldUpdate(OperatorIdentityTableName, link.RowId.ToString(), "operator_id", operatorId, null,
                    [("issuer", link.Issuer), ("display_name", link.DisplayName)]));
    }
}
