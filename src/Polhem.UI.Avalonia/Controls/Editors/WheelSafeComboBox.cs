using Avalonia.Controls;
using Avalonia.Input;

namespace Polhem.UI.Avalonia.Controls.Editors
{
    /// <summary>
    /// A combo box whose selection the mouse wheel does not change while it is closed.
    /// </summary>
    /// <remarks>
    /// Choosing a value leaves the focus in the box, and <see cref="ComboBox"/> then moves its selection when the wheel turns
    /// over it, so scrolling the page would change the chosen value unnoticed. <see cref="DropDownEdit"/> does the same for
    /// itself, because a public class cannot derive from this one.
    /// </remarks>
    internal sealed class WheelSafeComboBox : ComboBox
    {
        /// <inheritdoc/>
        protected override Type StyleKeyOverride => typeof(ComboBox);

        /// <inheritdoc/>
        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            // Left unhandled while closed, so what is around the box still scrolls.
            if (IsDropDownOpen) { base.OnPointerWheelChanged(e); }
        }
    }
}
