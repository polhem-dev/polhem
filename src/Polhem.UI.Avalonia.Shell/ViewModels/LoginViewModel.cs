using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Polhem.UI.ApiBridge;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Preferences;

namespace Polhem.UI.Avalonia.Shell.ViewModels
{
    /// <summary>
    /// Second step: signs in to the company, storing the result on <see cref="ClientInfo"/>, then moves the shell on to
    /// the forms.
    /// </summary>
    /// <remarks>
    /// One <c>Login</c> call both authenticates the account and binds the session to the company for its lifetime.
    /// <para>
    /// The company starts as the last one signed in to on this device, else the application's default. A successful
    /// sign-in remembers it, and makes the account's culture the shell's language. With
    /// <see cref="PolhemShellOptions.HideCompanyField"/> the field is hidden and the default is always used.
    /// </para>
    /// </remarks>
    internal sealed partial class LoginViewModel : ViewModelBase
    {
        private readonly IShellPreferenceStorage _preferences;
        private readonly Func<string, string, string, Task<SignInResult>> _signIn;
        private readonly Action _onLoggedIn;
        private readonly bool _hideCompanyField;
        private readonly string _defaultCompanyId;

        /// <summary>Gets or sets the company id to sign in to.</summary>
        [ObservableProperty]
        public partial string CompanyId { get; set; }

        /// <summary>Gets or sets the user id.</summary>
        [ObservableProperty]
        public partial string UserId { get; set; }

        /// <summary>Gets or sets the password.</summary>
        [ObservableProperty]
        public partial string Password { get; set; }

        /// <summary>Gets whether the sign-in round trip is in flight.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsNotBusy))]
        public partial bool IsBusy { get; set; }

        /// <summary>
        /// Initializes a new instance that signs in through <see cref="ClientInfo.SystemApiConnector"/>.
        /// </summary>
        public LoginViewModel(PolhemShellOptions options, IShellPreferenceStorage preferences, Action onLoggedIn)
            : this(options, preferences, SignInAsync, onLoggedIn)
        {
        }

        /// <summary>
        /// Initializes a new instance with the call that signs in, so tests need no server.
        /// </summary>
        /// <param name="options">The application's options.</param>
        /// <param name="preferences">Where the last company is remembered.</param>
        /// <param name="signIn">Signs in with a user id, a password and a company id.</param>
        /// <param name="onLoggedIn">Invoked after a successful sign-in.</param>
        internal LoginViewModel(PolhemShellOptions options, IShellPreferenceStorage preferences,
            Func<string, string, string, Task<SignInResult>> signIn, Action onLoggedIn)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(preferences);
            ArgumentNullException.ThrowIfNull(signIn);
            ArgumentNullException.ThrowIfNull(onLoggedIn);
            _preferences = preferences;
            _signIn = signIn;
            _onLoggedIn = onLoggedIn;
            _hideCompanyField = options.HideCompanyField;
            _defaultCompanyId = options.DefaultCompanyId;

            SignInHint = options.SignInHint;
            SignInLinks = [.. options.SignInLinks];
            SignInLinksTitle = options.SignInLinksTitle;
            UserId = options.DefaultUserId;
            Password = options.DefaultPassword;
            var remembered = _hideCompanyField ? string.Empty : preferences.Load(ShellPreferenceKeys.CompanyId);
            CompanyId = string.IsNullOrWhiteSpace(remembered) ? options.DefaultCompanyId : remembered;
        }

        /// <summary>Gets whether the sign-in screen shows the company field.</summary>
        public bool ShowCompanyField => !_hideCompanyField;

        /// <summary>Gets the line shown under the title; empty shows none.</summary>
        public string SignInHint { get; }

        /// <summary>Gets whether <see cref="SignInHint"/> has text.</summary>
        public bool HasSignInHint => SignInHint.Length > 0;

        /// <summary>Gets the links shown at the foot of the screen; empty shows none.</summary>
        public IReadOnlyList<ShellLink> SignInLinks { get; }

        /// <summary>Gets whether <see cref="SignInLinks"/> has any link.</summary>
        public bool HasSignInLinks => SignInLinks.Count > 0;

        /// <summary>Gets the heading over the links; empty shows none.</summary>
        public string SignInLinksTitle { get; }

        /// <summary>Gets whether <see cref="SignInLinksTitle"/> has text.</summary>
        public bool HasSignInLinksTitle => SignInLinksTitle.Length > 0;

        /// <summary>Gets the inverse of <see cref="IsBusy"/>, bound to the inputs' <c>IsEnabled</c>.</summary>
        public bool IsNotBusy => !IsBusy;

        [RelayCommand]
        private async Task LoginAsync()
        {
            if (IsBusy) return;

            var companyId = (_hideCompanyField ? _defaultCompanyId : CompanyId)?.Trim() ?? string.Empty;
            if (companyId.Length == 0)
            {
                SetStatus("Status_CompanyEmpty", isError: true);
                return;
            }

            IsBusy = true;
            SetStatus("Status_Authenticating", isError: false);
            try
            {
                var result = await _signIn(UserId?.Trim() ?? string.Empty, Password ?? string.Empty, companyId)
                    .ConfigureAwait(true);

                if (!_hideCompanyField) { _preferences.Save(ShellPreferenceKeys.CompanyId, companyId); }
                ApplyAccountLanguage(result.Culture);
                SetStatus("Status_Welcome", isError: false, result.UserName);
                _onLoggedIn();
            }
            catch (Exception ex)
            {
                // Boundary: any failure is the viewer's to see; rethrowing from a command would end as an unobserved
                // task exception.
                SetStatus("Status_LoginFailed", isError: true, ex.Message);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private static void ApplyAccountLanguage(string culture)
        {
            if (string.IsNullOrWhiteSpace(culture)) return;

            CultureInfo info;
            try
            {
                info = CultureInfo.GetCultureInfo(culture);
            }
            catch (CultureNotFoundException)
            {
                // An unknown culture leaves the language as it was, as ClientInfo does for the process.
                return;
            }

            // IMPORTANT: ClientInfo.ApplyLoginResult set the culture inside the sign-in method, and an async method's
            // culture reverts when it returns. The forms screen is built further down this flow, and the menu and the
            // first form read the culture as they load, so it is set again here. The UI thread keeps it afterwards
            // through the callback ClientInfo posted.
            CultureInfo.CurrentCulture = info;
            CultureInfo.CurrentUICulture = info;
            ShellLocalizer.Current.Culture = info;
        }

        private static async Task<SignInResult> SignInAsync(string userId, string password, string companyId)
        {
            // ApplyLoginResult caches the company context and drops the previous tenant's definitions before any form
            // opens. ConfigureAwait(true) keeps the culture it posts on the UI thread.
            var connector = ClientInfo.SystemApiConnector;
            var login = await connector.LoginAsync(companyId, userId, password).ConfigureAwait(true);
            ClientInfo.ApplyLoginResult(login);

            return new SignInResult(login.UserName, ClientInfo.UserInfo?.Culture ?? string.Empty);
        }
    }
}
