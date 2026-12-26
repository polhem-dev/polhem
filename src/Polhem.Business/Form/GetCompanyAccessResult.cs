using Polhem.Api.Contracts.Form;
using Polhem.Definition.Identity;

namespace Polhem.Business.Form
{
    /// <summary>
    /// Output result for listing the companies an account of the head company may enter.
    /// </summary>
    public sealed class GetCompanyAccessResult : BusinessResult, IGetCompanyAccessResponse
    {
        /// <summary>
        /// Gets or sets the companies of the group: the enabled ones, and disabled ones the account still has a grant to.
        /// </summary>
        public List<AccountCompanyAccess> Companies { get; set; } = [];
    }
}
