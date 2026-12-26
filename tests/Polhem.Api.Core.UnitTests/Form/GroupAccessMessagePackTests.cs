using System.ComponentModel;
using Polhem.Api.Core.MessagePack;
using Polhem.Api.Core.Messages.Form;
using Polhem.Definition.Identity;

namespace Polhem.Api.Core.UnitTests.Form
{
    /// <summary>
    /// Wire-level round-trip serialization tests of the messages that let head-company accounts into the other companies of
    /// a group, through <see cref="MessagePackCodec"/>.
    /// </summary>
    public class GroupAccessMessagePackTests
    {
        private static T RoundTrip<T>(T value) => MessagePackCodec.Deserialize<T>(MessagePackCodec.Serialize(value))!;

        [Fact]
        [DisplayName("The requests round-trip the account, the companies and the state")]
        public void Requests_RoundTrip_PreserveMembers()
        {
            Guid rowId = Guid.NewGuid();

            Assert.Equal(rowId, RoundTrip(new GetCompanyAccessRequest { RowId = rowId }).RowId);
            var change = RoundTrip(new SetCompanyAccessRequest { RowId = rowId, AddedCompanyIds = ["a", "b"], RemovedCompanyIds = ["c"] });
            Assert.Equal(rowId, change.RowId);
            Assert.Equal(["a", "b"], change.AddedCompanyIds);
            Assert.Equal(["c"], change.RemovedCompanyIds);
            var state = RoundTrip(new SetGroupAccountEnabledRequest { RowId = rowId, Enabled = true });
            Assert.Equal((rowId, true), (state.RowId, state.Enabled));
        }

        [Fact]
        [DisplayName("GetCompanyAccessResponse round-trips every member of its companies")]
        public void GetCompanyAccessResponse_RoundTrip_PreservesCompanies()
        {
            var restored = RoundTrip(new GetCompanyAccessResponse
            {
                Companies =
                [
                    new AccountCompanyAccess { CompanyId = "hq", CompanyName = "Head", IsHeadCompany = true, Granted = true, Enabled = true },
                    new AccountCompanyAccess { CompanyId = "a", CompanyName = "Branch", Granted = true },
                ],
            });

            Assert.Equal([("hq", "Head", true, true, true), ("a", "Branch", false, true, false)],
                restored.Companies.Select(item => (item.CompanyId, item.CompanyName, item.IsHeadCompany, item.Granted, item.Enabled)));
        }

        [Fact]
        [DisplayName("GetGroupAccountsResponse round-trips every member of its accounts, the role names included")]
        public void GetGroupAccountsResponse_RoundTrip_PreservesAccounts()
        {
            var account = new GroupAccountSummary { RowId = Guid.NewGuid(), UserId = "jeff", UserName = "Jeff", RoleNames = ["Accounting", "Sales"], AccountEnabled = true };

            var restored = Assert.Single(RoundTrip(new GetGroupAccountsResponse { Accounts = [account] }).Accounts);

            Assert.Equal((account.RowId, "jeff", "Jeff", true, false),
                (restored.RowId, restored.UserId, restored.UserName, restored.AccountEnabled, restored.Enabled));
            Assert.Equal(["Accounting", "Sales"], restored.RoleNames);
        }

        [Fact]
        [DisplayName("The messages with default values round-trip to empty collections")]
        public void DefaultValues_RoundTrip()
        {
            var change = RoundTrip(new SetCompanyAccessRequest());
            Assert.Empty(change.AddedCompanyIds);
            Assert.Empty(change.RemovedCompanyIds);
            Assert.Empty(RoundTrip(new GetCompanyAccessResponse()).Companies);
            Assert.Empty(RoundTrip(new GetGroupAccountsResponse()).Accounts);
            Assert.False(RoundTrip(new SetGroupAccountEnabledRequest()).Enabled);
        }
    }
}
