using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Polhem.UI.Avalonia.Controls.Editors
{
    /// <summary>
    /// A number box whose value the mouse wheel does not change.
    /// </summary>
    /// <remarks>
    /// <see cref="NumericUpDown"/> steps its value when the wheel turns over it while it has the focus, so scrolling the page
    /// after typing a number would change it unnoticed. The spinner buttons still step it.
    /// </remarks>
    internal sealed class WheelSafeNumericUpDown : NumericUpDown
    {
        /// <summary>
        /// Initializes a new instance of <see cref="WheelSafeNumericUpDown"/>.
        /// </summary>
        public WheelSafeNumericUpDown()
        {
            // The spinner in the template marks the wheel as handled whether or not the value changes, so it is handed on
            // here for what is around the box to scroll.
            AddHandler(PointerWheelChangedEvent, (_, e) => e.Handled = false, RoutingStrategies.Bubble, handledEventsToo: true);
        }

        /// <inheritdoc/>
        protected override Type StyleKeyOverride => typeof(NumericUpDown);

        /// <inheritdoc/>
        protected override void OnSpin(SpinEventArgs e)
        {
            if (!e.UsingMouseWheel) { base.OnSpin(e); }
        }
    }
}
