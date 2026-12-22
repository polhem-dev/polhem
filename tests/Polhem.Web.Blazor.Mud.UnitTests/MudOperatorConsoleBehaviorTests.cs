using Bunit;
using Bunit.Rendering;
using MudBlazor;
using Polhem.Web.Blazor.BehaviorTests;
using Polhem.Web.Blazor.Mud.DependencyInjection;
using Polhem.Web.Blazor.Mud.Shell;

namespace Polhem.Web.Blazor.Mud.UnitTests
{
    /// <summary>
    /// Runs the shared operator console behaviors on the MudBlazor shell.
    /// </summary>
    public class MudOperatorConsoleBehaviorTests : OperatorConsoleBehaviorTests
    {
        /// <summary>
        /// Initializes a new instance of <see cref="MudOperatorConsoleBehaviorTests"/>.
        /// </summary>
        public MudOperatorConsoleBehaviorTests()
        {
            Services.AddPolhemMud();
            JSInterop.Mode = JSRuntimeMode.Loose;
        }

        /// <inheritdoc />
        protected override Type LayoutType => typeof(PolhemShellLayout);

        /// <inheritdoc />
        protected override Task ChooseAsync(IRenderedComponent<ContainerFragment> cut, string cssClass, string value)
        {
            var select = cut.FindComponents<MudSelect<string>>()
                .Single(s => s.Instance.Class!.Contains(cssClass, StringComparison.Ordinal));
            return cut.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync(value));
        }
    }
}
