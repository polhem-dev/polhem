using System.ComponentModel;
using System.Data;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Filters;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.Repository.Form;
using Polhem.Repository.System;
using Polhem.Tests.Shared;

namespace Polhem.Repository.UnitTests
{
    /// <summary>
    /// The grants with which a group's head company lets its accounts into other companies
    /// (<see cref="CompanyUserAccessRepository"/>), and the two places that must respect them: a new account of a company, and
    /// an employee linked to a granted account.
    /// </summary>
    /// <remarks>Every case runs in each provider's company database, under company ids of its own.</remarks>
    public class CompanyUserAccessRepositoryTests : IClassFixture<SharedDbFixture>
    {
        private const string EmployeeForm = "Employee";
        private static readonly string[] s_tables = ["st_user_access", "st_user_role", "st_role", "st_employee", "st_user"];
        private readonly SharedDbFixture _fx;

        public CompanyUserAccessRepositoryTests(SharedDbFixture fx) { _fx = fx; }

        public enum Case
        {
            AddListAndRemove,
            RemovalTakesRolesAlong,
            DisabledStaysDisabled,
            OnlyHeadAccounts,
            LoginIdTakenByOwned,
            LoginIdTakenByGranted,
            ConflictChangesNothing,
            NewAccountTakesGrantedLoginId,
            ConcurrentGrantAndAccount,
            EmployeeNamesGrantedAccount,
            OutsideSingleGroup,
        }

        public static TheoryData<Case> Cases => [.. Enum.GetValues<Case>()];

        [DbTheory(DatabaseType.SQLServer)]
        [MemberData(nameof(Cases))]
        [DisplayName("SQL Server: the head company's grants behave as declared")]
        public void Grants_SqlServer(Case testCase) => Run(DatabaseType.SQLServer, testCase);

        [DbTheory(DatabaseType.SQLite)]
        [MemberData(nameof(Cases))]
        [DisplayName("SQLite: the head company's grants behave as declared")]
        public void Grants_Sqlite(Case testCase) => Run(DatabaseType.SQLite, testCase);

        [DbTheory(DatabaseType.PostgreSQL)]
        [MemberData(nameof(Cases))]
        [DisplayName("PostgreSQL: the head company's grants behave as declared")]
        public void Grants_PostgreSql(Case testCase) => Run(DatabaseType.PostgreSQL, testCase);

        [DbTheory(DatabaseType.MySQL)]
        [MemberData(nameof(Cases))]
        [DisplayName("MySQL: the head company's grants behave as declared")]
        public void Grants_MySql(Case testCase) => Run(DatabaseType.MySQL, testCase);

        [DbTheory(DatabaseType.Oracle)]
        [MemberData(nameof(Cases))]
        [DisplayName("Oracle: the head company's grants behave as declared")]
        public void Grants_Oracle(Case testCase) => Run(DatabaseType.Oracle, testCase);

        private void Run(DatabaseType databaseType, Case testCase)
        {
            var group = new Group(_fx, databaseType);
            try
            {
                switch (testCase)
                {
                    case Case.AddListAndRemove: AddListAndRemove(group); break;
                    case Case.RemovalTakesRolesAlong: RemovalTakesRolesAlong(group); break;
                    case Case.DisabledStaysDisabled: DisabledStaysDisabled(group); break;
                    case Case.OnlyHeadAccounts: OnlyHeadAccounts(group); break;
                    case Case.LoginIdTakenByOwned: LoginIdTakenByOwned(group); break;
                    case Case.LoginIdTakenByGranted: LoginIdTakenByGranted(group); break;
                    case Case.ConflictChangesNothing: ConflictChangesNothing(group); break;
                    case Case.NewAccountTakesGrantedLoginId: NewAccountTakesGrantedLoginId(group); break;
                    case Case.ConcurrentGrantAndAccount: ConcurrentGrantAndAccount(group); break;
                    case Case.EmployeeNamesGrantedAccount: EmployeeNamesGrantedAccount(group); break;
                    case Case.OutsideSingleGroup: OutsideSingleGroup(group); break;
                    default: throw new ArgumentOutOfRangeException(nameof(testCase));
                }
            }
            finally
            {
                group.Delete();
            }
        }

