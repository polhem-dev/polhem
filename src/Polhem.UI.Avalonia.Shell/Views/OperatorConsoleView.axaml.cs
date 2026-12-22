using Avalonia.Controls;
using Polhem.UI.Avalonia.Shell.ViewModels;
using Polhem.UI.Avalonia.Views;

namespace Polhem.UI.Avalonia.Shell.Views
{
    /// <summary>Code-behind of the XAML; the behaviour lives on the view model.</summary>
    internal sealed partial class OperatorConsoleView : UserControl
    {
        /// <summary>Loads the XAML.</summary>
        public OperatorConsoleView()
        {
            InitializeComponent();
        }

        /// <inheritdoc/>
        protected override void OnSizeChanged(SizeChangedEventArgs e)
        {
            base.OnSizeChanged(e);
            // The same width as the responsive form layout, so every screen of the shell changes together.
            if (DataContext is OperatorConsoleViewModel vm) { vm.IsNarrow = e.NewSize.Width < FormView.DefaultCompactWidthThreshold; }
        }
    }
}
