using System.ComponentModel;
using System.Data;
using Polhem.Business.Form;
using Polhem.Business.Permission;
using Polhem.Business.System;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Core.Security;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Filters;
using Polhem.Definition.Forms;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Logging;
using Polhem.Definition.Paging;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;
using Polhem.Tests.Shared;

namespace Polhem.Business.UnitTests.Permission
{
    /// <summary>
    /// Who may let accounts of a group's head company into its other companies, and which sessions end when the access or the
    /// account changes.
    /// </summary>
    /// <remarks>
    /// Each test runs over companies of its own: a head company, two others, and accounts <c>alice</c> of the head company and
    /// <c>bob</c> of the first other one. Here all are in the seed company's database;
    /// <see cref="GroupAccessAcrossDatabasesTests"/> runs the same tests with the first other company in another. The gate is <c>SQLServer</c>, which the
    /// fixture's common database is on.
    /// </remarks>
    public partial class GroupAccessTests : IClassFixture<PermittedSharedDbFixture>, IDisposable
    {
        private const string Password = "a new pass phrase";
        private static readonly string[] s_tables = ["st_user_access", "st_user_role", "st_role", "st_role_grant", "st_employee", "st_user"];
        private readonly PermittedSharedDbFixture _fx;
        private readonly string _suffix = Guid.NewGuid().ToString("N")[..8];
        private readonly Guid _alice = Guid.NewGuid();
        private readonly Guid _bob = Guid.NewGuid();
        private IDisposable? _database;

        public GroupAccessTests(PermittedSharedDbFixture fx) { _fx = fx; }

        /// <summary>Gets the database of the first other company; the head company and the second one are in the seed company's.</summary>
        protected virtual string DatabaseOfA => TestUsers.DefaultDatabaseId;

        private string DatabaseOf(string companyId) => companyId == A ? DatabaseOfA : TestUsers.DefaultDatabaseId;

        private string Head => "h" + _suffix;
        private string A => "a" + _suffix;
        private string B => "b" + _suffix;

        private ISessionInfoService Sessions => _fx.GetRequiredService<ISessionInfoService>();
        private ISessionRepository SessionRepository => _fx.GetRequiredService<IRepositoryFactory>().Create<ISessionRepository>();

        private void Arrange()
        {
            _database = TestGroup.HoldDatabase(DatabaseType.SQLServer);
            foreach (string id in new[] { Head, A, B })
            {
                Common("INSERT INTO st_company (sys_rowid, sys_id, sys_name, company_database_id, number_formats_xml, default_currency, cash_rounding_xml, allowed_currencies_xml, enabled, sys_insert_time) " +
                    "VALUES ({0}, {1}, {2}, {3}, '', 'USD', '', '', 1, GETUTCDATE())", Guid.NewGuid(), id, "Company " + id[0], DatabaseOf(id));
            }
            TestGroup.Form(CommonAccess, Head, Head, Head, A, B);
            InsertUser(_alice, Head, "alice");
            InsertUser(_bob, A, "bob");
        }

        private DbAccess CommonAccess => _fx.NewDbAccess(DbCategoryIds.Common);

        /// <summary>Changes the tenants behind the framework's back and forgets what the company cache holds.</summary>
        private void ChangeTenants(Action<DbAccess> change)
        {
            change(CommonAccess);
            foreach (string id in new[] { Head, A, B }) { _fx.GetRequiredService<ICompanyInfoService>().Remove(id); }
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_database is null) { return; }
            using var held = _database;
            TestGroup.Dissolve(CommonAccess, Head);
            TestGroup.Dissolve(CommonAccess, B);
            foreach (string id in new[] { Head, A, B })
            {
                SessionRepository.DeleteCompanySessions(id, Sessions.RemoveByStorageKey);
                foreach (string table in s_tables)
                {
                    foreach (string databaseId in new[] { TestUsers.DefaultDatabaseId, DatabaseOfA }.Distinct())
                        In(databaseId, $"DELETE FROM {table} WHERE sys_company_id = {{0}}", id);
                }
                Common("DELETE FROM st_company WHERE sys_id = {0}", id);
                _fx.GetRequiredService<ICompanyInfoService>().Remove(id);
                _fx.GetRequiredService<IRolePermissionService>().Remove(id);
            }
        }

