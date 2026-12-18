using System.Data;
using Polhem.Business.Form;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Settings;
using Microsoft.Extensions.Logging;

namespace Polhem.Business.Permission
{
    /// <summary>
    /// Maintenance business object for a company's permission models (<c>st_permission_model</c>, with its rules in
    /// <c>st_permission_model_rule</c> and its members in <c>st_permission_model_member</c>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// An ordinary form business object with three duties. Before a save it checks the record: every member is a
    /// function registered in <see cref="ProgramSettings"/>, no member belongs to another of the company's models,
    /// and the rules grant every action the members offer, since a function with an action its model cannot grant
    /// is refused entirely. It copies the master's model id to every rule and member, which the permission snapshot
    /// reads them by, and keeps a saved model's id from changing, since role grants name the model by it. After a
    /// save or a delete it evicts the company's permission snapshot and announces the change to other processes.
    /// </para>
    /// <para>
    /// The checks read the record as stored as well as the payload, so a caller of the API that sends only the rows
    /// it changed is checked against the whole record.
    /// </para>
    /// </remarks>
    public class PermissionModelBusinessObject : FormBusinessObject
    {
        private const string MasterTableName = "PermissionModel";
        private const string RuleTableName = "PermissionModelRule";
        private const string MemberTableName = "PermissionModelMember";
        private const string ModelIdField = "model_id";
        private const string ActionField = "action";
        private const string ProgIdField = "prog_id";

        /// <summary>
        /// Initializes a new <see cref="PermissionModelBusinessObject"/>.
        /// </summary>
        /// <param name="ctx">The business context.</param>
        /// <param name="accessToken">The current request's access token.</param>
        /// <param name="progId">The program identifier.</param>
        /// <param name="isLocalCall">Whether the call originates from a local source.</param>
        /// <remarks>
        /// WARNING: the parameter list must match what <see cref="BusinessObjectFactory"/> passes to
        /// <c>Activator.CreateInstance</c>; the <c>ReservedProgIdConstructionTests</c> gate keeps it true.
        /// </remarks>
        public PermissionModelBusinessObject(IBusinessObjectContext ctx, Guid accessToken, string progId, bool isLocalCall = false)
            : base(ctx, accessToken, progId, isLocalCall)
        {
        }

        /// <inheritdoc/>
        /// <remarks>
        /// A member's ProgId that is not a registered function gets an error on the field, so the operator learns it
        /// before saving. The save checks it again.
        /// </remarks>
        public override FieldValueChangeResult FieldValueChange(FieldValueChangeArgs args)
        {
            var result = base.FieldValueChange(args);
            if (string.Equals(args.TableName, MemberTableName, StringComparison.OrdinalIgnoreCase)
                && string.Equals(args.FieldName, ProgIdField, StringComparison.OrdinalIgnoreCase)
                && StringUtilities.IsNotEmpty(args.Value)
                && FindProgram(args.Value.Trim()) is null)
            {
                result.Errors[ProgIdField] = Format(PolhemMessages.PermissionModelMemberNotRegistered,
                    "'{0}' is not a registered function.", args.Value.Trim());
            }
            return result;
        }

        /// <inheritdoc/>
        protected override void DoBeforeSave(SaveContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            base.DoBeforeSave(context);

            var dataSet = context.DataSet;
            var master = PermissionFormSupport.LiveRows(dataSet, MasterTableName).ToList();
            // A save that carries rules or members without their model never gets here: the framework's write
            // scope refuses detail rows whose master the payload does not carry.
            if (master.Count == 0) { return; }
            if (master.Count > 1)
            {
                throw new UserMessageException(PolhemMessages.SaveOneRecordRequired,
                    "Save must carry one '{0}' record: its totals or rules read the rows of '{1}'.",
                    MasterTableName, MemberTableName);
            }

            var masterRow = master[0];
            string modelId = ValueUtilities.CStr(masterRow[ModelIdField]).Trim();
            masterRow[ModelIdField] = modelId;
            if (masterRow.RowState == DataRowState.Modified
                && !StringUtilities.IsEquals(ValueUtilities.CStr(masterRow[ModelIdField, DataRowVersion.Original]), modelId))
            {
                throw new UserMessageException(PolhemMessages.PermissionModelIdChanged,
                    "The id of a saved permission model cannot be changed, because role grants name the model by it.");
            }

            PermissionFormSupport.CompleteStoredRows(context, masterRow, [RuleTableName, MemberTableName]);
            PermissionFormSupport.Stamp(dataSet, RuleTableName, ModelIdField, modelId);
            PermissionFormSupport.Stamp(dataSet, MemberTableName, ModelIdField, modelId);

            var granted = CheckRules(dataSet);
            CheckMembers(dataSet, modelId, granted);
        }

