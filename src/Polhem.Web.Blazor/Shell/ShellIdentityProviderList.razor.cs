using Microsoft.AspNetCore.Components;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The operator console's list of identity providers: a table on a wide screen, cards on a narrow one. The UI package
    /// passes the buttons of a row.
    /// </summary>
    public sealed partial class ShellIdentityProviderList : ComponentBase
    {
        /// <summary>Gets or sets the page the list belongs to.</summary>
        [Parameter]
        [EditorRequired]
        public ShellIdentityProvidersBase Page { get; set; } = default!;

        /// <summary>Gets or sets the buttons of a row.</summary>
        [Parameter]
        [EditorRequired]
        public RenderFragment<ShellIdentityProviderRow> Actions { get; set; } = default!;
    }
}
