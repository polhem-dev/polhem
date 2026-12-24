using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Polhem.Definition.Forms;
using Polhem.Definition.Layouts;
using Polhem.Definition.Settings;
using Polhem.UI.Avalonia.Controls;
using Polhem.UI.Avalonia.DataObjects;
using Polhem.UI.Core;
using Polhem.UI.Core.Accounts;
using Polhem.UI.Core.DataObjects;
using Polhem.UI.Core.Fields;
using Polhem.UI.Core.Permissions;
using Polhem.UI.Core.Editing;

namespace Polhem.UI.Avalonia.Views
{
    /// <summary>
    /// Command handling and the data-object lifecycle behind it: save, close, toolbar state and live-computation callbacks.
    /// </summary>
    /// <remarks>
    /// Mirrors `ListView.Commands`. These are the paths a user's click reaches; the view's own layout and
    /// construction stay in the main file and `.Build`.
    /// </remarks>
    public partial class FormView
    {
        /// <summary>
        /// Ensures the data object exists and returns it, or <c>null</c> when the form cannot be
        /// initialized (no schema, no connector, or the schema lookup failed).
        /// </summary>
        /// <remarks>
        /// Returns the data object rather than a success flag so callers hold a non-null reference the
        /// compiler can verify. A <c>bool</c> would leave them dereferencing the field on trust — and
        /// that trust does not survive the lambda they pass to <c>RunGuardedAsync</c>.
        /// </remarks>
        private async Task<FormDataObject?> EnsureDataObjectAsync(CancellationToken cancellationToken)
        {
            if (_dataObject is not null) return _dataObject;

            if (Schema is null && !string.IsNullOrEmpty(ProgId))
            {
                try
                {
                    var loaded = await ResolveSchemaAsync(ProgId, cancellationToken).ConfigureAwait(true);
                    if (loaded is not null)
                        Schema = loaded;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Boundary: the view reports a failure to build the form on itself; only a cancellation the caller asked for
                    // reaches the caller.
                    ReportError(ex);
                    return null;
                }
            }

            if (FormConnector is null && !string.IsNullOrEmpty(ProgId))
                FormConnector = ResolveFormConnector(ProgId);

            if (Schema is null || FormConnector is null) return null;

            // The time zone comes from the same place as the live computation's below, so a new row's dates
            // and its computed defaults agree.
            _dataObject = new FormDataObject(Schema, FormConnector,
                static () => UIServices.Get<IUserContext>()?.User?.TimeZone ?? string.Empty);
            // Live preview recomputes computed fields as the user edits. It is subscribed once because the
            // data object keeps these events across `DataSet` replacements on Load, New, and Save. The
            // rounding context (Tier 2 currency and unit masters plus company decimals) aligns previews to
            // the server, which still rounds authoritatively on save.
            _roundingContext = await ResolveRoundingContextAsync(cancellationToken).ConfigureAwait(true);
            _liveComputation = new FormLiveComputation(Schema, _roundingContext);
            _liveComputation.Degraded += OnLiveComputationDegraded;
            _dataObject.FieldValueChanged += OnLiveFieldValueChanged;
            _dataObject.RowEditFieldChanged += OnLiveRowEditFieldChanged;
            _dataObject.RowAdded += OnLiveRowAdded;
            _dataObject.RowDeleted += OnLiveRowsRemoved;
            _dataObject.RowEditCanceled += OnLiveRowsRemoved;
            _dataObject.FieldValueChangeApplied += OnFieldValueChangeApplied;
            _dataObject.FieldValueChangeFailed += OnFieldValueChangeFailed;
            string layoutProgId = string.IsNullOrEmpty(ProgId) ? Schema.ProgId : ProgId;
            _formLayout = await ResolveLayoutAsync(layoutProgId, cancellationToken).ConfigureAwait(true);
            // Degrade the layout against the cached capability snapshot before it
            // renders: hide sensitive fields without Read and mark them read-only without Update
            // (detail grid actions follow the form's edit mode, not permission). No-op when no
            // company context is active. The applier writes into the layout, which is this view's
            // own copy: `ResolveLayoutAsync` clones on every path.
            LayoutCapabilityApplier.Apply(_formLayout, Schema, ResolveUserContext()?.Capabilities);
            _ownLockedFields = AccountFormRules.FindOwnLockedFields(layoutProgId, _formLayout);
            return _dataObject;
        }

