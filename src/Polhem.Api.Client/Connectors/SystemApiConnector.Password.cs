using Polhem.Api.Core.Messages.System;
using Polhem.Definition;

namespace Polhem.Api.Client.Connectors
{
    /// <summary>
    /// The part of <see cref="SystemApiConnector"/> with which a company account changes its own password.
    /// </summary>
    public partial class SystemApiConnector
    {
        /// <summary>
        /// Asynchronously changes the password of the signed-in company account.
        /// </summary>
        /// <param name="currentPassword">The account's current password.</param>
        /// <param name="newPassword">The new password.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        /// <remarks>
        /// A wrong current password, or a new one of an unacceptable length, is refused with a message for the user. A
        /// changed password ends the account's other sessions; this one stays signed in.
        /// <para>
        /// The passwords are encrypted with the session key. A client running in the browser (WebAssembly) has none, so
        /// there HTTPS alone protects them, as at sign-in.
        /// </para>
        /// </remarks>
        public virtual async Task<ChangePasswordResponse> ChangePasswordAsync(string currentPassword, string newPassword,
            CancellationToken cancellationToken = default)
        {
            var request = new ChangePasswordRequest { CurrentPassword = currentPassword, NewPassword = newPassword };
            return await ExecuteAsync<ChangePasswordResponse>(SystemActions.ChangePassword, request,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }
}
