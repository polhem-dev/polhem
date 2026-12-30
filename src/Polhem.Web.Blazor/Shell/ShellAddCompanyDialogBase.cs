using Microsoft.AspNetCore.Components;
using Polhem.Api.Core.Messages.System;
using Polhem.Definition.Identity;
using Polhem.UI.Core.Operators;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the dialog that adds a company with its first administrator, which a UI package draws.
    /// </summary>
    /// <remarks>
    /// What the values must look like, the length of the password included, is the server's to decide; its message is
    /// shown and what the operator typed stays.
    /// </remarks>
    public abstract class ShellAddCompanyDialogBase : ShellOperatorPageBase
    {
        /// <summary>Gets or sets the databases the company can use.</summary>
        [Parameter]
        [EditorRequired]
        public IReadOnlyList<string> DatabaseIds { get; set; } = [];

        /// <summary>
        /// Gets or sets the tenants the company can belong to, or <c>null</c> on a deployment for one organization, where the
        /// dialog does not ask.
        /// </summary>
        [Parameter]
        public IReadOnlyList<TenantSummary>? Tenants { get; set; }

        /// <summary>Gets or sets every company, to show those the chosen tenant already has.</summary>
        [Parameter]
        public IReadOnlyList<CompanySummary> Companies { get; set; } = [];

        /// <summary>Gets or sets the callback raised when the dialog closes, whether or not it added a company.</summary>
        [Parameter]
        public EventCallback OnClosed { get; set; }

        /// <summary>
        /// Gets or sets the company's tenant. It starts empty, also when the list is filtered: which customer
        /// gets the company is the operator's to say.
        /// </summary>
        internal string? TenantId { get; set; }

        /// <summary>Gets the tenants to choose from.</summary>
        internal IReadOnlyList<KeyValuePair<string, string>> TenantChoices { get; private set; } = [];

        /// <summary>Gets the companies the chosen tenant already has.</summary>
        internal IReadOnlyList<CompanySummary> TenantCompanies => OperatorTenantRules.CompaniesOf(Companies, TenantId);

        /// <summary>Gets the text of what a company lacks to be added at all, or <c>null</c> when it lacks nothing.</summary>
        internal string? MissingText
        {
            get
            {
                if (Tenants is { Count: 0 }) { return PolhemShellText.Get(PolhemShellText.OperatorTenantNone); }
                return DatabaseIds.Count == 0 ? PolhemShellText.Get(PolhemShellText.OperatorCompanyNoDatabase) : null;
            }
        }

        /// <summary>Gets or sets the company's id.</summary>
        internal string? CompanyId { get; set; }

        /// <summary>Gets or sets the company's name.</summary>
        internal string? CompanyName { get; set; }

        /// <summary>Gets or sets the company's database.</summary>
        internal string? DatabaseId { get; set; }

        /// <summary>Gets or sets the administrator's login id.</summary>
        internal string? AdministratorId { get; set; }

        /// <summary>Gets or sets the administrator's name.</summary>
        internal string? AdministratorName { get; set; }

        /// <summary>Gets or sets the administrator's password.</summary>
        internal string? Password { get; set; }

        /// <summary>Gets or sets the administrator's password again.</summary>
        internal string? ConfirmPassword { get; set; }

        /// <summary>Gets whether the values can be sent.</summary>
        internal bool CanAdd => !IsBusy
            && (Tenants is null || !string.IsNullOrEmpty(TenantId))
            && !string.IsNullOrWhiteSpace(CompanyId)
            && !string.IsNullOrWhiteSpace(CompanyName)
            && !string.IsNullOrEmpty(DatabaseId)
            && !string.IsNullOrWhiteSpace(AdministratorId)
            && !string.IsNullOrWhiteSpace(AdministratorName)
            && !string.IsNullOrEmpty(Password)
            && !string.IsNullOrEmpty(ConfirmPassword);

        /// <inheritdoc/>
        protected override void OnInitialized()
        {
            TenantChoices = OperatorTenantRules.TenantChoices(Tenants ?? []);
            // With several databases the operator has to choose: a company cannot change its database afterwards.
            if (DatabaseIds.Count == 1) { DatabaseId = DatabaseIds[0]; }
        }

        /// <summary>Adds the company and closes the dialog.</summary>
        internal async Task AddAsync()
        {
            if (!CanAdd) { return; }
            if (!string.Equals(Password, ConfirmPassword, StringComparison.Ordinal))
            {
                Error = PolhemShellText.Get(PolhemShellText.OperatorCompanyPasswordMismatch);
                return;
            }
            var added = await RunChangeAsync(() => Client.System.AddCompanyAsync(new AddCompanyRequest
            {
                CompanyId = CompanyId!.Trim(),
                CompanyName = CompanyName!.Trim(),
                CompanyDatabaseId = DatabaseId!,
                TenantId = TenantId ?? string.Empty,
                AdministratorId = AdministratorId!.Trim(),
                AdministratorName = AdministratorName!.Trim(),
                AdministratorPassword = Password!,
            })).ConfigureAwait(true);
            if (added) { await CloseAsync().ConfigureAwait(true); }
        }

        /// <summary>Closes the dialog, unless a company is being added.</summary>
        internal Task CloseAsync()
        {
            if (IsBusy) { return Task.CompletedTask; }
            Password = null;
            ConfirmPassword = null;
            return OnClosed.InvokeAsync();
        }
    }
}
