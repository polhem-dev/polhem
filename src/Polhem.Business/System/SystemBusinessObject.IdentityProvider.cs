using System.Text;
using Polhem.Business.AuditLog;
using Polhem.Core;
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
    /// Identity provider half of <see cref="SystemBusinessObject"/>: what a deployment operator does with the external identity
    /// providers the operators sign in with. Split out for file size only.
    /// </summary>
    public partial class SystemBusinessObject
    {
        private const string IdentityProviderTableName = "st_identity_provider";

        /// <summary>
        /// Lists the external identity providers of the operators, disabled ones included.
        /// </summary>
        /// <param name="args">The input arguments; carries no criteria.</param>
        /// <remarks>
        /// It says whether a provider has a client secret, never what it is. For a signed-in deployment operator only, whatever a
        /// replaced authorization service grants.
        /// </remarks>
        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated)]
        public virtual ListIdentityProvidersResult ListIdentityProviders(ListIdentityProvidersArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireIdentityProviderManagement();
            return new ListIdentityProvidersResult
            {
                CanStoreSecret = SecretProtector.IsAvailable,
                CallbackUrl = ExternalSignInService?.CallbackUrl ?? string.Empty,
                Providers = [.. (HasExternalSignInTable(IdentityProviderTableName) ? IdentityProviderRepository.GetAll() : []).Select(provider => new IdentityProviderSummary
                {
                    ProviderId = provider.ProviderId,
                    ProviderName = provider.ProviderName,
                    Kind = provider.Kind,
                    Issuer = provider.Issuer,
                    ClientId = provider.ClientId,
                    HasClientSecret = StringUtilities.IsNotEmpty(provider.ProtectedClientSecret),
                    ClientAuthentication = provider.ClientAuthentication,
                    Enabled = provider.Enabled,
                })],
            };
        }

        /// <summary>
        /// Adds an external identity provider, or changes the settings of one.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// The client secret is stored encrypted and no call returns it. An empty one keeps the stored secret, except when the
        /// address changes: the stored secret belongs to the old address, and must not be sent to another one.
        /// <para>
        /// Another address or client id may leave the linked identities without a way in, because a provider may name the
        /// same person differently. Nothing is saved then until the caller confirms
        /// (<see cref="SaveIdentityProviderArgs.ConfirmIdentityImpact"/>).
        /// </para>
        /// <para>
        /// It does not enable or disable a provider that exists; <see cref="SetIdentityProviderEnabled"/> does. A form that was
        /// opened before somebody disabled the provider therefore cannot enable it again.
        /// </para>
        /// <para>For a signed-in deployment operator only, whatever a replaced authorization service grants.</para>
        /// </remarks>
        /// <exception cref="UserMessageException">The caller is no operator, or an argument is not acceptable.</exception>
        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual SaveIdentityProviderResult SaveIdentityProvider(SaveIdentityProviderArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireIdentityProviderManagement();

            string providerId = (args.ProviderId ?? string.Empty).Trim();
            if (args.IsNew && !IdentityProviderInfo.IsValidId(providerId))
            {
                throw new UserMessageException(PolhemMessages.IdentityProviderInvalidId,
                    "Invalid provider id. Use 1-{0} lowercase letters, digits and hyphens.", IdentityProviderInfo.ProviderIdMaxLength);
            }
            var existing = IdentityProviderRepository.GetAll()
                .FirstOrDefault(item => string.Equals(item.ProviderId, providerId, StringComparison.Ordinal));
            if (args.IsNew && existing is not null)
            {
                throw new UserMessageException(PolhemMessages.IdentityProviderAlreadyExists,
                    "An identity provider with id '{0}' already exists.", providerId);
            }
            if (!args.IsNew && existing is null) { throw IdentityProviderNotFound(providerId); }
            // A stale form would put its old client id next to the secret somebody else has just saved.
            if (existing is not null && (IsStale(args.PreviousIssuer, existing.Issuer) || IsStale(args.PreviousClientId, existing.ClientId)))
                throw IdentityProviderChanged();

            var provider = ReadIdentityProvider(args, providerId, existing);
            int affected = existing is not null
                && (!string.Equals(existing.Issuer, provider.Issuer, StringComparison.Ordinal)
                    || !string.Equals(existing.ClientId, provider.ClientId, StringComparison.Ordinal))
                ? OperatorIdentityRepository.CountByIssuer(existing.Issuer)
                : 0;
            if (affected > 0 && !args.ConfirmIdentityImpact)
                return new SaveIdentityProviderResult { AffectedIdentityCount = affected };

            if (existing is null)
            {
                IdentityProviderRepository.Insert(provider);
            }
            else if (!IdentityProviderRepository.Update(provider, existing))
            {
                throw IdentityProviderChanged();
            }
            ForgetIdentityProviders();
            WriteIdentityProviderAudit(provider, existing);
            return new SaveIdentityProviderResult { Saved = true, AffectedIdentityCount = affected };
        }

        /// <summary>
        /// Enables or disables an external identity provider.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// A disabled provider signs nobody in from now on. Sessions that exist go on until they expire, and the links stay, so
        /// enabling it again restores the sign-in. For a signed-in deployment operator only, whatever a replaced authorization
        /// service grants.
        /// </remarks>
        /// <exception cref="UserMessageException">The caller is no operator, or no provider has the id.</exception>
        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual SetIdentityProviderEnabledResult SetIdentityProviderEnabled(SetIdentityProviderEnabledArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireIdentityProviderManagement();
            string providerId = args.ProviderId ?? string.Empty;
            if (!IdentityProviderInfo.IsValidId(providerId) || !IdentityProviderRepository.SetEnabled(providerId, args.Enabled))
                throw IdentityProviderNotFound(Truncate(providerId, IdentityProviderInfo.ProviderIdMaxLength) ?? string.Empty);

            ForgetIdentityProviders();
            WriteTableAudit(IdentityProviderTableName, providerId, ChangeKind.Update, SystemActions.SetIdentityProviderEnabled,
                () => AuditDiffGram.ForFieldUpdate(IdentityProviderTableName, providerId, "enabled", null, args.Enabled,
                    [(SysFields.Id, providerId)]));
            return new SetIdentityProviderEnabledResult();
        }

        /// <summary>
        /// Reads the discovery document at a provider address and compares its issuer with the address.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// It sends no client id or secret, so it does not show whether those are right. For a signed-in deployment operator
        /// only, whatever a replaced authorization service grants.
        /// </remarks>
        /// <exception cref="UserMessageException">The caller is no operator, or the address is not acceptable.</exception>
        [ApiAccessControl(ApiProtectionLevel.Encrypted, ApiAccessRequirement.Authenticated)]
        public virtual async Task<TestIdentityProviderResult> TestIdentityProvider(TestIdentityProviderArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireIdentityProviderManagement();
            string issuer = RequireIssuer(args.Kind, args.Issuer);

            string error = ExternalSignInService is { } service
                ? await service.TestProviderAsync(issuer).ConfigureAwait(false)
                : "External sign-in is not set up on this server.";
            return new TestIdentityProviderResult { Succeeded = error.Length == 0, ErrorMessage = error };
        }

        private IConfigSecretProtector SecretProtector => Services.GetRequiredService<IConfigSecretProtector>();

        private IIdentityProviderRepository IdentityProviderRepository
            => Services.GetRequiredService<IRepositoryFactory>().Create<IIdentityProviderRepository>();

        private void ForgetIdentityProviders()
            => Services.GetRequiredService<IIdentityProviderService>().Remove(IdentityProviderSet.OperatorScope);

        // Refuses a remote call without a token for the reason `RequireCompanyManagement` gives.
        private void RequireIdentityProviderManagement()
        {
            if (!IsLocalCall && AccessToken == Guid.Empty)
                throw new AuthenticationRequiredException(PolhemMessages.SessionAccessTokenRequired, "Access token is required.");
            RequireOperatorOrHost(DeploymentAction.ManageIdentityProvider);
        }

        private IdentityProviderInfo ReadIdentityProvider(SaveIdentityProviderArgs args, string providerId, IdentityProviderInfo? existing)
        {
            string name = (args.ProviderName ?? string.Empty).Trim();
            if (name.Length is 0 or > IdentityProviderInfo.ProviderNameMaxLength)
            {
                throw new UserMessageException(PolhemMessages.IdentityProviderNameInvalid,
                    "The provider name must have 1 to {0} characters.", IdentityProviderInfo.ProviderNameMaxLength);
            }
            string issuer = RequireIssuer(args.Kind, args.Issuer);
            string clientId = (args.ClientId ?? string.Empty).Trim();
            if (clientId.Length is 0 or > IdentityProviderInfo.ClientIdMaxLength)
            {
                throw new UserMessageException(PolhemMessages.IdentityProviderClientIdInvalid,
                    "The client id must have 1 to {0} characters.", IdentityProviderInfo.ClientIdMaxLength);
            }
            if (!Enum.IsDefined(args.ClientAuthentication))
                throw new ArgumentException("The client authentication is unknown.", nameof(args));

            return new IdentityProviderInfo
            {
                ProviderId = providerId,
                ProviderName = name,
                Kind = args.Kind,
                Issuer = issuer,
                ClientId = clientId,
                ProtectedClientSecret = ProtectClientSecret(args.ClientSecret, issuer, existing),
                ClientAuthentication = args.ClientAuthentication,
                Enabled = existing?.Enabled ?? args.Enabled,
            };
        }

        // IMPORTANT: no message here may include the secret, not even a part of it.
        private string ProtectClientSecret(string? given, string issuer, IdentityProviderInfo? existing)
        {
            string secret = (given ?? string.Empty).Trim();
            if (secret.Length == 0 && existing is not null && StringUtilities.IsNotEmpty(existing.ProtectedClientSecret)
                && string.Equals(existing.Issuer, issuer, StringComparison.Ordinal))
            {
                return existing.ProtectedClientSecret;
            }
            if (secret.Length is 0 or > IdentityProviderInfo.ClientSecretMaxLength || !Ascii.IsValid(secret))
            {
                throw new UserMessageException(PolhemMessages.IdentityProviderSecretRequired,
                    "Enter a client secret of 1 to {0} ASCII characters. A new provider and a changed address need one.",
                    IdentityProviderInfo.ClientSecretMaxLength);
            }
            if (!SecretProtector.IsAvailable)
            {
                throw new UserMessageException(PolhemMessages.IdentityProviderKeyMissing,
                    "The deployment has no configuration encryption key, so it cannot store a client secret.");
            }
            return SecretProtector.Protect(secret);
        }

        private static string RequireIssuer(IdentityProviderKind kind, string? value)
        {
            string issuer = IdentityProviderInfo.NormalizeIssuer(value);
            if (!IdentityProviderInfo.IsValidIssuer(kind, issuer))
            {
                throw new UserMessageException(PolhemMessages.IdentityProviderIssuerInvalid,
                    "The address cannot be used for this kind of identity provider.");
            }
            return issuer;
        }

        private static bool IsStale(string? previous, string stored)
            => StringUtilities.IsNotEmpty(previous) && !string.Equals(previous, stored, StringComparison.Ordinal);

        private static UserMessageException IdentityProviderChanged()
            => new(PolhemMessages.IdentityProviderChanged, "Someone else changed the identity provider. Load it again and retry.");

        private static UserMessageException IdentityProviderNotFound(string providerId)
            => new(PolhemMessages.IdentityProviderNotFound, "No identity provider with id '{0}' exists.", providerId);

        /// <summary>
        /// Records a saved provider: one entry for a new one, and one for each setting that changed.
        /// </summary>
        /// <remarks>
        /// WARNING: a client secret must not reach the log database, encrypted or not. Only that it changed is recorded.
        /// </remarks>
        private void WriteIdentityProviderAudit(IdentityProviderInfo provider, IdentityProviderInfo? before)
        {
            const string action = SystemActions.SaveIdentityProvider;
            var values = AuditedSettings(provider);
            if (before is null)
            {
                WriteTableAudit(IdentityProviderTableName, provider.ProviderId, ChangeKind.Insert, action,
                    () => AuditDiffGram.ForInsert(IdentityProviderTableName, [(SysFields.Id, provider.ProviderId), .. values]));
                return;
            }

            var changes = AuditedSettings(before).Zip(values)
                .Where(pair => !Equals(pair.First.Value, pair.Second.Value))
                .Select(pair => (pair.First.Name, Before: pair.First.Value, After: pair.Second.Value)).ToList();
            if (!string.Equals(before.ProtectedClientSecret, provider.ProtectedClientSecret, StringComparison.Ordinal))
                changes.Add((ProtectedFields.ClientSecret, null, "(changed)"));
            foreach (var (name, old, current) in changes)
            {
                WriteTableAudit(IdentityProviderTableName, provider.ProviderId, ChangeKind.Update, action,
                    () => AuditDiffGram.ForFieldUpdate(IdentityProviderTableName, provider.ProviderId, name, old, current,
                        [(SysFields.Id, provider.ProviderId)]));
            }
        }

        private static (string Name, object? Value)[] AuditedSettings(IdentityProviderInfo provider) =>
        [
            (SysFields.Name, provider.ProviderName),
            ("kind", provider.Kind.ToString()),
            ("issuer", provider.Issuer),
            ("client_id", provider.ClientId),
            ("client_authentication", provider.ClientAuthentication.ToString()),
            ("enabled", provider.Enabled),
        ];
    }
}
