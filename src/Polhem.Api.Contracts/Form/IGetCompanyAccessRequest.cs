namespace Polhem.Api.Contracts.Form
{
    /// <summary>
    /// Contract interface for the request of listing the companies an account of the head company may enter.
    /// </summary>
    public interface IGetCompanyAccessRequest
    {
        /// <summary>
        /// Gets the row id of the account (<c>st_user.sys_rowid</c>).
        /// </summary>
        Guid RowId { get; }
    }
}