        private static void AddListAndRemove(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");

            var added = group.Repository().ChangeGrants(group.DatabaseId, alice, [group.A, group.B], []);
            Assert.True(added.AccountFound);
            Assert.Equal([group.A, group.B], added.Added.Order());
            Assert.Equal([group.A, group.B], group.Repository().ListGrants(group.DatabaseId, alice).Where(g => g.Enabled).Select(g => g.CompanyId).Order());
            Assert.Equal("alice", Assert.Single(group.Repository().ListGroupAccounts(group.DatabaseId, group.A)).Account.UserId);
            Assert.NotNull(group.Users().FindAccount(group.DatabaseId, group.A, "alice"));

            var removed = group.Repository().ChangeGrants(group.DatabaseId, alice, [], [group.A]);
            Assert.Equal([group.A], removed.Removed);
            Assert.Empty(group.Repository().ChangeGrants(group.DatabaseId, alice, [], [group.A]).Removed);
            Assert.Equal(group.B, Assert.Single(group.Repository().ListGrants(group.DatabaseId, alice)).CompanyId);
            Assert.Empty(group.Repository().ListGroupAccounts(group.DatabaseId, group.A));
            Assert.Null(group.Users().FindAccount(group.DatabaseId, group.A, "alice"));
        }

        private static void RemovalTakesRolesAlong(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.InsertRole(group.A, "stale", alice);
            group.Repository().ChangeGrants(group.DatabaseId, alice, [group.A, group.B], []);
            Assert.Empty(Assert.Single(group.Repository().ListGroupAccounts(group.DatabaseId, group.A)).RoleNames);

            group.InsertRole(group.A, "acct", alice);
            group.InsertRole(group.B, "acct", alice);
            group.InsertRole(group.Head, "acct", alice);
            Assert.Equal(["Role acct"], Assert.Single(group.Repository().ListGroupAccounts(group.DatabaseId, group.A)).RoleNames);

            group.Repository().ChangeGrants(group.DatabaseId, alice, [], [group.A]);

            Assert.Equal(0, group.Count("st_user_role", group.A));
            Assert.Equal(1, group.Count("st_user_role", group.B));
            Assert.Equal(1, group.Count("st_user_role", group.Head));
        }

        private static void DisabledStaysDisabled(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            Assert.False(group.Repository().SetGrantEnabled(group.DatabaseId, group.A, alice, false));
            group.Repository().ChangeGrants(group.DatabaseId, alice, [group.A, group.B], []);
            group.InsertRole(group.A, "acct", alice);

            Assert.True(group.Repository().SetGrantEnabled(group.DatabaseId, group.A, alice, false));
            Assert.Null(group.Users().FindAccount(group.DatabaseId, group.A, "alice"));
            Assert.NotNull(group.Users().FindAccount(group.DatabaseId, group.B, "alice"));

            Assert.Empty(group.Repository().ChangeGrants(group.DatabaseId, alice, [group.A], []).Added);
            var row = Assert.Single(group.Repository().ListGroupAccounts(group.DatabaseId, group.A));
            Assert.False(row.GrantEnabled);
            Assert.Equal(["Role acct"], row.RoleNames);

            Assert.True(group.Repository().SetGrantEnabled(group.DatabaseId, group.A, alice, true));
            Assert.NotNull(group.Users().FindAccount(group.DatabaseId, group.A, "alice"));
        }

        private static void OnlyHeadAccounts(Group group)
        {
            group.InsertUser(group.Head, "alice");
            Guid bob = group.InsertUser(group.A, "bob");
            Guid copy = group.InsertUser(group.Head, "copy", projection: true);

            foreach (Guid rowId in new[] { bob, copy, Guid.NewGuid() })
                Assert.False(group.Repository().ChangeGrants(group.DatabaseId, rowId, [group.B], []).AccountFound);

            Assert.Equal(0, group.Count("st_user_access", group.B));
            Assert.Throws<ArgumentException>(() => group.Repository().ChangeGrants(group.DatabaseId, bob, [group.Head], []));
        }

        private static void LoginIdTakenByOwned(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.InsertUser(group.A, "ALICE");

            Assert.Equal([group.A], group.Repository().ChangeGrants(group.DatabaseId, alice, [group.A], []).ConflictingCompanies);
            Assert.Equal(0, group.Count("st_user_access", group.A));
        }

