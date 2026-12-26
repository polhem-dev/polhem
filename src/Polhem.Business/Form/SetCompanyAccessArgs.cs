using Polhem.Api.Contracts.Form;

namespace Polhem.Business.Form
{
    /// <summary>
    /// Input arguments for changing which companies an account of the head company may enter.
    /// </summary>
    public sealed class SetCompanyAccessArgs : BusinessArgs, ISetCompanyAccessRequest
    {
        /// <summary>
        /// Gets or sets the row id of the account (<c>st_user.sys_rowid</c>).
        /// </summary>
        public Guid RowId { get; set; }

        /// <summary>
        /// Gets or sets the ids of the companies to let the account into.
        /// </summary>
        public string[] AddedCompanyIds { get; set; } = [];

        /// <summary>
        /// Gets or sets the ids of the companies to shut the account out of.
        /// </summary>
        public string[] RemovedCompanyIds { get; set; } = [];
    }
}
