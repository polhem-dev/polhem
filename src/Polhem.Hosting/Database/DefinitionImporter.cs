using Polhem.Core.Serialization;
using Polhem.Db.CacheNotify;
using Polhem.Db.Manager;
using Polhem.Db.Schema;
using Polhem.Db.Storage;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.Hosting.CommonDatabase;
using Polhem.Hosting.DependencyInjection;

namespace Polhem.Hosting.Database
{
    /// <summary>
    /// Writes a definition folder into <c>st_define</c> in the common database, for hosts that read their settings
    /// and definitions from there.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The folder is the source: a stored definition that differs from it is replaced, and the change goes out
    /// through cache-notify so running hosts reload it; a setting a host reads only at startup applies after a
    /// restart, and the host logs a warning naming it. A definition the folder lacks is taken from the framework's
    /// defaults, the ones a host that reads its folder adds at startup. A stored row the folder does not hold is left
    /// in place.
    /// </para>
    /// <para>
    /// <c>SystemSettings.xml</c> and <c>DatabaseSettings.xml</c> must be in the folder, and are refused on the same
    /// grounds a host refuses them: a leftover <c>MasterKeySource</c>, a <c>common</c> database item, or a value for
    /// <c>IsDebugMode</c> or <c>AllowedTypeNamespaces</c>. They are written as they are, so encrypted keys and
    /// <c>enc:</c> passwords stay encrypted and the import needs no master key.
    /// </para>
    /// <para>
    /// The common database, <c>st_define</c> and <c>st_cache_notify</c> are created when they are missing, so a first
    /// deployment can start from an empty server. A table that exists is not changed here: <c>db upgrade</c> brings
    /// it to its definition. A dry run creates nothing, so it reads a database that exists already, or a SQLite file
    /// that does not exist yet.
    /// </para>
    /// <para>
    /// Stored settings that differ from the folder's are replaced only when
    /// <see cref="DefinitionImportRequest.ReplaceSettings"/> is set; otherwise the import writes nothing. A dry run reports
    /// them as changed either way.
    /// </para>
    /// <para>
    /// Each definition is written on its own, the settings last, so a failure part of the way leaves the settings the
    /// hosts run with in place; importing the folder again completes it.
    /// </para>
    /// </remarks>
    public static class DefinitionImporter
    {
        private const string DefineTableName = "st_define";
        private const string CacheNotifyTableName = "st_cache_notify";

        // The prefix DatabaseSettingsCryptor gives an encrypted password.
        private const string EncryptedPrefix = "enc:";

        /// <summary>
        /// Imports the definition folder <paramref name="request"/> names into its common database.
        /// </summary>
        /// <param name="request">The folder, the common database, and whether to write.</param>
        /// <returns>What was created, and what happened to each definition.</returns>
        /// <exception cref="ArgumentException">The request names no folder or no common database.</exception>
        /// <exception cref="InvalidOperationException">The folder's settings hold a value the hosts refuse, the stored
        /// settings differ and the request does not replace them, or the provider or dialect of the database type is
        /// not registered.</exception>
        /// <exception cref="FileNotFoundException"><c>SystemSettings.xml</c> or <c>DatabaseSettings.xml</c> is not in
        /// the folder.</exception>
        /// <exception cref="System.Data.Common.DbException">The database refused a statement.</exception>
        public static DefinitionImportReport Import(DefinitionImportRequest request)
            => ImportCore(request, new CacheNotifyService(), new DefinitionSourceScope());

