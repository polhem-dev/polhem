using Polhem.Definition.Identity;
using Polhem.Definition.Security;
using Polhem.OAuth2;
using Polhem.OAuth2.AspNetCore;

namespace Polhem.Hosting.ExternalSignIn.Internal
{
    /// <summary>
    /// Gives <see cref="OAuth2Manager"/> the identity providers the operators manage.
    /// </summary>
    internal sealed class OperatorClientSource(
        IIdentityProviderService providers, IConfigSecretProtector protector, DiscoveryReader discovery, ExternalSignInSettings settings)
        : IOAuth2ClientSource
    {
        // A name the host gives a client of its own does not start like this, and `OAuth2Manager` looks those up first.
        private const string ClientNamePrefix = "polhem-operator:";

        /// <summary>Gets the client name of a provider.</summary>
        /// <param name="providerId">The provider id.</param>
        public static string GetClientName(string providerId) => ClientNamePrefix + providerId;

        /// <inheritdoc/>
        public async Task<OAuth2OptionsBase?> GetOptionsAsync(string clientName, CancellationToken cancellationToken)
        {
            if (!clientName.StartsWith(ClientNamePrefix, StringComparison.Ordinal)) { return null; }
            var provider = providers.Get(IdentityProviderSet.OperatorScope).FindEnabled(clientName[ClientNamePrefix.Length..]);
            if (provider is null) { return null; }

            string secret = protector.Unprotect(provider.ProtectedClientSecret);
            if (secret.Length == 0)
            {
                throw new InvalidOperationException(
                    $"The client secret of identity provider '{provider.ProviderId}' cannot be read with the deployment's configuration encryption key.");
            }
            var document = await discovery.GetAsync(provider, cancellationToken).ConfigureAwait(false);
            return new OidcOAuth2Options
            {
                // The package refuses the names of the providers it has types for, such as "google".
                ProviderName = "Operator." + provider.ProviderId,
                Issuer = document.Issuer,
                AuthorizationEndpoint = document.AuthorizationEndpoint,
                TokenEndpoint = document.TokenEndpoint,
                UserInfoEndpoint = document.UserInfoEndpoint,
                RequireCallbackIssuer = document.RequireCallbackIssuer,
                // IMPORTANT: without it a provider that returns no ID token would be believed on its user information alone,
                // and no issuer would have been verified.
                RequireIdToken = true,
                ClientAuthentication = provider.ClientAuthentication switch
                {
                    IdentityProviderClientAuthentication.Post => ClientAuthenticationMethod.ClientSecretPost,
                    IdentityProviderClientAuthentication.Basic => ClientAuthenticationMethod.ClientSecretBasic,
                    _ => document.ClientAuthentication,
                },
                ClientId = provider.ClientId,
                ClientSecret = secret,
                RedirectUri = settings.CallbackUrl,
            };
        }
    }
}
