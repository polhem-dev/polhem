using Polhem.Definition;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;

namespace Polhem.ObjectCaching.Define
{
    /// <summary>
    /// Database settings cache.
    /// </summary>
    public sealed class DatabaseSettingsCache : ObjectCache<DatabaseSettings>
    {
        private readonly ISettingsStorage _storage;

        /// <summary>
        /// 0 until the settings have been loaded once; 1 afterwards.
        /// </summary>
        private int _loadedOnce;

        /// <summary>
        /// Initializes a new <see cref="DatabaseSettingsCache"/> over <c>DatabaseSettings.xml</c>.
        /// </summary>
        /// <param name="paths">Path options used to resolve the DatabaseSettings.xml location.</param>
        /// <param name="cachePrefix">Per-owner cache namespace (see <see cref="ObjectCache{T}"/>).</param>
        public DatabaseSettingsCache(PathOptions paths, string cachePrefix = "")
            : this(new FileSettingsStorage(paths ?? throw new ArgumentNullException(nameof(paths))), cachePrefix)
        {
        }

        /// <summary>
        /// Initializes a new <see cref="DatabaseSettingsCache"/> over a settings storage.
        /// </summary>
        /// <param name="storage">Where the settings are read from.</param>
        /// <param name="cachePrefix">Per-owner cache namespace (see <see cref="ObjectCache{T}"/>).</param>
        internal DatabaseSettingsCache(ISettingsStorage storage, string cachePrefix) : base(cachePrefix)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        }

        /// <summary>
        /// Gets the cache item expiration policy.
        /// </summary>
        protected override CacheItemPolicy GetPolicy()
        {
            var policy = new CacheItemPolicy(CacheTimeKind.SlidingTime, 20);
            var changeSource = _storage.GetChangeSource(DefineType.DatabaseSettings);
            policy.ChangeMonitorFilePaths = changeSource.FilePaths;
            policy.ChangeNotifyKey = changeSource.NotifyKey;
            return policy;
        }

        /// <summary>
        /// Creates an instance of the database settings.
        /// </summary>
        protected override DatabaseSettings? CreateInstance()
        {
            var settings = _storage.GetDatabaseSettings();

            // WARNING: Only a *re*load is a change. The first load is not, and announcing it as one
            // had a concrete cost: `DbConnectionManagerService` clears its connection cache on this
            // event, and it reaches this method from inside its own `GetOrAdd` value factory
            // (GetConnectionInfo → provider.Get() → here). Every first miss therefore wiped every
            // connection entry that had been built up to that point.
            //
            // The event still fires on a genuine reload, and it has to: `GetPolicy` watches the storage's
            // change source (a file monitor on DatabaseSettings.xml, or the cache-notify key of the stored
            // row), so a change evicts this entry and the next read lands here. That is the *only* path
            // by which a change made elsewhere reaches the connection cache — moving the event to
            // `SaveDatabaseSettings` would silently break it, because a file edited outside the process,
            // or a row saved by another host, never goes through this process's Save.
            if (Interlocked.Exchange(ref _loadedOnce, 1) == 1)
            {
                GlobalEvents.RaiseDatabaseSettingsChanged();
            }

            return settings;
        }
    }
}
