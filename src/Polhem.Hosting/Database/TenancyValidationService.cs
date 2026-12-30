using System.Data.Common;
using System.Net.Sockets;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Polhem.Definition.Identity;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Hosting.Database
{
    /// <summary>
    /// Hosted service that checks, at startup, that a deployment set up to serve one organization has no more than one tenant.
    /// Registered by <c>AddPolhemFramework</c> right after <see cref="DatabaseSettingsValidationService"/>.
    /// </summary>
    /// <remarks>
    /// Several tenants stop the host, because the setting is wrong: no screen would show the tenants, and a new company would
    /// belong to none in particular. When the tenants cannot be read the host starts with a warning: the tables may not
    /// be upgraded yet or the database may be starting too, and what keeps the tenants apart does not depend on this check.
    /// </remarks>
    internal sealed class TenancyValidationService : IHostedService
    {
        private readonly DeploymentTenancy _tenancy;
        private readonly IRepositoryFactory _repositoryFactory;
        private readonly ILogger<TenancyValidationService> _logger;

        /// <summary>
        /// Initializes a new <see cref="TenancyValidationService"/>.
        /// </summary>
        /// <param name="tenancy">What the settings say.</param>
        /// <param name="repositoryFactory">Creates the repository that lists the tenants.</param>
        /// <param name="logger">Receives the warning when the tenants cannot be read.</param>
        public TenancyValidationService(DeploymentTenancy tenancy, IRepositoryFactory repositoryFactory, ILogger<TenancyValidationService> logger)
        {
            _tenancy = tenancy ?? throw new ArgumentNullException(nameof(tenancy));
            _repositoryFactory = repositoryFactory ?? throw new ArgumentNullException(nameof(repositoryFactory));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <inheritdoc/>
        /// <exception cref="InvalidOperationException">
        /// Thrown when there are several tenants, which stops the host from starting.
        /// </exception>
        public Task StartAsync(CancellationToken cancellationToken)
        {
            if (_tenancy.IsMultiTenant) { return Task.CompletedTask; }

            IReadOnlyList<TenantSummary> tenants;
            try
            {
                tenants = _repositoryFactory.Create<ITenantRepository>().GetTenants();
            }
            catch (Exception ex) when (ex is DbException or InvalidOperationException or KeyNotFoundException or NotSupportedException
                or ArgumentException or TimeoutException or SocketException)
            {
                _logger.LogWarning(ex, "The tenants (st_tenant) could not be read, so whether there are several was not checked. " +
                    "Run 'db upgrade' if the tables are not up to date.");
                return Task.CompletedTask;
            }

            if (tenants.Count <= 1) { return Task.CompletedTask; }

            string more = tenants.Count > 5 ? ", ..." : string.Empty;
            throw new InvalidOperationException(
                $"The deployment is set up for one organization (CommonConfiguration.IsMultiTenant is false), but st_tenant has {tenants.Count} " +
                $"tenants ({string.Join(", ", tenants.Take(5).Select(tenant => tenant.TenantId))}{more}). " +
                "Set IsMultiTenant to true in the system settings.");
        }

        /// <inheritdoc/>
        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
