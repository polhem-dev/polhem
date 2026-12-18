using System.ComponentModel;
using Polhem.Api.Core.Messages.System;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;

namespace Polhem.UI.ApiBridge.UnitTests
{
    /// <summary>
    /// <see cref="ClientInfo.Company"/> cache tests: <see cref="ClientInfo.ApplyEnterCompanyResult"/> stores
    /// the company from the EnterCompany response and <see cref="ClientInfo.ClearCompanyContext"/> clears it. It mutates
    /// static state, so it runs serially in the <c>ClientInfoState</c> collection and restores the state at the end.
    /// </summary>
    [Collection(ClientInfoStateCollection.Name)]
    public class ClientInfoCompanyTests
    {
        [Fact]
        [DisplayName("ApplyEnterCompanyResult caches the company and ClearCompanyContext clears it")]
        public void ApplyEnterCompanyResult_CachesCompany_ClearResets()
        {
            try
            {
                var company = new CompanyInfo { CompanyId = "C001", DefaultCurrency = "USD" };
                ClientInfo.ApplyEnterCompanyResult(new EnterCompanyResponse { Company = company });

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
        [DisplayName("ApplyEnterCompanyResult keeps the user's row ids for the user context, and ClearCompanyContext clears them")]
        public void ApplyEnterCompanyResult_KeepsIdentity_ClearResets()
        {
            try
            {
                var userRowId = Guid.NewGuid();
                var employeeRowId = Guid.NewGuid();
                ClientInfo.ApplyEnterCompanyResult(new EnterCompanyResponse { UserRowId = userRowId, EmployeeRowId = employeeRowId });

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
        [DisplayName("ApplyEnterCompanyResult keeps the per-ProgId capabilities for the user context, and ClearCompanyContext clears them")]
        public void ApplyEnterCompanyResult_KeepsProgramCapabilities_ClearResets()
        {
            try
            {
                ClientInfo.ApplyEnterCompanyResult(new EnterCompanyResponse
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
