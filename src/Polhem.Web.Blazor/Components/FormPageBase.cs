using System.Globalization;
using Polhem.Api.Client;
using Polhem.Api.Client.Definitions;
using System.Data;
using Polhem.Api.Client.Connectors;
using Polhem.Definition.Forms;
using Polhem.Definition.Language;
using Polhem.Definition.Layouts;
using Polhem.UI.Core;
using Polhem.UI.Core.Accounts;
using Polhem.UI.Core.Fields;
using Polhem.UI.Core.Permissions;
using Polhem.Definition.Settings;
using Polhem.UI.Core.DataObjects;
using Polhem.Web.Blazor.DataObjects;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Polhem.UI.Core.Editing;
using Polhem.Definition.Numbers;
using Polhem.UI.Core.Lists;

namespace Polhem.Web.Blazor.Components
{
    /// <summary>
    /// The state and commands of a form page, which a UI package renders. It shows one program as a list or as one
    /// record over a <see cref="FormDataObject"/> with its detail grids, one at a time, as the Avalonia <c>ListView</c>
    /// and <c>FormView</c> do.
    /// </summary>
    /// <remarks>
    /// FormPage calls with the circuit's <see cref="PolhemApiClient"/>, so it acts as whoever signed in
    /// on that client (through <see cref="SystemApiConnector.LoginAsync"/>). Before a sign-in it calls anonymously, and the
    /// backend BO methods being called must then declare
    /// <see cref="Polhem.Definition.Security.ApiAccessRequirement.Anonymous"/> themselves.
    /// <para>
    /// Captions, the toolbar text and the display of numbers and dates follow the circuit's
    /// <see cref="CultureInfo.CurrentUICulture"/> and <see cref="CultureInfo.CurrentCulture"/>; the
    /// captions do because the page assembles its definitions through a
    /// <see cref="FormDefinitionLoader"/> (see <see cref="DefinitionLoader"/>). A
    /// host applies the signed-in user's culture — <see cref="Polhem.Api.Core.Messages.System.LoginResponse.Culture"/>
    /// — through ASP.NET Core request localization (for example a culture cookie set after sign-in),
    /// because a circuit's culture is fixed when it starts. The page localizes when it initializes;
    /// a language switch takes effect on pages opened afterwards.
    /// </para>
    /// <para>
    /// The list's toolbar has View, New, Edit and Delete; a click selects a row and a double-click opens it with
    /// View. The record opens in <see cref="SingleFormMode.View"/> after View, in <see cref="SingleFormMode.Edit"/>
    /// after Edit and in <see cref="SingleFormMode.Add"/> after New, so each field's
    /// <see cref="Polhem.Definition.Layouts.LayoutField.AllowEditModes"/> applies. A viewed record has Back; an edited one has Save and Cancel.
    /// A save that succeeds, Cancel and Back return to the list, which reloads after a save; Cancel discards the
    /// edits. Delete removes the selected row from the list, after asking the user unless <see cref="ConfirmDelete"/> is off.
    /// </para>
    /// <para>
    /// The form of the login accounts (<see cref="Polhem.Definition.SysProgIds.User"/>) also has Reset password, for a
    /// user who may update accounts. It opens by itself after a new account is saved. That form has no Delete, and the
    /// user's own account cannot be disabled. In the head company of a group it also has Company access, which sets the
    /// companies an account may enter.
    /// </para>
    /// <para>
    /// Save checks the fields marked <see cref="FormField.Required"/> first, through
    /// <see cref="RequiredFieldCheck"/>. When any is empty the page names them above the toolbar and
    /// sends nothing; the form stays open for the user to fill them in.
    /// </para>
    /// <para>
    /// On a viewed record, double-clicking a relation field opens the record it points at in a
    /// dialog, read-only, when the user may read that form; otherwise the page names the
    /// form in a notice. Closing the dialog leaves the viewed record as it was.
    /// </para>
    /// </remarks>
    public abstract partial class FormPageBase : ComponentBase, IDisposable
    {
        private bool _disposed;
        private FormSchema? _schema;
        private FormLayout? _formLayout;
        private LayoutGrid? _listLayout;
        private IReadOnlyList<LayoutField> _ownLockedFields = [];
        private FormDataObject? _dataObject;
        private FormLiveComputation? _liveComputation;
        private RoundingContext? _roundingContext;
        private DataTable? _listRows;
        private string? _error;
        // A message for the user that leaves the form on screen, unlike `_error`, which replaces it and is kept for a
        // page that could not load.
        private string? _notice;
        // Which field's server callback showed `_notice`, so a clean answer for that field takes it down.
        private readonly FieldValueChangeNotice _valueChangeNotice = new();
        private bool _isInitializing = true;
        private bool _isBusy;
        // Whether the record is on screen instead of the list, and the mode it was opened in.
        private bool _isShowingRecord;
        private SingleFormMode _recordMode = SingleFormMode.View;
        // The list row the toolbar acts on.
        private Guid? _selectedRowId;
        // The related record open in a dialog over the viewed one.
        private RelationTarget? _relation;
        // The row the delete question is open for. Captured so the answer acts on the row the user was asked about.
        private Guid? _pendingDeleteRowId;
        private bool _focusCancelDelete;
        private bool _isViewportCompact;
        private bool _hasLoaded;
        private string? _loadedProgId;
        private FormDefinitionLoader? _loadedDefinitionLoader;
        private int _loadVersion;

