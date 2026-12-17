using Microsoft.Extensions.Logging;
using Polhem.Core.Serialization;
using Polhem.Db.CacheNotify;
using Polhem.Db.Manager;
using Polhem.Db.Storage;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.Hosting.DependencyInjection;

namespace Polhem.Hosting.CommonDatabase
{
    /// <summary>
    /// The <see cref="ISettingsStorage"/> of a host that reads its settings from <c>st_define</c> in its common
    /// database: it refuses stored values only the host may set, applies the host's security switches, and adds the
    /// <c>common</c> database item from the host's configuration.
    /// </summary>
    /// <remarks>
    /// One instance serves the read before the services are registered and every later read and save, through a
    /// connection manager of its own that knows only the common database.
    /// </remarks>
    internal sealed class CommonDatabaseSettingsStorage : ISettingsStorage, IDisposable
    {
        private readonly DatabaseItem _commonItem;
        private readonly HostSecurityOptions _security;
        private readonly DbConnectionManagerService _connectionManager;
        private readonly DbDefineStorage _storage;
        private readonly Lock _reportLock = new();
        private string? _registeredSnapshot;
        private string? _reportedSnapshot;
        private ILogger? _logger;

        /// <exception cref="InvalidOperationException">The provider or the dialect of the database type is not registered.</exception>
        public CommonDatabaseSettingsStorage(CommonDatabaseOptions database, HostSecurityOptions security)
        {
            ArgumentNullException.ThrowIfNull(database);
            ArgumentNullException.ThrowIfNull(security);
            if (string.IsNullOrWhiteSpace(database.ConnectionString))
                throw new InvalidOperationException("The common database connection string is empty.");
            if (!DbProviderRegistry.IsRegistered(database.DatabaseType) || !DbDialectRegistry.IsRegistered(database.DatabaseType))
            {
                throw new InvalidOperationException(
                    $"The settings are read from the common database ({database.DatabaseType}) before the services are " +
                    "registered, so its provider and dialect must be registered first: call DbProviderRegistry.Register " +
                    "and DbDialectRegistry.Register before AddPolhemBackend.");
            }

            _commonItem = new DatabaseItem
            {
                Id = DbCategoryIds.Common,
                CategoryId = DbCategoryIds.Common,
                DatabaseType = database.DatabaseType,
                ConnectionString = database.ConnectionString,
            };
            _security = security;
            _connectionManager = new DbConnectionManagerService(new CommonDatabaseConnectionSettings(_commonItem));
            _storage = new DbDefineStorage(_connectionManager, new CacheNotifyService(), DbCategoryIds.Common);
        }

        /// <summary>
        /// Gives the storage the logger for the restart warning, once the services exist.
        /// </summary>
        public void AttachLogger(ILogger logger) => _logger ??= logger;

