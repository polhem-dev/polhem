using System.ComponentModel;
using Polhem.Business.AuditLog;
using Polhem.Business.Form;
using Polhem.Business.System;
using Polhem.Business.UnitTests.Security;
using Polhem.Core.Exceptions;
using Polhem.Core.Security;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Logging;
using Polhem.Definition.Security;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;
using Polhem.Tests.Shared;

namespace Polhem.Business.UnitTests
{
    /// <summary>
    /// Tests of the deployment operator methods of <see cref="SystemBusinessObject"/>: <c>OperatorLogin</c>, the
    /// local-only account commands, the session they issue and how it is kept apart from company accounts.
    /// </summary>
    /// <remarks>
    /// <c>st_operator</c> is in the common database, which the business object reaches through DI on SQL Server, so the
    /// gate is <c>SQLServer</c>. Each test adds its own operator and deletes it, with its sessions, in finally.
    /// </remarks>
    public class SystemBusinessObjectOperatorTests : IClassFixture<SharedDbFixture>
    {
        private const string Password = "operator pass phrase";
        private static readonly bool[] s_callOrigins = [false, true];
        private readonly SharedDbFixture _fx;

        public SystemBusinessObjectOperatorTests(SharedDbFixture fx) { _fx = fx; }

        private sealed class RecordingTracker : ILoginAttemptTracker
        {
            public bool LockedOut { get; set; }
            public List<(string Scope, string Id)> FailureKeys { get; } = [];
            public List<(string Scope, string Id)> ResetKeys { get; } = [];
            public bool IsLockedOut(string companyId, string userId) => LockedOut;
            public bool TryBeginAttempt(string companyId, string userId) => !IsLockedOut(companyId, userId);
            public void EndAttempt(string companyId, string userId) { }
            public void RecordFailure(string companyId, string userId) => FailureKeys.Add((companyId, userId));
            public void Reset(string companyId, string userId) => ResetKeys.Add((companyId, userId));
        }

        private SystemBusinessObject NewBo(bool isLocalCall = false, Guid accessToken = default, RecordingTracker? tracker = null)
        {
            var ctx = tracker is null
                ? TestBusinessObjectContext.Create(_fx)
                : TestBusinessObjectContext.CreateWithOverrides(_fx, (typeof(ILoginAttemptTracker), tracker));
            return new SystemBusinessObject(ctx, accessToken, SysProgIds.System, isLocalCall);
        }

        private IOperatorRepository Operators => _fx.GetRequiredService<IRepositoryFactory>().Create<IOperatorRepository>();

        private static string NewOperatorId() => "op" + Guid.NewGuid().ToString("N")[..16];

        /// <summary>Adds an operator through the local command, runs <paramref name="test"/> and removes the account.</summary>
        private void WithOperator(Action<string> test, Guid callerToken = default)
        {
            string operatorId = NewOperatorId();
            NewBo(isLocalCall: true, accessToken: callerToken).AddOperator(new AddOperatorArgs { OperatorId = operatorId, OperatorName = "Ops", Password = Password });
            Guid rowId = Operators.FindById(operatorId)!.RowId;
            try
            {
                test(operatorId);
            }
            finally
            {
                _fx.GetRequiredService<IRepositoryFactory>().Create<ISessionRepository>().DeleteOperatorSessions(rowId, string.Empty, _ => { });
                _fx.GetRequiredService<IOperatorInfoService>().Remove(rowId);
                var dbId = TestDbConventions.GetDatabaseId(DatabaseType.SQLServer, DbCategoryIds.Common);
                _fx.NewDbAccess(dbId).Execute(new Polhem.Db.DbCommandSpec(Polhem.Db.DbCommandKind.NonQuery,
                    "DELETE FROM st_operator WHERE sys_id = {0}", operatorId));
            }
        }

        private void AssertEnded(Guid accessToken)
        {
            Assert.False(_fx.GetRequiredService<IDeploymentAuthorizationService>().Can(accessToken, DeploymentAction.ManageApiKey));
            Assert.Throws<AuthenticationRequiredException>(
                () => _fx.GetRequiredService<IAccessTokenValidator>().Validate(accessToken));
            Assert.Null(_fx.GetRequiredService<ISessionInfoService>().Get(accessToken));
        }