        /// <summary>Gets the program's schema, or <c>null</c> until it loads.</summary>
        internal FormSchema? Schema => _schema;

        /// <summary>Gets the layout a record renders from, or <c>null</c> until it loads.</summary>
        internal FormLayout? RecordLayout => _formLayout;

        /// <summary>Gets the layout of the list, or <c>null</c> until it loads.</summary>
        internal LayoutGrid? ListLayout => _listLayout;

        /// <summary>Gets the data object of the record, or <c>null</c> until the form loads.</summary>
        internal FormDataObject? DataObject => _dataObject;

        /// <summary>Gets the rounding context numbers preview with, or <c>null</c> until it loads.</summary>
        internal RoundingContext? RoundingContext => _roundingContext;

        /// <summary>Gets the rows of the list page on screen, or <c>null</c>.</summary>
        internal DataTable? ListRows => _listRows;

        /// <summary>Gets the message of a page that could not load, which replaces the form, or <c>null</c>.</summary>
        internal string? Error => _error;

        /// <summary>Gets a message for the user that leaves the form on screen, or <c>null</c>.</summary>
        internal string? Notice => _notice;

        /// <summary>Gets a value indicating whether the form is still loading.</summary>
        internal bool IsInitializing => _isInitializing;

        /// <summary>Gets a value indicating whether a call to the backend is running.</summary>
        internal bool IsBusy => _isBusy;

        /// <summary>Gets a value indicating whether the record is on screen instead of the list.</summary>
        internal bool IsShowingRecord => _isShowingRecord;

        /// <summary>Gets the list row the toolbar acts on, or <c>null</c>.</summary>
        internal Guid? SelectedRowId => _selectedRowId;

        /// <summary>Gets the related record open in a dialog over the viewed one, or <c>null</c>.</summary>
        internal RelationTarget? Relation => _relation;

        /// <summary>Gets the row the delete question is open for, or <c>null</c>.</summary>
        internal Guid? PendingDeleteRowId => _pendingDeleteRowId;

        /// <summary>Gets the paging position and the sort of the list.</summary>
        internal ListPagingState Paging => _paging;

        /// <summary>
        /// Gets or sets the program identifier (e.g. "Employee"). Drives the
        /// FormSchema lookup and the connector creation.
        /// </summary>
        [Parameter, EditorRequired]
        public string ProgId { get; set; } = string.Empty;

        [Inject]
        private PolhemApiClient Client { get; set; } = default!;

        [Inject]
        private IBlazorDefinitionOptions Options { get; set; } = default!;

        // Nullable: a component created outside a renderer has no services, and still renders.
        [Inject]
        private IServiceProvider? Services { get; set; }

        // Nullable for the same reason; the cards then stay where they are.
        [Inject]
        private IJSRuntime? JS { get; set; }

        /// <summary>Gets the localized text of <paramref name="key"/>.</summary>
        /// <param name="key">A <see cref="PolhemUIText"/> key.</param>
        /// <returns>The text.</returns>
        internal string Text(string key) => PolhemUIText.Get(PolhemBlazorText.GetLocalizer(Services), key);

        /// <summary>
        /// Gets or sets the assembler that turns raw definitions into a localized schema and a
        /// runtime layout, for this page only. <c>null</c> — the default — uses one over the circuit's
        /// client, unless the host
        /// turned off <see cref="IBlazorDefinitionOptions.UseDefinitionLoader"/>; with neither, the page
        /// renders the schema and the layout exactly as stored.
        /// </summary>
        /// <remarks>
        /// A loader localizes the captions in the circuit's UI culture and applies the tenant's
        /// customized layout and the framework's number formats. Pass one here to change how a
        /// single page assembles, for example to give it a
        /// <see cref="FormDefinitionLoader.CompanyAccessor"/>.
        /// </remarks>
        [Parameter]
        public FormDefinitionLoader? DefinitionLoader { get; set; }

