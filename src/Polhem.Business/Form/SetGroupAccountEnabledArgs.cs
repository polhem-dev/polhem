using Polhem.Api.Contracts.Form;

namespace Polhem.Business.Form
{
    /// <summary>
    /// Input arguments for turning a head-company account's access to the caller's company on or off.
    /// </summary>
    public sealed class SetGroupAccountEnabledArgs : BusinessArgs, ISetGroupAccountEnabledRequest
    {
        /// <summary>
        /// Gets or sets the row id of the account (<c>st_user.sys_rowid</c>).
        /// </summary>
        public Guid RowId { get; set; }

        /// <summary>
        /// Gets or sets whether the account may enter the company.
        /// </summary>
        public bool Enabled { get; set; }
    }
}
