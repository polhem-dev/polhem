using Polhem.Definition.Logging;

namespace Polhem.UI.Core.Operators
{
    /// <summary>The filters of one search of the operator console's audit log, which every page of it keeps.</summary>
    /// <param name="FromUtc">The inclusive lower bound, or <c>null</c>.</param>
    /// <param name="ToUtc">The inclusive upper bound, or <c>null</c>.</param>
    /// <param name="CompanyId">The company; empty for all.</param>
    /// <param name="UserId">The account; empty for all.</param>
    /// <param name="Event">The sign-in event, or <c>null</c> for all.</param>
    /// <param name="Kind">The kind of anomaly, or <c>null</c> for all.</param>
    internal sealed record OperatorAuditQuery(DateTime? FromUtc, DateTime? ToUtc, string CompanyId, string UserId,
        LoginEvent? Event, AnomalyKind? Kind)
    {
        /// <summary>Builds the query from what the user entered.</summary>
        /// <param name="view">The log.</param>
        /// <param name="from">The first day in the user's calendar, or <c>null</c>.</param>
        /// <param name="to">The last day in the user's calendar, or <c>null</c>.</param>
        /// <param name="companyId">The company; empty for all.</param>
        /// <param name="userId">The account; empty for all.</param>
        /// <param name="kind">The name of the event or kind of anomaly; empty for all.</param>
        /// <param name="timeZoneId">The user's time zone; blank means UTC.</param>
        /// <returns>The query.</returns>
        public static OperatorAuditQuery Create(AuditLogView view, DateOnly? from, DateOnly? to, string companyId, string userId,
            string kind, string? timeZoneId) => new(
                from is { } first ? OperatorConsoleRules.StartOfDayUtc(first, timeZoneId) : null,
                to is { } last ? OperatorConsoleRules.EndOfDayUtc(last, timeZoneId) : null,
                companyId,
                userId.Trim(),
                view == AuditLogView.SignIn && Enum.TryParse<LoginEvent>(kind, out var loginEvent) ? loginEvent : null,
                view != AuditLogView.SignIn && Enum.TryParse<AnomalyKind>(kind, out var anomaly) ? anomaly : null);
    }
}