        /// <inheritdoc/>
        protected override void DoAfterSave(SaveContext context)
        {
            base.DoAfterSave(context);
            InvalidatePermissions();
        }

        /// <inheritdoc/>
        protected override void DoAfterDelete(DeleteContext context)
        {
            base.DoAfterDelete(context);
            InvalidatePermissions();
        }

        /// <summary>
        /// Checks that every rule names one action, once, and returns the actions the rules grant.
        /// </summary>
        private static PermissionActions CheckRules(DataSet dataSet)
        {
            var granted = PermissionActions.None;
            foreach (var row in PermissionFormSupport.LiveRows(dataSet, RuleTableName))
            {
                var action = (PermissionActions)ValueUtilities.CInt(row[ActionField]);
                if (!PermissionFormSupport.IsSingleAction(action))
                {
                    throw new UserMessageException(PolhemMessages.PermissionModelRuleInvalidAction,
                        "Each rule of a permission model names one action.");
                }
                if ((granted & action) != 0)
                {
                    throw new UserMessageException(PolhemMessages.PermissionModelRuleDuplicated,
                        "The action '{0}' is listed more than once.", action.ToString());
                }
                granted |= action;
            }
            return granted;
        }

        /// <summary>
        /// Checks each member, and writes its ProgId in the casing the registry declares.
        /// </summary>
        private void CheckMembers(DataSet dataSet, string modelId, PermissionActions granted)
        {
            var otherModels = OtherCompanyModelsByProgId(modelId);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in PermissionFormSupport.LiveRows(dataSet, MemberTableName))
            {
                string entered = ValueUtilities.CStr(row[ProgIdField]).Trim();
                if (StringUtilities.IsEmpty(entered)) { continue; }

                var program = FindProgram(entered)
                    ?? throw new UserMessageException(PolhemMessages.PermissionModelMemberNotRegistered,
                        "'{0}' is not a registered function.", entered);
                string progId = program.ProgId;
                if (!string.Equals(ValueUtilities.CStr(row[ProgIdField]), progId, StringComparison.Ordinal))
                {
                    row[ProgIdField] = progId;
                }

                if (!seen.Add(progId))
                {
                    throw new UserMessageException(PolhemMessages.PermissionModelMemberDuplicated,
                        "'{0}' is listed more than once.", progId);
                }
                if (otherModels.TryGetValue(progId, out var otherModelId))
                {
                    throw new UserMessageException(PolhemMessages.PermissionModelMemberInOtherModel,
                        "'{0}' already belongs to the permission model '{1}'.", progId, otherModelId);
                }

                var uncovered = program.Actions & ~granted;
                if (uncovered != PermissionActions.None)
                {
                    throw new UserMessageException(PolhemMessages.PermissionModelActionsUncovered,
                        "'{0}' offers actions this model does not grant: {1}.", progId, uncovered.ToString());
                }
            }
        }

        /// <summary>
        /// Maps each ProgId that another of the session company's models lists to that model's id.
        /// </summary>
        /// <remarks>
        /// Read from the cached snapshot, which another process may have changed since; the unique index on
        /// <c>(sys_company_id, prog_id)</c> is what refuses a member listed twice in the end.
        /// </remarks>
        private Dictionary<string, string> OtherCompanyModelsByProgId(string modelId)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string? companyId = CompanyScope.CompanyId;
            if (string.IsNullOrEmpty(companyId)) { return map; }

            var snapshot = Services.GetService<IRolePermissionService>()?.Get(companyId);
            foreach (var member in (snapshot?.ModelMembers ?? []).Where(member => !StringUtilities.IsEquals(member.ModelId, modelId)))
            {
                map.TryAdd(member.ProgId, member.ModelId);
            }
            return map;
        }

        private ProgramItem? FindProgram(string progId)
        {
            var items = DefineAccess.GetProgramSettings().Items;
            return items is not null && items.Contains(progId) ? items[progId] : null;
        }

        private string Format(string fullKey, string englishText, params object[] arguments)
            => PermissionFormSupport.Format(LanguageService, GetCurrentCustomizeId(), GetCurrentLang(), fullKey, englishText, arguments);

        private void InvalidatePermissions()
            => PermissionFormSupport.InvalidatePermissions(Services, AccessToken, CompanyScope.CompanyId,
                Services.GetService<ILogger<PermissionModelBusinessObject>>());
    }
}
