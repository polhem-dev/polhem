using Microsoft.AspNetCore.Components;
using Polhem.Api.Core.Messages.System;
using Polhem.Definition.Settings;
using Polhem.UI.Core.Operators;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the operator console's company page, which a UI package draws: the companies with a search box, a
    /// dialog that adds one with its first administrator, and commands that rename, enable or disable a company.
    /// </summary>
    /// <remarks>
    /// The group settings are shown and cannot be changed here: they belong to the host's configuration. Disabling asks
    /// first, because it signs out everyone who is signed in to the company.
    /// </remarks>
    public abstract class ShellCompaniesBase : ShellOperatorPageBase
    {
        private List<ShellCompanyRow> _companies = [];

        /// <summary>Gets or sets whether the list is drawn as cards.</summary>
        [Parameter]
        public bool IsNarrow { get; set; }

        /// <summary>Gets or sets the search text.</summary>
        internal string? Search { get; set; }

        /// <summary>Gets the companies that match the search text.</summary>
        internal IEnumerable<ShellCompanyRow> Rows => _companies.Where(row => OperatorConsoleRules.Matches(row.Company, Search));

        /// <summary>Gets the line that describes the company group, or <see langword="null"/> without one.</summary>
        internal string? GroupText { get; private set; }

        /// <summary>Gets the databases a new company can use.</summary>
        internal IReadOnlyList<string> AvailableDatabaseIds { get; private set; } = [];

        /// <summary>Gets whether the dialog that adds a company is open.</summary>
        internal bool IsAdding { get; private set; }

        /// <summary>Gets the company being renamed.</summary>
        internal ShellCompanyRow? Renaming { get; private set; }

        /// <summary>Gets the company the user is asked about before it is disabled.</summary>
        internal ShellCompanyRow? Disabling { get; private set; }

        /// <summary>Gets the title of the question before a company is disabled.</summary>
        internal string DisableTitle => PolhemShellText.Format(PolhemShellText.OperatorKeyDisableTitle, Disabling?.Company.CompanyId);

        /// <inheritdoc/>
        protected override Task OnInitializedAsync() => RunAsync(LoadAsync);

        /// <summary>Enables a disabled company, or asks before an enabled one is disabled.</summary>
        /// <param name="row">The company.</param>
        internal async Task ToggleAsync(ShellCompanyRow row)
        {
            if (IsBusy) { return; }
            if (row.Company.Enabled)
                Disabling = row;
            else
                await SetEnabledAsync(row.Company.CompanyId, enabled: true).ConfigureAwait(true);
        }

        /// <summary>Disables the company the user was asked about.</summary>
        internal async Task ConfirmDisableAsync()
        {
            if (Disabling is not { } row) { return; }
            Disabling = null;
            await SetEnabledAsync(row.Company.CompanyId, enabled: false).ConfigureAwait(true);
        }

        /// <summary>Leaves the company enabled.</summary>
        internal void CancelDisable() => Disabling = null;

        /// <summary>Reads the companies again, so the databases offered are the current ones, and opens the add dialog.</summary>
        internal async Task OpenAddAsync()
        {
            if (await RunAsync(LoadAsync).ConfigureAwait(true)) { IsAdding = true; }
        }

        /// <summary>Opens the rename dialog.</summary>
        /// <param name="row">The company.</param>
        internal void OpenRename(ShellCompanyRow row)
        {
            // Over a slow link the click can arrive while the add dialog is being opened.
            if (!IsBusy && !IsAdding) { Renaming = row; }
        }

        /// <summary>Closes the add or rename dialog and reads the companies again.</summary>
        internal async Task CloseDialogAsync()
        {
            IsAdding = false;
            Renaming = null;
            await RunAsync(LoadAsync).ConfigureAwait(true);
        }

        private Task<bool> SetEnabledAsync(string companyId, bool enabled) => RunChangeAsync(async () =>
        {
            await Client.System.SetCompanyEnabledAsync(companyId, enabled).ConfigureAwait(true);
            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        });

        private async Task LoadAsync(CancellationToken cancellationToken)
        {
            var response = await Client.System.ListCompaniesAsync(cancellationToken).ConfigureAwait(true);
            _companies = [.. (response.Companies ?? []).Select(company => new ShellCompanyRow(company))];
            AvailableDatabaseIds = response.AvailableDatabaseIds ?? [];
            GroupText = DescribeGroup(response);
        }

        private static string? DescribeGroup(ListCompaniesResponse response) => response switch
        {
            { IsGroupDeployment: false } => null,
            { GroupDatabaseMode: GroupDatabaseMode.Multiple }
                => PolhemShellText.Format(PolhemShellText.OperatorCompanyGroupMultiple, response.HeadCompanyId),
            _ => PolhemShellText.Format(PolhemShellText.OperatorCompanyGroupSingle, response.HeadCompanyId),
        };
    }
}
