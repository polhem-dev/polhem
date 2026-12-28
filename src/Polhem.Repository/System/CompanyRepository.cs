using Polhem.Core;
using Polhem.Core.Data;
using Polhem.Core.Serialization;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Repository.Abstractions.System;
using Polhem.Definition.Numbers;

namespace Polhem.Repository.System
{
    /// <summary>
    /// Data access object for company master records on the <c>st_company</c> table.
    /// </summary>
    /// <remarks>
    /// <see cref="GetById"/> leaves out disabled companies (<c>enabled = false</c>) at the query layer — to
    /// callers they look exactly like nonexistent companies, which matches sign-in,
    /// where an unknown or disabled company gets the same error as wrong credentials. The lists an operator reads
    /// (<see cref="GetCompanies"/> and <see cref="GetCompanySummaries"/>) include them.
    /// <para>
    /// The lists are sorted here and not by the database. For <c>ORDER BY sys_id</c>, SQL Server reads the index first and then
    /// each row, and a company deleted meanwhile locks the two in the opposite order, which is a deadlock.
    /// </para>
    /// </remarks>
    internal sealed class CompanyRepository : RepositoryBase, ICompanyRepository
    {
        private const string TableName = "st_company";
        private const string DatabaseIdColumn = GroupAccountGrants.DatabaseIdColumn;
        private const string TenantTable = GroupAccountGrants.TenantTable;
        private const string TenantIdColumn = GroupAccountGrants.TenantIdColumn;
        private const string HeadCompanyIdColumn = GroupAccountGrants.HeadCompanyIdColumn;
        private const string EnabledColumn = "enabled";

        /// <summary>
        /// Initializes a new <see cref="CompanyRepository"/>.
        /// </summary>
        /// <param name="ctx">The shared repository context.</param>
        /// <param name="accessToken">The current request's access token.</param>
        /// <param name="progId">Unused on the framework axis; accepted for signature uniformity.</param>
        public CompanyRepository(IRepositoryContext ctx, Guid accessToken, string progId)
            : base(ctx, accessToken, progId, DbScope.Common)
        {
        }

        /// <summary>
        /// Gets the enabled company by its business id (<c>sys_id</c>); returns <c>null</c>
        /// when no matching enabled row exists.
        /// </summary>
        /// <param name="companyId">The company business id.</param>
        public CompanyInfo? GetById(string companyId)
        {
            var dbType = Context.ConnectionManager.GetConnectionInfo(DatabaseId).DatabaseType;
            string tbl = dbType.QuoteIdentifier(TableName);
            string colId = dbType.QuoteIdentifier("sys_id");
            string colName = dbType.QuoteIdentifier("sys_name");
            string colDbId = dbType.QuoteIdentifier(DatabaseIdColumn);
            string colCustId = dbType.QuoteIdentifier("customize_id");
            string colNumFmt = dbType.QuoteIdentifier("number_formats_xml");
            string colDefCur = dbType.QuoteIdentifier("default_currency");
            string colCashRnd = dbType.QuoteIdentifier("cash_rounding_xml");
            string colAllowCur = dbType.QuoteIdentifier("allowed_currencies_xml");
            string colEnabled = dbType.QuoteIdentifier(EnabledColumn);

            string sql = $"SELECT {colId}, {colName}, {colDbId}, {colCustId}, {colNumFmt}, {colDefCur}, {colCashRnd}, {colAllowCur}, " +
                         $"{dbType.QuoteIdentifier(TenantIdColumn)} \n" +
                         $"FROM {tbl} \n" +
                         $"WHERE {colId} = {{0}} AND {colEnabled} = {{1}}";
            var command = new DbCommandSpec(DbCommandKind.DataTable, sql, CompanyInfo.NormalizeId(companyId), true);
            var dbAccess = CreateDbAccess();
            var result = dbAccess.Execute(command);
            var table = result.Table!;
            if (table.IsEmpty()) { return null; }

            var row = table.Rows[0];
            string numberFormatsXml = ValueUtilities.CStr(row["number_formats_xml"]);
            var numberFormats = StringUtilities.IsEmpty(numberFormatsXml)
                ? []
                : XmlCodec.Deserialize<CompanyNumberFormats>(numberFormatsXml) ?? [];
            string cashRoundingXml = ValueUtilities.CStr(row["cash_rounding_xml"]);
            var cashRounding = StringUtilities.IsEmpty(cashRoundingXml)
                ? []
                : XmlCodec.Deserialize<CompanyCashRounding>(cashRoundingXml) ?? [];
            string allowedCurrenciesXml = ValueUtilities.CStr(row["allowed_currencies_xml"]);
            var allowedCurrencies = StringUtilities.IsEmpty(allowedCurrenciesXml)
                ? []
                : XmlCodec.Deserialize<CompanyAllowedCurrencies>(allowedCurrenciesXml) ?? [];
            string storedId = ValueUtilities.CStr(row["sys_id"]);
            var head = GroupAccountGrants.ReadHeadOfTenant(dbAccess, ValueUtilities.CStr(row[TenantIdColumn]).Trim())?.Company;
            return new CompanyInfo
            {
                CompanyId = storedId,
                CompanyName = ValueUtilities.CStr(row["sys_name"]),
                CompanyDatabaseId = ValueUtilities.CStr(row["company_database_id"]),
                IsInGroup = head is not null,
                IsHeadCompany = StringUtilities.IsEquals(head?.CompanyId, storedId.Trim()),
                HeadCompanyDatabaseId = head?.DatabaseId ?? string.Empty,
                CustomizeId = ValueUtilities.CStr(row["customize_id"]),
                NumberFormats = numberFormats,
                DefaultCurrency = ValueUtilities.CStr(row["default_currency"]),
                CashRounding = cashRounding,
                AllowedCurrencies = allowedCurrencies
            };
        }

