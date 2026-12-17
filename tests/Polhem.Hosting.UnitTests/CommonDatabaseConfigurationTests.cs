using System.ComponentModel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Polhem.Definition.Database;
using Polhem.Hosting.DependencyInjection;

namespace Polhem.Hosting.UnitTests
{
    /// <summary>
    /// Tests for reading the <c>Polhem:CommonDatabase</c> and <c>Polhem:Security</c> sections.
    /// </summary>
    public sealed class CommonDatabaseConfigurationTests
    {
        private static IConfiguration Configuration(params (string Key, string Value)[] values)
            => new ConfigurationBuilder()
                .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
                .Build();

        [Fact]
        [DisplayName("No CommonDatabase section means the host reads its settings from the definition folder")]
        public void ResolveDatabase_NoSection_ReturnsNull()
            => Assert.Null(CommonDatabaseConfiguration.ResolveDatabase(Configuration()));

        [Fact]
        [DisplayName("The CommonDatabase section gives the database type, case-insensitively, and the connection string")]
        public void ResolveDatabase_BothKeys_ReturnsConnection()
        {
            var options = CommonDatabaseConfiguration.ResolveDatabase(Configuration(
                ("Polhem:CommonDatabase:DatabaseType", "postgresql"),
                ("Polhem:CommonDatabase:ConnectionString", "Host=db;Database=common")));

            Assert.NotNull(options);
            Assert.Equal(DatabaseType.PostgreSQL, options.DatabaseType);
            Assert.Equal("Host=db;Database=common", options.ConnectionString);
        }

        [Theory]
        [InlineData("Polhem:CommonDatabase:DatabaseType", "SQLite")]
        [InlineData("Polhem:CommonDatabase:ConnectionString", "Data Source=common.db")]
        [DisplayName("A CommonDatabase section with only one of its keys is refused")]
        public void ResolveDatabase_OneKey_Throws(string key, string value)
            => Assert.Throws<InvalidOperationException>(() => CommonDatabaseConfiguration.ResolveDatabase(Configuration((key, value))));

        [Theory]
        [InlineData("Access")]
        [InlineData("1")]
        [DisplayName("A database type that is not a name of DatabaseType is refused")]
        public void ResolveDatabase_UnknownType_Throws(string type)
        {
            var ex = Assert.Throws<InvalidOperationException>(() => CommonDatabaseConfiguration.ResolveDatabase(Configuration(
                ("Polhem:CommonDatabase:DatabaseType", type),
                ("Polhem:CommonDatabase:ConnectionString", "Data Source=common.db"))));
            Assert.Contains(type, ex.Message, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("No Security section returns null")]
        public void ResolveSecurity_NoSection_ReturnsNull()
            => Assert.Null(CommonDatabaseConfiguration.ResolveSecurity(Configuration()));

        [Fact]
        [DisplayName("The Security section takes the allowed namespaces as an array and joins them with '|'")]
        public void ResolveSecurity_Array_JoinsNamespaces()
        {
            var options = CommonDatabaseConfiguration.ResolveSecurity(Configuration(
                ("Polhem:Security:IsDebugMode", "true"),
                ("Polhem:Security:AllowedTypeNamespaces:0", "Contoso.Models"),
                ("Polhem:Security:AllowedTypeNamespaces:1", "Contoso.Shared")));

            Assert.NotNull(options);
            Assert.True(options.IsDebugMode);
            Assert.Equal("Contoso.Models|Contoso.Shared", options.AllowedTypeNamespaces);
        }

        [Fact]
        [DisplayName("The Security section also takes the allowed namespaces as one '|'-separated string")]
        public void ResolveSecurity_SingleString_KeepsIt()
        {
            var options = CommonDatabaseConfiguration.ResolveSecurity(Configuration(
                ("Polhem:Security:AllowedTypeNamespaces", "Contoso.Models|Contoso.Shared")));

            Assert.NotNull(options);
            Assert.False(options.IsDebugMode);
            Assert.Equal("Contoso.Models|Contoso.Shared", options.AllowedTypeNamespaces);
        }

        [Fact]
        [DisplayName("An IsDebugMode that is not true or false is refused")]
        public void ResolveSecurity_InvalidDebugMode_Throws()
            => Assert.Throws<InvalidOperationException>(() => CommonDatabaseConfiguration.ResolveSecurity(Configuration(
                ("Polhem:Security:IsDebugMode", "yes"))));

        [Fact]
        [DisplayName("AddPolhemBackend refuses a Security section without a common database")]
        public void AddPolhemBackend_SecurityWithoutCommonDatabase_Throws()
        {
            var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
            builder.Configuration["Polhem:Security:IsDebugMode"] = "true";

            var ex = Assert.Throws<InvalidOperationException>(() => builder.AddPolhemBackend());
            Assert.Contains("SystemSettings.xml", ex.Message, StringComparison.Ordinal);
        }
    }
}
