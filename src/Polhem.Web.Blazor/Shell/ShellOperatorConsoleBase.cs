using Microsoft.AspNetCore.Components;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the shell's deployment operator console, which a UI package draws: tabs for the companies, the API
    /// keys, the audit log of every company and the operator's password.
    /// </summary>
    /// <remarks>
    /// It opens no form and has no company choice: an operator session belongs to no company, and the server refuses it
    /// a company's data (ADR-071 decision 10).
    /// </remarks>
    public abstract class ShellOperatorConsoleBase : ComponentBase
    {
        /// <summary>Gets the pages and their captions, in the order of the tabs.</summary>
        internal static IEnumerable<(ShellOperatorPage Page, string Caption)> Pages =>
        [
            (ShellOperatorPage.Companies, PolhemShellText.Get(PolhemShellText.OperatorCompanies)),
            (ShellOperatorPage.ApiKeys, PolhemShellText.Get(PolhemShellText.OperatorApiKeys)),
            (ShellOperatorPage.AuditLog, PolhemShellText.Get(PolhemShellText.OperatorAuditLog)),
            (ShellOperatorPage.ChangePassword, PolhemShellText.Get(PolhemShellText.OperatorChangePassword)),
        ];

        [CascadingParameter]
        private ShellLayoutBase? Layout { get; set; }

        /// <summary>Gets the page shown.</summary>
        internal ShellOperatorPage Page { get; private set; }

        /// <summary>Gets whether the screen is narrow, where the lists are drawn as cards.</summary>
        internal bool IsNarrow { get; private set; }

        /// <summary>Shows a page.</summary>
        /// <param name="page">The page.</param>
        internal void Show(ShellOperatorPage page)
        {
            if (!IsPageHeld) { Page = page; }
        }

        /// <summary>Gets whether the page is changing something on the server, so neither the tabs nor signing out can be used.</summary>
        internal bool IsPageHeld { get; private set; }

        /// <summary>Keeps the page on the screen, or lets it go.</summary>
        /// <param name="held">Whether the page is changing something on the server.</param>
        internal void HoldPage(bool held)
        {
            IsPageHeld = held;
            Layout?.HoldOperator(held);
            StateHasChanged();
        }

        /// <summary>Follows a change of width.</summary>
        /// <param name="compact">Whether the screen is now narrow.</param>
        internal void OnCompactChanged(bool compact) => IsNarrow = compact;
    }
}
