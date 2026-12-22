using System.ComponentModel;
using Polhem.Api.Core.Messages.Form;
using Polhem.Api.Core.Messages.System;
using Polhem.Api.Server.UnitTests.Dispatch;
using Polhem.Business.Form;
using Polhem.Business.Permission;
using Polhem.Business.System;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Tests.Shared;

namespace Polhem.Api.Server.UnitTests.System
{
    /// <summary>
    /// <c>System.ChangePassword</c> and <c>User.ResetUserPassword</c> through the JSON-RPC dispatcher: the action resolves
    /// to the business object's method, the request's members reach its arguments, and the result comes back as the wire
    /// response. What the methods do is covered in <c>Polhem.Business.UnitTests</c>.
    /// </summary>
    public class PasswordJsonRpcRoundTripTests : IClassFixture<PermittedTestFixture>
    {
        private readonly PolhemTestFixture _fx;

        public PasswordJsonRpcRoundTripTests(PermittedTestFixture fx) { _fx = fx; }

        private sealed class RecordingSystem(IBusinessObjectContext ctx, Guid accessToken, bool isLocalCall)
            : SystemBusinessObject(ctx, accessToken, SysProgIds.System, isLocalCall)
        {
            public ChangePasswordArgs? Received { get; private set; }

            public override ChangePasswordResult ChangePassword(ChangePasswordArgs args)
            {
                Received = args;
                return new ChangePasswordResult();
            }
        }

        private sealed class RecordingUser(IBusinessObjectContext ctx, Guid accessToken, bool isLocalCall)
            : UserBusinessObject(ctx, accessToken, SysProgIds.User, isLocalCall)
        {
            public ResetUserPasswordArgs? Received { get; private set; }

            public override ResetUserPasswordResult ResetUserPassword(ResetUserPasswordArgs args)
            {
                Received = args;
                return new ResetUserPasswordResult();
            }
        }

        private sealed class FixedFactory(object businessObject) : IBusinessObjectFactory
        {
            public object CreateBusinessObject(Guid accessToken, string progId, bool isLocalCall) => businessObject;
            public object CreateBusinessObject(Guid accessToken, string progId, bool isLocalCall, SessionCompanyScope companyScope) => businessObject;
        }

        private async Task<object?> CallAsync(object businessObject, Guid accessToken, string method, object request)
        {
            var dispatcher = new TestDispatcher(_fx.Provider, new FixedFactory(businessObject))
            {
                AccessToken = accessToken,
                IsLocalCall = true,
            };
            var response = await dispatcher.ExecuteAsync(new TestRpcRequest
            {
                Method = method,
                Params = new TestPayload { Value = request },
                Id = Guid.NewGuid().ToString(),
            });
            Assert.Null(response.Error);
            return response.Result!.Value;
        }

        [Fact]
        [DisplayName("System.ChangePassword passes both passwords through and returns its response")]
        public async Task ChangePassword_ThroughJsonRpc_PassesArguments()
        {
            var accessToken = TestSessionFactory.CreateAccessToken(_fx);
            var system = new RecordingSystem(TestBusinessObjectContext.Create(_fx), accessToken, isLocalCall: true);

            var result = await CallAsync(system, accessToken, $"{SysProgIds.System}.{SystemActions.ChangePassword}",
                new ChangePasswordRequest { CurrentPassword = "the old one", NewPassword = "the new one" });

            Assert.IsType<ChangePasswordResponse>(result);
            Assert.Equal("the old one", system.Received!.CurrentPassword);
            Assert.Equal("the new one", system.Received.NewPassword);
        }

        [Fact]
        [DisplayName("User.ResetUserPassword passes the account and the password through and returns its response")]
        public async Task ResetUserPassword_ThroughJsonRpc_PassesArguments()
        {
            var accessToken = TestSessionFactory.CreateAccessToken(_fx);
            var user = new RecordingUser(TestBusinessObjectContext.Create(_fx), accessToken, isLocalCall: true);
            var rowId = Guid.NewGuid();

            var result = await CallAsync(user, accessToken, $"{SysProgIds.User}.{UserActions.ResetUserPassword}",
                new ResetUserPasswordRequest { RowId = rowId, NewPassword = "the new one" });

            Assert.IsType<ResetUserPasswordResponse>(result);
            Assert.Equal(rowId, user.Received!.RowId);
            Assert.Equal("the new one", user.Received.NewPassword);
        }
    }
}
