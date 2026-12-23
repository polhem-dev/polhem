using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Polhem.Api.Contracts.Form;
using Polhem.Definition;
using Polhem.Definition.Forms;
using Polhem.Definition.Layouts;
using Polhem.Definition.Settings;
using Polhem.UI.Avalonia.Controls;
using Polhem.UI.Avalonia.Controls.Editors;
using Polhem.UI.Avalonia.DataObjects;
using Polhem.UI.Core.DataObjects;
using Polhem.UI.Core.Fields;
using Polhem.Definition.Language;
using Polhem.UI.Core.Editing;
using Polhem.Definition.Numbers;

namespace Polhem.UI.Avalonia.Views
{
    /// <summary>
    /// Single-record surface — the editor half of the list/record split, paired with
    /// <see cref="ListView"/>. A record is one complete master + detail unit loaded through
    /// the form's <c>GetData</c> round-trip. The view renders the record from its
    /// <see cref="Layout"/> (master sections + detail grids) and carries
    /// the three <see cref="SingleFormMode"/> states: <see cref="SingleFormMode.View"/>
    /// (read-only, Back only), <see cref="SingleFormMode.Add"/> and
    /// <see cref="SingleFormMode.Edit"/> (editable, Save / Cancel). The host drives it through
    /// <see cref="ViewAsync"/> / <see cref="EditAsync"/> / <see cref="NewAsync"/> and reacts to
    /// <see cref="Saved"/> / <see cref="Closed"/> to return to the list.
    /// </summary>
    /// <remarks>
    /// The host typically supplies only <see cref="ProgId"/>; the schema, layout and connector resolve
    /// through the <c>Resolve*</c> hooks from the services registered in
    /// <see cref="Polhem.UI.Core.UIServices.Provider"/>, and a subclass can override the hooks to supply them
    /// another way (the unit tests rely on this). With no services registered, the host sets
    /// <see cref="Schema"/>, <see cref="Layout"/> and <see cref="FormConnector"/> itself. Setting
    /// <see cref="FormMode"/> broadcasts through the ambient <see cref="FormScope"/> so the
    /// field editors and detail grids switch read-only / editable to match.
    /// </remarks>
    public partial class FormView : UserControl
    {
        /// <summary>Identifies the <see cref="ProgId"/> styled property.</summary>
        public static readonly StyledProperty<string> ProgIdProperty =
            AvaloniaProperty.Register<FormView, string>(nameof(ProgId), defaultValue: string.Empty);

        /// <summary>Identifies the <see cref="Schema"/> styled property.</summary>
        public static readonly StyledProperty<FormSchema?> SchemaProperty =
            AvaloniaProperty.Register<FormView, FormSchema?>(nameof(Schema));

        /// <summary>Identifies the <see cref="Layout"/> styled property.</summary>
        public static readonly StyledProperty<FormLayout?> LayoutProperty =
            AvaloniaProperty.Register<FormView, FormLayout?>(nameof(Layout));

        /// <summary>Identifies the <see cref="FormConnector"/> styled property.</summary>
        public static readonly StyledProperty<IFormApiConnector?> FormConnectorProperty =
            AvaloniaProperty.Register<FormView, IFormApiConnector?>(nameof(FormConnector));

        /// <summary>Identifies the <see cref="FormMode"/> styled property.</summary>
        public static readonly StyledProperty<SingleFormMode> FormModeProperty =
            AvaloniaProperty.Register<FormView, SingleFormMode>(nameof(FormMode), SingleFormMode.View);

        /// <summary>Identifies the <see cref="DetailEditMode"/> styled property.</summary>
        public static readonly StyledProperty<GridEditMode> DetailEditModeProperty =
            AvaloniaProperty.Register<FormView, GridEditMode>(nameof(DetailEditMode), GridEditMode.InCell);

