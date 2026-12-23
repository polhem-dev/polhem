using System.Data;
using Polhem.Definition.Settings;
using Polhem.UI.Core;
using Polhem.UI.Core.Accounts;

namespace Polhem.Web.Blazor.Components
{
    public abstract partial class FormPageBase
    {
        // The account the reset password dialog is open for, captured so the answer acts on the account it named.
        private Guid? _passwordRowId;

        /// <summary>Gets whether the toolbar offers to reset the password of the selected account.</summary>
        internal bool ShowsResetPassword
            => AccountFormRules.IsAccountForm(ProgId) && Can(PermissionActions.Update);

        /// <summary>Gets whether the reset password dialog is open.</summary>
        internal bool IsResettingPassword => _passwordRowId is not null;

        /// <summary>Gets whose password the open dialog sets.</summary>
        internal string PasswordAccount { get; private set; } = string.Empty;

        /// <summary>Opens the reset password dialog for the selected account.</summary>
        internal void OnResetPassword()
        {
            if (_selectedRowId is not { } rowId || IsListLocked || !ShowsResetPassword) return;
            _notice = null;
            OpenResetPassword(rowId, FindListRow(rowId));
        }

        private void OpenResetPassword(Guid rowId, DataRow? account)
        {
            _passwordRowId = rowId;
            PasswordAccount = AccountFormRules.Describe(account);
        }

        /// <summary>Sets the password of the account the dialog is open for.</summary>
        /// <param name="currentPassword">Not asked for, so empty.</param>
        /// <param name="newPassword">The new password.</param>
        internal async Task ResetPasswordAsync(string currentPassword, string newPassword)
        {
            if (_passwordRowId is not { } rowId) return;
            await Client.Form(ProgId).ResetUserPasswordAsync(rowId, newPassword).ConfigureAwait(true);
        }

        /// <summary>Closes the reset password dialog. An account that was just added stays, without a password.</summary>
        internal void CloseResetPassword() => _passwordRowId = null;

        // The compact layout keeps every page read so far in the cards, the grid only the page on screen.
        private DataRow? FindListRow(Guid rowId)
            => _cardRows.Concat(_listRows?.Rows.Cast<DataRow>() ?? [])
                .FirstOrDefault(row => FormDataGuard.TryGetRowId(row, out var id) && id == rowId);
    }
}
