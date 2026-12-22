using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Polhem.UI.Avalonia.Shell.ViewModels;

namespace Polhem.UI.Avalonia.Shell.Views
{
    /// <summary>
    /// Code-behind of the XAML: it moves the focus into an opened dialog and copies an issued key. The rest lives on the
    /// view model.
    /// </summary>
    internal sealed partial class ApiKeysView : UserControl
    {
        /// <summary>Loads the XAML.</summary>
        public ApiKeysView()
        {
            InitializeComponent();
            // Posted, because the dialog's controls exist only after the next layout.
            DialogHost.PropertyChanged += (_, e) =>
            {
                if (e.Property == ContentControl.ContentProperty && e.NewValue is not null)
                    Dispatcher.UIThread.Post(FocusDialog, DispatcherPriority.Loaded);
            };
        }

        private void FocusDialog()
            => DialogHost.GetVisualDescendants().OfType<InputElement>()
                .FirstOrDefault(c => c is TextBox or Button && c.Focusable && c.IsEffectivelyVisible && c.IsEffectivelyEnabled)?.Focus();

        private async void OnCopyClick(object? sender, RoutedEventArgs e)
        {
            if (sender is not Control { DataContext: IssueApiKeyViewModel vm }) return;
            try
            {
                var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
                if (clipboard is not null) await clipboard.SetTextAsync(vm.Secret).ConfigureAwait(true);
                vm.ReportCopy(clipboard is not null);
            }
            catch (Exception ex)
            {
                // Boundary: an exception that leaves an async void handler ends the app; the operator can still select the key.
                Trace.TraceWarning("The key could not be copied: {0}", ex.GetType().Name);
                vm.ReportCopy(false);
            }
        }
    }
}
