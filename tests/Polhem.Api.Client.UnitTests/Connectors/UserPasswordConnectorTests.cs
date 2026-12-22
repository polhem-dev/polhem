using System.ComponentModel;
using Polhem.Api.Client.Connectors;
using Polhem.Api.Contracts.Form;
using Polhem.Api.Core.Messages.Form;
using Polhem.Api.Core.Messages.System;
using Polhem.Definition;

namespace Polhem.Api.Client.UnitTests.Connectors
{
    /// <summary>
    /// The two password calls of a company account: the method each sends and its request fields.
    /// </summary>
    public class UserPasswordConnectorTests
    {
        private static FakeApiTransport Answering(object result) => new(call => FakeApiTransport.Answer(call, result));

        [Fact]
        [DisplayName("SystemApiConnector.ChangePasswordAsync sends both passwords")]
        public async Task ChangePasswordAsync_SendsPasswords()
        {
            var transport = Answering(new ChangePasswordResponse());

            await new SystemApiConnector(TestClients.Fake(transport)).ChangePasswordAsync("old", "new");

            Assert.Equal($"{SysProgIds.System}.{SystemActions.ChangePassword}", transport.LastCall!.Method);
            var sent = transport.LastCall!.SentValue<ChangePasswordRequest>();
            Assert.Equal(("old", "new"), (sent.CurrentPassword, sent.NewPassword));
        }

        [Fact]
        [DisplayName("The form connector of the User form resets a password through IUserPasswordConnector")]
        public async Task ResetUserPasswordAsync_SendsRowIdAndPassword()
        {
            var transport = Answering(new ResetUserPasswordResponse());
            var rowId = Guid.NewGuid();
            IUserPasswordConnector connector = new FormApiConnector(TestClients.Fake(transport), SysProgIds.User);

            await connector.ResetUserPasswordAsync(rowId, "new");

            Assert.Equal($"{SysProgIds.User}.{UserActions.ResetUserPassword}", transport.LastCall!.Method);
            var sent = transport.LastCall!.SentValue<ResetUserPasswordRequest>();
            Assert.Equal((rowId, "new"), (sent.RowId, sent.NewPassword));
        }
    }
}
