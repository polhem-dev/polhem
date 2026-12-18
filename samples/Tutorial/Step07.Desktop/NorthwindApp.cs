using Polhem.UI.Avalonia.Shell;

namespace Northwind.Desktop;

// The framework's desktop shell: connect, sign in, and open the forms of the server's menu.
// #region app
public class NorthwindApp : ShellApplication
{
    protected override PolhemShellOptions CreateOptions() => new()
    {
        AppTitle = "Northwind",
        DefaultEndpoint = "http://localhost:5180/api",
        DefaultApiKey = "tutorial",
        DefaultCompanyId = "northwind",
        DefaultUserId = "admin",
    };
}
// #endregion
