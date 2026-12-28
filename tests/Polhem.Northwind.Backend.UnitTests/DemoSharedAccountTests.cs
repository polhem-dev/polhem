using System.ComponentModel;
using System.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Business;
using Polhem.Business.Form;
using Polhem.Business.Permission;
using Polhem.Business.System;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Storage;
using Polhem.Northwind.Blazor.Demo;

namespace Polhem.Northwind.Backend.UnitTests
{
    /// <summary>
    /// On the public demo site no visitor changes the accounts every visitor signs in with, or what those accounts work
    /// through, while a visitor's own accounts and roles behave as in the framework. Each test signs in for real, over
    /// the seeded database.
    /// </summary>
    [Collection(NorthwindSeedCollection.Name)]
    public sealed class DemoSharedAccountTests
    {
        private const string NewPassword = "a new pass phrase";
        private readonly IServiceProvider _services;
        private readonly BusinessObjectFactory _demo;

        public DemoSharedAccountTests(NorthwindSeedFixture fixture)
        {
            _services = fixture.Services;
            NorthwindSchemaSeeder.EnsureSchemaAndSeed(
                _services.GetRequiredService<IDefineAccess>(),
                _services.GetRequiredService<IDbConnectionManager>(),
                _services.GetRequiredService<IDbAccessFactory>());

            var registrations = new ServiceCollection();
            registrations.AddSingleton<IBoTypeResolver>(_ => _services.GetRequiredService<IBoTypeResolver>());
            NorthwindDemo.ProtectSharedAccounts(registrations);
            _demo = new BusinessObjectFactory(
                _services,
                _services.GetRequiredService<IDefineAccess>(),
                _services.GetRequiredService<ISessionInfoService>(),
                _services.GetRequiredService<ILanguageService>(),
                registrations.BuildServiceProvider().GetRequiredService<IBoTypeResolver>());
        }

        public static TheoryData<string> SeededAccounts => [.. NorthwindSchemaSeeder.AccountIds];

        public static TheoryData<string> SeededRoles => [.. NorthwindSchemaSeeder.RoleIds];

        [Theory]
        [MemberData(nameof(SeededAccounts))]
        [DisplayName("A seeded account cannot change its own password on the demo site")]
        public void ChangePassword_SeededAccount_IsRefused(string userId)
        {
            var system = Bo<SystemBusinessObject>(SignIn(userId), SysProgIds.System);

            AssertRefused("DemoSite.AccountFixed", () => system.ChangePassword(
                new ChangePasswordArgs { CurrentPassword = NorthwindCredentials.Password, NewPassword = NewPassword }));

            SignIn(userId);
        }

        [Theory]
        [MemberData(nameof(SeededAccounts))]
        [DisplayName("Nobody resets the password of a seeded account on the demo site")]
        public void ResetUserPassword_SeededAccount_IsRefused(string userId)
        {
            var user = Bo<UserBusinessObject>(SignIn(), SysProgIds.User);

            AssertRefused("DemoSite.AccountFixed", () => user.ResetUserPassword(
                new ResetUserPasswordArgs { RowId = RowId("st_user", userId), NewPassword = NewPassword }));

            SignIn(userId);
        }

        [Theory]
        [MemberData(nameof(SeededAccounts))]
        [DisplayName("Nobody changes which companies a seeded account may enter on the demo site")]
        public void CompanyAccess_SeededAccount_IsRefused(string userId)
        {
            var user = Bo<UserBusinessObject>(SignIn(), SysProgIds.User);
            Guid rowId = RowId("st_user", userId);

            AssertRefused("DemoSite.AccountFixed", () => user.SetCompanyAccess(new SetCompanyAccessArgs { RowId = rowId, AddedCompanyIds = ["other"] }));
            AssertRefused("DemoSite.AccountFixed", () => user.SetGroupAccountEnabled(new SetGroupAccountEnabledArgs { RowId = rowId }));
        }

        [Theory]
        [InlineData("enabled", false)]
        [InlineData("culture", "zh-TW")]
        [DisplayName("A seeded account cannot be disabled or edited in the User form of the demo site")]
        public void SaveUser_SeededAccount_IsRefused(string field, object value)
        {
            var user = Bo<UserBusinessObject>(SignIn(), SysProgIds.User);
            var dataSet = Load(user, RowId("st_user", NorthwindCredentials.ReadOnlyUserId));
            dataSet.Tables["User"]!.Rows[0][field] = value;

            AssertRefused("DemoSite.AccountFixed", () => user.Save(new SaveArgs { DataSet = dataSet }));

            SignIn(NorthwindCredentials.ReadOnlyUserId);
        }