        /// <summary>
        /// Imports with the change recording and the defaults supplied by the caller.
        /// </summary>
        /// <param name="request">The folder, the common database, and whether to write.</param>
        /// <param name="cacheNotify">Records each change; a test passes one that records nothing, so it cannot
        /// expire the caches of the other tests that share its database.</param>
        /// <param name="scope">What besides the folder's own definitions is imported; a test on a shared database
        /// leaves out the defaults and the settings, so it writes only the rows it owns.</param>
        internal static DefinitionImportReport ImportCore(
            DefinitionImportRequest request, ICacheNotifyService cacheNotify, DefinitionSourceScope scope)
        {
            ArgumentNullException.ThrowIfNull(request);
            ArgumentNullException.ThrowIfNull(cacheNotify);
            var database = RequireDatabase(request);

            var effectiveScope = new DefinitionSourceScope
            {
                IncludeDefaults = scope.IncludeDefaults && request.IncludeDefaults,
                IncludeSettings = scope.IncludeSettings,
            };
            using var source = new DefinitionSource(request.DefinePath, effectiveScope, request.DefaultsOptions);
            var items = source.ReadAll();
            var commonItem = new DatabaseItem
            {
                Id = DbCategoryIds.Common,
                CategoryId = DbCategoryIds.Common,
                DatabaseType = database.DatabaseType,
                ConnectionString = database.ConnectionString,
            };
            using var connectionManager = new DbConnectionManagerService(new CommonDatabaseConnectionSettings(commonItem));
            var info = connectionManager.GetConnectionInfo(DbCategoryIds.Common);

            DatabaseCreateResult? created = null;
            if (!request.DryRun)
                created = DatabaseCreator.EnsureExists(info.DatabaseType, info.Provider, info.ConnectionString);

            // Opening a SQLite file that does not exist creates it, which a dry run must not do. An in-memory
            // database has no file name.
            bool databaseMissing = request.DryRun && info.DatabaseType == DatabaseType.SQLite
                && DatabaseCreator.GetDatabaseName(info.DatabaseType, info.Provider, info.ConnectionString) is { Length: > 0 } file
                && !File.Exists(file);
            var missingTables = databaseMissing
                ? [FrameworkTableSchema(DefineTableName), FrameworkTableSchema(CacheNotifyTableName)]
                : MissingTables(connectionManager, info.DatabaseType);
            var storage = new DbDefineStorage(connectionManager, cacheNotify, DbCategoryIds.Common);
            bool defineTableMissing = missingTables.Exists(table => table.TableName == DefineTableName);
            var outcomes = items.Select(item => Compare(storage, item, defineTableMissing)).ToList();
            if (!request.DryRun)
            {
                RejectSettingsReplacement(items, outcomes, request.ReplaceSettings);
                foreach (var table in missingTables)
                    CreateTable(connectionManager, info.DatabaseType, table);
                for (int i = 0; i < items.Count; i++)
                {
                    if (outcomes[i] != DefinitionImportOutcome.Unchanged) items[i].Write(storage);
                }
            }

            var entries = items.Select((item, i) =>
                new DefinitionImportEntry { DefineType = item.DefineType, DefineKey = item.Key, Outcome = outcomes[i] }).ToList();
            return new DefinitionImportReport
            {
                CommonDatabase = created,
                CreatedTables = [.. missingTables.Select(table => table.TableName)],
                Entries = entries,
                UnencryptedPasswords = UnencryptedPasswords(items),
            };
        }

