using Polhem.Api.Contracts.Form;
using Polhem.Definition.Identity;

namespace Polhem.Api.Core.Messages.Form
{
    /// <summary>
    /// API response for listing the companies an account of the head company may enter.
    /// </summary>
    public sealed class GetCompanyAccessResponse : ApiResponse, IGetCompanyAccessResponse
    {
        /// <summary>
        /// Gets or sets the companies of the group: the enabled ones, and disabled ones the account still has a grant to.
        /// </summary>
        public List<AccountCompanyAccess> Companies { get; set; } = [];
    }
}
