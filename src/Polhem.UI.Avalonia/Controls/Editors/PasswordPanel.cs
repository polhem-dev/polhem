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
    /// The content of <see cref="PasswordDialog"/>: the new password twice, the current one when it is asked for, and the
    /// buttons. A refused password keeps the dialog open with the server's message.
    /// </summary>
    internal sealed class PasswordPanel : UserControl
    {
        /// <summary>The width the dialog keeps on a screen wide enough for it.</summary>
        internal const double PreferredMinWidth = 360;

        private readonly TextBox? _current;
        private readonly TextBox _new;
        private readonly TextBox _confirm;
        private readonly MessageBar _error = new() { Margin = new Thickness(0, 4, 0, 0) };
        private readonly Button _acceptButton;
        private readonly Button _cancelButton;
        private readonly Func<string, string, Task> _submit;
        private bool _isBusy;

        /// <summary>Initializes a new instance of <see cref="PasswordPanel"/>.</summary>
        /// <param name="acceptText">The caption of the button that sets the password.</param>
        /// <param name="account">Whose password is set; empty shows nothing.</param>
        /// <param name="hint">The note under the boxes.</param>
        /// <param name="asksCurrentPassword">Whether to ask for the current password.</param>
        /// <param name="submit">Sets the password; it takes the current one, empty when it is not asked for, and the new one.</param>
        public PasswordPanel(string acceptText, string account, string hint, bool asksCurrentPassword,
            Func<string, string, Task> submit)
        {
            _submit = submit;
            var fields = new StackPanel { Spacing = 6 };
            if (account.Length > 0) { fields.Children.Add(Note(account)); }
            _current = asksCurrentPassword ? AddBox(fields, PolhemUIText.CurrentPassword) : null;
            _new = AddBox(fields, PolhemUIText.NewPassword);
            _confirm = AddBox(fields, PolhemUIText.ConfirmNewPassword);
            fields.Children.Add(Note(hint));
            fields.Children.Add(_error);

            _acceptButton = new Button { Content = acceptText };
            _acceptButton.Classes.Add("Primary");
            _acceptButton.Click += async (_, _) => await AcceptAsync().ConfigureAwait(true);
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
            buttons.Children.Add(_acceptButton);

            // The buttons stay on screen above a phone's keyboard while the boxes scroll.
            var body = new DockPanel { Margin = new Thickness(16), LastChildFill = true };
            DockPanel.SetDock(buttons, Dock.Bottom);
            body.Children.Add(buttons);
            body.Children.Add(new ScrollViewer { Content = fields });
            Content = body;

            Loaded += (_, _) => (_current ?? _new).Focus();
            KeyDown += OnKeyDown;
        }

        /// <summary>Raised after the password is set.</summary>
        public event EventHandler? Completed;

        /// <summary>Raised when the user backs out.</summary>
        public event EventHandler? Cancelled;

        /// <summary>Gets why the password was not set, or an empty string.</summary>
        internal string ErrorText => _error.Text;

        /// <summary>Gets whether the call that sets the password is running.</summary>
        internal bool IsBusy => _isBusy;

        /// <summary>Types the passwords, as the user does.</summary>
        /// <param name="current">The current password.</param>
        /// <param name="newPassword">The new password.</param>
        /// <param name="confirmation">The new password again.</param>
        internal void Enter(string current, string newPassword, string confirmation)
        {
            if (_current is not null) { _current.Text = current; }
            _new.Text = newPassword;
            _confirm.Text = confirmation;
        }

        /// <summary>Checks what the user typed and sets the password.</summary>
        internal async Task AcceptAsync()
        {
            if (_isBusy) { return; }
            var newPassword = _new.Text ?? string.Empty;
            var current = _current is null ? null : _current.Text ?? string.Empty;
            if (AccountFormRules.CheckPasswords(current, newPassword, _confirm.Text ?? string.Empty) is { } problem)
            {
                _error.ShowWarning(UIText.Get(problem));
                return;
            }

            SetBusy(true);
            _error.Clear();
            try
            {
                await _submit(current ?? string.Empty, newPassword).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                // Boundary: a refusal is shown in the dialog so the user can correct it; thrown from a click it would end the app.
                _error.Show(ex.Message);
                return;
            }
            finally
            {
                SetBusy(false);
            }
            Completed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Backs out, as Cancel does, unless the call is running.</summary>
        internal void Cancel()
        {
            if (!_isBusy) { Cancelled?.Invoke(this, EventArgs.Empty); }
        }

        private void SetBusy(bool busy)
        {
            _isBusy = busy;
            _acceptButton.IsEnabled = !busy;
            _cancelButton.IsEnabled = !busy;
        }

        private static TextBlock Note(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap, Opacity = 0.75 };

        private static TextBox AddBox(StackPanel fields, string key)
        {
            var caption = UIText.Get(key);
            var box = new TextBox { PasswordChar = '●' };
            AutomationProperties.SetName(box, caption);
            fields.Children.Add(new TextBlock { Text = caption });
            fields.Children.Add(box);
            return box;
        }

        private void OnKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Cancel();
            }
            else if (e.Key == Key.Enter && e.Source is TextBox)
            {
                e.Handled = true;
                _ = AcceptAsync();
            }
        }
    }
}
