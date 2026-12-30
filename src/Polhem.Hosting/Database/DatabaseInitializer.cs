using System.Data.Common;
using Polhem.Db.Manager;
using Polhem.Db.Schema;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.Repository.Abstractions.Factories;

namespace Polhem.Hosting.Database
{
    /// <summary>
    /// Default <see cref="IDatabaseInitializer"/>, driven by the database settings and the database
    /// category settings. The seeding half is in <c>DatabaseInitializer.Seed.cs</c>.
    /// </summary>
    internal sealed partial class DatabaseInitializer : IDatabaseInitializer
    {
        private readonly IDefineAccess _defineAccess;
        private readonly IDbConnectionManager _connectionManager;
        private readonly Lazy<IRepositoryFactory> _repositoryFactory;

        /// <summary>
        /// Initializes a new <see cref="DatabaseInitializer"/>.
        /// </summary>
        /// <param name="defineAccess">Definition access, for the settings and table schemas.</param>
        /// <param name="connectionManager">The connection manager.</param>
        /// <param name="repositoryFactory">
        /// Returns the factory that creates the repositories that seed the administrator and give existing rows their
        /// company; called the first time one is needed, so <c>db create</c> and <c>db check</c> do not depend on it.
        /// This class builds no SQL of its own; <c>HostingHoldsNoSqlGateTests</c> enforces it.
        /// </param>
        public DatabaseInitializer(
            IDefineAccess defineAccess, IDbConnectionManager connectionManager, Func<IRepositoryFactory> repositoryFactory)
        {
            _defineAccess = defineAccess ?? throw new ArgumentNullException(nameof(defineAccess));
            _connectionManager = connectionManager ?? throw new ArgumentNullException(nameof(connectionManager));
            ArgumentNullException.ThrowIfNull(repositoryFactory);
            _repositoryFactory = new Lazy<IRepositoryFactory>(repositoryFactory);
        }

        /// <inheritdoc/>
        public IReadOnlyList<DatabaseCreateEntry> CreateDatabases()
        {
            var settings = _defineAccess.GetDatabaseSettings();
            var entries = new List<DatabaseCreateEntry>();
            if (settings.Items is null) return entries;

            foreach (var item in settings.Items)
                entries.Add(CreateDatabase(settings, item));
            return entries;
        }

        private DatabaseCreateEntry CreateDatabase(DatabaseSettings settings, DatabaseItem item)
        {
            var databaseName = string.Empty;
            try
            {
                var info = _connectionManager.GetConnectionInfo(item.Id);
                databaseName = DatabaseCreator.GetDatabaseName(info.DatabaseType, info.Provider, info.ConnectionString);
                var result = DatabaseCreator.EnsureExists(info.DatabaseType, info.Provider, info.ConnectionString);
                return new DatabaseCreateEntry { DatabaseId = item.Id, DatabaseName = databaseName, Result = result };
            }
            catch (KeyNotFoundException)
            {
                return Failed(item.Id, databaseName, ProviderNotRegistered(GetDatabaseType(settings, item)));
            }
            catch (InvalidOperationException ex)
            {
                return Failed(item.Id, databaseName, ex.Message);
            }
            catch (ArgumentException ex)
            {
                // A connection string the provider's builder cannot parse.
                return Failed(item.Id, databaseName, ex.Message);
            }
            catch (DbException ex)
            {
                return Failed(item.Id, databaseName, ex.Message);
            }
        }

        private static DatabaseCreateEntry Failed(string databaseId, string databaseName, string error)
            => new() { DatabaseId = databaseId, DatabaseName = databaseName, Error = error };

        /// <inheritdoc/>
        public IReadOnlyList<DatabaseCheckEntry> CheckConnections()
        {
            var settings = _defineAccess.GetDatabaseSettings();
            return (settings.Items ?? []).Select(item => CheckConnection(settings, item)).ToList();
        }

