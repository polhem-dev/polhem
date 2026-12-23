using System.ComponentModel;
using System.Data;
using System.Reflection;
using Avalonia.Controls;
using Polhem.Api.Client;
using Polhem.Api.Client.Connectors;
using Polhem.Api.Contracts.Form;
using Polhem.Api.Core.Messages.Form;
using Polhem.Definition;
using Polhem.Definition.Forms;
using Polhem.Definition.Layouts;
using Polhem.Tests.Shared;
using Polhem.UI.Avalonia.Controls.Editors;
using Polhem.UI.Avalonia.Views;

namespace Polhem.UI.Avalonia.UnitTests.Controls.Dialogs
{
    /// <summary>
    /// The password dialog, and how the list and the record of the login accounts open it.
    /// </summary>
    public class AccountPasswordTests
    {
        private static readonly Guid s_amyId = Guid.NewGuid();

        private static PasswordPanel CreatePanel(bool asksCurrent, Func<string, string, Task> submit)
            => new("OK", "amy Amy Chen", "Hint", asksCurrent, submit);

        [Fact]
        [DisplayName("Accepting sends both passwords, returns true and removes the overlay card")]
        public void ShowAsync_Accepted_ReturnsTrue()
        {
            using var scope = new InlineContinuationScope();
            var host = new OverlayTestHost();
            (string, string)? sent = null;
            var task = PasswordDialog.ShowAsync(host.Host, "Change password", CreatePanel(asksCurrent: true, (current, password) =>
            {
                sent = (current, password);
                return Task.CompletedTask;
            }));
            Assert.Equal("Change password", host.Title);
            var panel = host.Panel<PasswordPanel>();
            panel.Enter("old", "new", "new");

            InlineContinuationScope.Completed(panel.AcceptAsync());

            Assert.True(InlineContinuationScope.Completed(task));
            Assert.Equal(("old", "new"), sent);
            Assert.Empty(host.Overlay.Children);
        }

        [Fact]
        [DisplayName("Passwords that differ are reported and nothing is sent")]
        public void AcceptAsync_Mismatch_ShowsProblem()
        {
            using var culture = new CultureScope("en-US");
            using var scope = new InlineContinuationScope();
            var sent = false;
            var panel = CreatePanel(asksCurrent: false, (_, _) => { sent = true; return Task.CompletedTask; });
            panel.Enter(string.Empty, "new", "other");

            InlineContinuationScope.Completed(panel.AcceptAsync());

            Assert.Equal("The new passwords do not match.", panel.ErrorText);
            Assert.False(sent);
        }

        [Fact]
        [DisplayName("A refused password keeps the dialog open with the reason, and Cancel then returns false")]
        public void AcceptAsync_Refused_KeepsDialogOpen()
        {
            using var scope = new InlineContinuationScope();
            var host = new OverlayTestHost();
            var task = PasswordDialog.ShowAsync(host.Host, "T", CreatePanel(asksCurrent: false,
                (_, _) => throw new InvalidOperationException("Too short.")));
            var panel = host.Panel<PasswordPanel>();
            panel.Enter(string.Empty, "x", "x");

            InlineContinuationScope.Completed(panel.AcceptAsync());

            Assert.Equal("Too short.", panel.ErrorText);
            Assert.False(task.IsCompleted);
            panel.Cancel();
            Assert.False(InlineContinuationScope.Completed(task));
        }

        [Fact]
        [DisplayName("Reset password on the list sets the password of the selected account")]
        public void ListView_ResetPassword_SetsPasswordOfSelectedAccount()
        {
            using var scope = new InlineContinuationScope();
            var connector = new AccountConnector();
            var view = new ListView { Schema = BuildSchema(), FormConnector = connector };
            var host = new OverlayTestHost(view);
            InlineContinuationScope.Completed(view.InitializeAsync());
            var reset = PrivateField<Button>(view, "_resetPasswordButton");
            Assert.True(reset.IsVisible);
            Assert.False(reset.IsEnabled);
            Assert.False(PrivateField<Button>(view, "_deleteButton").IsVisible);
            SetPrivateField(view, "_selectedRowId", s_amyId);

            var task = InvokePrivateAsync(view, "OnResetPasswordClickedAsync");
            var panel = host.Panel<PasswordPanel>();
            panel.Enter(string.Empty, "new", "new");
            InlineContinuationScope.Completed(panel.AcceptAsync());

            InlineContinuationScope.Completed(task);
            Assert.Equal((s_amyId, "new"), Assert.Single(connector.Resets));
        }

        [Fact]
        [DisplayName("Another form's list has no Reset password and keeps Delete")]
        public void ListView_OtherForm_HasNoReset()
        {
            using var scope = new InlineContinuationScope();
            var view = new ListView { Schema = BuildSchema("Category"), FormConnector = new AccountConnector() };

            InlineContinuationScope.Completed(view.InitializeAsync());

            Assert.False(PrivateField<Button>(view, "_resetPasswordButton").IsVisible);
            Assert.True(PrivateField<Button>(view, "_deleteButton").IsVisible);
        }

