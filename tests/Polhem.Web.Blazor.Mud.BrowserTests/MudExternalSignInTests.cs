using Polhem.Web.Blazor.BrowserTests;

namespace Polhem.Web.Blazor.Mud.BrowserTests
{
    /// <summary>
    /// Runs the shared external sign-in tests on the MudBlazor UI package.
    /// </summary>
    public class MudExternalSignInTests : ExternalSignInTests, IClassFixture<MudExternalSignInFixture>
    {
        /// <summary>
        /// Initializes a new instance of <see cref="MudExternalSignInTests"/>.
        /// </summary>
        /// <param name="fixture">The site and the browser.</param>
        public MudExternalSignInTests(MudExternalSignInFixture fixture) : base(fixture, fixture.ShellBackend, fixture.Provider)
        {
        }
    }
}
