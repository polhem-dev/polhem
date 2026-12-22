using System.ComponentModel;
using Polhem.Core.Security;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Repository.Abstractions.System;
using Polhem.Repository.System;
using Polhem.Tests.Shared;

namespace Polhem.Repository.UnitTests
{
    /// <summary>
    /// Read/write tests for <see cref="OperatorRepository"/> on each provider: the account lifecycle that the
    /// deployment operator commands and <c>OperatorLogin</c> rely on.
    /// </summary>
    /// <remarks>
    /// Each test uses a unique operator id and deletes it in finally, because the physical database is shared by several
    /// test processes running in parallel.
    /// </remarks>
    public class OperatorRepositoryTests : IClassFixture<SharedDbFixture>
    {
        private readonly SharedDbFixture _fx;
        public OperatorRepositoryTests(SharedDbFixture fx) { _fx = fx; }

        private OperatorRepository CreateRepo(DatabaseType databaseType)
            => new OperatorRepository(
                TestRepositoryContext.Create(
                    _fx.GetRequiredService<IDbConnectionManager>(),
                    router: new ProviderScopedRouter(databaseType)),
                Guid.Empty,
                string.Empty);

        // st_operator.sys_id is 20 characters wide.
        private static string NewOperatorId() => "op" + Guid.NewGuid().ToString("N")[..16];

        private void DeleteOperator(DatabaseType databaseType, string operatorId)
        {
            string sql = $"DELETE FROM {databaseType.QuoteIdentifier("st_operator")} " +
                         $"WHERE {databaseType.QuoteIdentifier("sys_id")} = {{0}}";
            _fx.NewDbAccess(TestDbConventions.GetDatabaseId(databaseType, DbCategoryIds.Common))
                .Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, operatorId));
        }

        #region Insert, verify, disable, reset and change

        private void RunLifecycle(DatabaseType databaseType)
        {
            var repo = CreateRepo(databaseType);
            string operatorId = NewOperatorId();
            try
            {
                var rowId = repo.Insert(operatorId, "Ops One", PasswordHasher.HashPassword("first-password"));
                Assert.NotEqual(Guid.Empty, rowId);

                var row = repo.FindById(operatorId);
                Assert.NotNull(row);
                Assert.Equal(rowId, row!.RowId);
                Assert.Equal("Ops One", row.OperatorName);
                Assert.True(row.Enabled);
                Assert.Equal(rowId, repo.FindByRowId(rowId)!.RowId);
                Assert.True(repo.VerifyPassword(rowId, "first-password", out string firstStamp));
                Assert.NotEmpty(firstStamp);
                Assert.Equal(firstStamp, row.SessionStamp);
                Assert.False(repo.VerifyPassword(rowId, "wrong-password", out _));
                Assert.Equal(UserLocale.Empty, repo.GetLocale(rowId));

                // A second account with the same id is refused, not added.
                Assert.Equal(Guid.Empty, repo.Insert(operatorId, "Other", PasswordHasher.HashPassword("x-password")));

                Assert.Equal(rowId, repo.Disable(operatorId));
                Assert.False(repo.FindById(operatorId)!.Enabled);
                // A disabled account cannot change its own password.
                Assert.False(repo.ChangePassword(rowId, firstStamp, PasswordHasher.HashPassword("second-password")));

                Assert.Equal(rowId, repo.ResetPassword(operatorId, PasswordHasher.HashPassword("third-password")));
                Assert.True(repo.FindById(operatorId)!.Enabled);
                Assert.True(repo.VerifyPassword(rowId, "third-password", out string thirdStamp));
                Assert.NotEqual(firstStamp, thirdStamp);
                Assert.False(repo.VerifyPassword(rowId, "first-password", out _));

                // A change whose current password was verified before the reset does not overwrite the reset.
                Assert.False(repo.ChangePassword(rowId, firstStamp, PasswordHasher.HashPassword("second-password")));
                Assert.True(repo.VerifyPassword(rowId, "third-password", out _));

                Assert.True(repo.ChangePassword(rowId, thirdStamp, PasswordHasher.HashPassword("fourth-password")));
                Assert.True(repo.VerifyPassword(rowId, "fourth-password", out _));
            }
            finally
            {
                DeleteOperator(databaseType, operatorId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An operator account is added, verified, disabled, reset and changed (SQL Server)")]
        public void Lifecycle_SqlServer() => RunLifecycle(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("An operator account is added, verified, disabled, reset and changed (PostgreSQL)")]
        public void Lifecycle_PostgreSql() => RunLifecycle(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("An operator account is added, verified, disabled, reset and changed (SQLite)")]
        public void Lifecycle_Sqlite() => RunLifecycle(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("An operator account is added, verified, disabled, reset and changed (MySQL)")]
        public void Lifecycle_MySql() => RunLifecycle(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("An operator account is added, verified, disabled, reset and changed (Oracle)")]
        public void Lifecycle_Oracle() => RunLifecycle(DatabaseType.Oracle);

        #endregion

        #region Unknown accounts

        private void RunUnknown(DatabaseType databaseType)
        {
            var repo = CreateRepo(databaseType);
            string operatorId = NewOperatorId();

            Assert.Null(repo.FindById(operatorId));
            Assert.Null(repo.FindByRowId(Guid.NewGuid()));
            Assert.False(repo.VerifyPassword(Guid.NewGuid(), "any-password", out _));
            Assert.Equal(Guid.Empty, repo.Disable(operatorId));
            Assert.Equal(Guid.Empty, repo.ResetPassword(operatorId, PasswordHasher.HashPassword("any-password")));
            Assert.False(repo.ChangePassword(Guid.NewGuid(), "stamp", PasswordHasher.HashPassword("any-password")));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An unknown operator id or row id finds, verifies and changes nothing (SQL Server)")]
        public void Unknown_SqlServer() => RunUnknown(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("An unknown operator id or row id finds, verifies and changes nothing (PostgreSQL)")]
        public void Unknown_PostgreSql() => RunUnknown(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("An unknown operator id or row id finds, verifies and changes nothing (SQLite)")]
        public void Unknown_Sqlite() => RunUnknown(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("An unknown operator id or row id finds, verifies and changes nothing (MySQL)")]
        public void Unknown_MySql() => RunUnknown(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("An unknown operator id or row id finds, verifies and changes nothing (Oracle)")]
        public void Unknown_Oracle() => RunUnknown(DatabaseType.Oracle);

        #endregion

        [Fact]
        [DisplayName("The cache-notify key of an account is the operator cache's group and key")]
        public void NotifyKey_MatchesOperatorInfoKey()
        {
            var rowId = Guid.NewGuid();
            var info = new OperatorInfo(rowId, "ops01", "Ops", "stamp");

            Assert.Equal(nameof(OperatorInfo) + ":" + info.GetKey(), OperatorRepository.NotifyKey(rowId));
        }
    }
}
