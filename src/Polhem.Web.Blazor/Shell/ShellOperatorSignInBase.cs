using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// The state of the shell's deployment operator sign-in screen, which a UI package draws: a badge, the title and a
    /// note that company accounts sign in on the regular page, an operator id and password panel, and the language
    /// switch.
    /// </summary>
    /// <remarks>
    /// Unlike the regular screen (<see cref="ShellSignInBase"/>) it has no company input, no demonstration credentials
    /// and no sign-in links: an operator account belongs to the deployment, not to a company (ADR-071 decision 10).
    /// A client running in the browser (WebAssembly) has no session key, and the server refuses every call of the console
    /// from it, so the screen says that before anyone types a password.
    /// The login panel signs in with <c>OperatorLogin</c> and records the operator on the user context. Where the host can
    /// keep a sign-in across the redirect, the screen also offers the identity providers the server has enabled.
    /// </remarks>
    public abstract partial class ShellOperatorSignInBase : ComponentBase, IDisposable
    {
        /// <summary>Gets or sets the callback raised once the operator has signed in.</summary>
        [Parameter]
        public EventCallback OnSignedIn { get; set; }

        /// <summary>Gets the shell's options.</summary>
        [Inject]
        internal PolhemShellOptions Options { get; private set; } = default!;

        [Inject]
        private IServiceProvider Services { get; set; } = default!;

        /// <summary>Gets the badge text.</summary>
        internal static string Badge => PolhemShellText.Get(PolhemShellText.OperatorBadge);

        /// <summary>Gets the screen's title.</summary>
        internal string Title => IsLinking
            ? PolhemShellText.Get(PolhemShellText.OperatorLinkTitle)
            : PolhemShellText.Format(PolhemShellText.OperatorSignInTitle, Options.AppTitle);

        /// <summary>
        /// Gets whether an operator can sign in here. Where not, the screen shows <see cref="UnsupportedText"/> and no input.
        /// </summary>
        internal bool IsSupported => Options.SupportsOperatorConsole;

        /// <summary>Gets the note of a client the operator console cannot run in.</summary>
        internal static string UnsupportedText => PolhemShellText.Get(PolhemShellText.OperatorUnsupported);

        /// <summary>Gets the note under the title.</summary>
        internal static string Hint => PolhemShellText.Get(PolhemShellText.OperatorSignInHint);

        /// <summary>Gets the caption of the operator id input.</summary>
        internal static string OperatorIdLabel => PolhemShellText.Get(PolhemShellText.OperatorId);

        /// <summary>Gets whether the screen offers a language switch.</summary>
        internal bool OffersLanguages => Options.Languages.Count > 1 && Switcher is not null;

        private IShellLanguageSwitcher? Switcher => Services.GetService<IShellLanguageSwitcher>();

        /// <summary>Raises <see cref="OnSignedIn"/> after the login panel signed in.</summary>
        /// <returns>A task that completes when the callback has run.</returns>
        internal Task OnLoggedInAsync() => OnSignedIn.InvokeAsync();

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
