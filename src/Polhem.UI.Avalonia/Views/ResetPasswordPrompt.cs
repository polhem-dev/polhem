using System.Data;
using Avalonia;
using Polhem.Api.Contracts.Form;
using Polhem.Definition.Language;
using Polhem.UI.Avalonia.Controls.Editors;
using Polhem.UI.Core.Accounts;

namespace Polhem.UI.Avalonia.Views
{
    /// <summary>
    /// The dialog that resets the password of a login account, which the list opens from its toolbar and the record opens
    /// after a new account is saved.
    /// </summary>
    internal static class ResetPasswordPrompt
    {
        /// <summary>Shows the dialog until the password is set or the user cancels.</summary>
        /// <param name="host">A visual inside the owning top level.</param>
        /// <param name="connector">The connector that sets the password.</param>
        /// <param name="rowId">The account's row id.</param>
        /// <param name="account">The account's row, to show whose password is set.</param>
        public static Task ShowAsync(Visual host, IUserPasswordConnector connector, Guid rowId, DataRow? account)
        {
            var title = UIText.Get(PolhemUIText.ResetPassword);
            return PasswordDialog.ShowAsync(host, title, new PasswordPanel(title, AccountFormRules.Describe(account),
                UIText.Get(PolhemUIText.ResetPasswordHint), asksCurrentPassword: false,
                (_, newPassword) => connector.ResetUserPasswordAsync(rowId, newPassword)));
        }
    }
}
