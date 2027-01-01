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
                .On<ListCompaniesRequest>($"{SysProgIds.System}.{SystemActions.ListCompanies}", _ => new ListCompaniesResponse
                {
                    Companies = [.. Companies],
                    IsMultiTenant = IsMultiTenant,
                    AvailableDatabaseIds = [.. AvailableDatabaseIds],
                })
                .On<AddCompanyRequest>($"{SysProgIds.System}.{SystemActions.AddCompany}", request =>
                {
                    LastAdded = request;
                    if (request.CompanyId == "taken") { throw new UserMessageException("The company exists."); }
                    Companies.Add(new CompanySummary { CompanyId = request.CompanyId, CompanyName = request.CompanyName, CompanyDatabaseId = request.CompanyDatabaseId, Enabled = true, TenantId = request.TenantId });
                    return new AddCompanyResponse { CompanyId = request.CompanyId };
                })
                .On<RenameCompanyRequest>($"{SysProgIds.System}.{SystemActions.RenameCompany}", request =>
                {
                    Change(request.CompanyId, company => new CompanySummary { CompanyName = request.CompanyName, Enabled = company.Enabled });
                    return new RenameCompanyResponse();
                })
                .On<SetCompanyEnabledRequest>($"{SysProgIds.System}.{SystemActions.SetCompanyEnabled}", request =>
                {
                    Change(request.CompanyId, company => new CompanySummary { CompanyName = company.CompanyName, Enabled = request.Enabled });
                    return new SetCompanyEnabledResponse();
                })
                .On<ListTenantsRequest>($"{SysProgIds.System}.{SystemActions.ListTenants}", _ =>
                {
                    TenantReads++;
                    return new ListTenantsResponse { Tenants = [.. Tenants.Select(Summarize)], IsMultiTenant = IsMultiTenant };
                })
                .On<AddTenantRequest>($"{SysProgIds.System}.{SystemActions.AddTenant}", request =>
                {
                    if (request.TenantId == "taken") { throw new UserMessageException("The tenant exists."); }
                    Tenants.Add(new TenantSummary { TenantId = request.TenantId, TenantName = request.TenantName });
                    return new AddTenantResponse();
                })
                .On<RenameTenantRequest>($"{SysProgIds.System}.{SystemActions.RenameTenant}", request =>
                {
                    TenantChanges.Add($"name {request.TenantId}={request.TenantName}");
                    Tenants.Single(t => t.TenantId == request.TenantId).TenantName = request.TenantName;
                    return new RenameTenantResponse();
                })
                .On<SetTenantHeadCompanyRequest>($"{SysProgIds.System}.{SystemActions.SetTenantHeadCompany}", request =>
                {
                    if (HeadRefusal is not null) { throw new UserMessageException(HeadRefusal); }
                    TenantChanges.Add($"head {request.TenantId}={request.HeadCompanyId}");
                    foreach (var company in Companies.Where(c => request.TenantId.Length == 0 || c.TenantId == request.TenantId))
                        company.IsHeadCompany = company.CompanyId == request.HeadCompanyId;
                    return new SetTenantHeadCompanyResponse();
                })
                .On<SetCompanyTenantRequest>($"{SysProgIds.System}.{SystemActions.SetCompanyTenant}", request =>
                {
                    TenantChanges.Add($"tenant {request.CompanyId}={request.TenantId}");
                    var company = Companies.Single(c => c.CompanyId == request.CompanyId);
                    if (company.IsHeadCompany) { throw new UserMessageException("It is a head company."); }
                    company.TenantId = request.TenantId;
                    return new SetCompanyTenantResponse();
                })
                .On<ListIdentityProvidersRequest>($"{SysProgIds.System}.{SystemActions.ListIdentityProviders}", _ => new ListIdentityProvidersResponse
                {
                    Providers = [.. Providers],
                    CanStoreSecret = CanStoreSecret,
                    CallbackUrl = CallbackUrl,
                })
                .On<SaveIdentityProviderRequest>($"{SysProgIds.System}.{SystemActions.SaveIdentityProvider}", request =>
                {
                    SavedProviders.Add(request);
                    if (request.ProviderId == "taken") { throw new UserMessageException("The provider exists."); }
                    if (!request.IsNew && Providers.Single(p => p.ProviderId == request.ProviderId).Issuer != request.Issuer && !request.ConfirmIdentityImpact)
                        return new SaveIdentityProviderResponse { AffectedIdentityCount = 3 };
                    Providers.RemoveAll(p => p.ProviderId == request.ProviderId);
                    Providers.Add(new IdentityProviderSummary { ProviderId = request.ProviderId, ProviderName = request.ProviderName, Kind = request.Kind, Issuer = request.Issuer, ClientId = request.ClientId, HasClientSecret = true, Enabled = true });
                    return new SaveIdentityProviderResponse { Saved = true };
                })
                .On<SetIdentityProviderEnabledRequest>($"{SysProgIds.System}.{SystemActions.SetIdentityProviderEnabled}", request =>
                {
                    Providers.Single(p => p.ProviderId == request.ProviderId).Enabled = request.Enabled;
                    return new SetIdentityProviderEnabledResponse();
                })
                .On<TestIdentityProviderRequest>($"{SysProgIds.System}.{SystemActions.TestIdentityProvider}", request =>
                {
                    TestedIssuers.Add(request.Issuer);
                    return new TestIdentityProviderResponse { Succeeded = TestFailure.Length == 0, ErrorMessage = TestFailure };
                })
                .On<ListOperatorIdentitiesRequest>($"{SysProgIds.System}.{SystemActions.ListOperatorIdentities}", _ => new ListOperatorIdentitiesResponse { Identities = [.. Identities] })
                .On<UnlinkOperatorIdentityRequest>($"{SysProgIds.System}.{SystemActions.UnlinkOperatorIdentity}", request =>
                {
                    if (request.CurrentPassword != CurrentPassword) { throw new UserMessageException("The current password is wrong."); }
                    Identities.RemoveAll(i => i.RowId == request.IdentityRowId);
                    return new UnlinkOperatorIdentityResponse();
                })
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

        /// <summary>The address of the Microsoft Entra provider.</summary>
        public const string EntraIssuer = "https://login.microsoftonline.com/7f3c0000-0000-0000-0000-000000000001/v2.0";

        /// <summary>Gets the identity providers.</summary>
        public List<IdentityProviderSummary> Providers { get; } =
        [
            new() { ProviderId = "entra", ProviderName = "Contoso Entra", Kind = IdentityProviderKind.MicrosoftEntra, Issuer = EntraIssuer, ClientId = "client-1", HasClientSecret = true, Enabled = true },
            new() { ProviderId = "google", ProviderName = "Google", Kind = IdentityProviderKind.Google, Issuer = IdentityProviderInfo.GoogleIssuer, ClientId = "client-2", HasClientSecret = true },
        ];

        /// <summary>Gets or sets whether the server can store a client secret.</summary>
        public bool CanStoreSecret { get; set; } = true;

        /// <summary>Gets or sets the address to register at a provider.</summary>
        public string CallbackUrl { get; set; } = "https://erp.example.com/auth/external/callback";

        /// <summary>Gets every request to save a provider.</summary>
        public List<SaveIdentityProviderRequest> SavedProviders { get; } = [];

        /// <summary>Gets the addresses that were tested.</summary>
        public List<string> TestedIssuers { get; } = [];

        /// <summary>Gets or sets what a test of an address fails with, empty for a success.</summary>
        public string TestFailure { get; set; } = string.Empty;

        /// <summary>Gets the identities linked to the operator.</summary>
        public List<OperatorIdentitySummary> Identities { get; } =
        [
            new()
            {
                RowId = Guid.NewGuid(), DisplayName = "pat@example.com", Issuer = EntraIssuer,
                LinkedAt = new DateTime(2027, 1, 1, 10, 20, 0, DateTimeKind.Utc), LastLoginAt = new DateTime(2027, 1, 1, 14, 5, 0, DateTimeKind.Utc),
            },
        ];

        /// <summary>Gets the companies.</summary>
        public List<CompanySummary> Companies { get; } =
        [
            new() { CompanyId = "hq", CompanyName = "Sample Group", CompanyDatabaseId = "company01", Enabled = true, IsHeadCompany = true, TenantId = "default" },
            new() { CompanyId = "a", CompanyName = "Subsidiary A", CompanyDatabaseId = "company01", Enabled = true, TenantId = "default" },
            new() { CompanyId = "b", CompanyName = "Subsidiary B", CompanyDatabaseId = "company01", TenantId = "default" },
        ];

        /// <summary>Gets or sets whether the deployment serves several tenants.</summary>
        public bool IsMultiTenant { get; private set; }

        /// <summary>Gets the tenants.</summary>
        public List<TenantSummary> Tenants { get; } = [new() { TenantId = "default", TenantName = "Default" }];

        /// <summary>Gets every change of a tenant the server accepted or was asked for, in order.</summary>
        public List<string> TenantChanges { get; } = [];

        /// <summary>Gets how often the tenants were read.</summary>
        public int TenantReads { get; private set; }

        /// <summary>Gets or sets the message a change of the head company is refused with, or <c>null</c> to accept it.</summary>
        public string? HeadRefusal { get; set; }

        /// <summary>Makes the deployment serve several tenants: a group of two companies, one of one company, and an empty one.</summary>
        public void ServeSeveralTenants()
        {
            IsMultiTenant = true;
            Tenants.Clear();
            Tenants.AddRange(
            [
                new() { TenantId = "northwind", TenantName = "Northwind Group" },
                new() { TenantId = "acme", TenantName = "Acme Inc." },
                new() { TenantId = "fabrikam", TenantName = "Fabrikam" },
            ]);
            Companies[0].TenantId = "northwind";
            Companies[1].TenantId = "northwind";
            Companies[2].TenantId = "acme";
        }

        private TenantSummary Summarize(TenantSummary tenant)
        {
            var companies = Companies.Where(company => company.TenantId == tenant.TenantId).ToList();
            return new TenantSummary
            {
                TenantId = tenant.TenantId,
                TenantName = tenant.TenantName,
                HeadCompanyId = companies.Find(company => company.IsHeadCompany)?.CompanyId ?? string.Empty,
                CompanyCount = companies.Count,
            };
        }

        /// <summary>Gets the databases a new company can use.</summary>
        public List<string> AvailableDatabaseIds { get; } = ["company01"];

        /// <summary>Gets the last request that added a company.</summary>
        public AddCompanyRequest? LastAdded { get; private set; }

        private void Change(string companyId, Func<CompanySummary, CompanySummary> change)
        {
            var index = Companies.FindIndex(company => company.CompanyId == companyId);
            var old = Companies[index];
            var changed = change(old);
            Companies[index] = new CompanySummary
            {
                CompanyId = old.CompanyId,
                CompanyName = changed.CompanyName,
                CompanyDatabaseId = old.CompanyDatabaseId,
                Enabled = changed.Enabled,
                IsHeadCompany = old.IsHeadCompany,
                TenantId = old.TenantId,
            };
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
