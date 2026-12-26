using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Operators;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>The dialog that changes a company's name. The id and the database cannot be changed.</summary>
    internal sealed partial class RenameCompanyViewModel : OperatorPageViewModel
    {
        private readonly IOperatorConsoleServer _server;
        private readonly string _companyId;
        private readonly Func<Task> _closed;

        /// <summary>Initializes the dialog with the company's name.</summary>
        /// <param name="server">The server.</param>
        /// <param name="row">The company.</param>
        /// <param name="closed">Invoked when the dialog closes, whether or not it saved.</param>
        public RenameCompanyViewModel(IOperatorConsoleServer server, CompanyRow row, Func<Task> closed)
        {
            _server = server;
            _companyId = row.Company.CompanyId;
            _closed = closed;
            CompanyName = row.Company.CompanyName;
        }

        /// <summary>Gets the title.</summary>
        public string Title => ShellLocalizer.Current.Format("Operator_CompanyRenameTitle", _companyId);

        /// <summary>Gets or sets the company's name.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
        public partial string CompanyName { get; set; }

        private bool CanSave() => !string.IsNullOrWhiteSpace(CompanyName);

        [RelayCommand(CanExecute = nameof(CanSave))]
        private async Task SaveAsync()
        {
            if (await RunAsync(() => _server.RenameCompanyAsync(_companyId, CompanyName.Trim())).ConfigureAwait(true))
                await _closed().ConfigureAwait(true);
        }

        [RelayCommand]
        private Task CancelAsync() => IsBusy ? Task.CompletedTask : _closed();
    }
}
