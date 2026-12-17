using Polhem.Definition;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;

namespace Polhem.ObjectCaching.Define
{
    /// <summary>
    /// System settings cache.
    /// </summary>
    public sealed class SystemSettingsCache : ObjectCache<SystemSettings>
    {
        private readonly ISettingsStorage _storage;

        /// <summary>
        /// Initializes a new <see cref="SystemSettingsCache"/> over <c>SystemSettings.xml</c>.
        /// </summary>
        /// <param name="paths">Path options used to resolve the SystemSettings.xml location.</param>
        /// <param name="cachePrefix">Per-owner cache namespace (see <see cref="ObjectCache{T}"/>).</param>
        public SystemSettingsCache(PathOptions paths, string cachePrefix = "")
            : this(new FileSettingsStorage(paths ?? throw new ArgumentNullException(nameof(paths))), cachePrefix)
        {
        }

        /// <summary>
        /// Initializes a new <see cref="SystemSettingsCache"/> over a settings storage.
        /// </summary>
        /// <param name="storage">Where the settings are read from.</param>
        /// <param name="cachePrefix">Per-owner cache namespace (see <see cref="ObjectCache{T}"/>).</param>
        internal SystemSettingsCache(ISettingsStorage storage, string cachePrefix) : base(cachePrefix)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        }

        /// <summary>
        /// Gets the cache item expiration policy.
        /// </summary>
        protected override CacheItemPolicy GetPolicy()
        {
            var policy = new CacheItemPolicy(CacheTimeKind.SlidingTime, 20);
            var changeSource = _storage.GetChangeSource(DefineType.SystemSettings);
            policy.ChangeMonitorFilePaths = changeSource.FilePaths;
            policy.ChangeNotifyKey = changeSource.NotifyKey;
            return policy;
        }

        /// <summary>
        /// Creates an instance of the system settings.
        /// </summary>
        /// <returns>The system settings instance.</returns>
        protected override SystemSettings? CreateInstance() => _storage.GetSystemSettings();
    }
}
