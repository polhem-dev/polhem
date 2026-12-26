using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace Polhem.UI.Avalonia.Controls.Editors
{
    /// <summary>
    /// Shows a <see cref="DialogPanel"/> in a modal dialog: a native window on the desktop, the overlay host where the
    /// platform has no windows (see <see cref="DialogHosting"/>).
    /// </summary>
    internal static class PanelDialog
    {
        // Room for the title bar, a few rows and the buttons over a small owner window.
        private const double MinimumMaxHeight = 320;

        /// <summary>Shows the dialog and returns whether the panel completed.</summary>
        /// <param name="host">
        /// A visual inside the owning top level. The dialog closes when it leaves the screen, and does not open when it already has.
        /// </param>
        /// <param name="title">The dialog's title.</param>
        /// <param name="panel">What the dialog shows.</param>
        public static async Task<bool> ShowAsync(Visual host, string title, DialogPanel panel)
        {
            ArgumentNullException.ThrowIfNull(host);
            ArgumentNullException.ThrowIfNull(panel);
            // The user may leave the page while the call that leads here runs, and then nothing is left to show it on.
            if (TopLevel.GetTopLevel(host) is null && OverlayLayer.GetOverlayLayer(host) is null) { return false; }

            var isCompleted = false;
            var closed = new TaskCompletionSource();
            panel.Completed += (_, _) => { isCompleted = true; closed.TrySetResult(); };
            panel.Cancelled += (_, _) => closed.TrySetResult();

            // A session that ends takes the forms off the screen, and a dialog left behind would lie over the sign-in.
            void OnHostDetached(object? sender, VisualTreeAttachmentEventArgs e) => closed.TrySetResult();
            host.DetachedFromVisualTree += OnHostDetached;
            try
            {
                if (DialogHosting.GetWindowOwner(TopLevel.GetTopLevel(host)) is not { } owner)
                {
                    await OverlayDialogHost.ShowAsync(host, panel, title, closed.Task, panel.PreferredWidth)
                        .ConfigureAwait(true);
                    return isCompleted;
                }

                var window = new Window
                {
                    Title = title,
                    Content = panel,
                    SizeToContent = SizeToContent.Height,
                    // A long list scrolls inside the panel instead of pushing the buttons off the screen.
                    MaxHeight = Math.Max(MinimumMaxHeight, owner.Bounds.Height),
                    Width = panel.PreferredWidth,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    CanResize = false,
                    ShowInTaskbar = false,
                };
                // The title bar's close button waits for a running call, as Cancel does, so its outcome is seen.
                window.Closing += (_, e) =>
                    e.Cancel = e.CloseReason == WindowCloseReason.WindowClosing && panel.IsBusy && !closed.Task.IsCompleted;
                _ = CloseWhenDoneAsync(window, closed.Task);
                await window.ShowDialog(owner).ConfigureAwait(true);
                return isCompleted;
            }
            finally
            {
                host.DetachedFromVisualTree -= OnHostDetached;
            }
        }

        private static async Task CloseWhenDoneAsync(Window window, Task closed)
        {
            await closed.ConfigureAwait(true);
            window.Close();
        }
    }
}