        private async Task OnSaveClickedAsync()
        {
            if (_dataObject is null || _isBusy) return;

            // The editors commit when they lose the focus. A button invoked through the accessibility API does not
            // take the focus the way a click does, so it is moved here before the record is read.
            _saveButton.Focus();

            // Required fields are checked before the save leaves the client, so the user sees every
            // empty one named at once instead of the server's rejection of the first.
            var missing = Schema is { } schema
                ? RequiredFieldCheck.FindMissing(schema, _dataObject.DataSet)
                : [];
            if (missing.Count > 0)
            {
                ShowMessage(RequiredFieldCheck.FormatPrompt(UIText.Localizer, missing));
                FocusMissingField(missing[0]);
                return;
            }

            var isNew = FormMode == SingleFormMode.Add;
            // RunGuardedAsync reports whether the action completed, rather than the action
            // mutating a captured local — the latter defeats the analyzer's data-flow
            // tracking through the closure and trips a false "always false" on the check below.
            var saved = await RunGuardedAsync(
                () => _dataObject.SaveAsync(), CancellationToken.None).ConfigureAwait(true);

            if (!saved) return;
            if (isNew) await PromptNewAccountPasswordAsync().ConfigureAwait(true);
            Saved?.Invoke(this, EventArgs.Empty);
        }

        // An account without a password cannot sign in, so a new one is given its password right away. The account is
        // already saved, so cancelling leaves it without one.
        private async Task PromptNewAccountPasswordAsync()
        {
            if (Schema is not { } schema || _dataObject?.MasterRow is not { } account
                || AccountFormRules.PasswordConnector(schema.ProgId, FormConnector) is not { } connector
                || !ElementCapabilityResolver.Default.CanPerform(schema, PermissionActions.Update, ResolveUserContext()?.ProgramCapabilities)
                || !FormDataGuard.TryGetRowId(account, out var rowId))
                return;

            // Busy while the dialog is open, so the record behind an overlay cannot be saved or closed.
            _isBusy = true;
            UpdateToolbarState();
            try
            {
                await ResetPasswordPrompt.ShowAsync(this, connector, rowId, account).ConfigureAwait(true);
            }
            finally
            {
                _isBusy = false;
                UpdateToolbarState();
            }
        }

        private void OnCloseClicked()
        {
            if (_isBusy) return;
            Closed?.Invoke(this, EventArgs.Empty);
        }

        private async Task<bool> RunGuardedAsync(Func<Task> action, CancellationToken cancellationToken)
        {
            if (_isBusy) return false;
            _isBusy = true;
            ClearError();
            var completed = false;
            try
            {
                await action().ConfigureAwait(true);
                completed = true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The caller asked for this; it is theirs to handle, not an error to show the user.
                throw;
            }
            catch (Exception ex)
            {
                // Boundary: the view reports a failure on itself; only a cancellation the caller asked for reaches the caller.
                ReportError(ex);
            }
            finally
            {
                _isBusy = false;
                Rebuild();
                UpdateToolbarState();
            }
            return completed;
        }

        private void UpdateToolbarState()
        {
            var editing = FormMode != SingleFormMode.View;
            // Visibility combines the form mode with the command capability: a button hidden by
            // mode stays hidden, and a mode-visible button is further hidden when the user lacks
            // its permission action (Cancel / Back are untagged, so capability leaves them alone).
            _saveButton.IsVisible = editing && CanCommand(_saveButton);
            _cancelButton.IsVisible = editing && CanCommand(_cancelButton);
            _backButton.IsVisible = !editing && CanCommand(_backButton);

            _saveButton.IsEnabled = editing && !_isBusy && _dataObject?.MasterRow is not null;
        }

        // Resolves whether the button's tagged PermissionActions is permitted for the current schema
        // and cached capability snapshot. Untagged buttons (Action == None) and a missing schema
        // resolve to permitted, so this only ever hides a genuinely un-permitted command.
        private bool CanCommand(Control button)
            => Schema is null
               || ElementCapabilityResolver.Default.CanPerform(Schema, PermissionScope.GetAction(button), ResolveUserContext()?.ProgramCapabilities);

        // ---- Live recomputation of computed fields ----

        /// <summary>
        /// Recomputes the edited row's computed fields on every field change. The write-backs re-raise
        /// <see cref="FormDataObject.FieldValueChanged"/>; the live-computation guard makes this handler a
        /// no-op for those echoes, so a single edit yields one recompute pass. Master field editors
        /// re-pull through their own subscription; a detail grid's realized cells do not, so the matching
        /// grid is refreshed.
        /// </summary>
        private void OnLiveFieldValueChanged(object? sender, FieldValueChangedEventArgs e)
        {
            if (_liveComputation is null || _liveComputation.IsRecomputing) { return; }
            var changed = _liveComputation.Recompute(e.TableName, e.FieldName, e.Row);
            if (changed.Count > 0)
                RefreshDetailGrid(e.TableName);
        }

