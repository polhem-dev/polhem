using System.ComponentModel;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Repository.System;
using Polhem.Tests.Shared;

namespace Polhem.Repository.UnitTests
{
    /// <summary>
    /// Tests of <see cref="IdentityProviderRepository"/> and <see cref="OperatorIdentityRepository"/> on each provider.
    /// </summary>
    public class ExternalIdentityRepositoryTests : IClassFixture<SharedDbFixture>
    {
        private readonly SharedDbFixture _fx;
        public ExternalIdentityRepositoryTests(SharedDbFixture fx) { _fx = fx; }

        private IRepositoryContext Context(DatabaseType databaseType)
            => TestRepositoryContext.Create(_fx.GetRequiredService<IDbConnectionManager>(), router: new ProviderScopedRouter(databaseType));

        private void RunIdentities(DatabaseType databaseType)
        {
            var repo = new OperatorIdentityRepository(Context(databaseType), Guid.Empty, string.Empty);
            string issuer = $"https://{Guid.NewGuid():N}.example.com/";
            Guid first = Guid.NewGuid(), second = Guid.NewGuid();
            try
            {
                Assert.Null(repo.Find(issuer, "abc"));
                var link = repo.Link(first, issuer, "abc", "Pat");
                Assert.Equal((first, issuer, "Pat"), (link.OperatorRowId, link.Issuer, link.DisplayName));

                // Subjects are compared exactly, whatever the collation: the other case is another person.
                Assert.Null(repo.Find(issuer, "ABC"));
                Assert.Equal(second, repo.Link(second, issuer, "ABC", string.Empty).OperatorRowId);
                Assert.Equal(first, repo.Find(issuer, "abc")!.OperatorRowId);
                Assert.Empty(repo.Find(issuer, "ABC")!.DisplayName);

                // An identity that is linked stays with its account.
                Assert.Equal(first, repo.Link(second, issuer, "abc", "Other").OperatorRowId);

                Assert.Equal(2, repo.CountByIssuer(issuer));
                Assert.Equal(2, repo.CountByIssuer(issuer.TrimEnd('/')));
                Assert.Equal(link.RowId, Assert.Single(repo.GetByOperator(first)).RowId);

                Assert.True(repo.RecordLogin(link.RowId));
                Assert.False(repo.Unlink(second, link.RowId));
                Assert.True(repo.Unlink(first, link.RowId));
                Assert.False(repo.RecordLogin(link.RowId));
                Assert.Equal(0, repo.UnlinkAll(first));
                Assert.Equal(1, repo.UnlinkAll(second));
            }
            finally
            {
                repo.UnlinkAll(first);
                repo.UnlinkAll(second);
            }
        }

        private void RunProviders(DatabaseType databaseType)
        {
            var repo = new IdentityProviderRepository(Context(databaseType), Guid.Empty, string.Empty);
            string id = "r" + Guid.NewGuid().ToString("N")[..16];
            IdentityProviderInfo Info(string clientId, string secret, bool enabled = true) => new()
            {
                ProviderId = id, ProviderName = "Corp", Kind = IdentityProviderKind.MicrosoftEntra, Issuer = "https://login.example.com",
                ClientId = clientId, ProtectedClientSecret = secret, Enabled = enabled,
                ClientAuthentication = IdentityProviderClientAuthentication.Basic,
            };
            IdentityProviderInfo Read() => repo.GetAll().Single(provider => provider.ProviderId == id);
            try
            {
                var original = Info("one", "enc:1");
                repo.Insert(original);
                var read = Read();
                Assert.Equivalent(original, read, strict: true);

                Assert.True(repo.Update(Info("two", "enc:2"), read));
                // Made from settings that are no longer stored: the address of one save is never combined with the secret of another.
                Assert.False(repo.Update(Info("three", "enc:3"), read));
                Assert.Equal(("two", "enc:2"), (Read().ClientId, Read().ProtectedClientSecret));

                Assert.True(repo.SetEnabled(id, false));
                Assert.False(Read().Enabled);
                Assert.False(repo.SetEnabled("nobody", true));
            }
            finally
            {
                _fx.NewDbAccess(TestDbConventions.GetDatabaseId(databaseType, DbCategoryIds.Common)).Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    $"DELETE FROM {databaseType.QuoteIdentifier("st_identity_provider")} WHERE {databaseType.QuoteIdentifier("sys_id")} = {{0}}", id));
            }
        }

        [Fact]
        [DisplayName("The identity key depends on where the issuer ends and the subject starts")]
        public void ComputeIdentityKey_ShiftedBoundary_Differs()
        {
            Assert.NotEqual(OperatorIdentityRepository.ComputeIdentityKey("https://a", "bc"), OperatorIdentityRepository.ComputeIdentityKey("https://ab", "c"));
            Assert.Equal(64, OperatorIdentityRepository.ComputeIdentityKey("https://a", "bc").Length);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An identity is linked once, found exactly, counted by issuer and unlinked only by its owner (SQL Server)")]
        public void Identities_SQLServer() => RunIdentities(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("An identity is linked once, found exactly, counted by issuer and unlinked only by its owner (PostgreSQL)")]
        public void Identities_PostgreSQL() => RunIdentities(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("An identity is linked once, found exactly, counted by issuer and unlinked only by its owner (SQLite)")]
        public void Identities_SQLite() => RunIdentities(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("An identity is linked once, found exactly, counted by issuer and unlinked only by its owner (MySQL)")]
        public void Identities_MySQL() => RunIdentities(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("An identity is linked once, found exactly, counted by issuer and unlinked only by its owner (Oracle)")]
        public void Identities_Oracle() => RunIdentities(DatabaseType.Oracle);

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A provider is stored, changed only from its current settings, and disabled (SQL Server)")]
        public void Providers_SQLServer() => RunProviders(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("A provider is stored, changed only from its current settings, and disabled (PostgreSQL)")]
        public void Providers_PostgreSQL() => RunProviders(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A provider is stored, changed only from its current settings, and disabled (SQLite)")]
        public void Providers_SQLite() => RunProviders(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("A provider is stored, changed only from its current settings, and disabled (MySQL)")]
        public void Providers_MySQL() => RunProviders(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("A provider is stored, changed only from its current settings, and disabled (Oracle)")]
        public void Providers_Oracle() => RunProviders(DatabaseType.Oracle);
    }
}
