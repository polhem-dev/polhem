using Microsoft.AspNetCore.Components;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The list of external identities linked to the operator's account: a table on a wide screen, cards on a narrow one. The UI package
    /// passes the buttons of a row.
    /// </summary>
    public sealed partial class ShellOperatorIdentityList : ComponentBase
    {
        /// <summary>Gets or sets the page the list belongs to.</summary>
        [Parameter]
        [EditorRequired]
        public ShellOperatorIdentitiesBase Page { get; set; } = default!;

        /// <summary>Gets or sets the buttons of a row.</summary>
        [Parameter]
        [EditorRequired]
        public RenderFragment<ShellOperatorIdentityRow> Actions { get; set; } = default!;
    }
}
