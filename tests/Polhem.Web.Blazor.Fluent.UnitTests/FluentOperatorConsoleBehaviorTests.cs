using Bunit;
using Bunit.Rendering;
using Polhem.Web.Blazor.BehaviorTests;
using Polhem.Web.Blazor.Fluent.DependencyInjection;
using Polhem.Web.Blazor.Fluent.Shell;

namespace Polhem.Web.Blazor.Fluent.UnitTests
{
    /// <summary>
    /// Runs the shared operator console behaviors on the Fluent UI shell.
    /// </summary>
    public class FluentOperatorConsoleBehaviorTests : OperatorConsoleBehaviorTests
    {
        /// <summary>
        /// Initializes a new instance of <see cref="FluentOperatorConsoleBehaviorTests"/>.
        /// </summary>
        public FluentOperatorConsoleBehaviorTests()
        {
            Services.AddPolhemFluent();
            JSInterop.Mode = JSRuntimeMode.Loose;
        }

        /// <inheritdoc />
        protected override Type LayoutType => typeof(PolhemShellLayout);

        /// <inheritdoc />
        protected override Task ChooseAsync(IRenderedComponent<ContainerFragment> cut, string cssClass, string value)
            => cut.Find($".{cssClass} select").ChangeAsync(new() { Value = value });
    }
}
