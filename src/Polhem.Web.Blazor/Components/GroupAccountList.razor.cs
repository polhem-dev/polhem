using Microsoft.AspNetCore.Components;
using Polhem.Definition.Identity;

namespace Polhem.Web.Blazor.Components
{
    /// <summary>
    /// The list of <see cref="GroupAccountsPageBase"/>: a table on a wide screen, cards on a narrow one. The UI package
    /// passes the button of a row.
    /// </summary>
    public sealed partial class GroupAccountList : ComponentBase
    {
        /// <summary>Gets or sets the page the list belongs to.</summary>
        [Parameter]
        [EditorRequired]
        public GroupAccountsPageBase Page { get; set; } = default!;

        /// <summary>Gets or sets the button of a row, drawn when the user may turn an account's access on or off.</summary>
        [Parameter]
        [EditorRequired]
        public RenderFragment<GroupAccountSummary> Actions { get; set; } = default!;
    }
}
