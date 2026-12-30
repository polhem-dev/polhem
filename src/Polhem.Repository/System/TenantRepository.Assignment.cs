using System.Data;
using System.Data.Common;
using Polhem.Core;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Repository.System
{
    /// <content>
    /// Giving a tenant to the companies of a database from before there were tenants.
    /// </content>
    internal sealed partial class TenantRepository
    {
        private const string SeveralTenants =
            "There are several tenants (st_tenant), but the deployment serves one organization (CommonConfiguration.IsMultiTenant is false). " +
            "Set IsMultiTenant to true, or move every company to one tenant and delete the others.";

        /// <inheritdoc/>
        public TenantAssignmentResult AssignTenants(TenantAssignmentRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            ArgumentException.ThrowIfNullOrWhiteSpace(request.DatabaseId);

            var tenants = request.HasTenantTables ? ReadTenants(request.DatabaseId) : [];
            if (!request.IsMultiTenant && tenants.Count > 1) { return new TenantAssignmentResult { Problems = [SeveralTenants] }; }

            var companies = ReadCompanies(request);
            var unassigned = companies.Where(company => company.TenantId.Length == 0)
                .OrderBy(company => company.CompanyId, StringComparer.Ordinal).ToList();
            var assignments = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var problems = new List<string>();
            var existing = tenants.ToDictionary(tenant => tenant.TenantId, StringComparer.OrdinalIgnoreCase);
            foreach (var company in unassigned)
            {
                var (tenantId, tenantName) = request.IsMultiTenant
                    ? (company.CompanyId, company.CompanyName)
                    : (tenants.FirstOrDefault()?.TenantId ?? OnlyTenantId, OnlyTenantName);
                // Joining a tenant somebody else added under the same id could open the company to that tenant's accounts.
                if (request.IsMultiTenant && existing.TryGetValue(tenantId, out var taken)
                    && (taken.HeadCompanyId.Length > 0 || companies.Exists(other => StringUtilities.IsEquals(other.TenantId, tenantId))))
                {
                    problems.Add($"The company '{company.CompanyId}' has no tenant, and the tenant '{tenantId}' it would be given is in use. " +
                        "Set the tenant of the company as an operator.");
                    continue;
                }
                try
                {
                    if (!request.DryRun) { Assign(request.DatabaseId, company, tenantId, tenantName); }
                }
                catch (DbException ex)
                {
                    // Each company commits on its own, so the ones that got a tenant are still reported.
                    problems.Add($"The company '{company.CompanyId}' could not be given the tenant '{tenantId}': {ex.Message}");
                    continue;
                }
                assignments[company.CompanyId] = tenantId;
            }
            return new TenantAssignmentResult { Assignments = assignments, Problems = problems };
        }

        // The tenant and the company commit together, so an upgrade that stops half way leaves no tenant that looks taken.
        private void Assign(string databaseId, StoredCompany company, string tenantId, string tenantName)
        {
            var databaseType = Context.ConnectionManager.GetConnectionInfo(databaseId).DatabaseType;
            using var connection = Context.ConnectionManager.CreateConnection(databaseId);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            var dbAccess = new DbAccess(connection, databaseType);
            if (ReadHeadCompanyId(dbAccess, tenantId, transaction) is null)
            {
                dbAccess.Execute(BuildInsert(databaseType, tenantId,
                    string.IsNullOrWhiteSpace(tenantName) ? tenantId : tenantName), transaction);
            }
            WriteTenant(dbAccess, company.CompanyId, tenantId, transaction);
            TouchCompanies([company.CompanyId], transaction, databaseType);
            transaction.Commit();
        }

        private List<StoredCompany> ReadCompanies(TenantAssignmentRequest request)
        {
            var dbAccess = CreateDbAccess(request.DatabaseId);
            string Q(string identifier) => dbAccess.DatabaseType.QuoteIdentifier(identifier);
            string tenantColumn = request.HasTenantTables ? $", {Q(TenantIdColumn)}" : string.Empty;
            return [.. Read(dbAccess, null, $"SELECT {Q(SysFields.Id)}, {Q(SysFields.Name)}{tenantColumn} FROM {Q(CompanyTable)}")
                .Cast<DataRow>().Select(row => new StoredCompany(ValueUtilities.CStr(row[0]).Trim(), ValueUtilities.CStr(row[1]).Trim(),
                    request.HasTenantTables ? ValueUtilities.CStr(row[2]).Trim() : string.Empty))];
        }

        private sealed record StoredCompany(string CompanyId, string CompanyName, string TenantId);
    }
}
