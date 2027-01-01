using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;
using Polhem.Business.System;
using Polhem.Core.Exceptions;
using Polhem.Core.Security;
using Polhem.Db;
using Polhem.Db.Manager;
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

namespace Polhem.Business.UnitTests
{
    /// <summary>
    /// <see cref="SystemBusinessObject.ChangePassword"/>, and that a session never outlives the password it was signed in
    /// with, whichever of a sign-in and a password change comes first.
    /// </summary>
    /// <remarks>The gate is <c>SQLServer</c>, which the fixture's common database is on. Each test owns its account.</remarks>
    public class SystemBusinessObjectPasswordTests : IClassFixture<SharedDbFixture>
    {
        private const string Password = "correct horse battery staple";
        private const string NewPassword = "another " + Password;
        private const string CompanyId = SharedDatabaseState.SeedCompanyId;
        private readonly SharedDbFixture _fx;

        public SystemBusinessObjectPasswordTests(SharedDbFixture fx) { _fx = fx; }

        private sealed class RecordingTracker : ILoginAttemptTracker
        {
            public bool LockedOut { get; set; }
            public List<(string Scope, string Id)> Failures { get; } = [];
            public bool IsLockedOut(string companyId, string userId) => LockedOut;
            public bool TryBeginAttempt(string companyId, string userId) => !IsLockedOut(companyId, userId);
            public void EndAttempt(string companyId, string userId) { }
            public void RecordFailure(string companyId, string userId) => Failures.Add((companyId, userId));
            public void Reset(string companyId, string userId) { }
        }

        private sealed class RecordingAuditWriter : IAuditLogWriter
        {
            public List<AuditEntry> Entries { get; } = [];
            public void Write(AuditEntry entry) => Entries.Add(entry);
        }

        /// <summary>The real account repository, which runs an action once after it verified a password or found an account.</summary>
        private sealed class InterruptedUsers(ICompanyUserRepository inner) : ICompanyUserRepository
        {
            public Action? AfterVerify { get; set; }
            public Action? BeforeChange { get; set; }
            public bool VerifyPassword(string databaseId, Guid userRowId, string password, out string sessionStamp)
            {
                bool valid = inner.VerifyPassword(databaseId, userRowId, password, out sessionStamp);
                AfterVerify?.Invoke();
                AfterVerify = null;
                return valid;
            }
            public CompanyUserRow? FindAccount(string databaseId, string companyId, string userId) => inner.FindAccount(databaseId, companyId, userId);
            public CompanyUserRow? FindAccount(string databaseId, string companyId, Guid userRowId) => inner.FindAccount(databaseId, companyId, userRowId);
            public string GetUserId(string databaseId, Guid userRowId) => inner.GetUserId(databaseId, userRowId);
            public IReadOnlyList<CompanyUserRow> ListAccessible(string databaseId, string companyId) => inner.ListAccessible(databaseId, companyId);
            public IReadOnlyList<CompanyUserRow> ListOwned(string databaseId, string companyId) => inner.ListOwned(databaseId, companyId);
            public bool ResetPassword(string databaseId, string ownerCompanyId, Guid userRowId, string passwordHash) => inner.ResetPassword(databaseId, ownerCompanyId, userRowId, passwordHash);
            public bool ChangePassword(string databaseId, string ownerCompanyId, Guid userRowId, string verifiedStamp, string passwordHash)
            {
                BeforeChange?.Invoke();
                BeforeChange = null;
                return inner.ChangePassword(databaseId, ownerCompanyId, userRowId, verifiedStamp, passwordHash);
            }
            public UserLocale GetLocale(string databaseId, Guid userRowId) => inner.GetLocale(databaseId, userRowId);
        }

        /// <summary>The fixture's repositories, except the given ones.</summary>
        private sealed class OverridingFactory(IRepositoryFactory inner, params object[] repositories) : IRepositoryFactory
        {
            public T Create<T>(Guid accessToken = default) where T : class => repositories.OfType<T>().FirstOrDefault() ?? inner.Create<T>(accessToken);
            public T CreateFormRepository<T>(Guid accessToken, string progId) where T : class, IDataFormRepository => inner.CreateFormRepository<T>(accessToken, progId);
            public T CreateFormRepository<T>(Guid accessToken, string progId, SessionCompanyScope companyScope) where T : class, IDataFormRepository
                => inner.CreateFormRepository<T>(accessToken, progId, companyScope);
        }

        private IDbConnectionManager Connections => _fx.GetRequiredService<IDbConnectionManager>();
        private IRepositoryFactory Repositories => _fx.GetRequiredService<IRepositoryFactory>();
        private ISessionRepository SessionRepository => Repositories.Create<ISessionRepository>();
        private ISessionInfoService Sessions => _fx.GetRequiredService<ISessionInfoService>();

