using System.ComponentModel;
using Avalonia.Threading;
using Polhem.Api.Client;
using Polhem.UI.Avalonia.Shell.Navigation;
using Polhem.UI.Avalonia.Shell.ViewModels;

namespace Polhem.UI.Avalonia.Shell.UnitTests;

[Collection(AvaloniaControlsCollection.Name)]
public class FormsViewModelTests(HeadlessSessionFixture session)
{
    private static readonly PolhemShellOptions s_options = new() { AppTitle = "Demo" };

    private static Task<IReadOnlyList<NavItem>> NoMenu() => Task.FromResult<IReadOnlyList<NavItem>>([]);

    [Fact]
    [DisplayName("Sign out ends the session and then returns to sign-in")]
    public async Task SignOut_ServerAnswers_EndsSessionThenNavigates()
    {
        var steps = new List<string>();
        var vm = new FormsViewModel(s_options, NoMenu,
            () => { steps.Add("signOut"); return Task.CompletedTask; },
            () => steps.Add("navigated"));

        await vm.SignOutCommand.ExecuteAsync(null);

        Assert.Equal(["signOut", "navigated"], steps);
    }

    [Fact]
    [DisplayName("Sign out returns to sign-in even when the server does not answer")]
    public async Task SignOut_ServerFails_StillNavigates()
    {
        var navigated = false;
        var vm = new FormsViewModel(s_options, NoMenu,
            () => Task.FromException(new InvalidOperationException("server restarted")),
            () => navigated = true);

        await vm.SignOutCommand.ExecuteAsync(null);

        Assert.True(navigated);
    }

    [Fact]
    [DisplayName("A session the server ended leaves the forms for the sign-in step, once")]
    public Task SessionRejected_ReturnsToSignInOnce() => session.RunAsync(async () =>
    {
        var client = PolhemApiClient.CreateLocal(new NoServices());
        client.Session.SignIn(new ApiSessionCredentials(Guid.NewGuid(), [], string.Empty));
        var steps = new List<string>();
        _ = new FormsViewModel(s_options, NoMenu,
            () => { steps.Add("signOut"); return Task.CompletedTask; },
            () => steps.Add("navigated"), client);

        // The client raises the event on the thread of the refused call; two calls may be refused at once.
        await Task.Run(() =>
        {
            client.OnSessionRejected(client.Session.Credentials);
            client.OnSessionRejected(client.Session.Credentials);
        });
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["signOut", "navigated"], steps);
    });

    private sealed class NoServices : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }

    [Fact]
    [DisplayName("A failed menu load shows as a header row instead of faulting")]
    public async Task MenuLoaded_LoadFails_AddsHeaderRow()
    {
        var vm = new FormsViewModel(s_options,
            () => Task.FromException<IReadOnlyList<NavItem>>(new InvalidOperationException("boom")),
            () => Task.CompletedTask, () => { });

        await vm.MenuLoaded;

        var row = Assert.Single(vm.NavItems);
        Assert.True(row.IsHeader);
        Assert.Contains("boom", row.Title, StringComparison.Ordinal);
    }

    [Fact]
    [DisplayName("The menu button closes an open navigation pane and opens it again")]
    public void TogglePane_Twice_ClosesThenOpens()
    {
        var vm = new FormsViewModel(s_options, NoMenu, () => Task.CompletedTask, () => { });

        vm.TogglePaneCommand.Execute(null);
        var afterFirst = vm.IsPaneOpen;
        vm.TogglePaneCommand.Execute(null);

        Assert.False(afterFirst);
        Assert.True(vm.IsPaneOpen);
    }

    [Fact]
    [DisplayName("The loaded menu rows appear in the order the menu returned them")]
    public async Task MenuLoaded_LoadSucceeds_AddsRowsInOrder()
    {
        NavItem[] rows = [NavItem.Header("Sales"), NavItem.Form("Orders", "Order")];
        var vm = new FormsViewModel(s_options, () => Task.FromResult<IReadOnlyList<NavItem>>(rows),
            () => Task.CompletedTask, () => { });

        await vm.MenuLoaded;

        Assert.Equal(rows, vm.NavItems);
        Assert.Equal("Demo", vm.AppTitle);
    }
}
