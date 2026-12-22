using Polhem.Definition.Logging;
using Polhem.Definition.Paging;

namespace Polhem.Api.Contracts.AuditLog
{
    /// <summary>
    /// Contract interface for the cross-company API-anomaly list request (typed, AND-combined filter over
    /// <c>st_log_anomaly_api</c> headers). All filter fields are optional; it is open to deployment operators only.
    /// </summary>
    public interface IGetCrossCompanyApiAnomalyLogRequest
    {
        /// <summary>Gets the inclusive lower bound on the event time (UTC); <c>null</c> means no lower bound.</summary>
        DateTime? FromUtc { get; }

        /// <summary>Gets the inclusive upper bound on the event time (UTC); <c>null</c> means no upper bound.</summary>
        DateTime? ToUtc { get; }

        /// <summary>Gets the company filter; the operator placeholder <c>*</c> selects the entries of deployment operators; <c>null</c> or empty means every company.</summary>
        string? CompanyId { get; }

        /// <summary>Gets the acting account's login id filter; <c>null</c> means any account.</summary>
        string? UserId { get; }

        /// <summary>Gets the anomaly-kind filter; <c>null</c> means any.</summary>
        AnomalyKind? Kind { get; }

        /// <summary>Gets the paging request; <c>null</c> applies the server default page.</summary>
        PagingOptions? Paging { get; }
    }
}
