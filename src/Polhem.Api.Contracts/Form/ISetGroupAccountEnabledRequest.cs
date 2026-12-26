namespace Polhem.Api.Contracts.Form
{
    /// <summary>
    /// Contract interface for the request of turning a head-company account's access to the caller's company on or off.
    /// </summary>
    public interface ISetGroupAccountEnabledRequest
    {
        /// <summary>
        /// Gets the row id of the account (<c>st_user.sys_rowid</c>).
        /// </summary>
        Guid RowId { get; }

        /// <summary>
        /// Gets whether the account may enter the company.
        /// </summary>
        bool Enabled { get; }
    }
}
