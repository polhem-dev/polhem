using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Distributed;
using Polhem.Business.Security;

namespace Polhem.Hosting.ExternalSignIn.Internal
{
    /// <summary>
    /// Keeps the identities that wait to be linked to an account.
    /// </summary>
    /// <remarks>
    /// The cache holds a hash of the ticket and a protected entry, so reading the cache gives neither a usable ticket nor an
    /// identity.
    /// </remarks>
    internal sealed class LinkTicketStore(IDistributedCache cache, IDataProtectionProvider dataProtection, TimeProvider timeProvider)
    {
        /// <summary>How long a ticket is valid: the time to type an id and a password.</summary>
        public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

        private const int TicketBytes = 32;
        private const int TicketLength = 43;

        private readonly IDataProtector _protector = dataProtection.CreateProtector("Polhem.Hosting.ExternalSignIn.LinkTicket.v1");

        public async Task<string> CreateAsync(ExternalIdentity identity, string codeVerifier, CancellationToken cancellationToken)
        {
            string ticket = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(TicketBytes));
            var entry = new Entry(Hash(codeVerifier), timeProvider.GetUtcNow() + Lifetime, identity);
            await cache.SetAsync(GetKey(ticket), _protector.Protect(JsonSerializer.SerializeToUtf8Bytes(entry)),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = Lifetime }, cancellationToken).ConfigureAwait(false);
            return ticket;
        }

        public async Task<ExternalIdentity?> FindAsync(string ticket, string codeVerifier, CancellationToken cancellationToken)
        {
            if (ticket.Length != TicketLength) { return null; }
            byte[]? data = await cache.GetAsync(GetKey(ticket), cancellationToken).ConfigureAwait(false);
            if (data is null) { return null; }
            try
            {
                var entry = JsonSerializer.Deserialize<Entry>(_protector.Unprotect(data));
                return entry is not null && timeProvider.GetUtcNow() < entry.ExpiresAt
                    && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Hash(codeVerifier)), Encoding.ASCII.GetBytes(entry.VerifierHash))
                    ? entry.Identity
                    : null;
            }
            catch (Exception ex) when (ex is CryptographicException or JsonException)
            {
                // Not written by this application with its current keys.
                return null;
            }
        }

        public async Task RemoveAsync(string ticket, CancellationToken cancellationToken)
        {
            if (ticket.Length == TicketLength) { await cache.RemoveAsync(GetKey(ticket), cancellationToken).ConfigureAwait(false); }
        }

        private static string GetKey(string ticket) => "Polhem.ExternalSignIn.Link:" + Hash(ticket);

        private static string Hash(string value) => WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

        private sealed record Entry(string VerifierHash, DateTimeOffset ExpiresAt, ExternalIdentity Identity);
    }
}
