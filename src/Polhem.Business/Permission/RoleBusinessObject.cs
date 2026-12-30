using System.Data;
using Polhem.Business.Form;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Definition;
using Polhem.Core.Data;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;
using Microsoft.Extensions.Logging;

namespace Polhem.Business.Permission
{
    /// <summary>
    /// Maintenance business object for a company's roles (<c>st_role</c>, with its grants in <c>st_role_grant</c> and
    /// its users in <c>st_user_role</c>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// An ordinary form business object with three duties. Before a save it checks the record: every grant names one
    /// of the company's permission models and an action that model can grant, no model and action are granted twice,
    /// and every user exists, can sign in to the company and is listed once. It copies the master's role id to every grant
    /// and user, which the permission snapshot reads them by, and keeps a saved role's id from changing. After a save
    /// or a delete it evicts the company's permission snapshot and announces the change to other processes.
    /// </para>
    /// <para>
    /// The checks read the record as stored as well as the payload, so a caller of the API that sends only the rows
    /// it changed is checked against the whole record. A save that removes the caller's own access to this form is
    /// not refused; <c>db seed-admin</c> grants it to the administrator role again.
    /// </para>
    /// <para>
    /// A user role stores the user's row id (<c>user_rowid</c>), since a login id is unique only within its owner
    /// company (ADR-071). The operator works with the login id, the virtual <c>user_id</c> field: it is filled when a
    /// record is read, and resolved to the row id when it is entered and on save. A login id that resolves to no user
    /// who can sign in to the company is refused, so a save never writes an empty row id.
    /// </para>
    /// </remarks>
    public class RoleBusinessObject : FormBusinessObject
    {
        private const string MasterTableName = "Role";
        private const string GrantTableName = "RoleGrant";
        private const string UserTableName = "RoleUser";
        private const string RoleIdField = "role_id";
        private const string ModelIdField = "model_id";
        private const string ActionField = "action";
        private const string ScopeField = "scope";
        private const string UserIdField = "user_id";
        private const string UserRowIdField = "user_rowid";

        /// <summary>
        /// Initializes a new <see cref="RoleBusinessObject"/>.
        /// </summary>
        /// <param name="ctx">The business context.</param>
        /// <param name="accessToken">The current request's access token.</param>
        /// <param name="progId">The program identifier.</param>
        /// <param name="isLocalCall">Whether the call originates from a local source.</param>
        /// <remarks>
        /// WARNING: the parameter list must match what <see cref="BusinessObjectFactory"/> passes to
        /// <c>Activator.CreateInstance</c>; the <c>ReservedProgIdConstructionTests</c> gate keeps it true.
        /// </remarks>
        public RoleBusinessObject(IBusinessObjectContext ctx, Guid accessToken, string progId, bool isLocalCall = false)
            : base(ctx, accessToken, progId, isLocalCall)
        {
        }

        /// <inheritdoc/>
        /// <remarks>The users' login ids are filled in from their row ids.</remarks>
        public override GetDataResult GetData(GetDataArgs args)
        {
            var result = base.GetData(args);
            FillUserIds(result.DataSet);
            return result;
        }

