using Avalonia.Controls;

namespace Polhem.UI.Avalonia.Shell.Views
{
    /// <summary>Code-behind of the XAML: it moves the focus into an opened dialog. The rest lives on the view model.</summary>
    internal sealed partial class CompaniesView : UserControl
    {
        /// <summary>Loads the XAML.</summary>
        public CompaniesView()
        {
            InitializeComponent();
            DialogFocus.Follow(DialogHost);
        }
    }
}
