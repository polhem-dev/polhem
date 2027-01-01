using System.Globalization;
using Polhem.Definition.Identity;
using Polhem.Definition.Logging;
using Polhem.Definition.Security;

namespace Polhem.UI.Core.Operators
{
    /// <summary>
    /// The rules of the operator console that every shell shares: which days a filter covers, when a key expires, and
    /// which change of a key puts the API key gate in force or takes it out.
    /// </summary>
    /// <remarks>
    /// The console sends its dates in requests, which the connector does not convert, so the user's calendar days are
    /// moved to UTC here. The rows of an audit query arrive already converted; the times of an
    /// <see cref="ApiKeySummary"/> do not.
    /// </remarks>
    internal static class OperatorConsoleRules
    {
        /// <summary>How many rows a page of the audit log shows.</summary>
        public const int AuditPageSize = 50;

        /// <summary>How many days before today the audit log starts with.</summary>
        public const int DefaultPeriodDays = 30;

        /// <summary>The events the sign-in log filters by.</summary>
        public static readonly IReadOnlyList<LoginEvent> LoginEvents = Enum.GetValues<LoginEvent>();

        private static readonly AnomalyKind[] s_apiKinds =
            [AnomalyKind.Error, AnomalyKind.Timeout, AnomalyKind.Slow, AnomalyKind.Unauthorized, AnomalyKind.Replay];

        private static readonly AnomalyKind[] s_databaseKinds =
            [AnomalyKind.Error, AnomalyKind.Timeout, AnomalyKind.Slow, AnomalyKind.LargeAffected, AnomalyKind.LargeResult];

        /// <summary>Returns the kinds of anomaly a log records.</summary>
        /// <param name="view">The log.</param>
        /// <returns>The kinds, empty for the sign-in log.</returns>
        public static IReadOnlyList<AnomalyKind> AnomalyKinds(AuditLogView view) => view switch
        {
            AuditLogView.ApiAnomaly => s_apiKinds,
            AuditLogView.DatabaseAnomaly => s_databaseKinds,
            _ => [],
        };

        /// <summary>Returns whether a key's id or name contains the search text, ignoring case.</summary>
        /// <param name="key">The key.</param>
        /// <param name="search">The search text; blank matches every key.</param>
        /// <returns><see langword="true"/> when it matches.</returns>
        public static bool Matches(ApiKeySummary key, string? search) => Matches(key.SysId, key.SysName, search);

        /// <summary>Returns whether a company's id or name contains the search text, ignoring case.</summary>
        /// <param name="company">The company.</param>
        /// <param name="search">The search text; blank matches every company.</param>
        /// <returns><see langword="true"/> when it matches.</returns>
        public static bool Matches(CompanySummary company, string? search) => Matches(company.CompanyId, company.CompanyName, search);

        /// <summary>Returns whether a tenant's id or name contains the search text, ignoring case.</summary>
        /// <param name="tenant">The tenant.</param>
        /// <param name="search">The search text; blank matches every tenant.</param>
        /// <returns><see langword="true"/> when it matches.</returns>
        public static bool Matches(TenantSummary tenant, string? search) => Matches(tenant.TenantId, tenant.TenantName, search);

        private static bool Matches(string id, string name, string? search)
        {
            var text = search?.Trim() ?? string.Empty;
            return text.Length == 0
                || id.Contains(text, StringComparison.OrdinalIgnoreCase)
                || name.Contains(text, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Returns whether disabling a key leaves none enabled, which takes the server's API key gate out of force.
        /// </summary>
        /// <param name="keys">Every issued key.</param>
        /// <param name="sysId">The key to disable.</param>
        /// <returns><see langword="true"/> when it is the last enabled key.</returns>
        /// <remarks>An expired key counts as enabled, as it does on the server.</remarks>
        public static bool IsLastEnabled(IEnumerable<ApiKeySummary> keys, string sysId)
        {
            var enabled = keys.Where(k => k.Enabled).ToList();
            return enabled.Count == 1 && string.Equals(enabled[0].SysId, sysId, StringComparison.Ordinal);
        }

        /// <summary>
        /// Returns whether no key is enabled, so that issuing or enabling one puts the server's API key gate in force.
        /// </summary>
        /// <param name="keys">Every issued key.</param>
        /// <returns><see langword="true"/> when no key is enabled.</returns>
        /// <remarks>An expired key counts as enabled, as it does on the server.</remarks>
        public static bool HasNoneEnabled(IEnumerable<ApiKeySummary> keys) => !keys.Any(k => k.Enabled);

        /// <summary>The last day a date input accepts. Without a limit a browser takes a year of six digits.</summary>
        public const string MaxDay = "9999-12-31";

        /// <summary>Parses the value of a date input.</summary>
        /// <param name="text">The text, <c>yyyy-MM-dd</c>, or empty.</param>
        /// <param name="day">The day, or <c>null</c> when the input is empty.</param>
        /// <returns>
        /// <see langword="false"/> when the text is neither empty nor a day. A caller must not take it for an empty input:
        /// an API key with no expiry never expires.
        /// </returns>
        public static bool TryParseDay(string? text, out DateOnly? day)
        {
            day = null;
            if (string.IsNullOrEmpty(text)) { return true; }
            if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)) { return false; }
            day = value;
            return true;
        }

