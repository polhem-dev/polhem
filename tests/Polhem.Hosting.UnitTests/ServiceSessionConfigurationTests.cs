using System.ComponentModel;
using Microsoft.Extensions.Configuration;
using Polhem.Business.Security;
using Polhem.Hosting.DependencyInjection;

namespace Polhem.Hosting.UnitTests
{
    /// <summary>
    /// Tests for reading the <c>Polhem:ServiceSessions</c> section.
    /// </summary>
    public sealed class ServiceSessionConfigurationTests
    {
        private static IConfiguration Configuration(params (string Key, string Value)[] values)
            => new ConfigurationBuilder()
                .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
                .Build();

        [Fact]
        [DisplayName("No ServiceSessions section lists no account")]
        public void Resolve_NoSection_ReturnsEmpty()
            => Assert.Empty(ServiceSessionConfiguration.Resolve(Configuration()));

        [Fact]
        [DisplayName("The ServiceSessions section gives one account per entry")]
        public void Resolve_Entries_ReturnsAccounts()
        {
            var accounts = ServiceSessionConfiguration.Resolve(Configuration(
                ("Polhem:ServiceSessions:0:CompanyId", "c001"),
                ("Polhem:ServiceSessions:0:UserId", "batch"),
                ("Polhem:ServiceSessions:1:CompanyId", "c002"),
                ("Polhem:ServiceSessions:1:UserId", "import")));

            Assert.Equal([new ServiceSessionAccount("c001", "batch"), new ServiceSessionAccount("c002", "import")], accounts);
        }

        [Theory]
        [InlineData("c-001", "batch")]
        [InlineData("c001", "batch ")]
        [DisplayName("An entry that could never match names the entry when it is refused")]
        public void Resolve_InvalidEntry_ThrowsNamingEntry(string companyId, string userId)
        {
            var ex = Assert.Throws<InvalidOperationException>(() => ServiceSessionConfiguration.Resolve(Configuration(
                ("Polhem:ServiceSessions:0:CompanyId", companyId),
                ("Polhem:ServiceSessions:0:UserId", userId))));
            Assert.Contains("Polhem:ServiceSessions:0", ex.Message, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("The framework options list no account by default")]
        public void PolhemFrameworkOptions_Default_ListsNoAccount()
            => Assert.Empty(new PolhemFrameworkOptions().ServiceSessionAccounts);

        [Theory]
        [InlineData("Polhem:ServiceSessions:0:CompanyId")]
        [InlineData("Polhem:ServiceSessions:0:UserId")]
        [InlineData("Polhem:ServiceSessions:0")]
        [InlineData("Polhem:ServiceSessions")]
        [DisplayName("An entry without both values, or a section that is not an array, is refused")]
        public void Resolve_Incomplete_Throws(string key)
            => Assert.Throws<InvalidOperationException>(() => ServiceSessionConfiguration.Resolve(Configuration((key, "x"))));
    }
}
