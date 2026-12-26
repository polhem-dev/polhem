using System.ComponentModel;
using System.Data;
using Polhem.Business.Form;
using Polhem.Business.Permission;
using Polhem.Core;
using Polhem.Core.Exceptions;
using Polhem.Core.Security;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Filters;
using Polhem.Definition.Forms;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Logging;
using Polhem.Definition.Security;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.Form;
using Polhem.Repository.Abstractions.System;
using Polhem.Tests.Shared;

namespace Polhem.Business.UnitTests.Permission
{
    /// <summary>
    /// The company account form (<c>User</c>) and its password reset: what a save refuses, that no call reaches an
    /// account of another company in the same database, and that disabling or resetting an account ends its sessions.
    /// </summary>
    /// <remarks>
    /// The business object reaches the seed company's database through DI, so the gate is <c>SQLServer</c>. Each test owns
    /// its accounts.
    /// </remarks>
    public class UserFormTests : IClassFixture<PermittedSharedDbFixture>
    {
        private const string CompanyId = SharedDatabaseState.SeedCompanyId;
        private const string OtherCompanyId = "userform2";
        private const string Password = "a new pass phrase";
        private readonly PermittedSharedDbFixture _fx;

        public UserFormTests(PermittedSharedDbFixture fx) { _fx = fx; }

        private sealed class RecordingAuditWriter : IAuditLogWriter
        {
            public List<AuditEntry> Entries { get; } = [];
            public void Write(AuditEntry entry) => Entries.Add(entry);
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

        private IDbConnectionManager Connections => _fx.GetRequiredService<IDbConnectionManager>();
        private ISessionInfoService Sessions => _fx.GetRequiredService<ISessionInfoService>();
        private IRepositoryFactory Repositories => _fx.GetRequiredService<IRepositoryFactory>();
        private ISessionRepository SessionRepository => Repositories.Create<ISessionRepository>();

        /// <summary>A business object of a session signed in to the seed company as <paramref name="callerRowId"/>.</summary>
        private UserBusinessObject NewBo(Guid callerRowId = default, params (Type, object?)[] overrides)
        {
            var session = NewSession(callerRowId == Guid.Empty ? Guid.NewGuid() : callerRowId);
            Sessions.Set(session);
            return new UserBusinessObject(TestBusinessObjectContext.CreateWithOverrides(_fx, overrides), session.AccessToken, SysProgIds.User);
        }

        private static SessionInfo NewSession(Guid userRowId) => new()
        {
            AccessToken = Guid.NewGuid(),
            UserId = "user_form_test",
            UserName = "user_form_test",
            OwnerCompanyId = CompanyId,
            ExpiredAt = DateTime.UtcNow.AddHours(1),
            CompanyScope = new SessionCompanyScope(CompanyId, string.Empty, [], userRowId, Guid.Empty, Guid.Empty),
        };

        /// <summary>Stores a session of an account, on the server and in its cache, and returns its token.</summary>
        private Guid SignIn(Guid userRowId)
        {
            var session = NewSession(userRowId);
            SessionRepository.InsertSession(new SessionUser
            {
                AccessToken = session.AccessToken, UserId = session.UserId, UserName = session.UserName,
                EndTime = session.ExpiredAt, CompanyId = CompanyId, OwnerCompanyId = CompanyId, UserRowId = userRowId,
            });
            Sessions.Set(session);
            return session.AccessToken;
        }

        private bool IsSignedIn(Guid accessToken)
            => SessionRepository.GetSession(accessToken) is not null || Sessions.Get(accessToken) is not null;

        private void WithAccount(Action<string, Guid> test, string? owner = null, bool projection = false)
        {
            string userId = TestUsers.Create(Connections, "uf");
            Guid rowId = TestUsers.GetRowId(Connections, userId);
            try
            {
                if (owner is not null) { Update(rowId, "sys_company_id", owner); }
                if (projection) { Update(rowId, "is_projection", true); }
                test(userId, rowId);
            }
            finally
            {
                SessionRepository.DeleteUserSessions(rowId, Sessions.RemoveByStorageKey);
                _fx.NewDbAccess(TestUsers.DefaultDatabaseId).Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    "DELETE FROM st_user WHERE sys_rowid = {0}", rowId));
            }
        }

