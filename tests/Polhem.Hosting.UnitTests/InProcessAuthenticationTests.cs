using System.ComponentModel;
using Polhem.Api.Client;
using Polhem.Core.Exceptions;
using Polhem.Db;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Security;
using Polhem.Hosting.Database;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;
using Polhem.Tests.Shared;

namespace Polhem.Hosting.UnitTests
{
    /// <summary>
    /// An in-process client over the whole pipeline: running in process skips the protection level, never the access
    /// token, and the first operator and the first API key come from the <c>db operator</c> command and a sign-in.
    /// </summary>
    /// <remarks>
    /// The backend is the process-wide one, whose common database is on SQL Server. Each test adds its own operator and
    /// API key and deletes them in finally.
    /// </remarks>
    public class InProcessAuthenticationTests : IClassFixture<SharedDbFixture>
    {
        private const string Password = "operator pass phrase";
        private readonly SharedDbFixture _fx;

        public InProcessAuthenticationTests(SharedDbFixture fx) { _fx = fx; }

        private static PolhemApiClient NewClient() => PolhemApiClient.CreateLocal(TestProcessBootstrap.LocalServices);

        private static T Service<T>() where T : notnull
            => (T)TestProcessBootstrap.LocalServices.GetService(typeof(T))!;

        private static string NewId() => "ip" + Guid.NewGuid().ToString("N")[..16];

        private static int? RunDb(params string[] args)
            => DatabaseCommandLine.TryRun(TestProcessBootstrap.LocalServices, ["db", .. args], TextWriter.Null, _ => Password, _ => null);

        private void Delete(string table, string sysId)
            => _fx.NewDbAccess(TestDbConventions.GetDatabaseId(DatabaseType.SQLServer, DbCategoryIds.Common))
                .Execute(new DbCommandSpec(DbCommandKind.NonQuery, $"DELETE FROM {table} WHERE sys_id = {{0}}", sysId));

        private void DeleteOperator(string operatorId)
        {
            if (Service<IRepositoryFactory>().Create<IOperatorRepository>().FindById(operatorId) is { } account)
            {
                Service<IRepositoryFactory>().Create<ISessionRepository>().DeleteOperatorSessions(account.RowId, string.Empty, _ => { });
                Service<IOperatorInfoService>().Remove(account.RowId);
            }
            Delete("st_operator", operatorId);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A client that is not signed in is refused by the methods that require authentication and served by the anonymous ones")]
        public async Task SignedOutClient_ReachesOnlyAnonymousMethods()
        {
            var client = NewClient();
            string operatorId = NewId();
            try
            {
                Assert.Equal("ok", (await client.System.PingAsync()).Status);
                await client.System.GetCommonConfigurationAsync();

                await Assert.ThrowsAsync<AuthenticationRequiredException>(
                    () => client.System.GetDefineAsync<Polhem.Definition.Settings.SystemSettings>(DefineType.SystemSettings));
                await Assert.ThrowsAsync<AuthenticationRequiredException>(() => client.System.ListApiKeysAsync());
                await Assert.ThrowsAsync<AuthenticationRequiredException>(
                    () => client.System.AddOperatorAsync(operatorId, "Ops", Password));
                await Assert.ThrowsAsync<AuthenticationRequiredException>(
                    () => client.System.ResetOperatorPasswordAsync(operatorId, Password));
                await Assert.ThrowsAsync<AuthenticationRequiredException>(() => client.System.DisableOperatorAsync(operatorId));

                Assert.Null(Service<IRepositoryFactory>().Create<IOperatorRepository>().FindById(operatorId));
            }
            finally
            {
                DeleteOperator(operatorId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The operator that db operator add creates signs in, issues an API key and is refused again after signing out")]
        public async Task FirstApiKey_IssuedByOperatorFromCommandLine()
        {
            string operatorId = NewId();
            string keyId = NewId();
            string addedId = NewId();
            var client = NewClient();
            try
            {
                Assert.Equal(DatabaseCommandLine.Success, RunDb("operator", "add", "--id", operatorId, "--name", "Ops"));
                await client.System.OperatorLoginAsync(operatorId, Password);

                var issued = await client.System.CreateApiKeyAsync(keyId, "First key");
                Assert.Equal(ApiKeyStatus.Valid, Service<IApiKeyValidator>().Validate(issued.ApiKey).Status);

                // A `LocalOnly` method runs in process for the signed-in operator.
                await client.System.AddOperatorAsync(addedId, "Second", Password);
                Assert.NotNull(Service<IRepositoryFactory>().Create<IOperatorRepository>().FindById(addedId));

                var credentials = client.Session.Credentials;
                await client.System.LogoutAsync();
                await Assert.ThrowsAsync<AuthenticationRequiredException>(() => client.System.ListApiKeysAsync());

                // The old access token is dead on the server, not only forgotten by the client.
                client.Session.SignIn(credentials);
                await Assert.ThrowsAsync<AuthenticationRequiredException>(() => client.System.ListApiKeysAsync());
                client.SignOut();
                await Assert.ThrowsAsync<AuthenticationRequiredException>(() => client.System.DisableOperatorAsync(addedId));
                Assert.True(Service<IRepositoryFactory>().Create<IOperatorRepository>().FindById(addedId)!.Enabled);
            }
            finally
            {
                Delete("st_api_key", keyId);
                DeleteOperator(operatorId);
                DeleteOperator(addedId);
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("The access token of a company account is refused after signing out")]
        public async Task Logout_CompanySession_TokenIsRefused()
        {
            var client = NewClient();
            var credentials = new ApiSessionCredentials(TestSessionFactory.CreateAccessToken(_fx), [], string.Empty);
            client.Session.SignIn(credentials);
            await client.System.GetDefineAsync<Polhem.Definition.Settings.MenuSettings>(DefineType.MenuSettings);

            await client.System.LogoutAsync();

            client.Session.SignIn(credentials);
            await Assert.ThrowsAsync<AuthenticationRequiredException>(
                () => client.System.GetDefineAsync<Polhem.Definition.Settings.MenuSettings>(DefineType.MenuSettings));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Signing out twice, or after the session has ended, still leaves the client signed out")]
        public async Task Logout_WithoutLiveSession_SignsOut()
        {
            var client = NewClient();
            client.Session.SignIn(new ApiSessionCredentials(Guid.NewGuid(), [], string.Empty));

            await client.System.LogoutAsync();
            Assert.Equal(Guid.Empty, client.Session.Credentials.AccessToken);
            await client.System.LogoutAsync();
        }
    }
}
