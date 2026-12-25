using System.ComponentModel;
using Polhem.Business.System;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;

namespace Polhem.Business.UnitTests
{
    /// <summary>
    /// Tests for the databases <see cref="CompanySetup"/> offers a new company.
    /// </summary>
    public class CompanySetupTests
    {
        private static readonly string[] s_databases = ["main", "east", "west"];

        private static GroupDeployment Group(GroupDatabaseMode mode)
        {
            var settings = new SystemSettings();
            settings.CommonConfiguration.IsGroupDeployment = mode != GroupDatabaseMode.None;
            settings.BackendConfiguration.HeadCompanyId = "hq";
            settings.BackendConfiguration.GroupDatabaseMode = mode;
            return new GroupDeployment(settings);
        }

        private static CompanySummary Company(string id, string databaseId, bool enabled = true)
            => new() { CompanyId = id, CompanyDatabaseId = databaseId, Enabled = enabled };

        [Fact]
        [DisplayName("Without a group every company database is offered, used or not")]
        public void GetAvailableDatabases_NoGroup_OffersAll()
            => Assert.Equal(s_databases, CompanySetup.GetAvailableDatabases(s_databases, [Company("a", "main")], Group(GroupDatabaseMode.None)));

        [Fact]
        [DisplayName("A group with one database offers the head company's only, whatever the case of its id")]
        public void GetAvailableDatabases_Single_OffersHeadCompanyDatabase()
            => Assert.Equal(["east"], CompanySetup.GetAvailableDatabases(
                s_databases, [Company("a", "main"), Company("hq", "EAST")], Group(GroupDatabaseMode.Single)));

        [Fact]
        [DisplayName("Before the head company exists, a group with one database offers the database its companies use, or all when there is none")]
        public void GetAvailableDatabases_SingleWithoutHeadCompany_FollowsExistingCompanies()
        {
            Assert.Equal(["west"], CompanySetup.GetAvailableDatabases(s_databases, [Company("a", "west")], Group(GroupDatabaseMode.Single)));
            Assert.Equal(s_databases, CompanySetup.GetAvailableDatabases(s_databases, [], Group(GroupDatabaseMode.Single)));
        }

        [Fact]
        [DisplayName("A group with a database per company offers only databases no company uses, disabled companies counted")]
        public void GetAvailableDatabases_Multiple_OffersUnusedDatabases()
            => Assert.Equal(["west"], CompanySetup.GetAvailableDatabases(
                s_databases, [Company("hq", "Main"), Company("a", "east", enabled: false)], Group(GroupDatabaseMode.Multiple)));
    }
}
