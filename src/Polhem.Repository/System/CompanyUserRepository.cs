using System.Data;
using Polhem.Core;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Repository.System
{
    /// <summary>
    /// Reads a company database's <c>st_user</c>, confined to one company and the group accounts granted to it
    /// through <c>st_user_access</c>.
    /// </summary>
    internal sealed class CompanyUserRepository : RepositoryBase, ICompanyUserRepository
    {
        private const string UserTable = "st_user";
        private const string AccessTable = "st_user_access";
        private const string EnabledColumn = "enabled";
        private const string UserRowIdColumn = "user_rowid";

        /// <summary>
        /// Initializes a new <see cref="CompanyUserRepository"/>.
        /// </summary>
        /// <param name="ctx">The shared repository context.</param>
        /// <param name="accessToken">The current request's access token.</param>
        /// <param name="progId">Unused on the framework axis; accepted for signature uniformity.</param>
        /// <remarks>
        /// Declares no scope, like <see cref="EmployeeRepository"/>: the caller names the company database and the
        /// company, so a read never follows the session to a different company.
        /// </remarks>
        public CompanyUserRepository(IRepositoryContext ctx, Guid accessToken, string progId)
            : base(ctx, accessToken, progId, null)
        {
        }

        /// <inheritdoc/>
        public IReadOnlyList<CompanyUserRow> ListAccessible(string databaseId, string companyId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);

            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);
            string company = CommandTextVariable.CompanyId;

            // WARNING: both branches name the current company. The grant branch must never match a grant to
            // another company, or one customer of a shared database would list another's accounts.
            string sql =
                $"SELECT {Columns(Q, "u")} FROM {Q(UserTable)} u " +
                $"WHERE u.{Q(SysFields.CompanyId)} = {company} " +
                $"OR EXISTS (SELECT 1 FROM {Q(AccessTable)} a " +
                $"WHERE a.{Q(UserRowIdColumn)} = u.{Q(SysFields.RowId)} " +
                $"AND a.{Q(SysFields.CompanyId)} = {company} AND a.{Q(EnabledColumn)} = {{0}}) " +
                $"ORDER BY u.{Q(SysFields.Id)}, u.{Q(SysFields.CompanyId)}";
            return Read(databaseId, companyId, new DbCommandSpec(DbCommandKind.DataTable, sql, true));
        }

        /// <inheritdoc/>
        public IReadOnlyList<CompanyUserRow> ListOwned(string databaseId, string companyId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);

            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string Q(string identifier) => dbType.QuoteIdentifier(identifier);

            string sql =
                $"SELECT {Columns(Q, "u")} FROM {Q(UserTable)} u " +
                $"WHERE u.{Q(SysFields.CompanyId)} = {CommandTextVariable.CompanyId} " +
                $"ORDER BY u.{Q(SysFields.Id)}";
            return Read(databaseId, companyId, new DbCommandSpec(DbCommandKind.DataTable, sql));
        }

        private static string Columns(Func<string, string> quote, string alias)
            => string.Join(", ",
                new[] { SysFields.RowId, SysFields.CompanyId, SysFields.Id, SysFields.Name, EnabledColumn }
                    .Select(column => $"{alias}.{quote(column)}"));

        private List<CompanyUserRow> Read(string databaseId, string companyId, DbCommandSpec command)
        {
            var table = CreateDbAccess(databaseId, companyId).Execute(command).Table!;
            var rows = new List<CompanyUserRow>(table.Rows.Count);
            foreach (DataRow row in table.Rows)
            {
                rows.Add(new CompanyUserRow(
                    ValueUtilities.CGuid(row[0]),
                    ValueUtilities.CStr(row[1]).Trim(),
                    ValueUtilities.CStr(row[2]).Trim(),
                    ValueUtilities.CStr(row[3]).Trim(),
                    ValueUtilities.CBool(row[4])));
            }
            return rows;
        }
    }
}