        /// <summary>
        /// Gets or sets whether the form renders in its compact layout, or <c>null</c> — the default — to decide
        /// from the viewport the UI package measures. A value set here wins over the
        /// viewport.
        /// </summary>
        [Parameter]
        public bool? IsCompact { get; set; }

        /// <summary>
        /// Gets or sets whether Delete asks the user before deleting the selected record. Defaults to <c>true</c>.
        /// </summary>
        [Parameter]
        public bool ConfirmDelete { get; set; } = true;

        /// <summary>
        /// Gets or sets the viewport width, in CSS pixels, below which the form renders in its compact layout
        /// while <see cref="IsCompact"/> is <c>null</c>. Defaults to
        /// <see cref="CompactViewportObserver.DefaultCompactWidthThreshold"/>.
        /// </summary>
        [Parameter]
        public double CompactWidthThreshold { get; set; } = CompactViewportObserver.DefaultCompactWidthThreshold;

        /// <summary>
        /// Gets or sets the detail grids' editing model outside the compact layout, which always edits in
        /// <see cref="GridEditMode.EditForm"/>. Defaults to <see cref="GridEditMode.InCell"/>.
        /// </summary>
        [Parameter]
        public GridEditMode DetailEditMode { get; set; } = GridEditMode.InCell;

        // The list's commands wait while a call runs or the delete question is open.
        /// <summary>Gets a value indicating whether the list's commands wait, because a call runs or the delete question is open.</summary>
        internal bool IsListLocked => _isBusy || _pendingDeleteRowId is not null;

        /// <summary>Gets a value indicating whether the form renders in its compact layout.</summary>
        internal bool EffectiveIsCompact => IsCompact ?? _isViewportCompact;

        /// <inheritdoc/>
        /// <remarks>
        /// The page loads when it first renders and again whenever <see cref="ProgId"/> or
        /// <see cref="DefinitionLoader"/> changes, because a host that routes several programs to one page
        /// (<c>/form/{ProgId}</c>) keeps the same component instance and only sets new parameters.
        /// </remarks>
        protected override async Task OnParametersSetAsync()
        {
            if (_hasLoaded
                && string.Equals(_loadedProgId, ProgId, StringComparison.Ordinal)
                && ReferenceEquals(_loadedDefinitionLoader, DefinitionLoader))
                return;

            _hasLoaded = true;
            _loadedProgId = ProgId;
            _loadedDefinitionLoader = DefinitionLoader;
            await LoadFormAsync().ConfigureAwait(true);
        }

        /// <inheritdoc/>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (_scrollCardsToTop)
            {
                _scrollCardsToTop = false;
                await ScrollCardsToTopAsync().ConfigureAwait(true);
            }
            if (!_focusCancelDelete) return;
            _focusCancelDelete = false;
            await FocusDeleteCancelAsync().ConfigureAwait(true);
        }

