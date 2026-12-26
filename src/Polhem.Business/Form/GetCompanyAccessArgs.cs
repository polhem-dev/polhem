using Polhem.Api.Contracts.Form;

namespace Polhem.Business.Form
{
    /// <summary>
    /// Input arguments for listing the companies an account of the head company may enter.
    /// </summary>
    public sealed class GetCompanyAccessArgs : BusinessArgs, IGetCompanyAccessRequest
    {
        /// <summary>
        /// Gets or sets the row id of the account (<c>st_user.sys_rowid</c>).
        /// </summary>
        public Guid RowId { get; set; }
    }
}
