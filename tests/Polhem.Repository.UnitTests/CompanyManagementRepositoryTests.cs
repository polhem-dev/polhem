using System.ComponentModel;
using System.Globalization;
using Polhem.Core;
using Polhem.Core.Security;
using Polhem.Db;
using Polhem.Db.CacheNotify;
using Polhem.Db.Manager;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.System;
using Polhem.Repository.System;
using Polhem.Tests.Shared;

namespace Polhem.Repository.UnitTests
{
    /// <summary>
    /// What an operator does to companies, on each provider: adding one with its administrator, renaming, disabling, and
    /// ending the sessions of a company.
    /// </summary>
    public class CompanyManagementRepositoryTests : IClassFixture<SharedDbFixture>
    {
        private readonly SharedDbFixture _fx;

        public CompanyManagementRepositoryTests(SharedDbFixture fx) { _fx = fx; }

        private Polhem.Repository.IRepositoryContext Context(DatabaseType databaseType, string headCompanyId = "")
        {
            var settings = new SystemSettings();
            settings.CommonConfiguration.IsGroupDeployment = headCompanyId.Length > 0;
            settings.BackendConfiguration.HeadCompanyId = headCompanyId;
            return TestRepositoryContext.Create(
                _fx.GetRequiredService<IDbConnectionManager>(),
                dbAccessFactory: _fx.GetRequiredService<IDbAccessFactory>(),
                router: new ProviderScopedRouter(databaseType),
                cacheNotify: new CacheNotifyService(),
                services: new TestOverrideServiceProvider(EmptyServiceProvider.Instance, (typeof(GroupDeployment), new GroupDeployment(settings))));
        }

        private CompanyRepository Companies(DatabaseType databaseType, string headCompanyId = "")
            => new(Context(databaseType, headCompanyId), Guid.Empty, string.Empty);

        private AdministratorSeedRepository Seeds(DatabaseType databaseType)
            => new(Context(databaseType), Guid.Empty, string.Empty);

        private static string NewCompanyId() => "t" + Guid.NewGuid().ToString("N")[..8];

        private static string CompanyDatabase(DatabaseType databaseType)
            => TestDbConventions.GetDatabaseId(databaseType, DbCategoryIds.Company);

        private static AdministratorSeedRecord Record(DatabaseType databaseType, string companyId, string userId = "admin", string hash = "hash", string? databaseId = null) => new()
        {
            CompanyId = companyId,
            CompanyName = "Test company",
            CompanyDatabaseId = databaseId ?? CompanyDatabase(databaseType),
            DefaultCurrency = "USD",
            UserId = userId,
            UserName = "Administrator",
            PasswordHash = hash,
        };

        private static AdministratorRoleRecord Role(DatabaseType databaseType, string companyId, string userId = "admin") => new()
        {
            CompanyDatabaseId = CompanyDatabase(databaseType),
            CompanyId = companyId,
            UserId = userId,
            RoleId = "Administrator",
            RoleName = "Administrator",
            Grants = [new RoleGrantRow("Administrator", "Role", PermissionActions.Read, ScopeStrategy.All)],
        };

        private static AdministratorRoleRecord RoleWithoutGrants(DatabaseType databaseType, string companyId) => new()
        {
            CompanyDatabaseId = CompanyDatabase(databaseType),
            CompanyId = companyId,
            UserId = "admin",
            RoleId = "Administrator",
            RoleName = "Administrator",
            Grants = null!,
        };

