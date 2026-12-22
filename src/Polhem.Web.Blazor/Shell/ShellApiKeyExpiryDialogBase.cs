using Microsoft.AspNetCore.Components;
using Polhem.UI.Core.Operators;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the dialog that sets the last day an API key is valid, or clears it, which a UI package draws.
    /// </summary>
    public abstract class ShellApiKeyExpiryDialogBase : ShellOperatorPageBase
    {
        /// <summary>Gets or sets the key.</summary>
        [Parameter]
        [EditorRequired]
        public ShellApiKeyRow Row { get; set; } = default!;

        /// <summary>Gets or sets the callback raised when the dialog closes, whether or not it saved.</summary>
        [Parameter]
        public EventCallback OnClosed { get; set; }

        /// <summary>Gets or sets the last day the key is valid, <c>yyyy-MM-dd</c>, or empty.</summary>
        internal string? Expiry { get; set; }

        /// <summary>Gets the title.</summary>
        internal string Title => PolhemShellText.Format(PolhemShellText.OperatorKeyExpiryTitle, Row.Key.SysId);

        /// <inheritdoc/>
        protected override void OnInitialized() => Expiry = OperatorConsoleRules.FormatDay(Row.ExpiryDay);

        /// <summary>Saves the expiry and closes the dialog.</summary>
        internal async Task SaveAsync()
        {
            if (IsBusy) { return; }
            if (!OperatorConsoleRules.TryParseDay(Expiry, out var day))
            {
                Error = PolhemShellText.Get(PolhemShellText.OperatorDateInvalid);
                return;
            }
            var saved = await RunChangeAsync(async () =>
            {
                DateTime? expiredAt = day is { } last ? OperatorConsoleRules.ExpiryUtc(last, TimeZone) : null;
                await Client.System.SetApiKeyExpiryAsync(Row.Key.SysId, expiredAt).ConfigureAwait(true);
            }).ConfigureAwait(true);
            if (saved) { await OnClosed.InvokeAsync().ConfigureAwait(true); }
        }

        /// <summary>Closes the dialog without saving.</summary>
        internal Task CancelAsync() => IsBusy ? Task.CompletedTask : OnClosed.InvokeAsync();
    }
}
