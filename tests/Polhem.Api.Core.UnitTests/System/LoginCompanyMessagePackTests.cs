using System.ComponentModel;
using Polhem.Api.Core.MessagePack;
using Polhem.Api.Core.Messages.System;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;

namespace Polhem.Api.Core.UnitTests.System
{
    /// <summary>
    /// Wire-level round-trip serialization tests of the company members of <see cref="LoginRequest"/> and
    /// <see cref="LoginResponse"/> through <see cref="MessagePackCodec"/>: the company a sign-in names, and the company
    /// snapshot, the capabilities and the row ids it answers with.
    /// </summary>
    public class LoginCompanyMessagePackTests
    {
        [Fact]
        [DisplayName("LoginRequest with a CompanyId round-trips intact")]
        public void LoginRequest_RoundTrip_PreservesCompanyId()
        {
            var request = new LoginRequest { CompanyId = "c001", UserId = "001", Password = "secret" };

            var restored = MessagePackCodec.Deserialize<LoginRequest>(MessagePackCodec.Serialize(request));

            Assert.NotNull(restored);
            Assert.Equal("c001", restored!.CompanyId);
            Assert.Equal("001", restored.UserId);
        }

        [Fact]
        [DisplayName("LoginRequest with the default CompanyId round-trips as an empty string")]
        public void LoginRequest_DefaultCompanyId_RoundTripsEmpty()
        {
            var restored = MessagePackCodec.Deserialize<LoginRequest>(MessagePackCodec.Serialize(new LoginRequest()));

            Assert.NotNull(restored);
            Assert.Equal(string.Empty, restored!.CompanyId);
        }

        [Fact]
        [DisplayName("CreateSessionRequest with a CompanyId round-trips intact")]
        public void CreateSessionRequest_RoundTrip_PreservesCompanyId()
        {
            var request = new CreateSessionRequest { CompanyId = "c001", UserId = "001" };

            var restored = MessagePackCodec.Deserialize<CreateSessionRequest>(MessagePackCodec.Serialize(request));

            Assert.NotNull(restored);
            Assert.Equal("c001", restored!.CompanyId);
        }

        [Fact]
        [DisplayName("LoginResponse.Company round-trips CompanyId, CompanyName and CompanyDatabaseId of CompanyInfo")]
        public void LoginResponse_RoundTrip_PreservesCompanyInfo()
        {
            var response = new LoginResponse
            {
                Company = new CompanyInfo
                {
                    CompanyId = "c001",
                    CompanyName = "Acme",
                    CompanyDatabaseId = "biz_shared_01"
                }
            };

            var restored = MessagePackCodec.Deserialize<LoginResponse>(MessagePackCodec.Serialize(response));

            Assert.NotNull(restored);
            Assert.Equal("c001", restored!.Company.CompanyId);
            Assert.Equal("Acme", restored.Company.CompanyName);
            Assert.Equal("biz_shared_01", restored.Company.CompanyDatabaseId);
        }

        [Fact]
        [DisplayName("LoginResponse round-trips the action masks of every model and every ProgId")]
        public void LoginResponse_RoundTrip_PreservesCapabilities()
        {
            var response = new LoginResponse
            {
                Capabilities = new Dictionary<string, PermissionActions>
                {
                    ["PurchaseOrder"] = PermissionActions.Read | PermissionActions.Update,
                    ["Cost"] = PermissionActions.Read,
                },
                ProgramCapabilities = new Dictionary<string, PermissionActions>
                {
                    ["PO001"] = PermissionActions.Read | PermissionActions.Create,
                },
            };

            var restored = MessagePackCodec.Deserialize<LoginResponse>(MessagePackCodec.Serialize(response));

            Assert.NotNull(restored);
            Assert.Equal(PermissionActions.Read | PermissionActions.Update, restored!.Capabilities["PurchaseOrder"]);
            Assert.Equal(PermissionActions.Read, restored.Capabilities["Cost"]);
            Assert.Equal(PermissionActions.Read | PermissionActions.Create, restored.ProgramCapabilities["PO001"]);
        }

        [Fact]
        [DisplayName("LoginResponse with default capabilities round-trips them as empty dictionaries")]
        public void LoginResponse_DefaultCapabilities_RoundTripEmpty()
        {
            var restored = MessagePackCodec.Deserialize<LoginResponse>(MessagePackCodec.Serialize(new LoginResponse()));

            Assert.NotNull(restored);
            Assert.Empty(restored!.Capabilities);
            Assert.Empty(restored.ProgramCapabilities);
        }

        [Fact]
        [DisplayName("LoginResponse round-trips the user's and the employee's row ids")]
        public void LoginResponse_RoundTrip_PreservesRowIds()
        {
            var response = new LoginResponse { UserRowId = Guid.NewGuid(), EmployeeRowId = Guid.NewGuid() };

            var restored = MessagePackCodec.Deserialize<LoginResponse>(MessagePackCodec.Serialize(response));

            Assert.NotNull(restored);
            Assert.Equal(response.UserRowId, restored!.UserRowId);
            Assert.Equal(response.EmployeeRowId, restored.EmployeeRowId);
        }
    }
}
