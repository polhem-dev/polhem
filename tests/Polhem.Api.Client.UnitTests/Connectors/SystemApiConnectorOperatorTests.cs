using System.ComponentModel;
using Polhem.Api.Client.Connectors;
using Polhem.Api.Core.Messages.System;
using Polhem.Definition;

namespace Polhem.Api.Client.UnitTests.Connectors
{
    /// <summary>
    /// The deployment operator calls of <see cref="SystemApiConnector"/>: the method sent, the request fields, and the
    /// session a sign-in leaves on the client.
    /// </summary>
    public class SystemApiConnectorOperatorTests
    {
        private static (SystemApiConnector Connector, FakeApiTransport Transport) Create(object resultValue)
        {
            var transport = new FakeApiTransport(call => FakeApiTransport.Answer(call, resultValue));
            return (new SystemApiConnector(TestClients.Fake(transport)), transport);
        }

        private static string MethodOf(string action) => $"{SysProgIds.System}.{action}";

        [Fact]
        [DisplayName("OperatorLoginAsync sends the id and the password and signs the client in")]
        public async Task OperatorLoginAsync_SendsCredentials_SignsIn()
        {
            var token = Guid.NewGuid();
            var (connector, transport) = Create(new OperatorLoginResponse { AccessToken = token, OperatorId = "ops1", TimeZone = "Asia/Taipei" });

            await connector.OperatorLoginAsync("ops1", "secret");

            Assert.Equal(MethodOf(SystemActions.OperatorLogin), transport.LastCall!.Method);
            var sent = transport.LastCall!.SentValue<OperatorLoginRequest>();
            Assert.Equal(("ops1", "secret"), (sent.OperatorId, sent.Password));
            Assert.NotEmpty(sent.ClientPublicKey);
            Assert.Equal(token, connector.Client.Session.Credentials.AccessToken);
            Assert.Equal("Asia/Taipei", connector.Client.Session.Credentials.UserTimeZoneId);
        }

        [Fact]
        [DisplayName("ChangeOperatorPasswordAsync sends both passwords")]
        public async Task ChangeOperatorPasswordAsync_SendsPasswords()
        {
            var (connector, transport) = Create(new ChangeOperatorPasswordResponse());

            await connector.ChangeOperatorPasswordAsync("old", "new");

            Assert.Equal(MethodOf(SystemActions.ChangeOperatorPassword), transport.LastCall!.Method);
            var sent = transport.LastCall!.SentValue<ChangeOperatorPasswordRequest>();
            Assert.Equal(("old", "new"), (sent.CurrentPassword, sent.NewPassword));
        }

        [Fact]
        [DisplayName("AddOperatorAsync sends the id, the name and the password")]
        public async Task AddOperatorAsync_SendsFields()
        {
            var (connector, transport) = Create(new AddOperatorResponse());

            await connector.AddOperatorAsync("ops1", "Ops", "secret");

            Assert.Equal(MethodOf(SystemActions.AddOperator), transport.LastCall!.Method);
            var sent = transport.LastCall!.SentValue<AddOperatorRequest>();
            Assert.Equal(("ops1", "Ops", "secret"), (sent.OperatorId, sent.OperatorName, sent.Password));
        }

        [Fact]
        [DisplayName("DisableOperatorAsync sends the id")]
        public async Task DisableOperatorAsync_SendsId()
        {
            var (connector, transport) = Create(new DisableOperatorResponse());

            await connector.DisableOperatorAsync("ops1");

            Assert.Equal(MethodOf(SystemActions.DisableOperator), transport.LastCall!.Method);
            Assert.Equal("ops1", transport.LastCall!.SentValue<DisableOperatorRequest>().OperatorId);
        }

        [Fact]
        [DisplayName("ResetOperatorPasswordAsync sends the id and the new password")]
        public async Task ResetOperatorPasswordAsync_SendsFields()
        {
            var (connector, transport) = Create(new ResetOperatorPasswordResponse());

            await connector.ResetOperatorPasswordAsync("ops1", "secret");

            Assert.Equal(MethodOf(SystemActions.ResetOperatorPassword), transport.LastCall!.Method);
            var sent = transport.LastCall!.SentValue<ResetOperatorPasswordRequest>();
            Assert.Equal(("ops1", "secret"), (sent.OperatorId, sent.Password));
        }
    }
}
