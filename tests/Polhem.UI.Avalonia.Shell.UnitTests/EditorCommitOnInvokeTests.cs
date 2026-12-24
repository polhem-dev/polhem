using System.ComponentModel;
using System.Data;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Polhem.Api.Client;
using Polhem.Api.Client.Connectors;
using Polhem.Api.Core.Messages.Form;
using Polhem.Core.Data;
using Polhem.Definition;
using Polhem.Definition.Forms;
using Polhem.Definition.Language;
using Polhem.Definition.Layouts;
using Polhem.Definition.Numbers;
using Polhem.UI.Avalonia.Controls.Editors;
using Polhem.UI.Avalonia.Views;
using Polhem.UI.Core.DataObjects;

namespace Polhem.UI.Avalonia.Shell.UnitTests;

/// <summary>
/// A button invoked through the accessibility API leaves the focus in the editor, which commits only when it loses it.
/// These tests need real focus, so they run in the headless session.
/// </summary>
[Collection(AvaloniaControlsCollection.Name)]
public class EditorCommitOnInvokeTests(HeadlessSessionFixture session)
{
    private const string TestProgId = "Category";

    private static void Invoke(Window window, string caption)
    {
        var button = window.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Equals(b.Content, caption));
        ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(button)).Invoke();
        Dispatcher.UIThread.RunJobs();
    }

    private static TextEdit TypeIntoFocused(Window window, string original, string text)
    {
        var editor = window.GetVisualDescendants().OfType<TextEdit>().Single(e => e.Text == original);
        Assert.True(editor.Focus());
        editor.Text = text;
        return editor;
    }

    private static Window Show(Control content)
    {
        var window = new Window { Width = 1000, Height = 700, Content = content };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [Fact]
    [DisplayName("Save invoked through accessibility stores the value of the editor that still has the focus")]
    public Task Save_InvokedThroughAccessibility_StoresFocusedEditor() => session.RunAsync(async () =>
    {
        var schema = new FormSchema(TestProgId, TestProgId);
        var master = schema.Tables!.Add(TestProgId, TestProgId);
        master.Fields!.Add(SysFields.RowId, "Row Id", FieldDbType.Guid);
        master.Fields.Add("sys_name", "Name", FieldDbType.String);
        var connector = new RecordingConnector();
        var view = new OfflineFormView { Schema = schema, FormConnector = connector, Layout = FormLayoutGenerator.Generate(schema, TestProgId) };
        var window = Show(view);
        await view.NewAsync();
        Dispatcher.UIThread.RunJobs();
        TypeIntoFocused(window, "before", "after");

        Invoke(window, UIText.Get(PolhemUIText.Save));

        Assert.Equal("after", connector.SavedName);
        window.Close();
    });

    [Fact]
    [DisplayName("OK invoked through accessibility commits the value of the editor that still has the focus")]
    public Task RowEditOk_InvokedThroughAccessibility_CommitsFocusedEditor() => session.RunAsync(() =>
    {
        var schema = new FormSchema("Employee", "Employee");
        schema.Tables!.Add("Employee", "Employee").Fields!.Add("emp_name", "Name", FieldDbType.String);
        schema.Tables.Add("EmployeePhone", "Phones").Fields!.Add("phone", "Phone", FieldDbType.String);
        var dataObject = new FormDataObject(schema);
        dataObject.InitializeNewMaster();
        var row = dataObject.DataSet.Tables["EmployeePhone"]!.Rows.Add("before");
        var layout = new LayoutGrid("EmployeePhone", "Phones");
        layout.Columns!.Add(new LayoutColumn("phone", "Phone", ControlType.TextEdit));
        var panel = new RowEditPanel();
        panel.Bind(dataObject, layout, row);
        var window = Show(panel);
        TypeIntoFocused(window, "before", "after");

        Invoke(window, UIText.Get(PolhemUIText.Ok));

        Assert.Equal("after", row["phone"]);
        window.Close();
    });

    private sealed class OfflineFormView : FormView
    {
        protected override Task<RoundingContext> ResolveRoundingContextAsync(CancellationToken cancellationToken)
            => Task.FromResult(new RoundingContext());
    }

    private sealed class RecordingConnector() : FormApiConnector(PolhemApiClient.CreateLocal(new EmptyServices()), TestProgId)
    {
        public string? SavedName { get; private set; }

        public override Task<GetNewDataResponse> GetNewDataAsync(CancellationToken cancellationToken = default)
        {
            var table = new DataTable(TestProgId);
            table.Columns.Add(SysFields.RowId, typeof(Guid));
            table.Columns.Add("sys_name", typeof(string));
            table.Rows.Add(Guid.NewGuid(), "before");
            var dataSet = new DataSet(TestProgId);
            dataSet.Tables.Add(table);
            return Task.FromResult(new GetNewDataResponse { DataSet = dataSet });
        }

        public override Task<SaveResponse> SaveAsync(DataSet dataSet, CancellationToken cancellationToken = default)
        {
            SavedName = (string)dataSet.Tables[TestProgId]!.Rows[0]["sys_name"];
            return Task.FromResult(new SaveResponse());
        }
    }

    private sealed class EmptyServices : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }
}
