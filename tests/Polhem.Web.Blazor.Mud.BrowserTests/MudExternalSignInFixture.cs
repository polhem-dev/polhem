using Polhem.Web.Blazor.BehaviorTests;
using Polhem.Web.Blazor.BrowserTests;
using Polhem.Web.Blazor.Server.DependencyInjection;

namespace Polhem.Web.Blazor.Mud.BrowserTests
{
    /// <summary>
    /// The test site with the shell registered as an application registers it, whose sign-in page can send the browser to a
    /// <see cref="FakeIdentityProvider"/>.
    /// </summary>
    public sealed class MudExternalSignInFixture : MudSiteFixture
    {
        /// <summary>Gets the shell's backend.</summary>
        public ShellTestBackend ShellBackend { get; } = new();

        /// <summary>Gets the provider.</summary>
        public FakeIdentityProvider Provider { get; } = new();

        /// <summary>
        /// Initializes a new instance of <see cref="MudExternalSignInFixture"/>.
        /// </summary>
        public MudExternalSignInFixture() => _ = new OperatorConsoleTestBackend(ShellBackend);

        /// <inheritdoc />
        protected override void RegisterBackend(IServiceCollection services)
        {
            ShellBackend.Register(services);
            services.AddPolhemShell(shell => shell.AppTitle = "Acme App");
        }

        /// <inheritdoc />
        protected override void MapSite(WebApplication app)
        {
            Provider.Map(app);
            base.MapSite(app);
        }
    }
}