        [Fact]
        [DisplayName("A payload that names a seeded account by another login id is refused all the same")]
        public void SaveUser_SeededAccountUnderAnotherLoginId_IsRefused()
        {
            var user = Bo<UserBusinessObject>(SignIn(), SysProgIds.User);
            var dataSet = Load(user, RowId("st_user", NorthwindCredentials.ReadOnlyUserId));
            var row = dataSet.Tables["User"]!.Rows[0];
            row[SysFields.Id] = "someone";
            dataSet.AcceptChanges();
            row["enabled"] = false;

            AssertRefused("DemoSite.AccountFixed", () => user.Save(new SaveArgs { DataSet = dataSet }));
        }

        [Theory]
        [MemberData(nameof(SeededRoles))]
        [DisplayName("A seeded role cannot be deleted on the demo site")]
        public void DeleteRole_SeededRole_IsRefused(string roleId)
        {
            var role = Bo<RoleBusinessObject>(SignIn(), SysProgIds.Role);

            AssertRefused("DemoSite.RoleFixed", () => role.Delete(new DeleteArgs { RowId = RowId("st_role", roleId) }));

            Assert.NotEqual(Guid.Empty, RowId("st_role", roleId));
        }

        [Theory]
        [InlineData("RoleGrant")]
        [InlineData("RoleUser")]
        [DisplayName("A seeded role loses no grant and no user on the demo site, even when the role row itself is unchanged")]
        public void SaveRole_SeededRoleDetailDeleted_IsRefused(string table)
        {
            var role = Bo<RoleBusinessObject>(SignIn(), SysProgIds.Role);
            var dataSet = Load(role, RowId("st_role", "OrderClerk"));
            dataSet.Tables[table]!.Rows[0].Delete();

            AssertRefused("DemoSite.RoleFixed", () => role.Save(new SaveArgs { DataSet = dataSet }));
        }

        [Fact]
        [DisplayName("A payload that names a seeded role by another id is refused all the same")]
        public void SaveRole_SeededRoleUnderAnotherId_IsRefused()
        {
            var role = Bo<RoleBusinessObject>(SignIn(), SysProgIds.Role);
            var dataSet = Load(role, RowId("st_role", "OrderClerk"));
            dataSet.Tables["Role"]!.Rows[0][SysFields.Id] = "Mine";
            dataSet.AcceptChanges();
            dataSet.Tables["RoleUser"]!.Rows[0].Delete();

            AssertRefused("DemoSite.RoleFixed", () => role.Save(new SaveArgs { DataSet = dataSet }));
        }

        [Fact]
        [DisplayName("A row of a seeded role cannot be taken out of it through a visitor's own role")]
        public void SaveRole_SeededRoleUserMovedToOwnRole_IsRefused()
        {
            var role = Bo<RoleBusinessObject>(SignIn(), SysProgIds.Role);
            var own = NewRole(role, TestId("r"));
            var stolen = Load(role, RowId("st_role", "OrderClerk")).Tables["RoleUser"]!.Rows[0];
            own.Tables["RoleUser"]!.ImportRow(stolen);
            own.Tables["RoleUser"]!.Rows[0].Delete();

            Assert.Throws<ForbiddenException>(() => role.Save(new SaveArgs { DataSet = own }));
        }

        [Theory]
        [InlineData("OrderClerk")]
        [InlineData(" orderviewer ")]
        [DisplayName("A new role cannot take the id of a seeded role on the demo site")]
        public void SaveRole_NewRoleWithSeededId_IsRefused(string roleId)
        {
            var role = Bo<RoleBusinessObject>(SignIn(), SysProgIds.Role);

            AssertRefused("DemoSite.RoleFixed", () => role.Save(new SaveArgs { DataSet = NewRole(role, roleId) }));
        }

