using Polhem.Definition.Database;
using Polhem.Core;
using Polhem.Db.Ddl;
using Polhem.Db.Manager;
using Polhem.Db.Providers;
using Polhem.Db.Schema.Changes;

namespace Polhem.Db.Schema
{
    /// <summary>
    /// Converts a <see cref="TableSchemaDiff"/> into an <see cref="UpgradePlan"/> and executes it.
    /// Aggregation rules: all ALTER-capable → ALTER path; any rebuild-required → full rebuild;
    /// any NotSupported or rebuild-with-rename → throw.
    /// </summary>
    public sealed class TableUpgradeOrchestrator
    {
        private readonly IDialectFactory _dialect;
        private readonly IDbConnectionManager _connectionManager;
        private readonly ITableAlterCommandBuilder _alterBuilder;

        /// <summary>
        /// Initializes a new instance of <see cref="TableUpgradeOrchestrator"/> for the specified database,
        /// resolving the dialect factory from <see cref="DbDialectRegistry"/>.
        /// </summary>
        /// <param name="databaseId">The database identifier used to resolve the dialect factory.</param>
        /// <param name="connectionManager">The DI-resolved connection manager.</param>
        public TableUpgradeOrchestrator(string databaseId, IDbConnectionManager connectionManager)
            : this(ResolveDialect(databaseId, connectionManager), connectionManager)
        { }

        /// <summary>
        /// Initializes a new instance of <see cref="TableUpgradeOrchestrator"/> with the supplied dialect factory.
        /// </summary>
        /// <param name="dialect">The dialect factory for the target database.</param>
        /// <param name="connectionManager">The DI-resolved connection manager.</param>
        public TableUpgradeOrchestrator(IDialectFactory dialect, IDbConnectionManager connectionManager)
        {
            _dialect = dialect ?? throw new ArgumentNullException(nameof(dialect));
            _connectionManager = connectionManager ?? throw new ArgumentNullException(nameof(connectionManager));
            _alterBuilder = _dialect.CreateTableAlterCommandBuilder();
        }

        private static IDialectFactory ResolveDialect(string databaseId, IDbConnectionManager connectionManager)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentNullException.ThrowIfNull(connectionManager);
            var connInfo = connectionManager.GetConnectionInfo(databaseId);
            return DbDialectRegistry.Get(connInfo.DatabaseType);
        }

        /// <summary>
        /// Builds an <see cref="UpgradePlan"/> for the given diff. Does not execute SQL.
        /// </summary>
        /// <param name="diff">The schema diff.</param>
        /// <param name="options">Upgrade options; null uses <see cref="UpgradeOptions.Default"/>.</param>
        public UpgradePlan Plan(TableSchemaDiff diff, UpgradeOptions? options = null)
        {
            ArgumentNullException.ThrowIfNull(diff);
            options ??= UpgradeOptions.Default;

            if (diff.IsNewTable)
                return BuildCreatePlan(diff);

            if (diff.IsEmpty)
                return new UpgradePlan(UpgradeExecutionMode.NoChange);

            bool needsRebuild = false;
            foreach (var change in diff.Changes)
            {
                var kind = _alterBuilder.GetExecutionKind(change);
                if (kind == ChangeExecutionKind.NotSupported)
                    throw new InvalidOperationException($"Change is not supported by the current provider: {change.GetType().Name}.");
                if (kind == ChangeExecutionKind.Rebuild)
                    needsRebuild = true;
            }

            if (needsRebuild)
                return BuildRebuildPlan(diff, options);

            return BuildAlterPlan(diff, options);
        }

        /// <summary>
        /// Gets the name of the table the upgrade records are written to; a test sets another name to keep its
        /// records apart from the ones the other tests of the same database write.
        /// </summary>
        internal string RecordTableName { get; init; } = TableUpgradeRecordStore.DefaultRecordTableName;

        /// <summary>
        /// Executes the plan against the specified database, running each stage in its own transaction.
        /// Returns <c>true</c> if any stage ran; <c>false</c> for an empty plan.
        /// </summary>
        /// <remarks>
        /// Before any statement runs, the upgrade is refused when a tool of a higher <see cref="SchemaFormat"/> has
        /// upgraded the database, and, for a plan with <see cref="UpgradePlan.DefineTable"/>, the table's record in
        /// <see cref="TableUpgradeRecordStore"/> is marked as upgrading. The record then gets the outcome: the applied
        /// schema on success, the error on failure.
        /// </remarks>
        /// <param name="plan">The plan to execute.</param>
        /// <param name="databaseId">The database identifier to open connections for.</param>
        /// <exception cref="InvalidOperationException">
        /// A tool of a higher schema format has upgraded the database; nothing was changed.
        /// </exception>
        public bool Execute(UpgradePlan plan, string databaseId)
        {
            ArgumentNullException.ThrowIfNull(plan);
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);