        /// <inheritdoc/>
        /// <remarks>The users' table carries the login id column, which the framework leaves out of a virtual field.</remarks>
        public override GetNewDataResult GetNewData(GetNewDataArgs args)
        {
            var result = base.GetNewData(args);
            FillUserIds(result.DataSet);
            return result;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// A grant's permission model that the company does not have, or a user who cannot sign in to the company, gets an
        /// error on the field, so the operator learns it before saving. The save checks both again.
        /// </remarks>
        public override FieldValueChangeResult FieldValueChange(FieldValueChangeArgs args)
        {
            var result = base.FieldValueChange(args);
            if (StringUtilities.IsEmpty(args.Value)) { return result; }
            string value = args.Value.Trim();

            if (IsField(args, GrantTableName, ModelIdField) && FindModel(GetModels(), value) is null)
            {
                result.Errors[ModelIdField] = Format(PolhemMessages.RoleGrantModelUnknown,
                    "'{0}' is not a permission model of this company.", value);
            }
            else if (IsField(args, UserTableName, UserIdField))
            {
                var userRowId = ResolveUserRowId(value);
                if (userRowId == Guid.Empty)
                {
                    result.Errors[UserIdField] = Format(PolhemMessages.RoleUserUnknown,
                        "'{0}' is not a user who can enter this company.", value);
                }
                else
                {
                    result.SetValue(UserRowIdField, userRowId, typeof(Guid));
                }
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
            // Nothing is left to check: `EnforceDetailOwnership` has refused a grant or a user the save keeps without
            // its role.
            if (master.Count == 0) { return; }
            if (master.Count > 1)
            {
                throw new UserMessageException(PolhemMessages.SaveOneRecordRequired,
                    "Save must carry one '{0}' record: its totals or rules read the rows of '{1}'.",
                    MasterTableName, GrantTableName);
            }

            var masterRow = master[0];
            string roleId = ValueUtilities.CStr(masterRow[SysFields.Id]).Trim();
            masterRow[SysFields.Id] = roleId;
            string? storedId = PermissionFormSupport.CompleteStoredRows(context, masterRow, SysFields.Id, [GrantTableName, UserTableName]);
            if (storedId is not null && !StringUtilities.IsEquals(storedId, roleId))
            {
                throw new UserMessageException(PolhemMessages.RoleIdChanged,
                    "The id of a saved role cannot be changed, because grants and user roles name the role by it.");
            }

            PermissionFormSupport.Stamp(dataSet, GrantTableName, RoleIdField, roleId);
            PermissionFormSupport.Stamp(dataSet, UserTableName, RoleIdField, roleId);

            CheckGrants(dataSet);
            CheckUsers(dataSet);
        }

        /// <inheritdoc/>
        protected override void DoAfterSave(SaveContext context)
        {
            base.DoAfterSave(context);
            InvalidatePermissions();
            // The refreshed record is read by the repository, which knows nothing of the virtual login id.
            FillUserIds(context.RefreshedDataSet);
        }

        /// <inheritdoc/>
        protected override void DoAfterDelete(DeleteContext context)
        {
            base.DoAfterDelete(context);
            InvalidatePermissions();
        }

        /// <summary>
        /// Checks each grant, and writes its model id in the casing the model declares.
        /// </summary>
        private void CheckGrants(DataSet dataSet)
        {
            var models = GetModels();
            var seen = new HashSet<(string ModelId, PermissionActions Action)>();
            foreach (var row in PermissionFormSupport.LiveRows(dataSet, GrantTableName))
            {
                string entered = ValueUtilities.CStr(row[ModelIdField]).Trim();
                var model = FindModel(models, entered)
                    ?? throw new UserMessageException(PolhemMessages.RoleGrantModelUnknown,
                        "'{0}' is not a permission model of this company.", entered);
                string modelId = model.ModelId;
                if (!string.Equals(ValueUtilities.CStr(row[ModelIdField]), modelId, StringComparison.Ordinal))
                {
                    row[ModelIdField] = modelId;
                }

                var action = (PermissionActions)ValueUtilities.CInt(row[ActionField]);
                if (!PermissionFormSupport.IsSingleAction(action)
                    || !Enum.IsDefined((ScopeStrategy)ValueUtilities.CInt(row[ScopeField])))
                {
                    throw new UserMessageException(PolhemMessages.RoleGrantInvalidAction,
                        "Each grant names one action and a defined record scope.");
                }
                if ((model.Actions & action) == 0)
                {
                    throw new UserMessageException(PolhemMessages.RoleGrantActionNotGranted,
                        "The permission model '{0}' cannot grant the action '{1}'.", modelId, action.ToString());
                }
                if (!seen.Add((modelId.ToUpperInvariant(), action)))
                {
                    throw new UserMessageException(PolhemMessages.RoleGrantDuplicated,
                        "The action '{1}' of the permission model '{0}' is granted more than once.", modelId, action.ToString());
                }
            }
        }

        /// <summary>
        /// Checks that each user can sign in to the company and is listed once, and writes each row's user row id.
        /// </summary>
        /// <remarks>
        /// A row's login id wins over its row id, since it is what the operator typed. A row without one, such as a
        /// stored row the save read back or a row from a caller that sends only the row id, is checked by the login id
        /// its row id names, which must lead back to the same account.
        /// </remarks>
        private void CheckUsers(DataSet dataSet)
        {
            if (!dataSet.Tables.Contains(UserTableName)) { return; }
            var table = dataSet.Tables[UserTableName]!;
            if (!table.Columns.Contains(UserRowIdField)) { table.Columns.Add(UserRowIdField, typeof(Guid)); }
            bool hasUserId = table.Columns.Contains(UserIdField);
            Func<Guid, string>? userIdOf = null;
            string UserIdOf(Guid rowId) => (userIdOf ??= UserIdReader())(rowId);

            var seen = new HashSet<Guid>();
            foreach (var row in PermissionFormSupport.LiveRows(dataSet, UserTableName))
            {
                var storedRowId = ValueUtilities.CGuid(row[UserRowIdField]);
                string sentUserId = hasUserId ? ValueUtilities.CStr(row[UserIdField]).Trim() : string.Empty;
                var (userRowId, userId) = RequireUser(sentUserId, storedRowId, UserIdOf);
                if (!seen.Add(userRowId))
                {
                    throw new UserMessageException(PolhemMessages.RoleUserDuplicated,
                        "The user '{0}' is listed more than once.", userId);
                }
                if (storedRowId != userRowId) { row[UserRowIdField] = userRowId; }
            }
        }

        /// <summary>
        /// Finds the account a row names, by its login id or, without one, by its row id.
        /// </summary>
        /// <exception cref="UserMessageException">The row names no account that can enter the company.</exception>
        private (Guid RowId, string UserId) RequireUser(string sentUserId, Guid storedRowId, Func<Guid, string> userIdOf)
        {
            bool byRowId = sentUserId.Length == 0;
            string userId = byRowId ? userIdOf(storedRowId) : sentUserId;

            var userRowId = ResolveUserRowId(userId);
            if (userRowId == Guid.Empty || (byRowId && userRowId != storedRowId))
            {
                // IMPORTANT: the message repeats only what the caller sent. The login id read from a row id can belong to
                // an account of another company in the same database.
                string sent = byRowId && storedRowId != Guid.Empty ? storedRowId.ToString() : userId;
                throw new UserMessageException(PolhemMessages.RoleUserUnknown,
                    "'{0}' is not a user who can enter this company.", sent);
            }
            return (userRowId, userId);
        }

        /// <summary>
        /// Adds the login id column to the users' table if it is missing, and fills each row's login id from its row id.
        /// </summary>
        private void FillUserIds(DataSet? dataSet)
        {
            if (dataSet is null || !dataSet.Tables.Contains(UserTableName)) { return; }
            var table = dataSet.Tables[UserTableName]!;
            if (!table.Columns.Contains(UserIdField)) { table.AddColumn(UserIdField, FieldDbType.String); }
            if (!table.Columns.Contains(UserRowIdField) || table.Rows.Count == 0) { return; }

            if (Services.GetService<IRepositoryFactory>() is null || CompanyDatabaseId() is null) { return; }
            var userIdOf = UserIdReader();
            bool unchanged = table.GetChanges() is null;
            foreach (DataRow row in table.Rows)
            {
                if (row.RowState == DataRowState.Deleted) { continue; }
                row[UserIdField] = userIdOf(ValueUtilities.CGuid(row[UserRowIdField]));
            }
            // The login ids are read, not entered: the record must not look edited.
            if (unchanged) { table.AcceptChanges(); }
        }

        private static bool IsField(FieldValueChangeArgs args, string tableName, string fieldName)
            => string.Equals(args.TableName, tableName, StringComparison.OrdinalIgnoreCase)
               && string.Equals(args.FieldName, fieldName, StringComparison.OrdinalIgnoreCase);

        private ComposedPermissionModels? GetModels()
        {
            string? companyId = CompanyScope.CompanyId;
            return string.IsNullOrEmpty(companyId)
                ? null
                : Services.GetService<IPermissionModelService>()?.Get(companyId);
        }

        private static PermissionModel? FindModel(ComposedPermissionModels? models, string modelId)
        {
            var collection = models?.Models.Models;
            return collection is not null && StringUtilities.IsNotEmpty(modelId) && collection.Contains(modelId)
                ? collection[modelId]
                : null;
        }

        /// <summary>
        /// Gets the row id of the account with the login id, or <see cref="Guid.Empty"/> when the session's company
        /// neither owns such an account nor was granted one.
        /// </summary>
        /// <remarks>
        /// One lookup by login id and company (<see cref="ICompanyUserRepository.FindAccount(string, string, string)"/>):
        /// a login id is unique only within its owner company, so looking it up without the company could name another
        /// customer's account. A disabled account is accepted: it keeps its roles for when it is enabled again. So is a
        /// group account whose grant the company turned off, or a role that lists one could no longer be saved.
        /// </remarks>
        private Guid ResolveUserRowId(string userId)
        {
            string? companyId = CompanyScope.CompanyId;
            string? databaseId = CompanyDatabaseId();
            if (string.IsNullOrEmpty(companyId) || databaseId is null || StringUtilities.IsEmpty(userId)) { return Guid.Empty; }
            if (Services.GetService<IRepositoryFactory>() is not { } factory) { return Guid.Empty; }
            return factory.Create<ICompanyUserRepository>(AccessToken).FindAccount(databaseId, companyId, userId)?.RowId
                ?? GroupAccounts.Find(Services, databaseId, companyId, userId)?.Account.RowId
                ?? Guid.Empty;
        }

        /// <summary>
        /// Gets a function that reads login ids by row id: of the accounts in the company's database, and of those the group's
        /// head company granted to the company, whose list is read once and only when a row needs it.
        /// </summary>
        /// <remarks>
        /// IMPORTANT: a projection is not read. The operator's client sends the login id back, and the save goes by it, so an
        /// outdated one could hand the role to another account. For the same reason a granted account gets no login id while the
        /// company owns an account with it, and the save refuses the row instead of passing the role on.
        /// </remarks>
        private Func<Guid, string> UserIdReader()
        {
            string? companyId = CompanyScope.CompanyId;
            string? databaseId = CompanyDatabaseId();
            if (string.IsNullOrEmpty(companyId) || databaseId is null || Services.GetService<IRepositoryFactory>() is not { } factory)
                return _ => string.Empty;

            var users = factory.Create<ICompanyUserRepository>(AccessToken);
            var granted = new Lazy<Dictionary<Guid, string>>(() => GroupAccounts.List(Services, databaseId, companyId)
                .ToDictionary(row => row.Account.RowId, row => row.Account.UserId));
            return userRowId =>
            {
                if (userRowId == Guid.Empty) { return string.Empty; }
                string userId = users.GetUserId(databaseId, userRowId);
                if (userId.Length > 0 || !granted.Value.TryGetValue(userRowId, out string? grantedId)) { return userId; }
                return users.FindAccount(databaseId, companyId, grantedId) is { } other && other.RowId != userRowId ? string.Empty : grantedId;
            };
        }

        // The database of the session's company. An account granted to it may be in the head company's.
        private string? CompanyDatabaseId()
        {
            string? companyId = CompanyScope.CompanyId;
            string? databaseId = string.IsNullOrEmpty(companyId)
                ? null
                : Services.GetService<ICompanyInfoService>()?.Get(companyId)?.CompanyDatabaseId;
            return StringUtilities.IsEmpty(databaseId) ? null : databaseId;
        }

        private string Format(string fullKey, string englishText, params object[] arguments)
            => PermissionFormSupport.Format(LanguageService, GetCurrentCustomizeId(), GetCurrentLang(), fullKey, englishText, arguments);

        private void InvalidatePermissions()
            => PermissionFormSupport.InvalidatePermissions(Services, AccessToken, CompanyScope.CompanyId,
                Services.GetService<ILogger<RoleBusinessObject>>());
    }
}
