namespace Polhem.Repository.Abstractions.System
{
    /// <summary>
    /// Gives the rows of a detail table that carry no master row id the row id of their master, for an upgrade that
    /// adds <c>sys_master_rowid</c> to a table that already holds data and names its master by business id.
    /// </summary>
    /// <remarks>
    /// A framework repository: obtained through
    /// <see cref="Polhem.Repository.Abstractions.Factories.IRepositoryFactory.Create{T}(Guid)"/>. It names the
    /// database on every call, because an upgrade walks every company database of the deployment.
    /// </remarks>
    public interface IDetailRowLinkRepository
    {
        /// <summary>
        /// Sets <c>sys_master_rowid</c> on every row of <paramref name="detailTable"/> whose link names no row of
        /// <paramref name="masterTable"/>, to the row id of
        /// the row of <paramref name="masterTable"/> in the same company whose <c>sys_id</c> equals the detail row's
        /// <paramref name="masterIdField"/>. A row with no such master is left as it is.
        /// </summary>
        /// <param name="databaseId">The database item that holds both tables.</param>
        /// <param name="detailTable">The detail table, which has <c>sys_master_rowid</c> and <c>sys_company_id</c>.</param>
        /// <param name="masterTable">The master table, which has <c>sys_rowid</c>, <c>sys_id</c> and <c>sys_company_id</c>.</param>
        /// <param name="masterIdField">The detail table's column that holds the master's <c>sys_id</c>.</param>
        /// <returns>The number of rows linked.</returns>
        int LinkUnlinkedRows(string databaseId, string detailTable, string masterTable, string masterIdField);
    }
}
