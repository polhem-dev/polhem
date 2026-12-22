using Polhem.Api.Contracts.Form;

namespace Polhem.Api.Core.Messages.Form
{
    /// <summary>
    /// API request for setting a new password on an account of the caller's company.
    /// </summary>
    public sealed class ResetUserPasswordRequest : ApiRequest, IResetUserPasswordRequest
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
