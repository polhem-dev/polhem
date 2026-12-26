using Avalonia.Controls;

namespace Polhem.UI.Avalonia.Controls.Editors
{
    /// <summary>
    /// The content of <see cref="PanelDialog"/>. It closes the dialog when it is done or the user backs out, and stays
    /// open while a call runs.
    /// </summary>
    internal abstract class DialogPanel : UserControl
    {
        private bool _isBusy;

        /// <summary>Raised when what the dialog is for is done.</summary>
        public event EventHandler? Completed;

        /// <summary>Raised when the user backs out.</summary>
        public event EventHandler? Cancelled;

        /// <summary>Gets the width the dialog keeps on a screen wide enough for it.</summary>
        internal abstract double PreferredWidth { get; }

        /// <summary>Gets whether a call is running.</summary>
        internal bool IsBusy
        {
            get => _isBusy;
            private protected set
            {
                _isBusy = value;
                OnBusyChanged(value);
            }
        }

        /// <summary>Backs out, as Cancel does, unless a call is running.</summary>
        internal void Cancel()
        {
            if (!_isBusy) { Cancelled?.Invoke(this, EventArgs.Empty); }
        }

        /// <summary>Closes the dialog as done.</summary>
        protected void Complete() => Completed?.Invoke(this, EventArgs.Empty);

        /// <summary>Turns the inputs off while a call runs, and on again after it.</summary>
        /// <param name="busy">Whether a call is running.</param>
        protected abstract void OnBusyChanged(bool busy);
    }
}
