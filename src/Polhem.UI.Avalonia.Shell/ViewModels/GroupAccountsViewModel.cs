using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.Api.Contracts.Form;
using Polhem.Definition.Language;
using Polhem.UI.Avalonia.Shell.Navigation;
using Polhem.UI.Core;
using Polhem.UI.Core.Accounts;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>
    /// The page on which a company of a group manages the head company's accounts that may enter it: the accounts with their
    /// roles here, and a command that turns an account's access off or on.
    /// </summary>
    /// <remarks>
    /// The company neither lets an account in nor changes one, and it assigns the roles on the role form.
    /// </remarks>
    internal sealed partial class GroupAccountsViewModel : OperatorPageViewModel
    {
        private readonly IGroupAccessConnector _connector;
        private readonly bool _canToggle;

        /// <summary>Initializes the page and starts reading the accounts.</summary>
        /// <param name="connector">The connector that reads and changes the accounts.</param>
        /// <param name="context">The user's context, or <c>null</c>.</param>
        public GroupAccountsViewModel(IGroupAccessConnector connector, IUserContext? context)
        {
            ArgumentNullException.ThrowIfNull(connector);
            _connector = connector;
            _canToggle = GroupAccountRules.CanToggle(context);
            CompanyText = GroupAccountRules.Describe(context?.Company);
            Loaded = RunAsync(LoadAsync);
        }

        /// <summary>Gets the first read of the accounts, so tests can wait for it.</summary>
        internal Task Loaded { get; }

        /// <summary>Gets the company the page is about.</summary>
        public string CompanyText { get; }

        /// <summary>Gets the page's title.</summary>
        public string Title { get; } = UIText.Get(PolhemUIText.GroupAccounts);

        /// <summary>Gets the note under the title.</summary>
        public string Hint { get; } = UIText.Get(PolhemUIText.GroupAccountsHint);

        /// <summary>Gets the text shown when no account is let in.</summary>
        public string EmptyText { get; } = UIText.Get(PolhemUIText.GroupAccountsEmpty);

        /// <summary>Gets the caption of the login ids.</summary>
        public string IdCaption { get; } = UIText.Get(PolhemUIText.GroupAccountId);

        /// <summary>Gets the caption of the names.</summary>
        public string NameCaption { get; } = UIText.Get(PolhemUIText.GroupAccountName);

        /// <summary>Gets the caption of the roles.</summary>
        public string RolesCaption { get; } = UIText.Get(PolhemUIText.GroupAccountRoles);

        /// <summary>Gets the caption of the statuses.</summary>
        public string StatusCaption { get; } = UIText.Get(PolhemUIText.GroupAccountStatus);

        /// <summary>Gets the accounts, or <c>null</c> until they are read.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(HasRows))]
        public partial IReadOnlyList<GroupAccountRow>? Rows { get; private set; }

        /// <summary>Gets whether the accounts were read and there is none.</summary>
        public bool IsEmpty => Rows is { Count: 0 };

        /// <summary>Gets whether there is an account to list.</summary>
        public bool HasRows => Rows is { Count: > 0 };

        [RelayCommand]
        private async Task ToggleAsync(GroupAccountRow row)
        {
            if (IsBusy) { return; }
            bool isChanged = await RunChangeAsync(() => _connector.SetGroupAccountEnabledAsync(row.Account.RowId, !row.Account.Enabled))
                .ConfigureAwait(true);
            string refusal = Status;
            // Read again after a refusal as well: the head company may have deleted the grant meanwhile.
            await RunAsync(LoadAsync).ConfigureAwait(true);
            if (!isChanged) { Show(refusal, isError: true); }
        }

        private async Task LoadAsync()
        {
            var response = await _connector.GetGroupAccountsAsync().ConfigureAwait(true);
            Rows = [.. (response.Accounts ?? []).Select(account => new GroupAccountRow(account, _canToggle))];
        }
    }
}
