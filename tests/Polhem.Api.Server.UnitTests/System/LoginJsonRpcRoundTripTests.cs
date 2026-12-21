using System.ComponentModel;
using Polhem.Api.Core.Messages.System;
using Polhem.Business;
using Polhem.Core.Security;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Storage;
using Polhem.Tests.Shared;
using Polhem.Api.Server.UnitTests.Dispatch;

namespace Polhem.Api.Server.UnitTests.System
{
    /// <summary>
    /// End-to-end round-trip through the JSON-RPC dispatcher: dispatches <c>System.Login</c> with a company to
    /// <see cref="Polhem.Business.System.SystemBusinessObject.Login"/> and verifies that the request's
    /// <c>CompanyId</c> reaches the BO, the response carries the company the session is bound to, and the session read
    /// back from <see cref="ISessionInfoService"/> is bound to it.
    /// </summary>
    public class LoginJsonRpcRoundTripTests : IClassFixture<SharedDbFixture>
    {
        private const string Password = "correct horse battery staple";
        private readonly SharedDbFixture _fx;

        public LoginJsonRpcRoundTripTests(SharedDbFixture fx) { _fx = fx; }

        private TestDispatcher CreateDispatcher()
        {
            var boFactory = new BusinessObjectFactory(
                _fx.Provider,
                _fx.GetRequiredService<IDefineAccess>(),
                _fx.GetRequiredService<ISessionInfoService>(),
                _fx.GetRequiredService<ILanguageService>(),
                _fx.GetRequiredService<IBoTypeResolver>());
            return new TestDispatcher(_fx.Provider, boFactory) { IsLocalCall = true };
        }

        private static TestRpcRequest LoginRequest(string companyId, string userId, string password) => new()
        {
            Method = $"{SysProgIds.System}.{SystemActions.Login}",
            Params = new TestPayload
            {
                Value = new LoginRequest { CompanyId = companyId, UserId = userId, Password = password },
            },
            Id = Guid.NewGuid().ToString(),
        };

        private void WithUser(Func<string, Task> test)
        {
            var connectionManager = _fx.GetRequiredService<IDbConnectionManager>();
            string userId = TestUsers.Create(connectionManager, "rpc-login");
            try
            {
                TestUsers.SetPasswordHash(connectionManager, userId, PasswordHasher.HashPassword(Password));
                test(userId).GetAwaiter().GetResult();
            }
            finally
            {
                TestUsers.Delete(connectionManager, userId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("System.Login with a company dispatches through JSON-RPC and binds the new session to that company")]
        public void Login_ThroughJsonRpc_BindsSessionToCompany()
            => WithUser(async userId =>
            {
                var response = await CreateDispatcher().ExecuteAsync(
                    LoginRequest(SharedDatabaseState.SeedCompanyId, userId, Password));

                Assert.Null(response.Error);
                var result = Assert.IsType<LoginResponse>(response.Result!.Value);
                Assert.Equal(SharedDatabaseState.SeedCompanyId, result.Company.CompanyId);
                Assert.Equal("測試公司", result.Company.CompanyName);
                Assert.NotEqual(Guid.Empty, result.UserRowId);
                Assert.NotNull(result.Capabilities);

                var session = _fx.GetRequiredService<ISessionInfoService>().Get(result.AccessToken);
                Assert.NotNull(session);
                Assert.Equal(SharedDatabaseState.SeedCompanyId, session.CompanyId);
            });

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("System.Login answers an unknown company with the same error as a wrong password")]
        public void Login_UnknownCompany_FailsLikeWrongPassword()
            => WithUser(async userId =>
            {
                var dispatcher = CreateDispatcher();
                var unknownCompany = await dispatcher.ExecuteAsync(LoginRequest("no-such-company", userId, Password));
                var wrongPassword = await dispatcher.ExecuteAsync(
                    LoginRequest(SharedDatabaseState.SeedCompanyId, userId, "wrong " + Password));

                Assert.NotNull(unknownCompany.Error);
                Assert.NotNull(wrongPassword.Error);
                Assert.Equal(wrongPassword.Error!.Code, unknownCompany.Error!.Code);
                Assert.Equal(wrongPassword.Error.Message, unknownCompany.Error.Message);
            });
    }
}
