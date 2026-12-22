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
    /// longer in force. The question reads the keys again, so a key another operator just disabled counts.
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

        /// <summary>Gets the key whose expiry is being set.</summary>
        internal ShellApiKeyRow? ExpiryOf { get; private set; }

        /// <summary>Gets the key the user is asked about before it is disabled.</summary>
        internal ShellApiKeyRow? Disabling { get; private set; }

        /// <summary>Gets the title of the question before a key is disabled.</summary>
        internal string DisableTitle => PolhemShellText.Format(PolhemShellText.OperatorKeyDisableTitle, Disabling?.Key.SysId);

        /// <summary>Gets the question before a key is disabled.</summary>
        internal string DisableMessage => PolhemShellText.Get(
            Disabling is { } row && OperatorConsoleRules.IsLastEnabled(_keys.Select(k => k.Key), row.Key.SysId)
                ? PolhemShellText.OperatorKeyDisableLast
                : PolhemShellText.OperatorKeyDisableMessage);

        /// <inheritdoc/>
        protected override Task OnInitializedAsync() => RunAsync(LoadAsync);

        /// <summary>Enables a disabled key, or asks before an enabled one is disabled.</summary>
        /// <param name="row">The key.</param>
        internal async Task ToggleAsync(ShellApiKeyRow row)
        {
            var sysId = row.Key.SysId;
            if (!row.Key.Enabled)
            {
                await SetEnabledAsync(sysId, enabled: true).ConfigureAwait(true);
                return;
            }

            if (await RunAsync(LoadAsync).ConfigureAwait(true))
                Disabling = _keys.Find(k => string.Equals(k.Key.SysId, sysId, StringComparison.Ordinal) && k.Key.Enabled);
        }

        /// <summary>Disables the key the user was asked about.</summary>
        internal async Task ConfirmDisableAsync()
        {
            if (Disabling is not { } row) { return; }
            Disabling = null;
            await SetEnabledAsync(row.Key.SysId, enabled: false).ConfigureAwait(true);
        }

        /// <summary>Leaves the key enabled.</summary>
        internal void CancelDisable() => Disabling = null;

        /// <summary>Opens the issue dialog.</summary>
        internal void OpenIssue() => IsIssuing = true;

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
