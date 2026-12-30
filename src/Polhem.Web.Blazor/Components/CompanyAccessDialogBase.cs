using Microsoft.AspNetCore.Components;
using Polhem.Api.Client;
using Polhem.Api.Contracts.Form;
using Polhem.Definition;
using Polhem.Definition.Language;
using Polhem.UI.Core.Accounts;

namespace Polhem.Web.Blazor.Components
{
    /// <summary>
    /// The state of the dialog that sets which companies of the group an account may enter, which a UI package draws. The
    /// form of the login accounts opens it in the head company.
    /// </summary>
    /// <remarks>
    /// The host renders the dialog while it is open and removes it when <see cref="OnClosed"/> runs. Saving asks first when
    /// it deletes a grant. A refused change keeps the dialog open with the server's message.
    /// </remarks>
    public abstract class CompanyAccessDialogBase : ComponentBase
    {
        private CompanyAccessEditor? _editor;
        private bool _isClosed;

        [Inject]
        private PolhemApiClient Client { get; set; } = default!;

        [Inject]
        private IServiceProvider? Services { get; set; }

        /// <summary>Gets or sets the row id of the account.</summary>
        [Parameter, EditorRequired]
        public Guid RowId { get; set; }

        /// <summary>Gets or sets the login id of the account, which the title shows.</summary>
        [Parameter]
        public string? LoginId { get; set; }

        /// <summary>Invoked when the dialog is done, whether or not anything was saved.</summary>
        [Parameter]
        public EventCallback OnClosed { get; set; }

        /// <summary>Gets the companies.</summary>
        internal IReadOnlyList<CompanyAccessRow> Rows => _editor?.Rows ?? [];

        /// <summary>Gets whether the companies were read, so there is something to save.</summary>
        internal bool IsLoaded { get; private set; }

        /// <summary>Gets whether a call is running; the dialog takes no input meanwhile.</summary>
        internal bool IsBusy { get; private set; }

        /// <summary>Gets why a call failed, or <c>null</c>.</summary>
        internal string? Error { get; private set; }

        /// <summary>Gets whether the user is asked about the grants that saving deletes.</summary>
        internal bool IsConfirming { get; private set; }

        /// <summary>Gets the title.</summary>
        internal string Title => Format(PolhemUIText.CompanyAccessTitle, LoginId);

        /// <summary>Gets the question about the grants that saving deletes.</summary>
        internal string RemovePrompt
            => Format(PolhemUIText.CompanyAccessRemovePrompt, _editor?.DescribeRemoved(Text(PolhemUIText.CriteriaValueSeparator)));

        /// <summary>Gets the localized text of <paramref name="key"/>.</summary>
        /// <param name="key">A <see cref="PolhemUIText"/> key.</param>
        internal string Text(string key) => PolhemUIText.Get(PolhemBlazorText.GetLocalizer(Services), key);

        /// <inheritdoc/>
        protected override async Task OnInitializedAsync()
        {
            IGroupAccessConnector connector = Client.Form(SysProgIds.User);
            _editor = new CompanyAccessEditor(connector, RowId);
            IsLoaded = await RunAsync(() => _editor.LoadAsync()).ConfigureAwait(true);
        }

        /// <summary>Saves what changed, or asks first when that deletes a grant.</summary>
        internal Task SaveAsync()
        {
            if (IsBusy || !IsLoaded || _editor is null) { return Task.CompletedTask; }
            if (_editor.GetRemoved().Count == 0) { return SaveChangesAsync(); }
            IsConfirming = true;
            return Task.CompletedTask;
        }

        /// <summary>Saves after the user agreed to delete the grants.</summary>
        internal Task ConfirmAsync()
        {
            IsConfirming = false;
            return SaveChangesAsync();
        }

        /// <summary>Goes back to the companies without saving.</summary>
        internal void CancelConfirm() => IsConfirming = false;

        /// <summary>Closes the dialog without saving, unless a call is running.</summary>
        internal Task CancelAsync() => IsBusy ? Task.CompletedTask : CloseAsync();

        /// <summary>
        /// Tells the host that the dialog is closed, once. A browser can close it while a save runs, and the host may show the
        /// dialog of another account when that save ends.
        /// </summary>
        internal Task CloseAsync()
        {
            if (_isClosed) { return Task.CompletedTask; }
            _isClosed = true;
            return OnClosed.InvokeAsync();
        }

        private async Task SaveChangesAsync()
        {
            if (_editor is null || IsBusy) { return; }
            if (await RunAsync(() => _editor.SaveAsync()).ConfigureAwait(true))
                await CloseAsync().ConfigureAwait(true);
        }

        private async Task<bool> RunAsync(Func<Task> action)
        {
            IsBusy = true;
            Error = null;
            try
            {
                await action().ConfigureAwait(true);
                return true;
            }
            catch (Exception ex)
            {
                // Boundary: a refusal is shown in the dialog; an escaped exception ends the circuit.
                Error = ex.Message;
                return false;
            }
            finally
            {
                IsBusy = false;
            }
        }

        private string Format(string key, string? value)
            => string.Format(global::System.Globalization.CultureInfo.CurrentCulture, Text(key), value);
    }
}
