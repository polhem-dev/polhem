using System.Data;
using Polhem.Core;
using Polhem.Core.Data;
using Polhem.Core.Exceptions;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Forms;

namespace Polhem.Repository.Abstractions.Form
{
    /// <summary>
    /// Gives every column of a data set about to be saved the type its field declares, and refuses a value that cannot
    /// be read as that type.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The payload of a save chooses its own column types. A provider with typed columns refuses a value of another type,
    /// but SQLite stores it as it stands, and the next read of the table then fails for everyone. A form business object
    /// calls this before its rules read the data set, and the form repository before it writes, which also covers what a
    /// plugin or a custom business object wrote.
    /// </para>
    /// <para>
    /// A value that can be read as the declared type is converted, whatever type carried it: <c>"12.5"</c> in a decimal
    /// field, or 16 bytes in a <see cref="Guid"/> field. Blank text takes the value of an empty field, or a null in a new row
    /// whose field has a default expression, so the expression fills it. Every value is
    /// converted before any is replaced, so a refused save leaves the data set as it was.
    /// </para>
    /// <para>
    /// A time of day is text in every database, and a <see cref="Guid"/> is text on SQLite. The database compares both as
    /// text, so one written in another spelling would no longer be found; it is rewritten in the standard form, or refused
    /// when it cannot be read. A modified row keeps text of another form only when the database already holds it, so such a
    /// value stored before this check does not stop an edit of another field.
    /// </para>
    /// </remarks>
    public static class SaveValueNormalizer
    {
        /// <summary>
        /// Normalizes the values of the tables and fields the schema declares.
        /// </summary>
        /// <param name="schema">The form schema.</param>
        /// <param name="dataSet">The data set about to be saved; changed in place.</param>
        /// <param name="repository">The repository that reads what the database holds.</param>
        /// <param name="keepGuidText">Whether a <see cref="Guid"/> field sent as text stays text. Pass <c>false</c> only
        /// right before a write to a database with a GUID type of its own.</param>
        /// <exception cref="InvalidRequestValueException">A value cannot be read as the type its field declares.</exception>
        public static void Normalize(FormSchema schema, DataSet dataSet, IDataFormRepository repository, bool keepGuidText)
        {
            ArgumentNullException.ThrowIfNull(schema);
            ArgumentNullException.ThrowIfNull(dataSet);
            ArgumentNullException.ThrowIfNull(repository);
            if (schema.Tables is null) { return; }

            var changes = new List<Action>();
            foreach (var formTable in schema.Tables)
            {
                if (formTable.Fields is null || dataSet.Tables[formTable.TableName] is not { } table) { continue; }
                // WARNING: a data set finds a table by a culture comparison that ignores more than case, such as
                // full-width letters and zero-width characters. The checks of a save match names by ordinal, so a table
                // of such a name would be written unchecked.
                if (!StringUtilities.IsEquals(table.TableName, formTable.TableName))
                    throw new InvalidRequestValueException($"A table of the data set is not named exactly '{formTable.TableName}'.");

                PlanTable(table, formTable.Fields, repository, keepGuidText, changes);
            }
            foreach (var change in changes) { change(); }
        }

        private static void PlanTable(DataTable table, FormFieldCollection fields, IDataFormRepository repository,
            bool keepGuidText, List<Action> changes)
        {
            foreach (var field in fields)
            {
                if (field.Type != FieldType.DbField || field.DbType == FieldDbType.AutoIncrement) { continue; }
                if (table.Columns[field.FieldName] is not { } column) { continue; }
                if (!StringUtilities.IsEquals(column.ColumnName, field.FieldName))
                    throw new InvalidRequestValueException($"A column of the data set is not named exactly '{field.FieldName}'.");
                PlanColumn(table, column, field, repository, keepGuidText, changes);
            }
        }

        private static void PlanColumn(DataTable table, DataColumn column, FormField field, IDataFormRepository repository,
            bool keepGuidText, List<Action> changes)
        {
            bool isText = column.DataType == typeof(string);
            if (isText && (field.DbType == FieldDbType.Time || (field.DbType == FieldDbType.Guid && keepGuidText)))
                PlanText(table, column, field, repository, changes);
            else if (column.DataType != DbTypeConverter.ToType(field.DbType))
                PlanReplacement(table, column, field, changes);
        }

