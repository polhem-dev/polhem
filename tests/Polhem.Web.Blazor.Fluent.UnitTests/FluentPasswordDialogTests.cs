using System.ComponentModel;
using Bunit;
using Polhem.Web.Blazor.Fluent.Components;
using Polhem.Web.Blazor.Fluent.DependencyInjection;

namespace Polhem.Web.Blazor.Fluent.UnitTests
{
    /// <summary>
    /// What only the Fluent UI password dialog has to handle: a browser can close its native dialog by itself.
    /// </summary>
    public class FluentPasswordDialogTests : BunitContext
    {
        /// <summary>
        /// Initializes a new instance of <see cref="FluentPasswordDialogTests"/>.
        /// </summary>
        public FluentPasswordDialogTests()
        {
            Services.AddPolhemFluent();
            JSInterop.Mode = JSRuntimeMode.Loose;
        }

        [Fact]
        [DisplayName("A dialog the browser closed by itself reports a cancel, so the host can open it again")]
        public async Task NativeClose_InvokesOnCancelled()
        {
            var cancelled = 0;
            var cut = Render<PasswordDialog>(parameters => parameters
                .Add(p => p.Submit, (_, _) => Task.CompletedTask)
                .Add(p => p.OnCancelled, () => cancelled++));

            await cut.InvokeAsync(() => cut.FindComponent<PolhemDialog>().Instance.Dismissed.InvokeAsync());

            Assert.Equal(1, cancelled);
        }
    }
}
