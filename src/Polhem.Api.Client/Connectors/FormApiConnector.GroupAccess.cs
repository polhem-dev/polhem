using Polhem.Api.Contracts.Form;
using Polhem.Api.Core.Messages.Form;
using Polhem.Definition;

namespace Polhem.Api.Client.Connectors
{
    /// <summary>
    /// The part of <see cref="FormApiConnector"/> that lets head-company accounts into the other companies of a group, for
    /// the <see cref="SysProgIds.User"/> form.
    /// </summary>
    public partial class FormApiConnector
    {
        /// <summary>
        /// Asynchronously lists the companies of the group and whether an account of the head company may enter them.
        /// </summary>
        /// <param name="rowId">The account's row id.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>
        /// Only the connector of the <see cref="SysProgIds.User"/> form can call it, signed in to the head company with the
        /// <c>Update</c> permission on that form.
        /// </remarks>
        public virtual async Task<GetCompanyAccessResponse> GetCompanyAccessAsync(Guid rowId, CancellationToken cancellationToken = default)
        {
            var request = new GetCompanyAccessRequest { RowId = rowId };
            return await ExecuteAsync<GetCompanyAccessResponse>(UserActions.GetCompanyAccess, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously lets an account of the head company into companies and shuts it out of others.
        /// </summary>
        /// <param name="rowId">The account's row id.</param>
        /// <param name="addedCompanyIds">The companies to let the account into.</param>
        /// <param name="removedCompanyIds">The companies to shut the account out of.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>
        /// Only the connector of the <see cref="SysProgIds.User"/> form can call it, signed in to the head company with the
        /// <c>Update</c> permission on that form. Shutting the account out of a company removes its roles there and ends its
        /// sessions there.
        /// </remarks>
        public virtual async Task<SetCompanyAccessResponse> SetCompanyAccessAsync(Guid rowId, IEnumerable<string> addedCompanyIds,
            IEnumerable<string> removedCompanyIds, CancellationToken cancellationToken = default)
        {
            var request = new SetCompanyAccessRequest
            {
                RowId = rowId,
                AddedCompanyIds = [.. addedCompanyIds],
                RemovedCompanyIds = [.. removedCompanyIds],
            };
            return await ExecuteAsync<SetCompanyAccessResponse>(UserActions.SetCompanyAccess, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously lists the head company's accounts that were granted access to the signed-in company.
        /// </summary>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>
        /// Only the connector of the <see cref="SysProgIds.User"/> form can call it, and the caller needs the <c>Read</c>
        /// permission on that form.
        /// </remarks>
        public virtual async Task<GetGroupAccountsResponse> GetGroupAccountsAsync(CancellationToken cancellationToken = default)
            => await ExecuteAsync<GetGroupAccountsResponse>(UserActions.GetGroupAccounts, new GetGroupAccountsRequest(),
                cancellationToken: cancellationToken).ConfigureAwait(false);

        /// <summary>
        /// Asynchronously turns the access of a head-company account to the signed-in company on or off.
        /// </summary>
        /// <param name="rowId">The account's row id.</param>
        /// <param name="enabled">Whether the account may enter the company.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>
        /// Only the connector of the <see cref="SysProgIds.User"/> form can call it, and the caller needs the <c>Update</c>
        /// permission on that form. Turning the access off ends the account's sessions in the company.
        /// </remarks>
        public virtual async Task<SetGroupAccountEnabledResponse> SetGroupAccountEnabledAsync(Guid rowId, bool enabled,
            CancellationToken cancellationToken = default)
        {
            var request = new SetGroupAccountEnabledRequest { RowId = rowId, Enabled = enabled };
            return await ExecuteAsync<SetGroupAccountEnabledResponse>(UserActions.SetGroupAccountEnabled, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc/>
        async Task<IGetCompanyAccessResponse> IGroupAccessConnector.GetCompanyAccessAsync(Guid rowId, CancellationToken cancellationToken)
            => await GetCompanyAccessAsync(rowId, cancellationToken).ConfigureAwait(false);

        /// <inheritdoc/>
        async Task<ISetCompanyAccessResponse> IGroupAccessConnector.SetCompanyAccessAsync(Guid rowId, IEnumerable<string> addedCompanyIds,
            IEnumerable<string> removedCompanyIds, CancellationToken cancellationToken)
            => await SetCompanyAccessAsync(rowId, addedCompanyIds, removedCompanyIds, cancellationToken).ConfigureAwait(false);

        /// <inheritdoc/>
        async Task<IGetGroupAccountsResponse> IGroupAccessConnector.GetGroupAccountsAsync(CancellationToken cancellationToken)
            => await GetGroupAccountsAsync(cancellationToken).ConfigureAwait(false);

        /// <inheritdoc/>
        async Task<ISetGroupAccountEnabledResponse> IGroupAccessConnector.SetGroupAccountEnabledAsync(Guid rowId, bool enabled,
            CancellationToken cancellationToken)
            => await SetGroupAccountEnabledAsync(rowId, enabled, cancellationToken).ConfigureAwait(false);
    }
}
