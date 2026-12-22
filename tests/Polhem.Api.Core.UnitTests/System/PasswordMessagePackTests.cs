using System.ComponentModel;
using Polhem.Api.Core.MessagePack;
using Polhem.Api.Core.Messages.Form;
using Polhem.Api.Core.Messages.System;

namespace Polhem.Api.Core.UnitTests.System
{
    /// <summary>
    /// Wire-level round-trip serialization tests of the requests that set a company account's password, through
    /// <see cref="MessagePackCodec"/>.
    /// </summary>
    public class PasswordMessagePackTests
    {
        [Fact]
        [DisplayName("ChangePasswordRequest round-trips both passwords, each to its own member")]
        public void ChangePasswordRequest_RoundTrip_PreservesMembers()
        {
            var request = new ChangePasswordRequest { CurrentPassword = "the old one", NewPassword = "the new one" };

            var restored = MessagePackCodec.Deserialize<ChangePasswordRequest>(MessagePackCodec.Serialize(request));

            Assert.NotNull(restored);
            Assert.Equal("the old one", restored!.CurrentPassword);
            Assert.Equal("the new one", restored.NewPassword);
        }

        [Fact]
        [DisplayName("ResetUserPasswordRequest round-trips the account and the password")]
        public void ResetUserPasswordRequest_RoundTrip_PreservesMembers()
        {
            var request = new ResetUserPasswordRequest { RowId = Guid.NewGuid(), NewPassword = "the new one" };

            var restored = MessagePackCodec.Deserialize<ResetUserPasswordRequest>(MessagePackCodec.Serialize(request));

            Assert.NotNull(restored);
            Assert.Equal(request.RowId, restored!.RowId);
            Assert.Equal("the new one", restored.NewPassword);
        }

        [Fact]
        [DisplayName("The password requests with default values round-trip as empty strings")]
        public void PasswordRequests_DefaultValues_RoundTrip()
        {
            var change = MessagePackCodec.Deserialize<ChangePasswordRequest>(MessagePackCodec.Serialize(new ChangePasswordRequest()));
            var reset = MessagePackCodec.Deserialize<ResetUserPasswordRequest>(MessagePackCodec.Serialize(new ResetUserPasswordRequest()));

            Assert.Equal(string.Empty, change!.CurrentPassword);
            Assert.Equal(string.Empty, change.NewPassword);
            Assert.Equal(Guid.Empty, reset!.RowId);
            Assert.Equal(string.Empty, reset.NewPassword);
        }
    }
}
