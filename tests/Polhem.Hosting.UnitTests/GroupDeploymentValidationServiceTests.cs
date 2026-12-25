using System.ComponentModel;
using System.Data.Common;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Hosting.Database;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.Form;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Hosting.UnitTests
{
    /// <summary>
    /// The host of a company group does not start when its settings do not match its companies.
    /// </summary>
    public class GroupDeploymentValidationServiceTests
    {
        private static CompanySummary Company(string id, string databaseId = "main", bool enabled = true)
            => new() { CompanyId = id, CompanyName = id, CompanyDatabaseId = databaseId, Enabled = enabled };

        private static async Task<string?> StartAsync(string headCompanyId, GroupDatabaseMode mode, params CompanySummary[] companies)
        {
            var settings = new SystemSettings();
            settings.CommonConfiguration.IsGroupDeployment = true;
            settings.BackendConfiguration.HeadCompanyId = headCompanyId;
            settings.BackendConfiguration.GroupDatabaseMode = mode;
            var service = new GroupDeploymentValidationService(new GroupDeployment(settings), new StubCompanies(companies));

            var exception = await Record.ExceptionAsync(() => service.StartAsync(CancellationToken.None));

            return exception is null ? null : Assert.IsType<InvalidOperationException>(exception).Message;
        }

        [Fact]
        [DisplayName("A deployment that is not a group starts without reading the companies, whatever the other two settings say")]
        public async Task StartAsync_NotGroup_ReadsNothing()
        {
            var settings = new SystemSettings();
            settings.BackendConfiguration.HeadCompanyId = "missing";
            var service = new GroupDeploymentValidationService(new GroupDeployment(settings), new StubCompanies(null));

            Assert.Null(await Record.ExceptionAsync(() => service.StartAsync(CancellationToken.None)));
        }

        [Fact]
        [DisplayName("A group whose companies match its settings starts in either database mode")]
        public async Task StartAsync_MatchingGroup_Starts()
        {
            Assert.Null(await StartAsync("HQ", GroupDatabaseMode.Single, Company("hq"), Company("sub", "MAIN")));
            Assert.Null(await StartAsync("hq", GroupDatabaseMode.Multiple, Company("hq"), Company("sub", "east")));
        }

        [Fact]
        [DisplayName("A group without a head company or a database mode setting does not start and names the setting")]
        public async Task StartAsync_MissingSetting_Throws()
        {
            Assert.Contains("HeadCompanyId", await StartAsync("", GroupDatabaseMode.Single, Company("hq")), StringComparison.Ordinal);
            Assert.Contains("GroupDatabaseMode", await StartAsync("hq", GroupDatabaseMode.None, Company("hq")), StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A group whose head company does not exist or is disabled does not start")]
        public async Task StartAsync_NoUsableHeadCompany_Throws()
        {
            Assert.Contains("'hq' does not exist", await StartAsync("hq", GroupDatabaseMode.Single, Company("sub")), StringComparison.Ordinal);
            Assert.Contains("'hq' is disabled", await StartAsync("hq", GroupDatabaseMode.Single, Company("hq", enabled: false)), StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A group with one database does not start when a company uses another, a disabled one included")]
        public async Task StartAsync_SingleWithSecondDatabase_Throws()
        {
            var message = await StartAsync("hq", GroupDatabaseMode.Single, Company("hq"), Company("sub", "east", enabled: false));

            Assert.Contains("'sub'", message, StringComparison.Ordinal);
            Assert.Contains("'east'", message, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A group with a database per company does not start when two companies share one")]
        public async Task StartAsync_MultipleWithSharedDatabase_Throws()
        {
            var message = await StartAsync("hq", GroupDatabaseMode.Multiple, Company("hq"), Company("a", "east"), Company("b", "East"));

            Assert.Contains("'a', 'b'", message, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A group whose companies cannot be read does not start, and the message says what to check")]
        public async Task StartAsync_DatabaseFails_Throws()
        {
            var settings = new SystemSettings();
            settings.CommonConfiguration.IsGroupDeployment = true;
            settings.BackendConfiguration.HeadCompanyId = "hq";
            settings.BackendConfiguration.GroupDatabaseMode = GroupDatabaseMode.Single;
            var service = new GroupDeploymentValidationService(new GroupDeployment(settings), new StubCompanies(null, new StubDbException()));

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.StartAsync(CancellationToken.None));

            Assert.Contains("db upgrade", ex.Message, StringComparison.Ordinal);
            Assert.IsType<StubDbException>(ex.InnerException);
        }

        private sealed class StubDbException : DbException;

        private sealed class StubCompanies(IReadOnlyList<CompanySummary>? companies, Exception? failure = null) : IRepositoryFactory, ICompanyRepository
        {
            public T Create<T>(Guid accessToken = default) where T : class => (T)(object)this;
            public IReadOnlyList<CompanySummary> GetCompanySummaries()
                => companies ?? throw failure ?? new InvalidOperationException("The companies must not be read.");

            public T CreateFormRepository<T>(Guid accessToken, string progId) where T : class, IDataFormRepository
                => throw new NotSupportedException();
            public T CreateFormRepository<T>(Guid accessToken, string progId, SessionCompanyScope companyScope)
                where T : class, IDataFormRepository => throw new NotSupportedException();
            public CompanyInfo? GetById(string companyId) => throw new NotSupportedException();
            public IReadOnlyList<CompanyDatabase> GetCompanyDatabases(string databaseId) => throw new NotSupportedException();
            public IReadOnlyList<CompanyListItem> GetCompanies() => throw new NotSupportedException();
            public bool SetName(string companyId, string companyName) => throw new NotSupportedException();
            public bool SetEnabled(string companyId, bool enabled) => throw new NotSupportedException();
        }
    }
}
