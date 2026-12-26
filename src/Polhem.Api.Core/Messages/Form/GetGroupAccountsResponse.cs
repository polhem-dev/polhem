using Polhem.Api.Contracts.Form;
using Polhem.Definition.Identity;

namespace Polhem.Api.Core.Messages.Form
{
    /// <summary>
    /// API response for listing the head company's accounts granted to the caller's company.
    /// </summary>
    public sealed class GetGroupAccountsResponse : ApiResponse, IGetGroupAccountsResponse
    {
        /// <summary>
        /// Gets or sets the accounts, ordered by login id.
        /// </summary>
        public List<GroupAccountSummary> Accounts { get; set; } = [];
    }
}
