using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using MudBlazor;
using Polhem.Web.Blazor.BehaviorTests;
using Polhem.Web.Blazor.Mud.Components;
using Polhem.Web.Blazor.Mud.DependencyInjection;

namespace Polhem.Web.Blazor.Mud.UnitTests
{
    /// <summary>
    /// Runs the shared behaviors of the account form on the MudBlazor form page.
    /// </summary>
    public class MudAccountFormBehaviorTests : AccountFormBehaviorTests
    {
        private IRenderedComponent<MudDialogProvider> _dialogs = default!;

        /// <summary>
        /// Initializes a new instance of <see cref="MudAccountFormBehaviorTests"/>.
        /// </summary>
        public MudAccountFormBehaviorTests()
        {
            Services.AddPolhemMud();
            JSInterop.Mode = JSRuntimeMode.Loose;
        }

        /// <inheritdoc />
        protected override void OnServicesRegistered()
        {
            Render<MudPopoverProvider>();
            _dialogs = Render<MudDialogProvider>();
        }

        /// <inheritdoc />
        protected override Type PageType => typeof(FormPage);

        /// <inheritdoc />
        protected override IReadOnlyList<IElement> FindInDialogs(IRenderedComponent<ContainerFragment> cut, string selector)
            => _dialogs.FindAll(selector);
    }
}