        private SystemBusinessObject NewBo(Guid accessToken = default, params (Type, object?)[] overrides)
            => new(TestBusinessObjectContext.CreateWithOverrides(_fx, overrides), accessToken, SysProgIds.System);

        private Guid Login(string userId, string password = Password, params (Type, object?)[] overrides)
            => NewBo(default, overrides).Login(new LoginArgs { CompanyId = CompanyId, UserId = userId, Password = password }).AccessToken;

        private bool IsLive(Guid accessToken) => Sessions.Get(accessToken) is not null && SessionRepository.GetSession(accessToken) is not null;

        private void SetPassword(string userId, string password)
            => TestUsers.SetPasswordHash(Connections, userId, PasswordHasher.HashPassword(password));

        private void SetEnabled(Guid rowId, bool enabled)
            => _fx.NewDbAccess(TestUsers.DefaultDatabaseId).Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                "UPDATE st_user SET enabled = {0} WHERE sys_rowid = {1}", enabled, rowId));

        private int CountSessions(Guid rowId)
            => Convert.ToInt32(_fx.NewDbAccess(TestDbConventions.GetDatabaseId(DatabaseType.SQLServer, DbCategoryIds.Common))
                .Execute(new DbCommandSpec(DbCommandKind.Scalar, "SELECT COUNT(*) FROM st_session WHERE user_rowid = {0}", rowId)).Scalar,
                global::System.Globalization.CultureInfo.InvariantCulture);

        private void WithAccount(Action<string, Guid> test)
        {
            string userId = TestUsers.Create(Connections, "pw");
            Guid rowId = TestUsers.GetRowId(Connections, userId);
            try
            {
                SetPassword(userId, Password);
                test(userId, rowId);
            }
            finally
            {
                SessionRepository.DeleteUserSessions(rowId, Sessions.RemoveByStorageKey);
                TestUsers.Delete(Connections, userId);
            }
        }

        private static ChangePasswordArgs Change(string current = Password, string next = NewPassword)
            => new() { CurrentPassword = current, NewPassword = next };

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("ChangePassword keeps the session it is called through, also after a rebuild, ends the account's others, and changes the password")]
        public void ChangePassword_KeepsOnlyThisSession()
            => WithAccount((userId, _) =>
            {
                Guid current = Login(userId), other = Login(userId);

                NewBo(current).ChangePassword(Change());

                Assert.True(IsLive(current));
                Assert.False(IsLive(other));
                Sessions.Remove(current);
                Assert.True(IsLive(current));
                Assert.Throws<UserMessageException>(() => Login(userId));
                Assert.True(IsLive(Login(userId, NewPassword)));
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A wrong current password changes nothing and counts apart from the sign-ins, a locked-out caller is refused, and the entries hold no password")]
        public void ChangePassword_WrongCurrentPassword_CountsTowardsItsOwnLockout()
            => WithAccount((userId, _) =>
            {
                Guid token = Login(userId);
                var tracker = new RecordingTracker();
                var writer = new RecordingAuditWriter();
                (Type, object?)[] overrides =
                [
                    (typeof(ILoginAttemptTracker), tracker),
                    (typeof(IAuditLogWriter), writer),
                    (typeof(AuditLogOptions), new AuditLogOptions { Enabled = true, LoginEnabled = true }),
                ];

                var wrong = Assert.Throws<UserMessageException>(() => NewBo(token, overrides).ChangePassword(Change("wrong " + Password)));
                Assert.Equal(PolhemMessages.PasswordIncorrect, wrong.MessageKey);
                var failure = Assert.Single(tracker.Failures);
                Assert.Equal(CompanyId, failure.Scope);
                Assert.True(failure.Id.Length > UserInfo.UserIdMaxLength);

                tracker.LockedOut = true;
                var locked = Assert.Throws<UserMessageException>(() => NewBo(token, overrides).ChangePassword(Change()));
                Assert.Equal(PolhemMessages.LoginAccountLocked, locked.MessageKey);
                Assert.True(PasswordHasher.VerifyPassword(Password, TestUsers.GetPasswordHash(Connections, userId)));

                tracker.LockedOut = false;
                NewBo(token, overrides).ChangePassword(Change());
                Assert.Equal([LoginEvent.LoginFailed, LoginEvent.LockedOut], writer.Entries.OfType<LoginAuditEntry>().Select(entry => entry.Event));
                var change = Assert.Single(writer.Entries.OfType<ChangeAuditEntry>());
                Assert.Contains(userId, change.ChangesXml, StringComparison.Ordinal);
                Assert.DoesNotContain(Password, change.ChangesXml, StringComparison.Ordinal);
                Assert.DoesNotContain(TestUsers.GetPasswordHash(Connections, userId), change.ChangesXml, StringComparison.Ordinal);
            });

        [DbTheory(DatabaseType.SQLServer)]
        [InlineData("short")]
        [InlineData("")]
        [DisplayName("ChangePassword refuses a new password that is too short")]
        public void ChangePassword_ShortPassword_IsRefused(string next)
            => WithAccount((userId, _) =>
            {
                var ex = Assert.Throws<UserMessageException>(() => NewBo(Login(userId)).ChangePassword(Change(next: next)));
                Assert.Equal(PolhemMessages.PasswordLength, ex.MessageKey);
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("ChangePassword through a session that was ended elsewhere, or for an account disabled meanwhile, changes nothing")]
        public void ChangePassword_SessionOrAccountEnded_ChangesNothing()
            => WithAccount((userId, rowId) =>
            {
                Guid ended = Login(userId);
                SessionRepository.DeleteSession(ended);
                Assert.Throws<UserMessageException>(() => NewBo(ended).ChangePassword(Change()));

                Guid disabled = Login(userId);
                SetEnabled(rowId, false);
                Assert.Throws<UserMessageException>(() => NewBo(disabled).ChangePassword(Change()));

                Assert.True(PasswordHasher.VerifyPassword(Password, TestUsers.GetPasswordHash(Connections, userId)));
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A reset between verifying the current password and storing the new one wins")]
        public void ChangePassword_ResetMeanwhile_KeepsTheReset()
            => WithAccount((userId, _) =>
            {
                Guid token = Login(userId);
                var users = new InterruptedUsers(Repositories.Create<ICompanyUserRepository>())
                {
                    AfterVerify = () => SetPassword(userId, "set by the administrator"),
                };

                Assert.Throws<UserMessageException>(() => NewBo(token,
                    (typeof(IRepositoryFactory), new OverridingFactory(Repositories, users))).ChangePassword(Change()));

                Assert.True(PasswordHasher.VerifyPassword("set by the administrator", TestUsers.GetPasswordHash(Connections, userId)));
                Sessions.Remove(token);
                Assert.Null(Sessions.Get(token));
            });

        /// <summary>The real session repository, which runs an action once before it writes a changed seed.</summary>
        private sealed class InterruptedSessions(ISessionRepository inner) : ISessionRepository
        {
            public Action? BeforeUpdate { get; set; }
            public Action? BeforeEndOutdated { get; set; }
            public bool TryUpdateSession(SessionUser sessionUser, string expectedStamp, string expectedReplacedStamp)
            {
                var action = BeforeUpdate;
                BeforeUpdate = null;
                action?.Invoke();
                return inner.TryUpdateSession(sessionUser, expectedStamp, expectedReplacedStamp);
            }
            public SessionUser? GetSession(Guid accessToken) => inner.GetSession(accessToken);
            public void InsertSession(SessionUser sessionUser) => inner.InsertSession(sessionUser);
            public void UpdateSession(SessionUser sessionUser) => inner.UpdateSession(sessionUser);
            public void DeleteSession(Guid accessToken) => inner.DeleteSession(accessToken);
            public int DeleteExpiredSessions() => inner.DeleteExpiredSessions();
            public int DeleteUserSessions(Guid userRowId, Action<Guid> ended) => inner.DeleteUserSessions(userRowId, ended);
            public int DeleteUserSessions(Guid userRowId, string companyId, Action<Guid> ended) => inner.DeleteUserSessions(userRowId, companyId, ended);
            public int DeleteOutdatedUserSessions(Guid userRowId, string companyId, Func<string> currentStamp, Action<Guid> ended)
            {
                BeforeEndOutdated?.Invoke();
                BeforeEndOutdated = null;
                return inner.DeleteOutdatedUserSessions(userRowId, companyId, currentStamp, ended);
            }
            public int DeleteCompanySessions(string companyId, Action<Guid> ended) => inner.DeleteCompanySessions(companyId, ended);
            public int DeleteGrantedSessions(string companyId, string ownerCompanyId, Action<Guid> ended) => inner.DeleteGrantedSessions(companyId, ownerCompanyId, ended);
            public int DeleteOperatorSessions(Guid operatorRowId, string endedStamp, Action<Guid> ended) => inner.DeleteOperatorSessions(operatorRowId, endedStamp, ended);
            public int DeleteOtherOperatorSessions(Guid operatorRowId, Guid keptToken, Action<Guid> ended) => inner.DeleteOtherOperatorSessions(operatorRowId, keptToken, ended);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Of two password changes at once through one session, the one that finishes first holds and the session goes on")]
        public void ChangePassword_AnotherFinishesFirst_KeepsTheSession()
            => WithAccount((userId, _) =>
            {
                Guid token = Login(userId);
                var sessions = new InterruptedSessions(SessionRepository)
                {
                    BeforeUpdate = () => NewBo(token).ChangePassword(Change()),
                };

                Assert.Throws<UserMessageException>(() => NewBo(token,
                    (typeof(IRepositoryFactory), new OverridingFactory(Repositories, sessions))).ChangePassword(Change(next: "a third pass phrase")));

                Assert.True(PasswordHasher.VerifyPassword(NewPassword, TestUsers.GetPasswordHash(Connections, userId)));
                Sessions.Remove(token);
                Assert.True(IsLive(token));
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Ending the other sessions late keeps a sign-in with a password that was set meanwhile")]
        public void ChangePassword_ResetBeforeTheOthersEnd_KeepsTheNewSignIn()
            => WithAccount((userId, _) =>
            {
                Guid token = Login(userId), later = Guid.Empty;
                const string reset = "set by the administrator";
                var sessions = new InterruptedSessions(SessionRepository)
                {
                    BeforeEndOutdated = () =>
                    {
                        SetPassword(userId, reset);
                        later = Login(userId, reset);
                    },
                };

                NewBo(token, (typeof(IRepositoryFactory), new OverridingFactory(Repositories, sessions))).ChangePassword(Change());

                Assert.True(IsLive(later));
                Assert.False(IsLive(token));
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A second password change that wrote its stamp before the first one finished does not end the session")]
        public void ChangePassword_AnotherStampedMeanwhile_KeepsTheSession()
            => WithAccount((userId, _) =>
            {
                Guid token = Login(userId);
                string replaced = SessionRepository.GetSession(token)!.AccountStamp;
                var users = new InterruptedUsers(Repositories.Create<ICompanyUserRepository>())
                {
                    BeforeChange = () =>
                    {
                        var seed = SessionRepository.GetSession(token)!;
                        Assert.Equal(replaced, seed.ReplacedAccountStamp);
                        string written = seed.AccountStamp;
                        seed.AccountStamp = "the stamp of the other change";
                        Assert.True(SessionRepository.TryUpdateSession(seed, written, replaced));
                    },
                };

                NewBo(token, (typeof(IRepositoryFactory), new OverridingFactory(Repositories, users))).ChangePassword(Change());

                Sessions.Remove(token);
                Assert.True(IsLive(token));
            });

        [DbTheory(DatabaseType.SQLServer)]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("A sign-in whose account is disabled or given another password after the password was verified leaves no session")]
        public void Login_AccountChangedMeanwhile_LeavesNoSession(bool disable)
            => WithAccount((userId, rowId) =>
            {
                var users = new InterruptedUsers(Repositories.Create<ICompanyUserRepository>())
                {
                    AfterVerify = () =>
                    {
                        if (disable) { SetEnabled(rowId, false); }
                        else { SetPassword(userId, NewPassword); }
                    },
                };

                Assert.Throws<UserMessageException>(() => Login(userId, Password,
                    (typeof(IRepositoryFactory), new OverridingFactory(Repositories, users))));

                Assert.Equal(0, CountSessions(rowId));
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A session of an account whose password was changed since is not rebuilt")]
        public void Rebuild_PasswordChangedSince_IsRefused()
            => WithAccount((userId, _) =>
            {
                Guid token = Login(userId);
                Sessions.Remove(token);
                Assert.NotNull(Sessions.Get(token));

                SetPassword(userId, NewPassword);
                Sessions.Remove(token);

                Assert.Null(Sessions.Get(token));
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A sign-in that replaces a weaker hash keeps its own session, also after a rebuild")]
        public void Login_RehashedPassword_KeepsItsSession()
            => WithAccount((userId, _) =>
            {
                byte[] salt = RandomNumberGenerator.GetBytes(16);
                byte[] hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(Password), salt, 1000, HashAlgorithmName.SHA256, 32);
                string weak = $"v2.1000.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
                TestUsers.SetPasswordHash(Connections, userId, weak);

                Guid token = Login(userId);

                Assert.NotEqual(weak, TestUsers.GetPasswordHash(Connections, userId));
                Sessions.Remove(token);
                Assert.NotNull(Sessions.Get(token));
            });

        [Fact]
        [DisplayName("ChangePassword refuses a session that belongs to an operator or to no company")]
        public void ChangePassword_NoCompany_IsRefused()
        {
            foreach (string stamp in new[] { "operator", string.Empty })
            {
                var session = new SessionInfo
                {
                    AccessToken = Guid.NewGuid(), UserId = "x", UserName = "x", ExpiredAt = DateTime.UtcNow.AddHours(1), OperatorStamp = stamp,
                };
                Sessions.Set(session);
                Assert.NotNull(Record.Exception(() => NewBo(session.AccessToken).ChangePassword(Change())));
            }
        }
    }
}
