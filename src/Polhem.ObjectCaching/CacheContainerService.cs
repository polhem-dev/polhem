using Polhem.Definition;
using Polhem.Definition.Storage;
using Polhem.ObjectCaching.Database;
using Polhem.ObjectCaching.Define;

namespace Polhem.ObjectCaching
{
    /// <summary>
    /// Default <see cref="ICacheContainer"/> implementation: holds singleton instances of
    /// the framework caches. Constructed once per host (registered as a Singleton in
    /// <c>AddPolhemFramework</c>).
    /// </summary>
    /// <remarks>
    /// All caches receive the supplied <see cref="PathOptions"/> for change-monitor file
    /// paths; the storage-backed caches additionally receive the supplied
    /// <see cref="IDefineStorage"/>.
    /// </remarks>
    public sealed class CacheContainerService : ICacheContainer
    {
        /// <summary>
        /// Initializes a new <see cref="CacheContainerService"/> bound to the supplied storage.
        /// Uses an empty <see cref="CachePrefix"/>, so every container built this way shares the
        /// process-wide <see cref="CacheInfo.Provider"/> key namespace.
        /// </summary>
        /// <param name="storage">The define storage shared by storage-backed caches.</param>
        /// <param name="paths">Path options used by file-backed caches.</param>
        public CacheContainerService(IDefineStorage storage, PathOptions paths) : this(storage, paths, string.Empty) { }

        /// <summary>
        /// Initializes a new <see cref="CacheContainerService"/> with an explicit cache key
        /// prefix. Test fixtures use a unique prefix to achieve per-instance data isolation
        /// over the shared <see cref="CacheInfo.Provider"/>.
        /// </summary>
        /// <param name="storage">The define storage shared by storage-backed caches.</param>
        /// <param name="paths">Path options used by file-backed caches.</param>
        /// <param name="cachePrefix">Per-owner cache namespace; <see cref="string.Empty"/> means "share the unprefixed namespace".</param>
        public CacheContainerService(IDefineStorage storage, PathOptions paths, string cachePrefix)
            : this(storage, paths, cachePrefix, dataSource: null) { }

        /// <summary>
        /// Initializes a new <see cref="CacheContainerService"/> whose database-backed caches read
        /// through to the supplied data source on a miss.
        /// </summary>
        /// <param name="storage">The define storage shared by storage-backed caches.</param>
        /// <param name="paths">Path options used by file-backed caches.</param>
        /// <param name="cachePrefix">Per-owner cache namespace; <see cref="string.Empty"/> means "share the unprefixed namespace".</param>
        /// <param name="dataSource">
        /// Lazy accessor for the cache data source; <c>null</c> leaves the database-backed caches
        /// without read-through, populated only through their <c>Set</c> methods.
        /// </param>
        /// <remarks>
        /// WARNING: <paramref name="dataSource"/> must stay a factory. Resolving the provider here
        /// closes the dependency cycle <see cref="ICacheContainer"/> to <see cref="ICacheDataSourceProvider"/> to
        /// the repository factory to <see cref="IDefineAccess"/> and back to <see cref="ICacheContainer"/>, which
        /// deadlocks service resolution in <c>AddPolhemFramework</c>. Deferring the call to the first
        /// cache miss breaks the cycle, because this container is fully constructed by then.
        /// </remarks>
        public CacheContainerService(IDefineStorage storage, PathOptions paths, string cachePrefix,
            Func<ICacheDataSourceProvider>? dataSource)
            : this(storage, new FileSettingsStorage(paths ?? throw new ArgumentNullException(nameof(paths))),
                cachePrefix, dataSource)
        {
        }

