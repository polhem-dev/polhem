using System.ComponentModel;
using Polhem.UI.Avalonia.Shell.Localization;
using Polhem.UI.Avalonia.Shell.Preferences;
using Polhem.UI.Avalonia.Shell.ViewModels;

namespace Polhem.UI.Avalonia.Shell.UnitTests;

/// <summary>
/// The operator mode of the shell, which <c>--operator</c> turns on: the sign-in screen, the console, and the
/// command-line switch.
/// </summary>
public class OperatorSignInTests
{
    private static readonly PolhemShellOptions s_options = new()
    {
        AppTitle = "Demo",
        DefaultCompanyId = "DEFAULT",
        DefaultUserId = "demo",
        DefaultPassword = "secret",
        SignInLinks = { new ShellLink("Help", new Uri("https://example.invalid/help")) },
    };

    private static readonly string[] s_operatorArgs = ["app", "--operator"];
    private static readonly string[] s_operatorArgUpper = ["app", "--OPERATOR"];
    private static readonly string[] s_programPathOnly = ["--operator"];
    private static readonly string[] s_regularArgs = ["app", "Language=en"];

    [Fact]
    [DisplayName("The operator sign-in screen hides the company field and offers no links and no default credentials")]
    public void Constructor_Operator_HidesCompanyLinksAndDefaults()
    {
        var vm = new LoginViewModel(s_options, new MemoryPreferences(), NeverCalled, () => { }, operatorSignIn: true);

        Assert.True(vm.IsOperator);
        Assert.False(vm.IsRegular);
        Assert.False(vm.ShowCompanyField);
        Assert.False(vm.HasSignInLinks);
        Assert.Equal(string.Empty, vm.UserId);
        Assert.Equal(string.Empty, vm.Password);
        Assert.Contains("Demo", vm.OperatorTitle, StringComparison.Ordinal);
    }

    [Fact]
    [DisplayName("An operator sign-in passes no company and remembers none")]
    public async Task Login_Operator_PassesNoCompanyAndRemembersNone()
    {
        var preferences = new MemoryPreferences();
        string? company = null;
        var loggedIn = false;
        var vm = new LoginViewModel(s_options, preferences,
            (_, _, c) => { company = c; return Task.FromResult(new SignInResult("Ops", string.Empty)); },
            () => loggedIn = true, operatorSignIn: true)
        {
            UserId = " ops1 ",
            Password = "pw",
        };

        await vm.LoginCommand.ExecuteAsync(null);

        Assert.True(loggedIn);
        Assert.Equal(string.Empty, company);
        Assert.Equal(string.Empty, preferences.Load(ShellPreferenceKeys.CompanyId));
    }

    [Fact]
    [DisplayName("Signing out of the operator console returns to sign-in even when the server cannot be reached")]
    public async Task SignOut_ServerFails_StillSignsOut()
    {
        var signedOut = false;
        var vm = new OperatorConsoleViewModel(s_options, "Ops",
            () => Task.FromException(new HttpRequestException("offline")), () => signedOut = true, new FakeOperatorConsoleServer());

        await vm.SignOutCommand.ExecuteAsync(null);

        Assert.True(signedOut);
        Assert.Contains("Ops", vm.OperatorCaption, StringComparison.Ordinal);
    }

    [Fact]
    [DisplayName("The shell hides the language switch on the operator console")]
    public void LanguageSwitch_OperatorConsole_Hidden()
    {
        Action? onConnected = null;
        Action? onLoggedIn = null;
        var shell = new ShellViewModel(s_options, new MemoryPreferences(), new ShellLocalizer(),
            connected => { onConnected = connected; return new LoginViewModel(s_options, new MemoryPreferences(), NeverCalled, () => { }); },
            loggedIn => { onLoggedIn = loggedIn; return new LoginViewModel(s_options, new MemoryPreferences(), NeverCalled, loggedIn, operatorSignIn: true); },
            signedOut => new OperatorConsoleViewModel(s_options, "Ops", () => Task.CompletedTask, signedOut, new FakeOperatorConsoleServer()));

        onConnected!();
        Assert.True(Assert.IsType<LoginViewModel>(shell.CurrentView).IsOperator);
        Assert.True(shell.IsLanguageSwitchVisible);

        onLoggedIn!();

        Assert.IsType<OperatorConsoleViewModel>(shell.CurrentView);
        Assert.False(shell.IsLanguageSwitchVisible);
    }

    [Fact]
    [DisplayName("--operator after the program path asks for the operator sign-in, in any case")]
    public void IsOperatorRequested_OperatorArgument_ReturnsTrue()
    {
        Assert.True(ShellApplication.IsOperatorRequested(s_operatorArgs));
        Assert.True(ShellApplication.IsOperatorRequested(s_operatorArgUpper));
    }

    [Fact]
    [DisplayName("Without --operator after the program path the shell signs in a company account")]
    public void IsOperatorRequested_NoArgument_ReturnsFalse()
    {
        Assert.False(ShellApplication.IsOperatorRequested(s_regularArgs));
        Assert.False(ShellApplication.IsOperatorRequested(s_programPathOnly));
    }

    private static Task<SignInResult> NeverCalled(string userId, string password, string companyId)
        => throw new InvalidOperationException("The sign-in must not run.");

    private sealed class MemoryPreferences : IShellPreferenceStorage
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

        public string Load(string key) => _values.TryGetValue(key, out var value) ? value : string.Empty;
        public void Save(string key, string value) => _values[key] = value;
    }
}
