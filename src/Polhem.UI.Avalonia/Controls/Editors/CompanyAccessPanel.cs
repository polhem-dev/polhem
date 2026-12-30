using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Polhem.Definition.Language;
using Polhem.UI.Core.Accounts;

namespace Polhem.UI.Avalonia.Controls.Editors
{
    /// <summary>
    /// Sets which companies of the group an account may enter. Saving asks first when it deletes a grant, and a refused
    /// change keeps the dialog open with the server's message.
    /// </summary>
    internal sealed class CompanyAccessPanel : DialogPanel
    {
        private readonly CompanyAccessEditor _editor;
        private readonly StackPanel _rows = new() { Spacing = 4 };
        private readonly TextBlock _loading = new() { Text = UIText.Get(PolhemUIText.Loading) };
        private readonly MessageBar _error = new() { Margin = new Thickness(0, 4, 0, 0) };
        private readonly Button _saveButton;
        private readonly Button _cancelButton;
        private bool _isLoaded;
        private bool _isConfirming;

        /// <summary>Initializes a new instance of <see cref="CompanyAccessPanel"/>.</summary>
        /// <param name="editor">The companies.</param>
        public CompanyAccessPanel(CompanyAccessEditor editor)
        {
            _editor = editor;
            var fields = new StackPanel { Spacing = 8 };
            fields.Children.Add(_loading);
            fields.Children.Add(_rows);
            fields.Children.Add(new TextBlock
            {
                Text = UIText.Get(PolhemUIText.CompanyAccessHint),
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.75,
            });
            fields.Children.Add(_error);

            _saveButton = new Button { Content = UIText.Get(PolhemUIText.Save), IsEnabled = false };
            _saveButton.Classes.Add("Primary");
            _saveButton.Click += async (_, _) => await SaveAsync().ConfigureAwait(true);
            _cancelButton = new Button { Content = UIText.Get(PolhemUIText.Cancel) };
            _cancelButton.Click += (_, _) => Cancel();
            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Spacing = 8,
                Margin = new Thickness(0, 16, 0, 0),
            };
            buttons.Children.Add(_cancelButton);
            buttons.Children.Add(_saveButton);

            var body = new DockPanel { Margin = new Thickness(16), LastChildFill = true };
            DockPanel.SetDock(buttons, Dock.Bottom);
            body.Children.Add(buttons);
            body.Children.Add(new ScrollViewer { Content = fields });
            Content = body;

            KeyDown += OnKeyDown;
        }

        /// <inheritdoc/>
        internal override double PreferredWidth => 460;

        /// <summary>Gets why a call failed, or an empty string.</summary>
        internal string ErrorText => _error.Text;

        /// <summary>Gets the boxes of the companies, in the order of the list.</summary>
        internal IReadOnlyList<CheckBox> GetBoxes() => [.. _rows.Children.OfType<Grid>().SelectMany(row => row.Children.OfType<CheckBox>())];

        /// <summary>Reads the companies and shows them.</summary>
        internal async Task LoadAsync()
        {
            _isLoaded = await RunAsync(() => _editor.LoadAsync()).ConfigureAwait(true);
            _loading.IsVisible = false;
            foreach (var row in _editor.Rows) { _rows.Children.Add(BuildRow(row)); }
            OnBusyChanged(false);
        }

        /// <summary>Saves what changed, after asking when that deletes a grant.</summary>
        internal async Task SaveAsync()
        {
            if (IsBusy || !_isLoaded || _isConfirming) { return; }
            if (_editor.GetRemoved().Count > 0 && !await ConfirmAsync().ConfigureAwait(true)) { return; }
            if (await RunAsync(() => _editor.SaveAsync()).ConfigureAwait(true)) { Complete(); }
        }

        /// <inheritdoc/>
        protected override void OnBusyChanged(bool busy)
        {
            _saveButton.IsEnabled = !busy && _isLoaded;
            _cancelButton.IsEnabled = !busy;
            _rows.IsEnabled = !busy;
        }

        private async Task<bool> ConfirmAsync()
        {
            _isConfirming = true;
            try
            {
                return await ConfirmDialog.ShowAsync(
                    this,
                    UIText.Get(PolhemUIText.CompanyAccess),
                    string.Format(CultureInfo.CurrentCulture, UIText.Get(PolhemUIText.CompanyAccessRemovePrompt),
                        _editor.DescribeRemoved(UIText.Get(PolhemUIText.CriteriaValueSeparator))),
                    UIText.Get(PolhemUIText.Delete),
                    UIText.Get(PolhemUIText.Cancel)).ConfigureAwait(true);
            }
            finally
            {
                _isConfirming = false;
            }
        }

        private async Task<bool> RunAsync(Func<Task> action)
        {
            IsBusy = true;
            _error.Clear();
            try
            {
                await action().ConfigureAwait(true);
                return true;
            }
            catch (Exception ex)
            {
                // Boundary: a refusal is shown in the dialog; thrown from a click it would end the app.
                _error.Show(ex.Message);
                return false;
            }
            finally
            {
                IsBusy = false;
            }
        }

        private static Grid BuildRow(CompanyAccessRow row)
        {
            var caption = $"{row.Access.CompanyId}  {row.Access.CompanyName}";
            var box = new CheckBox
            {
                IsChecked = row.IsChecked,
                IsEnabled = row.CanChange,
                Content = new TextBlock { Text = caption, TextWrapping = TextWrapping.Wrap },
            };
            AutomationProperties.SetName(box, caption);
            box.IsCheckedChanged += (_, _) => row.IsChecked = box.IsChecked == true;
            var status = new TextBlock
            {
                Text = row.StatusKey is { } key ? UIText.Get(key) : string.Empty,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(12, 0, 0, 0),
            };
            status.Bind(TextBlock.ForegroundProperty, status.GetResourceObservable(StatusBrush(row)));

            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            Grid.SetColumn(status, 1);
            grid.Children.Add(box);
            grid.Children.Add(status);
            return grid;
        }

        private static string StatusBrush(CompanyAccessRow row)
        {
            if (row.IsDisabledByCompany) { return "SemiColorWarning"; }
            return row.Access.IsHeadCompany ? "SemiColorText2" : "SemiColorSuccess";
        }

        private void OnKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape) { return; }
            e.Handled = true;
            Cancel();
        }
    }
}
