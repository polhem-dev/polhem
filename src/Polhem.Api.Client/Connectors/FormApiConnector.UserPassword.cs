using Polhem.Api.Contracts.Form;
using Polhem.Api.Core.Messages.Form;
using Polhem.Definition;

namespace Polhem.Api.Client.Connectors
{
    /// <summary>
    /// The account password part of <see cref="FormApiConnector"/>, for the <see cref="SysProgIds.User"/> form.
    /// </summary>
    public partial class FormApiConnector
    {
        /// <summary>
        /// Asynchronously sets a new password on an account of the signed-in company and ends its sessions.
        /// </summary>
        /// <param name="rowId">The account's row id.</param>
        /// <param name="newPassword">The new password.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>
        /// Only the connector of the <see cref="SysProgIds.User"/> form can call it, and the caller needs the
        /// <c>Update</c> permission on that form.
        /// </remarks>
        public virtual async Task<ResetUserPasswordResponse> ResetUserPasswordAsync(Guid rowId, string newPassword,
            CancellationToken cancellationToken = default)
        {
            var request = new ResetUserPasswordRequest { RowId = rowId, NewPassword = newPassword };
            return await ExecuteAsync<ResetUserPasswordResponse>(UserActions.ResetUserPassword, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc/>
        async Task<IResetUserPasswordResponse> IUserPasswordConnector.ResetUserPasswordAsync(Guid rowId, string newPassword,
            CancellationToken cancellationToken)
            => await ResetUserPasswordAsync(rowId, newPassword, cancellationToken).ConfigureAwait(false);
    }
}
