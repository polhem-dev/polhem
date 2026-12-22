using Microsoft.AspNetCore.Components;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The deployment operator's page. Place it on a page of the application routed at <see cref="Route"/>; the
    /// <see cref="ShellLayoutBase"/> draws the operator sign-in there until an operator has signed in.
    /// </summary>
    /// <remarks>
    /// The operator console has no pages yet, so it shows a note saying so.
    /// <code>
    /// @attribute [Route(PolhemShellOperatorHome.Route)]
    /// &lt;PolhemShellOperatorHome /&gt;
    /// </code>
    /// </remarks>
    public sealed partial class PolhemShellOperatorHome : ComponentBase
    {
        /// <summary>The route of the operator page.</summary>
        public const string Route = "/operator/sign-in";
    }
}
