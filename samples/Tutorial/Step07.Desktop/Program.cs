using Avalonia;

namespace Northwind.Desktop;

// #region main
internal static class Program
{
    // Windows needs a single-threaded apartment for native dialogs, drag and drop and the clipboard.
    [STAThread]
    public static void Main(string[] args)
        => AppBuilder.Configure<NorthwindApp>()
            .UsePlatformDetect()
            .WithInterFont()
            .StartWithClassicDesktopLifetime(args);
}
// #endregion
