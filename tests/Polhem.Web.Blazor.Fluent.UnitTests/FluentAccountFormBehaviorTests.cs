using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Polhem.Web.Blazor.BehaviorTests;
using Polhem.Web.Blazor.Fluent.Components;
using Polhem.Web.Blazor.Fluent.DependencyInjection;

namespace Polhem.Web.Blazor.Fluent.UnitTests
{
    /// <summary>
    /// Runs the shared behaviors of the account form on the Fluent UI form page.
    /// </summary>
    public class FluentAccountFormBehaviorTests : AccountFormBehaviorTests
    {
        /// <summary>
        /// Initializes a new instance of <see cref="FluentAccountFormBehaviorTests"/>.
        /// </summary>
        public FluentAccountFormBehaviorTests()
        {
            Services.AddPolhemFluent();
            JSInterop.Mode = JSRuntimeMode.Loose;
        }

        /// <inheritdoc />
        protected override Type PageType => typeof(FormPage);

        /// <inheritdoc />
        protected override IReadOnlyList<IElement> FindInDialogs(IRenderedComponent<ContainerFragment> cut, string selector)
            => cut.FindAll(selector);
    }
}
