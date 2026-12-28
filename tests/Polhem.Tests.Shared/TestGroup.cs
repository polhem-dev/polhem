using Polhem.Db;
using Polhem.Definition.Database;

namespace Polhem.Tests.Shared
{
    /// <summary>
    /// Company groups for tests: a tenant with a head company, in the <c>st_tenant</c> and <c>st_company</c> of a common database.
    /// </summary>
    /// <remarks>
    /// Several tenants stand side by side in a shared test database, so a test that adds a company through the framework runs with
    /// <c>DeploymentTenancy(true)</c> and names its own tenant.
    /// </remarks>
    public static class TestGroup
    {
        /// <summary>
        /// Adds a tenant and moves stored companies into it.
        /// </summary>
        /// <param name="common">The common database, not bound to a company.</param>
        /// <param name="tenantId">The tenant, which must not exist.</param>
        /// <param name="headCompanyId">The head company; empty for a tenant that is no group.</param>
        /// <param name="companyIds">The companies the tenant gets, the head company included.</param>
        public static void Form(DbAccess common, string tenantId, string headCompanyId, params string[] companyIds)
        {
            ArgumentNullException.ThrowIfNull(common);
            ArgumentNullException.ThrowIfNull(companyIds);
            string Q(string identifier) => common.DatabaseType.QuoteIdentifier(identifier);
            Run(common, $"INSERT INTO {Q("st_tenant")} ({Q("sys_rowid")}, {Q("sys_id")}, {Q("sys_name")}, {Q("head_company_id")}, {Q("sys_insert_time")}) " +
                "VALUES ({0}, {1}, {2}, {3}, {4})", Guid.NewGuid(), tenantId, "Tenant " + tenantId, headCompanyId, DateTime.UtcNow);
            foreach (string companyId in companyIds) { Move(common, companyId, tenantId); }
        }

        /// <summary>
        /// Writes a company's tenant without any check.
        /// </summary>
        /// <param name="common">The common database, not bound to a company.</param>
        /// <param name="companyId">The company.</param>
        /// <param name="tenantId">The tenant; empty for none.</param>
        public static void Move(DbAccess common, string companyId, string tenantId)
        {
            ArgumentNullException.ThrowIfNull(common);
            string Q(string identifier) => common.DatabaseType.QuoteIdentifier(identifier);
            Run(common, $"UPDATE {Q("st_company")} SET {Q("tenant_id")} = {{0}} WHERE {Q("sys_id")} = {{1}}", tenantId, companyId);
        }

        /// <summary>
        /// Deletes a tenant and leaves its companies without one.
        /// </summary>
        /// <param name="common">The common database, not bound to a company.</param>
        /// <param name="tenantId">The tenant.</param>
        public static void Dissolve(DbAccess common, string tenantId)
        {
            ArgumentNullException.ThrowIfNull(common);
            string Q(string identifier) => common.DatabaseType.QuoteIdentifier(identifier);
            Run(common, $"UPDATE {Q("st_company")} SET {Q("tenant_id")} = {{0}} WHERE {Q("tenant_id")} = {{1}}", string.Empty, tenantId);
            Run(common, $"DELETE FROM {Q("st_tenant")} WHERE {Q("sys_id")} = {{0}}", tenantId);
        }

        /// <summary>
        /// Waits until no other test, in this process or another, changes grants with a head company in the same database.
        /// </summary>
        /// <param name="headDatabase">The provider whose company database holds the head company.</param>
        /// <returns>What to dispose when the test is over.</returns>
        /// <remarks>
        /// The changes of grants lock a row of their own head company in turn. Tests bring one each, so two of them
        /// lock different rows of <c>st_user</c>, and on SQL Server the login id check of each can then wait for the other's.
        /// </remarks>
        public static IDisposable HoldDatabase(DatabaseType headDatabase)
            => CrossProcessLock.Acquire($"polhem-test-group-{headDatabase}.lock", TimeSpan.FromMinutes(2));

        private static void Run(DbAccess dbAccess, string sql, params object[] values)
            => dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, values));
    }
}