        [Fact]
        [DisplayName("Saving a new account asks for its password before Saved, and cancelling still raises Saved")]
        public void FormView_SaveNew_AsksForPassword()
        {
            using var scope = new InlineContinuationScope();
            var (view, host, connector) = BuildRecord();
            InlineContinuationScope.Completed(view.NewAsync());
            var saved = 0;
            view.Saved += (_, _) => saved++;

            var task = InvokePrivateAsync(view, "OnSaveClickedAsync");

            Assert.Equal(1, connector.SaveCount);
            Assert.Equal(0, saved);
            host.Panel<PasswordPanel>().Cancel();
            InlineContinuationScope.Completed(task);
            Assert.Equal(1, saved);
            Assert.Empty(connector.Resets);
        }

        [Fact]
        [DisplayName("A new account whose page left the screen while it was saved raises Saved without asking for a password")]
        public void FormView_SaveNewOffScreen_RaisesSaved()
        {
            using var scope = new InlineContinuationScope();
            var connector = new AccountConnector();
            var view = CreateRecordView(connector);
            InlineContinuationScope.Completed(view.NewAsync());
            var saved = 0;
            view.Saved += (_, _) => saved++;

            InlineContinuationScope.Completed(InvokePrivateAsync(view, "OnSaveClickedAsync"));

            Assert.Equal(1, connector.SaveCount);
            Assert.Equal(1, saved);
        }

        [Fact]
        [DisplayName("Saving a changed account does not ask for a password")]
        public void FormView_SaveEdited_DoesNotAsk()
        {
            using var scope = new InlineContinuationScope();
            var (view, host, _) = BuildRecord();
            InlineContinuationScope.Completed(view.EditAsync(s_amyId));

            InlineContinuationScope.Completed(InvokePrivateAsync(view, "OnSaveClickedAsync"));

            Assert.Empty(host.Overlay.Children);
        }

        private static (FormView View, OverlayTestHost Host, AccountConnector Connector) BuildRecord()
        {
            var connector = new AccountConnector();
            var view = CreateRecordView(connector);
            return (view, new OverlayTestHost(view), connector);
        }

        private static FormView CreateRecordView(AccountConnector connector)
        {
            var schema = BuildSchema();
            return new FormView
            {
                Schema = schema,
                FormConnector = connector,
                Layout = FormLayoutGenerator.Generate(schema, SysProgIds.User),
            };
        }

        private static FormSchema BuildSchema(string progId = SysProgIds.User)
        {
            var schema = new FormSchema(progId, progId) { ListFields = "sys_id,sys_name" };
            var fields = schema.Tables!.Add(progId, progId).Fields!;
            fields.Add(SysFields.RowId, "Row Id", Polhem.Core.Data.FieldDbType.Guid);
            fields.Add(SysFields.Id, "Login id", Polhem.Core.Data.FieldDbType.String);
            fields.Add(SysFields.Name, "Name", Polhem.Core.Data.FieldDbType.String);
            return schema;
        }

        private static T PrivateField<T>(object view, string name)
            => (T)view.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(view)!;

        private static void SetPrivateField(object view, string name, object value)
            => view.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(view, value);

        private static Task InvokePrivateAsync(object view, string name)
            => (Task)view.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(view, null)!;

        private sealed class AccountConnector : FormApiConnector, IUserPasswordConnector
        {
            public AccountConnector() : base(PolhemApiClient.CreateLocal(EmptyServiceProvider.Instance), SysProgIds.User)
            {
            }

            public List<(Guid, string)> Resets { get; } = [];

            public int SaveCount { get; private set; }

            Task<IResetUserPasswordResponse> IUserPasswordConnector.ResetUserPasswordAsync(Guid rowId, string newPassword,
                CancellationToken cancellationToken)
            {
                Resets.Add((rowId, newPassword));
                return Task.FromResult<IResetUserPasswordResponse>(new ResetUserPasswordResponse());
            }

            public override Task<GetListResponse> GetListAsync(string selectFields = "",
                Polhem.Definition.Filters.FilterNode? filter = null, Polhem.Definition.Sorting.SortFieldCollection? sortFields = null,
                Polhem.Definition.Paging.PagingOptions? paging = null, CancellationToken cancellationToken = default)
                => Task.FromResult(new GetListResponse { Table = Account(new DataTable(SysProgIds.User)) });

            public override Task<GetDataResponse> GetDataAsync(Guid rowId, CancellationToken cancellationToken = default)
                => Task.FromResult(new GetDataResponse { DataSet = Record(accept: true) });

            public override Task<GetNewDataResponse> GetNewDataAsync(CancellationToken cancellationToken = default)
                => Task.FromResult(new GetNewDataResponse { DataSet = Record(accept: false) });

            public override Task<SaveResponse> SaveAsync(DataSet dataSet, CancellationToken cancellationToken = default)
            {
                SaveCount++;
                return Task.FromResult(new SaveResponse { DataSet = dataSet });
            }

            private static DataSet Record(bool accept)
            {
                var dataSet = new DataSet(SysProgIds.User);
                dataSet.Tables.Add(Account(new DataTable(SysProgIds.User)));
                if (accept) { dataSet.AcceptChanges(); }
                return dataSet;
            }

            private static DataTable Account(DataTable table)
            {
                table.Columns.Add(SysFields.RowId, typeof(Guid));
                table.Columns.Add(SysFields.Id, typeof(string));
                table.Columns.Add(SysFields.Name, typeof(string));
                table.Rows.Add(s_amyId, "amy", "Amy Chen");
                return table;
            }
        }
    }
}
