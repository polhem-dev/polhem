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
            OtherTenantIsApart,
            TenantChangeNeedsNoGrants,
            DisabledHeadLetsNobodyIn,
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
                group.Store();
                other.Store();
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
                    changing = Task.Run(() => group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], []));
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

        [DbTheory(DatabaseType.SQLServer)]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("A grant can be deleted while a list of grants waits for it, and the list then goes on without it")]
        public Task GrantList_GrantDeletedMeanwhile_DoesNotDeadlock(bool ofAccount)
            => RunListDuringDelete("st_user_access", "enabled = 0", (group, alice) => ofAccount
                ? [.. group.Repository().ListGrants(group.Head, alice).Select(grant => grant.CompanyId)]
                : [.. group.Repository().ListGroupAccounts(group.DatabaseOf(group.A), group.A).Select(row => row.Account.UserId)]);

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A role can be deleted while the list of group accounts waits for its name, and the list then shows the role id")]
        public Task ListGroupAccounts_RoleDeletedMeanwhile_DoesNotDeadlock()
            => RunListDuringDelete("st_role", "sys_name = 'x'",
                (group, _) => [.. Assert.Single(group.Repository().ListGroupAccounts(group.DatabaseOf(group.A), group.A)).RoleNames], "acct");

        public enum GrantRead
        {
            SignInByLoginId,
            SignInByRowId,
            ListAccessible,
        }

        [DbTheory(DatabaseType.SQLServer)]
        [InlineData(GrantRead.SignInByLoginId)]
        [InlineData(GrantRead.SignInByRowId)]
        [InlineData(GrantRead.ListAccessible)]
        [DisplayName("A grant can be deleted while a sign-in or the list of accounts waits for it, and the account is then not let in")]
        public Task GrantedAccount_GrantDeletedMeanwhile_DoesNotDeadlock(GrantRead read)
            => RunListDuringDelete("st_user_access", "enabled = 0", (group, alice) =>
            {
                string databaseId = group.DatabaseOf(group.A);
                CompanyUserRow?[] found = read switch
                {
                    GrantRead.SignInByLoginId => [group.Users().FindAccount(databaseId, group.A, "alice")],
                    GrantRead.SignInByRowId => [group.Users().FindAccount(databaseId, group.A, alice)],
                    _ => [.. group.Users().ListAccessible(databaseId, group.A)],
                };
                return [.. found.OfType<CompanyUserRow>().Select(account => account.UserId)];
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A grant can be deleted while a change of grants of the same account waits for it, and the change is then stored")]
        public Task ChangeGrants_GrantDeletedMeanwhile_DoesNotDeadlock()
            => RunListDuringDelete("st_user_access", "enabled = 0",
                (group, alice) => [.. group.Repository().ChangeGrants(group.Head, alice, [group.In(group.B)], []).Added.Select(id => id[..1])], "b");

        // The writer changes the row of company `a` first and deletes it once the list waits; an update that changes nothing does not
        // make every reader wait. The updated column is in no index, so a list that reads an index and then the row has locked the
        // row's key in the index by then, and the delete needs that key.
        private async Task RunListDuringDelete(string table, string assignment, Func<Group, Guid, string[]> list, params string[] expected)
        {
            Group group = new(_fx, DatabaseType.SQLServer, DatabaseLayout.Shared);
            using var held = TestGroup.HoldDatabase(DatabaseType.SQLServer);
            try
            {
                group.Store();
                Guid alice = group.InsertUser(group.Head, "alice");
                group.InsertGrant(group.A, alice);
                group.InsertRole(group.A, "acct", alice);
                // SQL Server scans a table with few rows whatever the query says, and a scan locks no index.
                group.InsertManyRoles(group.B);
                group.InsertManyGrants(group.B);
                using var connection = _fx.GetRequiredService<IDbConnectionManager>().CreateConnection(group.DatabaseOf(group.A));
                await connection.OpenAsync();
                using var transaction = connection.BeginTransaction();
                var writer = new DbAccess(connection, DatabaseType.SQLServer);

                writer.Execute(new DbCommandSpec(DbCommandKind.NonQuery, $"UPDATE {table} SET {assignment} WHERE sys_company_id = {{0}}", group.A), transaction);
                var reading = Task.Run(() => list(group, alice));
                Assert.True(SpinWait.SpinUntil(() => IsWaitedFor(writer, transaction, table), TimeSpan.FromSeconds(15)), "The list never waited for the row.");
                writer.Execute(new DbCommandSpec(DbCommandKind.NonQuery, $"DELETE FROM {table} WHERE sys_company_id = {{0}}", group.A), transaction);
                await transaction.CommitAsync();

                Assert.Equal(expected, await reading.WaitAsync(TimeSpan.FromSeconds(30)));
            }
            finally
            {
                group.Delete();
            }
        }

        private static bool IsWaitedFor(DbAccess writer, global::System.Data.Common.DbTransaction transaction, string table)
            => ValueUtilities.CInt(writer.Execute(new DbCommandSpec(DbCommandKind.Scalar,
                "SELECT COUNT(*) FROM sys.dm_exec_requests r CROSS APPLY sys.dm_exec_sql_text(r.sql_handle) t " +
                "WHERE r.blocking_session_id = @@SPID AND t.text LIKE {0}", $"%{table}%"), transaction).Scalar!) > 0;

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Group accounts are ordered by login id without regard to case, also when one statement cannot name them all")]
        public void ListGroupAccounts_MoreThanOneStatement_OrderedByLoginId()
        {
            Group group = new(_fx, DatabaseType.SQLite, DatabaseLayout.Shared);
            using var held = TestGroup.HoldDatabase(DatabaseType.SQLite);
            try
            {
                group.Store();
                string[] expected = [.. Enumerable.Range(0, 501).Select(n => (n % 2 == 0 ? "u" : "U") + n.ToString("D3", global::System.Globalization.CultureInfo.InvariantCulture))];
                foreach (string userId in expected.Reverse()) { group.InsertGrant(group.A, group.InsertUser(group.Head, userId)); }

                Assert.Equal(expected, group.Repository().ListGroupAccounts(group.DatabaseOf(group.A), group.A).Select(row => row.Account.UserId));
            }
            finally
            {
                group.Delete();
            }
        }

        // PostgreSQL, because it tells two role ids apart by case.
        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("Each group account shows the name of its own role when two role ids differ only by case")]
        public void ListGroupAccounts_RoleIdsDifferByCase_ShowsOwnRole()
        {
            Group group = new(_fx, DatabaseType.PostgreSQL, DatabaseLayout.Shared);
            using var held = TestGroup.HoldDatabase(DatabaseType.PostgreSQL);
            try
            {
                group.Store();
                Guid alice = group.InsertUser(group.Head, "alice"), bob = group.InsertUser(group.Head, "bob");
                group.InsertGrant(group.A, alice);
                group.InsertGrant(group.A, bob);
                group.InsertRole(group.A, "acct", alice);
                group.InsertRole(group.A, "ACCT", bob);

                Assert.Equal(["Role acct", "Role ACCT"],
                    group.Repository().ListGroupAccounts(group.DatabaseOf(group.A), group.A).Select(row => Assert.Single(row.RoleNames)));
            }
            finally
            {
                group.Delete();
            }
        }

        // PostgreSQL, because it compares company ids by case.
        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("A company id in upper case finds the granted accounts as well")]
        public void GrantedAccount_CompanyIdInUpperCase_IsFound()
        {
            Group group = new(_fx, DatabaseType.PostgreSQL, DatabaseLayout.Shared);
            using var held = TestGroup.HoldDatabase(DatabaseType.PostgreSQL);
            try
            {
                group.Store();
                Guid alice = group.InsertUser(group.Head, "alice");
                group.InsertGrant(group.A, alice);
                group.InsertRole(group.A, "acct", alice);
                string databaseId = group.DatabaseOf(group.A), companyId = group.A.ToUpperInvariant();

                Assert.Equal([alice], group.Users().ListAccessible(databaseId, companyId).Select(account => account.RowId));
                Assert.Equal(alice, group.Users().FindAccount(databaseId, companyId, "alice")?.RowId);
                Assert.Equal(["Role acct"], Assert.Single(group.Repository().ListGroupAccounts(databaseId, companyId)).RoleNames);
            }
            finally
            {
                group.Delete();
            }
        }

        // PostgreSQL, because its readers do not wait for the lock: the grant is stored before the change of the tenant commits.
        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("A grant stored while the tenant loses its head company is taken back")]
        public async Task ChangeGrants_TenantChangesMeanwhile_TakesGrantBack()
        {
            Group group = new(_fx, DatabaseType.PostgreSQL, DatabaseLayout.Shared);
            using var held = TestGroup.HoldDatabase(DatabaseType.PostgreSQL);
            try
            {
                group.Store();
                Guid alice = group.InsertUser(group.Head, "alice");
                group.InsertGrant(group.B, alice);
                Task<CompanyGrantChange> changing;
                using (var connection = group.OpenCommon())
                {
                    using var transaction = connection.BeginTransaction();
                    new DbAccess(connection, DatabaseType.PostgreSQL).Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                        "UPDATE \"st_tenant\" SET \"head_company_id\" = {0} WHERE \"sys_id\" = {1}", string.Empty, group.Head), transaction);
                    changing = Task.Run(() => group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], [group.In(group.B)]));
                    string? Granted() => group.Repository().ListGrants(group.Head, alice).Single().CompanyId;
                    for (int i = 0; i < 100 && Granted() != group.A; i++) { await Task.Delay(100); }
                    Assert.Equal(group.A, Granted());
                    Assert.False(changing.IsCompleted);
                    await transaction.CommitAsync();
                }

                var change = await changing;
                Assert.Equal([group.A], change.TakenBack);
                Assert.Equal([group.B], change.Removed);
                Assert.Empty(change.Added);
                group.Dissolve();
                group.Form();
                Assert.Empty(group.Repository().ListGrants(group.Head, alice));
            }
            finally
            {
                group.Delete();
            }
        }

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("A grant stored after the change of a tenant counted them, and before it got the tenant's lock, refuses the change")]
        public async Task SetHeadCompany_GrantStoredMeanwhile_IsRefused()
        {
            Group group = new(_fx, DatabaseType.PostgreSQL, DatabaseLayout.Shared);
            using var held = TestGroup.HoldDatabase(DatabaseType.PostgreSQL);
            try
            {
                group.Store();
                Guid alice = group.InsertUser(group.Head, "alice");
                Task<TenantChangeOutcome> changing;
                using (var connection = group.OpenCommon())
                {
                    using var transaction = connection.BeginTransaction();
                    new DbAccess(connection, DatabaseType.PostgreSQL).Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                        "UPDATE \"st_tenant\" SET \"sys_name\" = \"sys_name\" WHERE \"sys_id\" = {0}", group.Head), transaction);
                    changing = Task.Run(() => group.Tenants().SetHeadCompany(group.Head, string.Empty));
                    // Time for the first count. A slower machine only makes that count refuse the change instead.
                    await Task.Delay(TimeSpan.FromSeconds(1));
                    Assert.False(changing.IsCompleted);
                    group.InsertGrant(group.A, alice);
                    await transaction.CommitAsync();
                }

                Assert.Equal(TenantChangeOutcome.GrantsExist, await changing);
            }
            finally
            {
                group.Delete();
            }
        }

        private void Run(DatabaseType databaseType, Case testCase, DatabaseLayout layout)
        {
            var group = new Group(_fx, databaseType, layout);
            using var held = TestGroup.HoldDatabase(group.HeadType);
            try
            {
                group.Store();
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
                    case Case.OtherTenantIsApart: OtherTenantIsApart(group); break;
                    case Case.TenantChangeNeedsNoGrants: TenantChangeNeedsNoGrants(group); break;
                    case Case.DisabledHeadLetsNobodyIn: DisabledHeadLetsNobodyIn(group); break;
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

            var added = group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A), group.In(group.B)], []);
            Assert.True(added.AccountFound);
            Assert.Equal([group.A, group.B], added.Added.Order());
            Assert.Equal([group.A, group.B], group.Repository().ListGrants(group.Head, alice).Where(g => g.Enabled).Select(g => g.CompanyId).Order());
            Assert.Equal("alice", Assert.Single(group.Repository().ListGroupAccounts(group.DatabaseOf(group.A), group.A)).Account.UserId);
            Assert.NotNull(group.Users().FindAccount(group.DatabaseOf(group.A), group.A, "alice"));

            var removed = group.Repository().ChangeGrants(group.Head, alice, [], [group.In(group.A)]);
            Assert.Equal([group.A], removed.Removed);
            Assert.Empty(group.Repository().ChangeGrants(group.Head, alice, [], [group.In(group.A)]).Removed);
            Assert.Equal(group.B, Assert.Single(group.Repository().ListGrants(group.Head, alice)).CompanyId);
            Assert.Empty(group.Repository().ListGroupAccounts(group.DatabaseOf(group.A), group.A));
            Assert.Null(group.Users().FindAccount(group.DatabaseOf(group.A), group.A, "alice"));
        }

        private static void RemovalTakesRolesAlong(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.InsertRole(group.A, "stale", alice);
            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A), group.In(group.B)], []);
            Assert.Empty(Assert.Single(group.Repository().ListGroupAccounts(group.DatabaseOf(group.A), group.A)).RoleNames);

            group.InsertRole(group.A, "acct", alice);
            group.InsertRole(group.B, "acct", alice);
            group.InsertRole(group.Head, "acct", alice);
            Assert.Equal(["Role acct"], Assert.Single(group.Repository().ListGroupAccounts(group.DatabaseOf(group.A), group.A)).RoleNames);

            var change = group.Repository().ChangeGrants(group.Head, alice, [], [group.In(group.A)]);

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
            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A), group.In(group.B)], []);
            group.InsertRole(group.A, "acct", alice);

            Assert.True(group.Repository().SetGrantEnabled(group.A, alice, false));
            Assert.Null(group.Users().FindAccount(group.DatabaseOf(group.A), group.A, "alice"));
            Assert.NotNull(group.Users().FindAccount(group.DatabaseOf(group.B), group.B, "alice"));

            Assert.Empty(group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], []).Added);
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
                Assert.False(group.Repository().ChangeGrants(group.Head, rowId, [group.In(group.B)], []).AccountFound);

            Assert.Equal(0, group.Count("st_user_access", group.B));
            Assert.Throws<ArgumentException>(() => group.Repository().ChangeGrants(group.Head, bob, [group.In(group.Head)], []));
        }

        private static void LoginIdTakenByOwned(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.InsertUser(group.A, "ALICE");

            Assert.Equal([group.A], group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], []).ConflictingCompanies);
            Assert.Equal(0, group.Count("st_user_access", group.A));
        }

        private static void LoginIdTakenByGranted(Group group)
        {
            // Two accounts of the head company cannot share a login id, but a database that compares exactly lets two that
            // differ in case in.
            if (group.ComparesIgnoringCase) { return; }
            Guid alice = group.InsertUser(group.Head, "alice"), upper = group.InsertUser(group.Head, "ALICE");
            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], []);

            Assert.Equal([group.A], group.Repository().ChangeGrants(group.Head, upper, [group.In(group.A)], []).ConflictingCompanies);
            Assert.Equal(1, group.Count("st_user_access", group.A));
        }

        private static void ConflictChangesNothing(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.B)], []);
            group.InsertUser(group.A, "alice");

            var change = group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], [group.In(group.B)]);

            Assert.Equal([group.A], change.ConflictingCompanies);
            Assert.Empty(change.Removed);
            Assert.Equal(1, group.Count("st_user_access", group.B));
        }

        private static void NewAccountTakesGrantedLoginId(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], []);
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
                    () => { start.SignalAndWait(); granted = group.Repository().ChangeGrants(group.Head, rowId, [group.In(group.A)], []).Added.Count == 1; },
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
            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], []);
            Guid linked = group.InsertEmployee(group.A, alice), foreign = group.InsertEmployee(group.A, carol);
            Guid ownBob = group.InsertEmployee(group.A, group.InsertUser(group.A, "bob"));

            Assert.Equal("alice", group.LinkedLoginId(linked));
            Assert.Equal(string.Empty, group.LinkedLoginId(foreign));
            Assert.Equal("bob", group.LinkedLoginId(ownBob));

            // The record goes on naming the person while the company keeps the account out.
            group.Repository().SetGrantEnabled(group.A, alice, false);
            Assert.Equal("alice", group.LinkedLoginId(linked));

            // Without a grant the projection is still there to name the person.
            group.Repository().ChangeGrants(group.Head, alice, [], [group.In(group.A)]);
            Assert.Null(group.Users().FindAccount(group.DatabaseOf(group.A), group.A, "alice"));
            Assert.Equal(group.IsApart ? "alice" : string.Empty, group.LinkedLoginId(linked));
        }

        private static void OutsideGroup(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], []);
            group.Dissolve();
            var repository = group.Repository();

            Assert.Empty(repository.ListGrants(group.Head, alice));
            Assert.Empty(repository.ListGroupAccounts(group.DatabaseOf(group.A), group.A));
            Assert.Throws<InvalidOperationException>(() => repository.ChangeGrants(group.Head, alice, [group.In(group.B)], [group.In(group.A)]));
            Assert.Throws<InvalidOperationException>(() => repository.SetGrantEnabled(group.A, alice, false));
            Assert.Equal(0, group.Count("st_user_access", group.B));
            group.Form();
            Assert.True(Assert.Single(group.Repository().ListGrants(group.Head, alice)).Enabled);
        }

        private static void ProjectionIsNoAccount(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], []);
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
            group.Repository().ChangeGrants(group.Head, alice, [], [group.In(group.A)]);
            group.Projections().Upsert(group.In(group.A), alice);
            Assert.Null(users.FindAccount(databaseId, group.A, "alice"));
            Assert.Null(users.FindAccount(databaseId, group.A, alice));
        }

        private static void ProjectionFollowsAccount(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice"), carol = group.InsertUser(group.Head, "carol");
            string databaseId = group.DatabaseOf(group.A);
            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A), group.In(group.B)], []);
            var projections = group.Projections();

            Assert.False(projections.Upsert(group.In(group.A), alice));
            Assert.False(projections.Upsert(group.In(group.B), alice));
            Assert.False(projections.Refresh(group.In(group.A), carol));
            Assert.Null(group.Projection(carol));

            group.UpdateIn(group.Head, alice, (SysFields.Name, "Alice Renamed"), ("enabled", false));
            Assert.True(projections.Refresh(group.In(group.A), alice));
            Assert.Equal(("Alice Renamed", false, true), group.Projection(alice));

            // An account of the company itself with the same row id is never turned into a copy.
            Guid own = group.InsertUser(group.A, "own");
            group.InsertUser(group.Head, "twin", rowId: own);
            Assert.Throws<InvalidOperationException>(() => projections.Upsert(group.In(group.A), own));
            Assert.Equal(("own", true, false), group.Projection(own));

            // Grants of one account to companies in one database at the same time write one copy. The shared in-memory SQLite
            // database of the tests fails a concurrent write instead of waiting for it.
            if (group.TypeOf(group.A) != DatabaseType.SQLite)
            {
                for (int round = 0; round < 5; round++)
                {
                    Guid dora = group.InsertUser(group.Head, "dora" + round);
                    Parallel.For(0, 4, _ => group.Projections().Upsert(group.In(group.A), dora));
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
                group.Repository().ChangeGrants(group.Head, rowId, [group.In(group.A)], []);
            group.Repository().SetGrantEnabled(group.A, carol, false);
            group.Repository().ChangeGrants(group.Head, dora, [], [group.In(group.A)]);

            // Two copies hold each other's login id, one is missing, one is outdated without a grant, and the last one's
            // account is gone while another account has taken its login id.
            group.UpdateIn(group.A, alice, (SysFields.Id, "swap"));
            group.UpdateIn(group.A, bella, (SysFields.Id, "alice"), ("password", "x"));
            group.UpdateIn(group.A, alice, (SysFields.Id, "bella"), (SysFields.Name, "Nobody"));
            group.DeleteIn(group.A, carol);
            group.UpdateIn(group.A, dora, (SysFields.Name, "Outdated"));
            group.DeleteIn(group.Head, gone);
            Guid heir = group.InsertUser(group.Head, "gone");
            group.Repository().ChangeGrants(group.Head, heir, [group.In(group.A)], []);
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
            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], []);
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
            Assert.NotNull(Record.Exception(() => group.Repository().ChangeGrants(group.Head, alice,
                [group.In(group.B), new CompanyDatabase(group.A, "no_such_database")], [])));
            AssertNothingGranted();

            // The roles are cleared and then the projection cannot be written.
            group.InsertRole(group.A, "stale", alice);
            group.InsertUser(group.A, "blocker", rowId: alice);
            Assert.Throws<InvalidOperationException>(() => group.Repository().ChangeGrants(group.Head, alice, [group.In(group.B), group.In(group.A)], []));
            AssertNothingGranted();

            // The next attempt finds nothing in its way.
            group.DeleteIn(group.A, alice);
            Assert.Equal(2, group.Repository().ChangeGrants(group.Head, alice, [group.In(group.B), group.In(group.A)], []).Added.Count);
            Assert.Equal(0, group.Count("st_user_role", group.A));
        }

        private static void LeftoverRolesAreDeleted(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], []);
            group.InsertRole(group.A, "acct", alice);

            // The caller deletes the grant and then fails to delete the roles.
            group.Repository().ChangeGrants(group.Head, alice, [], [group.In(group.A)]);
            Assert.Equal(1, group.Count("st_user_role", group.A));
            Assert.Null(group.Users().FindAccount(group.DatabaseOf(group.A), group.A, "alice"));

            var again = group.Repository().ChangeGrants(group.Head, alice, [], [group.In(group.A)]);
            Assert.Empty(again.Removed);
            Assert.Equal(group.A, Assert.Single(again.RolesToDelete).CompanyId);

            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], []);
            Assert.Empty(Assert.Single(group.Repository().ListGroupAccounts(group.DatabaseOf(group.A), group.A)).RoleNames);
            Assert.Throws<ArgumentException>(() => group.Repository().DeleteRoles(group.In(group.Head), alice));
        }

        private static void OwnAccountWins(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], []);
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
            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], []);
            string databaseId = group.DatabaseOf(group.A);
            group.SetHeadDatabase("no_such_database");
            var users = group.Users();

            Assert.Equal(bob, users.FindAccount(databaseId, group.A, "bob")?.RowId);
            Assert.Equal(bob, users.FindAccount(databaseId, group.A, bob)?.RowId);
            Assert.False(users.VerifyPassword(databaseId, bob, "wrong", out _));
            Assert.NotNull(Record.Exception(() => users.FindAccount(databaseId, group.A, "alice")));
        }

        // The grants stay stored while the company is moved without the check, which is what a tenant row edited by hand leaves.
        private static void OtherTenantIsApart(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], []);
            string databaseId = group.DatabaseOf(group.A);
            Assert.Equal(alice, group.Users().FindAccount(databaseId, group.A, "alice")?.RowId);

            // A tenant of its own, one that does not exist, and none.
            group.AddOtherTenant();
            foreach (string tenantId in new[] { group.OtherTenant, "nosuch", string.Empty })
            {
                group.Move(group.A, tenantId);

                Assert.Null(group.Users().FindAccount(databaseId, group.A, "alice"));
                Assert.Null(group.Users().FindAccount(databaseId, group.A, alice));
                Assert.Empty(group.Users().ListAccessible(databaseId, group.A));
                Assert.Empty(group.Repository().ListGroupAccounts(databaseId, group.A));
                Assert.NotNull(Record.Exception(() => group.Repository().SetGrantEnabled(group.A, alice, true)));
                Assert.NotNull(Record.Exception(() => group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A), group.In(group.B)], [])));
                Assert.Equal(0, group.Count("st_user_access", group.B));
            }

            // The head company without a tenant leads nobody, whatever the tenant row says.
            group.Move(group.A, string.Empty);
            group.Move(group.Head, string.Empty);
            Assert.Null(group.Users().FindAccount(databaseId, group.A, "alice"));
            Assert.Equal(alice, group.Users().FindAccount(group.DatabaseOf(group.Head), group.Head, "alice")?.RowId);
        }

        private static void TenantChangeNeedsNoGrants(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice");
            var tenants = group.Tenants();
            Assert.True(tenants.AddTenant(group.OtherTenant, "Other"));
            Assert.False(tenants.AddTenant(group.OtherTenant, "Again"));
            Assert.Equal(TenantChangeOutcome.TenantNotFound, tenants.SetCompanyTenant(group.A, "nosuch"));
            Assert.Equal(TenantChangeOutcome.CompanyNotFound, tenants.SetCompanyTenant("nosuch", group.OtherTenant));
            Assert.Equal(TenantChangeOutcome.CompanyIsHead, tenants.SetCompanyTenant(group.Head, group.OtherTenant));

            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], []);
            foreach (bool enabled in new[] { true, false })
            {
                group.Repository().SetGrantEnabled(group.A, alice, enabled);
                Assert.Equal(TenantChangeOutcome.GrantsExist, tenants.SetCompanyTenant(group.A, group.OtherTenant));
                Assert.Equal(TenantChangeOutcome.GrantsExist, tenants.SetHeadCompany(group.Head, string.Empty));
                Assert.Equal(TenantChangeOutcome.GrantsExist, tenants.SetHeadCompany(group.Head, group.B));
            }

            // A company nobody was let into can move, and then cannot lead the tenant it left.
            Assert.Equal(TenantChangeOutcome.Changed, tenants.SetCompanyTenant(group.B, group.OtherTenant));
            Assert.Equal(TenantChangeOutcome.CompanyNotInTenant, tenants.SetHeadCompany(group.Head, group.B));

            // Without an answer about the grants nothing changes, and the company's own database is not asked.
            group.Repository().ChangeGrants(group.Head, alice, [], [group.In(group.A)]);
            group.SetHeadDatabase("no_such_database");
            Assert.Equal(TenantChangeOutcome.HeadCompanyUnavailable, tenants.SetCompanyTenant(group.A, group.OtherTenant));
            Assert.Equal(TenantChangeOutcome.HeadCompanyUnavailable, tenants.SetHeadCompany(group.Head, string.Empty));
            var before = Assert.Single(tenants.GetTenants(), tenant => tenant.TenantId == group.Head);
            Assert.Equal((group.Head, 2), (before.HeadCompanyId, before.CompanyCount));

            group.SetHeadDatabase(group.DatabaseOf(group.Head));
            Assert.Equal(TenantChangeOutcome.Changed, tenants.SetCompanyTenant(group.A, group.OtherTenant));
            Assert.Equal(TenantChangeOutcome.Changed, tenants.SetHeadCompany(group.Head, string.Empty));
            Assert.Equal(TenantChangeOutcome.Changed, tenants.SetCompanyTenant(group.Head, group.OtherTenant));
            Assert.Equal(TenantChangeOutcome.Changed, tenants.SetHeadCompany(group.OtherTenant, group.A));
            var after = Assert.Single(tenants.GetTenants(), tenant => tenant.TenantId == group.OtherTenant);
            Assert.Equal((group.A, 3), (after.HeadCompanyId, after.CompanyCount));
        }

        private static void DisabledHeadLetsNobodyIn(Group group)
        {
            Guid alice = group.InsertUser(group.Head, "alice"), bob = group.InsertUser(group.A, "bob");
            group.Repository().ChangeGrants(group.Head, alice, [group.In(group.A)], []);
            string databaseId = group.DatabaseOf(group.A);

            group.SetHeadEnabled(false);
            Assert.Null(group.Users().FindAccount(databaseId, group.A, "alice"));
            Assert.Equal(bob, group.Users().FindAccount(databaseId, group.A, "bob")?.RowId);
            // The login id stays taken, because the grant counts again once the head company is enabled.
            Assert.NotNull(Record.Exception(() => group.SaveNewAccount(group.A, "alice")));

            group.SetHeadEnabled(true);
            Assert.Equal(alice, group.Users().FindAccount(databaseId, group.A, "alice")?.RowId);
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
            public string OtherTenant => "o" + _suffix;
            public bool ComparesIgnoringCase => HeadType is DatabaseType.SQLServer or DatabaseType.MySQL or DatabaseType.SQLite;

            private DatabaseType CommonType => databaseType;
            private DbAccess Common => fx.NewDbAccess(TestDbConventions.GetDatabaseId(CommonType, DbCategoryIds.Common));

            public global::System.Data.Common.DbConnection OpenCommon()
            {
                var connection = fx.GetRequiredService<IDbConnectionManager>().CreateConnection(TestDbConventions.GetDatabaseId(CommonType, DbCategoryIds.Common));
                connection.Open();
                return connection;
            }

            /// <summary>Stores the companies as one tenant led by <c>h</c>.</summary>
            public void Store()
            {
                foreach (string companyId in new[] { Head, A, B }) { InsertCompany(companyId); }
                TestGroup.Form(Common, Head, Head, Head, A, B);
            }

            /// <summary>Leaves the companies without a tenant.</summary>
            public void Dissolve() => TestGroup.Dissolve(Common, Head);

            /// <summary>Forms the tenant again after <see cref="Dissolve"/>.</summary>
            public void Form() => TestGroup.Form(Common, Head, Head, Head, A, B);

            /// <summary>Moves a company to another tenant, or to none, without the check of the grants.</summary>
            public void Move(string companyId, string tenantId) => TestGroup.Move(Common, companyId, tenantId);

            /// <summary>Adds a tenant without a head company.</summary>
            public void AddOtherTenant() => TestGroup.Form(Common, OtherTenant, string.Empty);

            /// <summary>Names another database for the head company.</summary>
            public void SetHeadDatabase(string databaseId) => SetHead("company_database_id", databaseId);

            public void SetHeadEnabled(bool enabled) => SetHead("enabled", enabled);

            private void SetHead(string column, object value)
            {
                string Q(string identifier) => CommonType.QuoteIdentifier(identifier);
                Common.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    $"UPDATE {Q("st_company")} SET {Q(column)} = {{0}} WHERE {Q("sys_id")} = {{1}}", value, Head));
            }

            private void InsertCompany(string companyId)
            {
                string Q(string identifier) => CommonType.QuoteIdentifier(identifier);
                string[] columns = [SysFields.RowId, SysFields.Id, SysFields.Name, "company_database_id", "number_formats_xml", "default_currency",
                    "cash_rounding_xml", "allowed_currencies_xml", "enabled"];
                Common.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    $"INSERT INTO {Q("st_company")} ({string.Join(", ", columns.Select(Q))}) VALUES ({{0}}, {{1}}, {{2}}, {{3}}, {{4}}, {{5}}, {{6}}, {{7}}, {{8}})",
                    Guid.NewGuid(), companyId, companyId, DatabaseOf(companyId), string.Empty, "USD", string.Empty, string.Empty, true));
            }

            private IRepositoryContext Context()
                => TestRepositoryContext.Create(
                    fx.GetRequiredService<IDbConnectionManager>(),
                    defineAccess: fx.GetRequiredService<IDefineAccess>(),
                    dbAccessFactory: fx.GetRequiredService<IDbAccessFactory>(),
                    router: new ProviderScopedRouter(CommonType),
                    services: new TestOverrideServiceProvider(TestRepositoryContext.CreateServices(),
                        (typeof(ICompanyInfoService), new TestCompanyInfoService(DatabaseOf(Head), Head, A, B))));

            public CompanyUserAccessRepository Repository() => new(Context(), Guid.Empty, string.Empty);

            public CompanyUserRepository Users() => new(Context(), Guid.Empty, string.Empty);

            public CompanyUserProjection Projections() => new(Context(), Guid.Empty, string.Empty);

            public TenantRepository Tenants() => new(Context(), Guid.Empty, string.Empty);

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

            private const string ManyNumbers = "(SELECT TOP 5000 ROW_NUMBER() OVER (ORDER BY a.object_id) AS n " +
                "FROM sys.all_columns a CROSS JOIN sys.all_columns b) numbers";

            /// <summary>Stores enough roles for SQL Server to look a role up through an index.</summary>
            public void InsertManyRoles(string companyId)
                => Execute(companyId, $"INSERT INTO st_role (sys_rowid, sys_company_id, sys_id, sys_name) SELECT NEWID(), {{0}}, n, n FROM {ManyNumbers}", companyId);

            /// <summary>Stores enough grants, of accounts that do not exist, for SQL Server to look a grant up through an index.</summary>
            public void InsertManyGrants(string companyId)
                => Execute(companyId, $"INSERT INTO st_user_access (sys_rowid, sys_company_id, user_rowid, enabled) SELECT NEWID(), {{0}}, NEWID(), 1 FROM {ManyNumbers}", companyId);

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
                Dissolve();
                TestGroup.Dissolve(Common, OtherTenant);
                string C(string identifier) => CommonType.QuoteIdentifier(identifier);
                Common.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    $"DELETE FROM {C("st_company")} WHERE {C(SysFields.Id)} IN ({{0}}, {{1}}, {{2}})", Head, A, B));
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
