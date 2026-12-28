using Polhem.Api.Core.Messages.System;
using Polhem.Definition.Identity;
using Polhem.Definition.Security;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.Operators
{
    /// <summary>What the operator console asks the server, so tests of its pages need none.</summary>
    internal interface IOperatorConsoleServer
    {
        /// <summary>
        /// Raised when the server refuses a call because the session has ended, on the thread of that call.
        /// </summary>
        event EventHandler? SessionRejected;

        /// <summary>Gets the operator's time zone; empty means UTC.</summary>
        string TimeZone { get; }

        /// <summary>Returns every company, the group settings and the databases a new company can use.</summary>
        Task<ListCompaniesResponse> ListCompaniesAsync();

        /// <summary>Adds a company with its first administrator.</summary>
        /// <param name="request">The company and its administrator.</param>
        Task AddCompanyAsync(AddCompanyRequest request);

        /// <summary>Changes a company's name.</summary>
        /// <param name="companyId">The company's id.</param>
        /// <param name="companyName">The new name.</param>
        Task RenameCompanyAsync(string companyId, string companyName);

        /// <summary>Enables or disables a company.</summary>
        /// <param name="companyId">The company's id.</param>
        /// <param name="enabled">Whether it is enabled.</param>
        Task SetCompanyEnabledAsync(string companyId, bool enabled);

        /// <summary>Returns every tenant.</summary>
        Task<ListTenantsResponse> ListTenantsAsync();

        /// <summary>Adds a tenant without companies.</summary>
        /// <param name="tenantId">The new tenant's id.</param>
        /// <param name="tenantName">The new tenant's name.</param>
        Task AddTenantAsync(string tenantId, string tenantName);

        /// <summary>Changes a tenant's name.</summary>
        /// <param name="tenantId">The tenant's id.</param>
        /// <param name="tenantName">The new name.</param>
        Task RenameTenantAsync(string tenantId, string tenantName);

        /// <summary>Sets or clears the head company of a tenant.</summary>
        /// <param name="tenantId">The tenant's id; blank for the only one of a deployment for one organization.</param>
        /// <param name="headCompanyId">The head company, blank for none.</param>
        Task SetTenantHeadCompanyAsync(string tenantId, string headCompanyId);

        /// <summary>Moves a company to another tenant.</summary>
        /// <param name="companyId">The company's id.</param>
        /// <param name="tenantId">The tenant's id.</param>
        Task SetCompanyTenantAsync(string companyId, string tenantId);

        /// <summary>Returns every issued API key.</summary>
        Task<IReadOnlyList<ApiKeySummary>> ListApiKeysAsync();

        /// <summary>Issues an API key and returns the complete key, which the server does not keep.</summary>
        /// <param name="sysId">The key's id.</param>
        /// <param name="sysName">The name of the application that uses it.</param>
        /// <param name="keyType">Who uses it.</param>
        /// <param name="contact">The contact.</param>
        /// <param name="expiredAt">When it expires, in UTC, or <c>null</c>.</param>
        Task<string> CreateApiKeyAsync(string sysId, string sysName, ApiKeyType keyType, string contact, DateTime? expiredAt);

        /// <summary>Enables or disables an API key.</summary>
        /// <param name="sysId">The key's id.</param>
        /// <param name="enabled">Whether it is enabled.</param>
        Task SetApiKeyEnabledAsync(string sysId, bool enabled);

        /// <summary>Sets or clears when an API key expires.</summary>
        /// <param name="sysId">The key's id.</param>
        /// <param name="expiredAt">When it expires, in UTC, or <c>null</c>.</param>
        Task SetApiKeyExpiryAsync(string sysId, DateTime? expiredAt);

        /// <summary>Returns the companies the audit log can be filtered by.</summary>
        Task<IReadOnlyList<CompanyListItem>> GetCompaniesAsync();

        /// <summary>Reads a page of an audit log across companies.</summary>
        /// <param name="view">The log.</param>
        /// <param name="query">The filters.</param>
        /// <param name="page">The number of the page, from 1.</param>
        /// <returns>The rows and whether a later page exists.</returns>
        Task<(IReadOnlyList<AuditLogEntry> Entries, bool HasMore)> QueryAuditLogAsync(AuditLogView view, OperatorAuditQuery query, int page);

        /// <summary>Changes the operator's password.</summary>
        /// <param name="currentPassword">The current password.</param>
        /// <param name="newPassword">The new password.</param>
        Task ChangePasswordAsync(string currentPassword, string newPassword);
    }
}
