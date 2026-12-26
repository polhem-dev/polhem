using System.ComponentModel;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Settings;
using Polhem.UI.Core.Accounts;

namespace Polhem.UI.Core.UnitTests.Accounts
{
    /// <summary>
    /// Where the page of the head company's accounts appears, and what it says about an account.
    /// </summary>
    public class GroupAccountRulesTests
    {
        private sealed class Context(CompanyInfo? company, PermissionActions? granted) : IUserContext
        {
            public UserInfo? User => null;

            public IReadOnlyDictionary<string, PermissionActions>? Capabilities => null;

            public IReadOnlyDictionary<string, PermissionActions>? ProgramCapabilities
                => granted is { } actions ? new Dictionary<string, PermissionActions> { [SysProgIds.User] = actions } : null;

            public CompanyInfo? Company => company;

            public string DefaultLanguage => string.Empty;
        }

        [Theory]
        [InlineData(true, false, PermissionActions.Read, true)]
        [InlineData(true, false, null, true)]
        [InlineData(true, true, PermissionActions.Read, false)]
        [InlineData(false, false, PermissionActions.Read, false)]
        [InlineData(true, false, PermissionActions.None, false)]
        [DisplayName("The page is offered in another company of a group to a user who may read accounts")]
        public void IsOffered_FollowsCompanyAndPermission(bool isGroup, bool isHead, PermissionActions? granted, bool expected)
            => Assert.Equal(expected, GroupAccountRules.IsOffered(isGroup, new Context(new CompanyInfo { IsHeadCompany = isHead }, granted)));

        [Fact]
        [DisplayName("The page is not offered before a company is entered")]
        public void IsOffered_NoCompany_False()
        {
            Assert.False(GroupAccountRules.IsOffered(true, new Context(null, null)));
            Assert.False(GroupAccountRules.IsOffered(true, null));
        }

        [Fact]
        [DisplayName("The page comes right after the account form, and a menu without that form stays as it is")]
        public void AddToMenu_FollowsAccountForm()
        {
            Assert.Equal(["Order", "User", "page", "Role"], GroupAccountRules.AddToMenu(["Order", "User", "Role"], row => row, () => "page"));
            Assert.Equal(["Order"], GroupAccountRules.AddToMenu(["Order"], row => row, () => "page"));
        }

        [Theory]
        [InlineData(true, true, PolhemUIText.CompanyAccessGranted)]
        [InlineData(true, false, PolhemUIText.GroupAccountDisabledByHead)]
        [InlineData(false, true, PolhemUIText.GroupAccountDisabled)]
        [InlineData(false, false, PolhemUIText.GroupAccountDisabled)]
        [DisplayName("The status says who shut the account out")]
        public void StatusKey_NamesWhoDisabled(bool enabled, bool accountEnabled, string expected)
            => Assert.Equal(expected, GroupAccountRules.StatusKey(new GroupAccountSummary { Enabled = enabled, AccountEnabled = accountEnabled }));
    }
}
