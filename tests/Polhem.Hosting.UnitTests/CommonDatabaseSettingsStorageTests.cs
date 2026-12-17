using System.ComponentModel;
using System.Data.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Polhem.Db;
using Polhem.Db.CacheNotify;
using Polhem.Db.Manager;
using Polhem.Db.Storage;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.Hosting.CacheNotify;
using Polhem.Hosting.CommonDatabase;
using Polhem.Hosting.Database;
using Polhem.Hosting.DependencyInjection;
using Polhem.ObjectCaching;
using Polhem.Tests.Shared;

namespace Polhem.Hosting.UnitTests
{
    /// <summary>
    /// Tests for a host that reads its settings from <c>st_define</c> in its common database, run against a SQLite
    /// common database of its own in a temporary directory.
    /// </summary>
    /// <remarks>
    /// IMPORTANT: these tests must not write the settings rows of the shared test databases. Saving a row touches its
    /// cache-notify key (<c>DatabaseSettings:*</c>), and once any poller of the process reads that record, every cached
    /// <c>DatabaseSettings</c> expires, including the fixture's, which then reloads <c>DatabaseSettings.xml</c> without
    /// the test databases and fails every database test that runs after it. A database of this class's own is one no
    /// other poller reads. The collection keeps the cache-notify test apart from the other classes that publish
    /// versions; the fixture registers the database providers.
    /// </remarks>
    [Collection(CacheNotifyVersionsCollection.Name)]
    public sealed class CommonDatabaseSettingsStorageTests : IClassFixture<SharedDbFixture>, IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), $"polhem-common-db-{Guid.NewGuid():N}");
        private readonly DatabaseItem _commonItem;
        private readonly DbConnectionManagerService _connectionManager;
        private readonly List<IDisposable> _disposables = [];

        public CommonDatabaseSettingsStorageTests(SharedDbFixture _)
        {
            var definePath = Path.Combine(_root, "Define");
            Defaults.MaterializeTo(definePath);
            _commonItem = new DatabaseItem
            {
                Id = DbCategoryIds.Common,
                CategoryId = DbCategoryIds.Common,
                DatabaseType = DatabaseType.SQLite,
                ConnectionString = $"Data Source={Path.Combine(_root, "common.db")};Pooling=False",
            };
            _connectionManager = new DbConnectionManagerService(new CommonDatabaseConnectionSettings(_commonItem));
        }

        public void Dispose()
        {
            foreach (var disposable in _disposables) disposable.Dispose();
            _connectionManager.Dispose();
            try { Directory.Delete(_root, recursive: true); } catch (IOException) { /* best effort */ }
        }

        /// <summary>Creates the common database with the tables these tests use.</summary>
        private void CreateCommonDatabase()
        {
            var paths = new PathOptions { DefinePath = Path.Combine(_root, "Define") };
            var storage = new FileDefineStorage(paths);
            var access = new CacheDefineAccess(storage, paths,
                new CacheContainerService(storage, paths, $"common-db-{Guid.NewGuid():N}"), []);
            var settings = new DatabaseSettings();
            settings.Items!.Add(_commonItem.Clone());
            access.SaveDatabaseSettings(settings);
            using var connectionManager = new DbConnectionManagerService(new DefineAccessDatabaseSettingsProvider(access));
            var initializer = new DatabaseInitializer(access, connectionManager,
                () => TestRepositoryFactory.Create(access, connectionManager));
            Assert.All(initializer.CreateDatabases(), entry => Assert.Equal(DatabaseCreateResult.Created, entry.Result));
            Assert.True(initializer.UpgradeTables(new TableUpgradeRequest { TableNames = ["st_define", "st_cache_notify"] }).Succeeded);
        }

        /// <summary>Writes rows without touching their cache-notify keys, as an import would before any host runs.</summary>
        private DbDefineStorage RawStorage() => new(_connectionManager, new SilentCacheNotify(), DbCategoryIds.Common);

        private CommonDatabaseOptions Connection() => new()
        {
            DatabaseType = DatabaseType.SQLite,
            ConnectionString = _commonItem.ConnectionString,
        };

        private CommonDatabaseSettingsStorage NewStorage(HostSecurityOptions? security = null)
        {
            var storage = new CommonDatabaseSettingsStorage(Connection(), security ?? new HostSecurityOptions());
            _disposables.Add(storage);
            return storage;
        }

        /// <summary>Creates the database and stores the default settings with one company database.</summary>
        private DbDefineStorage PrepareStoredSettings(SystemSettings? system = null)
        {
            CreateCommonDatabase();
            var raw = RawStorage();
            raw.SaveSystemSettings(system ?? new SystemSettings());
            raw.SaveDatabaseSettings(CompanySettings());
            return raw;
        }

        private static DatabaseSettings CompanySettings()
        {
            var settings = new DatabaseSettings();
            settings.Items!.Add(new DatabaseItem
            {
                Id = "company_a",
                CategoryId = DbCategoryIds.Company,
                DatabaseType = DatabaseType.SQLite,
                ConnectionString = "Data Source=company_a.db",
            });
            return settings;
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("The stored settings are read with the host's security switches and the host's common item")]
        public void Get_StoredSettings_OverlaysHostValues()
        {
            var stored = new SystemSettings();
            stored.CommonConfiguration.DefaultLanguage = "en-US";
            PrepareStoredSettings(stored);

            var storage = NewStorage(new HostSecurityOptions { IsDebugMode = true, AllowedTypeNamespaces = "Contoso.Models" });

            var system = storage.GetSystemSettings();
            Assert.Equal("en-US", system.CommonConfiguration.DefaultLanguage);
            Assert.True(system.CommonConfiguration.IsDebugMode);
            Assert.Equal("Contoso.Models", system.CommonConfiguration.AllowedTypeNamespaces);

            var database = storage.GetDatabaseSettings();
            Assert.NotNull(database.Items!.GetOrDefault("company_a"));
            var common = database.Items!.GetOrDefault(DbCategoryIds.Common);
            Assert.NotNull(common);
            Assert.Equal(DatabaseType.SQLite, common.DatabaseType);
            Assert.Equal(_commonItem.ConnectionString, common.ConnectionString);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Stored SystemSettings that turn debug mode on are refused")]
        public void GetSystemSettings_StoredDebugMode_Throws()
        {
            var stored = new SystemSettings();
            stored.CommonConfiguration.IsDebugMode = true;
            PrepareStoredSettings(stored);

            var ex = Assert.Throws<InvalidOperationException>(() => NewStorage().GetSystemSettings());
            Assert.Contains("IsDebugMode", ex.Message, StringComparison.Ordinal);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Stored SystemSettings that widen the type allowlist are refused")]
        public void GetSystemSettings_StoredAllowedTypeNamespaces_Throws()
        {
            var stored = new SystemSettings();
            stored.CommonConfiguration.AllowedTypeNamespaces = "Contoso.Models";
            PrepareStoredSettings(stored);

            var ex = Assert.Throws<InvalidOperationException>(() => NewStorage().GetSystemSettings());
            Assert.Contains("AllowedTypeNamespaces", ex.Message, StringComparison.Ordinal);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Stored SystemSettings that still name a master key source are refused")]
        public void GetSystemSettings_StoredMasterKeySource_Throws()
        {
            PrepareStoredSettings();
            // The row is rewritten with the element the serializer would otherwise leave out.
            new DbAccess(DbCategoryIds.Common, _connectionManager).ExecuteNonQuery(
                "UPDATE st_define SET content = {0} WHERE define_type = {1}",
                "<SystemSettings><BackendConfiguration><SecurityKeySettings><MasterKeySource Type=\"File\" />" +
                "</SecurityKeySettings></BackendConfiguration></SystemSettings>",
                nameof(SystemSettings));

            var ex = Assert.Throws<InvalidOperationException>(() => NewStorage().GetSystemSettings());
            Assert.Contains("MasterKeySource", ex.Message, StringComparison.Ordinal);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Stored DatabaseSettings that hold a common item are refused")]
        public void GetDatabaseSettings_StoredCommonItem_Throws()
        {
            var raw = PrepareStoredSettings();
            var stored = CompanySettings();
            stored.Items!.Add(new DatabaseItem { Id = DbCategoryIds.Common, ConnectionString = "Data Source=other.db" });
            raw.SaveDatabaseSettings(stored);

            var ex = Assert.Throws<InvalidOperationException>(() => NewStorage().GetDatabaseSettings());
            Assert.Contains("'common'", ex.Message, StringComparison.Ordinal);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A missing settings row stops the read and names the settings")]
        public void GetSettings_MissingRows_ThrowDefinitionNotFound()
        {
            CreateCommonDatabase();
            var storage = NewStorage();

            Assert.Equal(DefineType.SystemSettings,
                Assert.Throws<DefinitionNotFoundException>(storage.GetSystemSettings).DefineType);
            Assert.Equal(DefineType.DatabaseSettings,
                Assert.Throws<DefinitionNotFoundException>(storage.GetDatabaseSettings).DefineType);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Saving leaves out the host's security switches and the common item, and leaves the caller's settings as they were")]
        public void Save_StripsHostValues()
        {
            var raw = PrepareStoredSettings();
            var storage = NewStorage(new HostSecurityOptions { IsDebugMode = true, AllowedTypeNamespaces = "Contoso.Models" });

            var system = storage.GetSystemSettings();
            system.CommonConfiguration.DefaultLanguage = "ja-JP";
            storage.SaveSystemSettings(system);
            var database = storage.GetDatabaseSettings();
            storage.SaveDatabaseSettings(database);

            var storedSystem = raw.GetSystemSettings();
            Assert.Equal("ja-JP", storedSystem.CommonConfiguration.DefaultLanguage);
            Assert.False(storedSystem.CommonConfiguration.IsDebugMode);
            Assert.Equal(string.Empty, storedSystem.CommonConfiguration.AllowedTypeNamespaces);
            Assert.True(system.CommonConfiguration.IsDebugMode);
            Assert.Null(raw.GetDatabaseSettings().Items!.GetOrDefault(DbCategoryIds.Common));
            Assert.NotNull(database.Items!.GetOrDefault(DbCategoryIds.Common));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A SystemSettings change saved by another host reaches this host's cache through cache-notify")]
        public void SaveSystemSettings_OtherHost_ReloadsThroughCacheNotify()
        {
            var raw = PrepareStoredSettings();

            // Host A caches the settings it reads from the common database and polls that database's notify table.
            var settingsA = NewStorage();
            var containerA = new CacheContainerService(raw, settingsA, "hostA_" + Guid.NewGuid().ToString("N"), null);
            var session = new CacheNotifyPollSession(
                DbCategoryIds.Common, new CacheNotifyReader(new DbAccessFactory(_connectionManager)), marginSeconds: 5);
            Assert.NotEqual("en-US", containerA.SystemSettings.Get()!.CommonConfiguration.DefaultLanguage);
            session.Poll();

            // Host B saves a change through its own storage.
            var settingsB = NewStorage();
            var changed = settingsB.GetSystemSettings();
            changed.CommonConfiguration.DefaultLanguage = "en-US";
            settingsB.SaveSystemSettings(changed);

            session.Poll();
            Assert.Equal("en-US", containerA.SystemSettings.Get()!.CommonConfiguration.DefaultLanguage);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("AddPolhemBackend with a common database reads the stored settings and keeps every definition in the database")]
        public void AddPolhemBackend_CommonDatabase_UsesStoredSettings()
        {
            PrepareStoredSettings();
            var definePath = Path.Combine(_root, "Host");
            Directory.CreateDirectory(definePath);
            var builder = CreateBuilder();
            builder.Configuration["Polhem:CommonDatabase:DatabaseType"] = "SQLite";
            builder.Configuration["Polhem:CommonDatabase:ConnectionString"] = _commonItem.ConnectionString;

            builder.AddPolhemBackend(o => o.DefinePath = definePath);
            using var provider = builder.Services.BuildServiceProvider();

            // NOTE: nothing here reads the settings through `IDefineAccess`. This host has no cache prefix, so its
            // settings caches share their slots with the test fixture's, and a read would replace the fixture's
            // test databases with this host's settings for every test that runs after it.
            Assert.IsType<DbDefineStorage>(provider.GetRequiredService<IDefineStorage>());
            Assert.IsType<CacheDefineAccess>(provider.GetRequiredService<IDefineAccess>());
            var settingsStorage = Assert.IsType<CommonDatabaseSettingsStorage>(provider.GetRequiredService<ISettingsStorage>());
            var database = settingsStorage.GetDatabaseSettings();
            Assert.NotNull(database.Items!.GetOrDefault("company_a"));
            Assert.NotNull(database.Items!.GetOrDefault(DbCategoryIds.Common));
            // No default definitions were written to the folder: they live in the database.
            Assert.False(File.Exists(Path.Combine(definePath, "SystemSettings.xml")));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("AddPolhemBackend with a common database refuses a definition storage other than DbDefineStorage")]
        public void AddPolhemBackend_CommonDatabaseWithFileStorage_Throws()
        {
            var stored = new SystemSettings();
            stored.BackendConfiguration.Components.DefineStorage = "Polhem.Definition.Storage.FileDefineStorage, Polhem.Definition";
            PrepareStoredSettings(stored);
            var definePath = Path.Combine(_root, "Host");
            Directory.CreateDirectory(definePath);
            var builder = CreateBuilder();

            var ex = Assert.Throws<InvalidOperationException>(() => builder.AddPolhemBackend(o =>
            {
                o.DefinePath = definePath;
                o.CommonDatabase = Connection();
            }));
            Assert.Contains("DbDefineStorage", ex.Message, StringComparison.Ordinal);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("AddPolhemBackend with a common database refuses a definition access other than CacheDefineAccess, which would save the settings elsewhere")]
        public void AddPolhemBackend_CommonDatabaseWithOtherDefineAccess_Throws()
        {
            var stored = new SystemSettings();
            stored.BackendConfiguration.Components.DefineAccess = typeof(FormSchemaOverlayDefineAccess).AssemblyQualifiedName!;
            PrepareStoredSettings(stored);
            var definePath = Path.Combine(_root, "Host");
            Directory.CreateDirectory(definePath);
            var builder = CreateBuilder();

            var ex = Assert.Throws<InvalidOperationException>(() => builder.AddPolhemBackend(o =>
            {
                o.DefinePath = definePath;
                o.CommonDatabase = Connection();
            }));
            Assert.Contains("CacheDefineAccess", ex.Message, StringComparison.Ordinal);
        }

        // A builder whose master key lives in a file the framework creates in the definition folder, so the tests never
        // set the POLHEM_MASTER_KEY environment variable of the process.
        private static HostApplicationBuilder CreateBuilder()
        {
            var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
            builder.Configuration["Polhem:MasterKeySource:Type"] = "File";
            builder.Configuration["Polhem:MasterKeySource:Value"] = "Master.key";
            builder.Configuration["Polhem:MasterKeySource:AutoCreate"] = "true";
            return builder;
        }

        /// <summary>Writes nothing to the notify table.</summary>
        private sealed class SilentCacheNotify : ICacheNotifyService
        {
            public void Touch(string cacheKey, DbTransaction transaction, DatabaseType databaseType) { }

            public Task TouchAsync(string cacheKey, DbTransaction transaction, DatabaseType databaseType,
                CancellationToken cancellationToken = default) => Task.CompletedTask;
        }
    }
}
