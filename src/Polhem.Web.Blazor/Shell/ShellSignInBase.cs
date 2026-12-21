using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Polhem.Api.Core.Messages.System;
using Polhem.Web.Blazor.Identity;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the shell's sign-in screen, which a UI package draws: the application title and hint, the company,
    /// a login panel, and a switch between the offered languages.
    /// </summary>
    /// <remarks>
    /// Signing in is one call: the panel signs in to the company in the company input, which binds the session to it,
    /// and records the user and the capabilities on the <see cref="BlazorUserContext"/>. The company starts as the last
    /// one signed in to in this browser (<c>localStorage</c>), else <see cref="PolhemShellOptions.DefaultCompanyId"/>;
    /// with <see cref="PolhemShellOptions.HideCompanyField"/> the input is hidden and the default is always used. A
    /// language switch shows only when the host package supplies one; the Server and Wasm host packages do.
    /// </remarks>
    public abstract class ShellSignInBase : ComponentBase
    {
        /// <summary>The <c>localStorage</c> key of the last company signed in to.</summary>
        internal const string CompanyStorageKey = "polhem.shell.companyId";

        /// <summary>Gets or sets the callback raised once the user has signed in.</summary>
        [Parameter]
        public EventCallback OnSignedIn { get; set; }

        /// <summary>Gets the shell's options.</summary>
        [Inject]
        internal PolhemShellOptions Options { get; private set; } = default!;

        [Inject]
        private IServiceProvider Services { get; set; } = default!;

        // Nullable: a component created outside a renderer has no script runtime, and still renders.
        [Inject]
        private IJSRuntime? JS { get; set; }

        /// <summary>Gets the id of the company input.</summary>
        internal string CompanyInputId { get; } = $"polhem-shell-company-{Guid.NewGuid():N}";

        /// <summary>Gets or sets the company id in the input.</summary>
        internal string CompanyId { get; set; } = string.Empty;

        /// <summary>Gets whether the screen shows the company input.</summary>
        internal bool ShowCompanyField => !Options.HideCompanyField;

        /// <summary>Gets the company the panel signs in to.</summary>
        internal string SignInCompanyId => Options.HideCompanyField ? Options.DefaultCompanyId : CompanyId;

        /// <summary>Gets the message the panel shows for an empty company.</summary>
        internal static string CompanyRequiredMessage => PolhemShellText.Get(PolhemShellText.CompanyEmpty);

        /// <summary>Gets whether the screen offers a language switch.</summary>
        internal bool OffersLanguages => Options.Languages.Count > 1 && Switcher is not null;

        private IShellLanguageSwitcher? Switcher => Services.GetService<IShellLanguageSwitcher>();

        /// <inheritdoc/>
        protected override void OnInitialized() => CompanyId = Options.DefaultCompanyId;

        /// <inheritdoc/>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            // The script runtime is only there after the first render: a prerendered Server circuit has none before.
            if (!firstRender || Options.HideCompanyField || JS is null) { return; }
            string? remembered;
            try
            {
                remembered = await JS.InvokeAsync<string?>("localStorage.getItem", CompanyStorageKey).ConfigureAwait(true);
            }
            catch (Exception ex) when (IsStorageFailure(ex))
            {
                // Storage the browser refuses (a privacy mode), or a circuit gone before the answer, leaves the
                // default in place.
                return;
            }
            if (!string.IsNullOrWhiteSpace(remembered) && !string.Equals(remembered, CompanyId, StringComparison.Ordinal))
            {
                CompanyId = remembered;
                StateHasChanged();
            }
        }

        /// <summary>Remembers the company after the login panel signed in, then raises <see cref="OnSignedIn"/>.</summary>
        /// <param name="response">The panel's sign-in result.</param>
        /// <returns>A task that completes when the callback has run.</returns>
        internal async Task OnLoggedInAsync(LoginResponse response)
        {
            ArgumentNullException.ThrowIfNull(response);
            if (!Options.HideCompanyField && JS is not null)
            {
                try
                {
                    await JS.InvokeVoidAsync("localStorage.setItem", CompanyStorageKey, response.Company.CompanyId)
                        .ConfigureAwait(true);
                }
                catch (Exception ex) when (IsStorageFailure(ex))
                {
                    // Not remembering the company is no reason to keep the user out.
                }
            }
            await OnSignedIn.InvokeAsync().ConfigureAwait(true);
        }

        // What a script call to `localStorage` can fail with: the browser refusing it, the circuit going away, or the
        // call timing out.
        private static bool IsStorageFailure(Exception ex)
            => ex is JSException or JSDisconnectedException or OperationCanceledException;

        /// <summary>Returns whether <paramref name="language"/> is the current UI culture.</summary>
        /// <param name="language">An offered language.</param>
        /// <returns><see langword="true"/> when it is current.</returns>
        internal static bool IsCurrent(PolhemShellLanguage language)
            => string.Equals(CultureInfo.CurrentUICulture.Name, language.Culture, StringComparison.OrdinalIgnoreCase);

        /// <summary>Switches to <paramref name="language"/> through the host.</summary>
        /// <param name="language">An offered language.</param>
        internal void SwitchLanguage(PolhemShellLanguage language) => Switcher?.Switch(language);
    }
}
