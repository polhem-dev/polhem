using System.Data;
using System.Data.Common;
using Polhem.Core;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Repository.System
{
    /// <summary>
    /// The rules every reader and writer of <c>st_user_access</c> shares: when a grant counts, and how the writers that must
    /// keep login ids unique in a company take turns.
    /// </summary>
    /// <remarks>
    /// The accounts of the head company and every grant are in the head company's database, also those to a company whose data
    /// is in another one (ADR-071).
    /// </remarks>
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
            => ctx.Services.GetService(typeof(GroupDeployment)) is GroupDeployment { IsGroup: true } group
               && group.HeadCompanyId.Length > 0
                ? group.HeadCompanyId
                : null;

        /// <summary>
        /// Gets the head company with the database that holds its accounts and the grants, or <c>null</c> when this deployment
        /// honours no grant, which includes a head company that is disabled.
        /// </summary>
        /// <param name="ctx">The repository context.</param>
        internal static CompanyDatabase? HeadOf(IRepositoryContext ctx)
            => HeadCompanyOf(ctx) is { } headCompanyId
               && (ctx.Services.GetService(typeof(ICompanyInfoService)) as ICompanyInfoService)?.Get(headCompanyId) is { } company
               && StringUtilities.IsNotEmpty(company.CompanyDatabaseId)
                ? new CompanyDatabase(headCompanyId, company.CompanyDatabaseId)
                : null;

        /// <summary>
        /// Gets the head company like <see cref="HeadOf"/>, also while it is disabled.
        /// </summary>
        /// <param name="ctx">The repository context.</param>
        /// <remarks>
        /// For the writers that keep login ids unique: the grants of a disabled head company count again once it is enabled, so
        /// an account must not take the login id of one meanwhile.
        /// </remarks>
        internal static CompanyDatabase? HeadForUniqueness(IRepositoryContext ctx)
        {
            if (HeadOf(ctx) is { } enabled) { return enabled; }
            if (HeadCompanyOf(ctx) is not { } headCompanyId) { return null; }
            var dbAccess = ctx.DbAccessFactory.Create(ctx.Router.Resolve(DbScope.Common, SessionCompanyScope.None));
            string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
            var scalar = dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar,
                $"SELECT {Q("company_database_id")} FROM {Q("st_company")} WHERE {Q(SysFields.Id)} = {{0}}", headCompanyId)).Scalar;
            string databaseId = scalar is null or DBNull ? string.Empty : ValueUtilities.CStr(scalar).Trim();
            return databaseId.Length > 0 ? new CompanyDatabase(headCompanyId, databaseId) : null;
        }

        /// <summary>Gets whether two database ids name the same database item.</summary>
        /// <param name="databaseId">The one.</param>
        /// <param name="otherDatabaseId">The other.</param>
        internal static bool IsSameDatabase(string databaseId, string otherDatabaseId)
            => string.Equals(databaseId, otherDatabaseId, StringComparison.OrdinalIgnoreCase);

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
        /// Makes the callers that add an account or a grant in the head company's database run one after the other, until their
        /// transactions end.
        /// </summary>
        /// <param name="dbAccess">The company database access, not bound to a company.</param>
        /// <param name="databaseType">The database type.</param>
        /// <param name="lockRow">The row <see cref="ReadLockRow"/> read.</param>
        /// <param name="transaction">The transaction that holds the lock.</param>
        /// <remarks>
        /// IMPORTANT: it must be the first statement of the transaction. MySQL reads from a snapshot taken at the first
        /// read, so a check that ran before the lock would not see what the previous holder committed. Assigning a column to
        /// itself locks the row on every provider.
        /// <para>
        /// It does not reach a company in another database. When an account created there and a grant pass each other, the
        /// company's own account wins and the granted one does not get in (<see cref="CompanyUserRepository"/>).
        /// </para>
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
        /// <param name="dbAccess">The access to the head company's database, not bound to a company.</param>
        /// <param name="databaseType">The database type.</param>
        /// <param name="headCompanyId">The head company, whose accounts alone a grant counts for.</param>
        /// <param name="companyId">The company.</param>
        /// <param name="userId">The login id; the case of letters does not tell two ids apart.</param>
        /// <param name="exceptUserRowId">An account to leave out.</param>
        /// <param name="transaction">The transaction that holds the lock, or <c>null</c> for a company in another database.</param>
        internal static bool IsGrantedLoginId(DbAccess dbAccess, DatabaseType databaseType, string headCompanyId, string companyId, string userId,
            Guid exceptUserRowId, DbTransaction? transaction)
        {
            string Q(string identifier) => databaseType.QuoteIdentifier(identifier);

            // IMPORTANT: each statement finds its rows through a unique index and reads no account of another company. Joined into
            // one, SQL Server scans the accounts of every company and waits for each locked one while the caller holds the
            // head company's row, so two groups in one database deadlock.
            var userIds = Column(dbAccess, transaction,
                $"SELECT {Q(SysFields.Id)} FROM {Q(UserTable)} WHERE {Q(SysFields.CompanyId)} = {{0}} AND LOWER({Q(SysFields.Id)}) = LOWER({{1}})",
                headCompanyId, userId);
            var rowIds = userIds.SelectMany(storedId => Column(dbAccess, transaction,
                    $"SELECT {Q(SysFields.RowId)} FROM {Q(UserTable)} WHERE {Q(SysFields.CompanyId)} = {{0}} AND {Q(SysFields.Id)} = {{1}}",
                    headCompanyId, storedId))
                .Select(ValueUtilities.CGuid)
                .Where(rowId => rowId != exceptUserRowId)
                .ToList();
            return rowIds.Exists(rowId => Count(dbAccess,
                $"SELECT COUNT(*) FROM {Q(AccessTable)} WHERE {Q(SysFields.CompanyId)} = {{0}} AND {Q(UserRowIdColumn)} = {{1}}",
                transaction, companyId, rowId) > 0);
        }

        /// <summary>
        /// Gets whether a row id is that of an account of the head company.
        /// </summary>
        /// <param name="headAccess">The access to the head company's database, not bound to a company.</param>
        /// <param name="headCompanyId">The head company.</param>
        /// <param name="userRowId">The row id.</param>
        internal static bool IsHeadAccount(DbAccess headAccess, string headCompanyId, Guid userRowId)
        {
            string Q(string identifier) => headAccess.DatabaseType.QuoteIdentifier(identifier);
            return Count(headAccess,
                $"SELECT COUNT(*) FROM {Q(UserTable)} WHERE {Q(SysFields.CompanyId)} = {{0}} AND {Q(SysFields.RowId)} = {{1}}",
                null, headCompanyId, userRowId) > 0;
        }

        /// <summary>
        /// Gets whether a company owns an account with a login id.
        /// </summary>
        /// <param name="dbAccess">The company database access, not bound to a company.</param>
        /// <param name="databaseType">The database type.</param>
        /// <param name="companyId">The company.</param>
        /// <param name="userId">The login id; the case of letters does not tell two ids apart.</param>
        /// <param name="transaction">The transaction that holds the lock, or <c>null</c> for a company in another database.</param>
        internal static bool IsOwnedLoginId(DbAccess dbAccess, DatabaseType databaseType, string companyId, string userId, DbTransaction? transaction)
        {
            string Q(string identifier) => databaseType.QuoteIdentifier(identifier);
            return Count(dbAccess,
                $"SELECT COUNT(*) FROM {Q(UserTable)} WHERE {Q(SysFields.CompanyId)} = {{0}} AND LOWER({Q(SysFields.Id)}) = LOWER({{1}})",
                transaction, companyId, userId) > 0;
        }

        private static List<object> Column(DbAccess dbAccess, DbTransaction? transaction, string sql, params object[] values)
        {
            var command = new DbCommandSpec(DbCommandKind.DataTable, sql, values);
            var table = (transaction is null ? dbAccess.Execute(command) : dbAccess.Execute(command, transaction)).Table!;
            return [.. table.Rows.Cast<DataRow>().Select(row => row[0])];
        }

        private static int Count(DbAccess dbAccess, string sql, DbTransaction? transaction, params object[] values)
            => ValueUtilities.CInt((transaction is null
                ? dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, values))
                : dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, values), transaction)).Scalar ?? 0);
    }
}
