using Polhem.Definition.Identity;

namespace Polhem.Api.Contracts.Form
{
    /// <summary>
    /// Contract interface for the response of listing the head company's accounts granted to the caller's company.
    /// </summary>
    public interface IGetGroupAccountsResponse
    {
        /// <summary>
        /// Gets the accounts, ordered by login id.
        /// </summary>
        List<GroupAccountSummary> Accounts { get; }
    }
}
