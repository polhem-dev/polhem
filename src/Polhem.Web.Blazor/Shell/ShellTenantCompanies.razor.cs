using Microsoft.AspNetCore.Components;
using Polhem.Definition.Identity;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The companies of the tenant chosen in a dialog of the operator console, so the operator can check that it is the
    /// right customer.
    /// </summary>
    public sealed partial class ShellTenantCompanies : ComponentBase
    {
        /// <summary>Gets or sets the tenant's companies.</summary>
        [Parameter]
        [EditorRequired]
        public IReadOnlyList<CompanySummary> Companies { get; set; } = [];
    }
}
