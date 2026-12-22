using Microsoft.AspNetCore.Components;
using Polhem.UI.Core.Operators;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The operator console's audit records: a table on a wide screen, cards on a narrow one. A row of an anomaly opens
    /// the complete error, the SQL template and the threshold under it.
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
