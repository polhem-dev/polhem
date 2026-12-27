using System.ComponentModel;
using Polhem.Core.Security;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition.Database;
using Polhem.Repository.System;
using Polhem.Tests.Shared;

namespace Polhem.Repository.UnitTests
{
    /// <summary>
    /// Per-provider tests of <see cref="CompanyUserRepository.ResetPassword"/> and
    /// <see cref="CompanyUserRepository.ChangePassword"/>: which accounts they write, and the stamp that goes with a password.
    /// </summary>
    public class CompanyUserRepositoryChangePasswordTests : IClassFixture<SharedDbFixture>
    {
        private const string CompanyId = SharedDatabaseState.SeedCompanyId;
        private const string First = "the first pass phrase";
        private const string Second = "the second pass phrase";
        private readonly SharedDbFixture _fx;

        public CompanyUserRepositoryChangePasswordTests(SharedDbFixture fx) { _fx = fx; }

        private void Run(DatabaseType databaseType)
        {
            var connections = _fx.GetRequiredService<IDbConnectionManager>();
            string databaseId = TestDbConventions.GetDatabaseId(databaseType, DbCategoryIds.Company);
            var repo = new CompanyUserRepository(TestRepositoryContext.Create(connections), Guid.Empty, string.Empty);
            string userId = TestUsers.Create(connections, "chg", databaseId);
            Guid rowId = TestUsers.GetRowId(connections, userId, databaseId);
            void SetFlag(string column, bool value) => _fx.NewDbAccess(databaseId).Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                $"UPDATE {databaseType.QuoteIdentifier("st_user")} SET {databaseType.QuoteIdentifier(column)} = {{0}} " +
                $"WHERE {databaseType.QuoteIdentifier("sys_rowid")} = {{1}}", value, rowId));
            try
            {
                Assert.Equal(string.Empty, repo.FindAccount(databaseId, CompanyId, rowId)!.SessionStamp);
                Assert.False(repo.ChangePassword(databaseId, CompanyId, rowId, string.Empty, PasswordHasher.HashPassword(First)));

                Assert.False(repo.ResetPassword(databaseId, "other-co", rowId, PasswordHasher.HashPassword(First)));
                Assert.False(repo.ResetPassword(databaseId, CompanyId, Guid.NewGuid(), PasswordHasher.HashPassword(First)));
                Assert.True(repo.ResetPassword(databaseId, CompanyId, rowId, PasswordHasher.HashPassword(First)));
                Assert.True(repo.VerifyPassword(databaseId, rowId, First, out string firstStamp));
                Assert.NotEmpty(firstStamp);
                Assert.Equal(firstStamp, repo.FindAccount(databaseId, CompanyId, rowId)!.SessionStamp);
                Assert.False(repo.VerifyPassword(databaseId, rowId, Second, out string none));
                Assert.Empty(none);

                Assert.False(repo.ChangePassword(databaseId, "other-co", rowId, firstStamp, PasswordHasher.HashPassword(Second)));
                Assert.False(repo.ChangePassword(databaseId, CompanyId, rowId, "another stamp", PasswordHasher.HashPassword(Second)));
                SetFlag("enabled", false);
                Assert.False(repo.ChangePassword(databaseId, CompanyId, rowId, firstStamp, PasswordHasher.HashPassword(Second)));
                SetFlag("enabled", true);
                SetFlag("is_projection", true);
                Assert.Null(repo.FindAccount(databaseId, CompanyId, rowId));
                Assert.False(repo.VerifyPassword(databaseId, rowId, First, out _));
                Assert.False(repo.ChangePassword(databaseId, CompanyId, rowId, firstStamp, PasswordHasher.HashPassword(Second)));
                Assert.False(repo.ResetPassword(databaseId, CompanyId, rowId, PasswordHasher.HashPassword(Second)));
                SetFlag("is_projection", false);
                Assert.True(repo.VerifyPassword(databaseId, rowId, First, out _));

                Assert.True(repo.ChangePassword(databaseId, CompanyId, rowId, firstStamp, PasswordHasher.HashPassword(Second)));
                Assert.True(repo.VerifyPassword(databaseId, rowId, Second, out string secondStamp));
                Assert.NotEqual(firstStamp, secondStamp);
            }
            finally
            {
                TestUsers.Delete(connections, userId, databaseId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A password is reset or changed only on an account the company owns that is no copy, and changed only against the verified one (SQL Server)")]
        public void Passwords_AreWrittenOnlyForOwnedAccounts_SqlServer() => Run(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("A password is reset or changed only on an account the company owns that is no copy, and changed only against the verified one (PostgreSQL)")]
        public void Passwords_AreWrittenOnlyForOwnedAccounts_PostgreSql() => Run(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A password is reset or changed only on an account the company owns that is no copy, and changed only against the verified one (SQLite)")]
        public void Passwords_AreWrittenOnlyForOwnedAccounts_Sqlite() => Run(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("A password is reset or changed only on an account the company owns that is no copy, and changed only against the verified one (MySQL)")]
        public void Passwords_AreWrittenOnlyForOwnedAccounts_MySql() => Run(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("A password is reset or changed only on an account the company owns that is no copy, and changed only against the verified one (Oracle)")]
        public void Passwords_AreWrittenOnlyForOwnedAccounts_Oracle() => Run(DatabaseType.Oracle);
    }
}