        /// <summary>
        /// Default <see cref="CompactWidthThreshold"/> (DIPs): viewports narrower than this —
        /// phones, narrow windows — collapse master fields to a single column and switch detail
        /// grids to <see cref="GridEditMode.EditForm"/>.
        /// </summary>
        public static readonly double DefaultCompactWidthThreshold = 600;

        /// <summary>Identifies the <see cref="CompactWidthThreshold"/> styled property.</summary>
        public static readonly StyledProperty<double> CompactWidthThresholdProperty =
            AvaloniaProperty.Register<FormView, double>(
                nameof(CompactWidthThreshold), DefaultCompactWidthThreshold);

        private readonly Button _saveButton;
        private readonly Button _cancelButton;
        private readonly Button _backButton;
        private readonly MessageBar _errorLabel;
        // Which field's server callback showed the message in `_errorLabel`, so a clean answer for that field takes it down.
        private readonly FieldValueChangeNotice _valueChangeNotice = new();
        private readonly FormLayoutPresenter _presenter;
        private FormDataObject? _dataObject;
        private FormLayout? _formLayout;
        private IReadOnlyList<LayoutField> _ownLockedFields = [];
        // Client-side live recomputation of computed fields; created once with the data object.
        private FormLiveComputation? _liveComputation;
        // Reference-aware rounding context (Tier 2) resolved once at init: rounds computed previews and
        // formats amount/quantity cells to the same decimals the server uses. Empty = framework defaults.
        private RoundingContext _roundingContext = new();
        private bool _isBusy;
        // Last applied compact-layout state. Crossing the width threshold rebuilds the form so
        // master fields reflow (multi-column <-> single) and detail grids re-render in the
        // matching edit model; a plain Bounds tick that does not cross the threshold is a no-op.
        private bool _isCompact;

        static FormView()
        {
            FormModeProperty.Changed.AddClassHandler<FormView>((v, e) =>
            {
                var formMode = (SingleFormMode)e.NewValue!;
                FormScope.SetFormMode(v, formMode);
                v.OnFormModeChanged(formMode);
            });
        }

        /// <summary>
        /// Initializes a new instance of <see cref="FormView"/> with the toolbar + form body
        /// assembled. The toolbar reflects the current <see cref="FormMode"/>.
        /// </summary>
        public FormView()
        {
            // The ambient scope defaults to Edit so standalone editors stay editable; a data
            // form owns the mode, so pin the scope to the initial View here (the property
            // change handler cannot cover this — the default value never raises a change).
            FormScope.SetFormMode(this, FormMode);
            // The relation fields below may ask this view to open the record they point at.
            RelationOpening.SetIsEnabled(this, true);
            AddHandler(RelationOpening.RequestedEvent, OnRelationOpenRequested);

            _errorLabel = new MessageBar();

            _saveButton = new Button { Content = UIText.Get(PolhemUIText.Save) };
            // Save persists via Create (Add mode) or Update (Edit mode); any-of semantics show it
            // when the user holds either. Cancel / Back are navigation, not permission-controlled.
            PermissionScope.SetAction(_saveButton, PermissionActions.Create | PermissionActions.Update);
            _saveButton.Click += async (_, _) => await OnSaveClickedAsync().ConfigureAwait(true);

            _cancelButton = new Button { Content = UIText.Get(PolhemUIText.Cancel) };
            _cancelButton.Click += (_, _) => OnCloseClicked();

            _backButton = new Button { Content = UIText.Get(PolhemUIText.Back) };
            _backButton.Click += (_, _) => OnCloseClicked();

            var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            toolbar.Children.Add(_saveButton);
            toolbar.Children.Add(_cancelButton);
            toolbar.Children.Add(_backButton);

            _presenter = new FormLayoutPresenter();

            // Error label and toolbar stay pinned at the top so the `Save`, `Cancel` and `Back`
            // buttons remain reachable, while the form body scrolls. Without this a tall
            // single-column (compact) layout overflows the viewport with no way to reach the
            // controls below the fold.
            var topBar = new StackPanel { Orientation = Orientation.Vertical, Spacing = 12 };
            topBar.Children.Add(_errorLabel);
            topBar.Children.Add(toolbar);
            DockPanel.SetDock(topBar, Dock.Top);

            var scroller = new ScrollViewer
            {
                Content = _presenter,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(0, 12, 0, 0),
            };

            var host = new DockPanel();
            host.Children.Add(topBar);
            host.Children.Add(scroller);

            Content = host;
            UpdateToolbarState();
        }

