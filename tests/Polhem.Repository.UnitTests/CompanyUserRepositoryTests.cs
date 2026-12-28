using System.ComponentModel;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Db.Schema;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.ObjectCaching;
using Polhem.Repository.Abstractions.System;
using Polhem.Repository.System;
using Polhem.Tests.Shared;

namespace Polhem.Repository.UnitTests
{
    /// <summary>
    /// Pins which accounts of a company database's <c>st_user</c> one company sees, against a SQLite file of its
    /// own built from the shipped company <c>st_user</c> and <c>st_user_access</c> table schemas.
    /// </summary>
    /// <remarks>
    /// The database holds only the two company tables, so several companies can share it without the rest of a
    /// company database.
    /// </remarks>
    public sealed class CompanyUserRepositoryTests : IClassFixture<SharedDbFixture>, IDisposable
    {
        private const string DatabaseId = "company";
        private const string Hq = "hq";
        private const string BranchA = "a";
        private const string BranchB = "b";
        private const string CustomerX = "x";
        private const string CustomerY = "y";

        private readonly string _definePath = Path.Combine(Path.GetTempPath(), $"polhem-company-user-{Guid.NewGuid():N}");
        private readonly DbConnectionManagerService _connectionManager;
        private readonly CompanyUserRepository _repository;
        private readonly DatabaseType _dbType = DatabaseType.SQLite;

        public CompanyUserRepositoryTests(SharedDbFixture _)
        {
            Defaults.MaterializeTo(_definePath);
            var paths = new PathOptions { DefinePath = _definePath };
            var storage = new FileDefineStorage(paths);
            var access = new CacheDefineAccess(storage, paths, new CacheContainerService(storage, paths, $"company-user-{Guid.NewGuid():N}"), []);
            var settings = new DatabaseSettings();
            settings.Items!.Add(new DatabaseItem
            {
                Id = DatabaseId,
                CategoryId = DbCategoryIds.Company,
                DatabaseType = _dbType,
                ConnectionString = $"Data Source={Path.Combine(_definePath, "company.db")};Pooling=False",
            });
            settings.Items.Add(new DatabaseItem
            {
                Id = DbCategoryIds.Common,
                CategoryId = DbCategoryIds.Common,
                DatabaseType = _dbType,
                ConnectionString = $"Data Source={Path.Combine(_definePath, "common.db")};Pooling=False",
            });
            access.SaveDatabaseSettings(settings);
            _connectionManager = new DbConnectionManagerService(new DefineAccessDatabaseSettingsProvider(access));

            var builder = new TableSchemaBuilder(DatabaseId, access, _connectionManager);
            builder.Execute(DbCategoryIds.Company, "st_user");
            builder.Execute(DbCategoryIds.Company, "st_user_access");

            var common = new TableSchemaBuilder(DbCategoryIds.Common, access, _connectionManager);
            common.Execute(DbCategoryIds.Common, "st_company");
            common.Execute(DbCategoryIds.Common, "st_tenant");
            StoreGroup();

            _repository = NewRepository();
        }

        private CompanyUserRepository NewRepository()
            => new(TestRepositoryContext.Create(_connectionManager, services: new TestOverrideServiceProvider(
                TestRepositoryContext.CreateServices(), (typeof(ICompanyInfoService), new TestCompanyInfoService(DatabaseId, Hq, BranchA, BranchB)))), Guid.Empty, string.Empty);

        private DbAccess Common => new(DbCategoryIds.Common, _connectionManager);

