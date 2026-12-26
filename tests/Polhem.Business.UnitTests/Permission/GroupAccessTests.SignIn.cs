using System.ComponentModel;
using Polhem.Business.Form;
using Polhem.Business.Security;
using Polhem.Business.System;
using Polhem.Core.Security;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Logging;
using Polhem.Definition.Security;
using Polhem.Definition.Settings;
using Polhem.Tests.Shared;

namespace Polhem.Business.UnitTests.Permission
{
    // What a granted account can and cannot do by signing in: guess passwords, wait out a lock, bring back its own access or
    // the roles of an earlier grant.
    public sealed partial class GroupAccessTests
    {
        private SystemBusinessObject SystemBo(ILoginAttemptTracker tracker, Guid token = default)
            => new(Context(GroupDatabaseMode.Single, (typeof(ILoginAttemptTracker), tracker)), token, SysProgIds.System);

        private static Guid SignInWith(SystemBusinessObject bo, string companyId, string password)
            => bo.Login(new LoginArgs { CompanyId = companyId, UserId = "alice", Password = password }).AccessToken;

        private void SetPassword() => Company("UPDATE st_user SET password = {0} WHERE sys_rowid = {1}", PasswordHasher.HashPassword(Password), _alice);

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An account whose access was turned off cannot turn it on again with a session another server still accepts")]
        public void SetGroupAccountEnabled_OwnDisabledAccess_IsRefused()
        {
            Arrange();
            Grant(A);
            var stale = Bo(A, _alice);
            Company("UPDATE st_user_access SET enabled = 0 WHERE sys_company_id = {0}", A);

            Assert.Equal(PolhemMessages.UserGrantNotFound, Refusal(() =>
                stale.SetGroupAccountEnabled(new SetGroupAccountEnabledArgs { RowId = _alice, Enabled = true })));

            Assert.False(Assert.Single(Bo(A).GetGroupAccounts(new GetGroupAccountsArgs()).Accounts).Enabled);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Access can be taken back from a disabled company, and naming a company that does not exist is refused")]
        public void SetCompanyAccess_RemovedCompany_MustExist()
        {
            Arrange();
            Grant(A, B);
            Assert.Equal(PolhemMessages.UserGrantCompanyUnknown, Refusal(() => Set(Head, _alice, [], [A, "nosuch"])));
            Assert.Equal(1, Count("st_user_access", A));

            Common("UPDATE st_company SET enabled = 0 WHERE sys_id = {0}", A);
            Set(Head, _alice, [], [A]);
            Assert.Equal(0, Count("st_user_access", A));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Wrong passwords of a granted account count together over the companies it may enter, which the audit says and neither the caller nor the head company sees")]
        public void Login_GrantedAccount_CountsFailuresTogether()
        {
            Arrange();
            SetPassword();
            Grant(A, B);
            var audit = new RecordingAuditWriter();
            var bo = new SystemBusinessObject(Context(GroupDatabaseMode.Single,
                (typeof(ILoginAttemptTracker), new LoginAttemptTracker(3, TimeSpan.FromMinutes(5))),
                (typeof(IAuditLogWriter), audit), (typeof(AuditLogOptions), new AuditLogOptions { Enabled = true })), Guid.Empty, SysProgIds.System);

            foreach (string companyId in new[] { A, B })
                Assert.Equal(PolhemMessages.LoginInvalidCredentials, Refusal(() => SignInWith(bo, companyId, "wrong")));
            Assert.NotEqual(Guid.Empty, SignInWith(bo, A, Password));

            foreach (string companyId in new[] { A, B, B })
                Assert.Equal(PolhemMessages.LoginInvalidCredentials, Refusal(() => SignInWith(bo, companyId, "wrong")));
            audit.Entries.Clear();
            Assert.Equal(PolhemMessages.LoginInvalidCredentials, Refusal(() => SignInWith(bo, A, Password)));
            Assert.Equal(LoginEvent.LockedOut, Assert.IsType<LoginAuditEntry>(Assert.Single(audit.Entries)).Event);

            // The head company neither shows nor suffers the lock.
            Assert.NotEqual(Guid.Empty, SignInWith(bo, Head, Password));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Resetting a password lifts the sign-in lock in every company the account may enter")]
        public void ResetUserPassword_LiftsLockEverywhere()
        {
            Arrange();
            Grant(A);
            var tracker = new LoginAttemptTracker(2, TimeSpan.FromMinutes(5));
            var bo = SystemBo(tracker);
            foreach (string _ in new[] { "one", "two" }) { Refusal(() => SignInWith(bo, A, "wrong")); }
            Assert.Equal(PolhemMessages.LoginAccountLocked, Refusal(() => SignInWith(bo, A, Password)));

            Bo(Head, overrides: (typeof(ILoginAttemptTracker), tracker))
                .ResetUserPassword(new ResetUserPasswordArgs { RowId = _alice, NewPassword = Password });

            Assert.NotEqual(Guid.Empty, SignInWith(bo, A, Password));
            Assert.NotEqual(Guid.Empty, SignInWith(bo, Head, Password));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An account granted again gets no role of the earlier grant, also on a server that still holds the old roles")]
        public void Login_GrantedAgain_HasNoOldRoles()
        {
            Arrange();
            SetPassword();
            Grant(A);
            InsertRole(A, "acct", _alice);
            Assert.Equal(["acct"], _fx.GetRequiredService<IRolePermissionService>().Get(A)!.GetUserRoleIds(_alice));

            // Another server deleted the grant and added it again; this one has not read the notification yet.
            Company("DELETE FROM st_user_role WHERE sys_company_id = {0}", A);
            var token = SignInWith(SystemBo(new LoginAttemptTracker()), A, Password);

            Assert.Empty(Sessions.Get(token)!.CompanyScope.Roles);
        }
    }
}
