using System.Data;

namespace Polhem.Db
{
    /// <summary>
    /// Reading a calendar day a provider reports as <see cref="DateOnly"/> (Npgsql, for a PostgreSQL <c>date</c>) into a
    /// <see cref="DateTime"/> column at midnight, as the other providers report it.
    /// </summary>
    /// <remarks>
    /// A <see cref="DataColumn"/> of <see cref="DateOnly"/> converts no value and supports no filter or aggregate, and
    /// the framework maps <see cref="Polhem.Core.Data.FieldDbType.Date"/> to <see cref="DateTime"/>, so such a column does
    /// not go over the wire. The measurements are in maintainers/adr/adr-031-calendar-day-column-semantics.md.
    /// </remarks>
    public partial class DbAccess
    {
        private static Type ToColumnType(Type providerType)
            => providerType == typeof(DateOnly) ? typeof(DateTime) : providerType;

        private static object ToColumnValue(object value)
            => value is DateOnly day ? day.ToDateTime(TimeOnly.MinValue) : value;

        private static void ConvertDateOnlyValues(object[] values)
        {
            for (int i = 0; i < values.Length; i++) { values[i] = ToColumnValue(values[i]); }
        }

        /// <summary>
        /// Replaces each <see cref="DateOnly"/> column of a table the provider typed itself.
        /// </summary>
        /// <param name="table">The table just filled from a result set, whose rows are all Unchanged.</param>
        private static void ReplaceDateOnlyColumns(DataTable table)
        {
            var columns = table.Columns.Cast<DataColumn>().Where(column => column.DataType == typeof(DateOnly)).ToList();
            if (columns.Count == 0) { return; }

            foreach (var column in columns) { ReplaceDateOnlyColumn(table, column); }

            // Writing the converted values marked the rows Modified.
            table.AcceptChanges();
        }

        private static void ReplaceDateOnlyColumn(DataTable table, DataColumn column)
        {
            string name = column.ColumnName;
            int ordinal = column.Ordinal;
            var values = table.Rows.Cast<DataRow>().Select(row => ToColumnValue(row[column])).ToList();
            var replacement = new DataColumn(name, typeof(DateTime)) { Caption = column.Caption };

            table.Columns.Remove(column);
            table.Columns.Add(replacement);
            replacement.SetOrdinal(ordinal);
            for (int i = 0; i < values.Count; i++) { table.Rows[i][replacement] = values[i]; }

            // `DataTable.Load` makes every column read-only, which would refuse the values above.
            replacement.ReadOnly = column.ReadOnly;
        }
    }
}
