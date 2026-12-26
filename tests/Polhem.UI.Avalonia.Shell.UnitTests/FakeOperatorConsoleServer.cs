using Polhem.Api.Core.Messages.System;
using Polhem.Definition.Identity;
using Polhem.Definition.Logging;
using Polhem.Definition.Security;
using Polhem.Definition.Settings;
using Polhem.UI.Avalonia.Shell.Operators;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.UnitTests;

/// <summary>Answers the operator console from memory and records what it asked.</summary>
internal sealed class FakeOperatorConsoleServer : IOperatorConsoleServer
{
    public const string IssuedKey = "pk_new-key_the-secret";

    public event EventHandler? SessionRejected;

    public string TimeZone { get; init; } = string.Empty;

    public List<ApiKeySummary> Keys { get; } =
    [
        new() { SysId = "erp-sync", SysName = "ERP sync", Enabled = true, ExpiredAt = new DateTime(2027, 6, 30, 15, 0, 0, DateTimeKind.Utc) },
        new() { SysId = "partner-x", SysName = "Partner X", KeyType = ApiKeyType.ThirdParty },
    ];

    public List<(AuditLogView View, OperatorAuditQuery Query, int Page)> Queries { get; } = [];

    public DateTime? LastExpiry { get; private set; }

    public string? LastPassword { get; private set; }

    public Exception? Failure { get; set; }

    /// <summary>Set to keep a change of a key waiting for its answer.</summary>
    public TaskCompletionSource? Gate { get; set; }

    public void RejectSession() => SessionRejected?.Invoke(this, EventArgs.Empty);

    public ListCompaniesResponse Companies { get; } = new()
    {
        Companies =
        [
            new CompanySummary { CompanyId = "hq", CompanyName = "Sample Group", CompanyDatabaseId = "company01", Enabled = true, IsHeadCompany = true },
            new CompanySummary { CompanyId = "a", CompanyName = "Subsidiary A", CompanyDatabaseId = "company01", Enabled = true },
            new CompanySummary { CompanyId = "b", CompanyName = "Subsidiary B", CompanyDatabaseId = "company01" },
        ],
        IsGroupDeployment = true,
        HeadCompanyId = "hq",
        GroupDatabaseMode = GroupDatabaseMode.Single,
        AvailableDatabaseIds = ["company01"],
    };

    public AddCompanyRequest? LastAdded { get; private set; }

    public List<(string CompanyId, string CompanyName)> Renames { get; } = [];

    public List<(string CompanyId, bool Enabled)> CompanyToggles { get; } = [];

    public Task<ListCompaniesResponse> ListCompaniesAsync() => Answer(Companies);

    public Task AddCompanyAsync(AddCompanyRequest request)
    {
        LastAdded = request;
        return Answer(true);
    }

    public Task RenameCompanyAsync(string companyId, string companyName)
    {
        Renames.Add((companyId, companyName));
        return Answer(true);
    }

    public Task SetCompanyEnabledAsync(string companyId, bool enabled)
    {
        CompanyToggles.Add((companyId, enabled));
        return Answer(true);
    }

    public Task<IReadOnlyList<ApiKeySummary>> ListApiKeysAsync() => Answer<IReadOnlyList<ApiKeySummary>>(Keys.ToList());

    public Task<string> CreateApiKeyAsync(string sysId, string sysName, ApiKeyType keyType, string contact, DateTime? expiredAt)
    {
        if (Failure is null) { Keys.Add(new ApiKeySummary { SysId = sysId, SysName = sysName, KeyType = keyType, Enabled = true }); }
        LastExpiry = expiredAt;
        return Answer(IssuedKey);
    }

    public async Task SetApiKeyEnabledAsync(string sysId, bool enabled)
    {
        if (Gate is not null) { await Gate.Task; }
        Keys.Single(k => k.SysId == sysId).Enabled = enabled;
        await Answer(true);
    }

    public Task SetApiKeyExpiryAsync(string sysId, DateTime? expiredAt)
    {
        Keys.Single(k => k.SysId == sysId).ExpiredAt = expiredAt;
        LastExpiry = expiredAt;
        return Answer(true);
    }

    public Task<IReadOnlyList<CompanyListItem>> GetCompaniesAsync()
        => Answer<IReadOnlyList<CompanyListItem>>([new CompanyListItem { CompanyId = "acme", CompanyName = "Acme" }]);

    public Task<(IReadOnlyList<AuditLogEntry> Entries, bool HasMore)> QueryAuditLogAsync(AuditLogView view, OperatorAuditQuery query, int page)
    {
        Queries.Add((view, query, page));
        IReadOnlyList<AuditLogEntry> entries = view == AuditLogView.SignIn
            ? [
                new AuditLogEntry
                {
                    Company = "acme Acme", UserId = "alice", Event = LoginEvent.LoginFailed,
                    RecordedBy = "System.CreateSession", FailReason = "The host does not list the account.",
                },
                new AuditLogEntry { Company = "acme Acme", UserId = "bob", Event = LoginEvent.Logout },
            ]
            : [new AuditLogEntry { Source = "Order.Save", Kind = AnomalyKind.Timeout, ErrorMessage = "The operation timed out." }];
        return Answer((entries, page == 1));
    }

    public Task ChangePasswordAsync(string currentPassword, string newPassword)
    {
        LastPassword = newPassword;
        return Answer(true);
    }

    private Task<T> Answer<T>(T value) => Failure is null ? Task.FromResult(value) : Task.FromException<T>(Failure);
}