        /// <summary>
        /// Initializes a new <see cref="CacheContainerService"/> whose system and database settings caches read from
        /// <paramref name="settingsStorage"/>.
        /// </summary>
        /// <param name="storage">The define storage shared by storage-backed caches.</param>
        /// <param name="settingsStorage">Where <see cref="Polhem.Definition.Settings.SystemSettings"/> and <see cref="Polhem.Definition.Settings.DatabaseSettings"/> are read from.</param>
        /// <param name="cachePrefix">Per-owner cache namespace; <see cref="string.Empty"/> means "share the unprefixed namespace".</param>
        /// <param name="dataSource">
        /// Lazy accessor for the cache data source; <c>null</c> leaves the database-backed caches
        /// without read-through, populated only through their <c>Set</c> methods.
        /// </param>
        /// <remarks>
        /// WARNING: <paramref name="dataSource"/> must stay a factory, for the reason the overload taking
        /// <see cref="PathOptions"/> gives.
        /// </remarks>
        public CacheContainerService(IDefineStorage storage, ISettingsStorage settingsStorage, string cachePrefix,
            Func<ICacheDataSourceProvider>? dataSource)
        {
            ArgumentNullException.ThrowIfNull(storage);
            ArgumentNullException.ThrowIfNull(settingsStorage);
            CachePrefix = cachePrefix ?? string.Empty;

            SystemSettings = new SystemSettingsCache(settingsStorage, CachePrefix);
            DatabaseSettings = new DatabaseSettingsCache(settingsStorage, CachePrefix);
            ProgramSettings = new ProgramSettingsCache(storage, CachePrefix);
            MenuSettings = new MenuSettingsCache(storage, CachePrefix);
            PluginSettings = new PluginSettingsCache(storage, CachePrefix);
            PermissionModels = new PermissionModelsCache(storage, CachePrefix);
            DbCategorySettings = new DbCategorySettingsCache(storage, CachePrefix);
            CurrencySettings = new CurrencySettingsCache(storage, CachePrefix);
            UnitSettings = new UnitSettingsCache(storage, CachePrefix);
            TableSchema = new TableSchemaCache(storage, CachePrefix);
            FormSchema = new FormSchemaCache(storage, CachePrefix);
            FormLayout = new FormLayoutCache(storage, CachePrefix);
            LanguageResource = new LanguageResourceCache(storage, CachePrefix);
            SessionInfo = new SessionInfoCache(dataSource, CachePrefix);
            CompanyInfo = new CompanyInfoCache(dataSource, CachePrefix);
            CompanyRolePermissions = new CompanyRolePermissionsCache(dataSource, CachePrefix);
            DepartmentTree = new DepartmentTreeCache(dataSource, CachePrefix);
            CompanyAuditRules = new CompanyAuditRulesCache(dataSource, CachePrefix);
            ApiKey = new ApiKeyCache(dataSource, CachePrefix);
            ApiKeyGate = new ApiKeyGateCache(dataSource, CachePrefix);
            OperatorInfo = new OperatorInfoCache(dataSource, CachePrefix);
            IdentityProvider = new IdentityProviderCache(dataSource, CachePrefix);
        }

        /// <summary>
        /// The namespace prefix used by every cache instance this container owns.
        /// Empty for the shared unprefixed namespace; non-empty when explicit isolation
        /// is required (e.g. per-fixture test containers).
        /// </summary>
        public string CachePrefix { get; }

        /// <inheritdoc/>
        public SystemSettingsCache SystemSettings { get; }

        /// <inheritdoc/>
        public DatabaseSettingsCache DatabaseSettings { get; }

        /// <inheritdoc/>
        public ProgramSettingsCache ProgramSettings { get; }

        /// <inheritdoc/>
        public MenuSettingsCache MenuSettings { get; }

        /// <inheritdoc/>
        public PluginSettingsCache PluginSettings { get; }

        /// <inheritdoc/>
        public PermissionModelsCache PermissionModels { get; }

        /// <inheritdoc/>
        public DbCategorySettingsCache DbCategorySettings { get; }

        /// <inheritdoc/>
        public CurrencySettingsCache CurrencySettings { get; }

        /// <inheritdoc/>
        public UnitSettingsCache UnitSettings { get; }

        /// <inheritdoc/>
        public TableSchemaCache TableSchema { get; }

        /// <inheritdoc/>
        public FormSchemaCache FormSchema { get; }

        /// <inheritdoc/>
        public FormLayoutCache FormLayout { get; }

        /// <inheritdoc/>
        public LanguageResourceCache LanguageResource { get; }

        /// <inheritdoc/>
        public SessionInfoCache SessionInfo { get; }

        /// <inheritdoc/>
        public CompanyInfoCache CompanyInfo { get; }

        /// <inheritdoc/>
        public CompanyRolePermissionsCache CompanyRolePermissions { get; }

        /// <inheritdoc/>
        public DepartmentTreeCache DepartmentTree { get; }

        /// <inheritdoc/>
        public CompanyAuditRulesCache CompanyAuditRules { get; }

        /// <inheritdoc/>
        public ApiKeyCache ApiKey { get; }

        /// <inheritdoc/>
        public ApiKeyGateCache ApiKeyGate { get; }

        /// <inheritdoc/>
        public OperatorInfoCache OperatorInfo { get; }

        /// <inheritdoc/>
        public IdentityProviderCache IdentityProvider { get; }

    }
}
