using Microsoft.AspNetCore.Components;
using Polhem.UI.Core.Operators;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the operator console's API key page, which a UI package draws: the issued keys with a search box,
    /// a dialog that issues one, and commands that enable, disable or set the expiry of a key.
    /// </summary>
    /// <remarks>
    /// Disabling asks first, and warns when it is the last enabled key: without one the server's API key gate is no
    /// longer in force. While no key is enabled, issuing or enabling one warns that it puts the gate in force. Each of
    /// them reads the keys again, so a change another operator just made counts.
    /// </remarks>
    public abstract class ShellApiKeysBase : ShellOperatorPageBase
    {
        private List<ShellApiKeyRow> _keys = [];

        /// <summary>Gets or sets whether the list is drawn as cards.</summary>
        [Parameter]
        public bool IsNarrow { get; set; }

        /// <summary>Gets or sets the search text.</summary>
        internal string? Search { get; set; }

        /// <summary>Gets the keys that match the search text.</summary>
        internal IEnumerable<ShellApiKeyRow> Rows => _keys.Where(k => OperatorConsoleRules.Matches(k.Key, Search));

        /// <summary>Gets whether the issue dialog is open.</summary>
        internal bool IsIssuing { get; private set; }

        /// <summary>Gets whether no key was enabled when the issue dialog opened.</summary>
        internal bool IsIssuingFirst { get; private set; }

        /// <summary>Gets the key whose expiry is being set.</summary>
        internal ShellApiKeyRow? ExpiryOf { get; private set; }

        /// <summary>Gets the key the user is asked about before it is enabled or disabled.</summary>
        internal ShellApiKeyRow? Toggling { get; private set; }

        /// <summary>Gets the title of the question before a key is enabled or disabled.</summary>
        internal string ToggleTitle => PolhemShellText.Format(
            Toggling is { Key.Enabled: false } ? PolhemShellText.OperatorKeyEnableTitle : PolhemShellText.OperatorKeyDisableTitle,
            Toggling?.Key.SysId);

        /// <summary>Gets the question before a key is enabled or disabled.</summary>
        internal string ToggleMessage => PolhemShellText.Get(Toggling switch
        {
            { Key.Enabled: false } => PolhemShellText.OperatorKeyEnableFirst,
            { } row when OperatorConsoleRules.IsLastEnabled(_keys.Select(k => k.Key), row.Key.SysId) => PolhemShellText.OperatorKeyDisableLast,
            _ => PolhemShellText.OperatorKeyDisableMessage,
        });

        /// <inheritdoc/>
        protected override Task OnInitializedAsync() => RunAsync(LoadAsync);

        /// <summary>
        /// Enables a disabled key, or asks before an enabled one is disabled and before the first one is enabled.
        /// </summary>
        /// <param name="row">The key.</param>
        internal async Task ToggleAsync(ShellApiKeyRow row)
        {
            if (!await RunAsync(LoadAsync).ConfigureAwait(true)) { return; }
            // Another operator may have made the change already; then the list shows it and there is nothing to do.
            var current = _keys.Find(k => string.Equals(k.Key.SysId, row.Key.SysId, StringComparison.Ordinal)
                && k.Key.Enabled == row.Key.Enabled);
            if (current is null) { return; }

            if (current.Key.Enabled || OperatorConsoleRules.HasNoneEnabled(_keys.Select(k => k.Key)))
                Toggling = current;
            else
                await SetEnabledAsync(current.Key.SysId, enabled: true).ConfigureAwait(true);
        }

        /// <summary>Enables or disables the key the user was asked about.</summary>
        internal async Task ConfirmToggleAsync()
        {
            if (Toggling is not { } row) { return; }
            Toggling = null;
            await SetEnabledAsync(row.Key.SysId, enabled: !row.Key.Enabled).ConfigureAwait(true);
        }

        /// <summary>Leaves the key as it is.</summary>
        internal void CancelToggle() => Toggling = null;

        /// <summary>Opens the issue dialog.</summary>
        internal async Task OpenIssueAsync()
        {
            if (!await RunAsync(LoadAsync).ConfigureAwait(true)) { return; }
            IsIssuingFirst = OperatorConsoleRules.HasNoneEnabled(_keys.Select(k => k.Key));
            IsIssuing = true;
        }

        /// <summary>Opens the expiry dialog.</summary>
        /// <param name="row">The key.</param>
        internal void OpenExpiry(ShellApiKeyRow row) => ExpiryOf = row;

        /// <summary>Closes the issue or expiry dialog and reads the keys again.</summary>
        internal async Task CloseDialogAsync()
        {
            IsIssuing = false;
            ExpiryOf = null;
            await RunAsync(LoadAsync).ConfigureAwait(true);
        }

        private Task<bool> SetEnabledAsync(string sysId, bool enabled) => RunChangeAsync(async () =>
        {
            await Client.System.SetApiKeyEnabledAsync(sysId, enabled).ConfigureAwait(true);
            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        });

        private async Task LoadAsync(CancellationToken cancellationToken)
        {
            var response = await Client.System.ListApiKeysAsync(cancellationToken).ConfigureAwait(true);
            _keys = [.. (response.ApiKeys ?? []).Select(k => new ShellApiKeyRow(k, TimeZone))];
        }
    }
}
