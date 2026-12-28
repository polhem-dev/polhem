using System.Globalization;
using Polhem.Definition.Identity;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// A tenant as the operator console lists it.
    /// </summary>
    public sealed class ShellTenantRow
    {
        internal ShellTenantRow(TenantSummary tenant)
        {
            Tenant = tenant;
        }

        internal TenantSummary Tenant { get; }

        internal bool IsGroup => !string.IsNullOrEmpty(Tenant.HeadCompanyId);

        internal string CompanyCountText => Tenant.CompanyCount.ToString(CultureInfo.CurrentCulture);

        internal string HeadText => IsGroup ? Tenant.HeadCompanyId : PolhemShellText.Get(PolhemShellText.OperatorHeadNone);
    }
}