        private void Update(Guid rowId, string column, object value)
            => _fx.NewDbAccess(TestUsers.DefaultDatabaseId).Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                $"UPDATE st_user SET {column} = {{0}} WHERE sys_rowid = {{1}}", value, rowId));

        private object? Read(Guid rowId, string column)
            => _fx.NewDbAccess(TestUsers.DefaultDatabaseId).Execute(new DbCommandSpec(DbCommandKind.Scalar,
                $"SELECT {column} FROM st_user WHERE sys_rowid = {{0}}", rowId)).Scalar;

        private DataSet Load(Guid rowId)
        {
            var dataSet = NewBo().GetData(new GetDataArgs { RowId = rowId }).DataSet!;
            dataSet.AcceptChanges();
            return dataSet;
        }

        private static DataRow Master(DataSet dataSet) => dataSet.Tables[SysProgIds.User]!.Rows[0];

        private DataSet NewAccount(string userId)
        {
            var dataSet = NewBo().GetNewData(new GetNewDataArgs()).DataSet!;
            Master(dataSet)[SysFields.Id] = userId;
            Master(dataSet)[SysFields.Name] = "New account";
            return dataSet;
        }

        private static string NewUserId() => "uf" + Guid.NewGuid().ToString("N")[..12];

        private static string? SaveFailure(UserBusinessObject bo, DataSet dataSet)
            => Assert.Throws<UserMessageException>(() => bo.Save(new SaveArgs { DataSet = dataSet })).MessageKey;

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A saved new account belongs to the signed-in company, has a trimmed login id, and has no password whatever the payload carries")]
        public void Save_NewAccount_IgnoresCallerSuppliedOwnerAndPassword()
        {
            string userId = NewUserId();
            var dataSet = NewAccount($" {userId} ");
            var table = dataSet.Tables[SysProgIds.User]!;
            Guid rowId = ValueUtilities.CGuid(Master(dataSet)[SysFields.RowId]);
            foreach (string column in new[] { "password", SysFields.CompanyId, "is_projection" })
            {
                if (!table.Columns.Contains(column)) { table.Columns.Add(column, typeof(string)); }
            }
            Master(dataSet)["password"] = PasswordHasher.HashPassword(Password);
            Master(dataSet)[SysFields.CompanyId] = OtherCompanyId;
            Master(dataSet)["is_projection"] = "1";
            try
            {
                NewBo().Save(new SaveArgs { DataSet = dataSet });

                Assert.Equal(userId, Read(rowId, "sys_id"));
                Assert.Equal(CompanyId, Read(rowId, "sys_company_id"));
                Assert.False(ValueUtilities.CBool(Read(rowId, "is_projection")!));
                Assert.Equal(string.Empty, ValueUtilities.CStr(Read(rowId, "password")!).Trim());
                Assert.True(ValueUtilities.CBool(Read(rowId, "enabled")!));
            }
            finally
            {
                TestUsers.Delete(Connections, userId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A new account with a login id the company already uses is refused")]
        public void Save_DuplicatedLoginId_IsRefused()
            => WithAccount((userId, _) => Assert.Equal(PolhemMessages.UserIdDuplicated, SaveFailure(NewBo(), NewAccount(userId))));

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The login id of a saved account cannot change, even when the payload claims the new one was stored")]
        public void Save_ChangedLoginId_IsRefused()
            => WithAccount((userId, rowId) =>
            {
                var honest = Load(rowId);
                Master(honest)[SysFields.Id] = NewUserId();
                Assert.Equal(PolhemMessages.UserIdChanged, SaveFailure(NewBo(), honest));

                var forged = Load(rowId);
                Master(forged)[SysFields.Id] = NewUserId();
                forged.AcceptChanges();
                Master(forged)[SysFields.Name] = "Changed";
                Assert.Equal(PolhemMessages.UserIdChanged, SaveFailure(NewBo(), forged));
                Assert.Equal(userId, Read(rowId, "sys_id"));
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Nobody disables their own account, even when the payload claims it was disabled already")]
        public void Save_DisablesSelf_IsRefused()
            => WithAccount((_, rowId) =>
            {
                var honest = Load(rowId);
                Master(honest)["enabled"] = false;
                Assert.Equal(PolhemMessages.UserDisablesSelf, SaveFailure(NewBo(rowId), honest));

                var forged = Load(rowId);
                Master(forged)["enabled"] = false;
                forged.AcceptChanges();
                Master(forged)[SysFields.Name] = "Changed";
                Assert.Equal(PolhemMessages.UserDisablesSelf, SaveFailure(NewBo(rowId), forged));
                Assert.True(ValueUtilities.CBool(Read(rowId, "enabled")!));
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Disabling an account ends its sessions and no other account's, and editing an enabled one ends none")]
        public void Save_Disabled_EndsSessions()
            => WithAccount((_, rowId) => WithAccount((_, otherRowId) =>
            {
                Guid ended = SignIn(rowId), kept = SignIn(otherRowId);
                var renamed = Load(rowId);
                Master(renamed)[SysFields.Name] = "Renamed";
                NewBo().Save(new SaveArgs { DataSet = renamed });
                Assert.True(IsSignedIn(ended));

                var disabled = Load(rowId);
                Master(disabled)["enabled"] = false;
                NewBo().Save(new SaveArgs { DataSet = disabled });

                Assert.False(IsSignedIn(ended));
                Assert.True(IsSignedIn(kept));
                Assert.False(ValueUtilities.CBool(Read(rowId, "enabled")!));
            }));

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Deleting an account is refused, by row id and as a deleted row of a save")]
        public void Delete_IsRefused()
            => WithAccount((_, rowId) =>
            {
                Assert.NotNull(Record.Exception(() => NewBo().Delete(new DeleteArgs { RowId = rowId })));

                var dataSet = Load(rowId);
                Master(dataSet).Delete();
                Assert.NotNull(Record.Exception(() => NewBo().Save(new SaveArgs { DataSet = dataSet })));

                Assert.NotNull(Read(rowId, "sys_id"));
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An account of another company in the same database is neither listed, looked up, read, edited, disabled nor given a password")]
        public void OtherCompany_IsOutOfReach()
            => WithAccount((userId, rowId) =>
            {
                Guid session = SignIn(rowId);
                var filter = FilterCondition.Equal(SysFields.Id, userId);
                Assert.Empty(NewBo().GetList(new GetListArgs { Filter = filter }).Table!.Rows);
                Assert.Empty(NewBo().GetLookup(new GetLookupArgs { SearchText = userId }).Table!.Rows);
                var data = NewBo().GetData(new GetDataArgs { RowId = rowId }).DataSet;
                Assert.True(data is null || data.Tables[SysProgIds.User]!.Rows.Count == 0);

                // What a caller who knows the row id can build without reading the account.
                var forged = NewAccount(userId);
                Master(forged)[SysFields.RowId] = rowId;
                forged.AcceptChanges();
                Master(forged)["enabled"] = false;
                // The form engine finds no such record in the company before the account's own checks run.
                Assert.Equal(PolhemMessages.SaveConcurrencyConflict, SaveFailure(NewBo(), forged));
                // Without the date column the engine has nothing to look up, and the account's check refuses the save.
                forged.Tables[SysProgIds.User]!.Columns.Remove("sys_insert_time");
                Assert.Equal(PolhemMessages.UserNotMaintained, SaveFailure(NewBo(), forged));
                Assert.Equal(PolhemMessages.UserNotMaintained, ResetFailure(NewBo(), rowId));

                Assert.True(ValueUtilities.CBool(Read(rowId, "enabled")!));
                Assert.Equal(string.Empty, ValueUtilities.CStr(Read(rowId, "password")!).Trim());
                Assert.True(IsSignedIn(session));
            }, OtherCompanyId);

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An unchanged row of another company's disabled account in the payload ends none of its sessions")]
        public void Save_UnchangedForeignRow_EndsNoSession()
            => WithAccount((userId, rowId) =>
            {
                Update(rowId, "enabled", false);
                Guid session = SignIn(rowId);
                var forged = NewAccount(userId);
                Master(forged)[SysFields.RowId] = rowId;
                Master(forged)["enabled"] = false;
                forged.AcceptChanges();

                Record.Exception(() => NewBo().Save(new SaveArgs { DataSet = forged }));

                Assert.NotNull(SessionRepository.GetSession(session));
            }, OtherCompanyId);

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A copy of an account kept elsewhere is not edited and gets no password")]
        public void Projection_IsNotMaintained()
            => WithAccount((_, rowId) =>
            {
                var dataSet = Load(rowId);
                Master(dataSet)[SysFields.Name] = "Changed";
                Assert.Equal(PolhemMessages.UserNotMaintained, SaveFailure(NewBo(), dataSet));
                Assert.Equal(PolhemMessages.UserNotMaintained, ResetFailure(NewBo(), rowId));
            }, projection: true);

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("No read of the form returns the password column, and neither a filter nor a sort can name it")]
        public void Reads_NeverReturnThePassword()
            => WithAccount((userId, rowId) =>
            {
                TestUsers.SetPasswordHash(Connections, userId, PasswordHasher.HashPassword(Password));
                var filter = FilterCondition.Equal(SysFields.Id, userId);

                var tables = new[]
                {
                    NewBo().GetList(new GetListArgs { Filter = filter }).Table!,
                    NewBo().GetLookup(new GetLookupArgs { SearchText = userId }).Table!,
                    NewBo().GetData(new GetDataArgs { RowId = rowId }).DataSet!.Tables[SysProgIds.User]!,
                };
                Assert.All(tables, table =>
                {
                    Assert.Single(table.Rows);
                    Assert.False(table.Columns.Contains("password"));
                });
                Assert.NotNull(Record.Exception(() => NewBo().GetList(new GetListArgs { Filter = FilterCondition.Equal("password", "x") })));
                Assert.NotNull(Record.Exception(() => NewBo().GetList(new GetListArgs { SelectFields = "sys_id,password" })));
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("ResetUserPassword stores a hash of the password and ends the account's sessions, and no other account's")]
        public void ResetUserPassword_StoresPasswordAndEndsSessions()
            => WithAccount((userId, rowId) => WithAccount((_, otherRowId) =>
            {
                Guid ended = SignIn(rowId), kept = SignIn(otherRowId);

                NewBo().ResetUserPassword(new ResetUserPasswordArgs { RowId = rowId, NewPassword = Password });

                Assert.True(PasswordHasher.VerifyPassword(Password, TestUsers.GetPasswordHash(Connections, userId)));
                Assert.False(IsSignedIn(ended));
                Assert.True(IsSignedIn(kept));
            }));

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("ResetUserPassword is refused without the Update permission, outside the caller's record scope, and for a password of a wrong length")]
        public void ResetUserPassword_NotAllowed_ChangesNothing()
            => WithAccount((userId, rowId) =>
            {
                Guid session = SignIn(rowId);
                Assert.Throws<ForbiddenException>(() => NewBo(default, (typeof(ICompanyAuthorizationService), new DenyAllAuthorization()))
                    .ResetUserPassword(new ResetUserPasswordArgs { RowId = rowId, NewPassword = Password }));
                Assert.Equal(PolhemMessages.UserNotMaintained, ResetFailure(NewBo(default, (typeof(IScopeResolver), new NothingInScope())), rowId));
                Assert.Equal(PolhemMessages.PasswordLength, ResetFailure(NewBo(), rowId, "short"));
                Assert.Equal(PolhemMessages.PasswordLength, ResetFailure(NewBo(), rowId, new string('x', 1025)));
                Assert.Equal(PolhemMessages.UserNotMaintained, ResetFailure(NewBo(), Guid.NewGuid()));

                Assert.Equal(string.Empty, TestUsers.GetPasswordHash(Connections, userId).Trim());
                Assert.True(IsSignedIn(session));
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Disabling an account and resetting its password are recorded whatever the company's audit rules say, and no entry holds a password")]
        public void Audit_RecordsDisableAndReset_WithoutPassword()
            => WithAccount((userId, rowId) =>
            {
                var writer = new RecordingAuditWriter();
                (Type, object?)[] overrides =
                [
                    (typeof(IAuditLogWriter), writer),
                    (typeof(AuditLogOptions), new AuditLogOptions { Enabled = true, ChangeEnabled = false }),
                ];
                NewBo(default, overrides).ResetUserPassword(new ResetUserPasswordArgs { RowId = rowId, NewPassword = Password });

                var dataSet = Load(rowId);
                dataSet.Tables[SysProgIds.User]!.Columns.Add("password", typeof(string));
                dataSet.AcceptChanges();
                Master(dataSet)["password"] = Password;
                Master(dataSet)["enabled"] = false;
                NewBo(default, overrides).Save(new SaveArgs { DataSet = dataSet });

                var changes = writer.Entries.OfType<ChangeAuditEntry>().ToList();
                Assert.Equal(2, changes.Count);
                Assert.All(changes, entry => Assert.Equal(rowId.ToString(), entry.RowKey, ignoreCase: true));
                Assert.Contains(userId, changes[0].ChangesXml, StringComparison.Ordinal);
                Assert.Contains("enabled", changes[1].ChangesXml, StringComparison.OrdinalIgnoreCase);
                string hash = TestUsers.GetPasswordHash(Connections, userId);
                Assert.All(changes, entry =>
                {
                    Assert.DoesNotContain(Password, entry.ChangesXml, StringComparison.Ordinal);
                    Assert.DoesNotContain(hash, entry.ChangesXml, StringComparison.Ordinal);
                });
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A payload that claims the account was disabled already is recorded as the change it makes")]
        public void Audit_ForgedOriginal_RecordsTheStoredValue()
            => WithAccount((_, rowId) =>
            {
                var writer = new RecordingAuditWriter();
                var forged = Load(rowId);
                Master(forged)["enabled"] = false;
                Master(forged)["email"] = "new@example.com";
                forged.AcceptChanges();
                Master(forged)["note"] = "Changed";

                NewBo(default, (typeof(IAuditLogWriter), writer), (typeof(AuditLogOptions), new AuditLogOptions { Enabled = true }))
                    .Save(new SaveArgs { DataSet = forged });

                Assert.False(ValueUtilities.CBool(Read(rowId, "enabled")!));
                var entry = Assert.Single(writer.Entries.OfType<ChangeAuditEntry>());
                string before = entry.ChangesXml[entry.ChangesXml.IndexOf("<diffgr:before", StringComparison.Ordinal)..];
                Assert.Contains("<enabled>true</enabled>", before, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("new@example.com", before, StringComparison.Ordinal);
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A business object without the account rules can neither save nor delete an account")]
        public void PlainBusinessObject_WritesNoAccount()
            => WithAccount((_, rowId) =>
            {
                var dataSet = Load(rowId);
                Master(dataSet)["enabled"] = false;
                FormBusinessObject Plain() => new(TestBusinessObjectContext.Create(_fx), NewBo().AccessToken, SysProgIds.User);

                Assert.Throws<InvalidOperationException>(() => Plain().Save(new SaveArgs { DataSet = dataSet }));
                Assert.NotNull(Record.Exception(() => Plain().Delete(new DeleteArgs { RowId = rowId })));

                Assert.True(ValueUtilities.CBool(Read(rowId, "enabled")!));
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The account rules hold for a form that has another ProgId and another master table name")]
        public void OtherProgId_KeepsTheRules()
            => WithAccount((_, rowId) =>
            {
                const string progId = "CompanyUser";
                var schema = _fx.GetRequiredService<IDefineAccess>().GetFormSchema(SysProgIds.User).Clone();
                schema.MasterTable!.TableName = progId;
                schema.ProgId = progId;
                var form = new TransientForm(_fx, DatabaseType.SQLServer, schema);
                UserBusinessObject Bo(Guid caller = default) => new(form.CreateContext((typeof(IRepositoryFactory), new FormRepositoryFactory(Repositories, form.Repository))), NewBo(caller).AccessToken, progId);
                DataSet Disabled()
                {
                    var dataSet = Bo().GetData(new GetDataArgs { RowId = rowId }).DataSet!;
                    dataSet.AcceptChanges();
                    dataSet.Tables[progId]!.Rows[0]["enabled"] = false;
                    return dataSet;
                }
                Guid session = SignIn(rowId);

                Assert.Equal(PolhemMessages.UserDisablesSelf, SaveFailure(Bo(rowId), Disabled()));
                Assert.True(IsSignedIn(session));
                Bo().Save(new SaveArgs { DataSet = Disabled() });

                Assert.False(IsSignedIn(session));
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("ResetUserPassword lifts the lockout of the account's sign-ins, of its password changes and of its sign-ins through grants")]
        public void ResetUserPassword_LiftsEveryLockout()
            => WithAccount((userId, rowId) =>
            {
                var tracker = new RecordingTracker();

                NewBo(default, (typeof(ILoginAttemptTracker), tracker))
                    .ResetUserPassword(new ResetUserPasswordArgs { RowId = rowId, NewPassword = Password });

                Assert.Equal([userId, "password:" + rowId, "grant-sign-in:" + rowId], tracker.Resets);
            });

        /// <summary>The fixture's repositories, with one form repository for every form.</summary>
        private sealed class FormRepositoryFactory(IRepositoryFactory inner, IDataFormRepository form) : IRepositoryFactory
        {
            public T Create<T>(Guid accessToken = default) where T : class => inner.Create<T>(accessToken);
            public T CreateFormRepository<T>(Guid accessToken, string progId) where T : class, IDataFormRepository => (T)form;
            public T CreateFormRepository<T>(Guid accessToken, string progId, SessionCompanyScope companyScope) where T : class, IDataFormRepository => (T)form;
        }

        private sealed class RecordingTracker : ILoginAttemptTracker
        {
            public List<string> Resets { get; } = [];
            public bool IsLockedOut(string companyId, string userId) => false;
            public bool TryBeginAttempt(string companyId, string userId) => !IsLockedOut(companyId, userId);
            public void EndAttempt(string companyId, string userId) { }
            public void RecordFailure(string companyId, string userId) { }
            public void Reset(string companyId, string userId) => Resets.Add(userId);
        }

        private static string? ResetFailure(UserBusinessObject bo, Guid rowId, string password = Password)
            => Assert.Throws<UserMessageException>(
                () => bo.ResetUserPassword(new ResetUserPasswordArgs { RowId = rowId, NewPassword = password })).MessageKey;
    }
}