        /// <summary>Formats a day as the value of a date input.</summary>
        /// <param name="day">The day.</param>
        /// <returns>The text, empty for <c>null</c>.</returns>
        public static string FormatDay(DateOnly? day)
            => day?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;

        /// <summary>Returns the first instant of a day, for the inclusive lower bound of a filter.</summary>
        /// <param name="day">The day in the user's calendar.</param>
        /// <param name="timeZoneId">The user's time zone; blank means UTC.</param>
        /// <returns>The UTC instant.</returns>
        public static DateTime StartOfDayUtc(DateOnly day, string? timeZoneId)
        {
            var start = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
            if (string.IsNullOrWhiteSpace(timeZoneId)) { return DateTime.SpecifyKind(start, DateTimeKind.Utc); }

            var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            // A zone whose clocks go forward at midnight has no such time that day; the day starts when the gap ends.
            while (zone.IsInvalidTime(start)) { start = start.AddMinutes(15); }
            // Where the clocks go back at midnight that time happens twice, and the day starts at the first, whose offset is
            // the larger. The conversion alone would take the second.
            return zone.IsAmbiguousTime(start)
                ? DateTime.SpecifyKind(start - zone.GetAmbiguousTimeOffsets(start).Max(), DateTimeKind.Utc)
                : TimeZoneInfo.ConvertTimeToUtc(start, zone);
        }

        /// <summary>Returns the last instant of a day, for the inclusive upper bound of a filter.</summary>
        /// <param name="day">The day in the user's calendar.</param>
        /// <param name="timeZoneId">The user's time zone; blank means UTC.</param>
        /// <returns>The UTC instant.</returns>
        public static DateTime EndOfDayUtc(DateOnly day, string? timeZoneId)
            => EndOfDayUtc(day, timeZoneId, TimeSpan.FromMicroseconds(1));

        /// <summary>Returns when a key valid through a day expires.</summary>
        /// <param name="day">The last day the key is valid, in the user's calendar.</param>
        /// <param name="timeZoneId">The user's time zone; blank means UTC.</param>
        /// <returns>The UTC instant, a whole second, so no database rounds it into the next day.</returns>
        public static DateTime ExpiryUtc(DateOnly day, string? timeZoneId)
            => EndOfDayUtc(day, timeZoneId, TimeSpan.FromSeconds(1));

        // The last day a date input can hold has no next day.
        private static DateTime EndOfDayUtc(DateOnly day, string? timeZoneId, TimeSpan before)
            => day == DateOnly.MaxValue
                ? DateTime.SpecifyKind(day.ToDateTime(new TimeOnly(23, 59, 59)), DateTimeKind.Utc)
                : StartOfDayUtc(day.AddDays(1), timeZoneId) - before;

        /// <summary>Formats an instant to the minute in the user's time.</summary>
        /// <param name="utc">The instant in UTC.</param>
        /// <param name="timeZoneId">The user's time zone; blank means UTC.</param>
        /// <returns>The text, <c>yyyy-MM-dd HH:mm</c>.</returns>
        public static string FormatMinute(DateTime utc, string? timeZoneId)
            => ToUserTime(utc, timeZoneId).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        /// <summary>Returns the user's calendar day of an instant.</summary>
        /// <param name="utc">The instant in UTC.</param>
        /// <param name="timeZoneId">The user's time zone; blank means UTC.</param>
        /// <returns>The day, or <c>null</c> for no instant.</returns>
        public static DateOnly? ToDay(DateTime? utc, string? timeZoneId)
        {
            return utc is { } value ? DateOnly.FromDateTime(ToUserTime(value, timeZoneId)) : null;
        }

        private static DateTime ToUserTime(DateTime utc, string? timeZoneId)
        {
            // The codecs and the databases disagree about the kind of the same value, and it is UTC on all of them.
            var instant = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
            return string.IsNullOrWhiteSpace(timeZoneId)
                ? instant
                : TimeZoneInfo.ConvertTimeFromUtc(instant, TimeZoneInfo.FindSystemTimeZoneById(timeZoneId));
        }
    }
}
