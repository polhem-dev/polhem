using System.Globalization;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Business.AuditLog;
using Polhem.Definition;
using Polhem.Definition.Attributes;
using Polhem.Definition.Language;
using Polhem.Definition.Logging;
using Polhem.Definition.Security;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.Form;

namespace Polhem.Business.Form
{
    /// <summary>
    /// The write side: save and delete, with their before / do / after extension points.
    /// </summary>
    /// <remarks>
    /// The `protected virtual` hooks are the host's customization surface, so they belong together:
    /// someone overriding `DoBeforeSave` needs `DoSave` and `DoAfterSave` in the same view.
    /// </remarks>
    public partial class FormBusinessObject
    {
        /// <summary>
        /// Persists a <c>DataSet</c> by dispatching INSERT / UPDATE / DELETE
        /// based on each row's <c>RowState</c>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The pipeline, and where the database transaction sits in it:
        /// </para>
        /// <code>
        /// declared types      outside the transaction
        /// NormalizeDateTimes  outside the transaction
        /// times of day        outside the transaction
        /// DoBeforeSave        outside the transaction
        /// new-value scope     outside the transaction
        /// employee account    outside the transaction
        /// times of day        outside the transaction
        /// required fields     outside the transaction
        /// DoSave              INSIDE the transaction
        /// change audit        outside the transaction
        /// DoAfterSave         outside the transaction
        /// </code>
        /// <para>
        /// Every value of the added and modified rows is converted to the type its field declares, and one that cannot
        /// be read as that type is refused with <see cref="Polhem.Core.Exceptions.InvalidRequestValueException"/> before
        /// anything else runs; the repository checks again what server code wrote. The rules are on
        /// <see cref="SaveValueNormalizer"/>, and <c>FormBusinessObjectSaveValueTests</c> covers them.
        /// </para>
        /// <para>
        /// Every <see cref="Polhem.Core.Data.FieldDbType.Time"/> value of the added and modified rows is written in its
        /// fixed-width <c>HH:mm</c> form, once before <c>DoBeforeSave</c> and again after the <c>BeforeSave</c> plugins,
        /// so a client that sends <c>8:30</c> stores <c>08:30</c>. A value the caller sent that is not a time of day is
        /// refused with <see cref="Polhem.Core.Exceptions.InvalidRequestValueException"/>; one that a custom business
        /// object or a plugin wrote throws <see cref="InvalidOperationException"/>. Covered by
        /// <c>FormBusinessObjectTimeOfDayTests</c>.
        /// </para>
        /// <para>
        /// Customise by overriding one of those three, not this method: the authorization and
        /// write-scope checks above them live here, and an override that replaces this method takes
        /// them over as well.
        /// </para>
        /// <para>
        /// Record scope is checked twice. Before anything runs, every
        /// stored row the save updates or deletes must be inside the caller's scope. After
        /// <c>DoBeforeSave</c> and the <c>BeforeSave</c> plugins, the values a new or changed master
        /// row is about to store must be inside the caller's Create or Update scope, so a save does not
        /// assign a record to an owner or department the caller could not reach. Both are covered by
        /// <c>FormBusinessObjectWriteScopeTests</c>.
        /// </para>
        /// <para>
        /// After the new-value scope check, every field the FormSchema marks
        /// <see cref="Polhem.Definition.Forms.FormField.Required"/> must be filled in each added or
        /// modified row, master and detail alike; otherwise the save stops with a
        /// <see cref="Polhem.Core.Exceptions.UserMessageException"/> that names the field by its
        /// caption in the caller's language. What counts as empty is described on
        /// <see cref="EnforceRequiredFields"/>. The check runs after <c>DoBeforeSave</c> and the
        /// <c>BeforeSave</c> plugins, so a value they fill counts. Covered by
        /// <c>FormBusinessObjectRequiredFieldTests</c>.
        /// </para>
        /// <para>
        /// Because the audit write sits outside the transaction, a record can persist while its
        /// change-audit entry fails. Raising the audit into the transaction would make <c>DoSave</c>
        /// more than persistence and require a transaction API at this layer; the framework accepts
        /// the gap instead.
        /// </para>
        /// <para>
        /// When the entry cannot be recorded, the failure is logged at error level and the call
        /// still succeeds, running <c>DoAfterSave</c> and the <c>AfterSave</c> plugins as usual. The
        /// record is already committed at that point, and an error would tell the caller that the
        /// save failed when it did not.
        /// </para>
        /// </remarks>
        /// <param name="args">The input arguments.</param>
        [ApiAccessControl(ApiProtectionLevel.Public, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual SaveResult Save(SaveArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            if (args.DataSet == null)
                throw new ArgumentException("Save requires a non-null DataSet.", nameof(args));
            AuthorizeSave(args.DataSet);

            var repository = CreateDataFormRepository(ProgId);
            var schema = DefineAccess.GetFormSchema(ProgId);
            // First, so the scope checks, the rules and the plugins all read the values the save will store.
            SaveValueNormalizer.Normalize(schema, args.DataSet, repository, keepGuidText: true);
            // Layer-2 record scope. Called unconditionally: the payload shapes that need refusing are
            // exactly the ones that used to skip the call. An insert-only save still resolves no scope
            // filter (Added maps to no action), so this costs a pass over the rows and nothing more.
            EnforceWriteScope(args.DataSet, repository);
            var unchangedDetails = UnchangedDetailRows(args.DataSet, schema);

            AccountTableGuard.CheckSave(this, schema, args.DataSet);
            var context = new SaveContext(args, args.DataSet, repository, schema);

            // Before any rule, plugin or audit capture reads the data set, so all of them see UTC.
            NormalizeDateTimes(context);
            // Likewise, so they all see a time of day in its fixed-width form.
            SaveTimeOfDayNormalizer.Normalize(schema, args.DataSet, fromCaller: true);

            // Before BeforeSave computes the master totals, and after the normalizers: the stored rows it adds are
            // already in UTC and in the stored time-of-day form.
            CompleteAggregatedDetails(context);

            // One runner for the whole call: BeforeSave and AfterSave must see the same plugin
            // instances, so state computed in the first is still there in the second.
            var plugins = CreatePluginRunner();

            // Business extension point before persistence (field defaults / computation / validation).
            DoBeforeSave(context);
            // Plugins run after the step's final implementation — which may be an override in a
            // custom business object — so both extension routes can be used together.
            plugins.RunBeforeSave(context);
            // Again, for the rows that a custom business object or a plugin changed.
            AccountTableGuard.CheckSave(this, schema, args.DataSet);

            // Layer-2 record scope on the values being stored. After BeforeSave, so the owner and
            // department values checked are the ones defaults and plugins leave behind.
            EnforceNewValueScope(args.DataSet);
            // Likewise for a detail row the caller sent as unchanged and one of those steps changed.
            EnforceChangedRowOwnership(args.DataSet, schema, unchangedDetails, repository);

            // After BeforeSave for the same reason, and here rather than in a business object, so a deployment's own
            // employee form is held to it too.
            EmployeeAccountLink.Check(Services, CompanyScope.CompanyId, schema, args.DataSet);

            // A time of day that a custom business object or a plugin wrote is stored in the same form.
            SaveTimeOfDayNormalizer.Normalize(schema, args.DataSet, fromCaller: false);

            // After BeforeSave as well, so a required field that a default expression, a custom
            // business object or a plugin fills counts as filled.
            EnforceRequiredFields(context);

            // Capture the change set (before/after) and the master key/kind before persistence,
            // because the ADO.NET adapter calls AcceptChanges on success and discards RowState /
            // original values. Runs after DoBeforeSave so the audit reflects any computed values.
            // Only pay the cost when change auditing is enabled.
            var masterTableName = schema.MasterTable?.TableName ?? string.Empty;
            bool auditChange = ChangeAuditEnabled();
            using var changes = auditChange ? args.DataSet.GetChanges() : null;
            var (rowKey, changeKind) = auditChange
                ? ExtractMasterChange(args.DataSet, masterTableName)
                : (null, ChangeKind.Update);

            DoSave(context);

            if (auditChange && changes is { } changeSet)
            {
                WriteAuditBestEffort("Save", rowKey, () =>
                    WriteChangeAudit(changeKind, rowKey, AuditDiffGram.Serialize(changeSet), masterTableName, schema.ProgId + ".Save"));
            }

            DoAfterSave(context);
            plugins.RunAfterSave(context);

            return new SaveResult
            {
                DataSet = context.RefreshedDataSet,
                AffectedRows = context.AffectedRows,
            };
        }

        /// <summary>
        /// Replaces the <see cref="Polhem.Core.Data.FieldDbType.DateTime"/> values of the data set with the
        /// values the server owns, before <see cref="DoBeforeSave"/> runs.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The base implementation handles every <c>DateTime</c> field the FormSchema declares:
        /// </para>
        /// <list type="bullet">
        /// <item><description>New rows: <see cref="SysFields.InsertTime"/>, <see cref="SysFields.UpdateTime"/>
        ///   and any field with no <see cref="Polhem.Definition.Forms.FormField.DefaultValueExpression"/> receive
        ///   the current UTC time; a field with one is cleared so the expression fills it.</description></item>
        /// <item><description>Modified and deleted rows: both row versions receive the value stored in the
        ///   database, and a modified row's <see cref="SysFields.UpdateTime"/> then receives the current
        ///   UTC time.</description></item>
        /// </list>
        /// <para>
        /// <b>The values the caller supplied are not used</b>, whoever the caller is: a client through the
        /// API, or another business object calling <see cref="Save(SaveArgs)"/> in-process. A client holds
        /// its data set in the user's time zone, and nothing in the payload says which zone a value is in.
        /// </para>
        /// <para>
        /// To accept a caller-supplied <c>DateTime</c>, override this method: read the value first, call
        /// the base implementation, then write the value back converted to UTC. The authorization and
        /// write-scope checks have already run when this is called.
        /// </para>
        /// <para>
        /// Reads the stored values in one query per table that has modified or deleted rows. A row that
        /// is no longer in the database aborts the save with
        /// <see cref="Polhem.Core.Exceptions.UserMessageException"/> before anything is written.
        /// </para>
        /// </remarks>
        /// <param name="context">The save context.</param>
        protected virtual void NormalizeDateTimes(SaveContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            SaveDateTimeNormalizer.Normalize(context.Schema, context.DataSet, context.Repository,
                FrameworkClock.Now(string.Empty, DateTimeBasis.Utc));
        }

        /// <summary>
        /// Stops the save when a field the FormSchema marks
        /// <see cref="Polhem.Definition.Forms.FormField.Required"/> is empty in an added or modified row.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Which fields count as empty is decided by
        /// <see cref="Polhem.Definition.Forms.RequiredFieldCheck.FindMissing"/>, the same method the UI heads
        /// call before they send a save; its remarks state the rule. Only persisted fields are checked, so a
        /// <c>Required</c> flag on a relation or virtual field is a caption cue only: require the stored key
        /// field instead. The save is refused on the first field reported.
        /// </para>
        /// <para>
        /// The message names the field by its caption resolved in the caller's culture
        /// (<c>Field.{FieldName}.Caption</c> in the form's language namespace), falling back to the
        /// schema caption and then the field name; a detail field also names its table.
        /// </para>
        /// </remarks>
        /// <param name="context">The save context.</param>
        /// <exception cref="Polhem.Core.Exceptions.UserMessageException">A required field is empty.</exception>
        private void EnforceRequiredFields(SaveContext context)
        {
            var missing = Polhem.Definition.Forms.RequiredFieldCheck.FindMissing(context.Schema, context.DataSet);
            if (missing.Count == 0) { return; }
            var table = missing[0].Table;
            var field = missing[0].Field;

            string caption = ResolveSchemaText(context.Schema.ProgId,
                string.Format(CultureInfo.InvariantCulture, FormSchemaLocalizer.FieldCaptionKeyFormat, field.FieldName),
                field.Caption, field.FieldName);

            if (!missing[0].IsDetail)
                throw new UserMessageException(PolhemMessages.SaveFieldRequired, "'{0}' is required.", caption);

            string tableName = ResolveSchemaText(context.Schema.ProgId,
                string.Format(CultureInfo.InvariantCulture, FormSchemaLocalizer.TableDisplayNameKeyFormat, table.TableName),
                table.DisplayName, table.TableName);
            throw new UserMessageException(PolhemMessages.SaveDetailFieldRequired,
                "'{0}' is required in '{1}'.", caption, tableName);
        }

        /// <summary>
        /// Resolves a schema text in the caller's culture, falling back to the schema's own text and
        /// then to <paramref name="name"/>.
        /// </summary>
        private string ResolveSchemaText(string @namespace, string subKey, string baseText, string name)
        {
            if (LanguageService.TryResolveLangText(GetCurrentCustomizeId(), GetCurrentLang(), @namespace, subKey, out string text)
                && !string.IsNullOrWhiteSpace(text))
            {
                return text;
            }
            return string.IsNullOrWhiteSpace(baseText) ? name : baseText;
        }

        /// <summary>
        /// Business extension point invoked before persistence, after authorization and write-scope
        /// checks. The base implementation applies the schema-driven rule engine (default-value and
        /// computed-field expressions, then <c>BeforeSave</c> validation rules). Overrides should call
        /// <c>base.DoBeforeSave(context)</c> first, then add custom logic.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>Runs outside the database transaction.</b> The transaction covers
        /// <see cref="DoSave"/> alone, so nothing done here is rolled back by a later failure and
        /// nothing read here is protected from concurrent change.
        /// </para>
        /// <para>
        /// <b>Validation here has a time-of-check to time-of-use gap.</b> A read that finds stock
        /// sufficient can be invalidated by another transaction before <see cref="DoSave"/> runs,
        /// and the save still proceeds. Checks that must be atomic belong in the database, as a
        /// unique index or a check constraint (see <see cref="DoSave"/>). Reads here are for
        /// rejecting obviously wrong input, not for guarding against concurrency.
        /// </para>
        /// <para>
        /// To abort the save, throw
        /// <see cref="Polhem.Core.Exceptions.UserMessageException"/> — the framework's
        /// business-flow interruption signal, which reaches the end user as its message.
        /// </para>
        /// </remarks>
        /// <param name="context">The save context.</param>
        protected virtual void DoBeforeSave(SaveContext context)
        {
            RuleProcessor.ApplyBeforeSave(context.Schema, context.DataSet, BuildRoundingContext(), ResolveSessionTimeZone());
        }

        /// <summary>
        /// Persists the data set. The base implementation dispatches INSERT / UPDATE / DELETE per row
        /// state through the repository and records the refreshed data set and affected-row counts on
        /// <paramref name="context"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>The only step that runs inside the database transaction</b>, which the repository
        /// opens and commits within this call. The transaction covers the data set's own changes and
        /// nothing else: <see cref="Polhem.Repository.Abstractions.Form.IDataFormRepository.Save"/>
        /// takes no further commands, and the refreshed data set is read after it commits. A rule that
        /// must hold atomically with the record therefore belongs in the database itself, as a unique
        /// index or a check constraint.
        /// </para>
        /// <para>
        /// Work added around <c>base.DoSave(context)</c> in an override is <b>not</b> in that
        /// transaction: the transaction is already committed when control returns.
        /// </para>
        /// </remarks>
        /// <param name="context">The save context.</param>
        protected virtual void DoSave(SaveContext context)
        {
            var (refreshed, affected) = context.Repository.Save(context.DataSet);
            context.RefreshedDataSet = refreshed;
            context.AffectedRows.Clear();
            foreach (var (table, rows) in affected) context.AffectedRows[table] = rows;
        }

        /// <summary>
        /// Business extension point invoked after persistence and change-audit write. The base
        /// implementation does nothing; override to run post-save side effects.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>Runs outside the database transaction, after it has committed.</b> Throwing here
        /// fails the call while the record stays saved, so the caller sees an error against data
        /// that is already persisted. Side effects placed here must therefore tolerate being
        /// retried, or be handed to a queue rather than performed inline — sending a notification
        /// synchronously and failing leaves nothing to retry from.
        /// </para>
        /// <para>
        /// This is also the right side of the boundary for anything that talks to the outside
        /// world. Holding a transaction open across an external call ties lock duration to that
        /// call's latency.
        /// </para>
        /// </remarks>
        /// <param name="context">The save context.</param>
        protected virtual void DoAfterSave(SaveContext context)
        {
        }

        /// <summary>
        /// Deletes a single master row directly by <c>RowId</c>.
        /// </summary>
        /// <remarks>
        /// Same shape as <see cref="Save(SaveArgs)"/>: <c>DoBeforeDelete</c> and
        /// <c>DoAfterDelete</c> run outside the database transaction, <c>DoDelete</c> inside it, and
        /// the delete audit is written between <c>DoDelete</c> and <c>DoAfterDelete</c> — outside.
        /// A failed audit write is handled as on <c>Save</c>: logged, not surfaced to the caller.
        /// Customise by overriding one of those three rather than this method, which carries the
        /// authorization and record-scope resolution.
        /// </remarks>
        /// <param name="args">The input arguments.</param>
        [ApiAccessControl(ApiProtectionLevel.Public, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual DeleteResult Delete(DeleteArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            Authorize(PermissionActions.Delete);

            var repository = CreateDataFormRepository(ProgId);
            var scopeFilter = ResolveScopeFilter(PermissionActions.Delete);
            var schema = DefineAccess.GetFormSchema(ProgId);
            AccountTableGuard.CheckDelete(this, schema);
            var context = new DeleteContext(args, repository, scopeFilter, schema);

            var plugins = CreatePluginRunner();

            // Snapshot the record (master + details) before deleting so the audit captures its full
            // before-image and BeforeDelete rules can evaluate against it. Load once, only when the
            // audit or a BeforeDelete rule needs it — the direct-delete path stays read-free otherwise.
            //
            // A delete-stage plugin counts too, and must: it is the only remaining view of what was
            // deleted, which a plugin propagating the deletion to another system needs. Leaving it
            // out would make the snapshot's presence depend on the change-audit switch, so the same
            // plugin would work in one deployment and see null in another.
            bool auditChange = ChangeAuditEnabled();
            bool pluginNeedsSnapshot = plugins.Chain.HasStage(PluginStage.BeforeDelete)
                || plugins.Chain.HasStage(PluginStage.AfterDelete);
            if (auditChange || pluginNeedsSnapshot || HasBeforeDeleteRules(schema))
                context.Snapshot = repository.GetData(args.RowId, scopeFilter);

            // Business extension point before deletion (BeforeDelete guard rules).
            DoBeforeDelete(context);
            plugins.RunBeforeDelete(context);

            DoDelete(context);

            if (auditChange && context.RowsAffected > 0)
            {
                WriteAuditBestEffort("Delete", args.RowId.ToString(), () =>
                    WriteDeleteAudit(context.Snapshot, args.RowId));
            }

            DoAfterDelete(context);
            plugins.RunAfterDelete(context);

            return new DeleteResult { RowsAffected = context.RowsAffected };
        }

        /// <summary>
        /// Business extension point invoked before deletion, after authorization. The base
        /// implementation applies the schema-driven <c>BeforeDelete</c> guard rules against
        /// <see cref="DeleteContext.Snapshot"/>. Overrides should call
        /// <c>base.DoBeforeDelete(context)</c> first, then add custom logic.
        /// </summary>
        /// <remarks>
        /// <b>Runs outside the database transaction</b>, which covers <see cref="DoDelete"/> alone.
        /// The same time-of-check to time-of-use gap described on <see cref="DoBeforeSave"/> applies
        /// to any guard written here. To abort the delete, throw
        /// <see cref="Polhem.Core.Exceptions.UserMessageException"/>.
        /// </remarks>
        /// <param name="context">The delete context.</param>
        protected virtual void DoBeforeDelete(DeleteContext context)
        {
            if (context.Snapshot != null)
                RuleProcessor.ApplyBeforeDelete(context.Schema, context.Snapshot, ResolveSessionTimeZone());
        }

        /// <summary>
        /// Deletes the record. The base implementation deletes the master row (cascading to details)
        /// through the repository and records the affected-row count on <paramref name="context"/>.
        /// </summary>
        /// <remarks>
        /// <b>The only step that runs inside the database transaction</b> (details then master, one
        /// batch). As with <see cref="DoSave"/>, work added around <c>base.DoDelete(context)</c> in
        /// an override is outside it.
        /// </remarks>
        /// <param name="context">The delete context.</param>
        protected virtual void DoDelete(DeleteContext context)
        {
            context.RowsAffected = context.Repository.Delete(context.Args.RowId, context.ScopeFilter);
        }

        /// <summary>
        /// Business extension point invoked after deletion and delete-audit write. The base
        /// implementation does nothing; override to run post-delete side effects.
        /// </summary>
        /// <remarks>
        /// <b>Runs outside the database transaction, after it has committed.</b> Throwing here
        /// fails the call while the record stays deleted; the retry and queueing guidance on
        /// <see cref="DoAfterSave"/> applies unchanged.
        /// </remarks>
        /// <param name="context">The delete context.</param>
        protected virtual void DoAfterDelete(DeleteContext context)
        {
        }

        private IFormRuleProcessor? _ruleProcessor;

        /// <summary>
        /// Gets the rule processor that evaluates this form's field expressions and rules.
        /// </summary>
        private IFormRuleProcessor RuleProcessor
            => _ruleProcessor ??= Services.GetRequiredService<IFormRuleProcessor>();

        private IFormPluginResolver? _pluginResolver;

        /// <summary>
        /// Gets the resolver that maps this program to its business plugin chain.
        /// </summary>
        private IFormPluginResolver PluginResolver
            => _pluginResolver ??= Services.GetRequiredService<IFormPluginResolver>();
    }
}
