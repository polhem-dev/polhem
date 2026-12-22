using Polhem.Web.Blazor.BrowserTests;

namespace Polhem.Web.Blazor.Mud.BrowserTests
{
    /// <summary>
    /// Runs the shared operator console tests on the MudBlazor UI package.
    /// </summary>
    public class MudOperatorConsoleTests : OperatorConsoleTests, IClassFixture<MudShellFixture>
    {
        /// <summary>
        /// Initializes a new instance of <see cref="MudOperatorConsoleTests"/>.
        /// </summary>
        /// <param name="fixture">The site and the browser.</param>
        public MudOperatorConsoleTests(MudShellFixture fixture) : base(fixture, fixture.OperatorBackend)
        {
        }
    }
}
