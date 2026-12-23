using System.Data;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Business.Permission;
using Polhem.Definition;
using Polhem.Definition.Filters;
using Polhem.Definition.Forms;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.Form;
using Polhem.Definition.Language;

namespace Polhem.Business.Form
{
    /// <summary>
    /// Record-scope half of the save path: which stored rows a save may touch, and which values it may
    /// leave behind.
    /// </summary>
    /// <remarks>
    /// Split from <c>FormBusinessObject.Permission.cs</c>, which keeps the layer-1 action gate and the
    /// read-side scope filter. Everything here reasons about row versions and ownership in a
    /// caller-supplied DataSet, and none of it is needed to read the action gate.
    /// </remarks>
    public partial class FormBusinessObject
    {
        /// <summary>
        /// Enforces layer-2 record scope on the rows a save changes, by authoritatively re-querying
        /// each existing master row. <c>Deleted</c> → Delete scope; <c>Modified</c> / <c>Unchanged</c>
        /// → Update scope (a details-only edit leaves the master Unchanged but still updates the
        /// record). Each is confirmed in the caller's scope against the database, not the supplied
        /// payload, so a forged DataSet cannot relabel its way past the boundary. <c>Added</c> rows
        /// have no stored record to check; their values are checked by
        /// <see cref="EnforceNewValueScope"/> instead.
        /// </summary>
        /// <remarks>
        /// <para>
        /// WARNING: every check here keys on the row the repository will actually write, which for an
        /// existing row is the <b>Original</b> <see cref="SysFields.RowId"/>: the UPDATE and DELETE
        /// statements bind their WHERE clause to that version. A payload controls both versions of a
        /// row independently, so the following are load-bearing:
        /// </para>
        /// <list type="number">
        /// <item><description>A row whose Original and Current rowids differ is refused. The rowid is
        ///   the key and never changes; a row that claims to change it is pairing an in-scope Current
        ///   value with someone else's Original.</description></item>
        /// <item><description>Master scope is checked on the Original rowid.</description></item>
        /// <item><description>A payload that carries detail rows but <b>no master table at all</b> is
        ///   refused, because there would be no master to scope-check.</description></item>
        /// <item><description>Every written detail row's claimed <see cref="SysFields.MasterRowId"/> must
        ///   name a master row present here, on both versions of a modified row, and a row the save keeps must
        ///   name one the save does not delete. A row that names no master is refused as well: it would be stored
        ///   outside every record, where no scope and no check of its form ever reads it.</description></item>
        /// <item><description>Every modified or deleted detail row must <b>already</b> belong, in the
        ///   database, to an existing master row of this payload. The claimed owner alone proves
        ///   nothing: the statements are keyed on the detail's own rowid, so a detail row of someone
        ///   else's record could otherwise be rewritten or deleted under an in-scope master.</description></item>
        /// </list>
        /// <para>
        /// All are refusals rather than silent drops: the shapes have no legitimate use. The framework's
        /// own details-only edit carries the master row in <c>Unchanged</c> state, which is exactly why
        /// <see cref="WriteScopeActionForRowState"/> maps that state to Update. The regression tests
        /// are in <c>FormBusinessObjectWriteScopeTests</c>.
        /// </para>
        /// </remarks>
        /// <param name="dataSet">The DataSet about to be persisted.</param>
        /// <param name="repository">The repository used for the authoritative checks.</param>
        /// <exception cref="ForbiddenException">A mutated master row is outside the caller's scope, a
        /// row changes its rowid, or a detail row does not belong to a master row in this payload.</exception>
        private void EnforceWriteScope(DataSet dataSet, IDataFormRepository repository)
        {
            var schema = DefineAccess.GetFormSchema(ProgId);

            var masterTableName = schema.MasterTable?.TableName;
            if (string.IsNullOrEmpty(masterTableName)) { return; }

            if (!dataSet.Tables.Contains(masterTableName))
            {
                if (HasPendingRows(dataSet))
                {
                    throw new ForbiddenException(PolhemMessages.PermissionMasterRowMissing,
                        "Save must carry the '{0}' row the details belong to; " +
                        "record scope on model '{1}' cannot be resolved without it.",
                        masterTableName, PermissionModelId);
                }
                return;
            }

            RejectRekeyedRows(dataSet, PermissionModelId);

            var masterTable = dataSet.Tables[masterTableName]!;
            bool hasRowId = masterTable.Columns.Contains(SysFields.RowId);

            EnforceMasterRowScope(masterTable, hasRowId, schema, repository);

            EnforceDetailOwnership(
                dataSet, schema, masterTableName,
                carriedMasterRowIds: CollectMasterRowIds(masterTable, hasRowId, includeAdded: true),
                keptMasterRowIds: CollectKeptMasterRowIds(masterTable, hasRowId),
                existingMasterRowIds: CollectMasterRowIds(masterTable, hasRowId, includeAdded: false),
                repository);
        }

