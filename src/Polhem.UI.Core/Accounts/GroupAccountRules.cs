using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Settings;

namespace Polhem.UI.Core.Accounts
{
    /// <summary>
    /// The page on which a company of a group manages the head company's accounts that may enter it: where the shells put
    /// it, and what it says about an account.
    /// </summary>
    /// <remarks>The rules shape the screen only. The server checks each of them again.</remarks>
    internal static class GroupAccountRules
    {
        /// <summary>
        /// The id under which a shell opens the page, where it opens a form by its program id. The page has no program id
        /// of its own: it calls the actions of the account form.
        /// </summary>
        public const string PageId = "User-GroupAccounts";

        /// <summary>Returns whether an id names the page.</summary>
        /// <param name="progId">The id a shell opens.</param>
        public static bool IsPage(string? progId) => string.Equals(progId, PageId, StringComparison.OrdinalIgnoreCase);

        /// <summary>Returns whether the user's menu has the page.</summary>
        /// <param name="isGroupDeployment">Whether the companies of the deployment form a group.</param>
        /// <param name="context">The user's context, or <c>null</c>.</param>
        public static bool IsOffered(bool isGroupDeployment, IUserContext? context)
            => isGroupDeployment && context?.Company is { IsHeadCompany: false } && Can(context, PermissionActions.Read);

        /// <summary>Returns whether the user may turn an account's access on or off.</summary>
        /// <param name="context">The user's context, or <c>null</c>.</param>
        public static bool CanToggle(IUserContext? context) => Can(context, PermissionActions.Update);

        /// <summary>Adds the page to a menu, after the form of the login accounts it belongs to.</summary>
        /// <typeparam name="TRow">The shell's row type.</typeparam>
        /// <param name="rows">The menu's rows.</param>
        /// <param name="progId">Returns the program id a row opens.</param>
        /// <param name="create">Builds the page's row.</param>
        /// <returns>The rows; unchanged when the menu has no form of the login accounts.</returns>
        public static IReadOnlyList<TRow> AddToMenu<TRow>(IReadOnlyList<TRow> rows, Func<TRow, string?> progId, Func<TRow> create)
        {
            var index = rows.TakeWhile(row => !AccountFormRules.IsAccountForm(progId(row))).Count();
            return index == rows.Count ? rows : [.. rows.Take(index + 1), create(), .. rows.Skip(index + 1)];
        }

        /// <summary>Returns the <see cref="PolhemUIText"/> key of an account's status.</summary>
        /// <param name="account">The account.</param>
        public static string StatusKey(GroupAccountSummary account) => account switch
        {
            { Enabled: false } => PolhemUIText.GroupAccountDisabled,
            { AccountEnabled: false } => PolhemUIText.GroupAccountDisabledByHead,
            _ => PolhemUIText.CompanyAccessGranted,
        };

        /// <summary>Returns the <see cref="PolhemUIText"/> key of the command that turns an account's access on or off.</summary>
        /// <param name="account">The account.</param>
        public static string ToggleKey(GroupAccountSummary account)
            => account.Enabled ? PolhemUIText.GroupAccountDisable : PolhemUIText.GroupAccountEnable;

        /// <summary>Returns the company the page is about, to show beside its title.</summary>
        /// <param name="company">The company, or <c>null</c>.</param>
        public static string Describe(CompanyInfo? company)
            => company is null ? string.Empty : $"{company.CompanyName} ({company.CompanyId})";

        private static bool Can(IUserContext? context, PermissionActions action)
            => context?.ProgramCapabilities is not { } granted
                || (granted.TryGetValue(SysProgIds.User, out var actions) && actions.HasFlag(action));
    }
}