        private DatabaseCheckEntry CheckConnection(DatabaseSettings settings, DatabaseItem item)
        {
            var databaseName = string.Empty;
            try
            {
                var info = _connectionManager.GetConnectionInfo(item.Id);
                databaseName = DatabaseCreator.GetDatabaseName(info.DatabaseType, info.Provider, info.ConnectionString);
                using var connection = _connectionManager.CreateConnection(item.Id);
                connection.Open();
                return new DatabaseCheckEntry { DatabaseId = item.Id, DatabaseName = databaseName };
            }
            catch (KeyNotFoundException)
            {
                return CheckFailed(item.Id, databaseName, ProviderNotRegistered(GetDatabaseType(settings, item)));
            }
            catch (InvalidOperationException ex)
            {
                return CheckFailed(item.Id, databaseName, ex.Message);
            }
            catch (ArgumentException ex)
            {
                return CheckFailed(item.Id, databaseName, ex.Message);
            }
            catch (DbException ex)
            {
                return CheckFailed(item.Id, databaseName, ex.Message);
            }
        }

        /// <summary>
        /// Upgrades the tables of one category in one of its databases, one entry per table as each finishes.
        /// </summary>
        private IEnumerable<TableUpgradeEntry> UpgradeDatabase(string databaseId, string categoryId,
            List<TableItem> tables, UpgradeOptions? options, bool dryRun, bool companyIdsChecked,
            TableUpgradeRecordStore? records)
        {
            foreach (var tableName in tables.Select(table => table.TableName))
            {
                bool mayNarrowCompanyId = companyIdsChecked
                    && string.Equals(categoryId, DbCategoryIds.Common, StringComparison.Ordinal)
                    && string.Equals(tableName, CompanyTable, StringComparison.OrdinalIgnoreCase);
                yield return UpgradeTable(databaseId, categoryId, tableName, options, dryRun, records, mayNarrowCompanyId);
            }
        }

        private static DatabaseCheckEntry CheckFailed(string databaseId, string databaseName, string error)
            => new() { DatabaseId = databaseId, DatabaseName = databaseName, Error = error };

        /// <inheritdoc/>
        public TableUpgradeReport UpgradeTables(TableUpgradeRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var options = request.Options;
            var dryRun = request.DryRun;
            var tableCompleted = request.TableCompleted;
            var tableNames = request.TableNames;

            var databaseSettings = _defineAccess.GetDatabaseSettings();
            var categories = _defineAccess.GetDbCategorySettings().Categories;

            var (readiness, companyIdsChecked) = CheckCompanyReadiness(databaseSettings, tableNames);
            if (readiness.Count > 0)
                return new TableUpgradeReport { Problems = readiness };

            var tables = new List<TableUpgradeEntry>();
            var problems = new List<string>();
            var wanted = tableNames is { Count: > 0 }
                ? new HashSet<string>(tableNames, StringComparer.OrdinalIgnoreCase)
                : null;
            var selected = (categories ?? [])
                .Select(category => (category.Id, Tables: SelectTables(category, wanted)))
                .Where(category => category.Tables.Count > 0)
                .ToList();
            // A database id is a key of the settings, which match it without regard to case.
            var recordStores = new Dictionary<string, DatabaseRecords>(StringComparer.OrdinalIgnoreCase);

            foreach (var (categoryId, categoryTables) in selected)
            {
                var databases = databaseSettings.GetDatabaseIds(categoryId);
                if (databases.Count == 0)
                {
                    problems.Add(
                        $"No database item belongs to the '{categoryId}' category, so its tables were not built. " +
                        $"Add a database item with CategoryId=\"{categoryId}\" to the database settings.");
                    continue;
                }

                foreach (var databaseId in databases)
                {
                    var records = RecordsFor(databaseId, recordStores, problems);
                    if (records.NewerFormat is not null) continue;

                    foreach (var entry in UpgradeDatabase(databaseId, categoryId, categoryTables, options, dryRun, companyIdsChecked, records.Store))
                    {
                        tables.Add(entry);
                        tableCompleted?.Invoke(entry);
                    }
                }
            }
            if (wanted is not null)
                problems.AddRange(UnregisteredTableProblems(wanted, selected.SelectMany(category => category.Tables)));
            var tenantAssignments = AssignTenants(databaseSettings, tableNames, dryRun, problems);
            var assignments = AssignCompanyRows(databaseSettings, tableNames, dryRun, problems);
            LinkDetailRows(databaseSettings, tableNames, dryRun, problems);
            return new TableUpgradeReport
            {
                Tables = tables,
                Problems = problems,
                CompanyAssignments = assignments,
                TenantAssignments = tenantAssignments,
            };
        }

