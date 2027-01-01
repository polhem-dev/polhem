using Polhem.Business.Security;
using Polhem.Definition.Identity;

namespace Polhem.Business.UnitTests.Security
{
    /// <summary>An in-memory <see cref="IExternalSignInService"/> with one-time codes and tickets a test adds.</summary>
    internal sealed class StubExternalSignInService : IExternalSignInService
    {
        private readonly Dictionary<string, (ExternalIdentity Identity, string Verifier)> _codes = [];

        public Dictionary<string, (ExternalIdentity Identity, string Verifier)> Tickets { get; } = [];

        public string TestError { get; set; } = string.Empty;

        /// <summary>Runs when a code was redeemed, before the business object sees the identity.</summary>
        public Action? AfterRedeem { get; set; }

        /// <summary>Runs when a ticket was removed, which is between the password check and the link.</summary>
        public Action? AfterRemoveTicket { get; set; }

        public string OperatorStartUrl => "https://erp.example.com/auth/external/operator/start";

        public string CallbackUrl => "https://erp.example.com/auth/external/callback";

        public string AddCode(ExternalIdentity identity, string verifier)
        {
            string code = "code-" + Guid.NewGuid().ToString("N");
            _codes[code] = (identity, verifier);
            return code;
        }

        public Task<ExternalIdentity?> RedeemOperatorCodeAsync(string providerId, string code, string codeVerifier,
            CancellationToken cancellationToken = default)
        {
            bool found = _codes.Remove(code, out var entry) && entry.Verifier == codeVerifier && entry.Identity.ProviderId == providerId;
            AfterRedeem?.Invoke();
            return Task.FromResult(found ? entry.Identity : null);
        }

        public Task<string> CreateLinkTicketAsync(ExternalIdentity identity, string codeVerifier, CancellationToken cancellationToken = default)
        {
            string ticket = "ticket-" + Guid.NewGuid().ToString("N");
            Tickets[ticket] = (identity, codeVerifier);
            return Task.FromResult(ticket);
        }

        public Task<ExternalIdentity?> FindLinkTicketAsync(string ticket, string codeVerifier, CancellationToken cancellationToken = default)
            => Task.FromResult(Tickets.TryGetValue(ticket, out var entry) && entry.Verifier == codeVerifier ? entry.Identity : null);

        public Task RemoveLinkTicketAsync(string ticket, CancellationToken cancellationToken = default)
        {
            Tickets.Remove(ticket);
            AfterRemoveTicket?.Invoke();
            return Task.CompletedTask;
        }

        public Task<string> TestProviderAsync(string issuer, CancellationToken cancellationToken = default) => Task.FromResult(TestError);
    }

    /// <summary>An <see cref="IIdentityProviderService"/> over the providers a test sets.</summary>
    internal sealed class StubIdentityProviderService : IIdentityProviderService
    {
        public List<IdentityProviderInfo> Providers { get; } = [];

        public int Reads { get; private set; }

        public IdentityProviderSet Get(string scope)
        {
            Reads++;
            return new IdentityProviderSet(scope, Providers);
        }

        public void Remove(string scope) { }
    }
}
