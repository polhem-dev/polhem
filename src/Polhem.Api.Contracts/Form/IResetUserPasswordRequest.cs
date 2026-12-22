namespace Polhem.Api.Contracts.Form
{
    /// <summary>
    /// Contract interface for the request of setting a new password on an account of the caller's company.
    /// </summary>
    public interface IResetUserPasswordRequest
    {
        /// <summary>
        /// Gets the row id of the account (<c>st_user.sys_rowid</c>).
        /// </summary>
        Guid RowId { get; }

        /// <summary>
        /// Gets the new password.
        /// </summary>
        string NewPassword { get; }
    }
}
