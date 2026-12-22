using Polhem.Definition;
using Polhem.Definition.Identity;

namespace Polhem.ObjectCaching.Database
{
    /// <summary>
    /// The enabled deployment operator accounts, keyed by row id (<c>st_operator.sys_rowid</c>).
    /// </summary>
    /// <remarks>
    /// An operator session is valid only while this cache answers for its account, so a disabled account ends its
    /// sessions on every node as soon as the cache-notify poll reports the change (ADR-071 decision 10). The writes in
    /// the operator repository announce under <c>OperatorInfo:&lt;row id&gt;</c>, the key this cache derives.
    /// </remarks>
    public sealed class OperatorInfoCache : KeyObjectCache<OperatorInfo>
    {
        /// <summary>
        /// How long an account stays cached, in minutes, whatever reads it in between.
        /// </summary>
        /// <remarks>
        /// IMPORTANT: a backstop, not the revocation mechanism. Disabling an account relies on cache-notify; when that
        /// chain is broken, a disabled operator's session lives at most this long. The value is short because operator
        /// sessions are few and each one holds the deployment's privileges.
        /// </remarks>
        public static readonly int AbsoluteMinutes = 5;

        private readonly Func<ICacheDataSourceProvider>? _dataSource;

        /// <summary>
        /// Initializes a new <see cref="OperatorInfoCache"/> without a data source.
        /// </summary>
        /// <param name="cachePrefix">Per-owner cache namespace (see <see cref="KeyObjectCache{T}"/>).</param>
        public OperatorInfoCache(string cachePrefix = "") : this(null, cachePrefix) { }

        /// <summary>
        /// Initializes a new <see cref="OperatorInfoCache"/> that loads accounts from <paramref name="dataSource"/>.
        /// </summary>
        /// <param name="dataSource">Lazy accessor for the cache data source; <c>null</c> disables read-through.</param>
        /// <param name="cachePrefix">Per-owner cache namespace (see <see cref="KeyObjectCache{T}"/>).</param>
        /// <remarks>
        /// WARNING: <paramref name="dataSource"/> must stay a factory. See <see cref="CompanyInfoCache"/> for the
        /// construction cycle that resolving it eagerly would close.
        /// </remarks>
        internal OperatorInfoCache(Func<ICacheDataSourceProvider>? dataSource, string cachePrefix)
            : base(cachePrefix)
        {
            _dataSource = dataSource;
        }

        /// <summary>
        /// Gets the enabled account with the given row id.
        /// </summary>
        /// <param name="rowId">The account's row id.</param>
        /// <returns>The account, or <c>null</c> when no enabled operator has that row id.</returns>
        public OperatorInfo? Get(Guid rowId) => rowId == Guid.Empty ? null : Get(rowId.ToString());

        /// <summary>
        /// Removes the account with the given row id from the cache.
        /// </summary>
        /// <param name="rowId">The account's row id.</param>
        public void Remove(Guid rowId) => Remove(rowId.ToString());

        /// <inheritdoc/>
        protected override OperatorInfo? CreateInstance(string key)
            => Guid.TryParse(key, out var rowId) ? _dataSource?.Invoke().GetOperatorInfo(rowId) : null;

        /// <summary>
        /// Returns an absolute expiration policy rather than the sliding default, so a busy session cannot keep a
        /// revoked account cached.
        /// </summary>
        /// <param name="key">The row id.</param>
        protected override CacheItemPolicy GetPolicy(string key)
            => new CacheItemPolicy(CacheTimeKind.AbsoluteTime, AbsoluteMinutes);
    }
}