        /// <summary>
        /// Checks that the request names a folder and a common database this process can open, and returns the database.
        /// </summary>
        private static CommonDatabaseOptions RequireDatabase(DefinitionImportRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.DefinePath))
                throw new ArgumentException("The definition folder to import is not named.", nameof(request));
            var database = request.CommonDatabase
                ?? throw new ArgumentException("The common database to import into is not named.", nameof(request));
            if (string.IsNullOrWhiteSpace(database.ConnectionString))
                throw new ArgumentException("The common database connection string is empty.", nameof(request));
            if (!DbProviderRegistry.IsRegistered(database.DatabaseType) || !DbDialectRegistry.IsRegistered(database.DatabaseType))
            {
                throw new InvalidOperationException(
                    $"The provider and dialect of {database.DatabaseType} must be registered before the import: call " +
                    "DbProviderRegistry.Register and DbDialectRegistry.Register.");
            }
            return database;
        }

        /// <summary>
        /// Names the servers and items of the imported database settings that hold a password in the clear, in their
        /// password field or in their connection string.
        /// </summary>
        private static List<string> UnencryptedPasswords(List<DefinitionItem> items)
        {
            if (items.Find(item => item.DefineType == DefineType.DatabaseSettings)?.Value is not DatabaseSettings settings)
                return [];
            return
            [
                .. (settings.Servers ?? []).Where(server => IsClearPassword(server.Password, server.ConnectionString))
                    .Select(server => $"DatabaseServer '{server.Id}'"),
                .. (settings.Items ?? []).Where(item => IsClearPassword(item.Password, item.ConnectionString))
                    .Select(item => $"DatabaseItem '{item.Id}'"),
            ];
        }

        private static bool IsClearPassword(string? password, string? connectionString)
        {
            if (!string.IsNullOrEmpty(password) && !password.StartsWith(EncryptedPrefix, StringComparison.Ordinal)) return true;
            if (string.IsNullOrWhiteSpace(connectionString)) return false;
            var builder = new System.Data.Common.DbConnectionStringBuilder();
            try
            {
                builder.ConnectionString = connectionString;
            }
            catch (ArgumentException)
            {
                // It cannot be read to tell, so it is reported when it names a password at all.
                return connectionString.Contains("password", StringComparison.OrdinalIgnoreCase)
                    || connectionString.Contains("pwd", StringComparison.OrdinalIgnoreCase);
            }
            foreach (var key in new[] { "password", "pwd" })
            {
                // A placeholder such as {@Password} is filled from the encrypted password field.
                if (builder.TryGetValue(key, out var value) && value is string text && text.Length > 0
                    && !text.StartsWith("{@", StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static DefinitionImportOutcome Compare(DbDefineStorage storage, DefinitionItem item, bool defineTableMissing)
        {
            // Without st_define nothing is stored yet: every definition is added.
            var stored = defineTableMissing ? null : ReadStored(() => item.Read(storage));
            if (stored is null) return DefinitionImportOutcome.Added;
            return string.Equals(XmlCodec.Serialize(stored), XmlCodec.Serialize(item.Value), StringComparison.Ordinal)
                ? DefinitionImportOutcome.Unchanged
                : DefinitionImportOutcome.Changed;
        }

        /// <summary>
        /// Refuses to replace stored settings unless the request says to: settings from another environment's folder
        /// hold keys and passwords encrypted with another master key, or other databases, and every host would take them.
        /// </summary>
        private static void RejectSettingsReplacement(
            List<DefinitionItem> items, List<DefinitionImportOutcome> outcomes, bool replaceSettings)
        {
            if (replaceSettings) return;
            var changed = items
                .Where((item, i) => outcomes[i] == DefinitionImportOutcome.Changed
                    && item.DefineType is DefineType.SystemSettings or DefineType.DatabaseSettings)
                .Select(item => item.DefineType.ToString())
                .ToList();
            if (changed.Count == 0) return;
            throw new InvalidOperationException(
                $"The stored {string.Join(" and ", changed)} differ from the folder's. Every host reads them, so the import "
                + "does not replace them unless asked to: check the folder is the one for this deployment, then import "
                + "again with ReplaceSettings (polhem-db import --replace-settings). Nothing was written.");
        }

        private static object? ReadStored(Func<object?> read)
        {
            try
            {
                return read();
            }
            catch (DefinitionNotFoundException)
            {
                return null;
            }
        }

        /// <summary>
        /// Returns the framework tables the import needs that the common database lacks.
        /// </summary>
        private static List<TableSchema> MissingTables(IDbConnectionManager connectionManager, DatabaseType databaseType)
        {
            var provider = DbDialectRegistry.Get(databaseType).CreateTableSchemaProvider(DbCategoryIds.Common, connectionManager);
            return [.. new[] { DefineTableName, CacheNotifyTableName }
                .Where(tableName => provider.GetTableSchema(tableName) is null)
                .Select(FrameworkTableSchema)];
        }

        private static void CreateTable(IDbConnectionManager connectionManager, DatabaseType databaseType, TableSchema table)
        {
            var diff = new TableSchemaComparer(table, null, databaseType).CompareToDiff();
            var orchestrator = new TableUpgradeOrchestrator(DbDialectRegistry.Get(databaseType), connectionManager);
            orchestrator.Execute(orchestrator.Plan(diff), DbCategoryIds.Common);
        }

        private static TableSchema FrameworkTableSchema(string tableName)
        {
            using var stream = Defaults.OpenEmbedded($"TableSchema/{DbCategoryIds.Common}/{tableName}.TableSchema.xml");
            using var reader = new StreamReader(stream);
            return XmlCodec.Deserialize<TableSchema>(reader.ReadToEnd())
                ?? throw new InvalidOperationException($"The framework's table schema of {tableName} is empty.");
        }
    }
}