        private void AssertLive(Guid accessToken)
        {
            Assert.True(_fx.GetRequiredService<IAccessTokenValidator>().Validate(accessToken));
            Assert.True(_fx.GetRequiredService<IDeploymentAuthorizationService>().Can(accessToken, DeploymentAction.ManageApiKey));
        }

        private void EndSession(Guid accessToken)
        {
            _fx.GetRequiredService<ISessionInfoService>().Remove(accessToken);
            _fx.GetRequiredService<IRepositoryFactory>().Create<ISessionRepository>().DeleteSession(accessToken);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("OperatorLogin with the right password issues an operator session with no company")]
        public void OperatorLogin_CorrectPassword_IssuesOperatorSession()
        {
            WithOperator(operatorId =>
            {
                var result = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password });
                try
                {
                    Assert.NotEqual(Guid.Empty, result.AccessToken);
                    Assert.Equal(operatorId, result.OperatorId);
                    Assert.Equal("Ops", result.OperatorName);
                    var session = _fx.GetRequiredService<ISessionInfoService>().Get(result.AccessToken);
                    Assert.True(session.IsOperator);
                    Assert.Null(session.CompanyId);
                    Assert.True(_fx.GetRequiredService<IDeploymentAuthorizationService>().Can(result.AccessToken, DeploymentAction.ManageApiKey));
                }
                finally
                {
                    EndSession(result.AccessToken);
                }
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An operator session is rebuilt from its seed with the operator flag and no company")]
        public void OperatorSession_RebuiltFromSeed_KeepsOperatorFlag()
        {
            WithOperator(operatorId =>
            {
                var result = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password });
                try
                {
                    var sessions = _fx.GetRequiredService<ISessionInfoService>();
                    sessions.Remove(result.AccessToken);

                    var rebuilt = sessions.Get(result.AccessToken);

                    Assert.NotNull(rebuilt);
                    Assert.True(rebuilt.IsOperator);
                    Assert.Null(rebuilt.CompanyId);
                    Assert.Equal(operatorId, rebuilt.UserId);
                }
                finally
                {
                    EndSession(result.AccessToken);
                }
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("OperatorLogin with a wrong password fails and counts under the operator placeholder")]
        public void OperatorLogin_WrongPassword_RecordsFailureUnderPlaceholder()
        {
            WithOperator(operatorId =>
            {
                var tracker = new RecordingTracker();

                var ex = Assert.Throws<UserMessageException>(() => NewBo(tracker: tracker)
                    .OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = "wrong " + Password }));

                Assert.Equal(PolhemMessages.LoginInvalidCredentials, ex.MessageKey);
                Assert.Equal((OperatorInfo.CompanyPlaceholder, operatorId), Assert.Single(tracker.FailureKeys));
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("OperatorLogin refuses a locked operator before checking the password")]
        public void OperatorLogin_LockedOut_Throws()
        {
            WithOperator(operatorId =>
            {
                var tracker = new RecordingTracker { LockedOut = true };

                var ex = Assert.Throws<UserMessageException>(() => NewBo(tracker: tracker)
                    .OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password }));

                Assert.Equal(PolhemMessages.LoginAccountLocked, ex.MessageKey);
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("OperatorLogin does not accept a company account's id and password")]
        public void OperatorLogin_CompanyAccount_Refused()
        {
            var connections = _fx.GetRequiredService<IDbConnectionManager>();
            string userId = TestUsers.Create(connections, "opx");
            try
            {
                TestUsers.SetPasswordHash(connections, userId, PasswordHasher.HashPassword(Password));

                var ex = Assert.Throws<UserMessageException>(
                    () => NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = userId, Password = Password }));

                Assert.Equal(PolhemMessages.LoginInvalidCredentials, ex.MessageKey);
            }
            finally
            {
                TestUsers.Delete(connections, userId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Login does not accept an operator account in any company")]
        public void Login_OperatorAccount_Refused()
        {
            WithOperator(operatorId =>
            {
                var ex = Assert.Throws<UserMessageException>(() => NewBo().Login(new LoginArgs
                {
                    CompanyId = SharedDatabaseState.SeedCompanyId,
                    UserId = operatorId,
                    Password = Password,
                }));

                Assert.Equal(PolhemMessages.LoginInvalidCredentials, ex.MessageKey);
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A form call with an operator session is refused because no company grants an operator anything")]
        public void FormCall_OperatorSession_RefusedWithoutCompany()
        {
            WithOperator(operatorId =>
            {
                var result = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password });
                try
                {
                    var form = _fx.GetRequiredService<IBusinessObjectFactory>().CreateFormBO(result.AccessToken, "prog01", isLocalCall: false);

                    Assert.Throws<ForbiddenException>(() => form.GetList(new GetListArgs()));
                }
                finally
                {
                    EndSession(result.AccessToken);
                }
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("DisableOperator ends the operator's sessions and later sign-ins fail")]
        public void DisableOperator_EndsSessionsAndRefusesSignIn()
        {
            WithOperator(operatorId =>
            {
                var result = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password });
                try
                {
                    NewBo(isLocalCall: true).DisableOperator(new DisableOperatorArgs { OperatorId = operatorId });

                    AssertEnded(result.AccessToken);
                    Assert.Throws<UserMessageException>(
                        () => NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password }));
                }
                finally
                {
                    EndSession(result.AccessToken);
                }
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Enabling a disabled operator again does not bring back a session a server still has cached")]
        public void ResetOperatorPassword_AfterDisable_DoesNotReviveCachedSession()
        {
            WithOperator(operatorId =>
            {
                var result = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password });
                try
                {
                    var sessions = _fx.GetRequiredService<ISessionInfoService>();
                    var cached = sessions.Get(result.AccessToken);
                    Assert.NotNull(cached);
                    NewBo(isLocalCall: true).DisableOperator(new DisableOperatorArgs { OperatorId = operatorId });
                    NewBo(isLocalCall: true).ResetOperatorPassword(new ResetOperatorPasswordArgs { OperatorId = operatorId, Password = Password });
                    Assert.Null(sessions.Get(result.AccessToken));
                    // A server that has not heard of the ended session yet still has it cached; the stamp refuses it there.
                    sessions.Set(cached);
                    AssertEnded(result.AccessToken);
                }
                finally
                {
                    EndSession(result.AccessToken);
                }
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("ResetOperatorPassword ends the operator's sessions, even when it sets the same password")]
        public void ResetOperatorPassword_EndsSessions()
        {
            WithOperator(operatorId =>
            {
                var result = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password });
                try
                {
                    NewBo(isLocalCall: true).ResetOperatorPassword(new ResetOperatorPasswordArgs { OperatorId = operatorId, Password = Password });

                    AssertEnded(result.AccessToken);
                }
                finally
                {
                    EndSession(result.AccessToken);
                }
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A session seed written with an outdated stamp is not rebuilt")]
        public void OperatorSession_SeedWithOutdatedStamp_NotRebuilt()
        {
            WithOperator(operatorId =>
            {
                // A sign-in that verified the old password but wrote its seed after a reset had deleted the others.
                var account = Operators.FindById(operatorId)!;
                var seed = new SessionUser
                {
                    AccessToken = Guid.NewGuid(),
                    UserId = operatorId,
                    UserName = "Ops",
                    EndTime = DateTime.UtcNow.AddHours(1),
                    OperatorRowId = account.RowId,
                    OperatorStamp = account.SessionStamp,
                };
                NewBo(isLocalCall: true).ResetOperatorPassword(new ResetOperatorPasswordArgs { OperatorId = operatorId, Password = Password });
                _fx.GetRequiredService<IRepositoryFactory>().Create<ISessionRepository>().InsertSession(seed);
                try
                {
                    Assert.Null(_fx.GetRequiredService<ISessionInfoService>().Get(seed.AccessToken));
                }
                finally
                {
                    EndSession(seed.AccessToken);
                }
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("OperatorLogin refuses an id the database matches but the lockout counts as another one")]
        public void OperatorLogin_TrailingSpaceInId_Refused()
        {
            WithOperator(operatorId =>
            {
                // SQL Server ignores the trailing space, so the row is found.
                Assert.NotNull(Operators.FindById(operatorId + " "));

                Assert.Throws<UserMessageException>(
                    () => NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId + " ", Password = Password }));
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("ResetOperatorPassword sets the new password and resets the operator's lockout")]
        public void ResetOperatorPassword_NewPasswordSignsIn()
        {
            WithOperator(operatorId =>
            {
                var tracker = new RecordingTracker();
                NewBo(isLocalCall: true, tracker: tracker)
                    .ResetOperatorPassword(new ResetOperatorPasswordArgs { OperatorId = operatorId, Password = "brand new " + Password });

                Assert.Contains((OperatorInfo.CompanyPlaceholder, operatorId), tracker.ResetKeys);
                var result = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = "brand new " + Password });
                EndSession(result.AccessToken);
                Assert.Throws<UserMessageException>(
                    () => NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password }));
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("ChangeOperatorPassword changes the signed-in operator's password after checking the current one")]
        public void ChangeOperatorPassword_OperatorSession_ChangesPassword()
        {
            WithOperator(operatorId =>
            {
                var result = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password });
                try
                {
                    var tracker = new RecordingTracker();
                    var bo = NewBo(accessToken: result.AccessToken, tracker: tracker);
                    var wrong = Assert.Throws<UserMessageException>(() => bo.ChangeOperatorPassword(
                        new ChangeOperatorPasswordArgs { CurrentPassword = "wrong", NewPassword = "another " + Password }));
                    Assert.Equal(PolhemMessages.PasswordIncorrect, wrong.MessageKey);
                    // Counted apart from the sign-ins, so a stolen token cannot lock the operator out.
                    var failure = Assert.Single(tracker.FailureKeys);
                    Assert.Equal(OperatorInfo.CompanyPlaceholder, failure.Scope);
                    Assert.NotEqual(operatorId, failure.Id);

                    bo.ChangeOperatorPassword(new ChangeOperatorPasswordArgs { CurrentPassword = Password, NewPassword = "another " + Password });

                    AssertLive(result.AccessToken);
                    var again = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = "another " + Password });
                    EndSession(again.AccessToken);
                }
                finally
                {
                    EndSession(result.AccessToken);
                }
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("ChangeOperatorPassword keeps the session it is called through and ends the operator's others, on every node")]
        public void ChangeOperatorPassword_KeepsOnlyThisSession()
        {
            WithOperator(operatorId =>
            {
                var args = new OperatorLoginArgs { OperatorId = operatorId, Password = Password };
                Guid current = NewBo().OperatorLogin(args).AccessToken;
                Guid other = NewBo().OperatorLogin(args).AccessToken;
                var sessions = _fx.GetRequiredService<ISessionInfoService>();
                // What another node still has cached: the session with the stamp it signed in with.
                string oldStamp = sessions.Get(current).OperatorStamp;
                var cachedElsewhere = CopyWithStamp(sessions.Get(current), oldStamp);
                try
                {
                    NewBo(accessToken: current).ChangeOperatorPassword(
                        new ChangeOperatorPasswordArgs { CurrentPassword = Password, NewPassword = "another " + Password });

                    AssertEnded(other);
                    AssertLive(current);
                    Assert.NotEqual(oldStamp, sessions.Get(current).OperatorStamp);

                    sessions.Remove(current);
                    AssertLive(current);

                    sessions.Set(cachedElsewhere);
                    AssertLive(current);

                    // The old stamp vouches for nothing any more, whichever token carries it.
                    var forged = CopyWithStamp(cachedElsewhere, oldStamp, Guid.NewGuid());
                    sessions.Set(forged);
                    AssertEnded(forged.AccessToken);
                }
                finally
                {
                    EndSession(current);
                    EndSession(other);
                }
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("ChangeOperatorPassword through a session that signed out meanwhile changes nothing")]
        public void ChangeOperatorPassword_SessionSignedOut_ChangesNothing()
        {
            WithOperator(operatorId =>
            {
                Guid token = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password }).AccessToken;
                _fx.GetRequiredService<IRepositoryFactory>().Create<ISessionRepository>().DeleteSession(token);
                try
                {
                    Assert.Throws<UserMessageException>(() => NewBo(accessToken: token).ChangeOperatorPassword(
                        new ChangeOperatorPasswordArgs { CurrentPassword = Password, NewPassword = "another " + Password }));

                    var again = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password });
                    EndSession(again.AccessToken);
                }
                finally
                {
                    EndSession(token);
                }
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A local call with a disabled operator's token manages no API key")]
        public void ListApiKeys_LocalCallOfDisabledOperator_Refused()
        {
            WithOperator(operatorId =>
            {
                Guid token = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password }).AccessToken;
                try
                {
                    Assert.NotNull(NewBo(isLocalCall: true, accessToken: token).ListApiKeys(new ListApiKeysArgs()));

                    NewBo(isLocalCall: true).DisableOperator(new DisableOperatorArgs { OperatorId = operatorId });

                    var bo = NewBo(isLocalCall: true, accessToken: token);
                    Assert.Throws<AuthenticationRequiredException>(() => bo.ListApiKeys(new ListApiKeysArgs()));
                    Assert.Throws<AuthenticationRequiredException>(() => bo.CreateApiKey(new CreateApiKeyArgs { SysId = "never", SysName = "x" }));
                }
                finally
                {
                    EndSession(token);
                }
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An operator session reads the cross-company logs but neither the change log nor the access log")]
        public void AuditLog_OperatorSession_ReadsNoBusinessData()
        {
            WithOperator(operatorId =>
            {
                Guid token = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password }).AccessToken;
                try
                {
                    foreach (bool isLocalCall in s_callOrigins)
                    {
                        var bo = new AuditLogBusinessObject(TestBusinessObjectContext.Create(_fx), token, SysProgIds.AuditLog, isLocalCall);

                        Assert.Contains(bo.GetAuditCompanies(new GetAuditCompaniesArgs()).Companies,
                            c => c.CompanyId == SharedDatabaseState.SeedCompanyId);
                        Assert.Throws<UserMessageException>(() => bo.GetChangeLog(new GetChangeLogArgs()));
                        Assert.Throws<UserMessageException>(() => bo.GetChangeDetail(new GetChangeDetailArgs { SysRowId = Guid.NewGuid() }));
                        Assert.Throws<UserMessageException>(() => bo.GetAccessLog(new GetAccessLogArgs()));
                    }
                }
                finally
                {
                    EndSession(token);
                }
            });
        }

        [Fact]
        [DisplayName("A company session reads no cross-company log and no company list")]
        public void CrossCompanyLog_CompanySession_Refused()
        {
            var token = TestSessionFactory.CreateAccessToken(_fx);
            foreach (bool isLocalCall in s_callOrigins)
            {
                var bo = new AuditLogBusinessObject(TestBusinessObjectContext.Create(_fx), token, SysProgIds.AuditLog, isLocalCall);

                Assert.Throws<UserMessageException>(() => bo.GetCrossCompanyLoginLog(new GetCrossCompanyLoginLogArgs()));
                Assert.Throws<UserMessageException>(() => bo.GetCrossCompanyApiAnomalyLog(new GetCrossCompanyApiAnomalyLogArgs()));
                Assert.Throws<UserMessageException>(() => bo.GetAuditCompanies(new GetAuditCompaniesArgs()));
            }
        }

        private static SessionInfo CopyWithStamp(SessionInfo session, string stamp, Guid? accessToken = null) => new()
        {
            AccessToken = accessToken ?? session.AccessToken,
            UserId = session.UserId,
            UserName = session.UserName,
            ExpiredAt = session.ExpiredAt,
            OperatorRowId = session.OperatorRowId,
            OperatorStamp = stamp,
            ApiEncryptionKey = session.ApiEncryptionKey,
        };

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("ChangeOperatorPassword refuses even the right password once too many wrong ones were given")]
        public void ChangeOperatorPassword_LockedOut_Throws()
        {
            WithOperator(operatorId =>
            {
                var result = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password });
                try
                {
                    var bo = NewBo(accessToken: result.AccessToken, tracker: new RecordingTracker { LockedOut = true });

                    var ex = Assert.Throws<UserMessageException>(() => bo.ChangeOperatorPassword(
                        new ChangeOperatorPasswordArgs { CurrentPassword = Password, NewPassword = "another " + Password }));

                    Assert.Equal(PolhemMessages.LoginAccountLocked, ex.MessageKey);
                }
                finally
                {
                    EndSession(result.AccessToken);
                }
            });
        }

