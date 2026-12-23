using System.ComponentModel;
using System.Data;
using Polhem.Definition;
using Polhem.Definition.Language;
using Polhem.Definition.Layouts;
using Polhem.Definition.Settings;
using Polhem.UI.Core.Accounts;

namespace Polhem.UI.Core.UnitTests.Accounts
{
    /// <summary>
    /// What the front ends do on the form of the login accounts, and leave alone on every other form.
    /// </summary>
    public class AccountFormRulesTests
    {
        private static readonly Guid s_ownId = Guid.NewGuid();
        private static readonly UserIdentity s_identity = new(s_ownId, Guid.Empty);

        private static DataRow Account(Guid rowId, string id = "amy", string? name = "Amy Chen")
        {
            var table = new DataTable(SysProgIds.User);
            table.Columns.Add(SysFields.RowId, typeof(Guid));
            table.Columns.Add(SysFields.Id, typeof(string));
            table.Columns.Add(SysFields.Name, typeof(string));
            return table.Rows.Add(rowId, id, name);
        }

        private static FormLayout Layout(bool enabledReadOnly = false)
        {
            var layout = new FormLayout();
            var section = new LayoutSection();
            section.Fields!.Add(new LayoutField { FieldName = SysFields.Name });
            section.Fields.Add(new LayoutField { FieldName = "enabled", ReadOnly = enabledReadOnly });
            layout.Sections!.Add(section);
            return layout;
        }

        [Theory]
        [InlineData("User", PermissionActions.Delete, false)]
        [InlineData("user", PermissionActions.Delete, false)]
        [InlineData("User", PermissionActions.Update, true)]
        [InlineData("Employee", PermissionActions.Delete, true)]
        [InlineData(null, PermissionActions.Delete, true)]
        [DisplayName("Only the account form has no Delete")]
        public void Offers_ReturnsWhetherFormHasCommand(string? progId, PermissionActions action, bool expected)
            => Assert.Equal(expected, AccountFormRules.Offers(progId, action));

        [Fact]
        [DisplayName("An account is described by its login id and name, without the parts that are missing")]
        public void Describe_ReturnsIdAndName()
        {
            Assert.Equal("amy Amy Chen", AccountFormRules.Describe(Account(Guid.NewGuid())));
            Assert.Equal("amy", AccountFormRules.Describe(Account(Guid.NewGuid(), name: null)));
            Assert.Equal(string.Empty, AccountFormRules.Describe(null));
            Assert.Equal(string.Empty, AccountFormRules.Describe(new DataTable().Rows.Add()));
        }

        [Fact]
        [DisplayName("The user's own account locks Enabled, and showing another account or a new one unlocks it")]
        public void LockOwn_FollowsRecord()
        {
            var layout = Layout();
            var enabled = layout.Sections![0].Fields![1];
            var fields = AccountFormRules.FindOwnLockedFields(SysProgIds.User, layout);

            AccountFormRules.LockOwn(fields, Account(s_ownId), s_identity);
            Assert.True(enabled.ReadOnly);
            Assert.False(layout.Sections[0].Fields![0].ReadOnly);

            AccountFormRules.LockOwn(fields, Account(Guid.NewGuid()), s_identity);
            Assert.False(enabled.ReadOnly);
        }

        [Fact]
        [DisplayName("A field the layout makes read-only stays read-only for every account")]
        public void LockOwn_ReadOnlyInLayout_StaysReadOnly()
        {
            var layout = Layout(enabledReadOnly: true);
            var fields = AccountFormRules.FindOwnLockedFields(SysProgIds.User, layout);

            AccountFormRules.LockOwn(fields, Account(Guid.NewGuid()), s_identity);

            Assert.True(layout.Sections![0].Fields![1].ReadOnly);
        }

        [Fact]
        [DisplayName("Another form's enabled field is never locked")]
        public void FindOwnLockedFields_OtherForm_ReturnsNone()
            => Assert.Empty(AccountFormRules.FindOwnLockedFields("Product", Layout()));

        [Theory]
        [InlineData(null, "new-pass", "new-pass", null)]
        [InlineData("old", "new-pass", "new-pass", null)]
        [InlineData("", "new-pass", "new-pass", PolhemUIText.CurrentPasswordRequired)]
        [InlineData(null, "", "", PolhemUIText.NewPasswordRequired)]
        [InlineData(null, "new-pass", "New-pass", PolhemUIText.NewPasswordMismatch)]
        [DisplayName("CheckPasswords names what is missing or differs, and accepts the rest")]
        public void CheckPasswords_ReturnsProblem(string? current, string newPassword, string confirmation, string? expected)
            => Assert.Equal(expected, AccountFormRules.CheckPasswords(current, newPassword, confirmation));
    }
}
