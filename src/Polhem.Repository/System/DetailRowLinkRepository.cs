using Polhem.Db;
using Polhem.Definition;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Repository.System
{
    /// <summary>
    /// Default <see cref="IDetailRowLinkRepository"/>.
    /// </summary>
    internal sealed class DetailRowLinkRepository : RepositoryBase, IDetailRowLinkRepository
    {
        public DetailRowLinkRepository(IRepositoryContext ctx, Guid accessToken, string progId)
            : base(ctx, accessToken, progId, scope: null)
        {
        }

        /// <inheritdoc/>
        public int LinkUnlinkedRows(string databaseId, string detailTable, string masterTable, string masterIdField)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(detailTable);
            ArgumentException.ThrowIfNullOrWhiteSpace(masterTable);
            ArgumentException.ThrowIfNullOrWhiteSpace(masterIdField);

            var databaseType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string Q(string identifier) => databaseType.QuoteIdentifier(identifier);
            string detail = Q(detailTable);
            string link = Q(SysFields.MasterRowId);
            string match =
                $"FROM {Q(masterTable)} m WHERE m.{Q(SysFields.CompanyId)} = {detail}.{Q(SysFields.CompanyId)} " +
                $"AND m.{Q(SysFields.Id)} = {detail}.{Q(masterIdField)}";
            // A row counts as unlinked when no master row carries its link, which covers the empty GUID a column added by
            // an upgrade holds, in whatever form each provider stores it, without spelling that value.
            string sql =
                $"UPDATE {detail} SET {link} = (SELECT m.{Q(SysFields.RowId)} {match}) " +
                $"WHERE NOT EXISTS (SELECT 1 FROM {Q(masterTable)} l WHERE l.{Q(SysFields.RowId)} = {detail}.{link}) " +
                $"AND EXISTS (SELECT 1 {match})";
            // NOTE: unbound on purpose. The statement matches each row to the master of its own company.
            return CreateDbAccess(databaseId).ExecuteNonQuery(sql);
        }
    }
}
