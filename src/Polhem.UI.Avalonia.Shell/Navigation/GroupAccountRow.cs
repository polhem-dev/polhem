using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.UI.Core.Accounts;

namespace Polhem.UI.Avalonia.Shell.Navigation
{
    /// <summary>An account of the head company as the group accounts page lists it.</summary>
    internal sealed class GroupAccountRow(GroupAccountSummary account, bool canToggle)
    {
        /// <summary>Gets the account.</summary>
        public GroupAccountSummary Account { get; } = account;

        /// <summary>Gets whether the user may turn the account's access on or off.</summary>
        public bool CanToggle { get; } = canToggle;

        /// <summary>Gets whether the account has no role in the company, so it can enter but do nothing.</summary>
        public bool HasNoRoles => Account.RoleNames.Length == 0;

        /// <summary>Gets the account's roles in the company.</summary>
        public string RolesText => HasNoRoles
            ? UIText.Get(PolhemUIText.GroupAccountNoRoles)
            : string.Join(UIText.Get(PolhemUIText.CriteriaValueSeparator), Account.RoleNames);

        /// <summary>Gets whether the account can enter the company.</summary>
        public bool CanEnter => Account is { Enabled: true, AccountEnabled: true };

        /// <summary>Gets the account's status.</summary>
        public string StatusText => UIText.Get(GroupAccountRules.StatusKey(Account));

        /// <summary>Gets the caption of the command that turns the account's access on or off.</summary>
        public string ToggleText => UIText.Get(GroupAccountRules.ToggleKey(Account));

        /// <summary>Gets the accessible name of that command, which tells it from the others.</summary>
        public string ToggleName => $"{ToggleText} {Account.UserId}";
    }
}
