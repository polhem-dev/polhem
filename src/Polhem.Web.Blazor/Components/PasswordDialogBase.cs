using Microsoft.AspNetCore.Components;
using Polhem.Definition.Language;
using Polhem.UI.Core.Accounts;

namespace Polhem.Web.Blazor.Components
{
    /// <summary>
    /// The state of the dialog that sets a password, which a UI package draws: an administrator resets an account's, or a
    /// user changes their own, which also asks for the current one.
    /// </summary>
    /// <remarks>
    /// The host renders the dialog while it is open and removes it when either callback runs. A refused password keeps it
    /// open with the server's message. A UI package draws it so that neither Escape nor a click outside closes it, which would
    /// lose what was typed.
    /// </remarks>
    public abstract class PasswordDialogBase : ComponentBase
    {
        [Inject]
        private IServiceProvider? Services { get; set; }

        /// <summary>Gets or sets the title, which is also the caption of the button that sets the password.</summary>
        [Parameter]
        public string? Title { get; set; }

        /// <summary>Gets or sets whose password is set; <c>null</c> or empty shows nothing.</summary>
        [Parameter]
        public string? Account { get; set; }

        /// <summary>Gets or sets the note under the boxes.</summary>
        [Parameter]
        public string? Hint { get; set; }

        /// <summary>Gets or sets whether the dialog asks for the current password.</summary>
        [Parameter]
        public bool AsksCurrentPassword { get; set; }

        /// <summary>
        /// Gets or sets the call that sets the password. It takes the current password, empty when it is not asked for, and
        /// the new one.
        /// </summary>
        [Parameter, EditorRequired]
        public Func<string, string, Task>? Submit { get; set; }

        /// <summary>Invoked after the password is set.</summary>
        [Parameter]
        public EventCallback OnCompleted { get; set; }

        /// <summary>Invoked when the user cancels.</summary>
        [Parameter]
        public EventCallback OnCancelled { get; set; }

        /// <summary>Gets or sets the current password.</summary>
        internal string CurrentPassword { get; set; } = string.Empty;

        /// <summary>Gets or sets the new password.</summary>
        internal string NewPassword { get; set; } = string.Empty;

        /// <summary>Gets or sets the new password again.</summary>
        internal string ConfirmPassword { get; set; } = string.Empty;

        /// <summary>Gets why the password was not set, or <c>null</c>.</summary>
        internal string? Error { get; private set; }

        /// <summary>Gets whether the call is running; the dialog takes no input meanwhile.</summary>
        internal bool IsBusy { get; private set; }

        /// <summary>Gets the localized text of <paramref name="key"/>.</summary>
        /// <param name="key">A <see cref="PolhemUIText"/> key.</param>
        internal string Text(string key) => PolhemUIText.Get(PolhemBlazorText.GetLocalizer(Services), key);

        /// <summary>Checks what the user typed and sets the password.</summary>
        internal async Task SubmitAsync()
        {
            if (IsBusy || Submit is null) { return; }
            if (AccountFormRules.CheckPasswords(AsksCurrentPassword ? CurrentPassword : null, NewPassword, ConfirmPassword) is { } problem)
            {
                Error = Text(problem);
                return;
            }

            IsBusy = true;
            Error = null;
            try
            {
                await Submit(CurrentPassword, NewPassword).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                // Boundary: a refusal is shown in the dialog so the user can correct it; an escaped exception ends the circuit.
                Error = ex.Message;
                return;
            }
            finally
            {
                IsBusy = false;
            }
            await OnCompleted.InvokeAsync().ConfigureAwait(true);
        }

        /// <summary>Closes the dialog without setting a password, unless the call is running.</summary>
        internal Task CancelAsync() => IsBusy ? Task.CompletedTask : OnCancelled.InvokeAsync();
    }
}
