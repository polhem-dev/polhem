using Avalonia.Controls;
using Avalonia.Input;

namespace Polhem.UI.Avalonia.Shell.Views
{
    /// <summary>
    /// A combo box whose selection the mouse wheel does not change while it is closed.
    /// </summary>
    /// <remarks>
    /// Choosing a value leaves the focus in the box, and <see cref="ComboBox"/> then moves its selection when the wheel turns
    /// over it. In the operator console that would name another tenant than the one chosen.
    /// </remarks>
    internal sealed class OperatorComboBox : ComboBox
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
