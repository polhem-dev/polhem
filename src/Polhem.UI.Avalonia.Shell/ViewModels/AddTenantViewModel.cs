using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.UI.Avalonia.Shell.Operators;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>The dialog that adds a tenant.</summary>
    /// <remarks>What the values must look like is the server's to decide; its message is shown and what the operator typed stays.</remarks>
    /// <param name="server">The server.</param>
    /// <param name="closed">Invoked when the dialog closes, whether or not it added a tenant.</param>
    internal sealed partial class AddTenantViewModel(IOperatorConsoleServer server, Func<Task> closed) : OperatorPageViewModel
    {
        /// <summary>Gets or sets the tenant's id.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddCommand))]
        public partial string TenantId { get; set; } = string.Empty;

        /// <summary>Gets or sets the tenant's name.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddCommand))]
        public partial string TenantName { get; set; } = string.Empty;

        private bool CanAdd() => !string.IsNullOrWhiteSpace(TenantId) && !string.IsNullOrWhiteSpace(TenantName);

        [RelayCommand(CanExecute = nameof(CanAdd))]
        private async Task AddAsync()
        {
            if (await RunAsync(() => server.AddTenantAsync(TenantId.Trim(), TenantName.Trim())).ConfigureAwait(true))
                await closed().ConfigureAwait(true);
        }

        [RelayCommand]
        private Task CancelAsync() => IsBusy ? Task.CompletedTask : closed();
    }
}
