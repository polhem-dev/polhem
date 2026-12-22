using System.Collections.Concurrent;
using Polhem.Definition.Identity;

namespace Polhem.ObjectCaching
{
    /// <summary>
    /// In-memory <see cref="ICacheNotifyVersionStore"/> backed by a concurrent dictionary.
    /// </summary>
    /// <remarks>
    /// Versions are per-process observations, not authoritative state — the notify table remains the
    /// source of truth. An unobserved key reports <c>0</c>, which makes a freshly started process
    /// treat every entry as current until the first poll completes.
    /// <para>
    /// The versions of ended sessions are forgotten after <see cref="SessionRetention"/>. Each session has a key of its
    /// own, so keeping them would add an entry for every sign-out for as long as the process runs.
    /// </para>
    /// </remarks>
    public sealed class CacheNotifyVersionStore : ICacheNotifyVersionStore
    {
        private const string SessionKeyPrefix = nameof(SessionInfo) + ":";

        /// <summary>
        /// How long the version of an ended session is kept.
        /// </summary>
        /// <remarks>
        /// WARNING: it must stay well above the sliding expiration of a cached session (20 minutes). Forgetting a version
        /// makes an entry that was never read since look current again, which is harmless only once that entry has lapsed.
        /// </remarks>
        internal static readonly TimeSpan SessionRetention = TimeSpan.FromHours(2);

        private readonly ConcurrentDictionary<string, long> _versions =
            new(StringComparer.OrdinalIgnoreCase);

        private readonly Queue<(string NotifyKey, long ObservedAt)> _sessionKeys = new();
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Initializes a new <see cref="CacheNotifyVersionStore"/>.
        /// </summary>
        public CacheNotifyVersionStore() : this(TimeProvider.System) { }

        /// <summary>
        /// Initializes a new <see cref="CacheNotifyVersionStore"/> with the clock that ages the versions of ended sessions.
        /// </summary>
        /// <param name="timeProvider">The clock.</param>
        internal CacheNotifyVersionStore(TimeProvider timeProvider)
        {
            _timeProvider = timeProvider;
        }

        /// <summary>
        /// Gets the number of keys currently held. Exposed for tests.
        /// </summary>
        internal int Count => _versions.Count;

        /// <inheritdoc/>
        public long GetVersion(string notifyKey)
            => _versions.TryGetValue(notifyKey, out long version) ? version : 0L;

        /// <inheritdoc/>
        public void SetVersion(string notifyKey, long version)
        {
            _versions[notifyKey] = version;
            if (!notifyKey.StartsWith(SessionKeyPrefix, StringComparison.OrdinalIgnoreCase)) { return; }

            lock (_sessionKeys)
            {
                _sessionKeys.Enqueue((notifyKey, _timeProvider.GetTimestamp()));
                while (_sessionKeys.TryPeek(out var oldest)
                    && _timeProvider.GetElapsedTime(oldest.ObservedAt) > SessionRetention)
                {
                    _sessionKeys.Dequeue();
                    _versions.TryRemove(oldest.NotifyKey, out _);
                }
            }
        }
    }
}
