using Polhem.Api.Core.Messages.AuditLog;
using Polhem.Definition;
using Polhem.JsonRpc.Payload;

namespace Polhem.Api.Client.Connectors
{
    /// <summary>
    /// Audit-log API service connector (<c>AuditLog</c> axis): read-only queries over the
    /// <c>st_log_*</c> audit tables.
    /// </summary>
    public class AuditLogApiConnector : ApiConnector
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="AuditLogApiConnector"/> class.
        /// </summary>
        /// <param name="client">The client whose connection and signed-in identity this connector calls with.</param>
        /// <remarks>
        /// <see cref="PolhemApiClient.AuditLog"/> is the instance most callers want. Construct one only to derive a
        /// connector that exposes a host's own audit-log actions.
        /// </remarks>
        public AuditLogApiConnector(PolhemApiClient client) : base(client)
        {
        }

        /// <summary>
        /// Asynchronously executes an API method on the <c>AuditLog</c> business object.
        /// </summary>
        /// <param name="action">The action name to execute.</param>
        /// <param name="value">The input parameter for the action.</param>
        /// <param name="format">The payload encoding format for transmission.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>
        /// Protected: every framework action on <c>AuditLog</c> has a typed method on this connector. A host
        /// that adds actions to its own audit-log business object exposes them from a subclass.
        /// </remarks>
        protected async Task<T> ExecuteAsync<T>(string action, object value, PayloadFormat format = PayloadFormat.Encrypted,
            CancellationToken cancellationToken = default)
        {
            return await base.ExecuteAsync<T>(SysProgIds.AuditLog, action, value, format, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously gets a filtered, paged list of <c>st_log_change</c> event headers across records
        /// (e.g. a form's changes over a period, a user's changes over a period, or one record's history via
        /// <c>ProgId</c> + <c>RowKey</c>). Fetch a single event's before/after detail with
        /// <see cref="GetChangeDetailAsync"/>.
        /// </summary>
        /// <param name="request">The change-log list request (typed filter + optional paging).</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<AuditLogListResponse> GetChangeLogAsync(GetChangeLogRequest request, CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync<AuditLogListResponse>(AuditLogActions.GetChangeLog, request, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously gets one change event's restored field-level before/after detail, by its log
        /// row id (<c>st_log_change.sys_rowid</c>).
        /// </summary>
        /// <param name="request">The change-detail request, carrying the change event's log row id.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<GetChangeDetailResponse> GetChangeDetailAsync(GetChangeDetailRequest request,
            CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync<GetChangeDetailResponse>(AuditLogActions.GetChangeDetail, request, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously gets a filtered, paged list of <c>st_log_login</c> event headers.
        /// </summary>
        /// <param name="request">The login-log list request (typed filter + optional paging).</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<AuditLogListResponse> GetLoginLogAsync(GetLoginLogRequest request, CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync<AuditLogListResponse>(AuditLogActions.GetLoginLog, request, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously gets a filtered, paged list of <c>st_log_access</c> record-view headers.
        /// </summary>
        /// <param name="request">The access-log list request (typed filter + optional paging).</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<AuditLogListResponse> GetAccessLogAsync(GetAccessLogRequest request, CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync<AuditLogListResponse>(AuditLogActions.GetAccessLog, request, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously gets a filtered, paged list of <c>st_log_anomaly_api</c> API-anomaly headers.
        /// </summary>
        /// <param name="request">The API-anomaly list request (typed filter + optional paging).</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<AuditLogListResponse> GetApiAnomalyLogAsync(GetApiAnomalyLogRequest request, CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync<AuditLogListResponse>(AuditLogActions.GetApiAnomalyLog, request, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously gets a filtered, paged list of <c>st_log_anomaly_db</c> DB-anomaly headers.
        /// </summary>
        /// <param name="request">The DB-anomaly list request (typed filter + optional paging).</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<AuditLogListResponse> GetDbAnomalyLogAsync(GetDbAnomalyLogRequest request, CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync<AuditLogListResponse>(AuditLogActions.GetDbAnomalyLog, request, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously gets API-anomaly counts grouped by anomaly kind (monitoring summary).
        /// </summary>
        /// <param name="request">The summary request (optional time window).</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<AuditLogAggregateResponse> GetApiAnomalySummaryAsync(GetApiAnomalySummaryRequest request, CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync<AuditLogAggregateResponse>(AuditLogActions.GetApiAnomalySummary, request, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously gets DB-anomaly counts grouped by anomaly kind (monitoring summary).
        /// </summary>
        /// <param name="request">The summary request (optional time window).</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<AuditLogAggregateResponse> GetDbAnomalySummaryAsync(GetDbAnomalySummaryRequest request, CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync<AuditLogAggregateResponse>(AuditLogActions.GetDbAnomalySummary, request, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously gets the top API methods by anomaly count (monitoring hot-spots).
        /// </summary>
        /// <param name="request">The top-N request (optional time window + <c>TopN</c>).</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        public virtual async Task<AuditLogAggregateResponse> GetTopApiMethodsAsync(GetTopApiMethodsRequest request, CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync<AuditLogAggregateResponse>(AuditLogActions.GetTopApiMethods, request, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously gets a filtered, paged list of <c>st_log_login</c> event headers of every company.
        /// </summary>
        /// <param name="request">The list request (typed filter + optional paging).</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>
        /// Only a deployment operator's session may call it (<see cref="SystemApiConnector.OperatorLoginAsync"/>). A
        /// company's own sign-in log is read with <see cref="GetLoginLogAsync"/>.
        /// </remarks>
        public virtual async Task<AuditLogListResponse> GetCrossCompanyLoginLogAsync(GetCrossCompanyLoginLogRequest request,
            CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync<AuditLogListResponse>(AuditLogActions.GetCrossCompanyLoginLog, request, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously gets a filtered, paged list of <c>st_log_anomaly_api</c> API-anomaly headers of every company.
        /// </summary>
        /// <param name="request">The list request (typed filter + optional paging).</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>
        /// Only a deployment operator's session may call it. A company's own anomalies are read with
        /// <see cref="GetApiAnomalyLogAsync"/>.
        /// </remarks>
        public virtual async Task<AuditLogListResponse> GetCrossCompanyApiAnomalyLogAsync(GetCrossCompanyApiAnomalyLogRequest request,
            CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync<AuditLogListResponse>(AuditLogActions.GetCrossCompanyApiAnomalyLog, request, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously gets the companies whose logs a deployment operator can read, enabled and disabled alike.
        /// </summary>
        /// <param name="request">The request; carries no criteria.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>Only a deployment operator's session may call it.</remarks>
        public virtual async Task<GetAuditCompaniesResponse> GetAuditCompaniesAsync(GetAuditCompaniesRequest request,
            CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync<GetAuditCompaniesResponse>(AuditLogActions.GetAuditCompanies, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }
}
