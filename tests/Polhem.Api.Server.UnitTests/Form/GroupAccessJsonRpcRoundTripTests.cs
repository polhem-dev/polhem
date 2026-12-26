using System.ComponentModel;
using Polhem.Api.Core.Messages.Form;
using Polhem.Api.Server.UnitTests.Dispatch;
using Polhem.Business.Form;
using Polhem.Business.Permission;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Tests.Shared;

namespace Polhem.Api.Server.UnitTests.Form
{
    /// <summary>
    /// The group-account actions of the <c>User</c> form through the JSON-RPC dispatcher: each resolves to the business
    /// object's method, the request's members reach its arguments, and the result comes back as the wire response. What the
    /// methods do is covered in <c>Polhem.Business.UnitTests</c>.
    /// </summary>
    public class GroupAccessJsonRpcRoundTripTests : IClassFixture<PermittedTestFixture>
    {
        private readonly PolhemTestFixture _fx;

        public GroupAccessJsonRpcRoundTripTests(PermittedTestFixture fx) { _fx = fx; }

        private sealed class RecordingUser(IBusinessObjectContext ctx, Guid accessToken, bool isLocalCall)
            : UserBusinessObject(ctx, accessToken, SysProgIds.User, isLocalCall)
        {
            public object? Received { get; private set; }

            public override GetCompanyAccessResult GetCompanyAccess(GetCompanyAccessArgs args)
            {
                Received = args;
                return new GetCompanyAccessResult { Companies = [new AccountCompanyAccess { CompanyId = "a", CompanyName = "Branch", Granted = true, Enabled = true }] };
            }

            public override SetCompanyAccessResult SetCompanyAccess(SetCompanyAccessArgs args)
            {
                Received = args;
                return new SetCompanyAccessResult();
            }

            public override GetGroupAccountsResult GetGroupAccounts(GetGroupAccountsArgs args)
            {
                Received = args;
                return new GetGroupAccountsResult { Accounts = [new GroupAccountSummary { UserId = "jeff", RoleNames = ["Accounting"], Enabled = true }] };
            }

            public override SetGroupAccountEnabledResult SetGroupAccountEnabled(SetGroupAccountEnabledArgs args)
            {
                Received = args;
                return new SetGroupAccountEnabledResult();
            }
        }

        private sealed class FixedFactory(object businessObject) : IBusinessObjectFactory
        {
            public object CreateBusinessObject(Guid accessToken, string progId, bool isLocalCall) => businessObject;
            public object CreateBusinessObject(Guid accessToken, string progId, bool isLocalCall, SessionCompanyScope companyScope) => businessObject;
        }

        private async Task<(object? Result, object? Received)> CallAsync(string action, object request)
        {
            var accessToken = TestSessionFactory.CreateAccessToken(_fx);
            var businessObject = new RecordingUser(TestBusinessObjectContext.Create(_fx), accessToken, isLocalCall: true);
            var dispatcher = new TestDispatcher(_fx.Provider, new FixedFactory(businessObject))
            {
                AccessToken = accessToken,
                IsLocalCall = true,
            };
            var response = await dispatcher.ExecuteAsync(new TestRpcRequest
            {
                Method = $"{SysProgIds.User}.{action}",
                Params = new TestPayload { Value = request },
                Id = Guid.NewGuid().ToString(),
            });
            Assert.Null(response.Error);
            return (response.Result!.Value, businessObject.Received);
        }

        [Fact]
        [DisplayName("User.GetCompanyAccess passes the account through and returns the companies")]
        public async Task GetCompanyAccess_ThroughJsonRpc_ReturnsCompanies()
        {
            var rowId = Guid.NewGuid();

            var (result, received) = await CallAsync(UserActions.GetCompanyAccess, new GetCompanyAccessRequest { RowId = rowId });

            Assert.Equal(rowId, Assert.IsType<GetCompanyAccessArgs>(received).RowId);
            var company = Assert.Single(Assert.IsType<GetCompanyAccessResponse>(result).Companies);
            Assert.Equal(("a", "Branch", false, true, true), (company.CompanyId, company.CompanyName, company.IsHeadCompany, company.Granted, company.Enabled));
        }

        [Fact]
        [DisplayName("User.SetCompanyAccess passes the added and the removed companies through")]
        public async Task SetCompanyAccess_ThroughJsonRpc_PassesArguments()
        {
            var rowId = Guid.NewGuid();

            var (result, received) = await CallAsync(UserActions.SetCompanyAccess,
                new SetCompanyAccessRequest { RowId = rowId, AddedCompanyIds = ["a"], RemovedCompanyIds = ["b", "c"] });

            Assert.IsType<SetCompanyAccessResponse>(result);
            var args = Assert.IsType<SetCompanyAccessArgs>(received);
            Assert.Equal(rowId, args.RowId);
            Assert.Equal(["a"], args.AddedCompanyIds);
            Assert.Equal(["b", "c"], args.RemovedCompanyIds);
        }

        [Fact]
        [DisplayName("User.GetGroupAccounts returns the accounts with their role names")]
        public async Task GetGroupAccounts_ThroughJsonRpc_ReturnsAccounts()
        {
            var (result, _) = await CallAsync(UserActions.GetGroupAccounts, new GetGroupAccountsRequest());

            var account = Assert.Single(Assert.IsType<GetGroupAccountsResponse>(result).Accounts);
            Assert.Equal(("jeff", true), (account.UserId, account.Enabled));
            Assert.Equal(["Accounting"], account.RoleNames);
        }

        [Fact]
        [DisplayName("User.SetGroupAccountEnabled passes the account and the state through")]
        public async Task SetGroupAccountEnabled_ThroughJsonRpc_PassesArguments()
        {
            var rowId = Guid.NewGuid();

            var (result, received) = await CallAsync(UserActions.SetGroupAccountEnabled, new SetGroupAccountEnabledRequest { RowId = rowId, Enabled = true });

            Assert.IsType<SetGroupAccountEnabledResponse>(result);
            var args = Assert.IsType<SetGroupAccountEnabledArgs>(received);
            Assert.Equal((rowId, true), (args.RowId, args.Enabled));
        }
    }
}
