using System.ComponentModel;
using System.Data;
using System.Reflection;
using Polhem.Business.Form;
using Polhem.Business.Permission;
using Polhem.Business.Security;
using Polhem.Business.System;
using Polhem.Core;
using Polhem.Core.Security;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Logging;
using Polhem.Definition.Security;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.Form;
using Polhem.Repository.Abstractions.System;
using Polhem.Tests.Shared;

namespace Polhem.Business.UnitTests.Permission
{
    // The copies of the head company's accounts in the databases of other companies, and what is left standing when one of the
    // databases fails. Where the companies share a database there is no copy, and the outcome is the same.
    public partial class GroupAccessTests
    {
        private bool IsApart => DatabaseOfA != TestUsers.DefaultDatabaseId;

        /// <summary>Reads the name <c>alice</c> has in the database of the first other company.</summary>
        private string? NameInA()
            => _fx.NewDbAccess(DatabaseOfA).Execute(new DbCommandSpec(DbCommandKind.Scalar,
                "SELECT sys_name FROM st_user WHERE sys_rowid = {0}", _alice)).Scalar is { } name ? ValueUtilities.CStr(name) : null;

        private void DamageCopy()
        {
            if (IsApart) { In(DatabaseOfA, "UPDATE st_user SET sys_name = 'Damaged', sys_id = 'damaged', password = {0} WHERE sys_rowid = {1}",
                PasswordHasher.HashPassword("copy password"), _alice); }
        }

