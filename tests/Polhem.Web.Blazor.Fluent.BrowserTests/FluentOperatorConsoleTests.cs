using Polhem.Web.Blazor.BrowserTests;

namespace Polhem.Web.Blazor.Fluent.BrowserTests
{
    /// <summary>
    /// Runs the shared operator console tests on the Fluent UI UI package.
    /// </summary>
    public class FluentOperatorConsoleTests : OperatorConsoleTests, IClassFixture<FluentShellFixture>
    {
        /// <summary>
        /// Initializes a new instance of <see cref="FluentOperatorConsoleTests"/>.
        /// </summary>
        /// <param name="fixture">The site and the browser.</param>
        public FluentOperatorConsoleTests(FluentShellFixture fixture) : base(fixture, fixture.OperatorBackend)
        {
        }
    }
}
