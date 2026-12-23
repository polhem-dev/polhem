using System.Data;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Definition;
using Polhem.Definition.Forms;
using Polhem.Repository.Abstractions.Form;
using Polhem.Definition.Language;

namespace Polhem.Business.Form
{
    // The check that a save writes only detail rows of the master rows it carries.
    public partial class FormBusinessObject
    {
        /// <summary>
        /// Requires every written detail row to belong to a master row carried by this payload —
        /// those are the rows <see cref="EnforceWriteScope"/> has just confirmed in the caller's scope —
        /// both by the owner the payload claims and by the owner the database holds.
        /// </summary>
        /// <param name="dataSet">The DataSet about to be persisted.</param>
        /// <param name="schema">The form schema.</param>
        /// <param name="masterTableName">The master table's name.</param>
        /// <param name="carriedMasterRowIds">Every master rowid this payload carries.</param>
        /// <param name="keptMasterRowIds">The carried master rowids the save does not delete.</param>
        /// <param name="existingMasterRowIds">The rowids of the master rows that already exist.</param>
        /// <param name="repository">The repository that reads the stored owners.</param>
        /// <exception cref="ForbiddenException">A detail row belongs, or claims to belong, to a master
        /// outside this payload.</exception>
        private void EnforceDetailOwnership(
            DataSet dataSet, FormSchema schema, string masterTableName,
            HashSet<Guid> carriedMasterRowIds, HashSet<Guid> keptMasterRowIds, HashSet<Guid> existingMasterRowIds,
            IDataFormRepository repository)
        {
            foreach (DataTable table in dataSet.Tables)
            {
                if (StringUtilities.IsEquals(table.TableName, masterTableName)) { continue; }

                // The repository writes only the tables the schema declares, and `SaveValueNormalizer` has refused one
                // that it would find under a name not matched here. Any other table has no stored rows to verify, and
                // may have no owner at all.
                var formTable = schema.Tables?.GetOrDefault(table.TableName);
                EnforceTableOwnership(table, table.Rows.Cast<DataRow>(), carriedMasterRowIds, keptMasterRowIds, ownerRequired: formTable != null, PermissionModelId);
                if (formTable != null)
                    EnforceStoredOwnership(table, table.Rows.Cast<DataRow>(), formTable, existingMasterRowIds, repository, PermissionModelId);
            }
        }

        /// <summary>
        /// Lists the detail rows the caller sent as unchanged, before a rule of the save can change them.
        /// </summary>
        /// <param name="dataSet">The DataSet about to be persisted.</param>
        /// <param name="schema">The form schema.</param>
        private static List<(FormTable FormTable, DataTable Table, List<DataRow> Rows)> UnchangedDetailRows(DataSet dataSet, FormSchema schema)
            => (schema.Tables ?? Enumerable.Empty<FormTable>())
                .Where(formTable => formTable != schema.MasterTable && dataSet.Tables.Contains(formTable.TableName))
                .Select(formTable => (FormTable: formTable, Table: dataSet.Tables[formTable.TableName]!))
                .Select(item => (item.FormTable, item.Table,
                    Rows: item.Table.Rows.Cast<DataRow>().Where(row => row.RowState == DataRowState.Unchanged).ToList()))
                .ToList();

        /// <summary>
        /// Requires the detail rows that the caller sent as unchanged, and that a rule of the save has changed
        /// since, to belong to a master row of this payload, as <see cref="EnforceDetailOwnership"/> does for the
        /// rows the caller changed.
        /// </summary>
        /// <remarks>
        /// A rule that stamps a value on every row, as the Role form does with its id, would otherwise write a row
        /// of another record that the payload lists as unchanged.
        /// </remarks>
        /// <param name="dataSet">The DataSet about to be persisted.</param>
        /// <param name="schema">The form schema.</param>
        /// <param name="unchanged">The rows <see cref="UnchangedDetailRows"/> listed.</param>
        /// <param name="repository">The repository that reads the stored owners.</param>
        /// <exception cref="ForbiddenException">A changed row belongs, or claims to belong, to a master outside
        /// this payload.</exception>
        private void EnforceChangedRowOwnership(DataSet dataSet, FormSchema schema,
            List<(FormTable FormTable, DataTable Table, List<DataRow> Rows)> unchanged, IDataFormRepository repository)
        {
            if (schema.MasterTable is not { } master) { return; }

            // A payload without the master table carries no master, so any of the rows that changed is refused.
            var masterTable = dataSet.Tables[master.TableName] ?? new DataTable();
            bool hasRowId = masterTable.Columns.Contains(SysFields.RowId);
            foreach (var (formTable, table, rows) in unchanged)
            {
                var changed = rows.Where(row => row.RowState is DataRowState.Modified or DataRowState.Deleted).ToList();
                if (changed.Count == 0) { continue; }

                EnforceTableOwnership(table, changed,
                    CollectMasterRowIds(masterTable, hasRowId, includeAdded: true),
                    CollectKeptMasterRowIds(masterTable, hasRowId), ownerRequired: true, PermissionModelId);
                EnforceStoredOwnership(table, changed, formTable,
                    CollectMasterRowIds(masterTable, hasRowId, includeAdded: false), repository, PermissionModelId);
            }
        }

