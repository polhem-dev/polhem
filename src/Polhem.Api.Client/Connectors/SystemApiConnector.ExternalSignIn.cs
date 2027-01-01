using Polhem.Api.Core.Messages.System;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.JsonRpc.Payload;

namespace Polhem.Api.Client.Connectors
{
    /// <summary>
    /// External sign-in calls of <see cref="SystemApiConnector"/>: an operator signing in with an external identity, the
    /// identities linked to an account, and the identity providers. Split out for file size only.
    /// </summary>
    public partial class SystemApiConnector
    {
        /// <summary>
        /// Asynchronously lists the external identity providers an operator can sign in with.
        /// </summary>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>It needs no session. The list is empty when the server has no external sign-in.</remarks>
        public virtual async Task<ListSignInProvidersResponse> ListSignInProvidersAsync(CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync<ListSignInProvidersResponse>(SystemActions.ListSignInProviders, new ListSignInProvidersRequest(),
                PayloadFormat.Encoded, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously signs in with the one-time code of an operator's external sign-in.
        /// </summary>
        /// <param name="providerId">The id of the provider the sign-in was started with.</param>
        /// <param name="code">The code the return address received.</param>
        /// <param name="codeVerifier">The verifier whose challenge started the sign-in.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <returns>
        /// The signed-in operator. When the identity is linked to no operator, <see cref="PolhemApiClient.Session"/> stays as it
        /// was and the response carries a <see cref="OperatorExternalLoginResponse.LinkTicket"/> for
        /// <see cref="LinkOperatorIdentityAsync"/>.
        /// </returns>
        public virtual async Task<OperatorExternalLoginResponse> OperatorExternalLoginAsync(string providerId, string code,
            string codeVerifier, CancellationToken cancellationToken = default)
        {
            var (publicKey, privateKey) = CreateKeyExchange();
            var request = new OperatorExternalLoginRequest
            {
                ProviderId = providerId,
                Code = code,
                CodeVerifier = codeVerifier,
                ClientPublicKey = publicKey
            };
            var result = await ExecuteAsync<OperatorExternalLoginResponse>(SystemActions.OperatorExternalLogin, request,
                PayloadFormat.Encoded, cancellationToken).ConfigureAwait(false);
            if (result.AccessToken != Guid.Empty)
                SignInOperator(result.AccessToken, result.ApiEncryptionKey, privateKey, result.TimeZone);
            return result;
        }

        /// <summary>
        /// Asynchronously links an external identity to an operator account and signs in.
        /// </summary>
        /// <param name="linkTicket">The ticket <see cref="OperatorExternalLoginAsync"/> returned.</param>
        /// <param name="codeVerifier">The verifier whose challenge started the sign-in.</param>
        /// <param name="operatorId">The operator's login id.</param>
        /// <param name="password">The operator's password.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<LinkOperatorIdentityResponse> LinkOperatorIdentityAsync(string linkTicket, string codeVerifier,
            string operatorId, string password, CancellationToken cancellationToken = default)
        {
            var (publicKey, privateKey) = CreateKeyExchange();
            var request = new LinkOperatorIdentityRequest
            {
                LinkTicket = linkTicket,
                CodeVerifier = codeVerifier,
                OperatorId = operatorId,
                Password = password,
                ClientPublicKey = publicKey
            };
            var result = await ExecuteAsync<LinkOperatorIdentityResponse>(SystemActions.LinkOperatorIdentity, request,
                PayloadFormat.Encoded, cancellationToken).ConfigureAwait(false);
            SignInOperator(result.AccessToken, result.ApiEncryptionKey, privateKey, result.TimeZone);
            return result;
        }

        /// <summary>
        /// Asynchronously lists the external identities linked to the signed-in operator's account.
        /// </summary>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<ListOperatorIdentitiesResponse> ListOperatorIdentitiesAsync(CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync<ListOperatorIdentitiesResponse>(SystemActions.ListOperatorIdentities,
                new ListOperatorIdentitiesRequest(), cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously unlinks an external identity from the signed-in operator's account and ends the operator's other
        /// sessions.
        /// </summary>
        /// <param name="identityRowId">The row id of the link.</param>
        /// <param name="currentPassword">The operator's current password.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<UnlinkOperatorIdentityResponse> UnlinkOperatorIdentityAsync(Guid identityRowId,
            string currentPassword, CancellationToken cancellationToken = default)
        {
            var request = new UnlinkOperatorIdentityRequest { IdentityRowId = identityRowId, CurrentPassword = currentPassword };
            return await ExecuteAsync<UnlinkOperatorIdentityResponse>(SystemActions.UnlinkOperatorIdentity, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously lists the external identity providers of the operators, disabled ones included.
        /// </summary>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<ListIdentityProvidersResponse> ListIdentityProvidersAsync(CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync<ListIdentityProvidersResponse>(SystemActions.ListIdentityProviders,
                new ListIdentityProvidersRequest(), cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously adds an external identity provider or changes its settings.
        /// </summary>
        /// <param name="request">The settings.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <returns>
        /// Whether it was saved. When it was not, linked identities may stop working, and the caller has to confirm with
        /// <see cref="SaveIdentityProviderRequest.ConfirmIdentityImpact"/>.
        /// </returns>
        public virtual async Task<SaveIdentityProviderResponse> SaveIdentityProviderAsync(SaveIdentityProviderRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            return await ExecuteAsync<SaveIdentityProviderResponse>(SystemActions.SaveIdentityProvider, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously enables or disables an external identity provider.
        /// </summary>
        /// <param name="providerId">The provider id.</param>
        /// <param name="enabled">Whether the provider can be used to sign in from now on.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<SetIdentityProviderEnabledResponse> SetIdentityProviderEnabledAsync(string providerId, bool enabled,
            CancellationToken cancellationToken = default)
        {
            var request = new SetIdentityProviderEnabledRequest { ProviderId = providerId, Enabled = enabled };
            return await ExecuteAsync<SetIdentityProviderEnabledResponse>(SystemActions.SetIdentityProviderEnabled, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously has the server read the discovery document at a provider address.
        /// </summary>
        /// <param name="kind">The kind of provider.</param>
        /// <param name="issuer">The provider address.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<TestIdentityProviderResponse> TestIdentityProviderAsync(IdentityProviderKind kind, string issuer,
            CancellationToken cancellationToken = default)
        {
            var request = new TestIdentityProviderRequest { Kind = kind, Issuer = issuer };
            return await ExecuteAsync<TestIdentityProviderResponse>(SystemActions.TestIdentityProvider, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously lists the external identities linked to an operator account.
        /// </summary>
        /// <param name="operatorId">The operator's login id.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>Restricted to local calls, like <see cref="AddOperatorAsync"/>.</remarks>
        public virtual async Task<GetOperatorIdentitiesResponse> GetOperatorIdentitiesAsync(string operatorId,
            CancellationToken cancellationToken = default)
        {
            var request = new GetOperatorIdentitiesRequest { OperatorId = operatorId };
            return await ExecuteAsync<GetOperatorIdentitiesResponse>(SystemActions.GetOperatorIdentities, request, PayloadFormat.Plain,
                cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously unlinks every external identity of an operator account and ends its sessions.
        /// </summary>
        /// <param name="operatorId">The operator's login id.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>Restricted to local calls, like <see cref="AddOperatorAsync"/>.</remarks>
        public virtual async Task<UnlinkOperatorIdentitiesResponse> UnlinkOperatorIdentitiesAsync(string operatorId,
            CancellationToken cancellationToken = default)
        {
            var request = new UnlinkOperatorIdentitiesRequest { OperatorId = operatorId };
            return await ExecuteAsync<UnlinkOperatorIdentitiesResponse>(SystemActions.UnlinkOperatorIdentities, request,
                PayloadFormat.Plain, cancellationToken).ConfigureAwait(false);
        }
    }
}
