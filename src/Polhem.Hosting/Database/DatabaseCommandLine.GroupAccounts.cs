using System.Data.Common;
using System.Net.Sockets;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Definition.Identity;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Hosting.Database
{
    // `db rebuild-group-accounts`. It calls the repositories itself and not a member of `IDatabaseInitializer`, which is public:
    // a new member there would break its implementers.
    public static partial class DatabaseCommandLine
    {
        private static int RunRebuildGroupAccounts(IServiceProvider services, string[] options, TextWriter output)
        {
            RejectUnknown(options);
            var repositories = services.GetRequiredService<IRepositoryFactory>();
            var companies = repositories.Create<ICompanyRepository>().GetCompanySummaries();
            var tenants = repositories.Create<ITenantRepository>().GetTenants().Where(tenant => tenant.HeadCompanyId.Length > 0).ToList();
            // Without this check a rebuild would write nothing and look like a success.
            if (tenants.Count == 0)
                throw new InvalidOperationException("No tenant has a head company (st_tenant.head_company_id), so there are no copies to write.");

            int failed = tenants.Sum(tenant => RebuildTenant(repositories, tenant,
                [.. companies.Where(company => string.Equals(company.TenantId, tenant.TenantId, StringComparison.OrdinalIgnoreCase))], output));
            output.WriteLine(failed == 0 ? DoneText : $"{failed} company(s) failed.");
            return failed == 0 ? Success : Failure;
        }

        // A tenant whose head company cannot be used is reported and counted, and the others are still rebuilt.
        private static int RebuildTenant(IRepositoryFactory repositories, TenantSummary tenant, CompanySummary[] companies, TextWriter output)
        {
            var head = Array.Find(companies, company => company.IsHeadCompany);
            string? refused = head switch
            {
                null or { Enabled: false } => $"the head company '{tenant.HeadCompanyId}' does not exist in the tenant or is disabled",
                { CompanyDatabaseId: var id } when string.IsNullOrWhiteSpace(id) =>
                    $"the head company '{head.CompanyId}' names no database (st_company.company_database_id)",
                _ => null,
            };
            if (refused is not null)
            {
                output.WriteLine($"  tenant {tenant.TenantId}: FAILED: {refused}");
                return 1;
            }

            var projections = repositories.Create<ICompanyUserProjection>();
            int failed = 0;
            foreach (var company in companies.Where(company => !company.IsHeadCompany))
            {
                string status;
                if (string.Equals(company.CompanyDatabaseId, head!.CompanyDatabaseId, StringComparison.OrdinalIgnoreCase))
                {
                    status = "skipped (shares the head company's database)";
                }
                else
                {
                    try
                    {
                        status = $"{projections.Rebuild(new CompanyDatabase(company.CompanyId, company.CompanyDatabaseId))} written";
                    }
                    catch (Exception ex) when (ex is DbException or InvalidOperationException or KeyNotFoundException
                        or ArgumentException or TimeoutException or SocketException)
                    {
                        status = "FAILED: " + ex.Message;
                        failed++;
                    }
                }
                output.WriteLine($"  {company.CompanyId} (database {company.CompanyDatabaseId}): {status}");
                output.Flush();
            }
            return failed;
        }
    }
}