        /// <summary>
        /// Verifies that the values an <c>Added</c> or <c>Modified</c> master row is about to store are
        /// inside the caller's record scope for the action: Create for a new row, Update for a changed
        /// one.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <see cref="EnforceWriteScope"/> proves the caller may touch the <b>stored</b> row; this proves
        /// the row it leaves behind is still one the caller could touch. Without it a user limited to
        /// their own records could create a record owned by someone else, or move one of theirs into
        /// another department, where they could no longer see it.
        /// </para>
        /// <para>
        /// The scope filter is evaluated against the row's Current values in memory, with the same
        /// owner and department columns the database check uses. A scope column that the payload does
        /// not carry counts as empty, so the row is refused. It runs after the <c>BeforeSave</c>
        /// step, so owner or department values that a default expression, an override of
        /// <see cref="DoBeforeSave"/> or a plugin fills in are the ones checked. A no-op when the action's
        /// scope is unrestricted.
        /// </para>
        /// </remarks>
        /// <param name="dataSet">The DataSet about to be persisted.</param>
        /// <exception cref="ForbiddenException">A new or changed master row falls outside the caller's scope.</exception>
        private void EnforceNewValueScope(DataSet dataSet)
        {
            var schema = DefineAccess.GetFormSchema(ProgId);

            var masterTableName = schema.MasterTable?.TableName;
            if (string.IsNullOrEmpty(masterTableName) || !dataSet.Tables.Contains(masterTableName)) { return; }

            var scopeFilterFor = CreateScopeFilterCache(schema);
            foreach (DataRow row in dataSet.Tables[masterTableName]!.Rows)
            {
                var action = NewValueScopeActionForRowState(row.RowState);
                if (action == PermissionActions.None) { continue; }

                var scopeFilter = scopeFilterFor(action);
                if (scopeFilter != null && !ScopeFilterEvaluator.Matches(scopeFilter, row, DataRowVersion.Current))
                {
                    throw new ForbiddenException(PolhemMessages.PermissionSavedRecordOutOfScope,
                        "The saved record would fall outside the '{0}' scope on model '{1}'.", action, PermissionModelId);
                }
            }
        }

        /// <summary>
        /// Returns a function that resolves the record-scope filter of an action, at most once per
        /// action.
        /// </summary>
        /// <param name="schema">The form schema, for its scope columns.</param>
        /// <remarks>
        /// Resolution happens on first use, so a save that needs no scope resolves nothing, and N rows
        /// of the same action reuse one filter.
        /// </remarks>
        private Func<PermissionActions, FilterNode?> CreateScopeFilterCache(FormSchema schema)
        {
            IScopeResolver? resolver = null;
            var scopeByAction = new Dictionary<PermissionActions, FilterNode?>();

            return action =>
            {
                if (scopeByAction.TryGetValue(action, out var cached)) { return cached; }

                resolver ??= Services.GetRequiredService<IScopeResolver>();
                var resolved = resolver.ResolveFilter(CompanyScope, PermissionModelId, action, schema);
                scopeByAction[action] = resolved;
                return resolved;
            };
        }

        /// <summary>
        /// Collects the master rowids this payload carries, for the detail-ownership checks.
        /// </summary>
        /// <param name="masterTable">The master table in the payload.</param>
        /// <param name="hasRowId">Whether the table carries a rowid column at all.</param>
        /// <param name="includeAdded">Whether rows the save inserts count.</param>
        /// <returns>Every non-empty rowid of the selected rows.</returns>
        /// <remarks>
        /// With <paramref name="includeAdded"/> the set is where a detail row may point: the details of
        /// a brand-new master reference the rowid this payload is inserting. Without it the set is the
        /// masters that exist already and have passed the scope check, the only rows a stored detail
        /// row can belong to.
        /// </remarks>
        private static HashSet<Guid> CollectMasterRowIds(DataTable masterTable, bool hasRowId, bool includeAdded)
        {
            var rowIds = new HashSet<Guid>();
            foreach (DataRow row in masterTable.Rows)
            {
                if (!includeAdded && row.RowState == DataRowState.Added) { continue; }

                var rowId = RowIdOf(row, hasRowId);
                if (rowId != Guid.Empty) { rowIds.Add(rowId); }
            }
            return rowIds;
        }

        /// <summary>
        /// Collects the rowids of the master rows that remain after the save.
        /// </summary>
        /// <param name="masterTable">The master table in the payload.</param>
        /// <param name="hasRowId">Whether the table carries a rowid column at all.</param>
        /// <returns>The carried rowids without those of a deleted row.</returns>
        /// <remarks>
        /// A payload can list one record twice, so an id counts as deleted when any of its rows is.
        /// </remarks>
        private static HashSet<Guid> CollectKeptMasterRowIds(DataTable masterTable, bool hasRowId)
        {
            var rowIds = CollectMasterRowIds(masterTable, hasRowId, includeAdded: true);
            rowIds.ExceptWith(masterTable.Rows.Cast<DataRow>()
                .Where(row => row.RowState == DataRowState.Deleted)
                .Select(row => RowIdOf(row, hasRowId)));
            return rowIds;
        }

