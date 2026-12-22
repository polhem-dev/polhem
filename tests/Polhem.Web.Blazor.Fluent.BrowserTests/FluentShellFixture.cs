using Polhem.Web.Blazor.BehaviorTests;

namespace Polhem.Web.Blazor.Fluent.BrowserTests
{
    /// <summary>
    /// The test site with the shell's services and backend.
    /// </summary>
    public sealed class FluentShellFixture : FluentSiteFixture
    {
        /// <summary>Gets the shell's backend.</summary>
        public ShellTestBackend ShellBackend { get; } = new();

        /// <summary>Gets what the operator console asks.</summary>
        public OperatorConsoleTestBackend OperatorBackend { get; }

        /// <summary>
        /// Initializes a new instance of <see cref="FluentShellFixture"/>.
        /// </summary>
        public FluentShellFixture() => OperatorBackend = new OperatorConsoleTestBackend(ShellBackend);

        /// <inheritdoc />
        protected override void RegisterBackend(IServiceCollection services) => ShellBackend.Register(services);
    }
}
