using System.ComponentModel;
using System.Data.Common;
using Polhem.Core.Serialization;
using Polhem.Db.CacheNotify;
using Polhem.Db.Manager;
using Polhem.Db.Storage;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Forms;
using Polhem.Definition.Settings;
using Polhem.Hosting.CommonDatabase;
using Polhem.Hosting.Database;
using Polhem.Hosting.DependencyInjection;
using Polhem.Tests.Shared;

namespace Polhem.Hosting.UnitTests
{
    /// <summary>
    /// Tests for <see cref="DefinitionImporter"/>: on every database with rows of the test's own, and end to end on a
    /// SQLite common database of the test's own.
    /// </summary>
    /// <remarks>
    /// IMPORTANT: on the shared test databases the import leaves out the settings and the defaults and records no
    /// change, so it writes only rows named for the test. A settings row with a touched cache-notify key would expire
    /// the cached settings of every test process that polls those databases (see
    /// <see cref="CommonDatabaseSettingsStorageTests"/>).
    /// </remarks>
    [Collection(CacheNotifyVersionsCollection.Name)]
    public sealed class DefinitionImporterTests : IClassFixture<SharedDbFixture>, IDisposable
    {
        private static readonly DefinitionSourceScope s_ownRowsOnly = new() { IncludeDefaults = false, IncludeSettings = false };

        private readonly SharedDbFixture _fx;
        private readonly string _root = Path.Combine(Path.GetTempPath(), $"polhem-import-{Guid.NewGuid():N}");

