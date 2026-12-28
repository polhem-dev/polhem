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

        internal const string CompanyTable = "st_company";
        internal const string TenantTable = "st_tenant";
        internal const string TenantIdColumn = "tenant_id";
        internal const string HeadCompanyIdColumn = "head_company_id";
        internal const string DatabaseIdColumn = "company_database_id";

        // Oracle takes at most 1,000 values in one list, and SQL Server 2,100 parameters in one statement.
        private const int MaxKeysPerStatement = 500;

        /// <summary>
        /// Gets the head company whose accounts may enter a company, with the database that holds those accounts and the
        /// grants, or <c>null</c> when no grant to the company counts: its tenant has no head company, or that one is disabled.
        /// </summary>
        /// <param name="ctx">The repository context.</param>
        /// <param name="companyId">The company; for the head company itself the answer is that company.</param>
        /// <remarks>
        /// WARNING: this is what keeps the tenants apart. It is read from the database every time and not from the company cache,
        /// so a sign-in on one server sees at once that another one moved the company to a different tenant. A company without
        /// a tenant, or with one that does not exist, has no head company, and a head company that is not in the tenant itself
        /// counts as none.
        /// </remarks>
        internal static CompanyDatabase? HeadOf(IRepositoryContext ctx, string companyId)
            => ReadHead(ctx, companyId) is { Enabled: true } head ? head.Company : null;

        /// <summary>
        /// Gets the head company like <see cref="HeadOf"/>, also while it is disabled.
        /// </summary>
        /// <param name="ctx">The repository context.</param>
        /// <param name="companyId">The company.</param>
        /// <remarks>
        /// For the writers that keep login ids unique: the grants of a disabled head company count again once it is enabled, so
        /// an account must not take the login id of one meanwhile.
        /// </remarks>
        internal static CompanyDatabase? HeadForUniqueness(IRepositoryContext ctx, string companyId) => ReadHead(ctx, companyId)?.Company;

        /// <summary>
        /// Gets the head company of a tenant, enabled or not, for a company that is not stored yet.
        /// </summary>
        /// <param name="ctx">The repository context.</param>
        /// <param name="tenantId">The tenant; blank for a company that will have none.</param>
        internal static CompanyDatabase? HeadOfTenant(IRepositoryContext ctx, string tenantId)
        {
            if (string.IsNullOrWhiteSpace(tenantId)) { return null; }
            return ReadHeadOfTenant(CommonAccess(ctx), tenantId)?.Company;
        }

        /// <summary>
        /// Gets the database of a company's head company as the company cache has it, or an empty string when the company is in
        /// no group.
        /// </summary>
        /// <param name="ctx">The repository context.</param>
        /// <param name="companyId">The company.</param>
        /// <remarks>
        /// WARNING: for showing names only. The cache of another server can be out of date, so nothing that lets anyone in may
        /// go by it.
        /// </remarks>
        internal static string CachedHeadDatabaseOf(IRepositoryContext ctx, string companyId)
            => (ctx.Services.GetService(typeof(ICompanyInfoService)) as ICompanyInfoService)?.Get(companyId)?.HeadCompanyDatabaseId ?? string.Empty;

        private static (CompanyDatabase Company, bool Enabled)? ReadHead(IRepositoryContext ctx, string companyId)
        {
            var dbAccess = CommonAccess(ctx);
            return ReadHeadOfTenant(dbAccess, ReadTenantId(dbAccess, companyId));
        }

        private static string ReadTenantId(DbAccess dbAccess, string companyId)
        {
            string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
            return Column(dbAccess, null, $"SELECT {Q(TenantIdColumn)} FROM {Q(CompanyTable)} WHERE {Q(SysFields.Id)} = {{0}}", CompanyInfo.NormalizeId(companyId))
                .Select(value => ValueUtilities.CStr(value).Trim()).FirstOrDefault(string.Empty);
        }

        /// <summary>
        /// Reads the head company of a tenant and whether it is enabled; <c>null</c> when it has none, or one outside the tenant or
        /// without a database.
        /// </summary>
        /// <param name="dbAccess">The access to the common database.</param>
        /// <param name="tenantId">The tenant; blank gives <c>null</c>, so a row with a blank id does not join the companies without a tenant.</param>
        /// <remarks>
        /// IMPORTANT: one row per statement and no join. A join can hold the company's row on SQL Server while it waits for the
        /// tenant's, and a company that changes its tenant locks the two the other way round.
        /// </remarks>
        internal static (CompanyDatabase Company, bool Enabled)? ReadHeadOfTenant(DbAccess dbAccess, string tenantId)
        {
            if (string.IsNullOrWhiteSpace(tenantId)) { return null; }
            string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
            string headCompanyId = Column(dbAccess, null, $"SELECT {Q(HeadCompanyIdColumn)} FROM {Q(TenantTable)} WHERE {Q(SysFields.Id)} = {{0}}", tenantId)
                .Select(value => ValueUtilities.CStr(value).Trim()).FirstOrDefault(string.Empty);
            if (headCompanyId.Length == 0) { return null; }

            var rows = dbAccess.Execute(new DbCommandSpec(DbCommandKind.DataTable,
                $"SELECT {Q(SysFields.Id)}, {Q(DatabaseIdColumn)}, {Q(EnabledColumn)}, {Q(TenantIdColumn)} FROM {Q(CompanyTable)} WHERE {Q(SysFields.Id)} = {{0}}",
                headCompanyId)).Table!.Rows;
            if (rows.Count == 0 || !string.Equals(ValueUtilities.CStr(rows[0][3]).Trim(), tenantId, StringComparison.OrdinalIgnoreCase)) { return null; }
            string databaseId = ValueUtilities.CStr(rows[0][1]).Trim();
            return databaseId.Length == 0 ? null : (new CompanyDatabase(ValueUtilities.CStr(rows[0][0]).Trim(), databaseId), ValueUtilities.CBool(rows[0][2]));
        }

        /// <summary>
        /// Waits until no call that counted the grants of a head company before is still changing its tenant.
        /// </summary>
        /// <param name="ctx">The repository context.</param>
        /// <param name="headCompanyId">The head company.</param>
        /// <remarks>
        /// IMPORTANT: call it after a grant is stored, outside every transaction, and read the head company again afterwards. A change of
        /// a tenant counts the grants while it holds the tenant's row, so it either saw the grant or has ended when this returns.
        /// </remarks>
        internal static void WaitForTenantChange(IRepositoryContext ctx, string headCompanyId)
        {
            string databaseId = ctx.Router.Resolve(DbScope.Common, SessionCompanyScope.None);
            var common = CommonAccess(ctx);
            string tenantId = ReadTenantId(common, headCompanyId);
            if (tenantId.Length == 0) { return; }
            using var connection = ctx.ConnectionManager.CreateConnection(databaseId);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            LockTenant(new DbAccess(connection, common.DatabaseType), tenantId, transaction);
            transaction.Commit();
        }

        /// <summary>
        /// Locks the row of a tenant until the transaction ends.
        /// </summary>
        /// <param name="dbAccess">The access to the common database.</param>
        /// <param name="tenantId">The tenant.</param>
        /// <param name="transaction">The transaction that holds the lock.</param>
        internal static void LockTenant(DbAccess dbAccess, string tenantId, DbTransaction transaction)
        {
            string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
            // Assigning a column to itself locks the row on every provider (`Lock`).
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                $"UPDATE {Q(TenantTable)} SET {Q(SysFields.Name)} = {Q(SysFields.Name)} WHERE {Q(SysFields.Id)} = {{0}}", tenantId), transaction);
        }

        private static DbAccess CommonAccess(IRepositoryContext ctx)
            => ctx.DbAccessFactory.Create(ctx.Router.Resolve(DbScope.Common, SessionCompanyScope.None));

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

        /// <summary>
        /// Reads the rows of a table that have a value in an indexed column.
        /// </summary>
        /// <param name="dbAccess">The database access.</param>
        /// <param name="transaction">The transaction to read in, or <c>null</c>.</param>
        /// <param name="table">The table.</param>
        /// <param name="indexedColumn">The first column of an index.</param>
        /// <param name="value">The value of that column.</param>
        /// <param name="columns">The columns to read.</param>
        /// <remarks>
        /// IMPORTANT: do not merge the two statements or join the table to another. SQL Server then reads the index and goes from each
        /// entry to its row, holding the entry while it waits for the row, and a delete locks the two in the opposite order, which
        /// is a deadlock. The first statement needs nothing but the index and the second nothing but the primary key.
        /// </remarks>
        internal static List<DataRow> ReadRows(DbAccess dbAccess, DbTransaction? transaction, string table, string indexedColumn, object value,
            params string[] columns)
        {
            string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
            var numbers = Column(dbAccess, transaction, $"SELECT {Q(SysFields.No)} FROM {Q(table)} WHERE {Q(indexedColumn)} = {{0}}", value);
            return ReadByKeys(dbAccess, transaction, table, SysFields.No, [.. numbers], columns);
        }

        /// <summary>
        /// Reads the rows of a table that a key column names.
        /// </summary>
        /// <param name="dbAccess">The database access.</param>
        /// <param name="transaction">The transaction to read in, or <c>null</c>.</param>
        /// <param name="table">The table.</param>
        /// <param name="keyColumn">The key column.</param>
        /// <param name="keys">The keys, in any number.</param>
        /// <param name="columns">The columns to read.</param>
        internal static List<DataRow> ReadByKeys(DbAccess dbAccess, DbTransaction? transaction, string table, string keyColumn, object[] keys,
            params string[] columns)
        {
            string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
            string select = $"SELECT {string.Join(", ", columns.Select(Q))} FROM {Q(table)} WHERE {Q(keyColumn)} IN ";
            return [.. keys.Chunk(MaxKeysPerStatement).SelectMany(chunk => Rows(dbAccess, transaction,
                $"{select}({string.Join(", ", chunk.Select((_, index) => $"{{{index}}}"))})", chunk))];
        }

        private static List<object> Column(DbAccess dbAccess, DbTransaction? transaction, string sql, params object[] values)
            => [.. Rows(dbAccess, transaction, sql, values).Select(row => row[0])];

        private static IEnumerable<DataRow> Rows(DbAccess dbAccess, DbTransaction? transaction, string sql, object[] values)
        {
            var command = new DbCommandSpec(DbCommandKind.DataTable, sql, values);
            return (transaction is null ? dbAccess.Execute(command) : dbAccess.Execute(command, transaction)).Table!.Rows.Cast<DataRow>();
        }

        private static int Count(DbAccess dbAccess, string sql, DbTransaction? transaction, params object[] values)
            => ValueUtilities.CInt((transaction is null
                ? dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, values))
                : dbAccess.Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, values), transaction)).Scalar ?? 0);
    }
}
