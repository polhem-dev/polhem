using Microsoft.AspNetCore.Components;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The operator console's list of companies: a table on a wide screen, cards on a narrow one. The UI package passes
    /// the buttons of a row.
    /// </summary>
    public sealed partial class ShellCompanyList : ComponentBase
    {
        /// <summary>Gets or sets the page the list belongs to.</summary>
        [Parameter]
        [EditorRequired]
        public ShellCompaniesBase Page { get; set; } = default!;

        /// <summary>Gets or sets the buttons of a row.</summary>
        [Parameter]
        [EditorRequired]
        public RenderFragment<ShellCompanyRow> Actions { get; set; } = default!;
    }
}
