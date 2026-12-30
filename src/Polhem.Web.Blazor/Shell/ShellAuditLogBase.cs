using Microsoft.AspNetCore.Components;
using Polhem.Api.Core.Messages.AuditLog;
using Polhem.Core;
using Polhem.Definition.Identity;
using Polhem.Definition.Paging;
using Polhem.UI.Core.Operators;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the operator console's audit log, which a UI package draws: the sign-ins, API anomalies and database
    /// anomalies of every company, filtered and paged.
    /// </summary>
    /// <remarks>
    /// The change and access logs are not offered, and the server refuses them to an operator: they hold a company's own
    /// data. A filter takes effect with the search command; paging keeps the filters of the last search, so a value typed
    /// but not searched for does not move the user to another list.
    /// </remarks>
    public abstract class ShellAuditLogBase : ShellOperatorPageBase
    {
        private OperatorAuditQuery _query = new(null, null, string.Empty, string.Empty, null, null);
        private bool _hasCompanies;

        /// <summary>Gets or sets whether the list is drawn as cards.</summary>
        [Parameter]
        public bool IsNarrow { get; set; }

        /// <summary>Gets the logs and their captions, in the order of the tabs.</summary>
        internal static IEnumerable<(AuditLogView View, string Caption)> Views =>
        [
            (AuditLogView.SignIn, PolhemShellText.Get(PolhemShellText.OperatorSignIns)),
            (AuditLogView.ApiAnomaly, PolhemShellText.Get(PolhemShellText.OperatorApiAnomalies)),
            (AuditLogView.DatabaseAnomaly, PolhemShellText.Get(PolhemShellText.OperatorDatabaseAnomalies)),
        ];

        /// <summary>Gets the log shown.</summary>
        internal AuditLogView View { get; private set; }

        /// <summary>Gets whether the log names a company and a user to filter by.</summary>
        internal bool HasCompanyAndUser => View != AuditLogView.DatabaseAnomaly;

        /// <summary>Gets or sets the first day, <c>yyyy-MM-dd</c>, or empty.</summary>
        internal string? FromDay { get; set; }

        /// <summary>Gets or sets the last day, <c>yyyy-MM-dd</c>, or empty.</summary>
        internal string? ToDay { get; set; }

        /// <summary>Gets or sets the company; empty for all, <c>*</c> for the operators' own records.</summary>
        internal string CompanyId { get; set; } = string.Empty;

        /// <summary>Gets or sets the account; empty for all.</summary>
        internal string UserId { get; set; } = string.Empty;

        /// <summary>Gets or sets the name of the event or kind of anomaly; empty for all.</summary>
        internal string Kind { get; set; } = string.Empty;

        /// <summary>Gets the companies to filter by: all, the operators' own records, then each company.</summary>
        internal IReadOnlyList<KeyValuePair<string, string>> CompanyChoices { get; private set; } = [];

        /// <summary>Gets the events or kinds of anomaly to filter by, all first.</summary>
        internal IReadOnlyList<KeyValuePair<string, string>> GetKindChoices() => View == AuditLogView.SignIn
            ? [new(string.Empty, PolhemShellText.Get(PolhemShellText.OperatorEventAll)),
                .. OperatorConsoleRules.LoginEvents.Select(e => new KeyValuePair<string, string>(e.ToString(), PolhemShellText.Get(e)))]
            : [new(string.Empty, PolhemShellText.Get(PolhemShellText.OperatorKindAll)),
                .. OperatorConsoleRules.AnomalyKinds(View).Select(k => new KeyValuePair<string, string>(k.ToString(), PolhemShellText.Get(k)))];

        /// <summary>Gets the caption of the event or kind filter.</summary>
        internal string KindLabel
            => PolhemShellText.Get(View == AuditLogView.SignIn ? PolhemShellText.OperatorEvent : PolhemShellText.OperatorKind);

        /// <summary>Gets the rows of the page.</summary>
        internal IReadOnlyList<AuditLogEntry> Entries { get; private set; } = [];

        /// <summary>Gets the number of the page, from 1.</summary>
        internal int PageNumber { get; private set; } = 1;

        /// <summary>Gets whether a later page exists.</summary>
        internal bool HasMore { get; private set; }

        /// <summary>Gets the caption of the page number.</summary>
        internal string PageCaption => PolhemShellText.Format(PolhemShellText.OperatorPageNumber, PageNumber);

        /// <inheritdoc/>
        protected override async Task OnInitializedAsync()
        {
            BuildCompanyChoices([]);
            var today = FrameworkClock.Today(TimeZone);
            FromDay = OperatorConsoleRules.FormatDay(today.AddDays(-OperatorConsoleRules.DefaultPeriodDays));
            ToDay = OperatorConsoleRules.FormatDay(today);
            await SearchAsync().ConfigureAwait(true);
        }

        /// <summary>Shows another log with the same period, company and account.</summary>
        /// <param name="view">The log.</param>
        internal async Task ShowAsync(AuditLogView view)
        {
            if (IsBusy || view == View) { return; }
            View = view;
            Kind = string.Empty;
            await SearchAsync().ConfigureAwait(true);
        }

        /// <summary>Reads the first page with the filters entered.</summary>
        internal async Task SearchAsync()
        {
            if (IsBusy) { return; }
            // Rows of an earlier search do not stay under filters they do not match.
            Entries = [];
            PageNumber = 1;
            HasMore = false;
            if (!OperatorConsoleRules.TryParseDay(FromDay, out var from) || !OperatorConsoleRules.TryParseDay(ToDay, out var to))
            {
                Error = PolhemShellText.Get(PolhemShellText.OperatorDateInvalid);
                return;
            }
            if (from > to)
            {
                Error = PolhemShellText.Get(PolhemShellText.OperatorPeriodInvalid);
                return;
            }
            await RunAsync(async token =>
            {
                _query = OperatorAuditQuery.Create(View, from, to, CompanyId, UserId, Kind, TimeZone);
                // Until it has succeeded, each search reads the companies again, so one failure does not leave the filter
                // without them.
                if (!_hasCompanies)
                {
                    var companies = await Client.AuditLog.GetAuditCompaniesAsync(new GetAuditCompaniesRequest(), token).ConfigureAwait(true);
                    BuildCompanyChoices(companies.Companies ?? []);
                    _hasCompanies = true;
                }
                await LoadAsync(1, token).ConfigureAwait(true);
            }).ConfigureAwait(true);
        }

        /// <summary>Reads another page of the last search.</summary>
        /// <param name="page">The number of the page.</param>
        internal Task GoToPageAsync(int page) => page < 1 ? Task.CompletedTask : RunAsync(token => LoadAsync(page, token));

        private async Task LoadAsync(int page, CancellationToken cancellationToken)
        {
            var paging = new PagingOptions { Page = page, PageSize = OperatorConsoleRules.AuditPageSize };
            var response = await (View switch
            {
                AuditLogView.SignIn => Client.AuditLog.GetCrossCompanyLoginLogAsync(new GetCrossCompanyLoginLogRequest
                {
                    FromUtc = _query.FromUtc,
                    ToUtc = _query.ToUtc,
                    CompanyId = _query.CompanyId,
                    UserId = _query.UserId,
                    Event = _query.Event,
                    Paging = paging,
                }, cancellationToken),
                AuditLogView.ApiAnomaly => Client.AuditLog.GetCrossCompanyApiAnomalyLogAsync(new GetCrossCompanyApiAnomalyLogRequest
                {
                    FromUtc = _query.FromUtc,
                    ToUtc = _query.ToUtc,
                    CompanyId = _query.CompanyId,
                    UserId = _query.UserId,
                    Kind = _query.Kind,
                    Paging = paging,
                }, cancellationToken),
                _ => Client.AuditLog.GetDbAnomalyLogAsync(new GetDbAnomalyLogRequest
                {
                    FromUtc = _query.FromUtc,
                    ToUtc = _query.ToUtc,
                    Kind = _query.Kind,
                    Paging = paging,
                }, cancellationToken),
            }).ConfigureAwait(true);
            Entries = AuditLogEntry.Read(response.Table);
            PageNumber = page;
            HasMore = response.Paging?.HasMore ?? false;
        }

        private void BuildCompanyChoices(IEnumerable<CompanyListItem> companies) => CompanyChoices =
        [
            new(string.Empty, PolhemShellText.Get(PolhemShellText.OperatorCompanyAll)),
            new(OperatorInfo.CompanyPlaceholder, PolhemShellText.Get(PolhemShellText.OperatorCompanyOperators)),
            .. companies.Select(c => new KeyValuePair<string, string>(c.CompanyId, $"{c.CompanyId} {c.CompanyName}".Trim())),
        ];
    }
}
