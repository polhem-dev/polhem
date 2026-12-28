using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.Definition.Identity;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Operators;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>The dialog that sets the head company of a deployment for one organization.</summary>
    /// <remarks>The server keeps the group on the deployment's only tenant, which the dialog does not mention.</remarks>
    internal sealed partial class HeadCompanyViewModel : OperatorPageViewModel
    {
        private readonly IOperatorConsoleServer _server;
        private readonly string _current;
        private readonly Func<Task> _closed;

        /// <summary>Initializes the dialog with the head company now.</summary>
        /// <param name="server">The server.</param>
        /// <param name="companies">Every company.</param>
        /// <param name="closed">Invoked when the dialog closes, whether or not it saved.</param>
        public HeadCompanyViewModel(IOperatorConsoleServer server, IReadOnlyList<CompanySummary> companies, Func<Task> closed)
        {
            _server = server;
            _closed = closed;
            _current = companies.FirstOrDefault(company => company.IsHeadCompany)?.CompanyId ?? string.Empty;
            HeadChoices = OperatorChoice.From(OperatorTenantRules.HeadCompanyChoices(OperatorTenantRules.HeadCompanyCandidates(companies), _current,
                ShellLocalizer.Current["Operator_HeadNone"]));
            Head = HeadChoices.First(c => OperatorTenantRules.IsSameId(c.Value, _current));
        }

        /// <summary>Gets the head companies to choose from.</summary>
        public IReadOnlyList<OperatorChoice> HeadChoices { get; }

        /// <summary>Gets or sets the head company.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
        public partial OperatorChoice? Head { get; set; }

        private bool CanSave() => Head is not null && !OperatorTenantRules.IsSameId(Head.Value, _current);

        [RelayCommand(CanExecute = nameof(CanSave))]
        private async Task SaveAsync()
        {
            // A blank tenant is the only one the deployment has.
            if (await RunAsync(() => _server.SetTenantHeadCompanyAsync(string.Empty, Head!.Value)).ConfigureAwait(true))
                await _closed().ConfigureAwait(true);
        }

        [RelayCommand]
        private Task CancelAsync() => IsBusy ? Task.CompletedTask : _closed();
    }
}