        public DefinitionImporterTests(SharedDbFixture fx)
        {
            _fx = fx;
            Directory.CreateDirectory(_root);
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, recursive: true); } catch (IOException) { /* best effort */ }
        }

        private static void WriteDefinition(string path, object definition)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, XmlCodec.Serialize(definition));
        }

        private void RunOwnRows(DatabaseType databaseType)
        {
            var info = _fx.GetRequiredService<IDbConnectionManager>().GetConnectionInfo(TestDbConventions.GetDatabaseId(databaseType));
            var connection = new CommonDatabaseOptions { DatabaseType = databaseType, ConnectionString = info.ConnectionString };
            string suffix = Guid.NewGuid().ToString("N")[..8];
            string progId = "ImportForm" + suffix;
            string tableName = "x_import_" + suffix;
            string definePath = Path.Combine(_root, "Define");
            var formPath = Path.Combine(definePath, "FormSchema", progId + ".FormSchema.xml");
            WriteDefinition(formPath, new FormSchema(progId, "Imported Form"));
            WriteDefinition(Path.Combine(definePath, "TableSchema", DbCategoryIds.Common, tableName + ".TableSchema.xml"),
                new TableSchema { TableName = tableName, DisplayName = "Imported Table" });
            var request = new DefinitionImportRequest { DefinePath = definePath, CommonDatabase = connection };
            var notify = new SilentCacheNotify();

            var first = DefinitionImporter.ImportCore(request, notify, s_ownRowsOnly);
            Assert.NotNull(first.CommonDatabase);
            Assert.NotEqual(DatabaseCreateResult.Created, first.CommonDatabase);
            Assert.Empty(first.CreatedTables);
            Assert.Equal(
                [(DefineType.TableSchema, $"{DbCategoryIds.Common}.{tableName}", DefinitionImportOutcome.Added),
                 (DefineType.FormSchema, progId, DefinitionImportOutcome.Added)],
                first.Entries.Select(e => (e.DefineType, e.DefineKey, e.Outcome)));

            var again = DefinitionImporter.ImportCore(request, notify, s_ownRowsOnly);
            Assert.All(again.Entries, e => Assert.Equal(DefinitionImportOutcome.Unchanged, e.Outcome));

            WriteDefinition(formPath, new FormSchema(progId, "Renamed Form"));
            var dryRun = DefinitionImporter.ImportCore(
                new DefinitionImportRequest { DefinePath = definePath, CommonDatabase = connection, DryRun = true }, notify, s_ownRowsOnly);
            Assert.Null(dryRun.CommonDatabase);
            Assert.Equal(DefinitionImportOutcome.Changed, dryRun.Entries.Single(e => e.DefineKey == progId).Outcome);

            using var connections = new DbConnectionManagerService(new CommonDatabaseConnectionSettings(new DatabaseItem
            {
                Id = DbCategoryIds.Common,
                CategoryId = DbCategoryIds.Common,
                DatabaseType = databaseType,
                ConnectionString = info.ConnectionString,
            }));
            var stored = new DbDefineStorage(connections, notify, DbCategoryIds.Common);
            Assert.Equal("Imported Form", stored.GetFormSchema(progId)!.DisplayName);

            var changed = DefinitionImporter.ImportCore(request, notify, s_ownRowsOnly);
            Assert.Equal(DefinitionImportOutcome.Changed, changed.Entries.Single(e => e.DefineKey == progId).Outcome);
            Assert.Equal("Renamed Form", stored.GetFormSchema(progId)!.DisplayName);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("SQLite import adds, keeps and replaces definitions, and a dry run writes nothing")]
        public void Import_OwnRows_Sqlite() => RunOwnRows(DatabaseType.SQLite);

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("SQL Server import adds, keeps and replaces definitions, and a dry run writes nothing")]
        public void Import_OwnRows_SqlServer() => RunOwnRows(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("PostgreSQL import adds, keeps and replaces definitions, and a dry run writes nothing")]
        public void Import_OwnRows_PostgreSql() => RunOwnRows(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("MySQL import adds, keeps and replaces definitions, and a dry run writes nothing")]
        public void Import_OwnRows_MySql() => RunOwnRows(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("Oracle import adds, keeps and replaces definitions, and a dry run writes nothing")]
        public void Import_OwnRows_Oracle() => RunOwnRows(DatabaseType.Oracle);

        /// <summary>A definition folder with the defaults and one company database, and a common database of its own.</summary>
        private DefinitionImportRequest PrivateDeployment()
        {
            string definePath = Path.Combine(_root, "Define");
            Defaults.MaterializeTo(definePath);
            var settings = new DatabaseSettings();
            settings.Items!.Add(new DatabaseItem
            {
                Id = "company_a",
                CategoryId = DbCategoryIds.Company,
                DatabaseType = DatabaseType.SQLite,
                ConnectionString = $"Data Source={Path.Combine(_root, "company_a.db")}",
            });
            WriteDefinition(Path.Combine(definePath, "DatabaseSettings.xml"), settings);
            return new DefinitionImportRequest
            {
                DefinePath = definePath,
                CommonDatabase = new CommonDatabaseOptions
                {
                    DatabaseType = DatabaseType.SQLite,
                    ConnectionString = $"Data Source={Path.Combine(_root, "common.db")};Pooling=False",
                },
            };
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A first import creates the common database and its tables, and stores the settings and the defaults")]
        public void Import_EmptyServer_CreatesDatabaseAndStoresEverything()
        {
            var request = PrivateDeployment();

            var first = DefinitionImporter.Import(request);

            Assert.Equal(DatabaseCreateResult.Created, first.CommonDatabase);
            Assert.Equal(["st_define", "st_cache_notify"], first.CreatedTables);
            Assert.All(first.Entries, e => Assert.Equal(DefinitionImportOutcome.Added, e.Outcome));
            foreach (var type in new[] { DefineType.SystemSettings, DefineType.DatabaseSettings, DefineType.DbCategorySettings, DefineType.TableSchema })
                Assert.Contains(first.Entries, e => e.DefineType == type);

            var again = DefinitionImporter.Import(request);
            Assert.Equal(DatabaseCreateResult.AlreadyExists, again.CommonDatabase);
            Assert.Empty(again.CreatedTables);
            Assert.Equal(first.Entries.Count, again.Entries.Count);
            Assert.All(again.Entries, e => Assert.Equal(DefinitionImportOutcome.Unchanged, e.Outcome));

            using var storage = new CommonDatabaseSettingsStorage(request.CommonDatabase!, new HostSecurityOptions());
            Assert.NotNull(storage.GetDatabaseSettings().Items!.GetOrDefault("company_a"));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A dry run against a missing SQLite file reports every definition as added and creates no file")]
        public void Import_DryRunOnMissingDatabase_CreatesNothing()
        {
            var deployment = PrivateDeployment();
            var request = new DefinitionImportRequest
            {
                DefinePath = deployment.DefinePath,
                CommonDatabase = deployment.CommonDatabase,
                DryRun = true,
            };

            var report = DefinitionImporter.Import(request);

            Assert.Null(report.CommonDatabase);
            Assert.Equal(["st_define", "st_cache_notify"], report.CreatedTables);
            Assert.All(report.Entries, e => Assert.Equal(DefinitionImportOutcome.Added, e.Outcome));
            Assert.False(File.Exists(Path.Combine(_root, "common.db")));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Import refuses SystemSettings that set a host-only security switch")]
        public void Import_SecuritySwitchInSettings_Throws()
        {
            var request = PrivateDeployment();
            var settings = new SystemSettings();
            settings.CommonConfiguration.IsDebugMode = true;
            WriteDefinition(Path.Combine(request.DefinePath, "SystemSettings.xml"), settings);

            var ex = Assert.Throws<InvalidOperationException>(() => DefinitionImporter.Import(request));
            Assert.Contains("IsDebugMode", ex.Message, StringComparison.Ordinal);
            Assert.False(File.Exists(Path.Combine(_root, "common.db")));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Import refuses DatabaseSettings that hold a common item")]
        public void Import_CommonItemInSettings_Throws()
        {
            var request = PrivateDeployment();
            var settings = new DatabaseSettings();
            settings.Items!.Add(new DatabaseItem { Id = DbCategoryIds.Common, CategoryId = DbCategoryIds.Common, ConnectionString = "Data Source=x.db" });
            WriteDefinition(Path.Combine(request.DefinePath, "DatabaseSettings.xml"), settings);

            var ex = Assert.Throws<InvalidOperationException>(() => DefinitionImporter.Import(request));
            Assert.Contains("'common'", ex.Message, StringComparison.Ordinal);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Import refuses SystemSettings that still name a master key source")]
        public void Import_MasterKeySourceInSettings_Throws()
        {
            var request = PrivateDeployment();
            var path = Path.Combine(request.DefinePath, "SystemSettings.xml");
            var document = System.Xml.Linq.XDocument.Load(path);
            document.Descendants("SecurityKeySettings").Single().Add(new System.Xml.Linq.XElement("MasterKeySource",
                new System.Xml.Linq.XElement("Type", "File"), new System.Xml.Linq.XElement("Value", "master.key")));
            document.Save(path);

            Assert.Throws<InvalidOperationException>(() => DefinitionImporter.Import(request));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Import requires DatabaseSettings.xml in the folder")]
        public void Import_MissingDatabaseSettings_Throws()
        {
            var request = PrivateDeployment();
            File.Delete(Path.Combine(request.DefinePath, "DatabaseSettings.xml"));

            Assert.Throws<FileNotFoundException>(() => DefinitionImporter.Import(request));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Import refuses a definition whose file name differs from its own id, and writes nothing")]
        public void Import_FileNameDiffersFromProgId_Throws()
        {
            var request = PrivateDeployment();
            WriteDefinition(Path.Combine(request.DefinePath, "FormSchema", "Orders.FormSchema.xml"), new FormSchema("Order", "Orders"));

            var ex = Assert.Throws<InvalidOperationException>(() => DefinitionImporter.Import(request));
            Assert.Contains("'Order'", ex.Message, StringComparison.Ordinal);
            Assert.False(File.Exists(Path.Combine(_root, "common.db")));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("When only st_cache_notify is missing, the stored definitions are still compared")]
        public void Import_OnlyCacheNotifyMissing_ComparesStoredRows()
        {
            var request = PrivateDeployment();
            DefinitionImporter.Import(request);
            using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(request.CommonDatabase!.ConnectionString))
            {
                connection.Open();
                using var drop = connection.CreateCommand();
                drop.CommandText = "DROP TABLE st_cache_notify";
                drop.ExecuteNonQuery();
            }

            var report = DefinitionImporter.Import(request);

            Assert.Equal(["st_cache_notify"], report.CreatedTables);
            Assert.All(report.Entries, e => Assert.Equal(DefinitionImportOutcome.Unchanged, e.Outcome));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Stored settings that differ are replaced only when asked to, and otherwise nothing is written")]
        public void Import_ChangedSettings_NeedReplaceSettings()
        {
            var request = PrivateDeployment();
            DefinitionImporter.Import(request);
            var settings = new DatabaseSettings();
            settings.Items!.Add(new DatabaseItem
            {
                Id = "company_b",
                CategoryId = DbCategoryIds.Company,
                DatabaseType = DatabaseType.SQLite,
                ConnectionString = $"Data Source={Path.Combine(_root, "company_b.db")}",
            });
            WriteDefinition(Path.Combine(request.DefinePath, "DatabaseSettings.xml"), settings);
            WriteDefinition(Path.Combine(request.DefinePath, "FormSchema", "NewForm.FormSchema.xml"), new FormSchema("NewForm", "New"));

            var ex = Assert.Throws<InvalidOperationException>(() => DefinitionImporter.Import(request));
            Assert.Contains("DatabaseSettings", ex.Message, StringComparison.Ordinal);
            var dryRun = DefinitionImporter.Import(new DefinitionImportRequest
            {
                DefinePath = request.DefinePath,
                CommonDatabase = request.CommonDatabase,
                DryRun = true,
            });
            Assert.Equal(DefinitionImportOutcome.Added, dryRun.Entries.Single(e => e.DefineKey == "NewForm").Outcome);

            var replaced = DefinitionImporter.Import(new DefinitionImportRequest
            {
                DefinePath = request.DefinePath,
                CommonDatabase = request.CommonDatabase,
                ReplaceSettings = true,
            });
            Assert.Equal(DefinitionImportOutcome.Changed, replaced.Entries.Single(e => e.DefineType == DefineType.DatabaseSettings).Outcome);
            using var storage = new CommonDatabaseSettingsStorage(request.CommonDatabase!, new HostSecurityOptions());
            Assert.NotNull(storage.GetDatabaseSettings().Items!.GetOrDefault("company_b"));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("The report names the database servers and items whose password is not encrypted")]
        public void Import_PlaintextPasswords_AreReported()
        {
            var request = PrivateDeployment();
            var settings = new DatabaseSettings();
            settings.Servers!.Add(new DatabaseServer { Id = "server_a", Password = "secret" });
            settings.Items!.Add(new DatabaseItem
            {
                Id = "inline",
                CategoryId = DbCategoryIds.Company,
                ConnectionString = "Server=db;Database=a;User Id=sa;Password=secret",
            });
            settings.Items.Add(new DatabaseItem
            {
                Id = "encrypted",
                CategoryId = DbCategoryIds.Company,
                ConnectionString = "Server=db;Database=b;User Id={@UserId};Password={@Password}",
                Password = "enc:AAAA",
            });
            WriteDefinition(Path.Combine(request.DefinePath, "DatabaseSettings.xml"), settings);

            var report = DefinitionImporter.Import(new DefinitionImportRequest
            {
                DefinePath = request.DefinePath,
                CommonDatabase = request.CommonDatabase,
                DryRun = true,
            });

            Assert.Equal(["DatabaseServer 'server_a'", "DatabaseItem 'inline'"], report.UnencryptedPasswords);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("The framework's defaults can be left out or filtered, as a host chooses them")]
        public void Import_DefaultsOptions_ChooseTheDefaults()
        {
            string definePath = Path.Combine(_root, "Own");
            Directory.CreateDirectory(definePath);
            File.Copy(Path.Combine(PrivateDeployment().DefinePath, "SystemSettings.xml"), Path.Combine(definePath, "SystemSettings.xml"));
            File.Copy(Path.Combine(_root, "Define", "DatabaseSettings.xml"), Path.Combine(definePath, "DatabaseSettings.xml"));
            var connection = new CommonDatabaseOptions
            {
                DatabaseType = DatabaseType.SQLite,
                ConnectionString = $"Data Source={Path.Combine(_root, "common.db")};Pooling=False",
            };

            var none = DefinitionImporter.Import(new DefinitionImportRequest
            {
                DefinePath = definePath, CommonDatabase = connection, DryRun = true, IncludeDefaults = false,
            });
            Assert.Equal([DefineType.SystemSettings, DefineType.DatabaseSettings], none.Entries.Select(e => e.DefineType));

            var filtered = DefinitionImporter.Import(new DefinitionImportRequest
            {
                DefinePath = definePath,
                CommonDatabase = connection,
                DryRun = true,
                DefaultsOptions = new MaterializeOptions { Filter = path => path.StartsWith("TableSchema", StringComparison.Ordinal) },
            });
            Assert.Contains(filtered.Entries, e => e.DefineType == DefineType.TableSchema);
            Assert.All(filtered.Entries, e => Assert.Contains(e.DefineType,
                new[] { DefineType.TableSchema, DefineType.SystemSettings, DefineType.DatabaseSettings }));
        }

        [Fact]
        [DisplayName("Import requires a common database")]
        public void Import_NoCommonDatabase_Throws()
        {
            Assert.Throws<ArgumentException>(() => DefinitionImporter.Import(new DefinitionImportRequest { DefinePath = _root }));
        }

        private sealed class SilentCacheNotify : ICacheNotifyService
        {
            public void Touch(string cacheKey, DbTransaction transaction, DatabaseType databaseType) { }

            public Task TouchAsync(string cacheKey, DbTransaction transaction, DatabaseType databaseType,
                CancellationToken cancellationToken = default) => Task.CompletedTask;
        }
    }
}
