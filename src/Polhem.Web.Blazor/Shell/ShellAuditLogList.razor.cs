using Microsoft.AspNetCore.Components;
using Polhem.UI.Core.Operators;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The operator console's audit records: a table on a wide screen, cards on a narrow one. A sign-in opens its
    /// source and the reason it was refused under it; an anomaly opens the complete error, the SQL template and the
    /// threshold.
    /// </summary>
    public sealed partial class ShellAuditLogList : ComponentBase
    {
        private AuditLogEntry? _open;

        /// <summary>Gets or sets the page the list belongs to.</summary>
        [Parameter]
        [EditorRequired]
        public ShellAuditLogBase Page { get; set; } = default!;
    }
}
