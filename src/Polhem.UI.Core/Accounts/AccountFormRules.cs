using System.Data;
using Polhem.Api.Contracts.Form;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Layouts;
using Polhem.Definition.Settings;

namespace Polhem.UI.Core.Accounts
{
    /// <summary>
    /// What every front end does on the form that maintains the company's login accounts (<see cref="SysProgIds.User"/>),
    /// and nowhere else.
    /// </summary>
    /// <remarks>The rules shape the screen only. The server checks each of them again.</remarks>
    internal static class AccountFormRules
    {
        private const string EnabledField = "enabled";

        /// <summary>Returns whether a form maintains the login accounts.</summary>
        /// <param name="progId">The form's program id.</param>
        public static bool IsAccountForm(string? progId)
            => string.Equals(progId, SysProgIds.User, StringComparison.OrdinalIgnoreCase);

        /// <summary>Returns whether a form offers a command at all, whatever the user may do: no account is deleted.</summary>
        /// <param name="progId">The form's program id.</param>
        /// <param name="action">The command's action.</param>
        public static bool Offers(string? progId, PermissionActions action)
            => action != PermissionActions.Delete || !IsAccountForm(progId);

        /// <summary>Returns the connector that resets passwords, or <c>null</c> when the form has no such command.</summary>
        /// <param name="progId">The form's program id.</param>
        /// <param name="connector">The form's connector.</param>
        public static IUserPasswordConnector? PasswordConnector(string? progId, IFormApiConnector? connector)
            => IsAccountForm(progId) ? connector as IUserPasswordConnector : null;

        /// <summary>
        /// Returns whether a form sets which companies an account may enter: only the head company of a group decides that,
        /// on the form of the login accounts.
        /// </summary>
        /// <param name="progId">The form's program id.</param>
        /// <param name="company">The company the user signed in to, or <c>null</c>.</param>
        public static bool SetsCompanyAccess(string? progId, CompanyInfo? company)
            => IsAccountForm(progId) && company is { IsHeadCompany: true };

        /// <summary>Returns the login id of an account, or an empty string.</summary>
        /// <param name="row">The account's row, or <c>null</c>.</param>
        public static string LoginId(DataRow? row)
            => row is not null && row.Table.Columns.Contains(SysFields.Id) ? row[SysFields.Id] as string ?? string.Empty : string.Empty;

        /// <summary>Returns the login id and the name of an account, to show whose password is set.</summary>
        /// <param name="row">The account's row, of the list or of the record.</param>
        /// <returns>The text; empty when the row is <c>null</c> or has neither field.</returns>
        public static string Describe(DataRow? row)
        {
            if (row is null) { return string.Empty; }
            string[] fields = [SysFields.Id, SysFields.Name];
            return string.Join(' ', fields.Where(row.Table.Columns.Contains)
                .Select(field => row[field] as string)
                .Where(text => !string.IsNullOrWhiteSpace(text)));
        }

        /// <summary>Returns the fields that lock while the user edits their own account: nobody disables it.</summary>
        /// <param name="progId">The form's program id.</param>
        /// <param name="layout">The form's layout.</param>
        /// <returns>The fields that are editable now, so unlocking them restores the layout.</returns>
        public static IReadOnlyList<LayoutField> FindOwnLockedFields(string? progId, FormLayout? layout)
            => IsAccountForm(progId)
                ? [.. (layout?.Sections ?? []).SelectMany(section => section.Fields ?? [])
                    .Where(field => !field.ReadOnly && string.Equals(field.FieldName, EnabledField, StringComparison.OrdinalIgnoreCase))]
                : [];

        /// <summary>Locks the fields for the user's own account, and unlocks them for any other.</summary>
        /// <param name="fields">The fields, from <see cref="FindOwnLockedFields"/>.</param>
        /// <param name="record">The record about to show.</param>
        /// <param name="identity">Who is signed in, or <c>null</c>.</param>
        public static void LockOwn(IReadOnlyList<LayoutField> fields, DataRow? record, UserIdentity? identity)
        {
            if (fields.Count == 0) { return; }
            var isOwn = record is not null && identity is { } user && user.UserRowId != Guid.Empty
                && FormDataGuard.TryGetRowId(record, out var rowId) && rowId == user.UserRowId;
            foreach (var field in fields) { field.ReadOnly = isOwn; }
        }

        /// <summary>Checks what the user typed before it is sent. The server judges the password itself.</summary>
        /// <param name="currentPassword">The current password, or <c>null</c> when it is not asked for.</param>
        /// <param name="newPassword">The new password.</param>
        /// <param name="confirmation">The new password again.</param>
        /// <returns>The <see cref="PolhemUIText"/> key of what is wrong, or <c>null</c>.</returns>
        public static string? CheckPasswords(string? currentPassword, string newPassword, string confirmation)
        {
            if (currentPassword is { Length: 0 }) { return PolhemUIText.CurrentPasswordRequired; }
            if (newPassword.Length == 0) { return PolhemUIText.NewPasswordRequired; }
            return string.Equals(newPassword, confirmation, StringComparison.Ordinal) ? null : PolhemUIText.NewPasswordMismatch;
        }
    }
}
