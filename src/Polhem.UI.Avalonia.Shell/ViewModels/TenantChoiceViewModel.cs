using CommunityToolkit.Mvvm.ComponentModel;
using Polhem.Definition.Identity;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Operators;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>
    /// The choice of a company's tenant, which shows the companies the chosen tenant has, so the operator can check that it
    /// is the right customer.
    /// </summary>
    /// <param name="tenants">The tenants to choose from.</param>
    /// <param name="companies">Every company.</param>
    internal sealed partial class TenantChoiceViewModel(IReadOnlyList<TenantSummary> tenants, IReadOnlyList<CompanySummary> companies) : ObservableObject
    {
        /// <summary>Gets the tenants to choose from.</summary>
        public IReadOnlyList<OperatorChoice> Choices { get; } = OperatorChoice.From(OperatorTenantRules.TenantChoices(tenants));

        /// <summary>Gets or sets the chosen tenant.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(TenantId), nameof(IsChosen), nameof(Caption), nameof(Companies))]
        public partial OperatorChoice? Selected { get; set; }

        /// <summary>Gets the chosen tenant's id, or <c>null</c>.</summary>
        public string? TenantId => Selected?.Value;

        /// <summary>Gets whether a tenant is chosen.</summary>
        public bool IsChosen => Selected is not null;

        /// <summary>Gets the companies the chosen tenant has.</summary>
        public IReadOnlyList<string> Companies => [.. OperatorTenantRules.CompaniesOf(companies, TenantId).Select(Describe)];

        /// <summary>Gets the line above the companies.</summary>
        public string Caption => ShellLocalizer.Current[Companies.Count == 0 ? "Operator_TenantNoCompanies" : "Operator_TenantCompanies"];

        private static string Describe(CompanySummary company)
        {
            var text = OperatorTenantRules.Describe(company.CompanyId, company.CompanyName);
            return company.IsHeadCompany ? ShellLocalizer.Current.Format("Operator_TenantCompanyHead", text) : text;
        }
    }
}
