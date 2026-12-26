namespace Polhem.Api.Contracts.Form
{
    /// <summary>
    /// Contract for letting accounts of a group's head company into its other companies, from the account maintenance form
    /// (<c>User</c>).
    /// </summary>
    /// <remarks>
    /// It is separate from <see cref="IFormApiConnector"/> so that adding it breaks no existing implementation: a
    /// front end checks whether its connector also implements this interface. The API client's form connector does.
    /// </remarks>
    public interface IGroupAccessConnector
    {
        /// <summary>
        /// Lists the companies of the group and whether an account may enter them. For the head company only.
        /// </summary>
        /// <param name="rowId">The account's row id.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        Task<IGetCompanyAccessResponse> GetCompanyAccessAsync(Guid rowId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Lets an account into companies and shuts it out of others. For the head company only.
        /// </summary>
        /// <param name="rowId">The account's row id.</param>
        /// <param name="addedCompanyIds">The companies to let the account into.</param>
        /// <param name="removedCompanyIds">The companies to shut the account out of.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        Task<ISetCompanyAccessResponse> SetCompanyAccessAsync(Guid rowId, IEnumerable<string> addedCompanyIds,
            IEnumerable<string> removedCompanyIds, CancellationToken cancellationToken = default);

        /// <summary>
        /// Lists the head company's accounts that were granted access to the signed-in company.
        /// </summary>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        Task<IGetGroupAccountsResponse> GetGroupAccountsAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Turns the access of a head-company account to the signed-in company on or off.
        /// </summary>
        /// <param name="rowId">The account's row id.</param>
        /// <param name="enabled">Whether the account may enter the company.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        Task<ISetGroupAccountEnabledResponse> SetGroupAccountEnabledAsync(Guid rowId, bool enabled,
            CancellationToken cancellationToken = default);
    }
}
