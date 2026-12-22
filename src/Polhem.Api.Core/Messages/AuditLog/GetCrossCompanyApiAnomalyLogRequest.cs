using Polhem.Api.Contracts.AuditLog;
using Polhem.Definition.Logging;
using Polhem.Definition.Paging;

namespace Polhem.Api.Core.Messages.AuditLog
{
    /// <summary>
    /// API request for the cross-company API-anomaly list operation.
    /// </summary>
    public sealed class GetCrossCompanyApiAnomalyLogRequest : ApiRequest, IGetCrossCompanyApiAnomalyLogRequest
    {
        /// <summary>Gets or sets the inclusive lower bound on the event time (UTC); <c>null</c> means no lower bound.</summary>
        public DateTime? FromUtc { get; set; }

        /// <summary>Gets or sets the inclusive upper bound on the event time (UTC); <c>null</c> means no upper bound.</summary>
        public DateTime? ToUtc { get; set; }

        /// <summary>Gets or sets the company filter; the operator placeholder <c>*</c> selects the entries of deployment operators; <c>null</c> or empty means every company.</summary>
        public string? CompanyId { get; set; }

        /// <summary>Gets or sets the acting account's login id filter; <c>null</c> means any account.</summary>
        public string? UserId { get; set; }

        /// <summary>Gets or sets the anomaly-kind filter; <c>null</c> means any.</summary>
        public AnomalyKind? Kind { get; set; }

        /// <summary>Gets or sets the paging request; <c>null</c> applies the server default page.</summary>
        public PagingOptions? Paging { get; set; }
    }
}