        [Fact]
        [DisplayName("ChangeOperatorPassword refuses a session that is not an operator's")]
        public void ChangeOperatorPassword_CompanySession_Refused()
        {
            var token = TestSessionFactory.CreateAccessToken(_fx);

            var ex = Assert.Throws<UserMessageException>(() => NewBo(accessToken: token).ChangeOperatorPassword(
                new ChangeOperatorPasswordArgs { CurrentPassword = Password, NewPassword = "another " + Password }));

            Assert.Equal(PolhemMessages.OperatorSessionRequired, ex.MessageKey);
        }

        [Fact]
        [DisplayName("The operator account commands refuse a call that is not local")]
        public void OperatorCommands_RemoteCall_Refused()
        {
            Assert.All(AccountCommands(NewBo(isLocalCall: false), "x"), command => Assert.Throws<NotSupportedException>(command));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The operator account commands refuse a remote call even with an operator's token")]
        public void OperatorCommands_RemoteCallOfOperator_Refused()
        {
            WithSignedInOperator((operatorId, token) =>
            {
                Assert.All(AccountCommands(NewBo(accessToken: token), operatorId), command => Assert.Throws<NotSupportedException>(command));

                AssertLive(token);
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The operator account commands refuse a local call with a company session and change nothing")]
        public void OperatorCommands_LocalCallOfCompanySession_Refused()
        {
            WithSignedInOperator((operatorId, operatorToken) =>
            {
                string newId = NewOperatorId();
                var bo = NewBo(isLocalCall: true, accessToken: TestSessionFactory.CreateAccessToken(_fx));

                Assert.All(AccountCommands(bo, operatorId, newId), command => Assert.Equal(PolhemMessages.OperatorSessionRequired,
                    Assert.Throws<UserMessageException>(command).MessageKey));

                Assert.Null(Operators.FindById(newId));
                AssertLive(operatorToken);
            });
        }

        [Fact]
        [DisplayName("The operator account commands refuse a company session even when a replaced authorization grants it")]
        public void OperatorCommands_CompanySessionGrantedByCustomAuthorization_Refused()
        {
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx,
                (typeof(IDeploymentAuthorizationService), new FixedDeploymentAuthorization(true)));
            var bo = new SystemBusinessObject(ctx, TestSessionFactory.CreateAccessToken(_fx), SysProgIds.System, isLocalCall: true);

            Assert.All(AccountCommands(bo, NewOperatorId()), command => Assert.Equal(PolhemMessages.OperatorSessionRequired,
                Assert.Throws<UserMessageException>(command).MessageKey));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The operator account commands ask the deployment authorization about ManageOperator for an operator session")]
        public void OperatorCommands_OperatorDeniedByAuthorization_Refused()
        {
            WithSignedInOperator((operatorId, token) =>
            {
                var authorization = new FixedDeploymentAuthorization(false);
                var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx, (typeof(IDeploymentAuthorizationService), authorization));
                var bo = new SystemBusinessObject(ctx, token, SysProgIds.System, isLocalCall: true);

                Assert.All(AccountCommands(bo, operatorId), command => Assert.Throws<UserMessageException>(command));

                Assert.Equal(Enumerable.Repeat(DeploymentAction.ManageOperator, 3), authorization.Asked);
                AssertLive(token);
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An operator session adds, disables and resets another operator through local calls")]
        public void OperatorCommands_LocalCallOfOperator_ManageAnotherOperator()
        {
            WithSignedInOperator((_, token) =>
            {
                WithOperator(otherId =>
                {
                    NewBo(isLocalCall: true, accessToken: token).DisableOperator(new DisableOperatorArgs { OperatorId = otherId });
                    Assert.False(Operators.FindById(otherId)!.Enabled);

                    NewBo(isLocalCall: true, accessToken: token)
                        .ResetOperatorPassword(new ResetOperatorPasswordArgs { OperatorId = otherId, Password = "brand new " + Password });
                    Assert.True(Operators.FindById(otherId)!.Enabled);
                    var again = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = otherId, Password = "brand new " + Password });
                    EndSession(again.AccessToken);
                }, token);

                AssertLive(token);
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An operator who disables their own account loses the session the call was made through")]
        public void DisableOperator_OwnAccount_EndsCallingSession()
        {
            WithSignedInOperator((operatorId, token) =>
            {
                NewBo(isLocalCall: true, accessToken: token).DisableOperator(new DisableOperatorArgs { OperatorId = operatorId });

                Assert.False(Operators.FindById(operatorId)!.Enabled);
                AssertCommandsNeedSignIn(token, operatorId);
                AssertEnded(token);
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An operator who resets their own password loses the session the call was made through and signs in with the new one")]
        public void ResetOperatorPassword_OwnAccount_EndsCallingSession()
        {
            WithSignedInOperator((operatorId, token) =>
            {
                NewBo(isLocalCall: true, accessToken: token)
                    .ResetOperatorPassword(new ResetOperatorPasswordArgs { OperatorId = operatorId, Password = "brand new " + Password });

                AssertCommandsNeedSignIn(token, operatorId);
                AssertEnded(token);
                var again = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = "brand new " + Password });
                EndSession(again.AccessToken);
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The operator account commands refuse a local call whose operator was disabled or whose session ended")]
        public void OperatorCommands_LocalCallOfEndedSession_ThrowsAuthenticationRequired()
        {
            WithSignedInOperator((operatorId, token) =>
            {
                NewBo(isLocalCall: true).DisableOperator(new DisableOperatorArgs { OperatorId = operatorId });

                AssertCommandsNeedSignIn(token, operatorId);
                Assert.False(Operators.FindById(operatorId)!.Enabled);
                AssertCommandsNeedSignIn(Guid.NewGuid(), operatorId);
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The operator account commands refuse a disabled operator even when a replaced authorization grants it")]
        public void OperatorCommands_DisabledOperatorGrantedByCustomAuthorization_ThrowsAuthenticationRequired()
        {
            WithSignedInOperator((operatorId, token) =>
            {
                NewBo(isLocalCall: true).DisableOperator(new DisableOperatorArgs { OperatorId = operatorId });
                var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx,
                    (typeof(IDeploymentAuthorizationService), new FixedDeploymentAuthorization(true)));
                var bo = new SystemBusinessObject(ctx, token, SysProgIds.System, isLocalCall: true);

                Assert.All(AccountCommands(bo, operatorId), command => Assert.Throws<AuthenticationRequiredException>(command));

                Assert.False(Operators.FindById(operatorId)!.Enabled);
            });
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An operator who disables or resets their own account is named in the audit entry, though the session ends")]
        public void OperatorCommands_OwnAccount_AuditNamesOperator()
        {
            Action<SystemBusinessObject, string>[] commands =
            [
                (bo, id) => bo.DisableOperator(new DisableOperatorArgs { OperatorId = id }),
                (bo, id) => bo.ResetOperatorPassword(new ResetOperatorPasswordArgs { OperatorId = id, Password = Password }),
            ];
            Assert.All(commands, command => WithSignedInOperator((operatorId, token) =>
            {
                var writer = new CapturingAuditLogWriter();
                var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx,
                    (typeof(AuditLogOptions), new AuditLogOptions { Enabled = true, ChangeEnabled = true }),
                    (typeof(IAuditLogWriter), writer));

                command(new SystemBusinessObject(ctx, token, SysProgIds.System, isLocalCall: true), operatorId);

                var entry = Assert.Single(writer.Entries);
                Assert.Equal(operatorId, entry.UserId);
                Assert.Equal(OperatorInfo.CompanyPlaceholder, entry.CompanyId);
            }));
        }

        private sealed class CapturingAuditLogWriter : IAuditLogWriter
        {
            public List<AuditEntry> Entries { get; } = [];

            public void Write(AuditEntry entry) => Entries.Add(entry);
        }

        private void AssertCommandsNeedSignIn(Guid token, string operatorId)
        {
            // The disabled account is still in the session cache for the first command, so each gets a turn at being first.
            var cached = _fx.GetRequiredService<ISessionInfoService>().Get(token);
            for (int i = 0; i < 3; i++)
            {
                if (cached is not null) { _fx.GetRequiredService<ISessionInfoService>().Set(cached); }
                Assert.Throws<AuthenticationRequiredException>(AccountCommands(NewBo(isLocalCall: true, accessToken: token), operatorId)[i]);
            }
        }

        private static Action[] AccountCommands(SystemBusinessObject bo, string operatorId, string? newOperatorId = null) =>
        [
            () => bo.AddOperator(new AddOperatorArgs { OperatorId = newOperatorId ?? operatorId, Password = Password }),
            () => bo.DisableOperator(new DisableOperatorArgs { OperatorId = operatorId }),
            () => bo.ResetOperatorPassword(new ResetOperatorPasswordArgs { OperatorId = operatorId, Password = Password }),
        ];

        /// <summary>Runs <paramref name="test"/> with an operator of its own and the access token of that operator's session.</summary>
        private void WithSignedInOperator(Action<string, Guid> test)
        {
            WithOperator(operatorId =>
            {
                Guid token = NewBo().OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password }).AccessToken;
                try
                {
                    test(operatorId, token);
                }
                finally
                {
                    EndSession(token);
                }
            });
        }

        [Fact]
        [DisplayName("AddOperator refuses a password shorter than the minimum")]
        public void AddOperator_ShortPassword_Refused()
        {
            Assert.Throws<ArgumentException>(() => NewBo(isLocalCall: true)
                .AddOperator(new AddOperatorArgs { OperatorId = NewOperatorId(), Password = "short" }));
        }
    }
}
