using Microsoft.AspNetCore.Components;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the dialog that adds a tenant, which a UI package draws.
    /// </summary>
    /// <remarks>What the values must look like is the server's to decide; its message is shown and what the operator typed stays.</remarks>
    public abstract class ShellAddTenantDialogBase : ShellOperatorPageBase
    {
        /// <summary>Gets or sets the callback raised when the dialog closes, whether or not it added a tenant.</summary>
        [Parameter]
        public EventCallback OnClosed { get; set; }

        /// <summary>Gets or sets the tenant's id.</summary>
        internal string? TenantId { get; set; }

        /// <summary>Gets or sets the tenant's name.</summary>
        internal string? TenantName { get; set; }

        /// <summary>Gets whether the values can be sent.</summary>
        internal bool CanAdd => !IsBusy && !string.IsNullOrWhiteSpace(TenantId) && !string.IsNullOrWhiteSpace(TenantName);

        /// <summary>Adds the tenant and closes the dialog.</summary>
        internal async Task AddAsync()
        {
            if (!CanAdd) { return; }
            var added = await RunChangeAsync(() => Client.System.AddTenantAsync(TenantId!.Trim(), TenantName!.Trim())).ConfigureAwait(true);
            if (added) { await OnClosed.InvokeAsync().ConfigureAwait(true); }
        }

        /// <summary>Closes the dialog without adding a tenant.</summary>
        internal Task CancelAsync() => IsBusy ? Task.CompletedTask : OnClosed.InvokeAsync();
    }
}