        // The tables of a category to build: those asked for, or all of them, without the retired ones.
        private static List<TableItem> SelectTables(DbCategory category, HashSet<string>? wanted)
            => [.. (category.Tables ?? [])
                .Where(table => wanted is null || wanted.Contains(table.TableName))
                .Where(table => !IsRetired(category.Id, table.TableName))];

        // The upgrade records of a database, opened once per call. A database whose records a newer schema format wrote
        // is reported once, and its tables are left alone.
        private DatabaseRecords RecordsFor(string databaseId, Dictionary<string, DatabaseRecords> recordStores,
            List<string> problems)
        {
            if (recordStores.TryGetValue(databaseId, out var records)) return records;
            records = OpenRecords(databaseId);
            recordStores[databaseId] = records;
            if (records.NewerFormat is not null) problems.Add(records.NewerFormat);
            return records;
        }

        // Release 1.17.0 registered these two and nothing ever used them. An application that keeps its own category settings
        // still lists them, while their schemas no longer ship, so building them would fail every upgrade.
        private static bool IsRetired(string categoryId, string tableName)
            => string.Equals(categoryId, DbCategoryIds.Common, StringComparison.OrdinalIgnoreCase)
               && (string.Equals(tableName, "st_group_user", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(tableName, "st_group_user_access", StringComparison.OrdinalIgnoreCase));

        private static IEnumerable<string> UnregisteredTableProblems(HashSet<string> wanted, IEnumerable<TableItem> found) =>
            wanted.Except(found.Select(table => table.TableName), StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)
                .Select(name => $"Table '{name}' is not registered in the database category settings, so it was not built.");

        /// <summary>
        /// Returns the options <c>st_company</c> is upgraded with: it may narrow when the only column it changes
        /// is <c>sys_id</c>, whose width came down to <see cref="CompanyInfo.CompanyIdMaxLength"/> and which the
        /// readiness check has just confirmed every company id fits.
        /// </summary>
        /// <remarks>
        /// A change to any other column of the table keeps the usual rule, so a narrowing there still needs
        /// <see cref="UpgradeOptions.AllowColumnNarrowing"/>.
        /// </remarks>
        private static UpgradeOptions? CompanyIdNarrowingOptions(TableSchemaDiff diff, UpgradeOptions? options)
        {
            if (options?.AllowColumnNarrowing == true) return options;
            var altered = diff.Changes.OfType<Polhem.Db.Schema.Changes.AlterFieldChange>().ToList();
            bool onlyCompanyId = altered.Count > 0 && altered.All(c =>
                string.Equals(c.NewField.FieldName, Polhem.Definition.SysFields.Id, StringComparison.OrdinalIgnoreCase));
            return onlyCompanyId
                ? new UpgradeOptions
                {
                    AllowColumnNarrowing = true,
                    CompareMode = (options ?? UpgradeOptions.Default).CompareMode,
                }
                : options;
        }

        private TableUpgradeEntry UpgradeTable(
            string databaseId, string categoryId, string tableName, UpgradeOptions? options, bool dryRun,
            TableUpgradeRecordStore? records, bool mayNarrowCompanyId = false)
        {
            var entry = new TableUpgradeEntry
            {
                DatabaseId = databaseId,
                CategoryId = categoryId,
                TableName = tableName,
                PreviousStatus = records?.GetRecordedStatus(tableName),
            };
            try
            {
                if ((options ?? UpgradeOptions.Default).CompareMode == UpgradeCompareMode.Fast
                    && records is not null
                    && records.IsRecordedAsCurrent(_defineAccess.GetTableSchema(categoryId, tableName)))
                {
                    return WithOutcome(entry, TableUpgradeOutcome.Unchanged, unchangedByRecord: true);
                }

                var builder = new TableSchemaBuilder(databaseId, _defineAccess, _connectionManager);
                var diff = builder.CompareToDiff(categoryId, tableName);
                if (mayNarrowCompanyId) options = CompanyIdNarrowingOptions(diff, options);
                var databaseType = _connectionManager.GetConnectionInfo(databaseId).DatabaseType;
                var orchestrator = new TableUpgradeOrchestrator(DbDialectRegistry.Get(databaseType), _connectionManager);
                var plan = orchestrator.Plan(diff, options);

                if (plan.IsEmpty)
                {
                    if (!dryRun) records?.TryRecordUnchanged(diff.DefineTable);
                    return WithOutcome(entry, TableUpgradeOutcome.Unchanged);
                }

                if (dryRun)
                {
                    var commandText = string.Join(Environment.NewLine,
                        plan.AllStatements.Where(sql => !string.IsNullOrWhiteSpace(sql)));
                    return new TableUpgradeEntry
                    {
                        DatabaseId = databaseId,
                        CategoryId = categoryId,
                        TableName = tableName,
                        Outcome = TableUpgradeOutcome.Planned,
                        CommandText = commandText,
                        PreviousStatus = entry.PreviousStatus,
                    };
                }

                orchestrator.Execute(plan, databaseId);
                return WithOutcome(entry, diff.IsNewTable ? TableUpgradeOutcome.Created : TableUpgradeOutcome.Upgraded);
            }
            catch (KeyNotFoundException)
            {
                var settings = _defineAccess.GetDatabaseSettings();
                return WithError(entry, FindItem(settings, databaseId) is { } item
                    ? ProviderNotRegistered(GetDatabaseType(settings, item))
                    : $"The database '{databaseId}' is not in the database settings.");
            }
            catch (DefinitionNotFoundException ex)
            {
                return WithError(entry, ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return WithError(entry, ex.Message);
            }
            catch (ArgumentException ex)
            {
                return WithError(entry, ex.Message);
            }
            catch (DbException ex)
            {
                return WithError(entry, ex.Message);
            }
        }

        /// <summary>
        /// Opens the upgrade records of a database once for all its tables: the check that a newer tool has not
        /// upgraded it, so such a database is reported once instead of once per table, and the records a fast compare
        /// reads.
        /// </summary>
        /// <remarks>
        /// A database whose records cannot be read gets no store: each of its tables then compares in full and tries
        /// its upgrade, which reports the same failure as its own error, as it did before the records existed.
        /// </remarks>
        private DatabaseRecords OpenRecords(string databaseId)
        {
            try
            {
                var store = new TableUpgradeRecordStore(databaseId, _connectionManager);
                return new DatabaseRecords(store, store.DescribeNewerFormat());
            }
            catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException or ArgumentException or DbException)
            {
                return new DatabaseRecords(null, null);
            }
        }

        /// <summary>
        /// The upgrade records of one database, and why it may not be upgraded when a newer tool upgraded it.
        /// </summary>
        private readonly record struct DatabaseRecords(TableUpgradeRecordStore? Store, string? NewerFormat);

        private static TableUpgradeEntry WithOutcome(
            TableUpgradeEntry entry, TableUpgradeOutcome outcome, bool unchangedByRecord = false)
            => new()
            {
                DatabaseId = entry.DatabaseId,
                CategoryId = entry.CategoryId,
                TableName = entry.TableName,
                Outcome = outcome,
                UnchangedByRecord = unchangedByRecord,
                PreviousStatus = entry.PreviousStatus,
            };

        private static TableUpgradeEntry WithError(TableUpgradeEntry entry, string error)
            => new()
            {
                DatabaseId = entry.DatabaseId,
                CategoryId = entry.CategoryId,
                TableName = entry.TableName,
                Outcome = TableUpgradeOutcome.Failed,
                Error = error,
                PreviousStatus = entry.PreviousStatus,
            };

        private static DatabaseItem? FindItem(DatabaseSettings settings, string databaseId)
            => settings.Items?.FirstOrDefault(i => string.Equals(i.Id, databaseId, StringComparison.OrdinalIgnoreCase));

        private static DatabaseType GetDatabaseType(DatabaseSettings settings, DatabaseItem item)
        {
            if (!string.IsNullOrEmpty(item.ServerId)
                && settings.Servers is not null && settings.Servers.Contains(item.ServerId))
            {
                return settings.Servers[item.ServerId].DatabaseType;
            }
            return item.DatabaseType;
        }

        private static string ProviderNotRegistered(DatabaseType databaseType)
            => $"No ADO.NET provider is registered for {databaseType}. The host registers the provider of each " +
               "database it uses with DbProviderRegistry.Register at startup.";
    }
}
