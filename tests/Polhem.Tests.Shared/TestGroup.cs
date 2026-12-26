using Microsoft.Extensions.DependencyInjection;
using Polhem.Business.Session;
using Polhem.Db;
using Polhem.Db.CacheNotify;
using Polhem.Db.Manager;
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
        /// <param name="mode">Where the companies keep their data; <see cref="GroupDatabaseMode.None"/> is no group.</param>
        public static GroupDeployment Deployment(string headCompanyId, GroupDatabaseMode mode)
        {
            var settings = new SystemSettings();
            settings.CommonConfiguration.IsGroupDeployment = mode != GroupDatabaseMode.None;
            settings.BackendConfiguration.HeadCompanyId = headCompanyId;
            settings.BackendConfiguration.GroupDatabaseMode = mode;
            return new GroupDeployment(settings);
        }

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
