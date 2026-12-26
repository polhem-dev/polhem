using System.Data;
using System.Globalization;
using Avalonia;
using Polhem.Api.Contracts.Form;
using Polhem.Definition.Language;
using Polhem.UI.Avalonia.Controls.Editors;
using Polhem.UI.Core.Accounts;

namespace Polhem.UI.Avalonia.Views
{
    /// <summary>
    /// The dialog that sets which companies of the group a login account may enter, which the list opens from its toolbar.
    /// </summary>
    internal static class CompanyAccessPrompt
    {
        /// <summary>Shows the dialog until the change is saved or the user cancels.</summary>
        /// <param name="host">A visual inside the owning top level.</param>
        /// <param name="connector">The connector that reads and sets the companies.</param>
        /// <param name="rowId">The account's row id.</param>
        /// <param name="account">The account's row, to show whose companies are set.</param>
        public static async Task ShowAsync(Visual host, IGroupAccessConnector connector, Guid rowId, DataRow? account)
        {
            var panel = new CompanyAccessPanel(new CompanyAccessEditor(connector, rowId));
            var title = string.Format(CultureInfo.CurrentCulture, UIText.Get(PolhemUIText.CompanyAccessTitle), AccountFormRules.LoginId(account));
            var shown = PanelDialog.ShowAsync(host, title, panel);
            await panel.LoadAsync().ConfigureAwait(true);
            await shown.ConfigureAwait(true);
        }
    }
}
