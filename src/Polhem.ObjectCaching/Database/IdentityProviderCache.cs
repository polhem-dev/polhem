using Polhem.Definition;
using Polhem.Definition.Identity;

namespace Polhem.ObjectCaching.Database
{
    /// <summary>
    /// The external identity providers, one entry for each scope (<see cref="IdentityProviderSet.OperatorScope"/>).
    /// </summary>
    /// <remarks>
    /// The writes of the identity provider repository announce under <c>IdentityProviderSet:&lt;scope&gt;</c>, the key this cache
    /// derives. The client secrets stay encrypted in the entry.
    /// </remarks>
    public sealed class IdentityProviderCache : KeyObjectCache<IdentityProviderSet>
    {
        /// <summary>
        /// How long the providers stay cached, in minutes, whatever reads them in between.
        /// </summary>
        /// <remarks>
        /// A backstop for a broken cache-notify chain: a disabled provider is accepted at most this long.
        /// </remarks>
        public static readonly int AbsoluteMinutes = 5;

        private readonly Func<ICacheDataSourceProvider>? _dataSource;

        /// <summary>
        /// Initializes a new <see cref="IdentityProviderCache"/> without a data source.
        /// </summary>
        /// <param name="cachePrefix">Per-owner cache namespace (see <see cref="KeyObjectCache{T}"/>).</param>
        public IdentityProviderCache(string cachePrefix = "") : this(null, cachePrefix) { }

        /// <summary>
        /// Initializes a new <see cref="IdentityProviderCache"/> that loads the providers from <paramref name="dataSource"/>.
        /// </summary>
        /// <param name="dataSource">Lazy accessor for the cache data source; <c>null</c> disables read-through.</param>
        /// <param name="cachePrefix">Per-owner cache namespace (see <see cref="KeyObjectCache{T}"/>).</param>
        /// <remarks>
        /// WARNING: <paramref name="dataSource"/> must stay a factory. See <see cref="CompanyInfoCache"/> for the
        /// construction cycle that resolving it eagerly would close.
        /// </remarks>
        internal IdentityProviderCache(Func<ICacheDataSourceProvider>? dataSource, string cachePrefix)
            : base(cachePrefix)
        {
            _dataSource = dataSource;
        }

        /// <inheritdoc/>
        protected override IdentityProviderSet? CreateInstance(string key)
            => _dataSource?.Invoke().GetIdentityProviders(key);

        /// <summary>
        /// Returns an absolute expiration policy rather than the sliding default, so frequent sign-ins cannot keep a
        /// disabled provider cached.
        /// </summary>
        /// <param name="key">The scope.</param>
        protected override CacheItemPolicy GetPolicy(string key)
            => new CacheItemPolicy(CacheTimeKind.AbsoluteTime, AbsoluteMinutes);
    }
}
