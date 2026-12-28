using System.ComponentModel;
using Polhem.Api.Client.Connectors;
using Polhem.Api.Core.Messages.System;
using Polhem.Definition;

namespace Polhem.Api.Client.UnitTests.Connectors
{
    /// <summary>
    /// The company management calls of <see cref="SystemApiConnector"/>: the method sent and the request fields.
    /// </summary>
    public class SystemApiConnectorCompanyTests
    {
        private static (SystemApiConnector Connector, FakeApiTransport Transport) Create(object resultValue)
        {
            var transport = new FakeApiTransport(call => FakeApiTransport.Answer(call, resultValue));
            return (new SystemApiConnector(TestClients.Fake(transport)), transport);
        }

        private static string MethodOf(string action) => $"{SysProgIds.System}.{action}";

        [Fact]
        [DisplayName("ListCompaniesAsync sends ListCompanies and returns the companies")]
        public async Task ListCompaniesAsync_ReturnsCompanies()
        {
            var (connector, transport) = Create(new ListCompaniesResponse { Companies = [new() { CompanyId = "hq" }] });

            var response = await connector.ListCompaniesAsync();

            Assert.Equal(MethodOf(SystemActions.ListCompanies), transport.LastCall!.Method);
            Assert.Equal("hq", Assert.Single(response.Companies).CompanyId);
        }

        [Fact]
        [DisplayName("AddCompanyAsync sends the request it is given")]
        public async Task AddCompanyAsync_SendsRequest()
        {
            var (connector, transport) = Create(new AddCompanyResponse { CompanyId = "sub" });

            var response = await connector.AddCompanyAsync(new AddCompanyRequest { CompanyId = "SUB", AdministratorId = "admin" });

            Assert.Equal(MethodOf(SystemActions.AddCompany), transport.LastCall!.Method);
            var sent = transport.LastCall!.SentValue<AddCompanyRequest>();
            Assert.Equal("SUB", sent.CompanyId);
            Assert.Equal("admin", sent.AdministratorId);
            Assert.Equal("sub", response.CompanyId);
        }

        [Fact]
        [DisplayName("RenameCompanyAsync sends the company id and the new name")]
        public async Task RenameCompanyAsync_SendsIdAndName()
        {
            var (connector, transport) = Create(new RenameCompanyResponse());

            await connector.RenameCompanyAsync("sub", "Subsidiary");

            Assert.Equal(MethodOf(SystemActions.RenameCompany), transport.LastCall!.Method);
            var sent = transport.LastCall!.SentValue<RenameCompanyRequest>();
            Assert.Equal("sub", sent.CompanyId);
            Assert.Equal("Subsidiary", sent.CompanyName);
        }

        [Fact]
        [DisplayName("The tenant calls send their method with the ids and names they are given")]
        public async Task TenantCalls_SendArguments()
        {
            var (list, listed) = Create(new ListTenantsResponse { Tenants = [new() { TenantId = "acme" }], IsMultiTenant = true });
            var response = await list.ListTenantsAsync();
            Assert.Equal(MethodOf(SystemActions.ListTenants), listed.LastCall!.Method);
            Assert.Equal("acme", Assert.Single(response.Tenants).TenantId);
            Assert.True(response.IsMultiTenant);

            var (add, added) = Create(new AddTenantResponse { TenantId = "acme" });
            Assert.Equal("acme", (await add.AddTenantAsync("ACME", "Acme")).TenantId);
            Assert.Equal(MethodOf(SystemActions.AddTenant), added.LastCall!.Method);
            Assert.Equal(("ACME", "Acme"), (added.LastCall!.SentValue<AddTenantRequest>().TenantId, added.LastCall!.SentValue<AddTenantRequest>().TenantName));

            var (rename, renamed) = Create(new RenameTenantResponse());
            await rename.RenameTenantAsync("acme", "Acme Group");
            Assert.Equal(MethodOf(SystemActions.RenameTenant), renamed.LastCall!.Method);
            Assert.Equal(("acme", "Acme Group"), (renamed.LastCall!.SentValue<RenameTenantRequest>().TenantId, renamed.LastCall!.SentValue<RenameTenantRequest>().TenantName));

            var (head, headed) = Create(new SetTenantHeadCompanyResponse());
            await head.SetTenantHeadCompanyAsync("acme", "hq");
            Assert.Equal(MethodOf(SystemActions.SetTenantHeadCompany), headed.LastCall!.Method);
            Assert.Equal(("acme", "hq"), (headed.LastCall!.SentValue<SetTenantHeadCompanyRequest>().TenantId, headed.LastCall!.SentValue<SetTenantHeadCompanyRequest>().HeadCompanyId));

            var (move, moved) = Create(new SetCompanyTenantResponse());
            await move.SetCompanyTenantAsync("sub", "acme");
            Assert.Equal(MethodOf(SystemActions.SetCompanyTenant), moved.LastCall!.Method);
            Assert.Equal(("sub", "acme"), (moved.LastCall!.SentValue<SetCompanyTenantRequest>().CompanyId, moved.LastCall!.SentValue<SetCompanyTenantRequest>().TenantId));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("SetCompanyEnabledAsync sends the company id and the state")]
        public async Task SetCompanyEnabledAsync_SendsIdAndState(bool enabled)
        {
            var (connector, transport) = Create(new SetCompanyEnabledResponse());

            await connector.SetCompanyEnabledAsync("sub", enabled);

            Assert.Equal(MethodOf(SystemActions.SetCompanyEnabled), transport.LastCall!.Method);
            var sent = transport.LastCall!.SentValue<SetCompanyEnabledRequest>();
            Assert.Equal("sub", sent.CompanyId);
            Assert.Equal(enabled, sent.Enabled);
        }
    }
}
