using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.Definition.Security;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Operators;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>
    /// The dialog that issues an API key: the key's id, name, type, contact and expiry, then the complete key.
    /// </summary>
    /// <remarks>
    /// IMPORTANT: the server keeps only a hash, so the complete key is shown once and lives only here. Once it is shown
    /// the dialog closes only after the operator confirmed having stored it.
    /// </remarks>
    internal sealed partial class IssueApiKeyViewModel : OperatorPageViewModel
    {
        private readonly IOperatorConsoleServer _server;
        private readonly Func<Task> _closed;

        /// <summary>Initializes the dialog.</summary>
        /// <param name="server">The server.</param>
        /// <param name="isFirstKey">Whether no key is enabled, so issuing one puts the API key gate in force.</param>
        /// <param name="closed">Invoked when the dialog closes, whether or not it issued a key.</param>
        public IssueApiKeyViewModel(IOperatorConsoleServer server, bool isFirstKey, Func<Task> closed)
        {
            _server = server;
            _closed = closed;
            IsFirstKey = isFirstKey;
            KeyTypes = [.. new[] { ApiKeyType.Internal, ApiKeyType.ThirdParty }.Select(t => new OperatorChoice(t.ToString(), ApiKeyRow.TypeText(t)))];
            KeyType = KeyTypes[0];
        }

        /// <summary>Gets whether the dialog warns that issuing the key puts the server's API key gate in force.</summary>
        public bool IsFirstKey { get; }

        /// <summary>Gets the types a key can be issued with.</summary>
        public IReadOnlyList<OperatorChoice> KeyTypes { get; }

        /// <summary>Gets or sets the key's id.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(IssueCommand))]
        public partial string KeyId { get; set; } = string.Empty;

        /// <summary>Gets or sets the name of the application that uses the key.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(IssueCommand))]
        public partial string KeyName { get; set; } = string.Empty;

        /// <summary>Gets or sets who uses the key.</summary>
        [ObservableProperty]
        public partial OperatorChoice KeyType { get; set; }

        /// <summary>Gets or sets the contact.</summary>
        [ObservableProperty]
        public partial string Contact { get; set; } = string.Empty;

        /// <summary>Gets or sets the last day the key is valid, or <c>null</c>.</summary>
        [ObservableProperty]
        public partial DateTime? Expiry { get; set; }

        /// <summary>Gets the complete key once it is issued.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsIssued), nameof(IsNotIssued))]
        [NotifyCanExecuteChangedFor(nameof(IssueCommand), nameof(CloseCommand))]
        public partial string Secret { get; private set; } = string.Empty;

        /// <summary>Gets whether the complete key is shown.</summary>
        public bool IsIssued => Secret.Length > 0;

        /// <summary>Gets whether the inputs are shown.</summary>
        public bool IsNotIssued => !IsIssued;

        /// <summary>Gets or sets whether the operator confirmed having stored the key.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(CloseCommand))]
        public partial bool IsStored { get; set; }

        /// <summary>Gets what the last copy came to.</summary>
        [ObservableProperty]
        public partial string CopyResult { get; private set; } = string.Empty;

        /// <summary>Reports whether the view copied the key to the clipboard.</summary>
        /// <param name="copied">Whether it did.</param>
        public void ReportCopy(bool copied)
            => CopyResult = ShellLocalizer.Current[copied ? "Operator_KeyCopied" : "Operator_KeyCopyFailed"];

        private bool CanIssue() => IsNotIssued && !string.IsNullOrWhiteSpace(KeyId) && !string.IsNullOrWhiteSpace(KeyName);

        [RelayCommand(CanExecute = nameof(CanIssue))]
        private Task<bool> IssueAsync() => RunAsync(async () =>
        {
            DateTime? expiredAt = Expiry is { } day
                ? OperatorConsoleRules.ExpiryUtc(DateOnly.FromDateTime(day), _server.TimeZone)
                : null;
            Secret = await _server.CreateApiKeyAsync(KeyId.Trim(), KeyName.Trim(), Enum.Parse<ApiKeyType>(KeyType.Value),
                Contact.Trim(), expiredAt).ConfigureAwait(true);
        });

        private bool CanClose() => IsNotIssued || IsStored;

        [RelayCommand(CanExecute = nameof(CanClose))]
        private Task CloseAsync() => IsBusy ? Task.CompletedTask : _closed();
    }
}
