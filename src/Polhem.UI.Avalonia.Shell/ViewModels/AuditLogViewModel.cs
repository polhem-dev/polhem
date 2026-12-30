using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.Core;
using Polhem.Definition.Identity;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Operators;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>
    /// The operator console's audit log: the sign-ins, API anomalies and database anomalies of every company, filtered
    /// and paged.
    /// </summary>
    /// <remarks>
    /// The change and access logs are not offered, and the server refuses them to an operator: they hold a company's own
    /// data. A filter takes effect with the search command; paging keeps the filters of the last search.
    /// </remarks>
    internal sealed partial class AuditLogViewModel : OperatorPageViewModel
    {
        private readonly IOperatorConsoleServer _server;
        private OperatorAuditQuery _query = new(null, null, string.Empty, string.Empty, null, null);
        private bool _hasCompanies;

        /// <summary>Initializes the page and starts reading the sign-ins.</summary>
        /// <param name="server">The server.</param>
        public AuditLogViewModel(IOperatorConsoleServer server)
        {
            ArgumentNullException.ThrowIfNull(server);
            _server = server;
            Companies = BuildCompanies([]);
            Company = Companies[0];
            Kinds = BuildKinds(AuditLogView.SignIn);
            Kind = Kinds[0];
            Loaded = InitializeAsync();
        }

        /// <summary>Gets the first search, so tests can wait for it.</summary>
        internal Task Loaded { get; }

        /// <summary>Gets the log shown.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsSignIn), nameof(IsApiAnomaly), nameof(IsDatabaseAnomaly), nameof(HasCompanyAndUser), nameof(KindLabel))]
        public partial AuditLogView View { get; private set; }

        /// <summary>Gets whether the sign-ins are shown.</summary>
        public bool IsSignIn => View == AuditLogView.SignIn;

        /// <summary>Gets whether the API anomalies are shown.</summary>
        public bool IsApiAnomaly => View == AuditLogView.ApiAnomaly;

        /// <summary>Gets whether the database anomalies are shown.</summary>
        public bool IsDatabaseAnomaly => View == AuditLogView.DatabaseAnomaly;

        /// <summary>Gets whether the log names a company and a user to filter by.</summary>
        public bool HasCompanyAndUser => !IsDatabaseAnomaly;

        /// <summary>Gets the caption of the event or kind filter.</summary>
        public string KindLabel => ShellLocalizer.Current[IsSignIn ? "Operator_Event" : "Operator_Kind"];

        /// <summary>Gets or sets the first day, or <c>null</c>.</summary>
        [ObservableProperty]
        public partial DateTime? FromDay { get; set; }

        /// <summary>Gets or sets the last day, or <c>null</c>.</summary>
        [ObservableProperty]
        public partial DateTime? ToDay { get; set; }

        /// <summary>Gets the companies to filter by: all, the operators' own records, then each company.</summary>
        [ObservableProperty]
        public partial IReadOnlyList<OperatorChoice> Companies { get; private set; }

        /// <summary>Gets or sets the company.</summary>
        [ObservableProperty]
        public partial OperatorChoice? Company { get; set; }

        /// <summary>Gets or sets the account; empty for all.</summary>
        [ObservableProperty]
        public partial string UserId { get; set; } = string.Empty;

        /// <summary>Gets the events or kinds of anomaly to filter by, all first.</summary>
        [ObservableProperty]
        public partial IReadOnlyList<OperatorChoice> Kinds { get; private set; }

        /// <summary>Gets or sets the event or kind of anomaly.</summary>
        [ObservableProperty]
        public partial OperatorChoice? Kind { get; set; }

        /// <summary>Gets the records of the page.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Headers), nameof(IsEmpty))]
        public partial IReadOnlyList<AuditLogRow> Rows { get; private set; } = [];

        /// <summary>Gets the captions of the table.</summary>
        public IReadOnlyList<LabeledValue> Headers => Rows.Count == 0 ? [] : Rows[0].Cells;

        /// <summary>Gets whether no record is listed.</summary>
        public bool IsEmpty => Rows.Count == 0;

        /// <summary>Gets the number of the page, from 1.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PageCaption))]
        [NotifyCanExecuteChangedFor(nameof(PreviousCommand))]
        public partial int PageNumber { get; private set; } = 1;

        /// <summary>Gets whether a later page exists.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(NextCommand))]
        public partial bool HasMore { get; private set; }

        /// <summary>Gets the caption of the page number.</summary>
        public string PageCaption => ShellLocalizer.Current.Format("Operator_PageNumber", PageNumber);

        private async Task InitializeAsync()
        {
            var today = FrameworkClock.Today(_server.TimeZone).ToDateTime(TimeOnly.MinValue);
            FromDay = today.AddDays(-OperatorConsoleRules.DefaultPeriodDays);
            ToDay = today;
            await SearchAsync().ConfigureAwait(true);
        }

        [RelayCommand]
        private async Task ShowViewAsync(AuditLogView view)
        {
            if (IsBusy || view == View) { return; }
            View = view;
            Kinds = BuildKinds(view);
            Kind = Kinds[0];
            await SearchAsync().ConfigureAwait(true);
        }

        [RelayCommand]
        private async Task SearchAsync()
        {
            if (IsBusy) { return; }
            // Rows of an earlier search do not stay under filters they do not match.
            Rows = [];
            PageNumber = 1;
            HasMore = false;
            if (FromDay?.Date > ToDay?.Date)
            {
                ShowText("Operator_PeriodInvalid", isError: true);
                return;
            }

            await RunAsync(async () =>
            {
                _query = OperatorAuditQuery.Create(View, ToDate(FromDay), ToDate(ToDay), Company?.Value ?? string.Empty, UserId,
                    Kind?.Value ?? string.Empty, _server.TimeZone);
                // Until it has succeeded, each search reads the companies again, so one failure does not leave the filter
                // without them.
                if (!_hasCompanies)
                {
                    var selected = Company?.Value;
                    Companies = BuildCompanies(await _server.GetCompaniesAsync().ConfigureAwait(true));
                    Company = Companies.FirstOrDefault(c => c.Value == selected) ?? Companies[0];
                    _hasCompanies = true;
                }
                await LoadAsync(1).ConfigureAwait(true);
            }).ConfigureAwait(true);
        }

        private bool CanGoBack() => PageNumber > 1;

        [RelayCommand(CanExecute = nameof(CanGoBack))]
        private Task<bool> PreviousAsync() => RunAsync(() => LoadAsync(PageNumber - 1));

        private bool CanGoForward() => HasMore;

        [RelayCommand(CanExecute = nameof(CanGoForward))]
        private Task<bool> NextAsync() => RunAsync(() => LoadAsync(PageNumber + 1));

        private async Task LoadAsync(int page)
        {
            var (entries, hasMore) = await _server.QueryAuditLogAsync(View, _query, page).ConfigureAwait(true);
            Rows = [.. entries.Select(e => new AuditLogRow(View, e))];
            PageNumber = page;
            HasMore = hasMore;
        }

        private static DateOnly? ToDate(DateTime? value) => value is { } day ? DateOnly.FromDateTime(day) : null;

        private static IReadOnlyList<OperatorChoice> BuildCompanies(IEnumerable<CompanyListItem> companies) =>
        [
            new(string.Empty, ShellLocalizer.Current["Operator_CompanyAll"]),
            new(OperatorInfo.CompanyPlaceholder, ShellLocalizer.Current["Operator_CompanyOperators"]),
            .. companies.Select(c => new OperatorChoice(c.CompanyId, $"{c.CompanyId} {c.CompanyName}".Trim())),
        ];

        private static IReadOnlyList<OperatorChoice> BuildKinds(AuditLogView view) => view == AuditLogView.SignIn
            ? [new(string.Empty, ShellLocalizer.Current["Operator_EventAll"]),
                .. OperatorConsoleRules.LoginEvents.Select(e => new OperatorChoice(e.ToString(), ShellLocalizer.Current[$"Operator_Event_{e}"]))]
            : [new(string.Empty, ShellLocalizer.Current["Operator_KindAll"]),
                .. OperatorConsoleRules.AnomalyKinds(view).Select(k => new OperatorChoice(k.ToString(), ShellLocalizer.Current[$"Operator_Kind_{k}"]))];
    }
}