        /// <summary>
        /// Gets or sets the program identifier (e.g. "Category"). Drives both the schema lookup and the
        /// connector creation when the host leaves <see cref="Schema"/> / <see cref="FormConnector"/> unset.
        /// </summary>
        public string ProgId
        {
            get => GetValue(ProgIdProperty);
            set => SetValue(ProgIdProperty, value);
        }

        /// <summary>Gets or sets the resolved <see cref="FormSchema"/>.</summary>
        public FormSchema? Schema
        {
            get => GetValue(SchemaProperty);
            set => SetValue(SchemaProperty, value);
        }

        /// <summary>
        /// Gets or sets the <see cref="FormLayout"/> the record renders from. Leave it unset to have
        /// the view resolve one; set it to render a layout the host already holds.
        /// </summary>
        /// <remarks>
        /// The counterpart of <see cref="Schema"/>, and it exists for the same case: a host may drive
        /// the view with definitions it built itself and no backend behind them. Layouts are authored
        /// at design time, so a view with neither a layout here nor a definition source to fetch one
        /// from has no layout to render
        /// and says so — it does not derive one from the schema. To build one from a schema in code,
        /// call the design-time <see cref="FormLayoutGenerator.Generate"/> explicitly and assign the result
        /// here.
        /// </remarks>
        public FormLayout? Layout
        {
            get => GetValue(LayoutProperty);
            set => SetValue(LayoutProperty, value);
        }

        /// <summary>Gets or sets the connector used for the load / save round-trips.</summary>
        public IFormApiConnector? FormConnector
        {
            get => GetValue(FormConnectorProperty);
            set => SetValue(FormConnectorProperty, value);
        }

        /// <summary>
        /// Gets or sets the form mode. Defaults to <see cref="SingleFormMode.View"/>; every
        /// change is broadcast to descendant editors and grids through the ambient
        /// <see cref="FormScope"/>.
        /// </summary>
        public SingleFormMode FormMode
        {
            get => GetValue(FormModeProperty);
            set => SetValue(FormModeProperty, value);
        }

        /// <summary>
        /// Gets or sets the preferred detail-grid editing model for wide (desktop) viewports.
        /// On viewports narrower than <see cref="CompactWidthThreshold"/> this is overridden by
        /// <see cref="GridEditMode.EditForm"/> so phone-sized layouts edit rows in a form rather
        /// than in-cell. Defaults to <see cref="GridEditMode.InCell"/>.
        /// </summary>
        public GridEditMode DetailEditMode
        {
            get => GetValue(DetailEditModeProperty);
            set => SetValue(DetailEditModeProperty, value);
        }

        /// <summary>
        /// Gets or sets the viewport width (DIPs) at or above which detail grids honour
        /// <see cref="DetailEditMode"/>. Below it the grids switch to
        /// <see cref="GridEditMode.EditForm"/> regardless of <see cref="DetailEditMode"/>.
        /// Defaults to <see cref="DefaultCompactWidthThreshold"/>.
        /// </summary>
        public double CompactWidthThreshold
        {
            get => GetValue(CompactWidthThresholdProperty);
            set => SetValue(CompactWidthThresholdProperty, value);
        }

        /// <summary>Gets the data object built once the schema + connector are resolved.</summary>
        public FormDataObject? DataObject => _dataObject;

