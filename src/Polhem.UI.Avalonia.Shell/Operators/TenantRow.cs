using System.Globalization;
using Polhem.Definition.Identity;
using Polhem.UI.Avalonia.Shell.Localization;

namespace Polhem.UI.Avalonia.Shell.Operators
{
    /// <summary>A tenant as the operator console lists it.</summary>
    /// <param name="tenant">The tenant.</param>
    internal sealed class TenantRow(TenantSummary tenant)
    {
        /// <summary>Gets the tenant.</summary>
        public TenantSummary Tenant { get; } = tenant;

        /// <summary>Gets whether the tenant has a head company.</summary>
        public bool IsGroup => !string.IsNullOrEmpty(Tenant.HeadCompanyId);

        /// <summary>Gets whether the tenant has no head company.</summary>
        public bool IsNoGroup => !IsGroup;

        /// <summary>Gets how many companies the tenant has.</summary>
        public string CompanyCountText => Tenant.CompanyCount.ToString(CultureInfo.CurrentCulture);

        /// <summary>Gets the head company, or the text of having none.</summary>
        public string HeadText { get; } = string.IsNullOrEmpty(tenant.HeadCompanyId) ? ShellLocalizer.Current["Operator_HeadNone"] : tenant.HeadCompanyId;
    }
}
