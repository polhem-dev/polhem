using System.ComponentModel;
using System.Data;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Polhem.Api.Client;
using Polhem.Api.Client.Connectors;
using Polhem.Api.Contracts.Form;
using Polhem.Api.Core.Messages.Form;
using Polhem.Definition;
using Polhem.Definition.Forms;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Tests.Shared;
using Polhem.UI.Avalonia.Controls.Editors;
using Polhem.UI.Avalonia.Views;
using Polhem.UI.Core;

namespace Polhem.UI.Avalonia.UnitTests.Controls.Dialogs
{
    /// <summary>
    /// The dialog that sets which companies an account may enter, and how the list of the login accounts opens it.
    /// </summary>
    public class CompanyAccessTests
    {
        private static readonly Guid s_amyId = Guid.NewGuid();

        [Theory]
        [InlineData(SysProgIds.User, true, true)]
        [InlineData(SysProgIds.User, false, false)]
        [InlineData("Category", true, false)]
        [DisplayName("Only the account list of the head company offers Company access")]
        public void ListView_CompanyAccess_OfferedInHeadCompany(string progId, bool isHead, bool expected)
        {
            using var scope = new InlineContinuationScope();
            var view = CreateList(new GroupConnector(), isHead, progId);

            InlineContinuationScope.Completed(view.InitializeAsync());

            Assert.Equal(expected, PrivateField<Button>(view, "_companyAccessButton").IsVisible);
        }

        [Fact]
        [DisplayName("The dialog locks the head company, and ticking another company sends only that one")]
        public void ListView_CompanyAccess_SendsTickedCompany()
        {
            using var culture = new CultureScope("en-US");
            using var scope = new InlineContinuationScope();
            var connector = new GroupConnector();
            var (host, task) = Open(connector);
            Assert.Equal("Companies \"amy\" may enter", host.Title);
            var panel = host.Panel<CompanyAccessPanel>();
            Assert.Equal([true, true, true, false], panel.GetBoxes().Select(box => box.IsChecked == true));
            Assert.Equal([false, true, true, true], panel.GetBoxes().Select(box => box.IsEnabled));

            panel.GetBoxes()[3].IsChecked = true;
            InlineContinuationScope.Completed(panel.SaveAsync());

            InlineContinuationScope.Completed(task);
            var (rowId, added, removed) = Assert.Single(connector.Changes);
            Assert.Equal(s_amyId, rowId);
            Assert.Equal(["c"], added);
            Assert.Empty(removed);
        }