        /// <summary>Raised after a record is saved successfully.</summary>
        public event EventHandler? Saved;

        /// <summary>
        /// Raised when the surface is dismissed without saving — Cancel (Add / Edit) or Back
        /// (View). The host returns to the list.
        /// </summary>
        public event EventHandler? Closed;

        /// <summary>Raised whenever a backend round-trip throws.</summary>
        public event EventHandler<Exception>? ErrorOccurred;

        /// <summary>
        /// Raised once, when the form stops computing its fields as the user edits because an expression or a
        /// value could not be evaluated. The view already shows the user a message; a host subscribes to log the
        /// <see cref="Polhem.UI.Core.LiveComputationDegradation.Expression"/> and the
        /// <see cref="Polhem.UI.Core.LiveComputationDegradation.Exception"/>.
        /// </summary>
        public event EventHandler<Polhem.UI.Core.LiveComputationDegradation>? LiveComputationDegraded;

        /// <summary>Loads a record read-only (<see cref="SingleFormMode.View"/>).</summary>
        /// <param name="rowId">The record's <see cref="SysFields.RowId"/>.</param>
        /// <param name="cancellationToken">
        /// A token that cancels the load. A cancelled load throws <see cref="OperationCanceledException"/>
        /// to the caller instead of being reported on the view.
        /// </param>
        public async Task ViewAsync(Guid rowId, CancellationToken cancellationToken = default)
        {
            var dataObject = await EnsureDataObjectAsync(cancellationToken).ConfigureAwait(true);
            if (dataObject is null) return;
            await RunGuardedAsync(async () =>
            {
                await dataObject.LoadAsync(rowId, cancellationToken).ConfigureAwait(true);
                FormMode = SingleFormMode.View;
            }, cancellationToken).ConfigureAwait(true);
        }

        /// <summary>Loads a record for editing (<see cref="SingleFormMode.Edit"/>).</summary>
        /// <param name="rowId">The record's <see cref="SysFields.RowId"/>.</param>
        /// <param name="cancellationToken">
        /// A token that cancels the load. A cancelled load throws <see cref="OperationCanceledException"/>
        /// to the caller instead of being reported on the view.
        /// </param>
        public async Task EditAsync(Guid rowId, CancellationToken cancellationToken = default)
        {
            var dataObject = await EnsureDataObjectAsync(cancellationToken).ConfigureAwait(true);
            if (dataObject is null) return;
            await RunGuardedAsync(async () =>
            {
                await dataObject.LoadAsync(rowId, cancellationToken).ConfigureAwait(true);
                FormMode = SingleFormMode.Edit;
            }, cancellationToken).ConfigureAwait(true);
        }

        /// <summary>Starts a blank record (<see cref="SingleFormMode.Add"/>).</summary>
        /// <param name="cancellationToken">
        /// A token that cancels the request for the blank record. A cancelled request throws
        /// <see cref="OperationCanceledException"/> to the caller instead of being reported on the view.
        /// </param>
        public async Task NewAsync(CancellationToken cancellationToken = default)
        {
            var dataObject = await EnsureDataObjectAsync(cancellationToken).ConfigureAwait(true);
            if (dataObject is null) return;
            await RunGuardedAsync(async () =>
            {
                await dataObject.NewAsync(cancellationToken).ConfigureAwait(true);
                // The server's `GetNewData` has already evaluated the `DefaultValueExpression`s, but
                // computed fields are left to the client. Initialize the master row here so the computed
                // fields reflect those defaults at once; the defaults are evaluated again from the same
                // expressions. The master row does not raise `RowAdded` because it is populated before
                // the event bridge attaches, so it is initialized explicitly here.
                var master = dataObject.MasterRow;
                if (master is not null)
                    _liveComputation?.InitializeNewRow(dataObject.MasterTable.TableName, master);
                FormMode = SingleFormMode.Add;
            }, cancellationToken).ConfigureAwait(true);
        }
    }
}