        private static void LoginIdTakenByGranted(Group group)
        {
            // Two accounts of the head company cannot share a login id, but a database that compares exactly lets two that
            // differ in case in.
            if (group.ComparesIgnoringCase) { return; }
            Guid alice = group.InsertUser(group.Head, "alice"), upper = group.InsertUser(group.Head, "ALICE");
            group.Repository().ChangeGrants(group.DatabaseId, alice, [group.A], []);

            Assert.Equal([group.A], group.Repository().ChangeGrants(group.DatabaseId, upper, [group.A], []).ConflictingCompanies);
            Assert.Equal(1, group.Count("st_user_access", group.A));
        }

        private static void ConflictChangesNothing(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(group.DatabaseId, alice, [group.B], []);
            group.InsertUser(group.A, "alice");

            var change = group.Repository().ChangeGrants(group.DatabaseId, alice, [group.A], [group.B]);

            Assert.Equal([group.A], change.ConflictingCompanies);
            Assert.Empty(change.Removed);
            Assert.Equal(1, group.Count("st_user_access", group.B));
        }

        private static void NewAccountTakesGrantedLoginId(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(group.DatabaseId, alice, [group.A], []);
            group.Repository().SetGrantEnabled(group.DatabaseId, group.A, alice, false);

            var ex = Assert.Throws<UserMessageException>(() => group.SaveNewAccount(group.A, "Alice"));
            Assert.Equal(PolhemMessages.UserIdDuplicated, ex.MessageKey);
            Assert.Equal(0, group.Count("st_user", group.A));

            group.SaveNewAccount(group.B, "alice");
            group.SaveNewAccount(group.A, "bob");
            Assert.Equal(1, group.Count("st_user", group.A));
            Assert.Equal(1, group.Count("st_user", group.B));
        }

        private static void ConcurrentGrantAndAccount(Group group)
        {
            for (int round = 0; round < 5; round++)
            {
                string userId = "race" + round;
                Guid rowId = group.InsertUser(group.Head, userId);
                using var start = new Barrier(2);
                bool granted = false, created = false;
                Parallel.Invoke(
                    () => { start.SignalAndWait(); granted = group.Repository().ChangeGrants(group.DatabaseId, rowId, [group.A], []).Added.Count == 1; },
                    () =>
                    {
                        start.SignalAndWait();
                        created = Record.Exception(() => group.SaveNewAccount(group.A, userId)) is not UserMessageException;
                    });

                Assert.True(granted ^ created, $"granted: {granted}, created: {created}");
            }
        }

        private static void EmployeeNamesGrantedAccount(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice"), carol = group.InsertUser(group.Head, "carol");
            group.Repository().ChangeGrants(group.DatabaseId, alice, [group.A], []);
            Guid linked = group.InsertEmployee(group.A, alice), foreign = group.InsertEmployee(group.A, carol);
            Guid ownBob = group.InsertEmployee(group.A, group.InsertUser(group.A, "bob"));

            Assert.Equal("alice", group.LinkedLoginId(linked));
            Assert.Equal(string.Empty, group.LinkedLoginId(foreign));
            Assert.Equal("bob", group.LinkedLoginId(ownBob));

            // The record goes on naming the person while the company keeps the account out.
            group.Repository().SetGrantEnabled(group.DatabaseId, group.A, alice, false);
            Assert.Equal("alice", group.LinkedLoginId(linked));
        }

        private static void OutsideSingleGroup(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(group.DatabaseId, alice, [group.A], []);
            foreach (var mode in new[] { GroupDatabaseMode.None, GroupDatabaseMode.Multiple })
            {
                var repository = group.Repository(mode);
                Assert.Empty(repository.ListGrants(group.DatabaseId, alice));
                Assert.Empty(repository.ListGroupAccounts(group.DatabaseId, group.A));
                Assert.Throws<InvalidOperationException>(() => repository.ChangeGrants(group.DatabaseId, alice, [group.B], [group.A]));
                Assert.Throws<InvalidOperationException>(() => repository.SetGrantEnabled(group.DatabaseId, group.A, alice, false));
            }

            Assert.Equal(0, group.Count("st_user_access", group.B));
            Assert.True(Assert.Single(group.Repository().ListGrants(group.DatabaseId, alice)).Enabled);
        }

        /// <summary>A head company and two others in one provider's company database.</summary>
        private sealed class Group(SharedDbFixture fx, DatabaseType databaseType)
        {
            private readonly string _suffix = Guid.NewGuid().ToString("N")[..8];

