using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Polhem.Api.Contracts.Form;
using Polhem.Api.Core.Messages.Form;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Settings;
using Polhem.UI.Avalonia.Shell.Navigation;
using Polhem.UI.Avalonia.Shell.ViewModels;
using Polhem.UI.Avalonia.Shell.Views;
using Polhem.UI.Core;

namespace Polhem.UI.Avalonia.Shell.UnitTests;

/// <summary>The page on which a company of a group manages the head company's accounts that may enter it.</summary>
[Collection(AvaloniaControlsCollection.Name)]
public class GroupAccountsViewTests(HeadlessSessionFixture session)
{
    [Theory]
    [InlineData(1000)]
    [InlineData(400)]
    [DisplayName("The page lists the accounts with their roles and status in a wide and a narrow window, with one button each")]
    public Task Accounts_Width_ShowsEveryAccount(double width) => session.RunAsync(() =>
    {
        var window = Show(new GroupAccountsViewModel(new Connector(), new Context(PermissionActions.Update)), width);

        var texts = window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToList();
        foreach (var expected in new[]
        {
            "Subsidiary A (a)", "amy", "bob",
            string.Join(UIText.Get(PolhemUIText.CriteriaValueSeparator), "Sales", "Buyer"),
            UIText.Get(PolhemUIText.GroupAccountNoRoles),
            UIText.Get(PolhemUIText.CompanyAccessGranted),
            UIText.Get(PolhemUIText.GroupAccountDisabled),
        })
            Assert.Contains(expected, texts);
        Assert.Equal(2, Toggles(window));
        window.Close();
    });

    [Fact]
    [DisplayName("A user who may only read accounts has no buttons")]
    public Task Accounts_WithoutUpdate_HasNoButtons() => session.RunAsync(() =>
    {
        var window = Show(new GroupAccountsViewModel(new Connector(), new Context(PermissionActions.Read)), 1000);

        Assert.Equal(0, Toggles(window));
        window.Close();
    });

    [Fact]
    [DisplayName("The button turns the access off, and a refusal is shown while the list stays")]
    public async Task Toggle_ChangesAccessOrShowsReason()
    {
        var connector = new Connector();
        var vm = new GroupAccountsViewModel(connector, context: null);
        await vm.Loaded;

        await vm.ToggleCommand.ExecuteAsync(vm.Rows![0]);
        Assert.False(vm.Rows[0].Account.Enabled);
        Assert.Empty(vm.Status);

        connector.Failure = "Not in this mode.";
        await vm.ToggleCommand.ExecuteAsync(vm.Rows[0]);
        Assert.Equal("Not in this mode.", vm.Status);
        Assert.True(vm.IsError);
        Assert.Equal(2, vm.Rows.Count);

        // The head company deleted the grant meanwhile.
        connector.Accounts.RemoveAt(0);
        await vm.ToggleCommand.ExecuteAsync(vm.Rows[0]);
        Assert.Equal("bob", Assert.Single(vm.Rows).Account.UserId);
        Assert.Equal("Not in this mode.", vm.Status);
    }

    [Fact]
    [DisplayName("The menu has the page after the account form only when it is offered")]
    public void WithGroupAccounts_AddsRowWhenOffered()
    {
        NavItem[] rows = [NavItem.Header("System"), NavItem.Form("Users", SysProgIds.User), NavItem.Form("Roles", SysProgIds.Role)];

        Assert.Equal([string.Empty, SysProgIds.User, "User-GroupAccounts", SysProgIds.Role],
            NavMenuBuilder.WithGroupAccounts(rows, isOffered: true).Select(row => row.ProgId));
        Assert.Same(rows, NavMenuBuilder.WithGroupAccounts(rows, isOffered: false));
    }

    private static int Toggles(Window window)
        => window.GetVisualDescendants().OfType<Button>().Count(b => b.IsEffectivelyVisible && b.Classes.Contains("toggle"));

    private static Window Show(GroupAccountsViewModel vm, double width)
    {
        var window = new Window { Width = width, Height = 700, Content = new GroupAccountsView { DataContext = vm } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private sealed class Context(PermissionActions granted) : IUserContext
    {
        public UserInfo? User => null;

        public IReadOnlyDictionary<string, PermissionActions>? Capabilities => null;

        public IReadOnlyDictionary<string, PermissionActions>? ProgramCapabilities { get; }
            = new Dictionary<string, PermissionActions> { [SysProgIds.User] = granted };

        public CompanyInfo? Company { get; } = new() { CompanyId = "a", CompanyName = "Subsidiary A" };

        public string DefaultLanguage => string.Empty;
    }

    private sealed class Connector : IGroupAccessConnector
    {
        public List<GroupAccountSummary> Accounts { get; } =
        [
            new() { RowId = Guid.NewGuid(), UserId = "amy", UserName = "Amy Chen", RoleNames = ["Sales", "Buyer"], AccountEnabled = true, Enabled = true },
            new() { RowId = Guid.NewGuid(), UserId = "bob", UserName = "Bob Lin", AccountEnabled = true },
        ];

        public string? Failure { get; set; }

        public Task<IGetGroupAccountsResponse> GetGroupAccountsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IGetGroupAccountsResponse>(new GetGroupAccountsResponse { Accounts = Accounts });

        public Task<ISetGroupAccountEnabledResponse> SetGroupAccountEnabledAsync(Guid rowId, bool enabled, CancellationToken cancellationToken = default)
        {
            if (Failure is not null) { throw new InvalidOperationException(Failure); }
            Accounts.Single(account => account.RowId == rowId).Enabled = enabled;
            return Task.FromResult<ISetGroupAccountEnabledResponse>(new SetGroupAccountEnabledResponse());
        }

        public Task<IGetCompanyAccessResponse> GetCompanyAccessAsync(Guid rowId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<ISetCompanyAccessResponse> SetCompanyAccessAsync(Guid rowId, IEnumerable<string> addedCompanyIds,
            IEnumerable<string> removedCompanyIds, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
