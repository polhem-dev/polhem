using System.Data.Common;
using Polhem.Core;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;

namespace Polhem.Repository.System
{
    /// <summary>
    /// The rules every reader and writer of <c>st_user_access</c> shares: when a grant counts, and how the writers that must
    /// keep login ids unique in a company take turns.
    /// </summary>
    internal static class GroupAccountGrants
    {
        internal const string UserTable = "st_user";
        internal const string AccessTable = "st_user_access";
        internal const string UserRowIdColumn = "user_rowid";
        internal const string EnabledColumn = "enabled";

        /// <summary>
        /// Gets the head company whose accounts may be granted to other companies, or <c>null</c> when this deployment
        /// honours no grant.
        /// </summary>
        /// <param name="ctx">The repository context.</param>
        /// <remarks>
        /// WARNING: a missing <see cref="GroupDeployment"/> counts as no group. Honouring grants without it would let a row
        /// left in the table open a company of a deployment that is not a group.
        /// </remarks>
        internal static string? HeadCompanyOf(IRepositoryContext ctx)
            => ctx.Services.GetService(typeof(GroupDeployment)) is GroupDeployment { IsGroup: true, DatabaseMode: GroupDatabaseMode.Single } group
               && group.HeadCompanyId.Length > 0
                ? group.HeadCompanyId
                : null;

        /// <summary>
        /// Reads which row <see cref="Lock"/> locks. Run it before the transaction starts.
        /// </summary>
        /// <param name="dbAccess">The company database access, not bound to a company.</param>
        /// <param name="databaseType">The database type.</param>
        /// <param name="headCompanyId">The head company.</param>
        /// <returns>The row number, or <c>null</c> while the head company has no account.</returns>
        /// <remarks>
        /// It is the head company's oldest account, which nothing deletes: the account form refuses to. While there is none
        /// there is nothing to grant either.
        /// </remarks>
        internal static long? ReadLockRow(DbAccess dbAccess, DatabaseType databaseType, string headCompanyId)
        {
            string Q(string identifier) => databaseType.QuoteIdentifier(identifier);
            var scalar = dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar,
                $"SELECT MIN({Q(SysFields.No)}) FROM {Q(UserTable)} WHERE {Q(SysFields.CompanyId)} = {{0}}", headCompanyId)).Scalar;
            return scalar is null or DBNull ? null : Convert.ToInt64(scalar, global::System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Makes the callers that add an account or a grant run one after the other, until their transactions end.
        /// </summary>
        /// <param name="dbAccess">The company database access, not bound to a company.</param>
        /// <param name="databaseType">The database type.</param>
        /// <param name="lockRow">The row <see cref="ReadLockRow"/> read.</param>
        /// <param name="transaction">The transaction that holds the lock.</param>
        /// <remarks>
        /// IMPORTANT: it must be the first statement of the transaction. MySQL reads from a snapshot taken at the first
        /// read, so a check that ran before the lock would not see what the previous holder committed. Assigning a column to
        /// itself locks the row on every provider.
        /// </remarks>
        internal static void Lock(DbAccess dbAccess, DatabaseType databaseType, long? lockRow, DbTransaction transaction)
        {
            if (lockRow is null) { return; }
            string Q(string identifier) => databaseType.QuoteIdentifier(identifier);
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                $"UPDATE {Q(UserTable)} SET {Q(EnabledColumn)} = {Q(EnabledColumn)} WHERE {Q(SysFields.No)} = {{0}}", lockRow.Value), transaction);
        }

        /// <summary>
        /// Gets whether an account granted to a company signs in there with a login id, a disabled grant included.
        /// </summary>
        /// <param name="dbAccess">The company database access, not bound to a company.</param>
        /// <param name="databaseType">The database type.</param>
        /// <param name="companyId">The company.</param>
        /// <param name="userId">The login id; the case of letters does not tell two ids apart.</param>
        /// <param name="exceptUserRowId">An account to leave out.</param>
        /// <param name="transaction">The transaction that holds the lock.</param>
        internal static bool IsGrantedLoginId(DbAccess dbAccess, DatabaseType databaseType, string companyId, string userId,
            Guid exceptUserRowId, DbTransaction transaction)
        {
            string Q(string identifier) => databaseType.QuoteIdentifier(identifier);
            string sql =
                $"SELECT COUNT(*) FROM {Q(AccessTable)} a INNER JOIN {Q(UserTable)} u ON u.{Q(SysFields.RowId)} = a.{Q(UserRowIdColumn)} " +
                $"WHERE a.{Q(SysFields.CompanyId)} = {{0}} AND LOWER(u.{Q(SysFields.Id)}) = LOWER({{1}}) AND u.{Q(SysFields.RowId)} <> {{2}}";
            return Count(dbAccess, sql, transaction, companyId, userId, exceptUserRowId) > 0;
        }

        /// <summary>
        /// Gets whether a company owns an account with a login id.
        /// </summary>
        /// <param name="dbAccess">The company database access, not bound to a company.</param>
        /// <param name="databaseType">The database type.</param>
        /// <param name="companyId">The company.</param>
        /// <param name="userId">The login id; the case of letters does not tell two ids apart.</param>
        /// <param name="transaction">The transaction that holds the lock.</param>
        internal static bool IsOwnedLoginId(DbAccess dbAccess, DatabaseType databaseType, string companyId, string userId, DbTransaction transaction)
        {
            string Q(string identifier) => databaseType.QuoteIdentifier(identifier);
            return Count(dbAccess,
                $"SELECT COUNT(*) FROM {Q(UserTable)} WHERE {Q(SysFields.CompanyId)} = {{0}} AND LOWER({Q(SysFields.Id)}) = LOWER({{1}})",
                transaction, companyId, userId) > 0;
        }

        private static int Count(DbAccess dbAccess, string sql, DbTransaction transaction, params object[] values)
            => ValueUtilities.CInt(dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, values), transaction).Scalar ?? 0);
    }
}
