using Polhem.Api.Contracts.Form;

namespace Polhem.Business.Form
{
    /// <summary>
    /// Input arguments for setting a new password on an account of the caller's company.
    /// </summary>
    public sealed class ResetUserPasswordArgs : BusinessArgs, IResetUserPasswordRequest
    {
        /// <summary>
        /// Gets or sets the row id of the account (<c>st_user.sys_rowid</c>).
        /// </summary>
        public Guid RowId { get; set; }

        /// <summary>
        /// Gets or sets the new password.
        /// </summary>
        public string NewPassword { get; set; } = string.Empty;
    }
}
