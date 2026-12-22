using System.Globalization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Api.Client;
using Polhem.UI.ApiBridge;
using Polhem.UI.ApiBridge.DependencyInjection;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Preferences;
using Polhem.UI.Avalonia.Shell.ViewModels;
using Polhem.UI.Avalonia.Shell.Views;
using Polhem.UI.Avalonia.Themes;
using Polhem.UI.Core;
using Semi.Avalonia;
using Semi.Avalonia.DataGrid;

namespace Polhem.UI.Avalonia.Shell
{
    /// <summary>
    /// The Avalonia application of the shell: connect to a Polhem backend, sign in to a company, and open the forms
    /// of the server's menu, each in a tab.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A platform head starts it like any Avalonia application, with <c>AppBuilder.Configure&lt;T&gt;()</c>. An
    /// application derives from it and overrides <see cref="CreateOptions"/> to give its title and the values the
    /// screens start with; the shell itself names no application.
    /// </para>
    /// <para>
    /// The shell applies the Semi theme recoloured by <see cref="VisualStudioTheme"/>, the definition editor's colours
    /// (light by default; the forms screen has a light/dark switch), registers the
    /// API bridge as <see cref="UIServices.Provider"/>, and configures <see cref="ClientInfo"/> for a remote
    /// backend with <see cref="PolhemShellOptions.DefaultApiKey"/> as the first-run key. Fonts are the head's choice, so the
    /// shell adds none.
    /// </para>
    /// </remarks>
    public class ShellApplication : Application
    {
        /// <summary>
        /// Gets or sets a callback that adjusts the options after <see cref="CreateOptions"/>, for what differs per
        /// platform head, such as the preference storage of a browser head.
        /// </summary>
        public Action<PolhemShellOptions>? ConfigureOptions { get; set; }

        /// <summary>
        /// Gets the options in effect, available once <see cref="Initialize"/> has run.
        /// </summary>
        protected PolhemShellOptions? Options { get; private set; }

        /// <summary>
        /// Returns the application's options. The default returns <see cref="PolhemShellOptions"/> with its defaults.
        /// </summary>
        protected virtual PolhemShellOptions CreateOptions() => new();

        /// <inheritdoc/>
        public override void Initialize()
        {
            var options = CreateOptions();
            ConfigureOptions?.Invoke(options);
            Options = options;
            // NOTE: the name must be set here, before the platform builds its menus; the macOS application menu
            // reads it once and shows "Avalonia Application" otherwise.
            Name = options.AppTitle;

            RequestedThemeVariant = options.DefaultThemeVariant;
            Styles.Add(new SemiTheme());
            Styles.Add(new DataGridSemiTheme());
            VisualStudioTheme.Apply(this);
            DataTemplates.Add(new ShellViewLocator());
        }

        /// <inheritdoc/>
        public override void OnFrameworkInitializationCompleted()
        {
            var options = Options ?? throw new InvalidOperationException("Initialize has not run.");

            // Before any view model reads them: the connection screen pre-fills the stored key.
            ClientInfo.SupportedConnectTypes = SupportedConnectTypes.Remote;
            ClientInfo.ApplyApiKey(options.DefaultApiKey);

            // The views resolve their connector, definitions and user context from the provider; the bridge reads
            // them from ClientInfo, so this registration holds across the connection, sign-in and company steps.
            UIServices.Provider = new ServiceCollection().AddPolhemUIApiBridge().BuildServiceProvider();

            var preferences = options.PreferenceStorage ?? new FileShellPreferenceStorage(options.ResolveStorageName());
            var remembered = options.AllowLanguageSwitch ? preferences.Load(ShellPreferenceKeys.Language) : string.Empty;
            ShellLocalizer.Current.Culture = CultureInfo.GetCultureInfo(
                ShellLanguage.ResolveInitial(
                    ShellLanguage.FindArgument(Environment.GetCommandLineArgs()), remembered, options.DefaultLanguage,
                    CultureInfo.CurrentUICulture));
            SemiLocale.Apply(this, ShellLocalizer.Current.Culture);
            // The shell's language is the process culture too, so the calls made before sign-in ask the server for
            // their messages in it: a failed sign-in is then reported in the language on screen.
            ClientInfo.ApplyCulture(ShellLocalizer.Current.Culture.Name);
            // The application lives as long as the process, so this subscription needs no removal.
            ShellLocalizer.Current.CultureChanged += (_, _) =>
            {
                SemiLocale.Apply(this, ShellLocalizer.Current.Culture);
                ClientInfo.ApplyCulture(ShellLocalizer.Current.Culture.Name);
            };

            var viewModel = new ShellViewModel(options, preferences, IsOperatorRequested(Environment.GetCommandLineArgs()));
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.MainWindow = new ShellWindow(viewModel);
            }
            else if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
            {
                singleView.MainView = new ShellView { DataContext = viewModel };
            }

            base.OnFrameworkInitializationCompleted();
        }

        /// <summary>The startup argument that opens the deployment operator's sign-in instead of the company one.</summary>
        internal const string OperatorArgument = "--operator";

        /// <summary>Returns whether the command line asks for the operator sign-in.</summary>
        /// <param name="args">The command line, the program path first.</param>
        /// <returns><see langword="true"/> when an argument after the program path is <see cref="OperatorArgument"/>.</returns>
        internal static bool IsOperatorRequested(IReadOnlyList<string> args)
        {
            ArgumentNullException.ThrowIfNull(args);
            return args.Skip(1).Any(a => string.Equals(a, OperatorArgument, StringComparison.OrdinalIgnoreCase));
        }
    }
}