        [Fact]
        [DisplayName("Clearing a company asks first, and the grant is deleted only when the user goes ahead")]
        public void SaveAsync_Clear_AsksFirst()
        {
            using var scope = new InlineContinuationScope();
            var connector = new GroupConnector();
            var (host, task) = Open(connector);
            var panel = host.Panel<CompanyAccessPanel>();
            panel.GetBoxes()[1].IsChecked = false;

            var save = panel.SaveAsync();
            Question(host).Cancel();
            InlineContinuationScope.Completed(save);
            Assert.Empty(connector.Changes);
            Assert.False(task.IsCompleted);

            save = panel.SaveAsync();
            ConfirmButton(Question(host)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            InlineContinuationScope.Completed(save);
            InlineContinuationScope.Completed(task);
            Assert.Equal(["a"], Assert.Single(connector.Changes).Removed);
        }

        [Fact]
        [DisplayName("A refused change keeps the dialog open with the reason")]
        public void SaveAsync_Refused_KeepsDialogOpen()
        {
            using var scope = new InlineContinuationScope();
            var (host, task) = Open(new GroupConnector { Failure = "Taken there." });
            var panel = host.Panel<CompanyAccessPanel>();
            panel.GetBoxes()[3].IsChecked = true;

            InlineContinuationScope.Completed(panel.SaveAsync());

            Assert.Equal("Taken there.", panel.ErrorText);
            Assert.False(task.IsCompleted);
            panel.Cancel();
            InlineContinuationScope.Completed(task);
        }

        private static Button ConfirmButton(ConfirmPanel panel)
            => ((DockPanel)panel.Content!).Children.OfType<StackPanel>().Single().Children.OfType<Button>().Single(b => b.Classes.Contains("Danger"));

        private static ConfirmPanel Question(OverlayTestHost host)
            => host.Overlay.Children.OfType<Border>().Select(backdrop => ((Border)backdrop.Child!).Child).OfType<Panel>()
                .SelectMany(body => body.Children).OfType<ConfirmPanel>().Single();

        private static (OverlayTestHost Host, Task Task) Open(GroupConnector connector)
        {
            var view = CreateList(connector, isHead: true);
            var host = new OverlayTestHost(view);
            InlineContinuationScope.Completed(view.InitializeAsync());
            view.GetType().BaseType!.GetField("_selectedRowId", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(view, s_amyId);
            var task = (Task)typeof(ListView).GetMethod("OnCompanyAccessClickedAsync", BindingFlags.NonPublic | BindingFlags.Instance)!
                .Invoke(view, null)!;
            return (host, task);
        }

        private static AccountList CreateList(GroupConnector connector, bool isHead, string progId = SysProgIds.User)
        {
            var schema = new FormSchema(progId, progId) { ListFields = "sys_id,sys_name" };
            var fields = schema.Tables!.Add(progId, progId).Fields!;
            fields.Add(SysFields.RowId, "Row Id", Polhem.Core.Data.FieldDbType.Guid);
            fields.Add(SysFields.Id, "Login id", Polhem.Core.Data.FieldDbType.String);
            fields.Add(SysFields.Name, "Name", Polhem.Core.Data.FieldDbType.String);
            return new AccountList(isHead) { Schema = schema, FormConnector = connector };
        }

        private static T PrivateField<T>(object view, string name)
            => (T)typeof(ListView).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(view)!;

        private sealed class AccountList(bool isHead) : ListView
        {
            protected override IUserContext ResolveUserContext() => new Context(new CompanyInfo { CompanyId = "hq", IsHeadCompany = isHead });
        }

        private sealed class Context(CompanyInfo company) : IUserContext
        {
            public UserInfo? User => null;

            public IReadOnlyDictionary<string, PermissionActions>? Capabilities => null;

            public CompanyInfo Company => company;

            public string DefaultLanguage => string.Empty;
        }

        private sealed class GroupConnector : FormApiConnector, IGroupAccessConnector
        {
            public GroupConnector() : base(PolhemApiClient.CreateLocal(EmptyServiceProvider.Instance), SysProgIds.User)
            {
            }

            public string? Failure { get; init; }

            public List<(Guid RowId, string[] Added, string[] Removed)> Changes { get; } = [];

            Task<IGetCompanyAccessResponse> IGroupAccessConnector.GetCompanyAccessAsync(Guid rowId, CancellationToken cancellationToken)
                => Task.FromResult<IGetCompanyAccessResponse>(new GetCompanyAccessResponse
                {
                    Companies =
                    [
                        new() { CompanyId = "hq", CompanyName = "Head Office", IsHeadCompany = true },
                        new() { CompanyId = "a", CompanyName = "Subsidiary A", Granted = true, Enabled = true },
                        new() { CompanyId = "b", CompanyName = "Subsidiary B", Granted = true },
                        new() { CompanyId = "c", CompanyName = "Subsidiary C" },
                    ],
                });

            Task<ISetCompanyAccessResponse> IGroupAccessConnector.SetCompanyAccessAsync(Guid rowId, IEnumerable<string> addedCompanyIds,
                IEnumerable<string> removedCompanyIds, CancellationToken cancellationToken)
            {
                if (Failure is not null) { throw new InvalidOperationException(Failure); }
                Changes.Add((rowId, [.. addedCompanyIds], [.. removedCompanyIds]));
                return Task.FromResult<ISetCompanyAccessResponse>(new SetCompanyAccessResponse());
            }

            public override Task<GetListResponse> GetListAsync(string selectFields = "",
                Polhem.Definition.Filters.FilterNode? filter = null, Polhem.Definition.Sorting.SortFieldCollection? sortFields = null,
                Polhem.Definition.Paging.PagingOptions? paging = null, CancellationToken cancellationToken = default)
            {
                var table = new DataTable(SysProgIds.User);
                table.Columns.Add(SysFields.RowId, typeof(Guid));
                table.Columns.Add(SysFields.Id, typeof(string));
                table.Columns.Add(SysFields.Name, typeof(string));
                table.Rows.Add(s_amyId, "amy", "Amy Chen");
                return Task.FromResult(new GetListResponse { Table = table });
            }
        }
    }
}
