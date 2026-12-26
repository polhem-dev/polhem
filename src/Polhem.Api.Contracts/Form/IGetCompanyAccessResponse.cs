using Polhem.Definition.Identity;

namespace Polhem.Api.Contracts.Form
{
    /// <summary>
    /// Contract interface for the response of listing the companies an account of the head company may enter.
    /// </summary>
    public interface IGetCompanyAccessResponse
    {
        /// <summary>
        /// Gets the companies of the group: the enabled ones, and disabled ones the account still has a grant to.
        /// </summary>
        List<AccountCompanyAccess> Companies { get; }
    }
}