        /// <summary>
        /// Verifies that every written row of one detail table names a master row this save carries.
        /// </summary>
        /// <remarks>
        /// <c>Unchanged</c> rows are skipped because the repository never writes them; one that a rule of the
        /// save changes later is checked by <see cref="EnforceChangedRowOwnership"/>. A
        /// <c>Modified</c> row is checked on both versions: the current value is where it is moving to,
        /// the original is where it is moving from, and taking a row out of someone else's record is
        /// as much a scope violation as putting one into it. A payload that leaves out the master-rowid
        /// column names no master at all.
        /// </remarks>
        /// <param name="table">The payload table.</param>
        /// <param name="rows">The rows of it to check.</param>
        /// <param name="carriedMasterRowIds">The master rowids present in this payload.</param>
        /// <param name="keptMasterRowIds">Those of them the save does not delete.</param>
        /// <param name="ownerRequired">Whether a row that names no master is refused.</param>
        /// <param name="modelId">The permission model, for the error message.</param>
        /// <exception cref="ForbiddenException">A row names no master, or one this save does not carry.</exception>
        private static void EnforceTableOwnership(
            DataTable table, IEnumerable<DataRow> rows, HashSet<Guid> carriedMasterRowIds, HashSet<Guid> keptMasterRowIds, bool ownerRequired, string modelId)
        {
            bool hasOwner = table.Columns.Contains(SysFields.MasterRowId);
            foreach (var row in rows)
            {
                foreach (var version in WrittenVersions(row.RowState))
                {
                    var owner = hasOwner ? ValueUtilities.CGuid(row[SysFields.MasterRowId, version]) : Guid.Empty;
                    if (owner == Guid.Empty && !ownerRequired) { continue; }
                    // A stored row may leave a record the save deletes, but none may be put into one.
                    var owners = version == DataRowVersion.Original ? carriedMasterRowIds : keptMasterRowIds;
                    if (!owners.Contains(owner))
                        throw DetailOutOfScope(table.TableName, modelId);
                }
            }
        }

        /// <summary>
        /// Verifies, against the database, that every detail row this save updates or deletes already
        /// belongs to an existing master row of this payload.
        /// </summary>
        /// <remarks>
        /// The stored owners are read by the rows' Original rowids, the keys the UPDATE and DELETE
        /// statements bind. A row that is no longer stored is skipped: its statement matches nothing.
        /// </remarks>
        /// <param name="table">The detail table in the payload.</param>
        /// <param name="rows">The rows of it to check.</param>
        /// <param name="formTable">The detail table's declaration.</param>
        /// <param name="existingMasterRowIds">The existing master rowids this payload carries.</param>
        /// <param name="repository">The repository that reads the stored owners.</param>
        /// <param name="modelId">The permission model, for the error message.</param>
        /// <exception cref="ForbiddenException">A stored detail row belongs to another master, or the
        /// table declares no master-rowid column to check it by.</exception>
        private static void EnforceStoredOwnership(
            DataTable table, IEnumerable<DataRow> rows, FormTable formTable, HashSet<Guid> existingMasterRowIds,
            IDataFormRepository repository, string modelId)
        {
            if (!table.Columns.Contains(SysFields.RowId)) { return; }

            var storedRowIds = rows
                .Where(row => row.RowState is DataRowState.Modified or DataRowState.Deleted)
                .Select(row => ValueUtilities.CGuid(row[SysFields.RowId, DataRowVersion.Original]))
                .Where(rowId => rowId != Guid.Empty)
                .ToList();
            if (storedRowIds.Count == 0) { return; }

            if (formTable.Fields == null || !formTable.Fields.Contains(SysFields.MasterRowId))
                throw DetailOutOfScope(table.TableName, modelId);

            var stored = repository.GetRowsByRowId(table.TableName, SysFields.MasterRowId, storedRowIds);
            if (stored.Rows.Count == 0) { return; }
            if (!stored.Columns.Contains(SysFields.MasterRowId))
                throw DetailOutOfScope(table.TableName, modelId);

            bool foreignOwner = stored.Rows.Cast<DataRow>()
                .Any(row => !existingMasterRowIds.Contains(ValueUtilities.CGuid(row[SysFields.MasterRowId])));
            if (foreignOwner)
                throw DetailOutOfScope(table.TableName, modelId);
        }

        private static ForbiddenException DetailOutOfScope(string tableName, string modelId)
            => new(PolhemMessages.PermissionDetailOutOfScope,
                "A detail row in '{0}' belongs to a record this save does not carry; " +
                "record scope on model '{1}' cannot be confirmed for it.",
                tableName, modelId);

        /// <summary>
        /// The row versions whose <see cref="SysFields.MasterRowId"/> the repository would write for
        /// a row in the supplied state.
        /// </summary>
        /// <param name="state">The row state.</param>
        private static IEnumerable<DataRowVersion> WrittenVersions(DataRowState state) => state switch
        {
            DataRowState.Added => [DataRowVersion.Default],
            DataRowState.Deleted => [DataRowVersion.Original],
            DataRowState.Modified => [DataRowVersion.Original, DataRowVersion.Default],
            _ => [],
        };
    }
}
