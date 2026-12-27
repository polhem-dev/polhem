using System.Data.Common;
using Microsoft.Extensions.Hosting;
using Polhem.Definition.Identity;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Hosting.Database
{
    /// <summary>
    /// Hosted service that checks, at startup, that the head company a group deployment names exists and is
    /// enabled. Registered by <c>AddPolhemFramework</c> right after
    /// <see cref="DatabaseSettingsValidationService"/>.
    /// </summary>
    /// <remarks>
    /// A mismatch stops the host with the reason, because running on would treat no company, or the wrong one, as the
    /// head company. The companies may share databases or not, in any mix. A deployment that is not a group is not checked and reads no database here.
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

            var companies = ReadCompanies();
            var head = companies.FirstOrDefault(company => _group.IsHeadCompany(company.CompanyId))
                ?? throw Refuse($"the head company '{_group.HeadCompanyId}' does not exist. Create it with 'db seed-admin'.");
            if (!head.Enabled)
            {
                throw Refuse($"the head company '{head.CompanyId}' is disabled. Set IsGroupDeployment to false, start the host, " +
                    "enable the company in the operator console, and set it back to true.");
            }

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

        private static InvalidOperationException Refuse(string reason) => new(Prefix + reason);
    }
}
