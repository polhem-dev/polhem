namespace Polhem.Api.Contracts.Form
{
    /// <summary>
    /// Contract interface for the request of changing which companies an account of the head company may enter.
    /// </summary>
    public interface ISetCompanyAccessRequest
    {
        /// <summary>
        /// Gets the row id of the account (<c>st_user.sys_rowid</c>).
        /// </summary>
        Guid RowId { get; }

        /// <summary>
        /// Gets the ids of the companies to let the account into.
        /// </summary>
        string[] AddedCompanyIds { get; }

        /// <summary>
        /// Gets the ids of the companies to shut the account out of.
        /// </summary>
        string[] RemovedCompanyIds { get; }
    }
}
