using Polhem.Definition.Identity;
using Polhem.UI.Avalonia.Shell.Localization;

namespace Polhem.UI.Avalonia.Shell.Operators
{
    /// <summary>A company as the operator console lists it.</summary>
    /// <param name="company">The company.</param>
    internal sealed class CompanyRow(CompanySummary company)
    {
        /// <summary>Gets the company.</summary>
        public CompanySummary Company { get; } = company;

        /// <summary>Gets whether the company is disabled.</summary>
        public bool IsDisabled => !Company.Enabled;

        /// <summary>Gets whether the company can be enabled or disabled; the head company of a group stays enabled.</summary>
        public bool CanToggle => !Company.IsHeadCompany;

        /// <summary>Gets whether the company is enabled, as text.</summary>
        public string StatusText { get; } = ShellLocalizer.Current[company.Enabled ? "Operator_KeyEnabled" : "Operator_KeyDisabled"];

        /// <summary>Gets the caption of the button that enables or disables the company.</summary>
        public string ToggleText { get; } = ShellLocalizer.Current[company.Enabled ? "Operator_KeyDisable" : "Operator_KeyEnable"];
    }
}