        // The message names the field the schema declares and its type, never the value.
        private static InvalidRequestValueException Refuse(FormField field)
            => new($"The value of the field '{field.FieldName}' is not a valid {field.DbType}.");

        private static void PlanText(DataTable table, DataColumn column, FormField field, IDataFormRepository repository, List<Action> changes)
        {
            // A column with an expression computes its own value and rejects a write.
            if (column.Expression.Length > 0) { return; }

            var pending = NonStandardText(table, column, field);
            if (pending.Count == 0) { return; }

            // The standard form can be longer than the payload's column allows, or the same as another row's.
            changes.Add(() =>
            {
                RemoveConstraints(table, column);
                column.ReadOnly = false;
                column.MaxLength = -1;
            });
            var stored = ReadStoredText(table, column, pending.Select(item => item.Row), repository);
            foreach (var (row, text, standard) in pending)
            {
                if (OriginalRowId(row) is { } rowId && stored.TryGetValue(rowId, out var storedText)
                    && string.Equals(text, storedText, StringComparison.Ordinal))
                {
                    continue;
                }
                if (standard is null) { throw Refuse(field); }
                changes.Add(() => row[column] = standard);
            }
        }

        // The written values that are not in the standard form, each with that form, or null when it cannot be read.
        private static List<(DataRow Row, string Text, string? Standard)> NonStandardText(DataTable table, DataColumn column, FormField field)
        {
            var found = new List<(DataRow Row, string Text, string? Standard)>();
            foreach (DataRow row in table.Rows)
            {
                foreach (var version in Versions(row))
                {
                    if (row[column, version] is not string text) { continue; }
                    string? standard = StandardText(text, field.DbType);
                    if (IsWritten(row, version))
                    {
                        if (!string.Equals(text, standard, StringComparison.OrdinalIgnoreCase)) { found.Add((row, text, standard)); }
                    }
                    else if (standard is null && IsKey(field))
                    {
                        // Not written, but it decides which row the save reaches.
                        throw Refuse(field);
                    }
                }
            }
            return found;
        }

        private static string? StandardText(string text, FieldDbType declared)
            => string.IsNullOrWhiteSpace(text) ? string.Empty : SaveValueConverter.Convert(text, declared)?.ToString();

        private static bool IsKey(FormField field)
            => StringUtilities.IsEquals(field.FieldName, SysFields.RowId) || StringUtilities.IsEquals(field.FieldName, SysFields.MasterRowId);

        // IMPORTANT: the values are read from the database. A row's original version is the caller's word as well, and the
        // UPDATE writes every column, so comparing the two versions would let any text through.
        private static Dictionary<Guid, string> ReadStoredText(DataTable table, DataColumn column, IEnumerable<DataRow> rows,
            IDataFormRepository repository)
        {
            var values = new Dictionary<Guid, string>();
            var rowIds = rows.Select(OriginalRowId).OfType<Guid>().Distinct().ToList();
            if (rowIds.Count == 0) { return values; }

            using var stored = repository.GetRowsByRowId(table.TableName, column.ColumnName, rowIds);
            foreach (DataRow row in stored.Rows)
            {
                if (row[column.ColumnName] is string text) { values[ValueUtilities.CGuid(row[SysFields.RowId])] = text; }
            }
            return values;
        }

        private static Guid? OriginalRowId(DataRow row)
            => row.RowState == DataRowState.Modified && row.Table.Columns.Contains(SysFields.RowId)
                && SaveValueConverter.Convert(row[SysFields.RowId, DataRowVersion.Original], FieldDbType.Guid) is Guid rowId
                ? rowId
                : null;

        private static void PlanReplacement(DataTable table, DataColumn column, FormField field, List<Action> changes)
        {
            var converted = table.Rows.Cast<DataRow>()
                .Select(row => (Row: row, Values: ConvertVersions(row, column, field)))
                .ToList();

            changes.Add(() =>
            {
                RemoveConstraints(table, column);
                ReplaceColumn(table, column, field, converted);
            });
        }

