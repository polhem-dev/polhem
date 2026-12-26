using Avalonia;
using Avalonia.Controls;
using Polhem.UI.Avalonia.Shell.ViewModels;
using Polhem.UI.Avalonia.Views;

namespace Polhem.UI.Avalonia.Shell.Views
{
    /// <summary>Code-behind of the XAML: it draws the list as cards in a narrow window. The rest lives on the view model.</summary>
    internal sealed partial class GroupAccountsView : UserControl
    {
        /// <summary>Loads the XAML.</summary>
        public GroupAccountsView()
        {
            InitializeComponent();
        }

        /// <inheritdoc/>
        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property != BoundsProperty && change.Property != DataContextProperty) { return; }
            if (DataContext is GroupAccountsViewModel page)
                page.IsNarrow = Bounds.Width > 0 && Bounds.Width < FormView.DefaultCompactWidthThreshold;
        }
    }
}
