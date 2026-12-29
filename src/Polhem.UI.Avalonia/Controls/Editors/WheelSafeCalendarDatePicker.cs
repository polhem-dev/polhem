using Avalonia.Controls;
using Avalonia.Input;

namespace Polhem.UI.Avalonia.Controls.Editors
{
    /// <summary>
    /// A calendar date picker whose date the mouse wheel does not change.
    /// </summary>
    /// <remarks>
    /// <see cref="CalendarDatePicker"/> moves its date by a day when the wheel turns over it, even without the focus, so
    /// scrolling the page past it would change the date unnoticed.
    /// </remarks>
    internal sealed class WheelSafeCalendarDatePicker : CalendarDatePicker
    {
        /// <inheritdoc/>
        protected override Type StyleKeyOverride => typeof(CalendarDatePicker);

        /// <inheritdoc/>
        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            // Changing the date is all the base does. Left unhandled, so what is around the box still scrolls.
        }
    }
}
