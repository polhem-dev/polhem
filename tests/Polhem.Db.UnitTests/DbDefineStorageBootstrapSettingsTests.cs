using System.ComponentModel;
using System.Data.Common;
using Polhem.Db.CacheNotify;
using Polhem.Db.Manager;
using Polhem.Db.Storage;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.Tests.Shared;

namespace Polhem.Db.UnitTests
{
    /// <summary>
    /// Round trips of <c>SystemSettings</c> and <c>DatabaseSettings</c> through <see cref="DbDefineStorage"/> on every
    /// database, and the change source it reports for them.
    /// </summary>
    /// <remarks>
    /// IMPORTANT: the storage here touches no cache-notify key. The shared test databases are polled by the test
    /// processes running beside this one, and a touched <c>DatabaseSettings:*</c> record would expire every cached
    /// <c>DatabaseSettings</c> of those processes, which then reload a file without the test databases.
    /// </remarks>
    public class DbDefineStorageBootstrapSettingsTests : IClassFixture<SharedDbFixture>
    {
        private readonly SharedDbFixture _fx;

        public DbDefineStorageBootstrapSettingsTests(SharedDbFixture fx) { _fx = fx; }

        private void RunRoundTrip(DatabaseType databaseType)
        {
            var storage = new DbDefineStorage(_fx.GetRequiredService<IDbConnectionManager>(), new SilentCacheNotify(),
                TestDbConventions.GetDatabaseId(databaseType));
            string language = "x-" + Guid.NewGuid().ToString("N")[..8];
            string connectionString = "Data Source=" + Guid.NewGuid().ToString("N") + ".db";

            var system = new SystemSettings();
            system.CommonConfiguration.DefaultLanguage = language;
            storage.SaveSystemSettings(system);
            var database = new DatabaseSettings();
            database.Items!.Add(new DatabaseItem { Id = "company_a", CategoryId = DbCategoryIds.Company, ConnectionString = connectionString });
            storage.SaveDatabaseSettings(database);

            Assert.Equal(language, storage.GetSystemSettings().CommonConfiguration.DefaultLanguage);
            Assert.Equal(connectionString, storage.GetDatabaseSettings().Items!["company_a"].ConnectionString);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("SQLite DbDefineStorage round-trips SystemSettings and DatabaseSettings")]
        public void RoundTrip_Sqlite() => RunRoundTrip(DatabaseType.SQLite);

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("SQL Server DbDefineStorage round-trips SystemSettings and DatabaseSettings")]
        public void RoundTrip_SqlServer() => RunRoundTrip(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("PostgreSQL DbDefineStorage round-trips SystemSettings and DatabaseSettings")]
        public void RoundTrip_PostgreSql() => RunRoundTrip(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("MySQL DbDefineStorage round-trips SystemSettings and DatabaseSettings")]
        public void RoundTrip_MySql() => RunRoundTrip(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("Oracle DbDefineStorage round-trips SystemSettings and DatabaseSettings")]
        public void RoundTrip_Oracle() => RunRoundTrip(DatabaseType.Oracle);

        [Fact]
        [DisplayName("As a settings storage, DbDefineStorage reports the notify key of each settings row")]
        public void SettingsStorageChangeSource_ReportsNotifyKeys()
        {
            ISettingsStorage storage = new DbDefineStorage(EmptyServiceProvider.Instance);

            Assert.Equal("SystemSettings:*", storage.GetChangeSource(DefineType.SystemSettings).NotifyKey);
            Assert.Equal("DatabaseSettings:*", storage.GetChangeSource(DefineType.DatabaseSettings).NotifyKey);
        }

        /// <summary>Writes nothing to the notify table.</summary>
        private sealed class SilentCacheNotify : ICacheNotifyService
        {
            public void Touch(string cacheKey, DbTransaction transaction, DatabaseType databaseType) { }

            public Task TouchAsync(string cacheKey, DbTransaction transaction, DatabaseType databaseType,
                CancellationToken cancellationToken = default) => Task.CompletedTask;
        }
    }
}
