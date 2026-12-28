using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.Api.Core.Messages.System;
using Polhem.UI.Avalonia.Shell.Operators;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>The dialog that adds a company with its first administrator.</summary>
    /// <remarks>
    /// What the values must look like, the length of the password included, is the server's to decide; its message is
    /// shown and what the operator typed stays.
    /// </remarks>
    internal sealed partial class AddCompanyViewModel : OperatorPageViewModel
    {
        private readonly IOperatorConsoleServer _server;
        private readonly Func<Task> _closed;

        /// <summary>Initializes the dialog.</summary>
        /// <param name="server">The server.</param>
        /// <param name="databaseIds">The databases the company can use.</param>
        /// <param name="tenant">The choice of the company's tenant, or <c>null</c> on a deployment for one organization.</param>
        /// <param name="closed">Invoked when the dialog closes, whether or not it added a company.</param>
        public AddCompanyViewModel(IOperatorConsoleServer server, IReadOnlyList<string> databaseIds, TenantChoiceViewModel? tenant, Func<Task> closed)
        {
            Tenant = tenant;
            tenant?.PropertyChanged += (_, _) => AddCommand.NotifyCanExecuteChanged();
            _server = server;
            _closed = closed;
            DatabaseIds = databaseIds;
            // With several databases the operator has to choose: a company cannot change its database afterwards.
            if (databaseIds.Count == 1) { DatabaseId = databaseIds[0]; }
        }

        /// <summary>Gets the databases the company can use.</summary>
        public IReadOnlyList<string> DatabaseIds { get; }

        /// <summary>
        /// Gets the choice of the company's tenant, or <c>null</c> on a deployment for one organization. Nothing is chosen at
        /// first, also when the list is filtered: which customer gets the company is the operator's to say.
        /// </summary>
        public TenantChoiceViewModel? Tenant { get; }

        /// <summary>Gets whether a company can be added at all.</summary>
        public bool CanFill => !HasNoTenants && DatabaseIds.Count > 0;

        /// <summary>Gets whether there is no tenant the company could belong to.</summary>
        public bool HasNoTenants => Tenant is { Choices.Count: 0 };

        /// <summary>Gets whether no database is left for a new company.</summary>
        public bool HasNoDatabases => !HasNoTenants && DatabaseIds.Count == 0;

        /// <summary>Gets or sets the company's database.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddCommand))]
        public partial string? DatabaseId { get; set; }

        /// <summary>Gets or sets the company's id.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddCommand))]
        public partial string CompanyId { get; set; } = string.Empty;

        /// <summary>Gets or sets the company's name.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddCommand))]
        public partial string CompanyName { get; set; } = string.Empty;

        /// <summary>Gets or sets the administrator's login id.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddCommand))]
        public partial string AdministratorId { get; set; } = string.Empty;

        /// <summary>Gets or sets the administrator's name.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddCommand))]
        public partial string AdministratorName { get; set; } = string.Empty;

        /// <summary>Gets or sets the administrator's password.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddCommand))]
        public partial string Password { get; set; } = string.Empty;

        /// <summary>Gets or sets the administrator's password again.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddCommand))]
        public partial string ConfirmPassword { get; set; } = string.Empty;

        private bool CanAdd() => (Tenant is null || !string.IsNullOrEmpty(Tenant.TenantId))
            && !string.IsNullOrEmpty(DatabaseId)
            && !string.IsNullOrWhiteSpace(CompanyId)
            && !string.IsNullOrWhiteSpace(CompanyName)
            && !string.IsNullOrWhiteSpace(AdministratorId)
            && !string.IsNullOrWhiteSpace(AdministratorName)
            && !string.IsNullOrEmpty(Password)
            && !string.IsNullOrEmpty(ConfirmPassword);

        [RelayCommand(CanExecute = nameof(CanAdd))]
        private async Task AddAsync()
        {
            if (IsBusy) { return; }
            if (!string.Equals(Password, ConfirmPassword, StringComparison.Ordinal))
            {
                ShowText("Operator_CompanyPasswordMismatch", isError: true);
                return;
            }
            var request = new AddCompanyRequest
            {
                CompanyId = CompanyId.Trim(),
                CompanyName = CompanyName.Trim(),
                CompanyDatabaseId = DatabaseId!,
                TenantId = Tenant?.TenantId ?? string.Empty,
                AdministratorId = AdministratorId.Trim(),
                AdministratorName = AdministratorName.Trim(),
                AdministratorPassword = Password,
            };
            if (await RunAsync(() => _server.AddCompanyAsync(request)).ConfigureAwait(true))
                await CloseAsync().ConfigureAwait(true);
        }

        [RelayCommand]
        private Task CloseAsync()
        {
            if (IsBusy) { return Task.CompletedTask; }
            Password = string.Empty;
            ConfirmPassword = string.Empty;
            return _closed();
        }
    }
}
