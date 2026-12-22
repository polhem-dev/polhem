using System.Data;
using Polhem.Core;
using Polhem.Core.Data;

namespace Polhem.Repository
{
    /// <summary>
    /// Converts a column a provider returned in its storage form (SQLite dates as text, Oracle GUIDs as bytes) into the
    /// declared type.
    /// </summary>
    internal static class StorageColumn
    {
        /// <summary>
        /// Replaces <paramref name="column"/> with a column of the type <paramref name="declared"/> maps to, at the same
        /// position and with the converted values. The rows it writes to are left Modified.
        /// </summary>
        /// <param name="table">The table that holds the column.</param>
        /// <param name="column">The column in its storage form.</param>
        /// <param name="declared">The declared type: a date, a date and time, or a GUID.</param>
        /// <exception cref="InvalidOperationException">A date column holds text that is not a date.</exception>
        public static void Replace(DataTable table, DataColumn column, FieldDbType declared)
        {
            var name = column.ColumnName;
            var ordinal = column.Ordinal;
            var values = table.Rows.Cast<DataRow>()
                .Select(row => FromStorageForm(row[column], declared, table.TableName, name))
                .ToList();

            table.Columns.Remove(column);
            var type = DbTypeConverter.ToType(declared);
            var replacement = new DataColumn(name, type);
            // Match the DateTime columns the framework builds itself; see `DataTableExtensions.AddColumn`.
            if (type == typeof(DateTime)) { replacement.DateTimeMode = DataSetDateTime.Unspecified; }
            replacement.ApplyFieldDbType(declared);
            table.Columns.Add(replacement);
            replacement.SetOrdinal(ordinal);

            for (int i = 0; i < values.Count; i++)
                table.Rows[i][replacement] = values[i];
        }

        private static object FromStorageForm(object value, FieldDbType declared, string tableName, string columnName)
        {
            if (declared == FieldDbType.Guid)
            {
                // The byte order is the one `Guid.ToByteArray` produced on the way in (see
                // `DbCommandSpec.NormalizeParameterValue`), so the matching constructor round-trips it.
                return value is byte[] { Length: 16 } bytes ? new Guid(bytes) : DBNull.Value;
            }

            if (value is not string text || StringUtilities.IsEmpty(text)) { return DBNull.Value; }

            // WARNING: text that is not a date throws instead of reading as NULL. A value that silently
            // disappears is the failure this conversion exists to remove, and a NULL written back by a
            // later save would destroy the stored text for good.
            var instant = ValueUtilities.CDateTime(text)
                ?? throw new InvalidOperationException(
                    $"Column '{columnName}' of table '{tableName}' is declared {declared} but holds text that is not a date.");
            return DateTime.SpecifyKind(instant, DateTimeKind.Unspecified);
        }
    }
}
