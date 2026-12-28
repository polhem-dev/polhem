using System.Data;
using System.Data.Common;
using System.Net.Sockets;
using Polhem.Core;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Repository.System
{
    /// <summary>
    /// Default <see cref="ITenantRepository"/> over <c>st_tenant</c> and <c>st_company</c> of the common database. The part that
    /// upgrades a database is in <c>TenantRepository.Assignment.cs</c>.
    /// </summary>
    internal sealed partial class TenantRepository : RepositoryBase, ITenantRepository
    {
        private const string TenantTable = GroupAccountGrants.TenantTable;
        private const string CompanyTable = GroupAccountGrants.CompanyTable;
        private const string TenantIdColumn = GroupAccountGrants.TenantIdColumn;
        private const string HeadCompanyIdColumn = GroupAccountGrants.HeadCompanyIdColumn;
        private const int MaxAttempts = 3;

        // The tenant of a deployment that serves one organization. No screen shows it, so only its uniqueness matters.
        private const string OnlyTenantId = "default";
        private const string OnlyTenantName = "Default";

        /// <summary>
        /// Initializes a new <see cref="TenantRepository"/>.
        /// </summary>
        /// <param name="ctx">The shared repository context.</param>
        /// <param name="accessToken">The current request's access token.</param>
        /// <param name="progId">Unused on the framework axis; accepted for signature uniformity.</param>
        public TenantRepository(IRepositoryContext ctx, Guid accessToken, string progId)
            : base(ctx, accessToken, progId, DbScope.Common)
        {
        }

        /// <inheritdoc/>
        public IReadOnlyList<TenantSummary> GetTenants()
        {
            var tenants = ReadTenants(DatabaseId);
            var counts = new CompanyRepository(Context, AccessToken, ProgId).GetCompanySummaries()
                .CountBy(company => company.TenantId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(StringComparer.OrdinalIgnoreCase);
            foreach (var tenant in tenants) { tenant.CompanyCount = counts.GetValueOrDefault(tenant.TenantId); }
            return [.. tenants.OrderBy(tenant => tenant.TenantId, StringComparer.OrdinalIgnoreCase)];
        }

        /// <inheritdoc/>
        public bool AddTenant(string tenantId, string tenantName)
        {
            RequireId(tenantId, nameof(tenantId));
            ArgumentException.ThrowIfNullOrWhiteSpace(tenantName);
            var dbAccess = CreateDbAccess();
            if (Exists(dbAccess, tenantId)) { return false; }
            try
            {
                dbAccess.Execute(BuildInsert(dbAccess.DatabaseType, tenantId, tenantName));
                return true;
            }
            catch (DbException) when (Exists(CreateDbAccess(), tenantId))
            {
                // Another call took the id between the check and the insert.
                return false;
            }
        }

        /// <inheritdoc/>
        public string EnsureOnlyTenant()
        {
            var tenants = ReadTenants(DatabaseId);
            if (tenants.Count == 0)
            {
                AddTenant(OnlyTenantId, OnlyTenantName);
                tenants = ReadTenants(DatabaseId);
            }
            return tenants.Count == 1 ? tenants[0].TenantId : throw new InvalidOperationException(SeveralTenants);
        }

        /// <inheritdoc/>
        public bool SetName(string tenantId, string tenantName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
            ArgumentException.ThrowIfNullOrWhiteSpace(tenantName);
            var dbAccess = CreateDbAccess();
            string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
            return dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                $"UPDATE {Q(TenantTable)} SET {Q(SysFields.Name)} = {{0}} WHERE {Q(SysFields.Id)} = {{1}}",
                tenantName, CompanyInfo.NormalizeId(tenantId))).RowsAffected > 0;
        }

        /// <inheritdoc/>
        public TenantChangeOutcome SetHeadCompany(string tenantId, string headCompanyId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
            ArgumentNullException.ThrowIfNull(headCompanyId);
            string tenant = CompanyInfo.NormalizeId(tenantId);
            string newHead = CompanyInfo.NormalizeId(headCompanyId.Trim());
            return Retry(() => TrySetHeadCompany(tenant, newHead));
        }

        private TenantChangeOutcome? TrySetHeadCompany(string tenantId, string newHead)
        {
            var common = CreateDbAccess();
            if (ReadHeadCompanyId(common, tenantId, null) is not { } oldHead) { return TenantChangeOutcome.TenantNotFound; }
            if (newHead.Length > 0 && CheckNewHead(ReadCompany(common, newHead, null), tenantId) is { } refused) { return refused; }
            if (string.Equals(oldHead, newHead, StringComparison.OrdinalIgnoreCase)) { return TenantChangeOutcome.Changed; }

            // The grants are asked for before the transaction as well: waiting for a database that does not answer while holding the
            // tenant's row would keep every sign-in to its companies waiting.
            foreach (string head in new[] { oldHead, newHead })
            {
                if (CheckGrants(common, head, null) is { } blocked) { return blocked; }
            }

            // Read here because no unique index leads to them, so the transaction would wait for companies of other tenants.
            var companies = CompaniesOf(tenantId);
            using var connection = Context.ConnectionManager.CreateConnection(DatabaseId);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            var dbAccess = new DbAccess(connection, common.DatabaseType);
            GroupAccountGrants.LockTenant(dbAccess, tenantId, transaction);
            if (!string.Equals(ReadHeadCompanyId(dbAccess, tenantId, transaction), oldHead, StringComparison.OrdinalIgnoreCase)) { return null; }
            if (newHead.Length > 0 && CheckNewHead(ReadCompany(dbAccess, newHead, transaction), tenantId) is { } changed) { return changed; }
            // WARNING: again under the lock. A grant stored after this waits for the lock and is taken back (`CompanyUserAccessRepository.ChangeGrants`).
            foreach (string head in new[] { oldHead, newHead })
            {
                if (CheckGrants(common, head, null) is { } blocked) { return blocked; }
            }

            string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                $"UPDATE {Q(TenantTable)} SET {Q(HeadCompanyIdColumn)} = {{0}} WHERE {Q(SysFields.Id)} = {{1}}", newHead, tenantId), transaction);
            TouchCompanies(companies, transaction, dbAccess.DatabaseType);
            transaction.Commit();
            TouchJoinedCompanies(tenantId, companies);
            return TenantChangeOutcome.Changed;
        }

        private static TenantChangeOutcome? CheckNewHead(CompanyRow? company, string tenantId)
        {
            if (company is null) { return TenantChangeOutcome.CompanyNotFound; }
            return string.Equals(company.TenantId, tenantId, StringComparison.OrdinalIgnoreCase) ? null : TenantChangeOutcome.CompanyNotInTenant;
        }

        /// <inheritdoc/>
        public TenantChangeOutcome SetCompanyTenant(string companyId, string tenantId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
            ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
            string company = CompanyInfo.NormalizeId(companyId);
            string tenant = CompanyInfo.NormalizeId(tenantId);
            return Retry(() => TrySetCompanyTenant(company, tenant));
        }

        private TenantChangeOutcome? TrySetCompanyTenant(string companyId, string newTenantId)
        {
            var common = CreateDbAccess();
            if (ReadCompany(common, companyId, null) is not { } company) { return TenantChangeOutcome.CompanyNotFound; }
            if (ReadHeadCompanyId(common, newTenantId, null) is not { } newHead) { return TenantChangeOutcome.TenantNotFound; }
            string oldTenantId = company.TenantId;
            if (string.Equals(oldTenantId, newTenantId, StringComparison.OrdinalIgnoreCase)) { return TenantChangeOutcome.Changed; }

            string oldHead = ReadHeadCompanyId(common, oldTenantId, null) ?? string.Empty;
            if (string.Equals(oldHead, companyId, StringComparison.OrdinalIgnoreCase)) { return TenantChangeOutcome.CompanyIsHead; }
            foreach (string head in new[] { oldHead, newHead })
            {
                if (CheckGrants(common, head, companyId) is { } blocked) { return blocked; }
            }

            using var connection = Context.ConnectionManager.CreateConnection(DatabaseId);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            var dbAccess = new DbAccess(connection, common.DatabaseType);
            // Always in the same order, so that two companies that change places do not deadlock.
            foreach (string tenantId in new[] { oldTenantId, newTenantId }.Order(StringComparer.Ordinal)) { GroupAccountGrants.LockTenant(dbAccess, tenantId, transaction); }
            // Whether another call named a different head company, or moved the company, since the grants were asked for.
            if (!string.Equals(ReadHeadCompanyId(dbAccess, oldTenantId, transaction) ?? string.Empty, oldHead, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(ReadHeadCompanyId(dbAccess, newTenantId, transaction), newHead, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(ReadCompany(dbAccess, companyId, transaction)?.TenantId, oldTenantId, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
            // WARNING: again under the locks, as in `TrySetHeadCompany`.
            foreach (string head in new[] { oldHead, newHead })
            {
                if (CheckGrants(common, head, companyId) is { } blocked) { return blocked; }
            }

            WriteTenant(dbAccess, companyId, newTenantId, transaction);
            TouchCompanies([companyId], transaction, dbAccess.DatabaseType);
            transaction.Commit();
            return TenantChangeOutcome.Changed;
        }

        /// <summary>
        /// Says why a change must not happen: the head company has granted accounts, or its database cannot tell.
        /// </summary>
        /// <param name="common">The access to the common database.</param>
        /// <param name="headCompanyId">The head company; blank for none.</param>
        /// <param name="companyId">The company the grants open, or <c>null</c> for any.</param>
        private TenantChangeOutcome? CheckGrants(DbAccess common, string headCompanyId, string? companyId)
        {
            if (headCompanyId.Length == 0 || ReadCompany(common, headCompanyId, null) is not { DatabaseId.Length: > 0 } head) { return null; }
            try
            {
                var dbAccess = CreateDbAccess(head.DatabaseId);
                string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
                string sql =
                    $"SELECT COUNT(*) FROM {Q(GroupAccountGrants.AccessTable)} a INNER JOIN {Q(GroupAccountGrants.UserTable)} u " +
                    $"ON u.{Q(SysFields.RowId)} = a.{Q(GroupAccountGrants.UserRowIdColumn)} WHERE u.{Q(SysFields.CompanyId)} = {{0}}";
                var command = companyId is null
                    ? new DbCommandSpec(DbCommandKind.Scalar, sql, headCompanyId)
                    : new DbCommandSpec(DbCommandKind.Scalar, sql + $" AND a.{Q(SysFields.CompanyId)} = {{1}}", headCompanyId, companyId);
                return ValueUtilities.CInt(dbAccess.Execute(command).Scalar ?? 0) > 0 ? TenantChangeOutcome.GrantsExist : null;
            }
            catch (Exception ex) when (ex is DbException or InvalidOperationException or KeyNotFoundException or ArgumentException
                or TimeoutException or SocketException)
            {
                // Reported as its own outcome. Going on would leave grants behind that nobody could see.
                return TenantChangeOutcome.HeadCompanyUnavailable;
            }
        }

        private static TenantChangeOutcome Retry(Func<TenantChangeOutcome?> change)
        {
            for (int attempt = 1; attempt <= MaxAttempts; attempt++)
            {
                if (change() is { } outcome) { return outcome; }
            }
            throw new DBConcurrencyException("The tenant was changed by others meanwhile; nothing was written.");
        }

        // Answers `null` for a tenant that does not exist and an empty string for one without a head company.
        private static string? ReadHeadCompanyId(DbAccess dbAccess, string tenantId, DbTransaction? transaction)
        {
            if (string.IsNullOrWhiteSpace(tenantId)) { return null; }
            string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
            var rows = Read(dbAccess, transaction,
                $"SELECT {Q(HeadCompanyIdColumn)} FROM {Q(TenantTable)} WHERE {Q(SysFields.Id)} = {{0}}", tenantId);
            return rows.Count == 0 ? null : ValueUtilities.CStr(rows[0][0]).Trim();
        }

        private static CompanyRow? ReadCompany(DbAccess dbAccess, string companyId, DbTransaction? transaction)
        {
            string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
            var rows = Read(dbAccess, transaction,
                $"SELECT {Q(TenantIdColumn)}, {Q(GroupAccountGrants.DatabaseIdColumn)} FROM {Q(CompanyTable)} WHERE {Q(SysFields.Id)} = {{0}}", companyId);
            return rows.Count == 0 ? null : new CompanyRow(ValueUtilities.CStr(rows[0][0]).Trim(), ValueUtilities.CStr(rows[0][1]).Trim());
        }

        private static void WriteTenant(DbAccess dbAccess, string companyId, string tenantId, DbTransaction transaction)
        {
            string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                $"UPDATE {Q(CompanyTable)} SET {Q(TenantIdColumn)} = {{0}} WHERE {Q(SysFields.Id)} = {{1}}", tenantId, companyId), transaction);
        }

        private static DataRowCollection Read(DbAccess dbAccess, DbTransaction? transaction, string sql, params object[] values)
        {
            var command = new DbCommandSpec(DbCommandKind.DataTable, sql, values);
            return (transaction is null ? dbAccess.Execute(command) : dbAccess.Execute(command, transaction)).Table!.Rows;
        }

        private static bool Exists(DbAccess dbAccess, string tenantId) => ReadHeadCompanyId(dbAccess, tenantId, null) is not null;

        private List<TenantSummary> ReadTenants(string databaseId)
        {
            var dbAccess = CreateDbAccess(databaseId);
            string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
            return [.. Read(dbAccess, null, $"SELECT {Q(SysFields.Id)}, {Q(SysFields.Name)}, {Q(HeadCompanyIdColumn)} FROM {Q(TenantTable)}")
                .Cast<DataRow>().Select(row => new TenantSummary
                {
                    TenantId = ValueUtilities.CStr(row[0]).Trim(),
                    TenantName = ValueUtilities.CStr(row[1]).Trim(),
                    HeadCompanyId = ValueUtilities.CStr(row[2]).Trim(),
                })];
        }

        private static DbCommandSpec BuildInsert(DatabaseType databaseType, string tenantId, string tenantName)
        {
            string Q(string identifier) => databaseType.QuoteIdentifier(identifier);
            return new DbCommandSpec(DbCommandKind.NonQuery,
                $"INSERT INTO {Q(TenantTable)} ({Q(SysFields.RowId)}, {Q(SysFields.Id)}, {Q(SysFields.Name)}, {Q(HeadCompanyIdColumn)}) " +
                "VALUES ({0}, {1}, {2}, {3})", Guid.NewGuid(), tenantId, tenantName, string.Empty);
        }

        private List<string> CompaniesOf(string tenantId)
            => [.. new CompanyRepository(Context, AccessToken, ProgId).GetCompanySummaries()
                .Where(company => string.Equals(company.TenantId, tenantId, StringComparison.OrdinalIgnoreCase)).Select(company => company.CompanyId)];

        // A company that joined while the tenant changed may have been read into a cache with the previous head company.
        private void TouchJoinedCompanies(string tenantId, List<string> touched)
        {
            try
            {
                var joined = CompaniesOf(tenantId).Except(touched, StringComparer.OrdinalIgnoreCase).ToList();
                if (joined.Count == 0) { return; }
                using var connection = Context.ConnectionManager.CreateConnection(DatabaseId);
                connection.Open();
                using var transaction = connection.BeginTransaction();
                TouchCompanies(joined, transaction, Context.ConnectionManager.GetConnectionInfo(DatabaseId).DatabaseType);
                transaction.Commit();
            }
            catch (Exception ex) when (ex is DbException or InvalidOperationException)
            {
                // The head company is changed already, so the caller must not see a failure. The cached company only decides what
                // is shown; it stays until the next change of the company, or until nobody has read it for a while.
            }
        }

        private void TouchCompanies(IEnumerable<string> companyIds, DbTransaction transaction, DatabaseType databaseType)
        {
            // Sorted, so that two calls take the notify rows in the same order.
            foreach (string companyId in companyIds.Order(StringComparer.Ordinal))
                Context.CacheNotify?.Touch(CompanyRepository.NotifyKey(companyId), transaction, databaseType);
        }

        private static void RequireId(string tenantId, string parameterName)
        {
            if (!CompanyInfo.IsValidId(tenantId))
                throw new ArgumentException($"A tenant id is 1 to {CompanyInfo.CompanyIdMaxLength} lowercase ASCII letters and digits.", parameterName);
        }

        private sealed record CompanyRow(string TenantId, string DatabaseId);
    }
}