        private object? Scalar(string databaseId, string sql, params object[] values)
            => new DbAccess(databaseId, _fx.GetRequiredService<IDbConnectionManager>())
                .Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, values)).Scalar;

        private int CompanyRows(DatabaseType databaseType, string table, string companyId)
            => ValueUtilities.CInt(Scalar(CompanyDatabase(databaseType), $"SELECT COUNT(*) FROM {table} WHERE sys_company_id = {{0}}", companyId)!);

        private long Version(DatabaseType databaseType, string key)
        {
            var value = Scalar(TestDbConventions.GetDatabaseId(databaseType, DbCategoryIds.Common),
                "SELECT cache_version FROM st_cache_notify WHERE cache_key = {0}", key);
            return value is null or DBNull ? 0 : Convert.ToInt64(value, CultureInfo.InvariantCulture);
        }

        private void Delete(DatabaseType databaseType, string companyId)
        {
            foreach (var table in new[] { "st_role_grant", "st_user_role", "st_role", "st_user" })
                NonQuery(CompanyDatabase(databaseType), $"DELETE FROM {table} WHERE sys_company_id = {{0}}", companyId);
            NonQuery(TestDbConventions.GetDatabaseId(databaseType, DbCategoryIds.Common), "DELETE FROM st_company WHERE sys_id = {0}", companyId);
        }

        private void NonQuery(string databaseId, string sql, params object[] values)
            => new DbAccess(databaseId, _fx.GetRequiredService<IDbConnectionManager>())
                .Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, values));

        private void RunCompanyLifecycle(DatabaseType databaseType)
        {
            string id = NewCompanyId();
            string key = $"CompanyInfo:{id}";
            var companies = Companies(databaseType, headCompanyId: id);
            try
            {
                Assert.Equal(CompanyAddOutcome.Added, Seeds(databaseType).AddCompany(Record(databaseType, id), Role(databaseType, id), false));

                Assert.Equal(1, Version(databaseType, key));
                Assert.Equal(1, CompanyRows(databaseType, "st_user", id));
                Assert.Equal(1, CompanyRows(databaseType, "st_user_role", id));
                Assert.Equal(1, CompanyRows(databaseType, "st_role_grant", id));
                var added = Assert.Single(companies.GetCompanySummaries(), company => company.CompanyId == id);
                Assert.Equal("Test company", added.CompanyName);
                Assert.Equal(CompanyDatabase(databaseType), added.CompanyDatabaseId);
                Assert.True(added.Enabled);
                Assert.True(added.IsHeadCompany);
                Assert.True(companies.GetById(id)!.IsHeadCompany);
                Assert.False(Companies(databaseType, headCompanyId: "another").GetById(id)!.IsHeadCompany);

                Assert.True(companies.SetName(id.ToUpperInvariant(), "Renamed"));
                Assert.Equal("Renamed", companies.GetById(id)!.CompanyName);
                Assert.Equal(2, Version(databaseType, key));

                Assert.True(companies.SetEnabled(id, false));
                Assert.Null(companies.GetById(id));
                Assert.False(Assert.Single(companies.GetCompanySummaries(), company => company.CompanyId == id).Enabled);
                Assert.Equal(3, Version(databaseType, key));

                Assert.True(companies.SetEnabled(id, true));
                Assert.NotNull(companies.GetById(id));

                string unknown = NewCompanyId();
                Assert.False(companies.SetName(unknown, "x"));
                Assert.False(companies.SetEnabled(unknown, false));
                Assert.Equal(0, Version(databaseType, $"CompanyInfo:{unknown}"));
            }
            finally
            {
                Delete(databaseType, id);
            }
        }

        private void RunAddCompanyRefusals(DatabaseType databaseType)
        {
            string id = NewCompanyId();
            var seeds = Seeds(databaseType);
            try
            {
                Assert.Equal(CompanyAddOutcome.Added, seeds.AddCompany(Record(databaseType, id, hash: "first"), Role(databaseType, id), false));
                Assert.Equal(CompanyAddOutcome.AlreadyExists, seeds.AddCompany(Record(databaseType, id, hash: "second"), Role(databaseType, id), false));
                Assert.Equal("first", PasswordHash(databaseType, id));

                // What a call that stopped before the company was written leaves behind.
                NonQuery(TestDbConventions.GetDatabaseId(databaseType, DbCategoryIds.Common), "DELETE FROM st_company WHERE sys_id = {0}", id);
                Assert.Equal(CompanyAddOutcome.DatabaseHoldsAccounts,
                    seeds.AddCompany(Record(databaseType, id, userId: "other"), Role(databaseType, id, userId: "other"), false));
                Assert.Equal(1, CompanyRows(databaseType, "st_user", id));
                Assert.DoesNotContain(Companies(databaseType).GetCompanySummaries(), company => company.CompanyId == id);

                // A failure after the company row takes the row away again: the grants cannot be read.
                Assert.ThrowsAny<Exception>(() => seeds.AddCompany(Record(databaseType, id), RoleWithoutGrants(databaseType, id), false));
                Assert.DoesNotContain(Companies(databaseType).GetCompanySummaries(), company => company.CompanyId == id);

                Assert.Equal(CompanyAddOutcome.Added, seeds.AddCompany(Record(databaseType, id, hash: "third"), Role(databaseType, id), false));
                Assert.Equal("third", PasswordHash(databaseType, id));
                Assert.Equal(1, CompanyRows(databaseType, "st_user", id));
                Assert.Equal(1, CompanyRows(databaseType, "st_role", id));
                Assert.Equal(1, CompanyRows(databaseType, "st_role_grant", id));
            }
            finally
            {
                Delete(databaseType, id);
            }
        }

        private void RunConcurrentAdds(DatabaseType databaseType)
        {
            string id = NewCompanyId();
            try
            {
                string[] hashes = ["a", "b", "c", "d"];
                var outcomes = new CompanyAddOutcome[hashes.Length];
                Parallel.For(0, hashes.Length, index => outcomes[index] = Seeds(databaseType)
                    .AddCompany(Record(databaseType, id, hash: hashes[index]), Role(databaseType, id), false));

                int winner = Array.IndexOf(outcomes, CompanyAddOutcome.Added);
                Assert.Single(outcomes, CompanyAddOutcome.Added);
                Assert.Equal(hashes.Length - 1, outcomes.Count(outcome => outcome == CompanyAddOutcome.AlreadyExists));
                Assert.Equal(hashes[winner], PasswordHash(databaseType, id));
                Assert.True(Assert.Single(Companies(databaseType).GetCompanySummaries(), company => company.CompanyId == id).Enabled);
            }
            finally
            {
                Delete(databaseType, id);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Of concurrent AddCompany calls for one id one succeeds, and the account keeps that call's password on SQLServer")]
        public void AddCompany_Concurrent_SQLServer() => RunConcurrentAdds(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("Of concurrent AddCompany calls for one id one succeeds, and the account keeps that call's password on PostgreSQL")]
        public void AddCompany_Concurrent_PostgreSQL() => RunConcurrentAdds(DatabaseType.PostgreSQL);

        // Each call names a company of its own, so only the check of the database can stop the others. The
        // database id only has to be one that no company uses, since reserving does not open it.
        private void RunConcurrentDatabaseChoice(DatabaseType databaseType)
        {
            string database = "unused_" + NewCompanyId();
            string[] ids = [NewCompanyId(), NewCompanyId(), NewCompanyId(), NewCompanyId()];
            try
            {
                // Without the lock row, as on the first call of a deployment.
                NonQuery(TestDbConventions.GetDatabaseId(databaseType, DbCategoryIds.Common),
                    "DELETE FROM st_cache_notify WHERE cache_key = {0}", "AddCompany:DatabaseChoice");
                var reserved = new CompanyAddOutcome[ids.Length];
                Parallel.For(0, ids.Length, index => reserved[index] = Seeds(databaseType)
                    .ReserveCompany(databaseType, Guid.NewGuid(), Record(databaseType, ids[index], databaseId: database), requiresOwnDatabase: true));

                Assert.Single(reserved, CompanyAddOutcome.Added);
                Assert.Equal(ids.Length - 1, reserved.Count(outcome => outcome == CompanyAddOutcome.DatabaseInUse));
                Assert.Single(Companies(databaseType).GetCompanySummaries(), company => company.CompanyDatabaseId == database);
            }
            finally
            {
                foreach (var id in ids) { Delete(databaseType, id); }
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Of concurrent calls that choose one database for companies of their own one gets it on SQLServer")]
        public void ReserveCompany_ConcurrentDatabaseChoice_SQLServer() => RunConcurrentDatabaseChoice(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("Of concurrent calls that choose one database for companies of their own one gets it on PostgreSQL")]
        public void ReserveCompany_ConcurrentDatabaseChoice_PostgreSQL() => RunConcurrentDatabaseChoice(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Of concurrent calls that choose one database for companies of their own one gets it on SQLite")]
        public void ReserveCompany_ConcurrentDatabaseChoice_SQLite() => RunConcurrentDatabaseChoice(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("Of concurrent calls that choose one database for companies of their own one gets it on MySQL")]
        public void ReserveCompany_ConcurrentDatabaseChoice_MySQL() => RunConcurrentDatabaseChoice(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("Of concurrent calls that choose one database for companies of their own one gets it on Oracle")]
        public void ReserveCompany_ConcurrentDatabaseChoice_Oracle() => RunConcurrentDatabaseChoice(DatabaseType.Oracle);

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("AddCompany that requires a database of its own refuses one another company uses and keeps nothing")]
        public void AddCompany_DatabaseInUse_KeepsNothing()
        {
            const DatabaseType databaseType = DatabaseType.SQLServer;
            string first = NewCompanyId(), second = NewCompanyId();
            try
            {
                Assert.Equal(CompanyAddOutcome.Added, Seeds(databaseType).AddCompany(Record(databaseType, first), Role(databaseType, first), false));
                Assert.Equal(CompanyAddOutcome.DatabaseInUse, Seeds(databaseType).AddCompany(Record(databaseType, second), Role(databaseType, second), true));
                Assert.DoesNotContain(Companies(databaseType).GetCompanySummaries(), company => company.CompanyId == second);
                Assert.Equal(0, CompanyRows(databaseType, "st_user", second));
            }
            finally
            {
                Delete(databaseType, first);
                Delete(databaseType, second);
            }
        }

        private string PasswordHash(DatabaseType databaseType, string companyId)
            => ValueUtilities.CStr(Scalar(CompanyDatabase(databaseType),
                $"SELECT {databaseType.QuoteIdentifier("password")} FROM st_user WHERE sys_company_id = {{0}}", companyId)!);

        private void RunDeleteCompanySessions(DatabaseType databaseType)
        {
            var sessions = new SessionRepository(Context(databaseType), Guid.Empty, string.Empty);
            string company = NewCompanyId(), otherCompany = NewCompanyId();
            SessionUser[] seeds = [Seed(company), Seed(company), Seed(otherCompany), Seed(string.Empty)];
            foreach (var seed in seeds) { sessions.InsertSession(seed); }
            try
            {
                var ended = new List<Guid>();
                Assert.Equal(2, sessions.DeleteCompanySessions(company.ToUpperInvariant(), ended.Add));

                Assert.Equal(seeds[..2].Select(seed => AccessTokenHasher.ComputeStorageKey(seed.AccessToken)).Order(), ended.Order());
                Assert.All(seeds[..2], seed => Assert.Null(sessions.GetSession(seed.AccessToken)));
                Assert.All(seeds[2..], seed => Assert.NotNull(sessions.GetSession(seed.AccessToken)));
                Assert.Equal(1, Version(databaseType, SessionRepository.NotifyKey(ended[0])));

                Assert.Throws<ArgumentException>(() => sessions.DeleteCompanySessions(" ", ended.Add));
                Assert.Throws<ArgumentException>(() => sessions.DeleteCompanySessions("*", ended.Add));
            }
            finally
            {
                foreach (var seed in seeds) { sessions.DeleteSession(seed.AccessToken); }
            }
        }

        private static SessionUser Seed(string companyId) => new()
        {
            AccessToken = Guid.NewGuid(),
            UserId = "001",
            UserName = "001",
            EndTime = DateTime.UtcNow.AddHours(1),
            CompanyId = companyId,
            UserRowId = Guid.NewGuid(),
        };

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A company added with its administrator can be renamed, disabled and enabled, and each change is announced on SQLServer")]
        public void CompanyLifecycle_SQLServer() => RunCompanyLifecycle(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("A company added with its administrator can be renamed, disabled and enabled, and each change is announced on PostgreSQL")]
        public void CompanyLifecycle_PostgreSQL() => RunCompanyLifecycle(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A company added with its administrator can be renamed, disabled and enabled, and each change is announced on SQLite")]
        public void CompanyLifecycle_SQLite() => RunCompanyLifecycle(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("A company added with its administrator can be renamed, disabled and enabled, and each change is announced on MySQL")]
        public void CompanyLifecycle_MySQL() => RunCompanyLifecycle(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("A company added with its administrator can be renamed, disabled and enabled, and each change is announced on Oracle")]
        public void CompanyLifecycle_Oracle() => RunCompanyLifecycle(DatabaseType.Oracle);

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("AddCompany refuses an existing company and a database holding other accounts of the id, and completes a call that stopped half way on SQLServer")]
        public void AddCompany_Refusals_SQLServer() => RunAddCompanyRefusals(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("AddCompany refuses an existing company and a database holding other accounts of the id, and completes a call that stopped half way on PostgreSQL")]
        public void AddCompany_Refusals_PostgreSQL() => RunAddCompanyRefusals(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("AddCompany refuses an existing company and a database holding other accounts of the id, and completes a call that stopped half way on SQLite")]
        public void AddCompany_Refusals_SQLite() => RunAddCompanyRefusals(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("AddCompany refuses an existing company and a database holding other accounts of the id, and completes a call that stopped half way on MySQL")]
        public void AddCompany_Refusals_MySQL() => RunAddCompanyRefusals(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("AddCompany refuses an existing company and a database holding other accounts of the id, and completes a call that stopped half way on Oracle")]
        public void AddCompany_Refusals_Oracle() => RunAddCompanyRefusals(DatabaseType.Oracle);

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("DeleteCompanySessions ends every session of the company and no other on SQLServer")]
        public void DeleteCompanySessions_SQLServer() => RunDeleteCompanySessions(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("DeleteCompanySessions ends every session of the company and no other on PostgreSQL")]
        public void DeleteCompanySessions_PostgreSQL() => RunDeleteCompanySessions(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("DeleteCompanySessions ends every session of the company and no other on SQLite")]
        public void DeleteCompanySessions_SQLite() => RunDeleteCompanySessions(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("DeleteCompanySessions ends every session of the company and no other on MySQL")]
        public void DeleteCompanySessions_MySQL() => RunDeleteCompanySessions(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("DeleteCompanySessions ends every session of the company and no other on Oracle")]
        public void DeleteCompanySessions_Oracle() => RunDeleteCompanySessions(DatabaseType.Oracle);
    }
}
