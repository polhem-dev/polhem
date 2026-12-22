namespace Polhem.Api.Contracts.Form
{
    /// <summary>
    /// Contract for setting a new password on an account of the signed-in company, from its maintenance form
    /// (<c>User</c>).
    /// </summary>
    /// <remarks>
    /// It is separate from <see cref="IFormApiConnector"/> so that adding it breaks no existing implementation: a
    /// front end checks whether its connector also implements this interface. The API client's form connector does.
    /// </remarks>
    public interface IUserPasswordConnector
    {
        /// <summary>
        /// Sets a new password on an account and ends its sessions.
        /// </summary>
        /// <param name="rowId">The account's row id.</param>
        /// <param name="newPassword">The new password.</param>
        /// <param name="cancellationToken">A token that cancels the call.</param>
        Task<IResetUserPasswordResponse> ResetUserPasswordAsync(Guid rowId, string newPassword,
            CancellationToken cancellationToken = default);
    }
}
