using System.ComponentModel;
using Polhem.Api.Core.Messages.System;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;

namespace Polhem.UI.ApiBridge.UnitTests
{
    /// <summary>
    /// <see cref="ClientInfo.Company"/> cache tests: <see cref="ClientInfo.ApplyLoginResult"/> stores
    /// the company from the Login response and <see cref="ClientInfo.ClearCompanyContext"/> clears it. It mutates
    /// static state, so it runs serially in the <c>ClientInfoState</c> collection and restores the state at the end.
    /// </summary>
    [Collection(ClientInfoStateCollection.Name)]
    public class ClientInfoCompanyTests
    {
        [Fact]
        [DisplayName("ApplyLoginResult caches the company and ClearCompanyContext clears it")]
        public void ApplyLoginResult_CachesCompany_ClearResets()
        {
            try
            {
                var company = new CompanyInfo { CompanyId = "C001", DefaultCurrency = "USD" };
                ClientInfo.ApplyLoginResult(new LoginResponse { Company = company });

                Assert.NotNull(ClientInfo.Company);
                Assert.Equal("C001", ClientInfo.Company!.CompanyId);
                Assert.Equal("USD", ClientInfo.Company!.DefaultCurrency);

                ClientInfo.ClearCompanyContext();
                Assert.Null(ClientInfo.Company);
            }
            finally
            {
                // Never leak a company into other ClientInfoState tests.
                ClientInfo.ClearCompanyContext();
            }
        }

        [Fact]
        [DisplayName("ApplyLoginResult keeps the user's row ids for the user context, and ClearCompanyContext clears them")]
        public void ApplyLoginResult_KeepsIdentity_ClearResets()
        {
            try
            {
                var userRowId = Guid.NewGuid();
                var employeeRowId = Guid.NewGuid();
                ClientInfo.ApplyLoginResult(new LoginResponse { UserRowId = userRowId, EmployeeRowId = employeeRowId });

                Assert.Equal(new UI.Core.UserIdentity(userRowId, employeeRowId), new ClientUserContext().Identity);

                ClientInfo.ClearCompanyContext();
                Assert.Null(new ClientUserContext().Identity);
            }
            finally
            {
                ClientInfo.ClearCompanyContext();
            }
        }

        [Fact]
        [DisplayName("ApplyOperatorLoginResult replaces a company sign-in with the operator, no company and empty capabilities")]
        public void ApplyOperatorLoginResult_AfterCompanySignIn_LeavesNoCompanyState()
        {
            using var preserved = ClientInfoTestState.Preserve();
            var token = Guid.NewGuid();
            try
            {
                ClientInfo.ApplyLoginResult(new LoginResponse
                {
                    Company = new CompanyInfo { CompanyId = "C001" },
                    UserRowId = Guid.NewGuid(),
                    ProgramCapabilities = new Dictionary<string, PermissionActions>(StringComparer.Ordinal) { ["Order"] = PermissionActions.Read },
                });

                ClientInfo.ApplyOperatorLoginResult(new OperatorLoginResponse { AccessToken = token, OperatorId = "ops1", OperatorName = "Ops" });

                Assert.Equal("ops1", ClientInfo.UserInfo!.UserId);
                Assert.Equal("Ops", ClientInfo.UserInfo!.UserName);
                Assert.Equal(token, ClientInfo.ApiClient.Session.Credentials.AccessToken);
                Assert.Null(ClientInfo.Company);
                Assert.Null(new ClientUserContext().Identity);
                // Empty, not null: null means the capabilities are unknown, which the UI treats as unrestricted.
                Assert.Empty(new ClientUserContext().ProgramCapabilities!);
            }
            finally
            {
                ClientInfo.ApiClient.SignOut();
                ClientInfo.ClearCompanyContext();
            }
        }

        [Fact]
        [DisplayName("ApplyLoginResult keeps the per-ProgId capabilities for the user context, and ClearCompanyContext clears them")]
        public void ApplyLoginResult_KeepsProgramCapabilities_ClearResets()
        {
            try
            {
                ClientInfo.ApplyLoginResult(new LoginResponse
                {
                    ProgramCapabilities = new Dictionary<string, PermissionActions>(StringComparer.Ordinal) { ["Order"] = PermissionActions.Read },
                });

                Assert.Equal(PermissionActions.Read, new ClientUserContext().ProgramCapabilities!["Order"]);

                ClientInfo.ClearCompanyContext();
                Assert.Null(new ClientUserContext().ProgramCapabilities);
            }
            finally
            {
                ClientInfo.ClearCompanyContext();
            }
        }
    }
}
