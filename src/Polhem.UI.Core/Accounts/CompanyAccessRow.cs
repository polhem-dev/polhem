using Polhem.Definition.Identity;
using Polhem.Definition.Language;

namespace Polhem.UI.Core.Accounts
{
    /// <summary>One company in the dialog that sets which companies an account may enter.</summary>
    internal sealed class CompanyAccessRow(AccountCompanyAccess access)
    {
        /// <summary>Gets what the server said about the company.</summary>
        public AccountCompanyAccess Access { get; } = access;

        /// <summary>Gets whether the user may tick or clear the company; an account always enters the head company.</summary>
        public bool CanChange => !Access.IsHeadCompany;

        /// <summary>Gets or sets whether the company is ticked.</summary>
        public bool IsChecked { get; set; } = access.IsHeadCompany || access.Granted;

        /// <summary>Gets whether the company turned the grant off, which only the company itself undoes.</summary>
        public bool IsDisabledByCompany => Access is { IsHeadCompany: false, Granted: true, Enabled: false };

        /// <summary>Gets the <see cref="PolhemUIText"/> key of the state, or <c>null</c> without a grant.</summary>
        public string? StatusKey => Access switch
        {
            { IsHeadCompany: true } => PolhemUIText.CompanyAccessHead,
            { Granted: false } => null,
            { Enabled: true } => PolhemUIText.CompanyAccessGranted,
            _ => PolhemUIText.CompanyAccessDisabled,
        };
    }
}
