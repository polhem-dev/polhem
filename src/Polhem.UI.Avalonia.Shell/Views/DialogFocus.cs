using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Polhem.UI.Avalonia.Shell.Views
{
    /// <summary>Moves the focus into a dialog that opens over a page of the operator console.</summary>
    internal static class DialogFocus
    {
        /// <summary>Follows the dialogs a host shows.</summary>
        /// <param name="host">The control whose content is the open dialog.</param>
        public static void Follow(ContentControl host)
        {
            // Posted, because the dialog's controls exist only after the next layout.
            host.PropertyChanged += (_, e) =>
            {
                if (e.Property == ContentControl.ContentProperty && e.NewValue is not null)
                    Dispatcher.UIThread.Post(() => FocusFirst(host), DispatcherPriority.Loaded);
            };
        }

        private static void FocusFirst(ContentControl host)
            => host.GetVisualDescendants().OfType<InputElement>()
                .FirstOrDefault(c => c is TextBox or ComboBox or Button && c.Focusable && c.IsEffectivelyVisible && c.IsEffectivelyEnabled)?.Focus();
    }
}
