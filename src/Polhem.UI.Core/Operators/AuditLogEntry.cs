using System.Data;
using System.Globalization;
using Polhem.Definition.Logging;

namespace Polhem.UI.Core.Operators
{
    /// <summary>
    /// One row of the operator console's audit log, read from the table an audit query returns. A column the log does
    /// not have leaves its property empty.
    /// </summary>
    internal sealed class AuditLogEntry
    {
        /// <summary>Gets when it happened, in the time zone of the table.</summary>
        public DateTime? Time { get; init; }

        /// <summary>Gets the company's id and name; the operators' own records have only <c>*</c>.</summary>
        public string Company { get; init; } = string.Empty;

        /// <summary>Gets the account.</summary>
        public string UserId { get; init; } = string.Empty;

        /// <summary>Gets the account's display name.</summary>
        public string UserName { get; init; } = string.Empty;

        /// <summary>Gets what a sign-in record records.</summary>
        public LoginEvent? Event { get; init; }

        /// <summary>Gets the API method, or the database id of a database anomaly.</summary>
        public string Source { get; init; } = string.Empty;

        /// <summary>Gets the operation that wrote the record, such as <c>System.Login</c>.</summary>
        public string RecordedBy { get; init; } = string.Empty;

        /// <summary>Gets why a sign-in was refused.</summary>
        public string FailReason { get; init; } = string.Empty;

        /// <summary>Gets the kind of anomaly.</summary>
        public AnomalyKind Kind { get; init; }

        /// <summary>Gets how long the operation took, in milliseconds.</summary>
        public string ElapsedMs { get; init; } = string.Empty;

        /// <summary>Gets the threshold the operation exceeded, in milliseconds.</summary>
        public string ThresholdMs { get; init; } = string.Empty;

        /// <summary>Gets the exception type.</summary>
        public string ErrorType { get; init; } = string.Empty;

        /// <summary>Gets the exception message.</summary>
        public string ErrorMessage { get; init; } = string.Empty;

        /// <summary>Gets the SQL template of a database anomaly, which holds no parameter values.</summary>
        public string Command { get; init; } = string.Empty;

        /// <summary>Gets how many rows a database command affected.</summary>
        public string AffectedRows { get; init; } = string.Empty;

        /// <summary>Gets how many rows a database command returned.</summary>
        public string ResultRows { get; init; } = string.Empty;

        /// <summary>Reads every row of <paramref name="table"/>, in its order.</summary>
        /// <param name="table">The table of an audit query, or <c>null</c>.</param>
        /// <returns>The entries.</returns>
        public static IReadOnlyList<AuditLogEntry> Read(DataTable? table)
            => table is null ? [] : [.. table.Rows.Cast<DataRow>().Select(Read)];

        private static AuditLogEntry Read(DataRow row)
        {
            var source = Text(row, "method");
            return new AuditLogEntry
            {
                Time = Value(row, "log_time") is DateTime time ? time : null,
                Company = CompanyOf(Text(row, "company_id"), Text(row, "company_name")),
                UserId = Text(row, "user_id"),
                UserName = Text(row, "user_name"),
                Event = Number(row, "event") is { } loginEvent ? (LoginEvent)loginEvent : null,
                Source = source.Length > 0 ? source : Text(row, "database_id"),
                RecordedBy = Text(row, "source"),
                FailReason = Text(row, "fail_reason"),
                Kind = (AnomalyKind)(Number(row, "anomaly_kind") ?? 0),
                ElapsedMs = Text(row, "elapsed_ms"),
                ThresholdMs = Text(row, "threshold_ms"),
                ErrorType = Text(row, "error_type"),
                ErrorMessage = Text(row, "error_message"),
                Command = Text(row, "command"),
                AffectedRows = Text(row, "affected_rows"),
                ResultRows = Text(row, "result_rows"),
            };
        }

        // An operator's record carries the placeholder as both the id and the name.
        private static string CompanyOf(string id, string name)
            => string.Equals(id, name, StringComparison.Ordinal) ? id : $"{id} {name}".Trim();

        private static object? Value(DataRow row, string column)
            => row.Table.Columns.Contains(column) && row[column] is not DBNull ? row[column] : null;

        private static string Text(DataRow row, string column)
            => Convert.ToString(Value(row, column), CultureInfo.CurrentCulture) ?? string.Empty;

        // The providers return an integer column as different numeric types.
        private static int? Number(DataRow row, string column)
            => Value(row, column) is { } value ? Convert.ToInt32(value, CultureInfo.InvariantCulture) : null;
    }
}
