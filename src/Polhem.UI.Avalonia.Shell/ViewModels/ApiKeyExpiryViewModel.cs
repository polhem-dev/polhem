using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Operators;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>The dialog that sets the last day an API key is valid, or clears it.</summary>
    internal sealed partial class ApiKeyExpiryViewModel : OperatorPageViewModel
    {
        private readonly IOperatorConsoleServer _server;
        private readonly string _sysId;
        private readonly Func<Task> _closed;

        /// <summary>Initializes the dialog with the key's expiry.</summary>
        /// <param name="server">The server.</param>
        /// <param name="row">The key.</param>
        /// <param name="closed">Invoked when the dialog closes, whether or not it saved.</param>
        public ApiKeyExpiryViewModel(IOperatorConsoleServer server, ApiKeyRow row, Func<Task> closed)
        {
            _server = server;
            _sysId = row.Key.SysId;
            _closed = closed;
            Expiry = row.ExpiryDay?.ToDateTime(TimeOnly.MinValue);
        }

        /// <summary>Gets the title.</summary>
        public string Title => ShellLocalizer.Current.Format("Operator_KeyExpiryTitle", _sysId);

        /// <summary>Gets or sets the last day the key is valid, or <c>null</c>.</summary>
        [ObservableProperty]
        public partial DateTime? Expiry { get; set; }

        [RelayCommand]
        private async Task SaveAsync()
        {
            DateTime? expiredAt = Expiry is { } day
                ? OperatorConsoleRules.ExpiryUtc(DateOnly.FromDateTime(day), _server.TimeZone)
                : null;
            if (await RunAsync(() => _server.SetApiKeyExpiryAsync(_sysId, expiredAt)).ConfigureAwait(true))
                await _closed().ConfigureAwait(true);
        }

        [RelayCommand]
        private Task CancelAsync() => IsBusy ? Task.CompletedTask : _closed();
    }
}
