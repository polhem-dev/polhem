using Polhem.Definition.Settings;
using Polhem.UI.Core.Accounts;

namespace Polhem.Web.Blazor.Components
{
    public abstract partial class FormPageBase
    {
        /// <summary>
        /// Gets whether the page shows the head company's accounts that may enter this company, in place of a form.
        /// </summary>
        internal bool IsGroupAccountsPage => GroupAccountRules.IsPage(ProgId);

        /// <summary>Gets whether the toolbar offers to set which companies the selected account may enter.</summary>
        internal bool ShowsCompanyAccess
            => AccountFormRules.SetsCompanyAccess(ProgId, UserContext?.Company) && Can(PermissionActions.Update);

        /// <summary>Gets the account the company access dialog is open for, or <c>null</c>.</summary>
        internal Guid? CompanyAccessRowId { get; private set; }

        /// <summary>Gets the login id of that account.</summary>
        internal string CompanyAccessLoginId { get; private set; } = string.Empty;

        /// <summary>Opens the company access dialog for the selected account.</summary>
        internal void OnCompanyAccess()
        {
            if (_selectedRowId is not { } rowId || IsListLocked || !ShowsCompanyAccess) return;
            _notice = null;
            CompanyAccessRowId = rowId;
            CompanyAccessLoginId = AccountFormRules.LoginId(FindListRow(rowId));
        }

        /// <summary>Closes the company access dialog.</summary>
        internal void CloseCompanyAccess() => CompanyAccessRowId = null;
    }
}