        /// <inheritdoc/>
        public IReadOnlyList<CompanyDatabase> GetCompanyDatabases(string databaseId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);

            var dbType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            string sql = $"SELECT {dbType.QuoteIdentifier(SysFields.Id)}, {dbType.QuoteIdentifier(DatabaseIdColumn)} " +
                         $"FROM {dbType.QuoteIdentifier(TableName)}";
            var table = CreateDbAccess(databaseId).Execute(new DbCommandSpec(DbCommandKind.DataTable, sql)).Table!;
            return [.. table.Rows.Cast<global::System.Data.DataRow>()
                .Select(row => new CompanyDatabase(ValueUtilities.CStr(row[0]), ValueUtilities.CStr(row[1])))];
        }

        /// <inheritdoc/>
        public IReadOnlyList<CompanyListItem> GetCompanies()
        {
            var dbType = Context.ConnectionManager.GetConnectionInfo(DatabaseId).DatabaseType;
            string sql = $"SELECT {dbType.QuoteIdentifier(SysFields.Id)}, {dbType.QuoteIdentifier(SysFields.Name)} " +
                         $"FROM {dbType.QuoteIdentifier(TableName)}";
            var table = CreateDbAccess().Execute(new DbCommandSpec(DbCommandKind.DataTable, sql)).Table!;
            return [.. table.Rows.Cast<global::System.Data.DataRow>()
                .Select(row => new CompanyListItem
                {
                    CompanyId = ValueUtilities.CStr(row[0]),
                    CompanyName = ValueUtilities.CStr(row[1]),
                })
                .OrderBy(company => company.CompanyId, StringComparer.OrdinalIgnoreCase)];
        }

        /// <inheritdoc/>
        public IReadOnlyList<CompanySummary> GetCompanySummaries()
        {
            var dbType = Context.ConnectionManager.GetConnectionInfo(DatabaseId).DatabaseType;
            string sql = $"SELECT {dbType.QuoteIdentifier(SysFields.Id)}, {dbType.QuoteIdentifier(SysFields.Name)}, " +
                         $"{dbType.QuoteIdentifier(DatabaseIdColumn)}, {dbType.QuoteIdentifier(EnabledColumn)}, " +
                         $"{dbType.QuoteIdentifier(TenantIdColumn)} " +
                         $"FROM {dbType.QuoteIdentifier(TableName)}";
            var table = CreateDbAccess().Execute(new DbCommandSpec(DbCommandKind.DataTable, sql)).Table!;
            var heads = ReadHeadCompanies(dbType);
            return [.. table.Rows.Cast<global::System.Data.DataRow>()
                .Select(row => new CompanySummary
                {
                    CompanyId = ValueUtilities.CStr(row[0]),
                    CompanyName = ValueUtilities.CStr(row[1]),
                    CompanyDatabaseId = ValueUtilities.CStr(row[2]),
                    Enabled = ValueUtilities.CBool(row[3]),
                    TenantId = ValueUtilities.CStr(row[4]).Trim(),
                    IsHeadCompany = heads.TryGetValue(ValueUtilities.CStr(row[4]).Trim(), out string? headId)
                        && StringUtilities.IsEquals(headId, ValueUtilities.CStr(row[0]).Trim()),
                })
                .OrderBy(company => company.CompanyId, StringComparer.OrdinalIgnoreCase)];
        }

