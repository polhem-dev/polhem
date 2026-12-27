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
            var group = services.GetRequiredService<GroupDeployment>();
            if (!group.IsGroup)
                throw new InvalidOperationException("The deployment is not a company group (CommonConfiguration.IsGroupDeployment).");

            var repositories = services.GetRequiredService<IRepositoryFactory>();
            var companies = repositories.Create<ICompanyRepository>().GetCompanySummaries();
            // Without this check a rebuild would write nothing and look like a success.
            var head = companies.FirstOrDefault(company => group.IsHeadCompany(company.CompanyId));
            if (head is not { Enabled: true })
            {
                throw new InvalidOperationException(
                    $"The head company '{group.HeadCompanyId}' (BackendConfiguration.HeadCompanyId) does not exist or is disabled.");
            }

            if (string.IsNullOrWhiteSpace(head.CompanyDatabaseId))
                throw new InvalidOperationException($"The head company '{head.CompanyId}' names no database (st_company.company_database_id).");

            var projections = repositories.Create<ICompanyUserProjection>();
            int failed = 0;
            foreach (var company in companies.Where(company => !group.IsHeadCompany(company.CompanyId)))
            {
                string status;
                if (string.Equals(company.CompanyDatabaseId, head.CompanyDatabaseId, StringComparison.OrdinalIgnoreCase))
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

            output.WriteLine(failed == 0 ? DoneText : $"{failed} company(s) failed.");
            return failed == 0 ? Success : Failure;
        }
    }
}
