using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using Polhem.Definition.Identity;
using Polhem.OAuth2;

namespace Polhem.Hosting.ExternalSignIn.Internal
{
    /// <summary>
    /// Reads the discovery documents of the identity providers and keeps each for an hour, a failure for ten seconds.
    /// </summary>
    internal sealed class DiscoveryReader(ExternalSignInSettings settings, IServiceProvider services, TimeProvider timeProvider)
    {
        private static readonly TimeSpan s_lifetime = TimeSpan.FromHours(1);
        private static readonly TimeSpan s_failureLifetime = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(15);

        // One entry for each provider id, so a changed address replaces the document of the old one.
        private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

        // Anyone may open the start address, so an unreachable provider must not cost a request and a log entry of its own for
        // each visitor: one reads at a time, and the others take its answer.
        private readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new(StringComparer.Ordinal);

        /// <summary>Gets the document of a provider, from the cache when it is still fresh.</summary>
        /// <param name="provider">The provider.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The document. It is shared: copy from it, and do not change it.</returns>
        public async Task<OidcOAuth2Options> GetAsync(IdentityProviderInfo provider, CancellationToken cancellationToken)
        {
            if (FindFresh(provider) is { } entry) { return entry.GetDocument(); }

            var gate = _gates.GetOrAdd(provider.ProviderId, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (FindFresh(provider) is { } read) { return read.GetDocument(); }
                var document = await ReadAsync(provider.Issuer, cancellationToken).ConfigureAwait(false);
                _entries[provider.ProviderId] = new Entry(provider.Issuer, document, null, timeProvider.GetUtcNow() + s_lifetime);
                return document;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The visitor left, which says nothing about the provider.
                throw;
            }
            catch (Exception ex)
            {
                _entries[provider.ProviderId] = new Entry(provider.Issuer, null, ExceptionDispatchInfo.Capture(ex),
                    timeProvider.GetUtcNow() + s_failureLifetime);
                throw;
            }
            finally
            {
                gate.Release();
            }
        }

        private Entry? FindFresh(IdentityProviderInfo provider)
            => _entries.TryGetValue(provider.ProviderId, out var entry)
                && string.Equals(entry.Issuer, provider.Issuer, StringComparison.Ordinal)
                && timeProvider.GetUtcNow() < entry.ExpiresAt ? entry : null;

        /// <summary>Reads the document at an address, without the cache.</summary>
        /// <param name="issuer">The provider address.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        public async Task<OidcOAuth2Options> ReadAsync(string issuer, CancellationToken cancellationToken)
        {
            using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limited.CancelAfter(s_timeout);
            return await OidcOAuth2Options.FromDiscoveryAsync(issuer, settings.HttpClientFactory?.Invoke(services), limited.Token)
                .ConfigureAwait(false);
        }

        private sealed record Entry(string Issuer, OidcOAuth2Options? Document, ExceptionDispatchInfo? Failure, DateTimeOffset ExpiresAt)
        {
            public OidcOAuth2Options GetDocument()
            {
                Failure?.Throw();
                return Document!;
            }
        }
    }
}
