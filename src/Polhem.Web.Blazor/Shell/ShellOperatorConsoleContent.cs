using Microsoft.AspNetCore.Components;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The operator console as a UI package draws it, which its layout cascades to the operator page. The page lives in
    /// this assembly, below every UI package, so it cannot name the component itself.
    /// </summary>
    /// <param name="Content">The console.</param>
    internal sealed record ShellOperatorConsoleContent(RenderFragment Content);
}
