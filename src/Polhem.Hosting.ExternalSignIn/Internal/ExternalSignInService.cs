using System.Text.Json;
using Polhem.Business.Security;
using Polhem.OAuth2;
using Polhem.OAuth2.AspNetCore;

namespace Polhem.Hosting.ExternalSignIn.Internal
{
    /// <summary>
    /// <see cref="IExternalSignInService"/> over Polhem.OAuth2.
    /// </summary>
    internal sealed class ExternalSignInService(
        OAuth2Manager manager, LinkTicketStore tickets, DiscoveryReader discovery, ExternalSignInSettings settings)
        : IExternalSignInService
    {
        /// <inheritdoc/>
        public string OperatorStartUrl => settings.StartUrl;

        /// <inheritdoc/>
        public string CallbackUrl => settings.CallbackUrl;

        /// <inheritdoc/>
        public async Task<ExternalIdentity?> RedeemOperatorCodeAsync(string providerId, string code, string codeVerifier,
            CancellationToken cancellationToken = default)
        {
            var user = await manager.RedeemAppCodeAsync(OperatorClientSource.GetClientName(providerId), code, codeVerifier, cancellationToken)
                .ConfigureAwait(false);
            if (user is null) { return null; }
            string name = string.IsNullOrWhiteSpace(user.UserName) ? user.Email ?? string.Empty : user.UserName;
            return new ExternalIdentity(providerId, user.Issuer ?? string.Empty, user.UserId ?? string.Empty, name);
        }

        /// <inheritdoc/>
        public Task<string> CreateLinkTicketAsync(ExternalIdentity identity, string codeVerifier, CancellationToken cancellationToken = default)
            => tickets.CreateAsync(identity, codeVerifier, cancellationToken);

        /// <inheritdoc/>
        public Task<ExternalIdentity?> FindLinkTicketAsync(string ticket, string codeVerifier, CancellationToken cancellationToken = default)
            => tickets.FindAsync(ticket, codeVerifier, cancellationToken);

        /// <inheritdoc/>
        public Task RemoveLinkTicketAsync(string ticket, CancellationToken cancellationToken = default)
            => tickets.RemoveAsync(ticket, cancellationToken);

        /// <inheritdoc/>
        public async Task<string> TestProviderAsync(string issuer, CancellationToken cancellationToken = default)
        {
            try
            {
                await discovery.ReadAsync(issuer, cancellationToken).ConfigureAwait(false);
                return string.Empty;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return "The provider did not answer in time.";
            }
            catch (HttpRequestException ex)
            {
                // Polhem.OAuth2 reports an answer it refuses, such as status 404, without an inner exception. A connection that
                // failed has one, and its message can hold details of the server's network.
                return ex.InnerException is null ? ex.Message : "The provider cannot be reached from the server.";
            }
            catch (JsonException)
            {
                return "The address does not return a discovery document.";
            }
            catch (Exception ex) when (ex is ArgumentException or OAuth2Exception)
            {
                return ex.Message;
            }
        }
    }
}