        [Fact]
        [DisplayName("A visitor's own role cannot list a seeded account on the demo site")]
        public void SaveRole_NewRoleWithSeededAccount_IsRefused()
        {
            var role = Bo<RoleBusinessObject>(SignIn(), SysProgIds.Role);
            var dataSet = NewRole(role, TestId("r"));
            AddUser(dataSet, NorthwindCredentials.ReadOnlyUserId);

            AssertRefused("DemoSite.RoleUserFixed", () => role.Save(new SaveArgs { DataSet = dataSet }));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        [DisplayName("A grant for a seeded role is refused when the payload carries no live role")]
        public void SaveRole_GrantWithoutLiveRole_IsRefused(bool withDeletedRole)
        {
            var role = Bo<RoleBusinessObject>(SignIn(), SysProgIds.Role);
            string roleId = TestId("r");
            role.Save(new SaveArgs { DataSet = NewRole(role, roleId) });
            var dataSet = Load(role, RowId("st_role", roleId));
            if (withDeletedRole) { dataSet.Tables["Role"]!.Rows[0].Delete(); }
            else { dataSet.Tables["Role"]!.Rows.Clear(); }
            AddGrant(dataSet, Guid.Empty, "2", "0");
            dataSet.Tables["RoleGrant"]!.Rows[0]["role_id"] = "OrderViewer";

            Assert.Throws<ForbiddenException>(() => role.Save(new SaveArgs { DataSet = dataSet }));
        }

        [Theory]
        [InlineData("2", "garbage")]
        [InlineData("garbage", "0")]
        [InlineData("2", "0.5")]
        [DisplayName("A grant whose action or scope is no whole number is refused, so sign-in goes on")]
        public void SaveRole_GrantWithTextForNumber_IsRefused(string action, string scope)
        {
            var role = Bo<RoleBusinessObject>(SignIn(), SysProgIds.Role);
            var dataSet = NewRole(role, TestId("r"));
            var rowId = (Guid)dataSet.Tables["Role"]!.Rows[0][SysFields.RowId];
            Retype(dataSet, "RoleGrant", typeof(string), "action", "scope");
            AddGrant(dataSet, rowId, action, scope);

            Assert.Throws<InvalidRequestValueException>(() => role.Save(new SaveArgs { DataSet = dataSet }));

            Assert.Equal(0, ValueUtilities.CInt(Scalar(
                "SELECT COUNT(*) FROM st_role_grant WHERE sys_master_rowid = {0}", rowId) ?? 0));
        }

        [Theory]
        [InlineData("RoleUser", "role_id")]
        [InlineData("RoleGrant", "role_id")]
        [InlineData("RoleGrant", "model_id")]
        [InlineData("RoleGrant", "scope")]
        [DisplayName("A binary value in a column the permission load reads is refused, so sign-in goes on")]
        public void SaveRole_BinaryPermissionValue_IsRefused(string table, string column)
        {
            var role = Bo<RoleBusinessObject>(SignIn(), SysProgIds.Role);
            var dataSet = NewRole(role, TestId("r"));
            Retype(dataSet, table, typeof(byte[]), column);
            var row = dataSet.Tables[table]!.NewRow();
            row[SysFields.RowId] = Guid.NewGuid();
            row[SysFields.MasterRowId] = dataSet.Tables["Role"]!.Rows[0][SysFields.RowId];
            row[column] = Guid.NewGuid().ToByteArray();
            dataSet.Tables[table]!.Rows.Add(row);

            Assert.Throws<InvalidRequestValueException>(() => role.Save(new SaveArgs { DataSet = dataSet }));
        }

        [Fact]
        [DisplayName("A binary user row id is read as the GUID it holds, and refused when it names no account")]
        public void SaveRole_BinaryUserRowId_IsCheckedAsGuid()
        {
            var role = Bo<RoleBusinessObject>(SignIn(), SysProgIds.Role);
            var dataSet = NewRole(role, TestId("r"));
            Retype(dataSet, "RoleUser", typeof(byte[]), "user_rowid");
            var row = dataSet.Tables["RoleUser"]!.NewRow();
            row[SysFields.RowId] = Guid.NewGuid();
            row[SysFields.MasterRowId] = dataSet.Tables["Role"]!.Rows[0][SysFields.RowId];
            row["user_rowid"] = Guid.NewGuid().ToByteArray();
            dataSet.Tables["RoleUser"]!.Rows.Add(row);

            AssertRefused(PolhemMessages.RoleUserUnknown, () => role.Save(new SaveArgs { DataSet = dataSet }));
        }

        [Fact]
        [DisplayName("A grant whose scope is a number past the integer range is refused")]
        public void SaveRole_ScopePastIntegerRange_IsRefused()
        {
            var role = Bo<RoleBusinessObject>(SignIn(), SysProgIds.Role);
            var dataSet = NewRole(role, TestId("r"));
            Retype(dataSet, "RoleGrant", typeof(long), "scope");
            AddGrant(dataSet, (Guid)dataSet.Tables["Role"]!.Rows[0][SysFields.RowId], "2", "1099511627776");

            Assert.Throws<InvalidRequestValueException>(() => role.Save(new SaveArgs { DataSet = dataSet }));
        }

        [Fact]
        [DisplayName("A permission model can be neither saved nor deleted on the demo site")]
        public void PermissionModel_SaveAndDelete_AreRefused()
        {
            var model = Bo<PermissionModelBusinessObject>(SignIn(), SysProgIds.PermissionModel);
            var dataSet = model.GetNewData(new GetNewDataArgs()).DataSet!;
            dataSet.Tables["PermissionModel"]!.Rows[0]["model_id"] = "Mine";

            AssertRefused("DemoSite.PermissionModelFixed", () => model.Save(new SaveArgs { DataSet = dataSet }));
            AssertRefused("DemoSite.PermissionModelFixed", () => model.Delete(new DeleteArgs { RowId = Guid.NewGuid() }));
        }

        [Fact]
        [DisplayName("A visitor's own account and role keep every account command on the demo site")]
        public void OwnAccountAndRole_EveryCommand_Works()
        {
            var token = SignIn();
            var user = Bo<UserBusinessObject>(token, SysProgIds.User);
            var role = Bo<RoleBusinessObject>(token, SysProgIds.Role);
            string userId = TestId("u");
            var account = user.GetNewData(new GetNewDataArgs()).DataSet!;
            account.Tables["User"]!.Rows[0][SysFields.Id] = userId;
            account.Tables["User"]!.Rows[0][SysFields.Name] = userId;
            user.Save(new SaveArgs { DataSet = account });
            var rowId = RowId("st_user", userId);

            user.ResetUserPassword(new ResetUserPasswordArgs { RowId = rowId, NewPassword = NewPassword });
            Bo<SystemBusinessObject>(SignIn(userId, NewPassword), SysProgIds.System).ChangePassword(
                new ChangePasswordArgs { CurrentPassword = NewPassword, NewPassword = NewPassword + "2" });
            SignIn(userId, NewPassword + "2");

            string roleId = TestId("r");
            var ownRole = NewRole(role, roleId);
            AddUser(ownRole, userId);
            AddGrant(ownRole, (Guid)ownRole.Tables["Role"]!.Rows[0][SysFields.RowId], "2", "0");
            role.Save(new SaveArgs { DataSet = ownRole });
            role.Delete(new DeleteArgs { RowId = RowId("st_role", roleId) });
            Assert.Equal(Guid.Empty, RowId("st_role", roleId));

            var stored = Load(user, rowId);
            stored.Tables["User"]!.Rows[0]["enabled"] = false;
            user.Save(new SaveArgs { DataSet = stored });
            Assert.Throws<UserMessageException>(() => SignIn(userId, NewPassword + "2"));
        }

        [Fact]
        [DisplayName("Without the demo site's registration a seeded account changes its password as usual")]
        public void ChangePassword_DevelopmentHost_Works()
        {
            var development = _services.GetRequiredService<IBusinessObjectFactory>();
            var system = (SystemBusinessObject)development.CreateBusinessObject(
                SignIn(NorthwindCredentials.ZhTwUserId), SysProgIds.System, isLocalCall: true);
            Assert.Equal(typeof(SystemBusinessObject), system.GetType());
            var rowId = RowId("st_user", NorthwindCredentials.ZhTwUserId);
            var hash = Scalar("SELECT password FROM st_user WHERE sys_rowid = {0}", rowId);
            try
            {
                system.ChangePassword(new ChangePasswordArgs
                {
                    CurrentPassword = NorthwindCredentials.ZhTwPassword, NewPassword = NewPassword,
                });
                SignIn(NorthwindCredentials.ZhTwUserId, NewPassword);
            }
            finally
            {
                // The database is shared with the other seed tests, and the published password is too short to set again.
                Db.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    "UPDATE st_user SET password = {0} WHERE sys_rowid = {1}", hash!, rowId));
            }
        }