        /// <summary>
        /// Verifies that every master row this save changes is inside the caller's record scope.
        /// </summary>
        /// <param name="masterTable">The master table in the payload.</param>
        /// <param name="hasRowId">Whether the table carries a rowid column at all.</param>
        /// <param name="schema">The form schema, for its scope columns.</param>
        /// <param name="repository">The repository used for the authoritative in-scope check.</param>
        /// <exception cref="ForbiddenException">A changed row is outside the caller's scope.</exception>
        private void EnforceMasterRowScope(
            DataTable masterTable, bool hasRowId, FormSchema schema, IDataFormRepository repository)
        {
            var scopeFilterFor = CreateScopeFilterCache(schema);
            foreach (DataRow row in masterTable.Rows)
            {
                var action = WriteScopeActionForRowState(row.RowState);
                if (action == PermissionActions.None) { continue; }

                var scopeFilter = scopeFilterFor(action);
                if (scopeFilter == null) { continue; }

                if (!repository.ExistsInScope(RowIdOf(row, hasRowId), scopeFilter))
                    throw new ForbiddenException(PolhemMessages.PermissionRecordOutOfScope,
                        "Record out of scope for '{0}' on model '{1}'.", action, PermissionModelId);
            }
        }

        /// <summary>
        /// Reads the rowid the repository keys its statement on: the Original version for a row that
        /// already exists, the Current one for a row being inserted.
        /// </summary>
        /// <param name="row">The row.</param>
        /// <param name="hasRowId">Whether the table carries a rowid column at all.</param>
        /// <returns>The rowid, or <see cref="Guid.Empty"/> when there is no column to read.</returns>
        private static Guid RowIdOf(DataRow row, bool hasRowId)
        {
            if (!hasRowId) { return Guid.Empty; }

            var version = row.RowState == DataRowState.Added
                ? DataRowVersion.Current
                : DataRowVersion.Original;
            return ValueUtilities.CGuid(row[SysFields.RowId, version]);
        }

        /// <summary>
        /// Refuses a payload in which any modified row changes its <see cref="SysFields.RowId"/>.
        /// </summary>
        /// <param name="dataSet">The DataSet about to be persisted.</param>
        /// <param name="modelId">The permission model, for the failure message.</param>
        /// <exception cref="ForbiddenException">A row's Original and Current rowids differ.</exception>
        private static void RejectRekeyedRows(DataSet dataSet, string modelId)
        {
            foreach (DataTable table in dataSet.Tables)
            {
                if (!table.Columns.Contains(SysFields.RowId)) { continue; }

                if (table.Rows.Cast<DataRow>().Any(IsRekeyed))
                {
                    throw new ForbiddenException(PolhemMessages.PermissionRowKeyChanged,
                        "A row in '{0}' changes its '{1}'; the key cannot change, " +
                        "and record scope on model '{2}' cannot be confirmed for it.",
                        table.TableName, SysFields.RowId, modelId);
                }
            }
        }

        /// <summary>
        /// Whether a modified row carries a different rowid in its Original and Current versions.
        /// </summary>
        /// <param name="row">A row of a table that has a rowid column.</param>
        private static bool IsRekeyed(DataRow row)
            => row.RowState == DataRowState.Modified
               && ValueUtilities.CGuid(row[SysFields.RowId, DataRowVersion.Original])
                  != ValueUtilities.CGuid(row[SysFields.RowId, DataRowVersion.Current]);

        /// <summary>
        /// Whether any table in the DataSet has a row the repository would write.
        /// </summary>
        /// <param name="dataSet">The DataSet about to be persisted.</param>
        private static bool HasPendingRows(DataSet dataSet)
        {
            foreach (DataTable table in dataSet.Tables)
            {
                foreach (DataRow row in table.Rows)
                {
                    if (row.RowState != DataRowState.Unchanged) { return true; }
                }
            }
            return false;
        }

        /// <summary>
        /// Maps a master row's <c>RowState</c> to the <see cref="PermissionActions"/> whose record
        /// scope must be enforced on write. <c>Added</c> (Create) returns <see cref="PermissionActions.None"/>
        /// because a new row has no existing scope to violate; <c>Modified</c> and <c>Unchanged</c>
        /// both map to <see cref="PermissionActions.Update"/> (a details-only edit leaves the master
        /// Unchanged but still persists the record).
        /// </summary>
        private static PermissionActions WriteScopeActionForRowState(DataRowState state) => state switch
        {
            DataRowState.Added => PermissionActions.None,
            DataRowState.Deleted => PermissionActions.Delete,
            _ => PermissionActions.Update,
        };

        /// <summary>
        /// Maps a master row's <c>RowState</c> to the <see cref="PermissionActions"/> whose record scope
        /// its new values must satisfy: <c>Added</c> → Create, <c>Modified</c> → Update. Other states
        /// store no new master values and return <see cref="PermissionActions.None"/>.
        /// </summary>
        private static PermissionActions NewValueScopeActionForRowState(DataRowState state) => state switch
        {
            DataRowState.Added => PermissionActions.Create,
            DataRowState.Modified => PermissionActions.Update,
            _ => PermissionActions.None,
        };
    }
}
