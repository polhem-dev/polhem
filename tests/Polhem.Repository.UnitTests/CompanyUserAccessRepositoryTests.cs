using System.ComponentModel;
using System.Data;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Core.Security;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Filters;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.Repository.Abstractions.System;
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
    /// <remarks>Every case runs in each provider's company database, with the companies together and with one of them in another
    /// provider's, under company ids of its own.</remarks>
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
            OutsideGroup,
            ProjectionIsNoAccount,
            ProjectionFollowsAccount,
            RebuildRepairs,
            FormsRefuseProjections,
            FailedAddGrantsNothing,
            LeftoverRolesAreDeleted,
            OwnAccountWins,
            HeadDatabaseUnavailable,
        }

        /// <summary>The cases that need companies in different databases.</summary>
        private static readonly Case[] s_acrossDatabases =
        [
            Case.ProjectionIsNoAccount, Case.ProjectionFollowsAccount, Case.RebuildRepairs, Case.FormsRefuseProjections,
            Case.FailedAddGrantsNothing, Case.LeftoverRolesAreDeleted, Case.HeadDatabaseUnavailable,
        ];

        /// <summary>Which databases the companies of the group are in. The other company, <c>b</c>, stays with the head company.</summary>
        public enum DatabaseLayout
        {
            /// <summary>Every company in the provider's database.</summary>
            Shared,

            /// <summary>The head company in the provider's database and <c>a</c> in a SQLite one.</summary>
            CompanyElsewhere,

            /// <summary>The head company in a SQLite database and <c>a</c> in the provider's.</summary>
            HeadElsewhere,
        }

        public static TheoryData<Case, DatabaseLayout> Cases => Combine(Enum.GetValues<DatabaseLayout>());

        // SQLite has no second provider that every run has; the other providers' cases cover it from both sides.
        public static TheoryData<Case, DatabaseLayout> SharedCases => Combine(DatabaseLayout.Shared);

        private static TheoryData<Case, DatabaseLayout> Combine(params DatabaseLayout[] layouts)
        {
            var data = new TheoryData<Case, DatabaseLayout>();
            foreach (var testCase in Enum.GetValues<Case>())
            {
                foreach (var layout in layouts.Where(layout => layout != DatabaseLayout.Shared || !s_acrossDatabases.Contains(testCase))) { data.Add(testCase, layout); }
            }
            return data;
        }

        [DbTheory(DatabaseType.SQLServer)]
        [MemberData(nameof(Cases))]
        [DisplayName("SQL Server: the head company's grants behave as declared")]
        public void Grants_SqlServer(Case testCase, DatabaseLayout layout) => Run(DatabaseType.SQLServer, testCase, layout);

        [DbTheory(DatabaseType.SQLite)]
        [MemberData(nameof(SharedCases))]
        [DisplayName("SQLite: the head company's grants behave as declared")]
        public void Grants_Sqlite(Case testCase, DatabaseLayout layout) => Run(DatabaseType.SQLite, testCase, layout);

        [DbTheory(DatabaseType.PostgreSQL)]
        [MemberData(nameof(Cases))]
        [DisplayName("PostgreSQL: the head company's grants behave as declared")]
        public void Grants_PostgreSql(Case testCase, DatabaseLayout layout) => Run(DatabaseType.PostgreSQL, testCase, layout);

        [DbTheory(DatabaseType.MySQL)]
        [MemberData(nameof(Cases))]
        [DisplayName("MySQL: the head company's grants behave as declared")]
        public void Grants_MySql(Case testCase, DatabaseLayout layout) => Run(DatabaseType.MySQL, testCase, layout);

        [DbTheory(DatabaseType.Oracle)]
        [MemberData(nameof(Cases))]
        [DisplayName("Oracle: the head company's grants behave as declared")]
        public void Grants_Oracle(Case testCase, DatabaseLayout layout) => Run(DatabaseType.Oracle, testCase, layout);

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A change of grants does not wait for an account of a company it does not name, so two groups in one database cannot deadlock")]
        public async Task ChangeGrants_AccountOfOtherGroupLocked_DoesNotWait()
        {
            Group group = new(_fx, DatabaseType.SQLServer, DatabaseLayout.Shared), other = new(_fx, DatabaseType.SQLServer, DatabaseLayout.Shared);
            using var held = TestGroup.HoldDatabase(DatabaseType.SQLServer);
            try
            {
                Guid alice = group.InsertUser(group.Head, "alice"), elsewhere = other.InsertUser(other.Head, "alice");
                // The grant makes a query that joins the two tables read the locked account whichever table it starts from.
                other.InsertGrant(group.A, elsewhere);
                Task<CompanyGrantChange> changing;
                bool finished;
                using (var connection = _fx.GetRequiredService<IDbConnectionManager>().CreateConnection(other.DatabaseOf(other.Head)))
                {
                    await connection.OpenAsync();
                    using var transaction = connection.BeginTransaction();
                    new DbAccess(connection, DatabaseType.SQLServer).Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                        "UPDATE st_user SET enabled = enabled WHERE sys_rowid = {0}", elsewhere), transaction);
                    changing = Task.Run(() => group.Repository().ChangeGrants(alice, [group.In(group.A)], []));
                    finished = await Task.WhenAny(changing, Task.Delay(TimeSpan.FromSeconds(10))) == changing;
                }

                Assert.Equal([group.A], (await changing).Added);
                Assert.True(finished, "The change waited for the account of the other group.");
            }
            finally
            {
                group.Delete();
                other.Delete();
            }
        }

        private void Run(DatabaseType databaseType, Case testCase, DatabaseLayout layout)
        {
            var group = new Group(_fx, databaseType, layout);
            using var held = TestGroup.HoldDatabase(group.HeadType);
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
                    case Case.OutsideGroup: OutsideGroup(group); break;
                    case Case.ProjectionIsNoAccount: ProjectionIsNoAccount(group); break;
                    case Case.ProjectionFollowsAccount: ProjectionFollowsAccount(group); break;
                    case Case.RebuildRepairs: RebuildRepairs(group); break;
                    case Case.FormsRefuseProjections: FormsRefuseProjections(group); break;
                    case Case.FailedAddGrantsNothing: FailedAddGrantsNothing(group); break;
                    case Case.LeftoverRolesAreDeleted: LeftoverRolesAreDeleted(group); break;
                    case Case.OwnAccountWins: OwnAccountWins(group); break;
                    case Case.HeadDatabaseUnavailable: HeadDatabaseUnavailable(group); break;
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

            var added = group.Repository().ChangeGrants(alice, [group.In(group.A), group.In(group.B)], []);
            Assert.True(added.AccountFound);
            Assert.Equal([group.A, group.B], added.Added.Order());
            Assert.Equal([group.A, group.B], group.Repository().ListGrants(alice).Where(g => g.Enabled).Select(g => g.CompanyId).Order());
            Assert.Equal("alice", Assert.Single(group.Repository().ListGroupAccounts(group.DatabaseOf(group.A), group.A)).Account.UserId);
            Assert.NotNull(group.Users().FindAccount(group.DatabaseOf(group.A), group.A, "alice"));

            var removed = group.Repository().ChangeGrants(alice, [], [group.In(group.A)]);
            Assert.Equal([group.A], removed.Removed);
            Assert.Empty(group.Repository().ChangeGrants(alice, [], [group.In(group.A)]).Removed);
            Assert.Equal(group.B, Assert.Single(group.Repository().ListGrants(alice)).CompanyId);
            Assert.Empty(group.Repository().ListGroupAccounts(group.DatabaseOf(group.A), group.A));
            Assert.Null(group.Users().FindAccount(group.DatabaseOf(group.A), group.A, "alice"));
        }

        private static void RemovalTakesRolesAlong(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.InsertRole(group.A, "stale", alice);
            group.Repository().ChangeGrants(alice, [group.In(group.A), group.In(group.B)], []);
            Assert.Empty(Assert.Single(group.Repository().ListGroupAccounts(group.DatabaseOf(group.A), group.A)).RoleNames);

            group.InsertRole(group.A, "acct", alice);
            group.InsertRole(group.B, "acct", alice);
            group.InsertRole(group.Head, "acct", alice);
            Assert.Equal(["Role acct"], Assert.Single(group.Repository().ListGroupAccounts(group.DatabaseOf(group.A), group.A)).RoleNames);

            var change = group.Repository().ChangeGrants(alice, [], [group.In(group.A)]);

            // Roles in another database are the caller's to delete, once the sessions there have ended.
            Assert.Equal(group.IsApart ? [group.A] : [], change.RolesToDelete.Select(item => item.CompanyId));
            Assert.Equal(group.IsApart ? 1 : 0, group.Count("st_user_role", group.A));
            foreach (var company in change.RolesToDelete) { group.Repository().DeleteRoles(company, alice); }

            Assert.Equal(0, group.Count("st_user_role", group.A));
            Assert.Equal(1, group.Count("st_user_role", group.B));
            Assert.Equal(1, group.Count("st_user_role", group.Head));
        }

        private static void DisabledStaysDisabled(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            Assert.False(group.Repository().SetGrantEnabled(group.A, alice, false));
            group.Repository().ChangeGrants(alice, [group.In(group.A), group.In(group.B)], []);
            group.InsertRole(group.A, "acct", alice);

            Assert.True(group.Repository().SetGrantEnabled(group.A, alice, false));
            Assert.Null(group.Users().FindAccount(group.DatabaseOf(group.A), group.A, "alice"));
            Assert.NotNull(group.Users().FindAccount(group.DatabaseOf(group.B), group.B, "alice"));

            Assert.Empty(group.Repository().ChangeGrants(alice, [group.In(group.A)], []).Added);
            var row = Assert.Single(group.Repository().ListGroupAccounts(group.DatabaseOf(group.A), group.A));
            Assert.False(row.GrantEnabled);
            Assert.Equal(["Role acct"], row.RoleNames);

            Assert.True(group.Repository().SetGrantEnabled(group.A, alice, true));
            Assert.NotNull(group.Users().FindAccount(group.DatabaseOf(group.A), group.A, "alice"));
        }

        private static void OnlyHeadAccounts(Group group)
        {
            group.InsertUser(group.Head, "alice");
            Guid bob = group.InsertUser(group.A, "bob");
            Guid copy = group.InsertUser(group.Head, "copy", projection: true);

            foreach (Guid rowId in new[] { bob, copy, Guid.NewGuid() })
                Assert.False(group.Repository().ChangeGrants(rowId, [group.In(group.B)], []).AccountFound);

            Assert.Equal(0, group.Count("st_user_access", group.B));
            Assert.Throws<ArgumentException>(() => group.Repository().ChangeGrants(bob, [group.In(group.Head)], []));
        }

        private static void LoginIdTakenByOwned(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.InsertUser(group.A, "ALICE");

            Assert.Equal([group.A], group.Repository().ChangeGrants(alice, [group.In(group.A)], []).ConflictingCompanies);
            Assert.Equal(0, group.Count("st_user_access", group.A));
        }

        private static void LoginIdTakenByGranted(Group group)
        {
            // Two accounts of the head company cannot share a login id, but a database that compares exactly lets two that
            // differ in case in.
            if (group.ComparesIgnoringCase) { return; }
            Guid alice = group.InsertUser(group.Head, "alice"), upper = group.InsertUser(group.Head, "ALICE");
            group.Repository().ChangeGrants(alice, [group.In(group.A)], []);

            Assert.Equal([group.A], group.Repository().ChangeGrants(upper, [group.In(group.A)], []).ConflictingCompanies);
            Assert.Equal(1, group.Count("st_user_access", group.A));
        }

        private static void ConflictChangesNothing(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(alice, [group.In(group.B)], []);
            group.InsertUser(group.A, "alice");

            var change = group.Repository().ChangeGrants(alice, [group.In(group.A)], [group.In(group.B)]);

            Assert.Equal([group.A], change.ConflictingCompanies);
            Assert.Empty(change.Removed);
            Assert.Equal(1, group.Count("st_user_access", group.B));
        }

        private static void NewAccountTakesGrantedLoginId(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(alice, [group.In(group.A)], []);
            group.Repository().SetGrantEnabled(group.A, alice, false);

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
                    () => { start.SignalAndWait(); granted = group.Repository().ChangeGrants(rowId, [group.In(group.A)], []).Added.Count == 1; },
                    () =>
                    {
                        start.SignalAndWait();
                        created = Record.Exception(() => group.SaveNewAccount(group.A, userId)) is not UserMessageException;
                    });

                Assert.True(group.IsApart ? granted | created : granted ^ created, $"granted: {granted}, created: {created}");
                Assert.Equal(created ? group.A : group.Head, group.Users().FindAccount(group.DatabaseOf(group.A), group.A, userId)?.OwnerCompanyId);
            }
        }

        private static void EmployeeNamesGrantedAccount(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice"), carol = group.InsertUser(group.Head, "carol");
            group.Repository().ChangeGrants(alice, [group.In(group.A)], []);
            Guid linked = group.InsertEmployee(group.A, alice), foreign = group.InsertEmployee(group.A, carol);
            Guid ownBob = group.InsertEmployee(group.A, group.InsertUser(group.A, "bob"));

            Assert.Equal("alice", group.LinkedLoginId(linked));
            Assert.Equal(string.Empty, group.LinkedLoginId(foreign));
            Assert.Equal("bob", group.LinkedLoginId(ownBob));

            // The record goes on naming the person while the company keeps the account out.
            group.Repository().SetGrantEnabled(group.A, alice, false);
            Assert.Equal("alice", group.LinkedLoginId(linked));

            // Without a grant the projection is still there to name the person.
            group.Repository().ChangeGrants(alice, [], [group.In(group.A)]);
            Assert.Null(group.Users().FindAccount(group.DatabaseOf(group.A), group.A, "alice"));
            Assert.Equal(group.IsApart ? "alice" : string.Empty, group.LinkedLoginId(linked));
        }

        private static void OutsideGroup(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(alice, [group.In(group.A)], []);
            var repository = group.Repository(isGroup: false);

            Assert.Empty(repository.ListGrants(alice));
            Assert.Empty(repository.ListGroupAccounts(group.DatabaseOf(group.A), group.A));
            Assert.Throws<InvalidOperationException>(() => repository.ChangeGrants(alice, [group.In(group.B)], [group.In(group.A)]));
            Assert.Throws<InvalidOperationException>(() => repository.SetGrantEnabled(group.A, alice, false));
            Assert.Equal(0, group.Count("st_user_access", group.B));
            Assert.True(Assert.Single(group.Repository().ListGrants(alice)).Enabled);
        }

        private static void ProjectionIsNoAccount(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(alice, [group.In(group.A)], []);
            string databaseId = group.DatabaseOf(group.A);
            Assert.Equal(("alice", true, true), group.Projection(alice));

            // Someone with access to the company's database gives the copy a password and another login id, and moves it to
            // the company.
            group.UpdateIn(group.A, alice, ("password", PasswordHasher.HashPassword("stolen")), (SysFields.Id, "mallory"), (SysFields.CompanyId, group.A));
            var users = group.Users();
            Assert.False(users.VerifyPassword(databaseId, alice, "stolen", out _));
            Assert.Null(users.FindAccount(databaseId, group.A, "mallory"));
            Assert.Empty(users.ListOwned(databaseId, group.A));
            Assert.Equal(string.Empty, users.GetUserId(databaseId, alice));
            Assert.Equal(group.Head, users.FindAccount(databaseId, group.A, "alice")?.OwnerCompanyId);

            group.DeleteIn(group.A, alice);
            Assert.Equal(alice, users.FindAccount(databaseId, group.A, "alice")?.RowId);
            Assert.Equal("alice", Assert.Single(group.Repository().ListGroupAccounts(databaseId, group.A)).Account.UserId);

            // The projection of an account without a grant lets nobody in.
            group.Repository().ChangeGrants(alice, [], [group.In(group.A)]);
            group.Projections().Upsert(databaseId, alice);
            Assert.Null(users.FindAccount(databaseId, group.A, "alice"));
            Assert.Null(users.FindAccount(databaseId, group.A, alice));
        }

        private static void ProjectionFollowsAccount(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice"), carol = group.InsertUser(group.Head, "carol");
            string databaseId = group.DatabaseOf(group.A);
            group.Repository().ChangeGrants(alice, [group.In(group.A), group.In(group.B)], []);
            var projections = group.Projections();

            Assert.False(projections.Upsert(databaseId, alice));
            Assert.False(projections.Upsert(group.DatabaseOf(group.B), alice));
            Assert.False(projections.Refresh(databaseId, carol));
            Assert.Null(group.Projection(carol));

            group.UpdateIn(group.Head, alice, (SysFields.Name, "Alice Renamed"), ("enabled", false));
            Assert.True(projections.Refresh(databaseId, alice));
            Assert.Equal(("Alice Renamed", false, true), group.Projection(alice));

            // An account of the company itself with the same row id is never turned into a copy.
            Guid own = group.InsertUser(group.A, "own");
            group.InsertUser(group.Head, "twin", rowId: own);
            Assert.Throws<InvalidOperationException>(() => projections.Upsert(databaseId, own));
            Assert.Equal(("own", true, false), group.Projection(own));

            // Grants of one account to companies in one database at the same time write one copy. The shared in-memory SQLite
            // database of the tests fails a concurrent write instead of waiting for it.
            if (group.TypeOf(group.A) != DatabaseType.SQLite)
            {
                for (int round = 0; round < 5; round++)
                {
                    Guid dora = group.InsertUser(group.Head, "dora" + round);
                    Parallel.For(0, 4, _ => group.Projections().Upsert(databaseId, dora));
                    Assert.Equal(("dora" + round, true, true), group.Projection(dora));
                }
            }

            // A new account cannot take the row id of a head-company account, which would leave no place for its copy.
            Assert.Throws<InvalidOperationException>(() => group.SaveNewAccount(group.A, "squatter", carol));
            Assert.Null(group.Projection(carol));
        }

        private static void RebuildRepairs(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice"), bella = group.InsertUser(group.Head, "bella");
            Guid carol = group.InsertUser(group.Head, "carol"), dora = group.InsertUser(group.Head, "dora");
            group.InsertUser(group.Head, "erin");
            Guid gone = group.InsertUser(group.Head, "gone"), own = group.InsertUser(group.A, "own");
            foreach (Guid rowId in new[] { alice, bella, carol, dora, gone })
                group.Repository().ChangeGrants(rowId, [group.In(group.A)], []);
            group.Repository().SetGrantEnabled(group.A, carol, false);
            group.Repository().ChangeGrants(dora, [], [group.In(group.A)]);

            // Two copies hold each other's login id, one is missing, one is outdated without a grant, and the last one's
            // account is gone while another account has taken its login id.
            group.UpdateIn(group.A, alice, (SysFields.Id, "swap"));
            group.UpdateIn(group.A, bella, (SysFields.Id, "alice"), ("password", "x"));
            group.UpdateIn(group.A, alice, (SysFields.Id, "bella"), (SysFields.Name, "Nobody"));
            group.DeleteIn(group.A, carol);
            group.UpdateIn(group.A, dora, (SysFields.Name, "Outdated"));
            group.DeleteIn(group.Head, gone);
            Guid heir = group.InsertUser(group.Head, "gone");
            group.Repository().ChangeGrants(heir, [group.In(group.A)], []);
            group.DeleteIn(group.A, heir);

            Assert.Equal(5, group.Projections().Rebuild(group.In(group.A)));

            Assert.Equal([("alice", "alice"), ("bella", "bella"), ("carol", "carol"), ("dora", "dora"), ("gone", "gone")],
                new[] { alice, bella, carol, dora, heir }.Select(rowId => (group.UserIdIn(group.A, rowId), group.Projection(rowId)!.Value.Name)));
            Assert.Equal("gone", group.Projection(gone)!.Value.Name);
            Assert.Equal(("own", true, false), group.Projection(own));
            Assert.Equal(0, group.Projections().Rebuild(group.In(group.A)));
            Assert.Equal(0, group.Projections().Rebuild(group.In(group.B)));

            // A granted account's row id held by an account of the company is reported and left alone.
            group.DeleteIn(group.A, alice);
            group.InsertUser(group.A, "blocker", rowId: alice);
            Assert.Throws<InvalidOperationException>(() => group.Projections().Rebuild(group.In(group.A)));
            Assert.Equal(("blocker", true, false), group.Projection(alice));
        }

        private static void FormsRefuseProjections(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(alice, [group.In(group.A)], []);
            var form = group.Form(SysProgIds.User, group.A);

            Assert.Empty(form.GetList("sys_id", null, null).Table!.Rows);
            // The record as the head company reads it, sent to the company that has only the copy.
            var dataSet = group.Form(SysProgIds.User, group.Head).GetData(alice)!;
            dataSet.AcceptChanges();
            dataSet.Tables[SysProgIds.User]!.Rows[0][SysFields.Name] = "Forged";
            Record.Exception(() => form.Save(dataSet));
            Record.Exception(() => form.Delete(alice));

            Assert.Equal(("alice", true, true), group.Projection(alice));
        }

        private static void FailedAddGrantsNothing(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            void AssertNothingGranted()
            {
                Assert.Equal(0, group.Count("st_user_access", group.A) + group.Count("st_user_access", group.B));
                Assert.Null(group.Users().FindAccount(group.DatabaseOf(group.A), group.A, "alice"));
            }

            // The company's database does not answer.
            Assert.NotNull(Record.Exception(() => group.Repository().ChangeGrants(alice,
                [group.In(group.B), new CompanyDatabase(group.A, "no_such_database")], [])));
            AssertNothingGranted();

            // The roles are cleared and then the projection cannot be written.
            group.InsertRole(group.A, "stale", alice);
            group.InsertUser(group.A, "blocker", rowId: alice);
            Assert.Throws<InvalidOperationException>(() => group.Repository().ChangeGrants(alice, [group.In(group.B), group.In(group.A)], []));
            AssertNothingGranted();

            // The next attempt finds nothing in its way.
            group.DeleteIn(group.A, alice);
            Assert.Equal(2, group.Repository().ChangeGrants(alice, [group.In(group.B), group.In(group.A)], []).Added.Count);
            Assert.Equal(0, group.Count("st_user_role", group.A));
        }

        private static void LeftoverRolesAreDeleted(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(alice, [group.In(group.A)], []);
            group.InsertRole(group.A, "acct", alice);

            // The caller deletes the grant and then fails to delete the roles.
            group.Repository().ChangeGrants(alice, [], [group.In(group.A)]);
            Assert.Equal(1, group.Count("st_user_role", group.A));
            Assert.Null(group.Users().FindAccount(group.DatabaseOf(group.A), group.A, "alice"));

            var again = group.Repository().ChangeGrants(alice, [], [group.In(group.A)]);
            Assert.Empty(again.Removed);
            Assert.Equal(group.A, Assert.Single(again.RolesToDelete).CompanyId);

            group.Repository().ChangeGrants(alice, [group.In(group.A)], []);
            Assert.Empty(Assert.Single(group.Repository().ListGroupAccounts(group.DatabaseOf(group.A), group.A)).RoleNames);
            Assert.Throws<ArgumentException>(() => group.Repository().DeleteRoles(group.In(group.Head), alice));
        }

        private static void OwnAccountWins(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(alice, [group.In(group.A)], []);
            Guid own = group.InsertUser(group.A, "Alice");
            string databaseId = group.DatabaseOf(group.A);

            Assert.Equal(own, group.Users().FindAccount(databaseId, group.A, "Alice")?.RowId);
            Assert.NotEqual(alice, group.Users().FindAccount(databaseId, group.A, "alice")?.RowId);
            Assert.Null(group.Users().FindAccount(databaseId, group.A, alice));
            Assert.Equal([own], group.Users().ListAccessible(databaseId, group.A).Select(account => account.RowId));
        }

        private static void HeadDatabaseUnavailable(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice"), bob = group.InsertUser(group.A, "bob");
            group.Repository().ChangeGrants(alice, [group.In(group.A)], []);
            string databaseId = group.DatabaseOf(group.A);
            var users = group.Users(headDatabaseId: "no_such_database");

            Assert.Equal(bob, users.FindAccount(databaseId, group.A, "bob")?.RowId);
            Assert.Equal(bob, users.FindAccount(databaseId, group.A, bob)?.RowId);
            Assert.False(users.VerifyPassword(databaseId, bob, "wrong", out _));
            Assert.NotNull(Record.Exception(() => users.FindAccount(databaseId, group.A, "alice")));
        }

        /// <summary>A head company, <c>a</c> in the database the layout says, and <c>b</c> next to the head company.</summary>
        private sealed class Group(SharedDbFixture fx, DatabaseType databaseType, DatabaseLayout layout)
        {
            private readonly string _suffix = Guid.NewGuid().ToString("N")[..8];

            public DatabaseType HeadType => layout == DatabaseLayout.HeadElsewhere ? DatabaseType.SQLite : databaseType;
            public DatabaseType TypeOf(string companyId) => companyId == A && layout == DatabaseLayout.CompanyElsewhere ? DatabaseType.SQLite
                : companyId == A ? databaseType : HeadType;

            public bool IsApart => layout != DatabaseLayout.Shared;
            public string DatabaseOf(string companyId) => TestDbConventions.GetDatabaseId(TypeOf(companyId), DbCategoryIds.Company);
            public CompanyDatabase In(string companyId) => new(companyId, DatabaseOf(companyId));
            public string Head => "h" + _suffix;
            public string A => "a" + _suffix;
            public string B => "b" + _suffix;
            public bool ComparesIgnoringCase => HeadType is DatabaseType.SQLServer or DatabaseType.MySQL or DatabaseType.SQLite;

            private IRepositoryContext Context(bool isGroup = true, string? headDatabaseId = null)
                => TestRepositoryContext.Create(
                    fx.GetRequiredService<IDbConnectionManager>(),
                    defineAccess: fx.GetRequiredService<IDefineAccess>(),
                    dbAccessFactory: fx.GetRequiredService<IDbAccessFactory>(),
                    services: new TestOverrideServiceProvider(TestRepositoryContext.CreateServices(),
                        (typeof(GroupDeployment), TestGroup.Deployment(Head, isGroup)),
                        (typeof(ICompanyInfoService), new TestCompanyInfoService((Head, headDatabaseId ?? DatabaseOf(Head))))));

            public CompanyUserAccessRepository Repository(bool isGroup = true) => new(Context(isGroup), Guid.Empty, string.Empty);

            public CompanyUserRepository Users(string? headDatabaseId = null) => new(Context(headDatabaseId: headDatabaseId), Guid.Empty, string.Empty);

            public CompanyUserProjection Projections() => new(Context(), Guid.Empty, string.Empty);

            public DataFormRepository Form(string progId, string companyId)
                => new(Context(), progId, fx.GetRequiredService<IDefineAccess>().GetFormSchema(progId), DatabaseOf(companyId), companyId);

            public void SaveNewAccount(string companyId, string userId, Guid? rowId = null)
            {
                var repository = Form(SysProgIds.User, companyId);
                var dataSet = repository.GetNewData(string.Empty);
                var row = dataSet.Tables[SysProgIds.User]!.Rows[0];
                row[SysFields.Id] = userId;
                row[SysFields.Name] = userId;
                if (rowId is { } chosen) { row[SysFields.RowId] = chosen; }
                repository.Save(dataSet);
            }

            public string LinkedLoginId(Guid employeeRowId)
            {
                var table = Form(EmployeeForm, A).GetList("sys_id,ref_user_id", FilterCondition.Equal(SysFields.RowId, employeeRowId), null).Table!;
                return ValueUtilities.CStr(Assert.Single(table.Rows.Cast<DataRow>())["ref_user_id"]);
            }

            public Guid InsertUser(string companyId, string userId, bool projection = false, Guid? rowId = null)
                => Insert("st_user", companyId, rowId ?? Guid.NewGuid(), (SysFields.Id, userId), (SysFields.Name, userId), ("password", " "), ("email", " "), ("note", " "),
                    ("time_zone", " "), ("culture", " "), ("enabled", true), ("is_projection", projection));

            /// <summary>Stores a grant without the checks of the repository; every company must be in the same database.</summary>
            public void InsertGrant(string companyId, Guid userRowId)
                => Insert("st_user_access", companyId, Guid.NewGuid(), ("user_rowid", userRowId), ("enabled", true));

            public Guid InsertEmployee(string companyId, Guid userRowId)
                => Insert("st_employee", companyId, Guid.NewGuid(), (SysFields.Id, "E" + Guid.NewGuid().ToString("N")[..10]), (SysFields.Name, "Linked"),
                    ("dept_rowid", Guid.Empty), ("user_rowid", userRowId));

            public void InsertRole(string companyId, string roleId, Guid userRowId)
            {
                Guid role = Insert("st_role", companyId, Guid.NewGuid(), (SysFields.Id, roleId), (SysFields.Name, "Role " + roleId));
                Insert("st_user_role", companyId, Guid.NewGuid(), (SysFields.MasterRowId, role), ("user_rowid", userRowId), ("role_id", roleId));
            }

            private Guid Insert(string table, string companyId, Guid rowId, params (string Column, object Value)[] values)
            {
                string Q(string identifier) => TypeOf(companyId).QuoteIdentifier(identifier);
                (string Column, object Value)[] all = [(SysFields.RowId, rowId), (SysFields.CompanyId, companyId), .. values];
                string columns = string.Join(", ", all.Select(item => Q(item.Column)));
                string placeholders = string.Join(", ", all.Select((_, index) => $"{{{index}}}"));
                Execute(companyId, $"INSERT INTO {Q(table)} ({columns}) VALUES ({placeholders})", [.. all.Select(item => item.Value)]);
                return rowId;
            }

            // The grants to a company are in the head company's database, whatever company they name.
            public int Count(string table, string companyId)
            {
                string holder = table == "st_user_access" ? Head : companyId;
                string Q(string identifier) => TypeOf(holder).QuoteIdentifier(identifier);
                return ValueUtilities.CInt(fx.NewDbAccess(DatabaseOf(holder)).Execute(new DbCommandSpec(DbCommandKind.Scalar,
                    $"SELECT COUNT(*) FROM {Q(table)} WHERE {Q(SysFields.CompanyId)} = {{0}}", companyId)).Scalar!);
            }

            /// <summary>Reads the row with an account's row id in the database of <c>a</c>.</summary>
            public (string Name, bool Enabled, bool IsProjection)? Projection(Guid rowId)
                => Read(rowId) is { } row
                    ? (ValueUtilities.CStr(row[SysFields.Name]).Trim(), ValueUtilities.CBool(row["enabled"]), ValueUtilities.CBool(row["is_projection"]))
                    : null;

            public string UserIdIn(string companyId, Guid rowId)
            {
                Assert.Equal(A, companyId);
                return ValueUtilities.CStr(Read(rowId)![SysFields.Id]);
            }

            private DataRow? Read(Guid rowId)
            {
                string Q(string identifier) => TypeOf(A).QuoteIdentifier(identifier);
                return fx.NewDbAccess(DatabaseOf(A)).Execute(new DbCommandSpec(DbCommandKind.DataTable,
                    $"SELECT * FROM {Q("st_user")} WHERE {Q(SysFields.RowId)} = {{0}}", rowId)).Table!.Rows.Cast<DataRow>().SingleOrDefault();
            }

            public void UpdateIn(string companyId, Guid rowId, params (string Column, object Value)[] values)
            {
                string Q(string identifier) => TypeOf(companyId).QuoteIdentifier(identifier);
                string assignments = string.Join(", ", values.Select((item, index) => $"{Q(item.Column)} = {{{index}}}"));
                Execute(companyId, $"UPDATE {Q("st_user")} SET {assignments} WHERE {Q(SysFields.RowId)} = {{{values.Length}}}",
                    [.. values.Select(item => item.Value), rowId]);
            }

            public void DeleteIn(string companyId, Guid rowId)
            {
                string Q(string identifier) => TypeOf(companyId).QuoteIdentifier(identifier);
                Execute(companyId, $"DELETE FROM {Q("st_user")} WHERE {Q(SysFields.RowId)} = {{0}}", rowId);
            }

            public void Delete()
            {
                foreach (string holder in new[] { Head, A })
                {
                    string Q(string identifier) => TypeOf(holder).QuoteIdentifier(identifier);
                    foreach (string table in s_tables)
                        Execute(holder, $"DELETE FROM {Q(table)} WHERE {Q(SysFields.CompanyId)} IN ({{0}}, {{1}}, {{2}})", Head, A, B);
                }
            }

            private void Execute(string companyId, string sql, params object[] values)
                => fx.NewDbAccess(DatabaseOf(companyId)).Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, values));
        }
    }
}