        /// <inheritdoc/>
        public IReadOnlyList<CompanySummary> GetTenantCompanies(string companyId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
            var companies = GetCompanySummaries();
            if (companies.FirstOrDefault(company => StringUtilities.IsEquals(company.CompanyId, companyId)) is not { } own) { return []; }
            // WARNING: two companies without a tenant, or with one that does not exist, have nothing in common.
            bool hasTenant = own.TenantId.Length > 0
                && ReadHeadCompanies(Context.ConnectionManager.GetConnectionInfo(DatabaseId).DatabaseType).ContainsKey(own.TenantId);
            return hasTenant ? [.. companies.Where(company => StringUtilities.IsEquals(company.TenantId, own.TenantId))] : [own];
        }

        // Read on its own and not joined to the companies, for the reason the lists are sorted here: no index, one table.
        private Dictionary<string, string> ReadHeadCompanies(Polhem.Definition.Database.DatabaseType dbType)
        {
            string sql = $"SELECT {dbType.QuoteIdentifier(SysFields.Id)}, {dbType.QuoteIdentifier(HeadCompanyIdColumn)} FROM {dbType.QuoteIdentifier(TenantTable)}";
            return CreateDbAccess().Execute(new DbCommandSpec(DbCommandKind.DataTable, sql)).Table!.Rows.Cast<global::System.Data.DataRow>()
                .Where(row => !string.IsNullOrWhiteSpace(ValueUtilities.CStr(row[0])))
                .ToDictionary(row => ValueUtilities.CStr(row[0]).Trim(), row => ValueUtilities.CStr(row[1]).Trim(), StringComparer.OrdinalIgnoreCase);
        }

        /// <inheritdoc/>
        public bool SetName(string companyId, string companyName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(companyName);
            return UpdateColumn(companyId, SysFields.Name, companyName);
        }

        /// <inheritdoc/>
        public bool SetEnabled(string companyId, bool enabled) => UpdateColumn(companyId, EnabledColumn, enabled);

        /// <summary>
        /// Updates one column of one company and announces the change, in one transaction, so another server either sees
        /// both or neither.
        /// </summary>
        private bool UpdateColumn(string companyId, string columnName, object value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
            string id = CompanyInfo.NormalizeId(companyId);
            var dbType = Context.ConnectionManager.GetConnectionInfo(DatabaseId).DatabaseType;
            string sql = $"UPDATE {dbType.QuoteIdentifier(TableName)} SET {dbType.QuoteIdentifier(columnName)} = {{0}} " +
                         $"WHERE {dbType.QuoteIdentifier(SysFields.Id)} = {{1}}";

            using var connection = Context.ConnectionManager.CreateConnection(DatabaseId);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            var result = new DbAccess(connection, dbType).Execute(
                new DbCommandSpec(DbCommandKind.NonQuery, sql, value, id), transaction);
            if (result.RowsAffected == 0) { return false; }

            Context.CacheNotify?.Touch(NotifyKey(id), transaction, dbType);
            transaction.Commit();
            return true;
        }

        /// <summary>
        /// Builds the cache-notify key that announces a change to a company, the ones that appear included.
        /// </summary>
        /// <param name="companyId">The company id in its stored form.</param>
        /// <remarks>
        /// WARNING: it must match the key the company cache gives its entries, or a disabled company stays open on the
        /// other servers; <c>CompanyChangePropagationTests</c> covers the pair.
        /// </remarks>
        internal static string NotifyKey(string companyId) => $"{nameof(CompanyInfo)}:{companyId}";
    }
}
