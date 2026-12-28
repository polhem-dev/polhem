using Polhem.Api.Client;
using Polhem.Api.Core.Messages.AuditLog;
using Polhem.Api.Core.Messages.System;
using Polhem.Definition.Identity;
using Polhem.Definition.Paging;
using Polhem.Definition.Security;
using Polhem.UI.ApiBridge;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.Operators
{
    /// <summary>Asks the server <see cref="ClientInfo.ApiClient"/> is signed in to.</summary>
    internal sealed class OperatorConsoleServer : IOperatorConsoleServer
    {
        private PolhemApiClient Client { get; } = ClientInfo.ApiClient;

        /// <inheritdoc/>
        public event EventHandler? SessionRejected
        {
            add => Client.SessionRejected += value;
            remove => Client.SessionRejected -= value;
        }

        /// <inheritdoc/>
        public string TimeZone => ClientInfo.UserInfo?.TimeZone ?? string.Empty;

        /// <inheritdoc/>
        public Task<ListCompaniesResponse> ListCompaniesAsync() => Client.System.ListCompaniesAsync();

        /// <inheritdoc/>
        public Task AddCompanyAsync(AddCompanyRequest request) => Client.System.AddCompanyAsync(request);

        /// <inheritdoc/>
        public Task RenameCompanyAsync(string companyId, string companyName) => Client.System.RenameCompanyAsync(companyId, companyName);

        /// <inheritdoc/>
        public Task SetCompanyEnabledAsync(string companyId, bool enabled) => Client.System.SetCompanyEnabledAsync(companyId, enabled);

        /// <inheritdoc/>
        public Task<ListTenantsResponse> ListTenantsAsync() => Client.System.ListTenantsAsync();

        /// <inheritdoc/>
        public Task AddTenantAsync(string tenantId, string tenantName) => Client.System.AddTenantAsync(tenantId, tenantName);

        /// <inheritdoc/>
        public Task RenameTenantAsync(string tenantId, string tenantName) => Client.System.RenameTenantAsync(tenantId, tenantName);

        /// <inheritdoc/>
        public Task SetTenantHeadCompanyAsync(string tenantId, string headCompanyId) => Client.System.SetTenantHeadCompanyAsync(tenantId, headCompanyId);

        /// <inheritdoc/>
        public Task SetCompanyTenantAsync(string companyId, string tenantId) => Client.System.SetCompanyTenantAsync(companyId, tenantId);

        /// <inheritdoc/>
        public async Task<IReadOnlyList<ApiKeySummary>> ListApiKeysAsync()
            => (await Client.System.ListApiKeysAsync().ConfigureAwait(true)).ApiKeys ?? [];

        /// <inheritdoc/>
        public async Task<string> CreateApiKeyAsync(string sysId, string sysName, ApiKeyType keyType, string contact, DateTime? expiredAt)
            => (await Client.System.CreateApiKeyAsync(sysId, sysName, keyType, contact, expiredAt).ConfigureAwait(true)).ApiKey;

        /// <inheritdoc/>
        public Task SetApiKeyEnabledAsync(string sysId, bool enabled) => Client.System.SetApiKeyEnabledAsync(sysId, enabled);

        /// <inheritdoc/>
        public Task SetApiKeyExpiryAsync(string sysId, DateTime? expiredAt) => Client.System.SetApiKeyExpiryAsync(sysId, expiredAt);

        /// <inheritdoc/>
        public async Task<IReadOnlyList<CompanyListItem>> GetCompaniesAsync()
            => (await Client.AuditLog.GetAuditCompaniesAsync(new GetAuditCompaniesRequest()).ConfigureAwait(true)).Companies ?? [];

        /// <inheritdoc/>
        public async Task<(IReadOnlyList<AuditLogEntry> Entries, bool HasMore)> QueryAuditLogAsync(AuditLogView view,
            OperatorAuditQuery query, int page)
        {
            var paging = new PagingOptions { Page = page, PageSize = OperatorConsoleRules.AuditPageSize };
            var response = await (view switch
            {
                AuditLogView.SignIn => Client.AuditLog.GetCrossCompanyLoginLogAsync(new GetCrossCompanyLoginLogRequest
                {
                    FromUtc = query.FromUtc,
                    ToUtc = query.ToUtc,
                    CompanyId = query.CompanyId,
                    UserId = query.UserId,
                    Event = query.Event,
                    Paging = paging,
                }),
                AuditLogView.ApiAnomaly => Client.AuditLog.GetCrossCompanyApiAnomalyLogAsync(new GetCrossCompanyApiAnomalyLogRequest
                {
                    FromUtc = query.FromUtc,
                    ToUtc = query.ToUtc,
                    CompanyId = query.CompanyId,
                    UserId = query.UserId,
                    Kind = query.Kind,
                    Paging = paging,
                }),
                _ => Client.AuditLog.GetDbAnomalyLogAsync(new GetDbAnomalyLogRequest
                {
                    FromUtc = query.FromUtc,
                    ToUtc = query.ToUtc,
                    Kind = query.Kind,
                    Paging = paging,
                }),
            }).ConfigureAwait(true);
            return (AuditLogEntry.Read(response.Table), response.Paging?.HasMore ?? false);
        }

        /// <inheritdoc/>
        public Task ChangePasswordAsync(string currentPassword, string newPassword)
            => Client.System.ChangeOperatorPasswordAsync(currentPassword, newPassword);
    }
}
