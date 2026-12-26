using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Api.Client;
using Polhem.Api.Contracts.Form;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.UI.Core;
using Polhem.UI.Core.Accounts;

namespace Polhem.Web.Blazor.Components
{
    /// <summary>
    /// The state of the page on which a company of a group manages the head company's accounts that may enter it, which a UI
    /// package draws: the accounts with their roles here, and a command that turns an account's access off or on.
    /// </summary>
    /// <remarks>
    /// A form page shows it in place of a form. The shell's menu links to it after the form of the login accounts
    /// (<see cref="SysProgIds.User"/>), whose permissions it follows. The company neither lets an account in nor changes
    /// one, and it assigns the roles on the role form.
    /// </remarks>
    public abstract class GroupAccountsPageBase : ComponentBase
    {
        [Inject]
        private PolhemApiClient Client { get; set; } = default!;

        [Inject]
        private IServiceProvider? Services { get; set; }

        /// <summary>Gets or sets whether the list is drawn as cards.</summary>
        [Parameter]
        public bool IsNarrow { get; set; }

        /// <summary>Gets the accounts, or <c>null</c> until they are read.</summary>
        internal IReadOnlyList<GroupAccountSummary>? Accounts { get; private set; }

        /// <summary>Gets whether a call is running.</summary>
        internal bool IsBusy { get; private set; }

        /// <summary>Gets why a call failed, or <c>null</c>.</summary>
        internal string? Error { get; private set; }

        /// <summary>Gets whether the user may turn an account's access on or off.</summary>
        internal bool CanToggle => GroupAccountRules.CanToggle(UserContext);

        /// <summary>Gets the company the page is about.</summary>
        internal string CompanyText => GroupAccountRules.Describe(UserContext?.Company);

        // Nullable: a page rendered without AddPolhemBlazor has no context.
        private IUserContext? UserContext => Services?.GetService<IUserContext>();

        private IGroupAccessConnector Connector => Client.Form(SysProgIds.User);

        /// <summary>Gets the localized text of <paramref name="key"/>.</summary>
        /// <param name="key">A <see cref="PolhemUIText"/> key.</param>
        internal string Text(string key) => PolhemUIText.Get(PolhemBlazorText.GetLocalizer(Services), key);

        /// <summary>Gets the accessible name of an account's button, which tells it from the others.</summary>
        /// <param name="account">The account.</param>
        internal string ToggleName(GroupAccountSummary account) => $"{Text(GroupAccountRules.ToggleKey(account))} {account.UserId}";

        /// <inheritdoc/>
        protected override Task OnInitializedAsync() => RunAsync(LoadAsync);

        /// <summary>Turns the access of an account off, or on again.</summary>
        /// <param name="account">The account.</param>
        /// <remarks>
        /// The accounts are read again after a refusal as well: the head company may have deleted the grant meanwhile.
        /// </remarks>
        internal async Task ToggleAsync(GroupAccountSummary account)
        {
            if (IsBusy) { return; }
            await RunAsync(() => Connector.SetGroupAccountEnabledAsync(account.RowId, !account.Enabled)).ConfigureAwait(true);
            string? refusal = Error;
            await RunAsync(LoadAsync).ConfigureAwait(true);
            Error = refusal ?? Error;
        }

        private async Task LoadAsync()
        {
            var response = await Connector.GetGroupAccountsAsync().ConfigureAwait(true);
            Accounts = response.Accounts ?? [];
        }

        private async Task RunAsync(Func<Task> action)
        {
            if (IsBusy) { return; }
            IsBusy = true;
            Error = null;
            try
            {
                await action().ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                // Boundary: a refusal is shown on the page; an escaped exception ends the circuit.
                Error = ex.Message;
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
