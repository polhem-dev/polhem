using Polhem.Api.Contracts.Form;
using Polhem.Definition.Identity;

namespace Polhem.Business.Form
{
    /// <summary>
    /// Output result for listing the head company's accounts granted to the caller's company.
    /// </summary>
    public sealed class GetGroupAccountsResult : BusinessResult, IGetGroupAccountsResponse
    {
        /// <summary>
        /// Gets or sets the accounts, ordered by login id.
        /// </summary>
        public List<GroupAccountSummary> Accounts { get; set; } = [];
    }
}
