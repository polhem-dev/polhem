using System.ComponentModel;
using Polhem.Db.Manager;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Repository.System;
using Polhem.Tests.Shared;

namespace Polhem.Repository.UnitTests
{
    /// <summary>
    /// Tests of <see cref="SessionRepository.DeleteOperatorSessions"/> on each provider: disabling an operator removes the
    /// seeds of its sessions and no other.
    /// </summary>
    public class SessionRepositoryOperatorTests : IClassFixture<SharedDbFixture>
    {
        private readonly SharedDbFixture _fx;
        public SessionRepositoryOperatorTests(SharedDbFixture fx) { _fx = fx; }

        private SessionRepository CreateRepo(DatabaseType databaseType)
            => new SessionRepository(
                TestRepositoryContext.Create(
                    _fx.GetRequiredService<IDbConnectionManager>(),
                    router: new ProviderScopedRouter(databaseType)),
                Guid.Empty,
                string.Empty);

        private static SessionUser CreateSeed(Guid operatorRowId, string? companyId = null) => new()
        {
            AccessToken = Guid.NewGuid(),
            UserId = "ops01",
            UserName = "Ops",
            EndTime = DateTime.UtcNow.AddHours(1),
            CompanyId = companyId,
            OperatorRowId = operatorRowId,
            OperatorStamp = operatorRowId == Guid.Empty ? string.Empty : "stamp",
        };

        private void RunDelete(DatabaseType databaseType)
        {
            var repo = CreateRepo(databaseType);
            var target = Guid.NewGuid();
            var other = Guid.NewGuid();
            var first = CreateSeed(target);
            var second = CreateSeed(target);
            var otherOperator = CreateSeed(other);
            var company = CreateSeed(Guid.Empty, companyId: "C001");
            var kept = CreateSeed(target);
            kept.OperatorStamp = "newstamp";
            foreach (var seed in new[] { first, second, otherOperator, company, kept }) { repo.InsertSession(seed); }
            try
            {
                Assert.Equal(target, repo.GetSession(first.AccessToken)!.OperatorRowId);
                Assert.Equal("stamp", repo.GetSession(first.AccessToken)!.OperatorStamp);

                Assert.Equal(2, repo.DeleteOperatorSessions(target, "stamp", _ => { }));

                Assert.Null(repo.GetSession(first.AccessToken));
                Assert.Null(repo.GetSession(second.AccessToken));
                Assert.Equal(other, repo.GetSession(otherOperator.AccessToken)!.OperatorRowId);
                Assert.Equal(Guid.Empty, repo.GetSession(company.AccessToken)!.OperatorRowId);
                Assert.Equal("newstamp", repo.GetSession(kept.AccessToken)!.OperatorStamp);
                Assert.Equal(1, repo.DeleteOperatorSessions(target, string.Empty, _ => { }));
                Assert.Null(repo.GetSession(kept.AccessToken));
                Assert.Equal(0, repo.DeleteOperatorSessions(Guid.Empty, string.Empty, _ => { }));
            }
            finally
            {
                foreach (var seed in new[] { first, second, otherOperator, company, kept }) { repo.DeleteSession(seed.AccessToken); }
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("DeleteOperatorSessions removes only the seeds of that operator, except those with the kept stamp (SQL Server)")]
        public void DeleteOperatorSessions_SqlServer() => RunDelete(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("DeleteOperatorSessions removes only the seeds of that operator, except those with the kept stamp (PostgreSQL)")]
        public void DeleteOperatorSessions_PostgreSql() => RunDelete(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("DeleteOperatorSessions removes only the seeds of that operator, except those with the kept stamp (SQLite)")]
        public void DeleteOperatorSessions_Sqlite() => RunDelete(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("DeleteOperatorSessions removes only the seeds of that operator, except those with the kept stamp (MySQL)")]
        public void DeleteOperatorSessions_MySql() => RunDelete(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("DeleteOperatorSessions removes only the seeds of that operator, except those with the kept stamp (Oracle)")]
        public void DeleteOperatorSessions_Oracle() => RunDelete(DatabaseType.Oracle);

        private void RunDeleteOther(DatabaseType databaseType)
        {
            var repo = CreateRepo(databaseType);
            var target = Guid.NewGuid();
            SessionUser kept = CreateSeed(target), ended = CreateSeed(target), other = CreateSeed(Guid.NewGuid());
            foreach (var seed in new[] { kept, ended, other }) { repo.InsertSession(seed); }
            try
            {
                Assert.Equal(1, repo.DeleteOtherOperatorSessions(target, kept.AccessToken, _ => { }));

                Assert.NotNull(repo.GetSession(kept.AccessToken));
                Assert.Null(repo.GetSession(ended.AccessToken));
                Assert.NotNull(repo.GetSession(other.AccessToken));
                Assert.Equal(0, repo.DeleteOtherOperatorSessions(Guid.Empty, kept.AccessToken, _ => { }));
            }
            finally
            {
                foreach (var seed in new[] { kept, ended, other }) { repo.DeleteSession(seed.AccessToken); }
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("DeleteOtherOperatorSessions keeps the given session and other operators' sessions (SQL Server)")]
        public void DeleteOtherOperatorSessions_SQLServer() => RunDeleteOther(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("DeleteOtherOperatorSessions keeps the given session and other operators' sessions (PostgreSQL)")]
        public void DeleteOtherOperatorSessions_PostgreSQL() => RunDeleteOther(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("DeleteOtherOperatorSessions keeps the given session and other operators' sessions (SQLite)")]
        public void DeleteOtherOperatorSessions_SQLite() => RunDeleteOther(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("DeleteOtherOperatorSessions keeps the given session and other operators' sessions (MySQL)")]
        public void DeleteOtherOperatorSessions_MySQL() => RunDeleteOther(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("DeleteOtherOperatorSessions keeps the given session and other operators' sessions (Oracle)")]
        public void DeleteOtherOperatorSessions_Oracle() => RunDeleteOther(DatabaseType.Oracle);
    }
}