        /// <summary>
        /// Moves the focus to the safe answer of the delete question after it opens, so a stray Enter or Space does not
        /// go ahead. A UI package whose dialog does not do this itself overrides it.
        /// </summary>
        /// <param name="cancellationToken">A token that cancels the operation.</param>
        /// <returns>The operation.</returns>
        internal virtual Task FocusDeleteCancelAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        /// <inheritdoc />
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Detaches the page from its form.
        /// </summary>
        /// <param name="disposing"><c>true</c> when called from <see cref="Dispose()"/>.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;
            _disposed = true;
            if (disposing)
                DetachForm();
        }

        private async Task LoadFormAsync()
        {
            // A load that a newer one overtook leaves the page to the newer one.
            int version = ++_loadVersion;
            DetachForm();
            _schema = null;
            _formLayout = null;
            _listLayout = null;
            _dataObject = null;
            _liveComputation = null;
            _roundingContext = null;
            _listRows = null;
            _cardRows.Clear();
            _paging = new ListPagingState();
            ResetCriteria(null);
            _isListPaged = false;
            _error = null;
            _notice = null;
            _isShowingRecord = false;
            _recordMode = SingleFormMode.View;
            _selectedRowId = null;
            _relation = null;
            // An open question belongs to the previous program; answering it must not delete from the new one.
            _pendingDeleteRowId = null;
            _passwordRowId = null;
            CompanyAccessRowId = null;
            _isInitializing = true;

            if (string.IsNullOrWhiteSpace(ProgId))
            {
                _error = "FormPage.ProgId must be set.";
                _isInitializing = false;
                return;
            }
            if (IsGroupAccountsPage)
            {
                _isInitializing = false;
                return;
            }

            try
            {
                var loader = BlazorDefinitions.CreateLoader(Client, Options, DefinitionLoader);
                // Without a loader both definitions are fetched exactly as stored. With one, both
                // layers of language and layout are fetched and assembled, so the captions are in the
                // circuit's language and tenant customization takes effect.
                var schema = await BlazorDefinitions.LoadSchemaAsync(Client, loader, ProgId).ConfigureAwait(true)
                    ?? throw new InvalidOperationException($"No FormSchema definition found for '{ProgId}'.");
                var formLayout = await BlazorDefinitions
                    .LoadFormLayoutAsync(Client, loader, ProgId, schema).ConfigureAwait(true);
                // The layout is this page's own (the loader clones, the direct fetch deserializes), so the
                // sensitive fields are degraded in place.
                var capabilities = UserContext?.Capabilities;
                LayoutCapabilityApplier.Apply(formLayout, schema, capabilities);
                var listLayout = schema.GetListLayout();
                LayoutCapabilityApplier.ApplyGrid(listLayout, schema, capabilities);

                // Live preview recomputes computed fields as the user edits. The rounding context (company
                // decimals, currency and unit masters) aligns previews and the numeric editors to the server,
                // which still rounds authoritatively on save.
                var roundingContext = await BlazorDefinitions
                    .LoadRoundingContextAsync(Client, loader, UserContext?.Company).ConfigureAwait(true);
                // The user's default saved query applies before the first page is read.
                ResetCriteria(schema);
                await LoadUserQueriesAsync(version).ConfigureAwait(true);
                if (version != _loadVersion) return;
                var list = await Client.Form(ProgId)
                    .GetListAsync(ListSelectFields.For(schema), filter: CreateListFilter(), paging: _paging.CreateOptions(1))
                    .ConfigureAwait(true);
                if (version != _loadVersion) return;

                _schema = schema;
                _formLayout = formLayout;
                _ownLockedFields = AccountFormRules.FindOwnLockedFields(ProgId, formLayout);
                _listLayout = listLayout;
                _roundingContext = roundingContext;
                _listRows = list.Table;
                _paging.Apply(1, list.Paging);
                if (EffectiveIsCompact)
                {
                    ShowCardPage(1, list.Table);
                    // The first load can run before the browser is connected, so it scrolls after the render.
                    _scrollCardsToTop = true;
                }
                _isListPaged = list.Paging is not null;
                _dataObject = new FormDataObject(
                    schema, Client.Form(ProgId), () => Client.Session.Credentials.UserTimeZoneId);
                _liveComputation = new FormLiveComputation(
                    schema, roundingContext, timeZoneProvider: () => Client.Session.Credentials.UserTimeZoneId);
                // Subscribed once per load because the data object keeps these events across DataSet
                // replacements on Load, New and Save.
                _liveComputation.Degraded += OnLiveComputationDegraded;
                _dataObject.FieldValueChanged += OnLiveFieldValueChanged;
                _dataObject.RowEditFieldChanged += OnLiveFieldValueChanged;
                _dataObject.RowAdded += OnLiveRowAdded;
                _dataObject.RowDeleted += OnLiveRowsRemoved;
                _dataObject.RowEditCanceled += OnLiveRowsRemoved;
                _dataObject.FieldValueChangeApplied += OnFieldValueChangeApplied;
                _dataObject.FieldValueChangeFailed += OnFieldValueChangeFailed;
            }
            catch (Exception ex)
            {
                // Boundary: the page shows why the form could not be loaded; an escaped exception would end the circuit.
                if (version == _loadVersion) _error = ex.Message;
            }
            finally
            {
                if (version == _loadVersion) _isInitializing = false;
            }
        }

        // Unhooks the previous program's data object, so its late callbacks no longer re-render this page.
        private void DetachForm()
        {
            if (_liveComputation is not null)
                _liveComputation.Degraded -= OnLiveComputationDegraded;
            if (_dataObject is null) return;
            _dataObject.FieldValueChanged -= OnLiveFieldValueChanged;
            _dataObject.RowEditFieldChanged -= OnLiveFieldValueChanged;
            _dataObject.RowAdded -= OnLiveRowAdded;
            _dataObject.RowDeleted -= OnLiveRowsRemoved;
            _dataObject.RowEditCanceled -= OnLiveRowsRemoved;
            _dataObject.FieldValueChangeApplied -= OnFieldValueChangeApplied;
            _dataObject.FieldValueChangeFailed -= OnFieldValueChangeFailed;
        }

        // Nullable: a page rendered without AddPolhemBlazor has no context and treats the user as unrestricted.
        private IUserContext? UserContext => Services?.GetService<IUserContext>();

        // Whether the user may run a toolbar command. The backend still checks the call itself.
        /// <summary>Determines whether the user may run a toolbar command. The backend still checks the call itself.</summary>
        /// <param name="action">The command's action.</param>
        /// <returns>Whether to offer the command.</returns>
        internal bool Can(PermissionActions action)
            => AccountFormRules.Offers(ProgId, action)
                && (_schema is null || ElementCapabilityResolver.Default.CanPerform(_schema, action, UserContext?.ProgramCapabilities));

        /// <summary>Gets the mode the form renders in.</summary>
        internal SingleFormMode FormMode
            => _isShowingRecord && _dataObject?.MasterRow is not null ? _recordMode : SingleFormMode.View;

        /// <summary>Gets a value indicating whether the record is open for editing.</summary>
        internal bool IsEditing => FormMode != SingleFormMode.View;

        // Recomputes the edited row's computed fields. The write-backs re-raise the change event; the
        // engine's guard makes this handler a no-op for those echoes, so one edit yields one pass. A row
        // under an edit session takes the results into its proposed version, so Cancel rolls them back.
        private void OnLiveFieldValueChanged(object? sender, FieldValueChangedEventArgs e)
        {
            if (_liveComputation is null || _liveComputation.IsRecomputing) return;
            _liveComputation.Recompute(e.TableName, e.FieldName, e.Row);
        }

        // The message stays on screen for the rest of the page's life, because computation stays off until
        // then (see the markup). The edit that failed came from a child editor, so this page re-renders itself.
        // The expression and the exception go to the log only.
        private void OnLiveComputationDegraded(object? sender, EventArgs e)
        {
            if (_liveComputation?.Degradation is not { } degradation) return;
            Services?.GetService<ILoggerFactory>()?.CreateLogger(GetType()).LogWarning(degradation.Exception,
                "Live computation of form {ProgId} stopped at table {TableName}, field {FieldName}, expression {Expression}.",
                ProgId, degradation.Table.TableName, degradation.Field?.FieldName, degradation.Expression);
            _ = InvokeAsync(StateHasChanged);
        }

        // A server callback answers after the edit that started it has rendered, so the page re-renders itself to show
        // the values it wrote and what it reported, the way the required-field check reports. An answer without
        // messages takes down what an earlier answer for the same field showed, once the user corrected the value. A
        // failure leaves the form on screen, so it is a notice too.
        private void OnFieldValueChangeApplied(object? sender, FieldValueChangeAppliedEventArgs e)
        {
            if (e.HasMessages)
                _notice = _valueChangeNotice.Remember(e, _schema?.Tables?.GetOrDefault(e.TableName));
            else if (_valueChangeNotice.TakesDown(e, _notice))
                _notice = null;
            _ = InvokeAsync(StateHasChanged);
        }

        private void OnFieldValueChangeFailed(object? sender, FieldValueChangeFailedEventArgs e)
        {
            _notice = e.Exception.Message;
            _ = InvokeAsync(StateHasChanged);
        }

        /// <summary>Gets the message that live computation stopped, or <c>null</c>. It stays for the rest of the page's life, because computation stays off until then.</summary>
        internal string? LiveComputationNotice
            => _liveComputation?.Degradation?.FormatMessage(PolhemBlazorText.GetLocalizer(Services));

        // Fills a newly added detail row's default-value expressions and computes its computed fields.
        private void OnLiveRowAdded(object? sender, RowChangedEventArgs e)
            => _liveComputation?.InitializeNewRow(e.TableName, e.Row);

        // Recomputes the master totals after a detail row is deleted or its edit is cancelled; the master's field
        // editors hear the new values through the data object's change events.
        private void OnLiveRowsRemoved(object? sender, RowChangedEventArgs e)
        {
            if (_liveComputation is null || _dataObject is null) return;
            _liveComputation.RecomputeAggregates(e.TableName, _dataObject.DataSet);
        }
    }
}