        [Fact]
        [DisplayName("AddNorthwindDemo puts the protection in place")]
        public void AddNorthwindDemo_ReplacesTheBusinessObjectResolver()
        {
            bool debugMode = SysInfo.IsDebugMode;
            string bundle = Directory.CreateTempSubdirectory("polhem-demo-bundle-").FullName;
            try
            {
                File.WriteAllText(Path.Combine(bundle, "index.html"), string.Empty);
                var builder = WebApplication.CreateBuilder(
                [
                    $"--Northwind:BrowserBundle={bundle}", $"--Northwind:BlazorWasmBundle={bundle}", $"--Northwind:FluentWasmBundle={bundle}",
                ]);
                builder.Services.AddSingleton<IBoTypeResolver>(_ => _services.GetRequiredService<IBoTypeResolver>());

                builder.AddNorthwindDemo();

                using var provider = builder.Services.BuildServiceProvider();
                Assert.IsType<SharedAccountBoTypeResolver>(provider.GetRequiredService<IBoTypeResolver>());
            }
            finally
            {
                SysInfo.IsDebugMode = debugMode;
                Directory.Delete(bundle, recursive: true);
            }
        }

        [Fact]
        [DisplayName("Every refusal has a Traditional Chinese text")]
        public void Refusals_HaveChineseText()
        {
            var language = _services.GetRequiredService<IDefineAccess>().GetLanguage("zh-TW", "DemoSite");
            UserMessageException[] refusals =
            [
                SharedAccounts.AccountRefused(), SharedAccounts.RoleRefused(),
                SharedAccounts.RoleUserRefused(), SharedAccounts.PermissionModelRefused(),
            ];

            Assert.All(refusals, refusal => Assert.True(language!.Items!.Contains(refusal.MessageKey["DemoSite.".Length..])));
        }

