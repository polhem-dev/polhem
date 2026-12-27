using Microsoft.Extensions.DependencyInjection;
using Polhem.Business.Session;
using Polhem.Db;
using Polhem.Db.CacheNotify;
using Polhem.Db.Manager;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Factories;
using Polhem.Repository.Abstractions;

namespace Polhem.Tests.Shared
{
    /// <summary>
    /// A deployment that is a company group, for tests whose fixture is not one.
    /// </summary>
    public static class TestGroup
    {
        /// <summary>
        /// Builds the group settings a server would read from its <c>SystemSettings.xml</c>.
        /// </summary>
        /// <param name="headCompanyId">The head company.</param>
        /// <param name="isGroup">Whether the deployment is a group; <c>false</c> leaves the head company without effect.</param>
        public static GroupDeployment Deployment(string headCompanyId, bool isGroup = true)
        {
            var settings = new SystemSettings();
            settings.CommonConfiguration.IsGroupDeployment = isGroup;
            settings.BackendConfiguration.HeadCompanyId = headCompanyId;
            return new GroupDeployment(settings);
        }

        /// <summary>
        /// Waits until no other test, in this process or another, changes grants with a head company in the same database.
        /// </summary>
        /// <param name="headDatabase">The provider whose company database holds the head company.</param>
        /// <returns>What to dispose when the test is over.</returns>
        /// <remarks>
        /// A deployment has one head company, whose row the changes of grants lock in turn. Tests bring one each, so two of them
        /// lock different rows of <c>st_user</c>, and on SQL Server the login id check of each can then wait for the other's.
        /// </remarks>
        public static IDisposable HoldDatabase(DatabaseType headDatabase)
            => CrossProcessLock.Acquire($"polhem-test-group-{headDatabase}.lock", TimeSpan.FromMinutes(2));

        /// <summary>
        /// Builds the service overrides that make the fixture's server run as a group: the group settings, the
        /// repositories that read them, and the sign-in that uses those.
        /// </summary>
        /// <param name="fixture">The fixture.</param>
        /// <param name="group">The group settings.</param>
        public static (Type ServiceType, object? Instance)[] Overrides(PolhemTestFixture fixture, GroupDeployment group)
        {
            ArgumentNullException.ThrowIfNull(fixture);
            var services = new TestOverrideServiceProvider(fixture.Provider, (typeof(GroupDeployment), group));
            var repositories = new RepositoryFactory(services,
                fixture.GetRequiredService<IDefineAccess>(),
                fixture.GetRequiredService<IDbAccessFactory>(),
                fixture.GetRequiredService<IDbConnectionManager>(),
                fixture.GetRequiredService<IRepositoryDatabaseRouter>(),
                fixture.GetRequiredService<IRepositoryTypeResolver>(),
                fixture.GetService<ICacheNotifyService>());
            var binder = ActivatorUtilities.CreateInstance<SessionCompanyBinder>(new TestOverrideServiceProvider(services, (typeof(IRepositoryFactory), repositories)));
            return [(typeof(GroupDeployment), group), (typeof(IRepositoryFactory), repositories), (typeof(SessionCompanyBinder), binder)];
        }
    }
}
