using System.ComponentModel;
using Microsoft.Extensions.Logging.Abstractions;
using Polhem.Definition.Identity;
using Polhem.Hosting.Database;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.Form;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Hosting.UnitTests
{
    /// <summary>
    /// When <see cref="TenancyValidationService"/> stops a starting host.
    /// </summary>
    public class TenancyValidationServiceTests
    {
        private static Exception? Start(bool isMultiTenant, Func<IReadOnlyList<TenantSummary>> tenants)
            => Record.Exception(() => new TenancyValidationService(new DeploymentTenancy(isMultiTenant), new Factory(tenants),
                NullLogger<TenancyValidationService>.Instance).StartAsync(CancellationToken.None).GetAwaiter().GetResult());

        [Theory]
        [InlineData(false, 0, true)]
        [InlineData(false, 1, true)]
        [InlineData(false, 2, false)]
        [InlineData(true, 2, true)]
        [DisplayName("Several tenants stop the host of a deployment set up for one organization, and no other")]
        public void StartAsync_ChecksTenantCount(bool isMultiTenant, int count, bool starts)
        {
            var error = Start(isMultiTenant, () => [.. Enumerable.Range(1, count).Select(n => new TenantSummary { TenantId = "t" + n })]);

            if (starts) { Assert.Null(error); }
            else { Assert.Contains("IsMultiTenant", Assert.IsType<InvalidOperationException>(error).Message, StringComparison.Ordinal); }
        }

        [Fact]
        [DisplayName("Tenants that cannot be read do not stop the host")]
        public void StartAsync_Unreadable_Starts()
            => Assert.Null(Start(false, () => throw new TimeoutException("starting")));

        private sealed class Factory(Func<IReadOnlyList<TenantSummary>> tenants) : IRepositoryFactory
        {
            public T Create<T>(Guid accessToken = default) where T : class => (T)(object)new Tenants(tenants);
            public T CreateFormRepository<T>(Guid accessToken, string progId) where T : class, IDataFormRepository => throw new NotSupportedException();
            public T CreateFormRepository<T>(Guid accessToken, string progId, SessionCompanyScope companyScope) where T : class, IDataFormRepository
                => throw new NotSupportedException();
        }

        private sealed class Tenants(Func<IReadOnlyList<TenantSummary>> tenants) : ITenantRepository
        {
            public IReadOnlyList<TenantSummary> GetTenants() => tenants();
            public bool AddTenant(string tenantId, string tenantName) => throw new NotSupportedException();
            public string EnsureOnlyTenant() => throw new NotSupportedException();
            public bool SetName(string tenantId, string tenantName) => throw new NotSupportedException();
            public TenantChangeOutcome SetHeadCompany(string tenantId, string headCompanyId) => throw new NotSupportedException();
            public TenantChangeOutcome SetCompanyTenant(string companyId, string tenantId) => throw new NotSupportedException();
            public TenantAssignmentResult AssignTenants(TenantAssignmentRequest request) => throw new NotSupportedException();
        }
    }
}
