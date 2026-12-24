using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.JSInterop;
using Polhem.Definition.Security;
using Polhem.UI.Core.Operators;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the dialog that issues an API key, which a UI package draws: the key's id, name, type, contact and
    /// expiry, then the complete key.
    /// </summary>
    /// <remarks>
    /// IMPORTANT: the server keeps only a hash, so the complete key is shown once and lives only in this component. Once
    /// it is shown the dialog closes only after the operator confirmed having stored it, and neither Escape nor a click
    /// outside closes the dialog.
    /// </remarks>
    public abstract class ShellIssueApiKeyDialogBase : ShellOperatorPageBase
    {
        /// <summary>The types a key can be issued with.</summary>
        internal static readonly IReadOnlyList<ApiKeyType> KeyTypes = [ApiKeyType.Internal, ApiKeyType.ThirdParty];

        /// <summary>Gets or sets the callback raised when the dialog closes, whether or not it issued a key.</summary>
        [Parameter]
        public EventCallback OnClosed { get; set; }

        /// <summary>
        /// Gets or sets whether no key is enabled, so the dialog warns that issuing one puts the server's API key gate in
        /// force.
        /// </summary>
        [Parameter]
        public bool IsFirstKey { get; set; }

        [Inject]
        private IJSRuntime JS { get; set; } = default!;

        /// <summary>Gets or sets the key's id.</summary>
        internal string? KeyId { get; set; }

        /// <summary>Gets or sets the name of the application that uses the key.</summary>
        internal string? KeyName { get; set; }

        /// <summary>Gets or sets who uses the key.</summary>
        internal ApiKeyType KeyType { get; set; } = ApiKeyType.Internal;

        /// <summary>Gets or sets the contact.</summary>
        internal string? Contact { get; set; }

        /// <summary>Gets or sets the last day the key is valid, <c>yyyy-MM-dd</c>, or empty.</summary>
        internal string? Expiry { get; set; }

        /// <summary>Gets the complete key once it is issued.</summary>
        internal string? Secret { get; private set; }

        /// <summary>Gets or sets whether the operator confirmed having stored the key.</summary>
        internal bool IsStored { get; set; }

        /// <summary>Gets what the last copy came to.</summary>
        internal string? CopyResult { get; private set; }

        /// <summary>Gets whether the values can be sent.</summary>
        internal bool CanIssue => !IsBusy && !string.IsNullOrWhiteSpace(KeyId) && !string.IsNullOrWhiteSpace(KeyName);

        /// <summary>Gets whether the dialog may close.</summary>
        internal bool CanClose => !IsBusy && (Secret is null || IsStored);

        /// <summary>
        /// Gets whether leaving would lose the complete key: the server is issuing it, or it is shown and not confirmed
        /// as stored.
        /// </summary>
        internal bool IsSecretAtRisk => IsBusy || (Secret is not null && !IsStored);

        /// <summary>Stops a navigation inside the application that would lose the key.</summary>
        /// <param name="context">The navigation.</param>
        internal void OnNavigating(LocationChangingContext context)
        {
            if (IsSecretAtRisk) { context.PreventNavigation(); }
        }

        /// <summary>Returns the text of a key type.</summary>
        /// <param name="type">The type.</param>
        internal static string TypeText(ApiKeyType type) => type switch
        {
            ApiKeyType.Internal => PolhemShellText.Get(PolhemShellText.OperatorKeyTypeInternal),
            ApiKeyType.ThirdParty => PolhemShellText.Get(PolhemShellText.OperatorKeyTypeThirdParty),
            _ => type.ToString(),
        };

        /// <summary>Issues the key and shows it.</summary>
        internal async Task IssueAsync()
        {
            if (!CanIssue || Secret is not null) { return; }
            if (!OperatorConsoleRules.TryParseDay(Expiry, out var day))
            {
                Error = PolhemShellText.Get(PolhemShellText.OperatorDateInvalid);
                return;
            }
            await RunChangeAsync(async () =>
            {
                DateTime? expiredAt = day is { } last ? OperatorConsoleRules.ExpiryUtc(last, TimeZone) : null;
                var response = await Client.System.CreateApiKeyAsync(KeyId!.Trim(), KeyName!.Trim(), KeyType,
                    Contact?.Trim(), expiredAt).ConfigureAwait(true);
                Secret = response.ApiKey;
            }).ConfigureAwait(true);
        }

        /// <summary>Copies the complete key to the clipboard.</summary>
        internal async Task CopyAsync()
        {
            try
            {
                await JS.InvokeVoidAsync("navigator.clipboard.writeText", Secret).ConfigureAwait(true);
                CopyResult = PolhemShellText.Get(PolhemShellText.OperatorKeyCopied);
            }
            catch (Exception ex) when (ex is JSException or TaskCanceledException)
            {
                // A browser has no clipboard on a page served over plain HTTP, and the user can refuse access to it.
                CopyResult = PolhemShellText.Get(PolhemShellText.OperatorKeyCopyFailed);
            }
        }

        /// <summary>Closes the dialog when it may close.</summary>
        internal Task CloseAsync()
        {
            if (!CanClose) { return Task.CompletedTask; }
            Secret = null;
            return OnClosed.InvokeAsync();
        }
    }
}
