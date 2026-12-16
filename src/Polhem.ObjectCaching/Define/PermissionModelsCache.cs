using Polhem.Definition;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;

namespace Polhem.ObjectCaching.Define
{
    /// <summary>
    /// Permission model registry cache.
    /// </summary>
    public sealed class PermissionModelsCache : ObjectCache<PermissionModels>
    {
        private readonly IDefineStorage _storage;

        /// <summary>
        /// Initializes a new <see cref="PermissionModelsCache"/>.
        /// </summary>
        /// <param name="storage">The define storage backing this cache.</param>
        /// <param name="cachePrefix">Per-owner cache namespace (see <see cref="ObjectCache{T}"/>).</param>
        public PermissionModelsCache(IDefineStorage storage, string cachePrefix = "") : base(cachePrefix)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
        }

        /// <summary>
        /// Gets the cache item expiration policy.
        /// </summary>
        protected override CacheItemPolicy GetPolicy()
        {
            var policy = new CacheItemPolicy(CacheTimeKind.SlidingTime, 20);
            // The storage decides what to watch: file storage returns its backing file, the DB storage
            // returns its cache-notify key.
            var changeSource = _storage.GetChangeSource(DefineType.PermissionModels);
            policy.ChangeMonitorFilePaths = changeSource.FilePaths;
            policy.ChangeNotifyKey = changeSource.NotifyKey;
            return policy;
        }

        /// <summary>
        /// Creates an instance of the permission model registry, rejecting an invalid
        /// registry at load time.
        /// </summary>
        /// <returns>The permission model registry instance.</returns>
        protected override PermissionModels? CreateInstance()
        {
            var models = _storage.GetPermissionModels();
            if (models != null)
            {
                var errors = models.Validate();
                if (errors.Count > 0)
                    throw new InvalidOperationException(
                        $"PermissionModels validation failed: {string.Join("; ", errors)}");
            }
            return models;
        }
    }
}
