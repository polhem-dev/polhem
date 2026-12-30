using System.Data;
using System.Globalization;
using Polhem.Business.AuditLog;
using Polhem.Business.Form;
using Polhem.Business.Security;
using Polhem.Core;
using Polhem.Core.Data;
using Polhem.Core.Exceptions;
using Polhem.Core.Security;
using Polhem.Definition;
using Polhem.Definition.Attributes;
using Polhem.Definition.Forms;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Logging;
using Polhem.Definition.Security;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Business.Permission
{
    /// <summary>
    /// Maintenance business object for the accounts a company owns (<c>st_user</c>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The form engine confines the form to the signed-in company, as it does every company form. This class adds what an
    /// account needs beyond that: an account is disabled, never deleted; its login id is fixed once it is saved; nobody
    /// disables their own account; a copy of an account kept elsewhere (<c>is_projection</c>) is not edited; and disabling
    /// an account ends its sessions. Every check reads the stored account, not the original values the payload claims.
    /// </para>
    /// <para>
    /// The password is not a field of the form. <see cref="ProtectedFields"/> keeps its column out of every read and write
    /// of the form engine, and <see cref="ResetUserPassword"/> is how an administrator sets one. An account without a
    /// password cannot sign in.
    /// </para>
    /// <para>
    /// In a company group, the head company also decides here which other companies its
    /// accounts may enter (<see cref="SetCompanyAccess"/>), and each of those companies sees the accounts let into it and can
    /// turn them away (<see cref="GetGroupAccounts"/>, <see cref="SetGroupAccountEnabled"/>). The form itself still lists the
    /// owned accounts only.
    /// </para>
    /// <para>
    /// WARNING: whoever may update accounts can set the password of an administrator and sign in as one, so the
    /// <see cref="SysProgIds.User"/> permission model is for administrators only, like <see cref="SysProgIds.Role"/>.
    /// </para>
    /// </remarks>
    public partial class UserBusinessObject : FormBusinessObject
    {
        private const string UserTable = AccountTableGuard.TableName;
        private const string EnabledField = "enabled";
        private const string TimeZoneField = "time_zone";

        /// <summary>
        /// Initializes a new <see cref="UserBusinessObject"/>.
        /// </summary>
        /// <param name="ctx">The business context.</param>
        /// <param name="accessToken">The current request's access token.</param>
        /// <param name="progId">The program identifier.</param>
        /// <param name="isLocalCall">Whether the call originates from a local source.</param>
        /// <remarks>
        /// WARNING: the parameter list must match what <see cref="BusinessObjectFactory"/> passes to
        /// <c>Activator.CreateInstance</c>; the <c>ReservedProgIdConstructionTests</c> gate keeps it true.
        /// </remarks>
        public UserBusinessObject(IBusinessObjectContext ctx, Guid accessToken, string progId, bool isLocalCall = false)
            : base(ctx, accessToken, progId, isLocalCall)
        {
        }

        /// <summary>
        /// Sets a new password on an account the caller's company owns, and ends the account's sessions in it and in the companies it
        /// was granted to.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <remarks>
        /// Needs the <c>Update</c> permission on the form, and the account must be in the caller's record scope for it. The
        /// sessions end on every server, the caller's own included when they reset their own password. A disabled account
        /// stays disabled.
        /// <para>
        /// The password is stored before the sessions end. When ending them fails, the call reports the error although the
        /// new password already holds; calling it again ends them.
        /// </para>
        /// <para>
        /// The protection level is <see cref="ApiProtectionLevel.Encoded"/> for the reason
        /// <see cref="Polhem.Business.System.SystemBusinessObject.ChangePassword"/> gives.
        /// </para>
        /// </remarks>
        /// <exception cref="ForbiddenException">Thrown when the caller may not update accounts.</exception>
        /// <exception cref="UserMessageException">
        /// Thrown when the password is too short or too long, or the caller's company does not maintain the account.
        /// </exception>
        [ApiAccessControl(ApiProtectionLevel.Encoded, ApiAccessRequirement.Authenticated,
            ReplayProtection = ApiReplayProtection.UniqueSequence)]
        public virtual ResetUserPasswordResult ResetUserPassword(ResetUserPasswordArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);
            RequireLiveSession();
            Authorize(PermissionActions.Update);
            PasswordPolicy.Require(args.NewPassword);

            var company = RequireCompany();
            var account = RequireMaintainedInScope(company, args.RowId);
            if (!Users.ResetPassword(company.CompanyDatabaseId, company.CompanyId, account.RowId, PasswordHasher.HashPassword(args.NewPassword)))
            {
                throw NotMaintained();
            }

            if (ChangeAuditEnabled())
            {
                // WARNING: a password, or its hash, must not reach the log database; the action alone is recorded.
                string rowKey = account.RowId.ToString();
                WriteAuditBestEffort(UserActions.ResetUserPassword, rowKey, () => WriteChangeAudit(ChangeKind.Update, rowKey,
                    AuditDiffGram.ForInsert(UserTable, [(SysFields.Id, account.UserId)]),
                    MasterTableNameOf(DefineAccess.GetFormSchema(ProgId)), ProgId + "." + UserActions.ResetUserPassword));
            }
            var tracker = Services.GetService<ILoginAttemptTracker>();
            foreach (string signedInTo in GroupAccounts.CompaniesOf(Services, account.RowId, company.CompanyId))
                tracker?.Reset(signedInTo, account.UserId);
            tracker?.Reset(company.CompanyId, PasswordChangeLockout.IdOf(account.RowId));
            tracker?.Reset(company.CompanyId, GrantSignInLockout.IdOf(account.RowId));
            EndSessions(company, account.RowId);
            return new ResetUserPasswordResult();
        }

        /// <inheritdoc/>
        protected override void DoBeforeSave(SaveContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            _changedAccount = null;
            RemoveUndeclaredData(context.DataSet, context.Schema);
            base.DoBeforeSave(context);
            string masterTableName = MasterTableNameOf(context.Schema);
            if (!context.DataSet.Tables.Contains(masterTableName)) { return; }

            var table = context.DataSet.Tables[masterTableName]!;
            if (table.Rows.Cast<DataRow>().Any(row => row.RowState == DataRowState.Deleted)) { throw DeleteRefused(); }
            var changed = table.Rows.Cast<DataRow>()
                .Where(row => row.RowState is DataRowState.Added or DataRowState.Modified).ToList();
            if (changed.Count == 0) { return; }
            if (changed.Count > 1)
            {
                throw new UserMessageException(PolhemMessages.SaveOneRecordRequired,
                    "Save must carry one '{0}' record: its totals or rules read the rows of '{1}'.", masterTableName, masterTableName);
            }

            var company = RequireCompany();
            if (changed[0].RowState == DataRowState.Added) { CheckNewAccount(company, changed[0]); }
            else
            {
                CheckStoredAccount(company, changed[0]);
                _changedAccount = ValueUtilities.CGuid(changed[0][SysFields.RowId]);
                RestoreOriginals(context, changed[0]);
            }
            CheckTimeZone(changed[0]);
        }

        /// <inheritdoc/>
        /// <remarks>
        /// A saved account that is disabled has its sessions ended, on every server. The copies of an account of a group's head
        /// company in the databases of other companies are then brought up to date (<see cref="ICompanyUserProjection"/>); one
        /// that cannot be written is logged and the save stands.
        /// </remarks>
        protected override void DoAfterSave(SaveContext context)
        {
            base.DoAfterSave(context);
            var saved = PermissionFormSupport.LiveRows(context.DataSet, MasterTableNameOf(context.Schema)).ToList();
            if (saved.Count == 0) { return; }
            var disabled = saved
                .Where(row => row.Table.Columns.Contains(EnabledField) && !ValueUtilities.CBool(row[EnabledField]))
                .Select(row => ValueUtilities.CGuid(row[SysFields.RowId]))
                .ToList();

            // The rows are the payload's, and one that was not changed was not checked before the save.
            var company = RequireCompany();
            foreach (var rowId in disabled.Where(rowId => FindMaintained(company, rowId) is { Enabled: false }))
            {
                EndSessions(company, rowId);
            }
            // IMPORTANT: only the account checked before the save. The payload may hold any number of unchanged rows, and each would
            // ask every database of the group. A new account has no grant yet and so no copy.
            if (_changedAccount is { } changed) { GroupAccounts.SyncProjections(Services, company, changed); }
        }

        // The stored account the current save changes.
        private Guid? _changedAccount;

        /// <inheritdoc/>
        /// <remarks>
        /// Always refused. The form offers no <c>Delete</c> action, so the call normally ends at the permission check; this
        /// holds when a deployment registers the action all the same.
        /// </remarks>
        protected override void DoBeforeDelete(DeleteContext context) => throw DeleteRefused();

        private static readonly AuditRule s_accountRule =
            new(SysProgIds.User, AuditRuleMode.On, AuditRuleMode.Inherit, IsSensitive: true);

        /// <inheritdoc/>
        /// <remarks>
        /// Who may sign in, and with which password, is a grant of capability: its changes are recorded whatever the
        /// company's rules say. Whether views are recorded stays with the rule.
        /// </remarks>
        private protected override AuditRule? ApplyAuditFloor(AuditRule? rule)
            => rule is null ? s_accountRule : rule with { ChangeMode = AuditRuleMode.On, IsSensitive = true };

        /// <summary>
        /// Drops what the form does not declare from the payload, and the columns the caller never sets.
        /// </summary>
        /// <remarks>
        /// IMPORTANT: the form engine writes none of it anyway. It is dropped because the change audit records the payload
        /// as it stands, and a password or a hash that a caller added would otherwise reach the log database.
        /// </remarks>
        private static void RemoveUndeclaredData(DataSet dataSet, FormSchema schema)
        {
            foreach (var table in dataSet.Tables.Cast<DataTable>().ToList())
            {
                var formTable = schema.Tables?.GetOrDefault(table.TableName);
                if (formTable is null)
                {
                    dataSet.Tables.Remove(table);
                    continue;
                }
                foreach (var column in table.Columns.Cast<DataColumn>()
                    .Where(column => formTable.Fields?.Contains(column.ColumnName) != true
                        || ProtectedFields.IsProtected(UserTable, column.ColumnName)
                        || StringUtilities.IsEquals(column.ColumnName, SysFields.CompanyId))
                    .ToList())
                {
                    table.Columns.Remove(column);
                }
            }
        }

        private void CheckNewAccount(CompanyInfo company, DataRow row)
        {
            string userId = TrimmedUserId(row);
            // Accounts of the company's group count as well: a login id must name one account wherever it can sign in.
            // The save checks a granted one again under a lock (`DataFormRepository`), since the head company may be granting
            // it at this moment.
            if (userId.Length > 0 && (Users.FindAccount(company.CompanyDatabaseId, company.CompanyId, userId) is not null
                || GroupAccounts.Find(Services, company.CompanyDatabaseId, company.CompanyId, userId) is not null))
            {
                throw new UserMessageException(PolhemMessages.UserIdDuplicated, "The login id '{0}' is already taken.", userId);
            }
        }

        private void CheckStoredAccount(CompanyInfo company, DataRow row)
        {
            var account = FindMaintained(company, ValueUtilities.CGuid(row[SysFields.RowId])) ?? throw NotMaintained();
            if (!string.Equals(TrimmedUserId(row), account.UserId, StringComparison.Ordinal))
            {
                throw new UserMessageException(PolhemMessages.UserIdChanged, "The login id of a saved account cannot be changed.");
            }
            if (account.RowId == CompanyScope.UserRowId && !ValueUtilities.CBool(row[EnabledField]))
            {
                throw new UserMessageException(PolhemMessages.UserDisablesSelf, "You cannot disable your own account.");
            }
        }

        /// <summary>
        /// Replaces the original values a payload claims for the account with the stored ones.
        /// </summary>
        /// <remarks>
        /// The change audit reports the difference between the two versions of the row. A payload whose original already
        /// says "disabled" would disable the account and record no change to it.
        /// </remarks>
        private static void RestoreOriginals(SaveContext context, DataRow row)
        {
            var storedRows = context.Repository.GetRowsByRowId(row.Table.TableName, string.Empty, [ValueUtilities.CGuid(row[SysFields.RowId])]).Rows;
            if (storedRows.Count == 0) { throw NotMaintained(); }
            var stored = storedRows[0];
            row.RewriteVersions((column, version, value) =>
                version == DataRowVersion.Original && column.Expression.Length == 0 && stored.Table.Columns.Contains(column.ColumnName)
                    ? ConvertTo(column.DataType, stored[column.ColumnName], value)
                    : value);
        }

        // A type the payload spells differently and that cannot be converted keeps the value the payload has.
        private static object ConvertTo(Type type, object stored, object fallback)
        {
            if (stored is DBNull) { return type == typeof(string) ? string.Empty : stored; }
            if (type.IsInstanceOfType(stored)) { return stored; }
            return stored is IConvertible && (type.IsPrimitive || type == typeof(string) || type == typeof(decimal))
                ? Convert.ChangeType(stored, type, CultureInfo.InvariantCulture)
                : fallback;
        }

        private static string MasterTableNameOf(FormSchema schema) => schema.MasterTable?.TableName ?? string.Empty;

        private static string TrimmedUserId(DataRow row) => Trimmed(row, SysFields.Id);

        // Written back only when it differs, so an unchanged field stays unchanged.
        private static string Trimmed(DataRow row, string fieldName)
        {
            string stored = ValueUtilities.CStr(row[fieldName]);
            string trimmed = stored.Trim();
            if (trimmed.Length != stored.Length) { row[fieldName] = trimmed; }
            return trimmed;
        }

        private static void CheckTimeZone(DataRow row)
        {
            if (!row.Table.Columns.Contains(TimeZoneField)) { return; }
            string timeZone = Trimmed(row, TimeZoneField);
            if (timeZone.Length > 0 && !TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out _))
                throw new UserMessageException(PolhemMessages.UserTimeZoneUnknown, "'{0}' is not a known time zone.", timeZone);
        }

        // An account that is granted to the company from its group is found as well, but only its owner maintains it.
        private CompanyUserRow? FindMaintained(CompanyInfo company, Guid rowId)
        {
            var account = Users.FindAccount(company.CompanyDatabaseId, company.CompanyId, rowId);
            return account is { IsProjection: false } && StringUtilities.IsEquals(account.OwnerCompanyId, company.CompanyId)
                ? account
                : null;
        }

        // Ends the account's sessions in the company that owns it and in every company it was granted to.
        private void EndSessions(CompanyInfo company, Guid userRowId)
        {
            foreach (string companyId in GroupAccounts.CompaniesOf(Services, userRowId, company.CompanyId))
                EndSessionsIn(companyId, userRowId);
        }

        private void EndSessionsIn(string companyId, Guid userRowId)
            => Services.GetRequiredService<IRepositoryFactory>().Create<ISessionRepository>()
                .DeleteUserSessions(userRowId, companyId, SessionInfoService.RemoveByStorageKey);

        private CompanyInfo RequireCompany()
        {
            string? companyId = CompanyScope.CompanyId;
            return (string.IsNullOrEmpty(companyId) ? null : Services.GetRequiredService<ICompanyInfoService>().Get(companyId))
                ?? throw NotMaintained();
        }

        private ICompanyUserRepository Users
            => Services.GetRequiredService<IRepositoryFactory>().Create<ICompanyUserRepository>();

        // One message for an account that does not exist and one of another company, so a row id reveals nothing.
        private static UserMessageException NotMaintained()
            => new(PolhemMessages.UserNotMaintained, "The account does not exist or is not maintained by this company.");

        private static UserMessageException DeleteRefused()
            => new(PolhemMessages.UserDeleteRefused, "An account cannot be deleted; disable it instead.");
    }
}
