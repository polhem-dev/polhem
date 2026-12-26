using Polhem.Definition.Identity;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// A company as the operator console lists it.
    /// </summary>
    public sealed class ShellCompanyRow
    {
        internal ShellCompanyRow(CompanySummary company)
        {
            Company = company;
        }

        internal CompanySummary Company { get; }

        /// <summary>Gets whether the company can be enabled or disabled; the head company of a group stays enabled.</summary>
        internal bool CanToggle => !Company.IsHeadCompany;

        internal string StatusText
            => PolhemShellText.Get(Company.Enabled ? PolhemShellText.OperatorKeyEnabled : PolhemShellText.OperatorKeyDisabled);

        internal string ToggleText
            => PolhemShellText.Get(Company.Enabled ? PolhemShellText.OperatorKeyDisable : PolhemShellText.OperatorKeyEnable);
    }
}
