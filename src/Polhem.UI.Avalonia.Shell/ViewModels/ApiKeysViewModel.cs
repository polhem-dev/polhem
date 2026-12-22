using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Operators;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>
    /// The operator console's API key page: the issued keys with a search box, and dialogs that issue a key, ask before
    /// one is disabled, or set its expiry.
    /// </summary>
    /// <remarks>
    /// Disabling warns when it is the last enabled key: without one the server's API key gate is no longer in force. The
    /// question reads the keys again, so a key another operator just disabled counts.
    /// </remarks>
    internal sealed partial class ApiKeysViewModel : OperatorPageViewModel
    {
        private readonly IOperatorConsoleServer _server;
        private IReadOnlyList<ApiKeyRow> _keys = [];

        /// <summary>Initializes the page and starts reading the keys.</summary>
        /// <param name="server">The server.</param>
        public ApiKeysViewModel(IOperatorConsoleServer server)
        {
            ArgumentNullException.ThrowIfNull(server);
            _server = server;
            Loaded = RunAsync(LoadAsync);
        }

        /// <summary>Gets the first read of the keys, so tests can wait for it.</summary>
        internal Task Loaded { get; }

        /// <summary>Gets or sets the search text.</summary>
        [ObservableProperty]
        public partial string Search { get; set; } = string.Empty;

        /// <summary>Gets the keys that match the search text.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Headers), nameof(IsEmpty))]
        public partial IReadOnlyList<ApiKeyRow> Rows { get; private set; } = [];

        /// <summary>Gets the captions of the table.</summary>
        public IReadOnlyList<LabeledValue> Headers => Rows.Count == 0 ? [] : Rows[0].Cells;

        /// <summary>Gets whether no key is listed.</summary>
        public bool IsEmpty => Rows.Count == 0;

        /// <summary>
        /// Gets the open dialog, or <c>null</c>: an <see cref="IssueApiKeyViewModel"/>, an
        /// <see cref="ApiKeyExpiryViewModel"/> or a <see cref="DisableApiKeyViewModel"/>.
        /// </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasDialog), nameof(HasNoDialog))]
        public partial OperatorPageViewModel? Dialog { get; private set; }

        /// <summary>Gets whether a dialog is open.</summary>
        public bool HasDialog => Dialog is not null;

        /// <summary>Gets whether the page behind the dialogs can be used.</summary>
        public bool HasNoDialog => Dialog is null;

        partial void OnSearchChanged(string value) => ApplySearch();

        [RelayCommand]
        private async Task ToggleAsync(ApiKeyRow row)
        {
            var sysId = row.Key.SysId;
            if (!row.Key.Enabled)
            {
                await SetEnabledAsync(sysId, enabled: true).ConfigureAwait(true);
                return;
            }

            if (!await RunAsync(LoadAsync).ConfigureAwait(true)) { return; }
            if (_keys.Any(k => k.Key.Enabled && string.Equals(k.Key.SysId, sysId, StringComparison.Ordinal)))
            {
                Dialog = new DisableApiKeyViewModel(sysId,
                    ShellLocalizer.Current[OperatorConsoleRules.IsLastEnabled(_keys.Select(k => k.Key), sysId)
                        ? "Operator_KeyDisableLast"
                        : "Operator_KeyDisableMessage"],
                    async confirmed =>
                    {
                        Dialog = null;
                        if (confirmed) { await SetEnabledAsync(sysId, enabled: false).ConfigureAwait(true); }
                    });
            }
        }

        [RelayCommand]
        private void Issue() => Dialog = new IssueApiKeyViewModel(_server, CloseDialogAsync);

        [RelayCommand]
        private void Expiry(ApiKeyRow row) => Dialog = new ApiKeyExpiryViewModel(_server, row, CloseDialogAsync);

        private async Task CloseDialogAsync()
        {
            Dialog = null;
            await RunAsync(LoadAsync).ConfigureAwait(true);
        }

        private Task<bool> SetEnabledAsync(string sysId, bool enabled) => RunChangeAsync(async () =>
        {
            await _server.SetApiKeyEnabledAsync(sysId, enabled).ConfigureAwait(true);
            await LoadAsync().ConfigureAwait(true);
        });

        private async Task LoadAsync()
        {
            var keys = await _server.ListApiKeysAsync().ConfigureAwait(true);
            _keys = [.. keys.Select(k => new ApiKeyRow(k, _server.TimeZone))];
            ApplySearch();
        }

        private void ApplySearch() => Rows = [.. _keys.Where(k => OperatorConsoleRules.Matches(k.Key, Search))];
    }
}
