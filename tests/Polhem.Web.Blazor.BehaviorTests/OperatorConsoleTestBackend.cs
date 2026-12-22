using System.Data;
using Polhem.Api.Core.Messages.AuditLog;
using Polhem.Api.Core.Messages.System;
using Polhem.Core.Exceptions;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Definition.Logging;
using Polhem.Definition.Paging;
using Polhem.Definition.Security;

namespace Polhem.Web.Blazor.BehaviorTests
{
    /// <summary>
    /// Adds what the operator console calls to a <see cref="ShellTestBackend"/>: a list of API keys that changes with the
    /// commands, and the audit logs, whose requests are recorded.
    /// </summary>
    public sealed class OperatorConsoleTestBackend
    {
        /// <summary>The complete key the server issues.</summary>
        public const string IssuedKey = "pk_new-key_the-secret";

        /// <summary>The password the server accepts as the current one.</summary>
        public const string CurrentPassword = "old-secret";

        /// <summary>Initializes a new instance of <see cref="OperatorConsoleTestBackend"/>.</summary>
        /// <param name="shell">The backend that signs the operator in.</param>
        public OperatorConsoleTestBackend(ShellTestBackend shell)
        {
            shell.Server
                .On<ListApiKeysRequest>($"{SysProgIds.System}.{SystemActions.ListApiKeys}", _ => new ListApiKeysResponse { ApiKeys = [.. Keys] })
                .On<SetApiKeyEnabledRequest>($"{SysProgIds.System}.{SystemActions.SetApiKeyEnabled}", request =>
                {
                    Keys.Single(k => k.SysId == request.SysId).Enabled = request.Enabled;
                    return new SetApiKeyEnabledResponse { SysId = request.SysId, Enabled = request.Enabled };
                })
                .On<SetApiKeyExpiryRequest>($"{SysProgIds.System}.{SystemActions.SetApiKeyExpiry}", request =>
                {
                    Keys.Single(k => k.SysId == request.SysId).ExpiredAt = request.ExpiredAt;
                    return new SetApiKeyExpiryResponse { SysId = request.SysId, ExpiredAt = request.ExpiredAt };
                })
                .On<CreateApiKeyRequest>($"{SysProgIds.System}.{SystemActions.CreateApiKey}", request =>
                {
                    if (request.SysId == "taken") { throw new UserMessageException("The id is taken."); }
                    LastCreated = request;
                    Keys.Add(new ApiKeySummary { SysId = request.SysId, SysName = request.SysName, Enabled = true });
                    return new CreateApiKeyResponse { SysId = request.SysId, ApiKey = IssuedKey };
                })
                .On<ChangeOperatorPasswordRequest>($"{SysProgIds.System}.{SystemActions.ChangeOperatorPassword}", request =>
                {
                    PasswordChanges.Add(request.NewPassword);
                    return request.CurrentPassword == CurrentPassword
                        ? new ChangeOperatorPasswordResponse()
                        : throw new UserMessageException("The current password is wrong.");
                })
                .On<GetAuditCompaniesRequest>($"{SysProgIds.AuditLog}.{AuditLogActions.GetAuditCompanies}", _ => new GetAuditCompaniesResponse
                {
                    Companies = [new CompanyListItem { CompanyId = "acme", CompanyName = "Acme" }],
                })
                .On<GetCrossCompanyLoginLogRequest>($"{SysProgIds.AuditLog}.{AuditLogActions.GetCrossCompanyLoginLog}", request =>
                {
                    LoginQueries.Add(request);
                    return Page(BuildLogins(), request.Paging, hasMore: request.Paging!.Page == 1);
                })
                .On<GetCrossCompanyApiAnomalyLogRequest>($"{SysProgIds.AuditLog}.{AuditLogActions.GetCrossCompanyApiAnomalyLog}", request =>
                {
                    ApiQueries.Add(request);
                    return Page(BuildApiAnomalies(), request.Paging, hasMore: false);
                })
                .On<GetDbAnomalyLogRequest>($"{SysProgIds.AuditLog}.{AuditLogActions.GetDbAnomalyLog}", request =>
                {
                    DatabaseQueries.Add(request);
                    return Page(BuildDatabaseAnomalies(), request.Paging, hasMore: false);
                });
        }

        /// <summary>Gets the issued keys.</summary>
        public List<ApiKeySummary> Keys { get; } =
        [
            new() { SysId = "erp-sync", SysName = "ERP sync", Contact = "it@acme", Enabled = true, ExpiredAt = new DateTime(2027, 6, 30, 15, 59, 59, DateTimeKind.Utc) },
            new() { SysId = "partner-x", SysName = "Partner X", KeyType = ApiKeyType.ThirdParty, Contact = "dev@x.com" },
        ];

        /// <summary>Gets the last request that issued a key.</summary>
        public CreateApiKeyRequest? LastCreated { get; private set; }

        /// <summary>Gets every new password sent.</summary>
        public List<string> PasswordChanges { get; } = [];

        /// <summary>Gets the sign-in log's requests.</summary>
        public List<GetCrossCompanyLoginLogRequest> LoginQueries { get; } = [];

        /// <summary>Gets the API anomaly log's requests.</summary>
        public List<GetCrossCompanyApiAnomalyLogRequest> ApiQueries { get; } = [];

        /// <summary>Gets the database anomaly log's requests.</summary>
        public List<GetDbAnomalyLogRequest> DatabaseQueries { get; } = [];

        private static AuditLogListResponse Page(DataTable table, PagingOptions? paging, bool hasMore) => new()
        {
            Table = table,
            Paging = new PagingInfo { Page = paging!.Page, PageSize = paging.PageSize, HasMore = hasMore },
        };

        private static DataTable BuildLogins()
        {
            var table = NewTable("company_id", "company_name", "user_id", "user_name", "source", "fail_reason");
            table.Columns.Add("event", typeof(int));
            table.Rows.Add(new DateTime(2026, 12, 21, 9, 12, 0), "acme", "Acme", "alice", "Alice", null, null, (int)LoginEvent.LoginSucceeded);
            table.Rows.Add(new DateTime(2026, 12, 21, 9, 5, 0), "*", string.Empty, "ops01", "Operator 1",
                "System.OperatorLogin", "Credentials not accepted.", (int)LoginEvent.LoginFailed);
            return table;
        }

        private static DataTable BuildApiAnomalies()
        {
            var table = NewTable("company_id", "company_name", "user_id", "user_name", "method", "error_type", "error_message");
            table.Columns.Add("anomaly_kind", typeof(int));
            table.Columns.Add("elapsed_ms", typeof(int));
            table.Rows.Add(new DateTime(2026, 12, 21, 9, 12, 0), "acme", "Acme", "alice", "Alice", "Order.Save",
                "System.TimeoutException", "The operation timed out.", (int)AnomalyKind.Timeout, 30000);
            return table;
        }

        private static DataTable BuildDatabaseAnomalies()
        {
            var table = NewTable("database_id", "command");
            table.Columns.Add("anomaly_kind", typeof(int));
            table.Columns.Add("threshold_ms", typeof(int));
            table.Rows.Add(new DateTime(2026, 12, 21, 9, 12, 0), "company_acme", "SELECT * FROM ft_order WHERE sys_id = {0}",
                (int)AnomalyKind.Slow, 3000);
            return table;
        }

        private static DataTable NewTable(params string[] textColumns)
        {
            var table = new DataTable("log");
            table.Columns.Add("log_time", typeof(DateTime));
            foreach (var name in textColumns) { table.Columns.Add(name, typeof(string)); }
            return table;
        }
    }
}
