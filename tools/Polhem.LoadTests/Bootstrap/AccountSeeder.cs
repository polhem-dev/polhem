using System.Globalization;
using Polhem.Core;
using Polhem.Core.Security;
using Polhem.Db;
using Polhem.Definition.Identity;
using Polhem.LoadTests.Configuration;

namespace Polhem.LoadTests.Bootstrap
{
    /// <summary>
    /// Seeds the company and the accounts a run signs in with.
    /// </summary>
    /// <remarks>
    /// Sign-in goes through the framework's own implementation, which reads <c>st_company</c> in the common
    /// category for the company a session signs in to, and that company's <c>st_user</c> in its own database for
    /// the account. The accounts are owned by the company, so no access grant is needed.
    /// </remarks>
    public static class AccountSeeder
    {
        /// <summary>
        /// Ensures the company and the account pool exist.
        /// </summary>
        /// <param name="commonDbAccess">Database access for the common category, which holds the company.</param>
        /// <param name="companyDbAccess">Database access for the company's database, which holds the accounts.</param>
        /// <param name="auth">Authentication configuration.</param>
        /// <param name="companyDatabaseId">The database id the company's data lives in.</param>
        /// <returns>The number of accounts inserted; zero when the pool already existed.</returns>
        public static int EnsureAccounts(DbAccess commonDbAccess, DbAccess companyDbAccess, AuthOptions auth,
            string companyDatabaseId)
        {
            ArgumentNullException.ThrowIfNull(commonDbAccess);
            ArgumentNullException.ThrowIfNull(companyDbAccess);
            ArgumentNullException.ThrowIfNull(auth);
            ArgumentException.ThrowIfNullOrWhiteSpace(companyDatabaseId);

            var companyId = CompanyInfo.NormalizeId(auth.CompanyId);
            EnsureCompany(commonDbAccess, companyId, companyDatabaseId);

            var inserted = 0;
            for (int index = 0; index < auth.UserPoolSize; index++)
            {
                var userId = auth.UserIdPrefix + index.ToString(CultureInfo.InvariantCulture);
                if (ResolveUserRowId(companyDbAccess, companyId, userId) == Guid.Empty)
                {
                    InsertUser(companyDbAccess, companyId, userId, auth.Password);
                    inserted++;
                }
            }
            return inserted;
        }

        private static void EnsureCompany(DbAccess dbAccess, string companyId, string companyDatabaseId)
        {
            if (ResolveRowId(dbAccess, "st_company", companyId) != Guid.Empty) { return; }

            const string sql =
                "INSERT INTO st_company (sys_rowid, sys_id, sys_name, company_database_id, customize_id, " +
                "number_formats_xml, default_currency, cash_rounding_xml, allowed_currencies_xml, enabled) " +
                "VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7}, {8}, {9})";

            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql,
                Guid.NewGuid(),
                companyId,
                "Load test company",
                companyDatabaseId,
                string.Empty,
                string.Empty,
                "USD",
                string.Empty,
                string.Empty,
                true));
        }

        private static void InsertUser(DbAccess dbAccess, string companyId, string userId, string password)
        {
            const string sql =
                "INSERT INTO st_user (sys_rowid, sys_company_id, sys_id, sys_name, password, email, note, " +
                "time_zone, culture, enabled, is_projection) " +
                "VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7}, {8}, {9}, {10})";

            dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql,
                Guid.NewGuid(),
                companyId,
                userId,
                userId,
                // Stored as a hash, the same way any account is: sign-in runs the framework's own
                // verification, so a plain-text value here would simply fail to authenticate.
                PasswordHasher.HashPassword(password),
                string.Empty,
                string.Empty,
                "UTC",
                "en-US",
                true,
                false));
        }

        // A login id is unique only within its owner company, so the account is looked up by both.
        private static Guid ResolveUserRowId(DbAccess dbAccess, string companyId, string userId)
        {
            var spec = new DbCommandSpec(DbCommandKind.Scalar,
                "SELECT sys_rowid FROM st_user WHERE sys_company_id = {0} AND sys_id = {1}", companyId, userId);
            var value = dbAccess.Execute(spec).Scalar;
            return value is null ? Guid.Empty : ValueUtilities.CGuid(value);
        }

        private static Guid ResolveRowId(DbAccess dbAccess, string tableName, string sysId)
        {
            var spec = new DbCommandSpec(DbCommandKind.Scalar,
                $"SELECT sys_rowid FROM {tableName} WHERE sys_id = {{0}}", sysId);
            // Not `is Guid`: Oracle maps a Guid column to RAW(16) and reads it back as byte[],
            // so the direct type test finds nothing and every existing row looks absent — which
            // made a second `prepare` re-insert the company and the account pool.
            var value = dbAccess.Execute(spec).Scalar;
            return value is null ? Guid.Empty : ValueUtilities.CGuid(value);
        }
    }
}