        // The save reads none of them, and a column that one of them names cannot be removed.
        private static void RemoveConstraints(DataTable table, DataColumn column)
        {
            if (table.DataSet is { } dataSet)
            {
                foreach (var relation in dataSet.Relations.Cast<DataRelation>()
                    .Where(relation => relation.ParentColumns.Contains(column) || relation.ChildColumns.Contains(column)).ToList())
                {
                    dataSet.Relations.Remove(relation);
                }
                foreach (var constraint in dataSet.Tables.Cast<DataTable>()
                    .SelectMany(owner => owner.Constraints.OfType<ForeignKeyConstraint>())
                    .Where(constraint => constraint.Columns.Contains(column) || constraint.RelatedColumns.Contains(column)).ToList())
                {
                    constraint.Table!.Constraints.Remove(constraint);
                }
            }
            if (table.PrimaryKey.Contains(column)) { table.PrimaryKey = []; }
            foreach (var constraint in table.Constraints.OfType<UniqueConstraint>()
                .Where(constraint => constraint.Columns.Contains(column)).ToList())
            {
                table.Constraints.Remove(constraint);
            }
        }

        // A column's type cannot change once the table has rows, so a new column takes its place.
        private static void ReplaceColumn(DataTable table, DataColumn column, FormField field,
            List<(DataRow Row, (object Original, object Current) Values)> converted)
        {
            string name = column.ColumnName;
            int ordinal = column.Ordinal;
            var replacement = new DataColumn($"{name}_{Guid.NewGuid():N}", DbTypeConverter.ToType(field.DbType)) { Caption = column.Caption };
            // Match the DateTime columns the framework builds itself; see `DataTableExtensions.AddColumn`.
            if (replacement.DataType == typeof(DateTime)) { replacement.DateTimeMode = DataSetDateTime.Unspecified; }
            // Rows a rule adds later take the default the column had.
            if (SaveValueConverter.Convert(column.DefaultValue, field.DbType) is { } defaultValue) { replacement.DefaultValue = defaultValue; }
            replacement.ApplyFieldDbType(field.DbType);
            table.Columns.Add(replacement);

            foreach (var (row, values) in converted) { WriteVersions(row, replacement, values.Original, values.Current); }

            table.Columns.Remove(column);
            replacement.ColumnName = name;
            replacement.SetOrdinal(ordinal);
        }

        private static (object Original, object Current) ConvertVersions(DataRow row, DataColumn column, FormField field)
        {
            object original = DBNull.Value;
            object current = DBNull.Value;
            foreach (var version in Versions(row))
            {
                object source = row[column, version];
                var value = row.RowState == DataRowState.Added && field.DefaultValueExpression.Length > 0
                    && source is string text && string.IsNullOrWhiteSpace(text)
                    ? DBNull.Value
                    : SaveValueConverter.Convert(source, field.DbType);
                // An original or unchanged value is not written, so one that cannot be read becomes a null. As a key, a
                // null reaches no stored row.
                if (value is null && IsWritten(row, version)) { throw Refuse(field); }
                if (version == DataRowVersion.Original) { original = value ?? DBNull.Value; }
                else { current = value ?? DBNull.Value; }
            }
            return (original, current);
        }

        private static void WriteVersions(DataRow row, DataColumn column, object original, object current)
        {
            switch (row.RowState)
            {
                case DataRowState.Added:
                    row[column] = current;
                    break;
                case DataRowState.Unchanged:
                    row[column] = current;
                    row.AcceptChanges();
                    break;
                case DataRowState.Modified:
                    row.RewriteVersions((candidate, version, value) =>
                    {
                        if (candidate != column) { return value; }
                        return version == DataRowVersion.Original ? original : current;
                    });
                    break;
                case DataRowState.Deleted:
                    row.RejectChanges();
                    row[column] = original;
                    row.AcceptChanges();
                    row.Delete();
                    break;
            }
        }

        private static DataRowVersion[] Versions(DataRow row) => row.RowState switch
        {
            DataRowState.Added or DataRowState.Unchanged => [DataRowVersion.Current],
            DataRowState.Modified => [DataRowVersion.Original, DataRowVersion.Current],
            DataRowState.Deleted => [DataRowVersion.Original],
            _ => [],
        };

        private static bool IsWritten(DataRow row, DataRowVersion version)
            => version == DataRowVersion.Current && row.RowState is (DataRowState.Added or DataRowState.Modified);
    }
}