        /// <summary>
        /// Recomputes the computed fields of a row under an edit session (the detail edit form) as the user
        /// edits it. The results land in the row's proposed version with the edit, so Cancel rolls them back
        /// and Commit re-publishes them; the edit form's own editors refresh through
        /// <see cref="FormDataObject.RowEditFieldChanged"/>. The detail grid is deliberately not refreshed: it
        /// would show values the session may still cancel, and the grid refreshes itself after a commit.
        /// </summary>
        private void OnLiveRowEditFieldChanged(object? sender, FieldValueChangedEventArgs e)
        {
            if (_liveComputation is null || _liveComputation.IsRecomputing) { return; }
            _liveComputation.Recompute(e.TableName, e.FieldName, e.Row);
        }

        /// <summary>
        /// Shows what a server callback reported on the fields, the same way the required-field check reports, and
        /// refreshes the detail grid its values landed in: a grid's realized cells do not follow a write on their own.
        /// An answer without messages takes down what an earlier answer for the same field showed.
        /// </summary>
        private void OnFieldValueChangeApplied(object? sender, FieldValueChangeAppliedEventArgs e)
        {
            RefreshDetailGrid(e.TableName);
            if (e.HasMessages)
                ShowMessage(_valueChangeNotice.Remember(e, Schema?.Tables?.GetOrDefault(e.TableName)));
            else if (_valueChangeNotice.TakesDown(e, _errorLabel.IsVisible ? _errorLabel.Text : null))
                ClearError();
        }

        private void OnFieldValueChangeFailed(object? sender, FieldValueChangeFailedEventArgs e)
            => ReportError(e.Exception);

        /// <summary>
        /// Tells the user that the form's computed fields stopped following their sources, naming the field and
        /// the reason, and hands the cause to the host through <see cref="LiveComputationDegraded"/> so it can log
        /// the expression and the exception. Without this the fields would sit at stale values with no sign of why.
        /// </summary>
        private void OnLiveComputationDegraded(object? sender, EventArgs e)
        {
            if (_liveComputation?.Degradation is not { } degradation) { return; }
            ShowMessage(degradation.FormatMessage(UIText.Localizer));
            LiveComputationDegraded?.Invoke(this, degradation);
        }

        /// <summary>
        /// Initializes a newly added detail row: fills its default-value expressions and computes its
        /// computed fields so it renders complete. The master row is seeded in <see cref="NewAsync"/>
        /// instead (it is populated before the event bridge attaches and raises no <c>RowAdded</c>).
        /// </summary>
        private void OnLiveRowAdded(object? sender, RowChangedEventArgs e)
        {
            if (_liveComputation is null) { return; }
            var changed = _liveComputation.InitializeNewRow(e.TableName, e.Row);
            if (changed.Count > 0)
                RefreshDetailGrid(e.TableName);
        }

        /// <summary>
        /// Recomputes the master totals after a detail row is deleted or its edit is cancelled. The master's field
        /// editors re-pull the values themselves.
        /// </summary>
        private void OnLiveRowsRemoved(object? sender, RowChangedEventArgs e)
        {
            if (_liveComputation is null || _dataObject is null) { return; }
            _liveComputation.RecomputeAggregates(e.TableName, _dataObject.DataSet);
        }

        /// <summary>
        /// Refreshes the detail grid bound to <paramref name="tableName"/>, if one is rendered. Master
        /// changes need no refresh (field editors re-pull themselves). Posted to the dispatcher so the
        /// refresh runs after the current cell-edit commit unwinds, not re-entering the grid's edit
        /// pipeline.
        /// </summary>
        private void RefreshDetailGrid(string tableName)
        {
            if (_dataObject is not null &&
                string.Equals(tableName, _dataObject.MasterTable.TableName, StringComparison.OrdinalIgnoreCase))
                return;
            if (_presenter.GetDetailGrid(tableName) is not { } grid) { return; }
            Dispatcher.UIThread.Post(grid.RefreshRows, DispatcherPriority.Background);
        }

        // Puts the cursor in the first empty required master field, so the user can fill it in straight
        // after reading the message. A field in a detail grid has no single editor to focus.
        private void FocusMissingField(MissingRequiredField missing)
        {
            if (missing.IsDetail) return;
            var editor = _presenter.GetVisualDescendants()
                .OfType<IFieldEditor>()
                .FirstOrDefault(e => string.Equals(e.FieldName, missing.Field.FieldName, StringComparison.OrdinalIgnoreCase));
            (editor as Control)?.Focus();
        }
    }
}