            if (plan.IsEmpty) return false;
            return Execute(plan, databaseId, new TableUpgradeRecordStore(databaseId, _connectionManager, RecordTableName));
        }

        /// <summary>
        /// Executes a non-empty plan, recording it through a record store the caller already holds for the database.
        /// </summary>
        internal bool Execute(UpgradePlan plan, string databaseId, TableUpgradeRecordStore records)
        {
            records.ThrowIfNewerFormat();
            var define = plan.DefineTable;
            if (define is null)
            {
                RunStages(plan, databaseId);
                return true;
            }

            records.MarkUpgrading(define.TableName);
            try
            {
                RunStages(plan, databaseId);
            }
            catch (Exception ex)
            {
                // Record the failure, then let the upgrade's own error go on to the caller.
                records.TryMarkFailed(define.TableName, ex.Message);
                throw;
            }
            records.TryMarkSucceeded(define);
            return true;
        }

        private void RunStages(UpgradePlan plan, string databaseId)
        {
            var databaseType = _connectionManager.GetConnectionInfo(databaseId).DatabaseType;

            foreach (var stage in plan.Stages)
            {
                using var conn = _connectionManager.CreateConnection(databaseId);
                conn.Open();
                using var txn = conn.BeginTransaction();
                try
                {
                    var stagedAccess = new DbAccess(conn, databaseType);
                    foreach (var sql in stage.Statements)
                    {
                        if (StringUtilities.IsEmpty(sql)) continue;
                        var cmd = new DbCommandSpec(DbCommandKind.NonQuery, sql);
                        stagedAccess.Execute(cmd, txn);
                    }
                    txn.Commit();
                }
                catch
                {
                    DbAccess.TryRollbackQuiet(txn);
                    throw;
                }
            }
        }

        private UpgradePlan BuildCreatePlan(TableSchemaDiff diff)
        {
            var builder = _dialect.CreateCreateTableCommandBuilder();
            var sql = builder.GetCommandText(diff.DefineTable);
            var stage = new UpgradeStage(UpgradeStageKind.CreateTable, new[] { sql });
            return new UpgradePlan(UpgradeExecutionMode.Create, new[] { stage }) { DefineTable = diff.DefineTable };
        }

        private UpgradePlan BuildRebuildPlan(TableSchemaDiff diff, UpgradeOptions options)
        {
            // A rebuild copies every row into the new table, so a narrowed column truncates or rejects data
            // exactly as an ALTER would; the same opt-in applies.
            var warnings = new List<string>();
            RebuildSchemaFactory.ThrowIfRebuildWouldLoseParts(diff);
            foreach (var change in diff.Changes)
                CheckNarrowing(change, options, warnings);
            warnings.AddRange(RebuildSchemaFactory.DescribeReplacedDefaults(diff));

            var builder = _dialect.CreateTableRebuildCommandBuilder();
            var sql = builder.GetCommandText(diff);
            var stage = new UpgradeStage(UpgradeStageKind.Rebuild, new[] { sql });
            return new UpgradePlan(UpgradeExecutionMode.Rebuild, new[] { stage }, warnings) { DefineTable = diff.DefineTable };
        }

        /// <summary>
        /// Refuses a narrowing change unless <see cref="UpgradeOptions.AllowColumnNarrowing"/> is set, and
        /// records a warning when it is.
        /// </summary>
        /// <exception cref="InvalidOperationException">The change narrows a column and narrowing is not allowed.</exception>
        private void CheckNarrowing(ITableChange change, UpgradeOptions options, List<string> warnings)
        {
            if (!_alterBuilder.IsNarrowingChange(change)) return;
            if (!options.AllowColumnNarrowing)
                throw new InvalidOperationException(
                    $"Change narrows a column ({change.GetType().Name}); set UpgradeOptions.AllowColumnNarrowing to proceed.");
            warnings.Add($"Narrowing change permitted: {change.Describe()}");
        }

        private UpgradePlan BuildAlterPlan(TableSchemaDiff diff, UpgradeOptions options)
        {
            string tableName = diff.DefineTable.TableName;
            var dropIndexStmts = new List<string>();
            var alterColumnStmts = new List<string>();
            var addColumnStmts = new List<string>();
            var createIndexStmts = new List<string>();
            var warnings = new List<string>();

            foreach (var change in diff.Changes)
            {
                CheckNarrowing(change, options, warnings);

                var stmts = _alterBuilder.GetStatements(tableName, change);
                switch (change)
                {
                    case DropIndexChange _:
                        dropIndexStmts.AddRange(stmts);
                        break;
                    case RenameFieldChange _:
                        alterColumnStmts.AddRange(stmts);
                        break;
                    case AlterFieldChange _:
                        alterColumnStmts.AddRange(stmts);
                        break;
                    case AddFieldChange _:
                        addColumnStmts.AddRange(stmts);
                        break;
                    case AddIndexChange _:
                        createIndexStmts.AddRange(stmts);
                        break;
                    default:
                        throw new InvalidOperationException($"Unrecognized change type: {change.GetType().Name}");
                }
            }

            // In the stage of the columns, so that the indexes come back when a change fails.
            var blocking = GetBlockingIndexes(diff);
            alterColumnStmts.InsertRange(0, blocking.SelectMany(index => _alterBuilder.GetStatements(tableName, new DropIndexChange(index.Real))));
            alterColumnStmts.AddRange(blocking.SelectMany(index => _alterBuilder.GetStatements(tableName, new AddIndexChange(index.Defined))));

            var stages = new List<UpgradeStage>();
            if (dropIndexStmts.Count > 0) stages.Add(new UpgradeStage(UpgradeStageKind.DropIndexes, dropIndexStmts));
            if (alterColumnStmts.Count > 0) stages.Add(new UpgradeStage(UpgradeStageKind.AlterColumns, alterColumnStmts));
            if (addColumnStmts.Count > 0) stages.Add(new UpgradeStage(UpgradeStageKind.AddColumns, addColumnStmts));
            if (createIndexStmts.Count > 0) stages.Add(new UpgradeStage(UpgradeStageKind.CreateIndexes, createIndexStmts));

            AppendDescriptionSyncStage(stages, diff);

            return new UpgradePlan(UpgradeExecutionMode.Alter, stages, warnings) { DefineTable = diff.DefineTable };
        }

        /// <summary>
        /// Gets the indexes the database would refuse to alter their columns under.
        /// </summary>
        /// <remarks>
        /// Only an index the definition declares can be created again as it was. Another one stays, and the statement then fails
        /// with the name of the index, so a person decides about it. The primary key is matched as <see cref="TableSchemaComparer"/>
        /// matches it, since its name can be one the database made up.
        /// </remarks>
        private List<(DbTableIndex Real, DbTableIndex Defined)> GetBlockingIndexes(TableSchemaDiff diff)
        {
            var alters = diff.Changes.OfType<AlterFieldChange>().ToList();
            if (_alterBuilder is not IIndexAwareAlterBuilder aware || alters.Count == 0) return [];
            var dropped = diff.Changes.OfType<DropIndexChange>().Select(change => change.Index.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var blocking = new List<(DbTableIndex Real, DbTableIndex Defined)>();
            foreach (var defined in diff.DefineTable.Indexes!)
            {
                string name = StringUtilities.Format(defined.Name, diff.DefineTable.TableName);
                var real = diff.RealTable!.Indexes!.FirstOrDefault(index => defined.PrimaryKey ? index.PrimaryKey : StringUtilities.IsEquals(index.Name, name));
                if (real is null || dropped.Contains(real.Name)) continue;
                if (alters.Exists(alter => aware.IsBlockedByIndex(alter, real)
                    && defined.IndexFields!.Any(field => StringUtilities.IsEquals(field.FieldName, alter.NewField.FieldName))))
                {
                    blocking.Add((real, defined));
                }
            }
            return blocking;
        }

        /// <summary>
        /// Appends a description-sync stage to <paramref name="stages"/> when the active dialect can
        /// persist descriptions and there is something to apply.
        /// </summary>
        /// <remarks>
        /// The sync runs last, after the columns it describes exist. A dialect that cannot store
        /// descriptions at all returns no builder and the stage is skipped, which is why the seam is
        /// <see cref="IDialectFactory.CreateDescriptionSyncCommandBuilder"/> returning null rather
        /// than a builder that yields nothing: the distinction is "this dialect has no such facility",
        /// not "nothing changed".
        /// </remarks>
        private void AppendDescriptionSyncStage(List<UpgradeStage> stages, TableSchemaDiff diff)
        {
            var builder = _dialect.CreateDescriptionSyncCommandBuilder();
            if (builder == null) return;

            var statements = builder.GetStatements(diff);
            if (statements.Count > 0)
                stages.Add(new UpgradeStage(UpgradeStageKind.SyncDescriptions, statements));
        }

    }
}
