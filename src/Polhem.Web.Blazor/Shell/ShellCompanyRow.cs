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

        internal string StatusText
            => PolhemShellText.Get(Company.Enabled ? PolhemShellText.OperatorKeyEnabled : PolhemShellText.OperatorKeyDisabled);

        internal string ToggleText
            => PolhemShellText.Get(Company.Enabled ? PolhemShellText.OperatorKeyDisable : PolhemShellText.OperatorKeyEnable);
    }
}
