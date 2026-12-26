using System.ComponentModel;
using Polhem.Api.Core.Messages.System;
using Polhem.Api.Server.UnitTests.Dispatch;
using Polhem.Business.System;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Tests.Shared;

namespace Polhem.Api.Server.UnitTests.System
{
    /// <summary>
    /// The operator's company actions through the JSON-RPC dispatcher: every member of the request reaches the business
    /// object and the result comes back as the wire response. What the methods do is covered in
    /// <c>Polhem.Hosting.UnitTests</c>.
    /// </summary>
    public class CompanyJsonRpcRoundTripTests : IClassFixture<PermittedTestFixture>
    {
        private readonly PolhemTestFixture _fx;

        public CompanyJsonRpcRoundTripTests(PermittedTestFixture fx) { _fx = fx; }

        private sealed class RecordingSystem(IBusinessObjectContext ctx, Guid accessToken)
            : SystemBusinessObject(ctx, accessToken, SysProgIds.System, isLocalCall: true)
        {
            public object? Received { get; private set; }

            public override ListCompaniesResult ListCompanies(ListCompaniesArgs args)
            {
                Received = args;
                return new ListCompaniesResult
                {
                    Companies = [new CompanySummary { CompanyId = "hq", CompanyName = "Head", CompanyDatabaseId = "main", Enabled = true, IsHeadCompany = true }],
                    IsGroupDeployment = true,
                    HeadCompanyId = "hq",
                    GroupDatabaseMode = GroupDatabaseMode.Multiple,
                    AvailableDatabaseIds = ["east"],
                };
            }

            public override AddCompanyResult AddCompany(AddCompanyArgs args)
            {
                Received = args;
                return new AddCompanyResult { CompanyId = args.CompanyId };
            }

            public override RenameCompanyResult RenameCompany(RenameCompanyArgs args)
            {
                Received = args;
                return new RenameCompanyResult();
            }

            public override SetCompanyEnabledResult SetCompanyEnabled(SetCompanyEnabledArgs args)
            {
                Received = args;
                return new SetCompanyEnabledResult();
            }
        }

        private sealed class FixedFactory(object businessObject) : IBusinessObjectFactory
        {
            public object CreateBusinessObject(Guid accessToken, string progId, bool isLocalCall) => businessObject;
            public object CreateBusinessObject(Guid accessToken, string progId, bool isLocalCall, SessionCompanyScope companyScope) => businessObject;
        }

        private async Task<(TArgs Received, TResponse Response)> CallAsync<TArgs, TResponse>(string action, object request)
        {
            var accessToken = TestSessionFactory.CreateAccessToken(_fx);
            var system = new RecordingSystem(TestBusinessObjectContext.Create(_fx), accessToken);
            var dispatcher = new TestDispatcher(_fx.Provider, new FixedFactory(system)) { AccessToken = accessToken, IsLocalCall = true };
            var response = await dispatcher.ExecuteAsync(new TestRpcRequest
            {
                Method = $"{SysProgIds.System}.{action}",
                Params = new TestPayload { Value = request },
                Id = Guid.NewGuid().ToString(),
            });
            Assert.Null(response.Error);
            return (Assert.IsType<TArgs>(system.Received), Assert.IsType<TResponse>(response.Result!.Value));
        }

        [Fact]
        [DisplayName("System.ListCompanies returns the companies, the group settings and the free databases")]
        public async Task ListCompanies_ThroughJsonRpc_ReturnsEverything()
        {
            var (_, response) = await CallAsync<ListCompaniesArgs, ListCompaniesResponse>(SystemActions.ListCompanies, new ListCompaniesRequest());

            Assert.True(Assert.Single(response.Companies!).IsHeadCompany);
            Assert.True(response.IsGroupDeployment);
            Assert.Equal("hq", response.HeadCompanyId);
            Assert.Equal(GroupDatabaseMode.Multiple, response.GroupDatabaseMode);
            Assert.Equal("east", Assert.Single(response.AvailableDatabaseIds!));
        }

        [Fact]
        [DisplayName("System.AddCompany passes the company and its administrator through and returns the company id")]
        public async Task AddCompany_ThroughJsonRpc_PassesArguments()
        {
            var (args, response) = await CallAsync<AddCompanyArgs, AddCompanyResponse>(SystemActions.AddCompany, new AddCompanyRequest
            {
                CompanyId = "a",
                CompanyName = "Company A",
                CompanyDatabaseId = "east",
                AdministratorId = "admin",
                AdministratorName = "Administrator",
                AdministratorPassword = "a long password",
            });

            Assert.Equal(("a", "Company A", "east"), (args.CompanyId, args.CompanyName, args.CompanyDatabaseId));
            Assert.Equal(("admin", "Administrator", "a long password"), (args.AdministratorId, args.AdministratorName, args.AdministratorPassword));
            Assert.Equal("a", response.CompanyId);
        }

        [Fact]
        [DisplayName("System.RenameCompany and System.SetCompanyEnabled pass their arguments through")]
        public async Task ChangeCompany_ThroughJsonRpc_PassesArguments()
        {
            var (rename, _) = await CallAsync<RenameCompanyArgs, RenameCompanyResponse>(
                SystemActions.RenameCompany, new RenameCompanyRequest { CompanyId = "a", CompanyName = "B" });
            var (enable, _) = await CallAsync<SetCompanyEnabledArgs, SetCompanyEnabledResponse>(
                SystemActions.SetCompanyEnabled, new SetCompanyEnabledRequest { CompanyId = "a", Enabled = true });

            Assert.Equal(("a", "B"), (rename.CompanyId, rename.CompanyName));
            Assert.Equal(("a", true), (enable.CompanyId, enable.Enabled));
        }
    }
}