        private void StoreGroup()
        {
            foreach (string companyId in new[] { Hq, BranchA, BranchB, CustomerX, CustomerY })
            {
                Common.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    "INSERT INTO st_company (sys_rowid, sys_id, sys_name, company_database_id, enabled) VALUES ({0}, {1}, {1}, {2}, 1)",
                    Guid.NewGuid(), companyId, DatabaseId));
            }
            TestGroup.Form(Common, Hq, Hq, Hq, BranchA, BranchB);
        }

        public void Dispose()
        {
            _connectionManager.Dispose();
            try { Directory.Delete(_definePath, recursive: true); } catch (IOException) { /* best effort */ }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Two unrelated companies in a shared company database do not see each other's accounts")]
        public void ListAccessible_UnrelatedCompanies_SeeOnlyTheirOwn()
        {
            InsertUser(CustomerX, "admin", "X admin");
            InsertUser(CustomerY, "admin", "Y admin");
            InsertUser(CustomerY, "clerk", "Y clerk");

            Assert.Equal(["X admin"], Names(_repository.ListAccessible(DatabaseId, CustomerX)));
            Assert.Equal(["Y admin", "Y clerk"], Names(_repository.ListAccessible(DatabaseId, CustomerY)));
            Assert.Equal(["X admin"], Names(_repository.ListOwned(DatabaseId, CustomerX)));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A single company with no grants lists every account it owns")]
        public void ListAccessible_NoGrants_ListsOwnedAccounts()
        {
            InsertUser(CustomerX, "admin", "Admin");
            InsertUser(CustomerX, "clerk", "Clerk", enabled: false);

            var accounts = _repository.ListAccessible(DatabaseId, CustomerX);

            Assert.Equal(["admin", "clerk"], accounts.Select(a => a.UserId));
            Assert.All(accounts, a => Assert.Equal(CustomerX, a.OwnerCompanyId));
            Assert.False(accounts[1].Enabled);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A company sees a group account another company owns once the account has an enabled grant to it")]
        public void ListAccessible_EnabledGrant_IncludesGroupAccount()
        {
            var shared = InsertUser(Hq, "alice", "Alice");
            InsertUser(BranchA, "bob", "Bob");
            InsertAccess(BranchA, shared, enabled: true);

            var accounts = _repository.ListAccessible(DatabaseId, BranchA);

            Assert.Equal(["alice", "bob"], accounts.Select(a => a.UserId));
            Assert.Equal(Hq, accounts[0].OwnerCompanyId);
            Assert.Equal(shared, accounts[0].RowId);
            Assert.Equal(["Alice"], Names(_repository.ListAccessible(DatabaseId, Hq)));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A stored grant admits nobody between companies without a tenant")]
        public void Grant_OutsideGroup_IsIgnored()
        {
            var shared = InsertUser(Hq, "alice", "Alice");
            InsertAccess(BranchA, shared, enabled: true);
            TestGroup.Dissolve(Common, Hq);
            var repository = _repository;

            Assert.Empty(repository.ListAccessible(DatabaseId, BranchA));
            Assert.Null(repository.FindAccount(DatabaseId, BranchA, "alice"));
            Assert.Null(repository.FindAccount(DatabaseId, BranchA, shared));
            Assert.Equal(shared, repository.FindAccount(DatabaseId, Hq, "alice")?.RowId);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A grant admits only an account the head company owns")]
        public void Grant_OfAnotherCompanysAccount_IsIgnored()
        {
            var foreign = InsertUser(CustomerX, "mallory", "Mallory");
            InsertAccess(BranchA, foreign, enabled: true);

            Assert.Empty(_repository.ListAccessible(DatabaseId, BranchA));
            Assert.Null(_repository.FindAccount(DatabaseId, BranchA, foreign));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A company stops seeing a group account when the account's grant to it is disabled")]
        public void ListAccessible_DisabledGrant_ExcludesGroupAccount()
        {
            var shared = InsertUser(Hq, "alice", "Alice");
            InsertAccess(BranchA, shared, enabled: false);

            Assert.Empty(_repository.ListAccessible(DatabaseId, BranchA));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A grant to one company does not show the account to another company")]
        public void ListAccessible_GrantToOtherCompany_ExcludesGroupAccount()
        {
            var shared = InsertUser(Hq, "alice", "Alice");
            InsertAccess(BranchB, shared, enabled: true);

            Assert.Empty(_repository.ListAccessible(DatabaseId, BranchA));
            Assert.Equal(["Alice"], Names(_repository.ListAccessible(DatabaseId, BranchB)));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Account maintenance lists only the accounts the current company owns, not the ones granted to it")]
        public void ListOwned_EnabledGrant_ExcludesGroupAccount()
        {
            var shared = InsertUser(Hq, "alice", "Alice");
            InsertUser(BranchA, "bob", "Bob");
            InsertAccess(BranchA, shared, enabled: true);

            Assert.Equal(["Bob"], Names(_repository.ListOwned(DatabaseId, BranchA)));
            Assert.Equal(["Alice"], Names(_repository.ListOwned(DatabaseId, Hq)));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("The same login id owned by two companies is two accounts, and each company lists only its own")]
        public void ListOwned_SameLoginIdInTwoCompanies_KeepsThemApart()
        {
            var xAdmin = InsertUser(CustomerX, "admin", "X admin");
            var yAdmin = InsertUser(CustomerY, "admin", "Y admin");

            Assert.Equal(xAdmin, Assert.Single(_repository.ListOwned(DatabaseId, CustomerX)).RowId);
            Assert.Equal(yAdmin, Assert.Single(_repository.ListOwned(DatabaseId, CustomerY)).RowId);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("FindAccount finds a group account by login id in a company the account has an enabled grant to")]
        public void FindAccount_EnabledGrant_FindsGroupAccount()
        {
            var shared = InsertUser(Hq, "alice", "Alice");
            InsertAccess(BranchA, shared, enabled: true);

            var found = _repository.FindAccount(DatabaseId, BranchA, "alice");

            Assert.Equal(shared, found?.RowId);
            Assert.Equal(Hq, found?.OwnerCompanyId);
            Assert.Equal(shared, _repository.FindAccount(DatabaseId, BranchA, shared)?.RowId);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("FindAccount does not find a group account whose grant to the company is disabled")]
        public void FindAccount_DisabledGrant_ReturnsNull()
        {
            var shared = InsertUser(Hq, "alice", "Alice");
            InsertAccess(BranchA, shared, enabled: false);

            Assert.Null(_repository.FindAccount(DatabaseId, BranchA, "alice"));
            Assert.Null(_repository.FindAccount(DatabaseId, BranchA, shared));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("FindAccount returns a disabled account it owns, so the caller decides to refuse it")]
        public void FindAccount_DisabledAccount_IsReturnedAsDisabled()
        {
            InsertUser(CustomerX, "clerk", "Clerk", enabled: false);

            var found = _repository.FindAccount(DatabaseId, CustomerX, "clerk");

            Assert.NotNull(found);
            Assert.False(found.Enabled);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("When a login id names both an owned account and a granted one, only the owned one is found")]
        public void FindAccount_LoginIdOwnedAndGranted_FindsOwned()
        {
            var shared = InsertUser(Hq, "alice", "HQ Alice");
            var owned = InsertUser(BranchA, "alice", "Branch Alice");
            InsertAccess(BranchA, shared, enabled: true);

            Assert.Equal(owned, _repository.FindAccount(DatabaseId, BranchA, "alice")?.RowId);
            Assert.Null(_repository.FindAccount(DatabaseId, BranchA, shared));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("FindAccount does not find another company's account by row id without a grant")]
        public void FindAccount_OtherCompanysRowId_ReturnsNull()
        {
            var other = InsertUser(CustomerY, "admin", "Y admin");

            Assert.Null(_repository.FindAccount(DatabaseId, CustomerX, other));
        }

        private static string[] Names(IReadOnlyList<CompanyUserRow> accounts) => accounts.Select(a => a.UserName).ToArray();

        private Guid InsertUser(string companyId, string userId, string userName, bool enabled = true)
        {
            var rowId = Guid.NewGuid();
            Execute(
                $"INSERT INTO {Q("st_user")} ({Q(SysFields.RowId)}, {Q(SysFields.CompanyId)}, {Q(SysFields.Id)}, {Q(SysFields.Name)}, {Q("enabled")}) " +
                "VALUES ({0}, {1}, {2}, {3}, {4})",
                rowId, companyId, userId, userName, enabled);
            return rowId;
        }

        private void InsertAccess(string companyId, Guid userRowId, bool enabled)
            => Execute(
                $"INSERT INTO {Q("st_user_access")} ({Q(SysFields.RowId)}, {Q(SysFields.CompanyId)}, {Q("user_rowid")}, {Q("enabled")}) " +
                "VALUES ({0}, {1}, {2}, {3})",
                Guid.NewGuid(), companyId, userRowId, enabled);

        private void Execute(string sql, params object[] values)
            => new DbAccess(DatabaseId, _connectionManager).Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, values));

        private string Q(string identifier) => _dbType.QuoteIdentifier(identifier);
    }
}
