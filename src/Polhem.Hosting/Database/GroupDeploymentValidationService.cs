using System.Data.Common;
using Microsoft.Extensions.Hosting;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Hosting.Database
{
    /// <summary>
    /// Hosted service that checks, at startup, that the settings of a group deployment match its companies: the head
    /// company exists and is enabled, and the companies use the databases as
    /// <see cref="BackendConfiguration.GroupDatabaseMode"/> says. Registered by <c>AddPolhemFramework</c> right after
    /// <see cref="DatabaseSettingsValidationService"/>.
    /// </summary>
    /// <remarks>
    /// A mismatch stops the host with the reason, because running on would treat the wrong company as the head company or
    /// look for the group's accounts in the wrong database. Disabled companies count towards the database layout as well,
    /// since enabling one must not break it. A deployment that is not a group is not checked and reads no database here.
    /// </remarks>
    internal sealed class GroupDeploymentValidationService : IHostedService
    {
        private const string Prefix = "The deployment is set up as a company group (CommonConfiguration.IsGroupDeployment), but ";

        private readonly GroupDeployment _group;
        private readonly IRepositoryFactory _repositoryFactory;

        /// <summary>
        /// Initializes a new <see cref="GroupDeploymentValidationService"/>.
        /// </summary>
        /// <param name="group">The group the settings describe.</param>
        /// <param name="repositoryFactory">Creates the repository that lists the companies.</param>
        public GroupDeploymentValidationService(GroupDeployment group, IRepositoryFactory repositoryFactory)
        {
            _group = group ?? throw new ArgumentNullException(nameof(group));
            _repositoryFactory = repositoryFactory ?? throw new ArgumentNullException(nameof(repositoryFactory));
        }

        /// <inheritdoc/>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the settings do not match the companies, which stops the host from starting.
        /// </exception>
        public Task StartAsync(CancellationToken cancellationToken)
        {
            if (!_group.IsGroup) { return Task.CompletedTask; }

            if (_group.HeadCompanyId.Length == 0)
                throw Refuse("BackendConfiguration.HeadCompanyId names no head company.");
            if (_group.DatabaseMode is not (GroupDatabaseMode.Single or GroupDatabaseMode.Multiple))
                throw Refuse("BackendConfiguration.GroupDatabaseMode is neither 'single' nor 'multiple'.");

            var companies = ReadCompanies();
            var head = companies.FirstOrDefault(company => _group.IsHeadCompany(company.CompanyId))
                ?? throw Refuse($"the head company '{_group.HeadCompanyId}' does not exist. Create it with 'db seed-admin'.");
            if (!head.Enabled)
                {
                throw Refuse($"the head company '{head.CompanyId}' is disabled. Set IsGroupDeployment to false, start the host, " +
                    "enable the company in the operator console, and set it back to true.");
            }

            if (_group.DatabaseMode == GroupDatabaseMode.Single)
                RequireOneDatabase(companies, head);
            else
                RequireSeparateDatabases(companies);
            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        private IReadOnlyList<CompanySummary> ReadCompanies()
        {
            try
            {
                return _repositoryFactory.Create<ICompanyRepository>().GetCompanySummaries();
            }
            catch (DbException ex)
            {
                throw new InvalidOperationException(
                    Prefix + "its companies cannot be read. Check the common database and run 'db upgrade' if its tables are missing.", ex);
            }
        }

        private static void RequireOneDatabase(IReadOnlyList<CompanySummary> companies, CompanySummary head)
        {
            var elsewhere = companies.FirstOrDefault(company => !SameDatabase(company, head));
            if (elsewhere is not null)
            {
                throw Refuse($"GroupDatabaseMode is 'single' while the company '{elsewhere.CompanyId}' uses the database " +
                    $"'{elsewhere.CompanyDatabaseId}' and the head company '{head.CompanyId}' uses '{head.CompanyDatabaseId}'.");
            }
        }

        private static void RequireSeparateDatabases(IReadOnlyList<CompanySummary> companies)
        {
            var shared = companies.GroupBy(company => company.CompanyDatabaseId, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(sharing => sharing.Skip(1).Any());
            if (shared is not null)
            {
                throw Refuse($"GroupDatabaseMode is 'multiple' while the companies " +
                    $"{string.Join(", ", shared.Select(company => $"'{company.CompanyId}'"))} share the database '{shared.Key}'.");
            }
        }

        private static bool SameDatabase(CompanySummary left, CompanySummary right)
            => string.Equals(left.CompanyDatabaseId, right.CompanyDatabaseId, StringComparison.OrdinalIgnoreCase);

        private static InvalidOperationException Refuse(string reason) => new(Prefix + reason);
    }
}
