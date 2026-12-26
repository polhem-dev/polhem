using System.ComponentModel;
using Polhem.Api.Client.Connectors;
using Polhem.Api.Contracts.Form;
using Polhem.Api.Core.Messages.Form;
using Polhem.Definition;
using Polhem.Definition.Identity;

namespace Polhem.Api.Client.UnitTests.Connectors
{
    /// <summary>
    /// The calls of <see cref="IGroupAccessConnector"/>: the method each sends, its request fields and its answer.
    /// </summary>
    public class GroupAccessConnectorTests
    {
        private static (IGroupAccessConnector Connector, FakeApiTransport Transport) Answering(object result)
        {
            var transport = new FakeApiTransport(call => FakeApiTransport.Answer(call, result));
            return (new FormApiConnector(TestClients.Fake(transport), SysProgIds.User), transport);
        }

        [Fact]
        [DisplayName("Listing the companies of an account sends its row id")]
        public async Task GetCompanyAccessAsync_SendsRowId()
        {
            var (connector, transport) = Answering(new GetCompanyAccessResponse { Companies = [new AccountCompanyAccess { CompanyId = "a" }] });
            var rowId = Guid.NewGuid();

            var response = await connector.GetCompanyAccessAsync(rowId);

            Assert.Equal($"{SysProgIds.User}.{UserActions.GetCompanyAccess}", transport.LastCall!.Method);
            Assert.Equal(rowId, transport.LastCall!.SentValue<GetCompanyAccessRequest>().RowId);
            Assert.Equal("a", Assert.Single(response.Companies).CompanyId);
        }

        [Fact]
        [DisplayName("Changing the companies of an account sends the added and the removed ones, each to its own member")]
        public async Task SetCompanyAccessAsync_SendsChanges()
        {
            var (connector, transport) = Answering(new SetCompanyAccessResponse());
            var rowId = Guid.NewGuid();

            await connector.SetCompanyAccessAsync(rowId, ["a", "b"], ["c"]);

            Assert.Equal($"{SysProgIds.User}.{UserActions.SetCompanyAccess}", transport.LastCall!.Method);
            var sent = transport.LastCall!.SentValue<SetCompanyAccessRequest>();
            Assert.Equal(rowId, sent.RowId);
            Assert.Equal(["a", "b"], sent.AddedCompanyIds);
            Assert.Equal(["c"], sent.RemovedCompanyIds);
        }

        [Fact]
        [DisplayName("Listing the group accounts returns what the server answers")]
        public async Task GetGroupAccountsAsync_ReturnsAccounts()
        {
            var (connector, transport) = Answering(new GetGroupAccountsResponse { Accounts = [new GroupAccountSummary { UserId = "jeff" }] });

            var response = await connector.GetGroupAccountsAsync();

            Assert.Equal($"{SysProgIds.User}.{UserActions.GetGroupAccounts}", transport.LastCall!.Method);
            Assert.Equal("jeff", Assert.Single(response.Accounts).UserId);
        }

        [Fact]
        [DisplayName("Turning a group account on or off sends the account and the state")]
        public async Task SetGroupAccountEnabledAsync_SendsState()
        {
            var (connector, transport) = Answering(new SetGroupAccountEnabledResponse());
            var rowId = Guid.NewGuid();

            await connector.SetGroupAccountEnabledAsync(rowId, true);

            Assert.Equal($"{SysProgIds.User}.{UserActions.SetGroupAccountEnabled}", transport.LastCall!.Method);
            var sent = transport.LastCall!.SentValue<SetGroupAccountEnabledRequest>();
            Assert.Equal((rowId, true), (sent.RowId, sent.Enabled));
        }
    }
}
