using Polhem.Api.Contracts.Form;

namespace Polhem.Api.Core.Messages.Form
{
    /// <summary>
    /// API request for listing the companies an account of the head company may enter.
    /// </summary>
    public sealed class GetCompanyAccessRequest : ApiRequest, IGetCompanyAccessRequest
    {
        /// <summary>
        /// Gets or sets the row id of the account (<c>st_user.sys_rowid</c>).
        /// </summary>
        public Guid RowId { get; set; }
    }
}
