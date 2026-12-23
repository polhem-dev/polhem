using System.Data.Common;
using System.Globalization;

namespace Polhem.Db.Providers.Sqlite
{
    /// <summary>
    /// Tells the rows a SQLite statement changed from a count left over from an earlier statement.
    /// </summary>
    /// <remarks>
    /// The driver takes the affected-row count from <c>sqlite3_changes()</c>, which only an <c>INSERT</c>,
    /// <c>UPDATE</c> or <c>DELETE</c> sets. After any other statement (<c>CREATE</c>, <c>ALTER</c>, <c>PRAGMA</c>) it
    /// still holds the count of the last write on that connection, which a pool may have lent to unrelated work.
    /// <c>total_changes()</c> only moves when rows change, so an unmoved total means the reported count is stale.
    /// </remarks>
    internal static class SqliteAffectedRows
    {
        /// <summary>
        /// Reads how many rows the connection has changed since it was opened.
        /// </summary>
        /// <param name="connection">The open SQLite connection.</param>
        /// <param name="transaction">The connection's pending transaction, or null when it has none.</param>
        public static long ReadTotal(DbConnection connection, DbTransaction? transaction)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT total_changes()";
            command.Transaction = transaction;
            return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Returns <paramref name="reported"/>, or 0 when no row changed since <paramref name="totalBefore"/> was read.
        /// </summary>
        /// <param name="reported">The count the driver reported for the statement.</param>
        /// <param name="totalBefore">The result of <see cref="ReadTotal"/> just before the statement ran.</param>
        /// <param name="connection">The connection the statement ran on.</param>
        /// <param name="transaction">The connection's pending transaction, or null when it has none.</param>
        public static int Correct(int reported, long totalBefore, DbConnection connection, DbTransaction? transaction)
            => reported > 0 && ReadTotal(connection, transaction) == totalBefore ? 0 : reported;
    }
}
