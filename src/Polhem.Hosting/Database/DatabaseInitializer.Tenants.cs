using System.Data.Common;
using Polhem.Db.Manager;
using Polhem.Definition.Database;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Hosting.Database
{
    /// <content>
    /// Giving the companies of a version without tenants the tenant they belong to.
    /// </content>
    internal sealed partial class DatabaseInitializer
    {
        private const string TenantTable = "st_tenant";
        private const string TenantIdColumn = "tenant_id";

        /// <summary>
        /// Gives every company without a tenant one: the deployment's only tenant, or one of its own with the same id and name in
        /// a deployment that serves several.
        /// </summary>
        private List<CompanyTenantAssignment> AssignTenants(
            DatabaseSettings settings, IReadOnlyCollection<string>? tableNames, bool dryRun, List<string> problems)
        {
            var assignments = new List<CompanyTenantAssignment>();
            if (tableNames is { Count: > 0 } && !tableNames.Any(name => string.Equals(name, TenantTable, StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, CompanyTable, StringComparison.OrdinalIgnoreCase)))
            {
                return assignments;
            }

            foreach (string databaseId in settings.GetDatabaseIds(DbCategoryIds.Common))
            {
                try
                {
                    AssignTenantsIn(databaseId, tableNames is { Count: > 0 }, dryRun, assignments, problems);
                }
                catch (Exception ex) when (ex is DbException or KeyNotFoundException or InvalidOperationException or ArgumentException)
                {
                    problems.Add($"Could not give the companies of {databaseId} their tenant: {ex.Message}");
                }
            }
            return assignments;
        }

        private void AssignTenantsIn(string databaseId, bool isPartial, bool dryRun, List<CompanyTenantAssignment> assignments, List<string> problems)
        {
            var databaseType = _connectionManager.GetConnectionInfo(databaseId).DatabaseType;
            var schemaProvider = DbDialectRegistry.Get(databaseType).CreateTableSchemaProvider(databaseId, _connectionManager);
            if (schemaProvider.GetTableSchema(CompanyTable) is not { } company) { return; }

            bool hasTables = company.Fields!.Contains(TenantIdColumn) && schemaProvider.GetTableSchema(TenantTable) is not null;
            if (!hasTables && !dryRun)
            {
                // An application with its own category settings has to list the new table. Upgrading one of the two tables alone
                // leaves the other for the next run.
                if (!isPartial)
                {
                    problems.Add($"{databaseId} has no table {TenantTable} or no column {CompanyTable}.{TenantIdColumn}, so its companies have " +
                        $"no tenant and nobody can sign in to them. Add {TenantTable} to the '{DbCategoryIds.Common}' category of the " +
                        "database category settings, take the current table schemas, and run 'db upgrade' again.");
                }
                return;
            }

            var result = _repositoryFactory.Value.Create<ITenantRepository>().AssignTenants(new TenantAssignmentRequest
            {
                DatabaseId = databaseId,
                IsMultiTenant = DeploymentTenancyReader.Read(_defineAccess).IsMultiTenant,
                DryRun = dryRun,
                HasTenantTables = hasTables,
            });
            assignments.AddRange(result.Assignments.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new CompanyTenantAssignment { DatabaseId = databaseId, CompanyId = pair.Key, TenantId = pair.Value }));
            problems.AddRange(result.Problems);
        }

        /// <summary>
        /// Finds or adds the tenant the seeded company belongs to.
        /// </summary>
        /// <returns>The tenant id, and whether the tenant was added.</returns>
        private (string TenantId, bool Created) ResolveSeedTenant(AdministratorSeed seed, string companyId)
        {
            var repository = _repositoryFactory.Value.Create<ITenantRepository>();
            if (!DeploymentTenancyReader.Read(_defineAccess).IsMultiTenant)
            {
                int before = repository.GetTenants().Count;
                return CheckSeedTenant(seed, companyId, (repository.EnsureOnlyTenant(), before == 0));
            }

            string tenantId = Polhem.Definition.Identity.CompanyInfo.NormalizeId(seed.TenantId.Trim());
            if (tenantId.Length == 0)
            {
                tenantId = FindCompany(companyId)?.TenantId ?? throw new ArgumentException("A tenant id is required for a new company.", nameof(seed));
                if (tenantId.Length == 0) { throw NoTenantYet(companyId); }
                return CheckSeedTenant(seed, companyId, (tenantId, false));
            }
            CheckSeedTenant(seed, companyId, (tenantId, false));
            string tenantName = string.IsNullOrWhiteSpace(seed.TenantName) ? tenantId : seed.TenantName.Trim();
            return (tenantId, repository.AddTenant(tenantId, tenantName));
        }

        private Polhem.Definition.Identity.CompanySummary? FindCompany(string companyId)
            => _repositoryFactory.Value.Create<ICompanyRepository>().GetCompanySummaries()
                .FirstOrDefault(company => string.Equals(company.CompanyId, companyId, StringComparison.OrdinalIgnoreCase));

        private static InvalidOperationException NoTenantYet(string companyId)
            => new($"The company '{companyId}' has no tenant yet. Run 'db upgrade' first.");

        // Asked before anything is written, so that a refused seed leaves no company and no account behind.
        private (string TenantId, bool Created) CheckSeedTenant(AdministratorSeed seed, string companyId, (string TenantId, bool Created) tenant)
        {
            var existing = FindCompany(companyId);
            if (existing is not null && !string.Equals(existing.TenantId, tenant.TenantId, StringComparison.OrdinalIgnoreCase))
            {
                throw existing.TenantId.Length == 0
                    ? NoTenantYet(companyId)
                    : new InvalidOperationException($"The company '{companyId}' belongs to the tenant '{existing.TenantId}', not to '{tenant.TenantId}'.");
            }
            string head = _repositoryFactory.Value.Create<ITenantRepository>().GetTenants()
                .FirstOrDefault(item => string.Equals(item.TenantId, tenant.TenantId, StringComparison.OrdinalIgnoreCase))?.HeadCompanyId ?? string.Empty;
            if (seed.IsHeadCompany && head.Length > 0 && !string.Equals(head, companyId, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"The tenant '{tenant.TenantId}' already has the head company '{head}'. A deployment operator can name another one.");
            }
            return tenant;
        }

        private void NameHeadCompany(string tenantId, string companyId)
        {
            var outcome = _repositoryFactory.Value.Create<ITenantRepository>().SetHeadCompany(tenantId, companyId);
            if (outcome != TenantChangeOutcome.Changed)
                throw new InvalidOperationException($"The company '{companyId}' was seeded, but could not become the head company of '{tenantId}' ({outcome}).");
        }
    }
}