        private void InsertUser(Guid rowId, string companyId, string userId)
            => In(DatabaseOf(companyId), "INSERT INTO st_user (sys_rowid, sys_company_id, sys_id, sys_name, password, email, note, time_zone, culture) " +
                "VALUES ({0}, {1}, {2}, {3}, {4}, '', '', '', '')", rowId, companyId, userId, "Name of " + userId, PasswordHasher.HashPassword("the old one"));

        private void InsertRole(string companyId, string roleId, Guid userRowId)
        {
            Guid role = Guid.NewGuid();
            In(DatabaseOf(companyId), "INSERT INTO st_role (sys_rowid, sys_company_id, sys_id, sys_name) VALUES ({0}, {1}, {2}, {3})", role, companyId, roleId, "Role " + roleId);
            In(DatabaseOf(companyId), "INSERT INTO st_user_role (sys_rowid, sys_master_rowid, sys_company_id, user_rowid, role_id) VALUES ({0}, {1}, {2}, {3}, {4})",
                Guid.NewGuid(), role, companyId, userRowId, roleId);
        }

        // The head company's database, which holds its accounts and every grant.
        private void Company(string sql, params object[] values) => In(TestUsers.DefaultDatabaseId, sql, values);

        private void In(string databaseId, string sql, params object[] values)
            => _fx.NewDbAccess(databaseId).Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, values));

        private void Common(string sql, params object[] values)
            => _fx.NewDbAccess(DbCategoryIds.Common).Execute(new DbCommandSpec(DbCommandKind.NonQuery, sql, values));

        private int Count(string table, string companyId)
            => ValueUtilities.CInt(_fx.NewDbAccess(table == "st_user_access" ? TestUsers.DefaultDatabaseId : DatabaseOf(companyId)).Execute(new DbCommandSpec(DbCommandKind.Scalar,
                $"SELECT COUNT(*) FROM {table} WHERE sys_company_id = {{0}}", companyId)).Scalar!);

        /// <summary>A session of an account in a company, stored and cached, as a sign-in leaves it.</summary>
        private Guid SignIn(string companyId, Guid userRowId, string? owner = null)
        {
            var session = new SessionInfo
            {
                AccessToken = Guid.NewGuid(), UserId = "group_test", UserName = "group_test", OwnerCompanyId = owner ?? companyId,
                ExpiredAt = DateTime.UtcNow.AddHours(1),
                CompanyScope = new SessionCompanyScope(companyId, string.Empty, [], userRowId, Guid.Empty, Guid.Empty),
            };
            SessionRepository.InsertSession(new SessionUser
            {
                AccessToken = session.AccessToken, UserId = session.UserId, UserName = session.UserName,
                EndTime = session.ExpiredAt, CompanyId = companyId, OwnerCompanyId = session.OwnerCompanyId, UserRowId = userRowId,
            });
            Sessions.Set(session);
            return session.AccessToken;
        }

        private bool IsLive(Guid token) => SessionRepository.GetSession(token) is not null || Sessions.Get(token) is not null;

        private IBusinessObjectContext Context(params (Type, object?)[] overrides)
            => TestBusinessObjectContext.CreateWithOverrides(_fx, overrides);

        private UserBusinessObject Bo(string companyId, Guid caller = default, params (Type, object?)[] overrides)
            => new(Context(overrides), SignIn(companyId, caller == Guid.Empty ? Guid.NewGuid() : caller), SysProgIds.User);

        private void Grant(params string[] companyIds) => Set(Head, _alice, companyIds, []);

        private void Set(string companyId, Guid rowId, string[] added, string[] removed)
            => Bo(companyId).SetCompanyAccess(new SetCompanyAccessArgs { RowId = rowId, AddedCompanyIds = added, RemovedCompanyIds = removed });

        private void Enable(string companyId, Guid rowId, bool enabled)
            => Bo(companyId).SetGroupAccountEnabled(new SetGroupAccountEnabledArgs { RowId = rowId, Enabled = enabled });

        private static string? Refusal(Action call) => Assert.Throws<UserMessageException>(call).MessageKey;

        private static Action[] Calls(UserBusinessObject bo, Guid rowId, string companyId) =>
        [
            () => bo.GetCompanyAccess(new GetCompanyAccessArgs { RowId = rowId }),
            () => bo.SetCompanyAccess(new SetCompanyAccessArgs { RowId = rowId, AddedCompanyIds = [companyId] }),
            () => bo.SetCompanyAccess(new SetCompanyAccessArgs { RowId = rowId, RemovedCompanyIds = [companyId] }),
            () => bo.GetGroupAccounts(new GetGroupAccountsArgs()),
            () => bo.SetGroupAccountEnabled(new SetGroupAccountEnabledArgs { RowId = rowId, Enabled = false }),
        ];

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The head company sees each company's name and grant and nothing else, and a disabled company only while it holds a grant")]
        public void GetCompanyAccess_ListsCompaniesAndGrants()
        {
            Arrange();
            Grant(A, B);
            Enable(A, _alice, false);
            List<AccountCompanyAccess> Mine() => [.. Bo(Head).GetCompanyAccess(new GetCompanyAccessArgs { RowId = _alice }).Companies
                .Where(item => item.CompanyId.EndsWith(_suffix, StringComparison.Ordinal))];

            var companies = Mine();
            Assert.Equal([Head, A, B], companies.Select(item => item.CompanyId));
            Assert.Equal([(true, true, true), (false, true, false), (false, true, true)],
                companies.Select(item => (item.IsHeadCompany, item.Granted, item.Enabled)));
            Assert.Equal("Company a", companies[1].CompanyName);

            Common("UPDATE st_company SET enabled = 0 WHERE sys_id IN ({0}, {1})", A, B);
            Set(Head, _alice, [], [B]);
            Assert.Equal([Head, A], Mine().Select(item => item.CompanyId));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A company other than the head company neither reads nor changes which companies an account may enter, not even its own")]
        public void SetCompanyAccess_FromOtherCompany_IsRefused()
        {
            Arrange();
            Grant(A);
            foreach (Guid rowId in new[] { _alice, _bob })
            {
                Assert.All(Calls(Bo(A), rowId, B)[..3], call => Assert.Equal(PolhemMessages.UserGrantsHeadOnly, Refusal(call)));
                Assert.All(Calls(Bo(B), rowId, B)[..3], call => Assert.Equal(PolhemMessages.UserGrantsHeadOnly, Refusal(call)));
            }

            Assert.Equal(1, Count("st_user_access", A));
            Assert.Equal(0, Count("st_user_access", B));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The head company lets in only its own accounts, and only into other enabled companies")]
        public void SetCompanyAccess_ForeignAccountOrCompany_IsRefused()
        {
            Arrange();
            Assert.Equal(PolhemMessages.UserNotMaintained, Refusal(() => Set(Head, _bob, [B], [])));
            Assert.Equal(PolhemMessages.UserNotMaintained, Refusal(() => Set(Head, Guid.NewGuid(), [B], [])));
            Assert.Equal(PolhemMessages.UserNotMaintained, Refusal(() => Bo(Head).GetCompanyAccess(new GetCompanyAccessArgs { RowId = _bob })));
            Assert.Equal(PolhemMessages.UserGrantCompanyUnknown, Refusal(() => Set(Head, _alice, ["nosuch"], [])));
            Assert.Equal(PolhemMessages.UserGrantCompanyUnknown, Refusal(() => Set(Head, _alice, [Head], [])));
            Assert.Equal(PolhemMessages.UserGrantCompanyUnknown, Refusal(() => Set(Head, _alice, [], [Head.ToUpperInvariant()])));
            Assert.Equal(PolhemMessages.UserGrantCompanyUnknown, Refusal(() => Set(Head, _alice, [A], [A.ToUpperInvariant()])));
            Assert.Equal(PolhemMessages.UserGrantCompanyUnknown, Refusal(() => Set(Head, _alice, [A, " "], [])));
            Common("UPDATE st_company SET enabled = 0 WHERE sys_id = {0}", A);
            Assert.Equal(PolhemMessages.UserGrantCompanyUnknown, Refusal(() => Set(Head, _alice, [B, A], [])));

            Assert.Equal(0, Count("st_user_access", A) + Count("st_user_access", B) + Count("st_user_access", Head));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Taking the access back ends the account's sessions in that company alone, removes its roles there and keeps the employee")]
        public void SetCompanyAccess_Removed_EndsSessionsAndRoles()
        {
            Arrange();
            Grant(A, B);
            InsertRole(A, "acct", _alice);
            InsertRole(B, "acct", _alice);
            In(DatabaseOfA, "INSERT INTO st_employee (sys_rowid, sys_id, sys_name, dept_rowid, user_rowid, sys_company_id) VALUES ({0}, 'E1', 'Alice', {1}, {2}, {3})",
                Guid.NewGuid(), Guid.Empty, _alice, A);
            Guid inHead = SignIn(Head, _alice), inA = SignIn(A, _alice, Head), inB = SignIn(B, _alice, Head), other = SignIn(A, _bob);

            var roles = _fx.GetRequiredService<IRolePermissionService>();
            Assert.Equal(["acct"], roles.Get(A)!.GetUserRoleIds(_alice));

            Set(Head, _alice, [], [A.ToUpperInvariant()]);

            Assert.Empty(roles.Get(A)!.GetUserRoleIds(_alice));

            Assert.False(IsLive(inA));
            Assert.All(new[] { inHead, inB, other }, token => Assert.True(IsLive(token)));
            Assert.Equal((0, 0, 1), (Count("st_user_access", A), Count("st_user_role", A), Count("st_employee", A)));
            Assert.Equal((1, 1), (Count("st_user_access", B), Count("st_user_role", B)));

            // A call whose sessions did not end is repeated with the grant gone already.
            Guid left = SignIn(A, _alice, Head);
            Set(Head, _alice, [], [A]);
            Assert.False(IsLive(left));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A company turns the access to itself off and on, which ends the sessions there, keeps the roles, and which the head company cannot undo")]
        public void SetGroupAccountEnabled_OwnCompany_EndsSessions()
        {
            Arrange();
            Grant(A, B);
            InsertRole(A, "acct", _alice);
            Guid inHead = SignIn(Head, _alice), inA = SignIn(A, _alice, Head), inB = SignIn(B, _alice, Head);

            Enable(A, _alice, false);

            Assert.False(IsLive(inA));
            Assert.True(IsLive(inHead) && IsLive(inB));
            Grant(A);
            var account = Assert.Single(Bo(A).GetGroupAccounts(new GetGroupAccountsArgs()).Accounts);
            Assert.Equal(("alice", "Name of alice", true, false), (account.UserId, account.UserName, account.AccountEnabled, account.Enabled));
            Assert.Equal(["Role acct"], account.RoleNames);
            Assert.True(Assert.Single(Bo(B).GetGroupAccounts(new GetGroupAccountsArgs()).Accounts).Enabled);

            Enable(A, _alice, true);
            Assert.True(Assert.Single(Bo(A).GetGroupAccounts(new GetGroupAccountsArgs()).Accounts).Enabled);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A company can neither enable an account that was not granted to it nor turn off the caller's own access, and the head company has no granted accounts")]
        public void SetGroupAccountEnabled_NotGranted_IsRefused()
        {
            Arrange();
            Grant(B);
            Assert.Equal(PolhemMessages.UserGrantNotFound, Refusal(() => Enable(A, _alice, true)));
            Assert.Equal(PolhemMessages.UserGrantNotFound, Refusal(() => Enable(A, _bob, false)));
            Assert.Equal(PolhemMessages.UserDisablesSelf, Refusal(() =>
                Bo(B, _alice).SetGroupAccountEnabled(new SetGroupAccountEnabledArgs { RowId = _alice, Enabled = false })));
            Assert.All(Calls(Bo(Head), _alice, A)[3..], call => Assert.Equal(PolhemMessages.UserGrantsNotForHead, Refusal(call)));

            Assert.Equal(0, Count("st_user_access", A));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Without a group every access action is refused with the reason and changes nothing")]
        public void Actions_OutsideGroup_AreRefused()
        {
            Arrange();
            Grant(A);
            ChangeTenants(common => TestGroup.Dissolve(common, Head));
            foreach (string companyId in new[] { Head, A })
                Assert.All(Calls(Bo(companyId), _alice, B), call => Assert.Equal(PolhemMessages.UserGrantsUnavailable, Refusal(call)));

            Assert.Equal((1, 0), (Count("st_user_access", A), Count("st_user_access", B)));
            Assert.DoesNotContain("alice", Lookup(Bo(A), string.Empty, 1, 10).Ids);
            ChangeTenants(common => TestGroup.Form(common, Head, Head, Head, A, B));
            Assert.True(Assert.Single(Bo(A).GetGroupAccounts(new GetGroupAccountsArgs()).Accounts).Enabled);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Two tenants with a head company each stand side by side, and neither sees, grants into or lets in anyone of the other")]
        public void Actions_OtherTenant_IsApart()
        {
            Arrange();
            Grant(A);
            // `b` becomes the head company of a tenant of its own and takes `a` along; the grant to `a` stays stored.
            ChangeTenants(common => TestGroup.Form(common, B, B, A, B));
            Guid carol = Guid.NewGuid();
            InsertUser(carol, B, "carol");

            string[] Companies(string companyId, Guid rowId) => [.. Bo(companyId).GetCompanyAccess(new GetCompanyAccessArgs { RowId = rowId })
                .Companies.Select(item => item.CompanyId)];
            Assert.Equal([Head, A], Companies(Head, _alice));
            Assert.Equal([B, A], Companies(B, carol));

            foreach (string companyId in new[] { A, B })
                Assert.Equal(PolhemMessages.UserGrantCompanyUnknown, Refusal(() => Set(Head, _alice, [companyId], [])));
            Assert.Equal(PolhemMessages.UserNotMaintained, Refusal(() => Set(B, _alice, [A], [])));
            Assert.Empty(Bo(A).GetGroupAccounts(new GetGroupAccountsArgs()).Accounts);
            Assert.Equal(PolhemMessages.UserGrantNotFound, Refusal(() => Enable(A, _alice, true)));
            Assert.DoesNotContain("alice", Lookup(Bo(A), string.Empty, 1, 10).Ids);

            Set(B, carol, [A], []);
            Assert.Equal("carol", Assert.Single(Bo(A).GetGroupAccounts(new GetGroupAccountsArgs()).Accounts).UserId);
            Assert.Contains("carol", Lookup(Bo(A), string.Empty, 1, 10).Ids);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A grant to a company that left the tenant is shown by its id alone and can be removed")]
        public void SetCompanyAccess_CompanyLeftTenant_RemovesGrant()
        {
            Arrange();
            Grant(A);
            ChangeTenants(common => TestGroup.Move(common, A, string.Empty));

            var left = Assert.Single(Bo(Head).GetCompanyAccess(new GetCompanyAccessArgs { RowId = _alice }).Companies, item => item.CompanyId == A);
            Assert.Equal((A, true, false), (left.CompanyName, left.Granted, left.Enabled));
            Set(Head, _alice, [], [A]);

            Assert.DoesNotContain(Bo(Head).GetCompanyAccess(new GetCompanyAccessArgs { RowId = _alice }).Companies, item => item.CompanyId == A);
            Assert.Equal(PolhemMessages.UserGrantCompanyUnknown, Refusal(() => Set(Head, _alice, [], [A])));
        }

        // Answers a change of grants as if the tenant had changed while the new grants were stored.
        private sealed class TakingBack(IRepositoryFactory inner) : IRepositoryFactory, ICompanyUserAccessRepository
        {
            private readonly ICompanyUserAccessRepository _grants = inner.Create<ICompanyUserAccessRepository>();

            public CompanyGrantChange ChangeGrants(string headCompanyId, Guid userRowId,
                IReadOnlyCollection<CompanyDatabase> addedCompanies, IReadOnlyCollection<CompanyDatabase> removedCompanies)
            {
                var change = _grants.ChangeGrants(headCompanyId, userRowId, [], removedCompanies);
                return new CompanyGrantChange
                {
                    AccountFound = change.AccountFound,
                    Removed = change.Removed,
                    RolesToDelete = change.RolesToDelete,
                    TakenBack = [.. addedCompanies.Select(item => item.CompanyId)],
                };
            }

            public IReadOnlyList<CompanyGrantRow> ListGrants(string headCompanyId, Guid userRowId) => _grants.ListGrants(headCompanyId, userRowId);
            public void DeleteRoles(CompanyDatabase company, Guid userRowId) => _grants.DeleteRoles(company, userRowId);
            public IReadOnlyList<GroupAccountRow> ListGroupAccounts(string databaseId, string companyId) => _grants.ListGroupAccounts(databaseId, companyId);
            public bool SetGrantEnabled(string companyId, Guid userRowId, bool enabled) => _grants.SetGrantEnabled(companyId, userRowId, enabled);

            public T Create<T>(Guid accessToken = default) where T : class => this as T ?? inner.Create<T>(accessToken);
            public T CreateFormRepository<T>(Guid accessToken, string progId) where T : class, Polhem.Repository.Abstractions.Form.IDataFormRepository
                => inner.CreateFormRepository<T>(accessToken, progId);
            public T CreateFormRepository<T>(Guid accessToken, string progId, SessionCompanyScope companyScope)
                where T : class, Polhem.Repository.Abstractions.Form.IDataFormRepository => inner.CreateFormRepository<T>(accessToken, progId, companyScope);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("When new grants are taken back, the call fails after ending the sessions and deleting the roles its removals call for")]
        public void SetCompanyAccess_TakenBack_FinishesRemovals()
        {
            Arrange();
            Grant(A);
            InsertRole(A, "acct", _alice);
            Guid inA = SignIn(A, _alice, Head), inB = SignIn(B, _alice, Head);
            var bo = Bo(Head, default, (typeof(IRepositoryFactory), new TakingBack(_fx.GetRequiredService<IRepositoryFactory>())));

            Assert.Equal(PolhemMessages.UserGrantTakenBack,
                Refusal(() => bo.SetCompanyAccess(new SetCompanyAccessArgs { RowId = _alice, AddedCompanyIds = [B], RemovedCompanyIds = [A] })));

            Assert.False(IsLive(inA) || IsLive(inB));
            Assert.Equal((0, 0), (Count("st_user_access", A), Count("st_user_role", A)));
        }

        private sealed class DenyAllAuthorization : ICompanyAuthorizationService
        {
            public bool Can(SessionCompanyScope companyScope, string modelId, PermissionActions action) => false;
            public bool Can(Guid accessToken, string modelId, PermissionActions action) => false;
        }

        private sealed class NothingInScope : IScopeResolver
        {
            private static readonly FilterCondition s_none = FilterCondition.Equal(SysFields.RowId, Guid.NewGuid());
            public FilterNode? ResolveFilter(SessionCompanyScope companyScope, string modelId, PermissionActions action, FormSchema formSchema) => s_none;
            public FilterNode? ResolveFilter(Guid accessToken, string modelId, PermissionActions action, FormSchema formSchema) => s_none;
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Every access action needs the form's permission, and a caller with a restricted record scope reaches no account outside it")]
        public void Actions_WithoutPermissionOrScope_AreRefused()
        {
            Arrange();
            Grant(A);
            var denied = (typeof(ICompanyAuthorizationService), (object?)new DenyAllAuthorization());
            Assert.All(Calls(Bo(Head, default, denied), _alice, B)[..3], call => Assert.Throws<ForbiddenException>(call));
            Assert.All(Calls(Bo(A, default, denied), _alice, B)[3..], call => Assert.Throws<ForbiddenException>(call));

            var narrow = (typeof(IScopeResolver), (object?)new NothingInScope());
            Assert.All(Calls(Bo(Head, default, narrow), _alice, B)[..3], call => Assert.Equal(PolhemMessages.UserNotMaintained, Refusal(call)));
            var other = Bo(A, default, narrow);
            Assert.Empty(other.GetGroupAccounts(new GetGroupAccountsArgs()).Accounts);
            Assert.Equal(PolhemMessages.UserGrantNotFound, Refusal(Calls(other, _alice, B)[4]));
            Assert.Empty(Lookup(other, "alice", 1, 10).Ids);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A login id names one account in a company, whichever of the grant and the company's own account comes first")]
        public void LoginId_IsUniqueAcrossOwnedAndGranted()
        {
            Arrange();
            InsertUser(Guid.NewGuid(), B, "ALICE");
            Assert.Equal(PolhemMessages.UserGrantIdTaken, Refusal(() => Set(Head, _alice, [A, B], [])));
            Assert.Equal(0, Count("st_user_access", A));

            Grant(A);
            Enable(A, _alice, false);
            var bo = Bo(A);
            var dataSet = bo.GetNewData(new GetNewDataArgs()).DataSet!;
            var row = dataSet.Tables[SysProgIds.User]!.Rows[0];
            row[SysFields.Id] = "Alice";
            row[SysFields.Name] = "Impostor";
            Assert.Equal(PolhemMessages.UserIdDuplicated, Refusal(() => bo.Save(new SaveArgs { DataSet = dataSet })));

            // The grant counts again once a disabled head company is enabled.
            Common("UPDATE st_company SET enabled = 0 WHERE sys_id = {0}", Head);
            _fx.GetRequiredService<ICompanyInfoService>().Remove(Head);
            Assert.Equal(PolhemMessages.UserIdDuplicated, Refusal(() => bo.Save(new SaveArgs { DataSet = dataSet })));
            Assert.Equal(1, Count("st_user", A));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Disabling an account or resetting its password ends its sessions in every company it was granted to, a disabled grant included")]
        public void AccountChange_EndsSessionsInEveryCompany()
        {
            Arrange();
            Grant(A, B);
            Guid[] SignInEverywhere() => [SignIn(Head, _alice), SignIn(A, _alice, Head), SignIn(B, _alice, Head)];

            var tokens = SignInEverywhere();
            Company("UPDATE st_user_access SET enabled = 0 WHERE sys_company_id = {0}", B);
            Bo(Head).ResetUserPassword(new ResetUserPasswordArgs { RowId = _alice, NewPassword = Password });
            Assert.All(tokens, token => Assert.False(IsLive(token)));

            tokens = SignInEverywhere();
            Guid bob = SignIn(A, _bob);
            var bo = Bo(Head);
            var dataSet = bo.GetData(new GetDataArgs { RowId = _alice }).DataSet!;
            dataSet.AcceptChanges();
            dataSet.Tables[SysProgIds.User]!.Rows[0]["enabled"] = false;
            bo.Save(new SaveArgs { DataSet = dataSet });
            Assert.All(tokens, token => Assert.False(IsLive(token)));
            Assert.True(IsLive(bob));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An account that changes its own password in a company it was granted to loses its other sessions in every company and keeps this one")]
        public void ChangePassword_EndsSessionsInEveryCompany()
        {
            Arrange();
            Company("UPDATE st_user SET password = {0} WHERE sys_rowid = {1}", PasswordHasher.HashPassword(Password), _alice);
            Grant(A, B);
            SystemBusinessObject System(Guid token) => new(Context(), token, SysProgIds.System);
            Guid Login(string companyId) => System(Guid.Empty).Login(new LoginArgs { CompanyId = companyId, UserId = "alice", Password = Password }).AccessToken;
            Guid inHead = Login(Head), inA = Login(A), inB = Login(B);

            System(inA).ChangePassword(new ChangePasswordArgs { CurrentPassword = Password, NewPassword = "yet " + Password });

            Assert.True(IsLive(inA));
            Assert.False(IsLive(inHead));
            Assert.False(IsLive(inB));
        }

        private static (List<string> Ids, PagingInfo Paging) Lookup(UserBusinessObject bo, string text, int page, int size, bool count = true)
        {
            var result = bo.GetLookup(new GetLookupArgs { SearchText = text, Paging = new PagingOptions { Page = page, PageSize = size, IncludeTotalCount = count } });
            return ([.. result.Table!.Rows.Cast<DataRow>().Select(row => ValueUtilities.CStr(row[SysFields.Id]))], result.Paging!);
        }

        private sealed class RecordingAuditWriter : IAuditLogWriter
        {
            public List<AuditEntry> Entries { get; } = [];
            public void Write(AuditEntry entry) => Entries.Add(entry);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Each access change is recorded with the account and the company or the new state, and a call that changes nothing is not")]
        public void Audit_RecordsAccessChanges()
        {
            Arrange();
            var writer = new RecordingAuditWriter();
            (Type, object?)[] overrides = [(typeof(IAuditLogWriter), writer), (typeof(AuditLogOptions), new AuditLogOptions { Enabled = true, ChangeEnabled = false })];
            UserBusinessObject Audited(string companyId) => Bo(companyId, default, overrides);

            Audited(Head).SetCompanyAccess(new SetCompanyAccessArgs { RowId = _alice, AddedCompanyIds = [A, B] });
            Audited(Head).SetCompanyAccess(new SetCompanyAccessArgs { RowId = _alice, AddedCompanyIds = [A], RemovedCompanyIds = [B] });
            Audited(A).SetGroupAccountEnabled(new SetGroupAccountEnabledArgs { RowId = _alice, Enabled = false });
            Audited(A).SetGroupAccountEnabled(new SetGroupAccountEnabledArgs { RowId = _alice, Enabled = false });

            var changes = writer.Entries.OfType<ChangeAuditEntry>().ToList();
            Assert.Equal(4, changes.Count);
            Assert.All(changes, entry =>
            {
                Assert.Equal(_alice.ToString(), entry.RowKey, ignoreCase: true);
                Assert.Contains("alice", entry.ChangesXml, StringComparison.Ordinal);
            });
            Assert.Equal([Head, Head, Head, A], changes.Select(entry => entry.CompanyId));
            Assert.Contains(B, changes[2].ChangesXml, StringComparison.Ordinal);
            Assert.Contains("<enabled>", changes[3].ChangesXml, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        [DisplayName("No form may write the grants, whatever its business object, as the master table or as a detail")]
        public void AccountTableGuard_AnyFormOverGrants_IsRefused()
        {
            var schema = new FormSchema { ProgId = "Access" };
            schema.Tables!.Add(new FormTable { TableName = "Access", DbTableName = "ST_USER_ACCESS" });
            var dataSet = new DataSet();
            dataSet.Tables.Add("Access").Columns.Add("x");
            dataSet.Tables["Access"]!.Rows.Add("1");
            var context = TestBusinessObjectContext.Create(_fx);

            foreach (var bo in new[] { new FormBusinessObject(context, Guid.Empty, "Access"), new UserBusinessObject(context, Guid.Empty, "Access") })
            {
                Assert.Throws<InvalidOperationException>(() => AccountTableGuard.CheckSave(bo, schema, dataSet));
                Assert.Throws<InvalidOperationException>(() => AccountTableGuard.CheckDelete(bo, schema));
            }
        }
    }
}
