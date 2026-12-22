using CommunityToolkit.Mvvm.ComponentModel;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Preferences;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>
    /// The root view model: drives the connection → sign-in → forms flow (and back to sign-in on sign-out) by swapping
    /// <see cref="CurrentView"/>, and
    /// owns the interface language before sign-in.
    /// </summary>
    /// <remarks>
    /// Each step gets a callback that advances to the next one, which keeps the navigation graph explicit and leaves
    /// nothing to unsubscribe. The language switch is offered only before sign-in; afterwards the account's culture
    /// decides.
    /// </remarks>
    internal sealed partial class ShellViewModel : ViewModelBase
    {
        private readonly PolhemShellOptions _options;
        private readonly IShellPreferenceStorage _preferences;
        private readonly ShellLocalizer _localizer;
        private readonly Func<Action, ViewModelBase> _createLogin;
        private readonly Func<Action, ViewModelBase> _createForms;

        /// <summary>Gets the view model of the step on screen.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsLanguageSwitchVisible))]
        public partial ViewModelBase CurrentView { get; set; }

        /// <summary>Gets or sets the language chosen in the switch.</summary>
        /// <remarks>
        /// Kept as a field rather than a partial property: the constructor writes the field so that
        /// <see cref="OnSelectedLanguageChanged(ShellLanguageOption)"/> does not run at start-up, which would save the language preference
        /// and could switch the interface language before anyone chose one.
        /// </remarks>
        [ObservableProperty]
        private ShellLanguageOption _selectedLanguage;

        /// <summary>Initializes the shell on the connection step.</summary>
        public ShellViewModel(PolhemShellOptions options, IShellPreferenceStorage preferences)
            : this(options, preferences, operatorSignIn: false)
        {
        }

        /// <summary>
        /// Initializes the shell on the connection step, then either the company sign-in and the forms, or the
        /// deployment operator's sign-in and console.
        /// </summary>
        /// <param name="options">The application's options.</param>
        /// <param name="preferences">Stores the language chosen in the switch.</param>
        /// <param name="operatorSignIn">Whether the shell signs in a deployment operator (<c>--operator</c>).</param>
        public ShellViewModel(PolhemShellOptions options, IShellPreferenceStorage preferences, bool operatorSignIn)
            : this(options, preferences, ShellLocalizer.Current,
                onConnected => new ConnectionViewModel(options, onConnected),
                onLoggedIn => operatorSignIn
                    ? new LoginViewModel(options, preferences, onLoggedIn, operatorSignIn: true)
                    : new LoginViewModel(options, preferences, onLoggedIn),
                onSignedOut => operatorSignIn
                    ? new OperatorConsoleViewModel(options, onSignedOut)
                    : new FormsViewModel(options, onSignedOut))
        {
        }

        /// <summary>
        /// Initializes the shell with the steps it moves through, so tests can drive the navigation without a server.
        /// </summary>
        /// <param name="options">The application's options.</param>
        /// <param name="preferences">Stores the language chosen in the switch.</param>
        /// <param name="localizer">The text source whose language the switch sets.</param>
        /// <param name="createConnection">Creates the connection step, given the callback that moves on to sign-in.</param>
        /// <param name="createLogin">Creates the sign-in step, given the callback that moves on to the forms.</param>
        /// <param name="createForms">Creates the forms step, given the callback that returns to sign-in.</param>
        internal ShellViewModel(PolhemShellOptions options, IShellPreferenceStorage preferences, ShellLocalizer localizer,
            Func<Action, ViewModelBase> createConnection, Func<Action, ViewModelBase> createLogin,
            Func<Action, ViewModelBase> createForms)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(preferences);
            ArgumentNullException.ThrowIfNull(localizer);
            ArgumentNullException.ThrowIfNull(createConnection);
            ArgumentNullException.ThrowIfNull(createLogin);
            ArgumentNullException.ThrowIfNull(createForms);
            _options = options;
            _preferences = preferences;
            _localizer = localizer;
            _createLogin = createLogin;
            _createForms = createForms;

            var culture = localizer.Culture.Name;
            _selectedLanguage = Languages.FirstOrDefault(o => string.Equals(o.Code, culture, StringComparison.OrdinalIgnoreCase))
                ?? Languages[0];
            CurrentView = createConnection(NavigateToLogin);

            // The shell lives as long as the application, so this subscription needs no removal.
            localizer.CultureChanged += (_, _) => CurrentView.RefreshText();
        }

        /// <summary>Gets the application title.</summary>
        public string AppTitle => _options.AppTitle;

        /// <summary>Gets the languages the switch offers.</summary>
        public IReadOnlyList<ShellLanguageOption> Languages { get; } = ShellLanguage.Options;

        /// <summary>Gets whether the language switch is shown.</summary>
        public bool IsLanguageSwitchVisible
            => _options.AllowLanguageSwitch && CurrentView is not (FormsViewModel or OperatorConsoleViewModel);

        partial void OnSelectedLanguageChanged(ShellLanguageOption value)
        {
            if (value is null) return;

            _localizer.Culture = System.Globalization.CultureInfo.GetCultureInfo(value.Code);
            _preferences.Save(ShellPreferenceKeys.Language, value.Code);
        }

        private void NavigateToLogin()
            => CurrentView = _createLogin(NavigateToForms);

        private void NavigateToForms()
            => CurrentView = _createForms(NavigateToLoginAfterSignOut);

        private void NavigateToLoginAfterSignOut()
        {
            // Signing in made the account's culture the shell's language. Back on the sign-in screen the switch
            // decides again, so the screen shows the language the switch names.
            _localizer.Culture = System.Globalization.CultureInfo.GetCultureInfo(SelectedLanguage.Code);
            NavigateToLogin();
        }
    }
}