        private void SaveName(string name, params (Type, object?)[] overrides)
        {
            var bo = Bo(Head, default, true, overrides);
            var dataSet = bo.GetData(new GetDataArgs { RowId = _alice }).DataSet!;
            dataSet.AcceptChanges();
            dataSet.Tables[SysProgIds.User]!.Rows[0][SysFields.Name] = name;
            bo.Save(new SaveArgs { DataSet = dataSet });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A saved name reaches the company the account was granted to, also after the grant is deleted")]
        public void Save_RenamedAccount_ReachesOtherDatabases()
        {
            Arrange();
            SaveName("Never granted");
            Assert.Equal(IsApart ? null : "Never granted", NameInA());

            Grant(A);
            Assert.Equal("Never granted", NameInA());
            SaveName("Second name");
            Assert.Equal("Second name", NameInA());

            Set(Head, _alice, [], [A]);
            SaveName("Third name");
            Assert.Equal("Third name", NameInA());
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A granted account signs in with its own password whatever its copy says, and the sign-in repairs the copy")]
        public void Login_DamagedCopy_IsRepaired()
        {
            Arrange();
            SetPassword();
            Company("UPDATE st_user SET time_zone = 'Asia/Taipei', culture = 'zh-TW' WHERE sys_rowid = {0}", _alice);
            Grant(A);
            DamageCopy();
            var bo = new SystemBusinessObject(Context(true), Guid.Empty, SysProgIds.System);

            Assert.Equal(PolhemMessages.LoginInvalidCredentials, Refusal(() => SignInWith(bo, A, "copy password")));
            Assert.Equal(PolhemMessages.LoginInvalidCredentials, Refusal(() =>
                bo.Login(new LoginArgs { CompanyId = A, UserId = "damaged", Password = "copy password" })));
            var session = Sessions.Get(SignInWith(bo, A, Password))!;

            Assert.Equal((Head, "Asia/Taipei", "zh-TW"), (session.OwnerCompanyId, session.TimeZone, session.Culture));
            Assert.Equal("Name of alice", NameInA());

            if (IsApart) { In(DatabaseOfA, "DELETE FROM st_user WHERE sys_rowid = {0}", _alice); }
            SignInWith(bo, A, Password);
            Assert.Equal("Name of alice", NameInA());
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A role shows and saves a granted account by its login id even when its copy is damaged")]
        public void RoleForm_DamagedCopy_KeepsTheAccount()
        {
            Arrange();
            Grant(A);
            InsertRole(A, "acct", _alice);
            DamageCopy();
            var role = new RoleBusinessObject(Context(true), SignIn(A, Guid.NewGuid()), SysProgIds.Role);
            var rowId = ValueUtilities.CGuid(role.GetList(new GetListArgs { SelectFields = SysFields.RowId }).Table!.Rows[0][SysFields.RowId]);

            var dataSet = role.GetData(new GetDataArgs { RowId = rowId }).DataSet!;
            var user = Assert.Single(dataSet.Tables["RoleUser"]!.Rows.Cast<DataRow>());
            Assert.Equal("alice", user["user_id"]);
            dataSet.AcceptChanges();
            dataSet.Tables["Role"]!.Rows[0][SysFields.Name] = "Renamed";
            role.Save(new SaveArgs { DataSet = dataSet });

            Assert.Equal(["Renamed"], Assert.Single(Bo(A).GetGroupAccounts(new GetGroupAccountsArgs()).Accounts).RoleNames);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A copy that cannot be written stops neither the save of the account nor a sign-in")]
        public void Projection_WriteFails_ChangeStands()
        {
            Arrange();
            SetPassword();
            Grant(A);
            var overrides = Failing<ICompanyUserProjection>(_ => throw new InvalidOperationException("no copy"));

            SaveName("New name", overrides);
            var token = SignInWith(new SystemBusinessObject(Context(true, overrides), Guid.Empty, SysProgIds.System), A, Password);

            Assert.True(IsLive(token));
            Assert.Equal("New name", ValueUtilities.CStr(_fx.NewDbAccess(TestUsers.DefaultDatabaseId).Execute(
                new DbCommandSpec(DbCommandKind.Scalar, "SELECT sys_name FROM st_user WHERE sys_rowid = {0}", _alice)).Scalar!));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("When the roles in another database cannot be deleted, the account is shut out, its sessions have ended and the caller is told")]
        public void SetCompanyAccess_RolesNotDeleted_IsReported()
        {
            Arrange();
            Grant(A, B);
            InsertRole(A, "acct", _alice);
            Guid inA = SignIn(A, _alice, Head);
            var bo = Bo(Head, default, true, Failing<ICompanyUserAccessRepository>(inner => new KeepsRoles(inner)));
            void Remove() => bo.SetCompanyAccess(new SetCompanyAccessArgs { RowId = _alice, RemovedCompanyIds = [A, B] });

            if (IsApart) { Assert.Equal(PolhemMessages.UserGrantRolesLeft, Refusal(Remove)); }
            else { Remove(); }

            Assert.False(IsLive(inA));
            Assert.Equal((0, 0), (Count("st_user_access", A), Count("st_user_access", B)));
            Assert.Equal(IsApart ? 1 : 0, Count("st_user_role", A));

            Set(Head, _alice, [], [A]);
            Assert.Equal(0, Count("st_user_role", A));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A save of the account form asks for the copies of the changed account only, however many unchanged rows it holds")]
        public void Save_UnchangedRows_CauseNoCopies()
        {
            Arrange();
            Grant(A);
            int lists = 0;
            var overrides = Failing<ICompanyUserAccessRepository>(inner => { lists++; return inner; });
            var bo = Bo(Head, default, true, overrides);
            var dataSet = bo.GetData(new GetDataArgs { RowId = _alice }).DataSet!;
            var table = dataSet.Tables[SysProgIds.User]!;
            for (int i = 0; i < 20; i++)
            {
                object?[] values = table.Rows[0].ItemArray;
                values[table.Columns.IndexOf(SysFields.RowId)] = Guid.NewGuid();
                table.Rows.Add(values);
            }
            dataSet.AcceptChanges();

            bo.Save(new SaveArgs { DataSet = dataSet });

            Assert.Equal(0, lists);
        }

        [DbTheory(DatabaseType.SQLServer)]
        [InlineData(typeof(TimeoutException))]
        [InlineData(typeof(KeyNotFoundException))]
        [InlineData(typeof(ArgumentException))]
        [DisplayName("When the granted accounts cannot be read, an unknown login id is answered like a wrong password and counts as a failure")]
        public void Login_GrantsUnreadable_LooksLikeAWrongPassword(Type failure)
        {
            Arrange();
            var audit = new RecordingAuditWriter();
            SystemBusinessObject BoWith(bool ownFails) => new(Context(true,
            [
                .. Failing<ICompanyUserRepository>(inner => FailingUsers.Over(inner, ownFails, failure)),
                (typeof(ILoginAttemptTracker), new LoginAttemptTracker(2, TimeSpan.FromMinutes(5))),
                (typeof(IAuditLogWriter), audit), (typeof(AuditLogOptions), new AuditLogOptions { Enabled = true }),
            ]), Guid.Empty, SysProgIds.System);
            var bo = BoWith(ownFails: false);

            foreach (string _ in new[] { "one", "two" })
                Assert.Equal(PolhemMessages.LoginInvalidCredentials, Refusal(() => SignInWith(bo, A, "wrong")));
            Assert.Equal(PolhemMessages.LoginAccountLocked, Refusal(() => SignInWith(bo, A, "wrong")));
            Assert.Equal(3, audit.Entries.Count);

            Assert.Throws(failure, () => { SignInWith(BoWith(ownFails: true), A, "wrong"); });
        }

        /// <summary>Accounts whose lookup by login id fails, as when a database does not answer.</summary>
        public class FailingUsers : DispatchProxy
        {
            private ICompanyUserRepository _inner = null!;
            private bool _ownFails;
            private Type _failure = null!;

            internal static ICompanyUserRepository Over(ICompanyUserRepository inner, bool ownFails, Type failure)
            {
                var proxy = Create<ICompanyUserRepository, FailingUsers>();
                ((FailingUsers)(object)proxy)._inner = inner;
                ((FailingUsers)(object)proxy)._ownFails = ownFails;
                ((FailingUsers)(object)proxy)._failure = failure;
                return proxy;
            }

            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            {
                if (targetMethod!.Name == nameof(ICompanyUserRepository.FindAccount)
                    || (_ownFails && targetMethod.Name == nameof(ICompanyUserRepository.GetUserId))) { throw (Exception)Activator.CreateInstance(_failure, "no answer")!; }
                return targetMethod.Invoke(_inner, args);
            }
        }

        private (Type, object?)[] Failing<TRepository>(Func<TRepository, TRepository> replace) where TRepository : class
            => [(typeof(IRepositoryFactory), new ReplacingFactory<TRepository>((IRepositoryFactory)TestGroup.Overrides(_fx, TestGroup.Deployment(Head))
                .Single(item => item.ServiceType == typeof(IRepositoryFactory)).Instance!, replace))];

        private sealed class ReplacingFactory<TRepository>(IRepositoryFactory inner, Func<TRepository, TRepository> replace) : IRepositoryFactory
            where TRepository : class
        {
            public T CreateFormRepository<T>(Guid accessToken, string progId) where T : class, IDataFormRepository
                => inner.CreateFormRepository<T>(accessToken, progId);

            public T CreateFormRepository<T>(Guid accessToken, string progId, SessionCompanyScope companyScope) where T : class, IDataFormRepository
                => inner.CreateFormRepository<T>(accessToken, progId, companyScope);

            public T Create<T>(Guid accessToken = default) where T : class
                => inner.Create<T>(accessToken) is var created && created is TRepository repository ? (T)(object)replace(repository) : created;
        }

        private sealed class KeepsRoles(ICompanyUserAccessRepository inner) : ICompanyUserAccessRepository
        {
            public IReadOnlyList<CompanyGrantRow> ListGrants(Guid userRowId) => inner.ListGrants(userRowId);

            public CompanyGrantChange ChangeGrants(Guid userRowId, IReadOnlyCollection<CompanyDatabase> addedCompanies,
                IReadOnlyCollection<CompanyDatabase> removedCompanies) => inner.ChangeGrants(userRowId, addedCompanies, removedCompanies);

            public void DeleteRoles(CompanyDatabase company, Guid userRowId) => throw new InvalidOperationException("no roles deleted");

            public IReadOnlyList<GroupAccountRow> ListGroupAccounts(string databaseId, string companyId) => inner.ListGroupAccounts(databaseId, companyId);

            public bool SetGrantEnabled(string companyId, Guid userRowId, bool enabled) => inner.SetGrantEnabled(companyId, userRowId, enabled);
        }
    }
}