        /// <inheritdoc/>
        /// <exception cref="InvalidOperationException">The stored settings set a value only the host may set.</exception>
        public SystemSettings GetSystemSettings()
        {
            var settings = _storage.GetSystemSettings();
            RejectHostOnlyValues(settings);
            ReportRegistrationChange(settings);
            settings.CommonConfiguration.IsDebugMode = _security.IsDebugMode;
            settings.CommonConfiguration.AllowedTypeNamespaces = _security.AllowedTypeNamespaces;
            return settings;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// The host's security switches are not stored: the copy written carries their defaults, since the settings
        /// a caller saves are usually the ones it read, with the switches applied.
        /// </remarks>
        public void SaveSystemSettings(SystemSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            var copy = XmlCodec.Deserialize<SystemSettings>(XmlCodec.Serialize(settings))!;
            copy.CommonConfiguration.IsDebugMode = false;
            copy.CommonConfiguration.AllowedTypeNamespaces = string.Empty;
            _storage.SaveSystemSettings(copy);
        }

        /// <inheritdoc/>
        /// <exception cref="InvalidOperationException">The stored settings hold a <c>common</c> item.</exception>
        public DatabaseSettings GetDatabaseSettings()
        {
            var settings = _storage.GetDatabaseSettings();
            RejectCommonItem(settings, "stored DatabaseSettings");
            settings.Items!.Add(_commonItem.Clone());
            return settings;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// The <c>common</c> item is not stored: it comes from the host's configuration.
        /// </remarks>
        public void SaveDatabaseSettings(DatabaseSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            var copy = settings.Clone();
            if (copy.Items!.GetOrDefault(DbCategoryIds.Common) is { } common) copy.Items.Remove(common);
            _storage.SaveDatabaseSettings(copy);
        }

        /// <inheritdoc/>
        public DefineChangeSource GetChangeSource(DefineType defineType)
            => ((ISettingsStorage)_storage).GetChangeSource(defineType);

        public void Dispose() => _connectionManager.Dispose();

        /// <summary>
        /// Refuses system settings that set a value a host reading the common database takes only from its own
        /// configuration.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="source">What the settings are, for the message: the stored row, or a file to import.</param>
        /// <exception cref="InvalidOperationException">The settings set <c>IsDebugMode</c> or <c>AllowedTypeNamespaces</c>.</exception>
        internal static void RejectHostOnlyValues(SystemSettings settings, string source = "stored SystemSettings")
        {
            var common = settings.CommonConfiguration;
            if (common.IsDebugMode || !string.IsNullOrWhiteSpace(common.AllowedTypeNamespaces))
            {
                throw new InvalidOperationException(
                    $"The {source} set IsDebugMode or AllowedTypeNamespaces, which a host reading its " +
                    "settings from the common database takes only from its own configuration (the Polhem:Security " +
                    "section). Remove them from the settings.");
            }
        }

        /// <summary>
        /// Refuses database settings that hold a <c>common</c> item, which a host reading the common database adds
        /// from its own configuration.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="source">What the settings are, for the message: the stored row, or a file to import.</param>
        /// <exception cref="InvalidOperationException">The settings hold a <c>common</c> item.</exception>
        internal static void RejectCommonItem(DatabaseSettings settings, string source)
        {
            if (settings.Items?.GetOrDefault(DbCategoryIds.Common) is not null)
            {
                throw new InvalidOperationException(
                    $"The {source} hold a '{DbCategoryIds.Common}' item. The host connects to the common " +
                    "database through its Polhem:CommonDatabase configuration and adds that item itself; remove it from " +
                    "the settings.");
            }
        }

        /// <summary>
        /// Logs a warning when a value read only while the services are registered differs from the value the host
        /// started with; it takes effect after a restart.
        /// </summary>
        private void ReportRegistrationChange(SystemSettings settings)
        {
            string snapshot = RegistrationSnapshot(settings);
            lock (_reportLock)
            {
                ReportRegistrationChange(snapshot);
            }
        }

        private void ReportRegistrationChange(string snapshot)
        {
            if (_registeredSnapshot is null)
            {
                _registeredSnapshot = snapshot;
                return;
            }
            // Reported once per changed value: the cache also reloads on its sliding expiry.
            if (!string.Equals(snapshot, _registeredSnapshot, StringComparison.Ordinal)
                && !string.Equals(snapshot, _reportedSnapshot, StringComparison.Ordinal))
            {
                _reportedSnapshot = snapshot;
                _logger?.LogWarning(
                    "The stored SystemSettings changed a value the host reads only at startup (BackendConfiguration " +
                    "other than DefaultTimeZone, ApiPayloadOptions, or Version). The running host keeps the value it started " +
                    "with until it restarts.");
            }
        }

        private static string RegistrationSnapshot(SystemSettings settings)
        {
            var backend = XmlCodec.Deserialize<BackendConfiguration>(XmlCodec.Serialize(settings.BackendConfiguration))!;
            backend.DefaultTimeZone = string.Empty;
            return XmlCodec.Serialize(backend) + XmlCodec.Serialize(settings.CommonConfiguration.ApiPayloadOptions)
                + "\n" + settings.CommonConfiguration.Version;
        }
    }
}
