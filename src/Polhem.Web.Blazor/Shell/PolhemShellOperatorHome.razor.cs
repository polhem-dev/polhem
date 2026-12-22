using Microsoft.AspNetCore.Components;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The deployment operator's page. Place it on a page of the application routed at <see cref="Route"/>; the
    /// <see cref="ShellLayoutBase"/> draws the operator sign-in there until an operator has signed in, and the page then
    /// shows the operator console of the UI package: the API keys, the audit log of every company and the operator's
    /// password.
    /// </summary>
    /// <remarks>
    /// The console needs an encrypted channel, which a browser (WebAssembly) client does not have, so there the sign-in
    /// screen says so instead of offering to sign in.
    /// <code>
    /// @attribute [Route(PolhemShellOperatorHome.Route)]
    /// &lt;PolhemShellOperatorHome /&gt;
    /// </code>
    /// </remarks>
    public sealed partial class PolhemShellOperatorHome : ComponentBase
    {
        /// <summary>The route of the operator page.</summary>
        public const string Route = "/operator/sign-in";

        [CascadingParameter]
        private ShellOperatorConsoleContent? Console { get; set; }
    }
}