            public string DatabaseId { get; } = TestDbConventions.GetDatabaseId(databaseType, DbCategoryIds.Company);
            public string Head => "h" + _suffix;
            public string A => "a" + _suffix;
            public string B => "b" + _suffix;
            public bool ComparesIgnoringCase => databaseType is DatabaseType.SQLServer or DatabaseType.MySQL or DatabaseType.SQLite;

            private IRepositoryContext Context(GroupDatabaseMode mode = GroupDatabaseMode.Single)
                => TestRepositoryContext.Create(
                    fx.GetRequiredService<IDbConnectionManager>(),
                    defineAccess: fx.GetRequiredService<IDefineAccess>(),
                    dbAccessFactory: fx.GetRequiredService<IDbAccessFactory>(),
                    services: new TestOverrideServiceProvider(TestRepositoryContext.CreateServices(),
                        (typeof(GroupDeployment), TestGroup.Deployment(Head, mode))));

            public CompanyUserAccessRepository Repository(GroupDatabaseMode mode = GroupDatabaseMode.Single) => new(Context(mode), Guid.Empty, string.Empty);

            public CompanyUserRepository Users() => new(Context(), Guid.Empty, string.Empty);

            private DataFormRepository Form(string progId, string companyId)
                => new(Context(), progId, fx.GetRequiredService<IDefineAccess>().GetFormSchema(progId), DatabaseId, companyId);

            public void SaveNewAccount(string companyId, string userId)
            {
                var repository = Form(SysProgIds.User, companyId);
                var dataSet = repository.GetNewData(string.Empty);
                var row = dataSet.Tables[SysProgIds.User]!.Rows[0];
                row[SysFields.Id] = userId;
                row[SysFields.Name] = userId;
                repository.Save(dataSet);
            }

            public string LinkedLoginId(Guid employeeRowId)
            {
                var table = Form(EmployeeForm, A).GetList("sys_id,ref_user_id", FilterCondition.Equal(SysFields.RowId, employeeRowId), null).Table!;
                return ValueUtilities.CStr(Assert.Single(table.Rows.Cast<DataRow>())["ref_user_id"]);
            }

            public Guid InsertUser(string companyId, string userId, bool projection = false)
                => Insert("st_user", companyId, (SysFields.Id, userId), (SysFields.Name, userId), ("password", " "), ("email", " "), ("note", " "),
                    ("time_zone", " "), ("culture", " "), ("enabled", true), ("is_projection", projection));

            public Guid InsertEmployee(string companyId, Guid userRowId)
                => Insert("st_employee", companyId, (SysFields.Id, "E" + Guid.NewGuid().ToString("N")[..10]), (SysFields.Name, "Linked"),
                    ("dept_rowid", Guid.Empty), ("user_rowid", userRowId));

            public void InsertRole(string companyId, string roleId, Guid userRowId)
            {
                Guid role = Insert("st_role", companyId, (SysFields.Id, roleId), (SysFields.Name, "Role " + roleId));
                Insert("st_user_role", companyId, (SysFields.MasterRowId, role), ("user_rowid", userRowId), ("role_id", roleId));
            }

            private Guid Insert(string table, string companyId, params (string Column, object Value)[] values)
            {
                Guid rowId = Guid.NewGuid();
                (string Column, object Value)[] all = [(SysFields.RowId, rowId), (SysFields.CompanyId, companyId), .. values];
                string columns = string.Join(", ", all.Select(item => Q(item.Column)));
                string placeholders = string.Join(", ", all.Select((_, index) => $"{{{index}}}"));
                Execute($"INSERT INTO {Q(table)} ({columns}) VALUES ({placeholders})", [.. all.Select(item => item.Value)]);
                return rowId;
            }

            public int Count(string table, string companyId)
                => ValueUtilities.CInt(fx.NewDbAccess(DatabaseId).Execute(new DbCommandSpec(DbCommandKind.Scalar,
                    $"SELECT COUNT(*) FROM {Q(table)} WHERE {Q(SysFields.CompanyId)} = {{0}}", companyId)).Scalar!);

            public void Delete()
            {
                foreach (string table in s_tables)
                    Execute($"DELETE FROM {Q(table)} WHERE {Q(SysFields.CompanyId)} IN ({{0}}, {{1}}, {{2}})", Head, A, B);
            }

            private void Execute(string sql, params object[] values)
                => fx.NewDbAccess(DatabaseId).Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, values));

            private string Q(string identifier) => databaseType.QuoteIdentifier(identifier);
        }
    }
}