        private DbAccess Db => _services.GetRequiredService<IDbAccessFactory>().Create(NorthwindCredentials.CompanyDatabaseId);

        private T Bo<T>(Guid accessToken, string progId)
            => (T)_demo.CreateBusinessObject(accessToken, progId, isLocalCall: true);

        private Guid SignIn(string userId = NorthwindCredentials.UserId, string password = NorthwindCredentials.Password)
            => Bo<SystemBusinessObject>(Guid.Empty, SysProgIds.System).Login(
                new LoginArgs { CompanyId = OwnerCompanyId(userId), UserId = userId, Password = password }).AccessToken;

        private static string OwnerCompanyId(string userId)
            => userId == NorthwindCredentials.SubsidiaryUserId
                ? NorthwindCredentials.SubsidiaryCompanyId
                : NorthwindCredentials.CompanyId;

        private static DataSet Load(FormBusinessObject form, Guid rowId)
        {
            var dataSet = form.GetData(new GetDataArgs { RowId = rowId }).DataSet!;
            dataSet.AcceptChanges();
            return dataSet;
        }

        private static DataSet NewRole(RoleBusinessObject role, string roleId)
        {
            var dataSet = role.GetNewData(new GetNewDataArgs()).DataSet!;
            dataSet.Tables["Role"]!.Rows[0][SysFields.Id] = roleId;
            return dataSet;
        }

        private static void AddUser(DataSet role, string userId)
        {
            var row = role.Tables["RoleUser"]!.NewRow();
            row[SysFields.RowId] = Guid.NewGuid();
            row[SysFields.MasterRowId] = role.Tables["Role"]!.Rows[0][SysFields.RowId];
            row["user_id"] = userId;
            role.Tables["RoleUser"]!.Rows.Add(row);
        }

        private static void AddGrant(DataSet role, Guid masterRowId, string action, string scope)
        {
            var row = role.Tables["RoleGrant"]!.NewRow();
            row[SysFields.RowId] = Guid.NewGuid();
            row[SysFields.MasterRowId] = masterRowId;
            row["model_id"] = "Order";
            row["action"] = action;
            row["scope"] = scope;
            role.Tables["RoleGrant"]!.Rows.Add(row);
        }

        // A caller of the API chooses the column types of its payload.
        private static void Retype(DataSet role, string tableName, Type type, params string[] columns)
        {
            var table = role.Tables[tableName]!;
            foreach (string column in columns)
            {
                table.Columns.Remove(column);
                table.Columns.Add(column, type);
            }
        }

        private static string TestId(string prefix) => prefix + Guid.NewGuid().ToString("N")[..10];

        private static void AssertRefused(string messageKey, Action action)
            => Assert.Equal(messageKey, Assert.Throws<UserMessageException>(action).MessageKey);

        private object? Scalar(string sql, params object[] values)
            => Db.Execute(new DbCommandSpec(DbCommandKind.Scalar, sql, values)).Scalar;

        // Both companies hold the seeded roles, so a row is looked up in the company the tests sign in to.
        private Guid RowId(string table, string sysId)
            => ValueUtilities.CGuid(Scalar($"SELECT sys_rowid FROM {table} WHERE sys_company_id = {{0}} AND sys_id = {{1}}",
                OwnerCompanyId(sysId), sysId) ?? Guid.Empty);
    }
}
