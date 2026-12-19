using System.ComponentModel;
using Polhem.Api.Contracts.Form;
using System.Data;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Polhem.Api.Client.Connectors;
using Polhem.Api.Core.Messages.Form;
using Polhem.Core.Data;
using Polhem.Definition;
using Polhem.Definition.Forms;
using Polhem.Definition.Layouts;
using Polhem.Definition.Settings;
using Polhem.UI.Core;
using Polhem.UI.Avalonia.Controls;
using Polhem.UI.Avalonia.Views;
using Polhem.UI.Avalonia.Controls.Editors;
using Polhem.UI.Core.DataObjects;
using Polhem.Tests.Shared;
using Polhem.UI.Core.Editing;
using Polhem.Definition.Numbers;

namespace Polhem.UI.Avalonia.UnitTests.Controls
{
    /// <summary>
    /// Behaviour + structure tests for the unified single-record <see cref="FormView"/>: the
    /// CRUD / three-mode flow (View / Add / Edit, Save / Cancel / Back), the
    /// <see cref="FormView.FormMode"/> broadcast through the ambient <see cref="FormScope"/>,
    /// and the record rendering (master sections + detail grids). A <see cref="TestFormView"/>
    /// overrides the <c>Resolve*</c> hooks so the services registered in <c>UIServices</c> are never reached.
    /// </summary>
    public class FormViewTests
    {
        private const string TestProgId = "Category";

        // ---- shared builders ----

        private static FormSchema BuildSchema()
        {
            var schema = new FormSchema(TestProgId, TestProgId);
            schema.ListFields = "sys_id,sys_name";
            var master = schema.Tables!.Add(TestProgId, TestProgId);
            master.Fields!.Add(SysFields.RowId, "Row Id", FieldDbType.Guid);
            master.Fields.Add("sys_id", "Category Code", FieldDbType.String);
            master.Fields.Add("sys_name", "Category Name", FieldDbType.String);
            return schema;
        }

        private static FormSchema BuildRenderSchema()
        {
            var schema = new FormSchema("Employee", "Employee");
            var master = schema.Tables!.Add("Employee", "Employee");
            master.Fields!.Add("emp_id", "ID", FieldDbType.String);
            master.Fields.Add("is_active", "Active", FieldDbType.Boolean);
            master.Fields.Add("hire_date", "Hire Date", FieldDbType.Date);
            return schema;
        }

        private static FormSchema BuildRenderSchemaWithDetail()
        {
            var schema = BuildRenderSchema();
            var detail = schema.Tables!.Add("EmployeePhone", "Phones");
            detail.Fields!.Add("phone", "Phone", FieldDbType.String);
            return schema;
        }

        private static DataSet BuildServerDataSet(Guid rowId, string name)
        {
            var dataSet = new DataSet(TestProgId);
            var master = new DataTable(TestProgId);
            master.Columns.Add(SysFields.RowId, typeof(Guid));
            master.Columns.Add("sys_name", typeof(string));
            master.Rows.Add(rowId, name);
            dataSet.Tables.Add(master);
            dataSet.AcceptChanges();
            return dataSet;
        }

        // A layout is a design-time artefact, so a backend-less host supplies one rather than
        // letting the view derive it. These tests are such a host.
        private static TestFormView BuildView(FakeFormApiConnector connector)
        {
            var schema = BuildSchema();
            return new()
            {
                Schema = schema,
                FormConnector = connector,
                Layout = FormLayoutGenerator.Generate(schema, TestProgId),
            };
        }

        // ---- reflection helpers ----

        private static void InvokePrivate(FormView view, string methodName, params object[] args)
        {
            var method = typeof(FormView).GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.NotNull(method);
            method!.Invoke(view, args);
        }

        private static async Task InvokePrivateAsync(FormView view, string methodName, params object[] args)
        {
            var method = typeof(FormView).GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.NotNull(method);
            await (Task)method!.Invoke(view, args)!;
        }

        private static T GetPrivateField<T>(FormView view, string fieldName)
        {
            var field = typeof(FormView).GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.NotNull(field);
            return (T)field!.GetValue(view)!;
        }

        private static void SetPrivateField(FormView view, string fieldName, object? value)
        {
            var field = typeof(FormView).GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.NotNull(field);
            field!.SetValue(view, value);
        }

        // Renders the form directly against a layout + data object (bypassing the backend
        // round-trip) by seeding the private state and invoking the private Rebuild, then
        // returns the form-body host panel for structural assertions.
        private static StackPanel RenderForm(FormView view, FormLayout layout, FormDataObject dataObject)
        {
            SetPrivateField(view, "_formLayout", layout);
            SetPrivateField(view, "_dataObject", dataObject);
            InvokePrivate(view, "Rebuild");
            return GetPrivateField<FormLayoutPresenter>(view, "_presenter").Host;
        }

        private static Control InvokeBuildInputControl(FormView view, FormDataObject dataObject, LayoutField field)
        {
            var presenter = GetPrivateField<FormLayoutPresenter>(view, "_presenter");
            presenter.DataObject = dataObject;
            return presenter.BuildInputControl(field);
        }

        private static StackPanel GetGridToolbar(GridControl grid)
            => Assert.IsType<StackPanel>(Assert.IsType<DockPanel>(grid.Content).Children[0]);

        // ---- type / property surface ----

        [Fact]
        [DisplayName("FormView is a subclass of Avalonia UserControl")]
        public void Type_IsUserControlSubclass()
        {
            Assert.True(typeof(UserControl).IsAssignableFrom(typeof(FormView)));
        }

        [Theory]
        [InlineData(nameof(FormView.ProgId), "ProgIdProperty")]
        [InlineData(nameof(FormView.Schema), "SchemaProperty")]
        [InlineData(nameof(FormView.FormConnector), "FormConnectorProperty")]
        [InlineData(nameof(FormView.FormMode), "FormModeProperty")]
        [InlineData(nameof(FormView.DetailEditMode), "DetailEditModeProperty")]
        [InlineData(nameof(FormView.CompactWidthThreshold), "CompactWidthThresholdProperty")]
        [DisplayName("Every public property has a matching StyledProperty registration")]
        public void PublicProperties_HaveMatchingStyledProperty(string propertyName, string styledPropertyFieldName)
        {
            var property = typeof(FormView).GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
            Assert.NotNull(property);

            var styled = typeof(FormView).GetField(styledPropertyFieldName, BindingFlags.Public | BindingFlags.Static);
            Assert.NotNull(styled);
            Assert.True(typeof(AvaloniaProperty).IsAssignableFrom(styled!.FieldType));
        }

        // ---- CRUD / mode flow ----

        [Fact]
        [DisplayName("ViewAsync loads the record and enters View mode")]
        public async Task ViewAsync_LoadsRecord_EntersViewMode()
        {
            var rowId = Guid.NewGuid();
            Guid requestedId = Guid.Empty;
            var connector = new FakeFormApiConnector
            {
                GetDataHandler = id =>
                {
                    requestedId = id;
                    return new GetDataResponse { DataSet = BuildServerDataSet(id, "Beverages") };
                },
            };
            var view = BuildView(connector);

            await view.ViewAsync(rowId);

            Assert.Equal(rowId, requestedId);
            Assert.Equal(SingleFormMode.View, view.FormMode);
            Assert.NotNull(view.DataObject?.MasterRow);
        }

        [Fact]
        [DisplayName("EditAsync loads the record and enters Edit mode")]
        public async Task EditAsync_LoadsRecord_EntersEditMode()
        {
            var rowId = Guid.NewGuid();
            var connector = new FakeFormApiConnector
            {
                GetDataHandler = id => new GetDataResponse { DataSet = BuildServerDataSet(id, "Beverages") },
            };
            var view = BuildView(connector);

            await view.EditAsync(rowId);

            Assert.Equal(SingleFormMode.Edit, view.FormMode);
        }

        [Fact]
        [DisplayName("NewAsync gets blank data and enters Add mode")]
        public async Task NewAsync_GetsBlank_EntersAddMode()
        {
            var called = false;
            var connector = new FakeFormApiConnector
            {
                GetNewDataHandler = () =>
                {
                    called = true;
                    return new GetNewDataResponse { DataSet = BuildServerDataSet(Guid.NewGuid(), "New") };
                },
            };
            var view = BuildView(connector);

            await view.NewAsync();

            Assert.True(called);
            Assert.Equal(SingleFormMode.Add, view.FormMode);
        }

        [Fact]
        [DisplayName("Save on success calls SaveAsync and raises Saved")]
        public async Task Save_OnSuccess_CallsSaveAndRaisesSaved()
        {
            var rowId = Guid.NewGuid();
            var saveCalled = false;
            var connector = new FakeFormApiConnector
            {
                GetDataHandler = id => new GetDataResponse { DataSet = BuildServerDataSet(id, "Beverages") },
                SaveHandler = _ =>
                {
                    saveCalled = true;
                    return new SaveResponse();
                },
            };
            var view = BuildView(connector);
            await view.EditAsync(rowId);

            var saved = false;
            view.Saved += (_, _) => saved = true;

            await InvokePrivateAsync(view, "OnSaveClickedAsync");

            Assert.True(saveCalled);
            Assert.True(saved);
        }

        [Fact]
        [DisplayName("Save on failure raises ErrorOccurred and does not raise Saved")]
        public async Task Save_OnFailure_RaisesErrorAndNotSaved()
        {
            var rowId = Guid.NewGuid();
            var connector = new FakeFormApiConnector
            {
                GetDataHandler = id => new GetDataResponse { DataSet = BuildServerDataSet(id, "Beverages") },
                SaveHandler = _ => throw new InvalidOperationException("backend rejected"),
            };
            var view = BuildView(connector);
            await view.EditAsync(rowId);

            var saved = false;
            Exception? reported = null;
            view.Saved += (_, _) => saved = true;
            view.ErrorOccurred += (_, ex) => reported = ex;

            await InvokePrivateAsync(view, "OnSaveClickedAsync");

            Assert.False(saved);
            Assert.IsType<InvalidOperationException>(reported);
        }

        [Fact]
        [DisplayName("Cancel / Back raise Closed")]
        public async Task Close_RaisesClosed()
        {
            var rowId = Guid.NewGuid();
            var connector = new FakeFormApiConnector
            {
                GetDataHandler = id => new GetDataResponse { DataSet = BuildServerDataSet(id, "Beverages") },
            };
            var view = BuildView(connector);
            await view.EditAsync(rowId);

            var closed = false;
            view.Closed += (_, _) => closed = true;

            InvokePrivate(view, "OnCloseClicked");

            Assert.True(closed);
        }

        [Fact]
        [DisplayName("View mode shows only the back button; Edit mode shows save and cancel")]
        public async Task Toolbar_ReflectsMode()
        {
            var rowId = Guid.NewGuid();
            var connector = new FakeFormApiConnector
            {
                GetDataHandler = id => new GetDataResponse { DataSet = BuildServerDataSet(id, "Beverages") },
            };
            var view = BuildView(connector);

            await view.ViewAsync(rowId);
            Assert.True(GetPrivateField<Button>(view, "_backButton").IsVisible);
            Assert.False(GetPrivateField<Button>(view, "_saveButton").IsVisible);
            Assert.False(GetPrivateField<Button>(view, "_cancelButton").IsVisible);

            await view.EditAsync(rowId);
            Assert.True(GetPrivateField<Button>(view, "_saveButton").IsVisible);
            Assert.True(GetPrivateField<Button>(view, "_cancelButton").IsVisible);
            Assert.False(GetPrivateField<Button>(view, "_backButton").IsVisible);
        }

        // ---- FormMode broadcast (ported from the retired SingleFormBase) ----

        [Fact]
        [DisplayName("FormMode defaults to View and pins the ambient scope to View")]
        public void Defaults_PinScopeToView()
        {
            var view = new TestFormView();
            Assert.Equal(SingleFormMode.View, view.FormMode);
            Assert.Equal(SingleFormMode.View, FormScope.GetFormMode(view));
        }

        [Fact]
        [DisplayName("The OnFormModeChanged hook is called after every mode change")]
        public void OnFormModeChanged_InvokedPerChange()
        {
            var view = new TestFormView();

            view.FormMode = SingleFormMode.Add;
            view.FormMode = SingleFormMode.Edit;

            Assert.Equal(2, view.ModeChangedCount);
            Assert.Equal(SingleFormMode.Edit, view.LastMode);
        }

        [Fact]
        [DisplayName("Editors in the subtree toggle read-only with the FormMode broadcast (real pipeline)")]
        public void FormModeBroadcast_TogglesRenderedEditor()
        {
            var schema = BuildRenderSchema();
            var layout = new FormLayout { ColumnCount = 1 };
            var section = new LayoutSection { Caption = "Main", ShowCaption = false };
            section.Fields!.Add(new LayoutField { FieldName = "emp_id", Caption = "ID", ControlType = ControlType.TextEdit });
            layout.Sections!.Add(section);

            var dataObject = new FormDataObject(schema);
            dataObject.InitializeNewMaster();

            var view = new TestFormView();
            view.FormMode = SingleFormMode.View;
            var host = RenderForm(view, layout, dataObject);

            var editor = FindDescendant<TextEdit>(host);
            Assert.NotNull(editor);
            Assert.True(editor!.IsReadOnly);

            view.FormMode = SingleFormMode.Edit;
            Assert.False(editor.IsReadOnly);

            view.FormMode = SingleFormMode.View;
            Assert.True(editor.IsReadOnly);
        }

        [Fact]
        [DisplayName("A bound editor refreshes immediately after code writes the field (the basis of lookup write-back)")]
        public void SetField_RefreshesBoundEditor()
        {
            var schema = BuildRenderSchema();
            var layout = new FormLayout { ColumnCount = 1 };
            var section = new LayoutSection { Caption = "Main", ShowCaption = false };
            section.Fields!.Add(new LayoutField { FieldName = "emp_id", Caption = "ID", ControlType = ControlType.TextEdit });
            layout.Sections!.Add(section);

            var dataObject = new FormDataObject(schema);
            dataObject.InitializeNewMaster();

            var view = new TestFormView { FormMode = SingleFormMode.Edit };
            var host = RenderForm(view, layout, dataObject);
            var editor = FindDescendant<TextEdit>(host);
            Assert.NotNull(editor);

            dataObject.SetField("emp_id", "HELLO");

            Assert.Equal("HELLO", editor!.Text);
        }

        // ---- rendering (ported from the retired DynamicForm) ----

        [Fact]
        [DisplayName("Rendering produces one Border per Section")]
        public void Render_OneBorderPerSection()
        {
            var schema = BuildRenderSchema();
            var layout = FormLayoutGenerator.Generate(schema, "default");
            Assert.NotEmpty(layout.Sections!);

            var dataObject = new FormDataObject(schema);
            var host = RenderForm(new TestFormView(), layout, dataObject);

            Assert.Equal(layout.Sections!.Count, host.Children.Count);
            Assert.All(host.Children, child => Assert.IsType<Border>(child));
        }

        [Fact]
        [DisplayName("The Grid wraps to new rows when the field count exceeds ColumnCount")]
        public void Render_FieldGridWrapsWhenFieldsExceedColumnCount()
        {
            var layout = new FormLayout { ColumnCount = 2 };
            var section = new LayoutSection { Caption = "Main", ShowCaption = false };
            section.Fields!.Add(new LayoutField { FieldName = "emp_id", Caption = "ID" });
            section.Fields.Add(new LayoutField { FieldName = "is_active", Caption = "Active" });
            section.Fields.Add(new LayoutField { FieldName = "hire_date", Caption = "Hire Date" });
            layout.Sections!.Add(section);

            var host = RenderForm(new TestFormView(), layout, new FormDataObject(BuildRenderSchema()));

            var border = Assert.IsType<Border>(host.Children[0]);
            var sectionStack = Assert.IsType<StackPanel>(border.Child);
            var grid = Assert.IsType<Grid>(sectionStack.Children[^1]);

            Assert.Equal(2, grid.ColumnDefinitions.Count);
            Assert.Equal(2, grid.RowDefinitions.Count);
            Assert.Equal(3, grid.Children.Count);
        }

        [Fact]
        [DisplayName("RowSpan and ColumnSpan of a host-supplied layout survive the copy the view renders")]
        public async Task Render_ResolvedLayoutKeepsRowSpanAndColumnSpan()
        {
            var layout = new FormLayout { ColumnCount = 2 };
            var section = new LayoutSection { Caption = "Main", ShowCaption = false };
            section.Fields!.Add(new LayoutField { FieldName = "emp_id", Caption = "ID", ColumnSpan = 2 });
            section.Fields.Add(new LayoutField { FieldName = "hire_date", Caption = "Hire Date", RowSpan = 3 });
            layout.Sections!.Add(section);
            var view = new TestFormView { Layout = layout };

            var method = typeof(FormView).GetMethod("ResolveLayoutAsync", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var resolved = await (Task<FormLayout>)method.Invoke(view, [TestProgId, CancellationToken.None])!;
            var host = RenderForm(view, resolved, new FormDataObject(BuildRenderSchema()));

            var border = Assert.IsType<Border>(host.Children[0]);
            var grid = Assert.IsType<Grid>(Assert.IsType<StackPanel>(border.Child).Children[^1]);
            Assert.Equal(2, Grid.GetColumnSpan((Control)grid.Children[0]));
            Assert.Equal(3, Grid.GetRowSpan((Control)grid.Children[1]));
        }

        [Fact]
        [DisplayName("FormLayout.Details render as bound GridControls after the master sections")]
        public void Render_DetailsRenderDetailGridControl()
        {
            var layout = new FormLayout { ColumnCount = 2 };
            var section = new LayoutSection { Caption = "Main", ShowCaption = false };
            section.Fields!.Add(new LayoutField { FieldName = "emp_id", Caption = "ID" });
            layout.Sections!.Add(section);
            var detail = new LayoutGrid("EmployeePhone", "Phones");
            detail.Columns!.Add(new LayoutColumn { FieldName = "phone", Caption = "Phone", Visible = true });
            layout.Details!.Add(detail);

            var dataObject = new FormDataObject(BuildRenderSchemaWithDetail());
            dataObject.InitializeNewMaster();
            var host = RenderForm(new TestFormView(), layout, dataObject);

            Assert.Equal(2, host.Children.Count);
            var detailStack = Assert.IsType<StackPanel>(Assert.IsType<Border>(host.Children[1]).Child);
            Assert.Equal("Phones", Assert.IsType<TextBlock>(detailStack.Children[0]).Text);
            var grid = Assert.IsType<GridControl>(detailStack.Children[1]);
            Assert.Same(dataObject.DataSet.Tables["EmployeePhone"], grid.DataTable);
        }

        [Fact]
        [DisplayName("With DetailEditMode=EditForm the detail grid is read-only and the toolbar has an Edit button")]
        public void Render_DetailEditMode_EditForm()
        {
            var layout = new FormLayout { ColumnCount = 2 };
            var detail = new LayoutGrid("EmployeePhone", "Phones");
            detail.Columns!.Add(new LayoutColumn { FieldName = "phone", Caption = "Phone", Visible = true });
            layout.Details!.Add(detail);

            var dataObject = new FormDataObject(BuildRenderSchemaWithDetail());
            dataObject.InitializeNewMaster();
            var view = new TestFormView { DetailEditMode = GridEditMode.EditForm };
            var host = RenderForm(view, layout, dataObject);

            var detailStack = Assert.IsType<StackPanel>(Assert.IsType<Border>(host.Children[0]).Child);
            var grid = Assert.IsType<GridControl>(detailStack.Children[1]);
            Assert.Equal(GridEditMode.EditForm, grid.EditMode);
            Assert.True(grid.InnerGrid.IsReadOnly);
            Assert.True(Assert.IsType<Button>(GetGridToolbar(grid).Children[1]).IsVisible);
        }

        // ---- responsive layout (phone = small screen → 1 column + EditForm) ----

        [Theory]
        [InlineData(400.0, 600.0, true)]    // narrow → compact
        [InlineData(800.0, 600.0, false)]   // wide → not compact
        [InlineData(600.0, 600.0, false)]   // exactly threshold → not compact
        [InlineData(0.0, 600.0, false)]     // unmeasured → not compact
        [DisplayName("IsCompactWidth decides compact from the width and the threshold")]
        public void IsCompactWidth_ByWidthAndThreshold(double width, double threshold, bool expected)
        {
            Assert.Equal(expected, FormView.IsCompactWidth(width, threshold));
        }

        private static GridControl GetDetailGrid(StackPanel host)
        {
            var detailStack = Assert.IsType<StackPanel>(Assert.IsType<Border>(host.Children[^1]).Child);
            return Assert.IsType<GridControl>(detailStack.Children[1]);
        }

        private static Grid GetSectionFieldGrid(StackPanel host)
        {
            var sectionStack = Assert.IsType<StackPanel>(Assert.IsType<Border>(host.Children[0]).Child);
            return Assert.IsType<Grid>(sectionStack.Children[^1]);
        }

        [Fact]
        [DisplayName("A narrow viewport switches the detail grid to EditForm and widening restores DetailEditMode")]
        public void DetailEditMode_RespondsToViewportWidth()
        {
            var layout = new FormLayout { ColumnCount = 2 };
            var detail = new LayoutGrid("EmployeePhone", "Phones");
            detail.Columns!.Add(new LayoutColumn { FieldName = "phone", Caption = "Phone", Visible = true });
            layout.Details!.Add(detail);

            var dataObject = new FormDataObject(BuildRenderSchemaWithDetail());
            dataObject.InitializeNewMaster();

            // Narrow viewport (400 < 600 threshold) with an InCell preference renders EditForm.
            var view = new TestFormView { DetailEditMode = GridEditMode.InCell, CompactWidthThreshold = 600 };
            view.ViewportWidthOverride = 400;
            var host = RenderForm(view, layout, dataObject);
            Assert.Equal(GridEditMode.EditForm, GetDetailGrid(host).EditMode);

            // Widening past the threshold rebuilds the form; the fresh detail grid honours the
            // preferred mode again.
            view.ViewportWidthOverride = 900;
            Assert.Equal(GridEditMode.InCell, GetDetailGrid(host).EditMode);
        }

        [Fact]
        [DisplayName("A narrow viewport reflows the master fields into one column and widening restores several columns")]
        public void MasterFields_ReflowToSingleColumnWhenCompact()
        {
            var layout = new FormLayout { ColumnCount = 2 };
            var section = new LayoutSection { Caption = "Main", ShowCaption = false };
            section.Fields!.Add(new LayoutField { FieldName = "emp_id", Caption = "ID" });
            section.Fields.Add(new LayoutField { FieldName = "is_active", Caption = "Active" });
            section.Fields.Add(new LayoutField { FieldName = "hire_date", Caption = "Hire Date" });
            layout.Sections!.Add(section);

            var view = new TestFormView { CompactWidthThreshold = 600 };
            view.ViewportWidthOverride = 400; // compact → single column
            var host = RenderForm(view, layout, new FormDataObject(BuildRenderSchema()));
            Assert.Single(GetSectionFieldGrid(host).ColumnDefinitions);

            view.ViewportWidthOverride = 900; // wide → layout's own column count
            Assert.Equal(2, GetSectionFieldGrid(host).ColumnDefinitions.Count);
        }

        [Theory]
        [InlineData(ControlType.CheckEdit, typeof(CheckEdit))]
        [InlineData(ControlType.DateEdit, typeof(DateEdit))]
        [InlineData(ControlType.YearMonthEdit, typeof(YearMonthEdit))]
        [InlineData(ControlType.MemoEdit, typeof(MemoEdit))]
        [InlineData(ControlType.DropDownEdit, typeof(DropDownEdit))]
        [InlineData(ControlType.ButtonEdit, typeof(ButtonEdit))]
        [InlineData(ControlType.TextEdit, typeof(TextEdit))]
        [InlineData(ControlType.Auto, typeof(TextEdit))]
        [DisplayName("BuildInputControl dispatches to the field editor matching ControlType")]
        public void BuildInputControl_DispatchesByControlType(ControlType controlType, Type expectedControlType)
        {
            var dataObject = new FormDataObject(BuildRenderSchema());
            dataObject.InitializeNewMaster();
            var field = new LayoutField { FieldName = "emp_id", ControlType = controlType };

            var control = InvokeBuildInputControl(new TestFormView(), dataObject, field);

            Assert.IsType(expectedControlType, control);
        }

        [Fact]
        [DisplayName("A ReadOnly field gets a read-only editor")]
        public void BuildInputControl_ReadOnlyField_CreatesReadOnlyTextEdit()
        {
            var dataObject = new FormDataObject(BuildRenderSchema());
            dataObject.InitializeNewMaster();
            var field = new LayoutField { FieldName = "emp_id", ReadOnly = true };

            var control = Assert.IsType<TextEdit>(InvokeBuildInputControl(new TestFormView(), dataObject, field));

            Assert.True(control.IsReadOnly);
        }

        [Fact]
        [DisplayName("Toggling a CheckEdit writes back to the DataObject field")]
        public void BuildInputControl_CheckEdit_WritesBackToDataObject()
        {
            var dataObject = new FormDataObject(BuildRenderSchema());
            dataObject.InitializeNewMaster();
            var field = new LayoutField { FieldName = "is_active", ControlType = ControlType.CheckEdit };

            var checkBox = Assert.IsType<CheckEdit>(InvokeBuildInputControl(new TestFormView(), dataObject, field));
            checkBox.IsChecked = true;

            Assert.Equal("True", dataObject.GetField("is_active"));
            Assert.True(dataObject.IsDirty);
        }

        private static T? FindDescendant<T>(Control root) where T : Control
        {
            if (root is T match) return match;
            if (root is Panel panel)
            {
                foreach (var child in panel.Children)
                    if (child is Control c && FindDescendant<T>(c) is { } found)
                        return found;
            }
            else if (root is Border { Child: Control borderChild })
            {
                return FindDescendant<T>(borderChild);
            }
            else if (root is ContentControl { Content: Control content })
            {
                return FindDescendant<T>(content);
            }
            return null;
        }

        /// <summary>
        /// Overrides the <c>Resolve*</c> hooks so tests never reach the registered services, and
        /// surfaces the <c>OnFormModeChanged</c> hook for assertions.
        /// </summary>
        // ---- live recomputation wiring ----

        private const string OrderProgId = "Order";

        private static FormSchema BuildComputedSchema(bool withDetail = false, string amountExpression = "price * qty")
        {
            var schema = new FormSchema(OrderProgId, OrderProgId);
            var master = schema.Tables!.Add(OrderProgId, OrderProgId);
            master.Fields!.Add(SysFields.RowId, "Row Id", FieldDbType.Guid);
            master.Fields.Add("price", "Price", FieldDbType.Currency);
            master.Fields.Add("qty", "Qty", FieldDbType.Decimal);
            master.Fields!.Add(new FormField("amount", "Amount", FieldDbType.Currency)
            {
                NumberKind = NumberKind.Amount,
                ValueExpression = amountExpression,
                ReadOnly = true,
            });
            master.Fields!.Add(new FormField("order_date", "Order Date", FieldDbType.DateTime)
            {
                DefaultValueExpression = "Today()",
            });
            if (withDetail)
            {
                var detail = schema.Tables!.Add("OrderItem", "Items");
                detail.Fields!.Add(SysFields.RowId, "Row Id", FieldDbType.Guid);
                detail.Fields.Add(SysFields.MasterRowId, "Master Row Id", FieldDbType.Guid);
                detail.Fields.Add("price", "Price", FieldDbType.Currency);
                detail.Fields.Add("qty", "Qty", FieldDbType.Decimal);
                detail.Fields!.Add(new FormField("amount", "Amount", FieldDbType.Currency)
                {
                    NumberKind = NumberKind.Amount,
                    ValueExpression = "price * qty",
                    ReadOnly = true,
                });
            }
            return schema;
        }

        private static DataTable BuildOrderMasterTable(Guid rowId, decimal price, decimal qty, decimal amount)
        {
            var master = new DataTable(OrderProgId);
            master.Columns.Add(SysFields.RowId, typeof(Guid));
            master.Columns.Add("price", typeof(decimal));
            master.Columns.Add("qty", typeof(decimal));
            master.Columns.Add("amount", typeof(decimal));
            master.Columns.Add("order_date", typeof(DateTime));
            master.Rows.Add(rowId, price, qty, amount, DBNull.Value);
            return master;
        }

        [Fact]
        [DisplayName("Editing a master source field recomputes the computed field immediately (amount = price * qty)")]
        public async Task LiveRecompute_MasterSourceEdit_RecomputesComputedField()
        {
            var rowId = Guid.NewGuid();
            var dataSet = new DataSet(OrderProgId);
            dataSet.Tables.Add(BuildOrderMasterTable(rowId, price: 10m, qty: 2m, amount: 20m));
            dataSet.AcceptChanges();
            var connector = new FakeFormApiConnector
            {
                GetDataHandler = _ => new GetDataResponse { DataSet = dataSet },
            };
            var computedSchema = BuildComputedSchema();
            var view = new TestFormView
            {
                Schema = computedSchema,
                FormConnector = connector,
                Layout = FormLayoutGenerator.Generate(computedSchema, TestProgId),
            };

            await view.EditAsync(rowId);
            view.DataObject!.SetField("qty", "5");

            Assert.Equal(50m, view.DataObject!.MasterRow!["amount"]);
        }

        [Fact]
        [DisplayName("A computed field whose expression cannot be parsed shows a message naming it and raises LiveComputationDegraded once")]
        public async Task LiveRecompute_TypeMismatchedExpression_ShowsMessageAndRaisesDegraded()
        {
            var rowId = Guid.NewGuid();
            var dataSet = new DataSet(OrderProgId);
            dataSet.Tables.Add(BuildOrderMasterTable(rowId, price: 10m, qty: 2m, amount: 20m));
            dataSet.AcceptChanges();
            var connector = new FakeFormApiConnector
            {
                GetDataHandler = _ => new GetDataResponse { DataSet = dataSet },
            };
            var computedSchema = BuildComputedSchema(amountExpression: "price * 1.05");
            var view = new TestFormView
            {
                Schema = computedSchema,
                FormConnector = connector,
                Layout = FormLayoutGenerator.Generate(computedSchema, TestProgId),
            };
            var reported = new List<LiveComputationDegradation>();
            view.LiveComputationDegraded += (_, degradation) => reported.Add(degradation);

            await view.EditAsync(rowId);
            view.DataObject!.SetField("price", "12");
            view.DataObject!.SetField("qty", "3");

            var degradation = Assert.Single(reported);
            Assert.Equal("amount", degradation.Field?.FieldName);
            Assert.Equal("price * 1.05", degradation.Expression);
            var label = GetPrivateField<MessageBar>(view, "_errorLabel");
            Assert.True(label.IsVisible);
            Assert.StartsWith("Amount is no longer calculated as you edit", label.Text, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A server callback's warning shows, and goes once the field is changed to a value the server accepts")]
        public async Task ValueChangeWarning_FieldCorrected_ClearsMessage()
        {
            var rowId = Guid.NewGuid();
            var connector = new FakeFormApiConnector
            {
                GetDataHandler = id => new GetDataResponse { DataSet = BuildServerDataSet(id, "Beverages") },
                FieldValueChangeHandler = value =>
                {
                    var response = new FieldValueChangeResponse();
                    if (value == "Bad") response.Warnings["sys_name"] = "'Bad' is not allowed.";
                    return response;
                },
            };
            var view = BuildView(connector);
            view.Schema!.MasterTable!.Fields!["sys_name"].ValueChangeCallback = true;
            var label = GetPrivateField<MessageBar>(view, "_errorLabel");
            await view.EditAsync(rowId);

            view.DataObject!.SetField("sys_name", "Bad");
            Assert.True(label.IsVisible);
            Assert.Contains("'Bad' is not allowed.", label.Text, StringComparison.Ordinal);

            view.DataObject!.SetField("sys_name", "Good");

            Assert.False(label.IsVisible);
        }

        [Fact]
        [DisplayName("A server callback that accepts a value leaves a message another source showed")]
        public async Task ValueChangeAccepted_OtherMessage_KeepsMessage()
        {
            var rowId = Guid.NewGuid();
            var connector = new FakeFormApiConnector
            {
                GetDataHandler = id => new GetDataResponse { DataSet = BuildServerDataSet(id, "Beverages") },
                FieldValueChangeHandler = value =>
                {
                    var response = new FieldValueChangeResponse();
                    if (value == "Bad") response.Warnings["sys_name"] = "'Bad' is not allowed.";
                    return response;
                },
            };
            var view = BuildView(connector);
            view.Schema!.MasterTable!.Fields!["sys_name"].ValueChangeCallback = true;
            var label = GetPrivateField<MessageBar>(view, "_errorLabel");
            await view.EditAsync(rowId);
            view.DataObject!.SetField("sys_name", "Bad");
            label.ShowWarning("The record is locked.");

            view.DataObject!.SetField("sys_name", "Good");

            Assert.True(label.IsVisible);
            Assert.Equal("The record is locked.", label.Text);
        }

        [Fact]
        [DisplayName("After NewAsync, empty master fields are filled immediately from DefaultValueExpression (order_date = Today())")]
        public async Task LiveRecompute_NewAsync_AppliesDefaultValueExpression()
        {
            // Read before the act as well as after it, so a run that crosses midnight cannot fail.
            var dayBefore = DateTime.UtcNow.Date;
            var connector = new FakeFormApiConnector
            {
                GetNewDataHandler = () =>
                {
                    var dataSet = new DataSet(OrderProgId);
                    dataSet.Tables.Add(BuildOrderMasterTable(Guid.NewGuid(), price: 0m, qty: 0m, amount: 0m));
                    return new GetNewDataResponse { DataSet = dataSet };
                },
            };
            var computedSchema = BuildComputedSchema();
            var view = new TestFormView
            {
                Schema = computedSchema,
                FormConnector = connector,
                Layout = FormLayoutGenerator.Generate(computedSchema, TestProgId),
            };

            await view.NewAsync();

            // UTC, not `DateTime.Today`: the framework's date default is `UtcNow.Date` (ADR-032 D12).
            // Asserting the local date always fails locally between 00:00 and 08:00 at UTC+8, which CI running in UTC never sees.
            Assert.InRange((DateTime)view.DataObject!.MasterRow!["order_date"], dayBefore, DateTime.UtcNow.Date);
        }

        [Fact]
        [DisplayName("Editing a detail source field recomputes the detail computed field immediately (written back to the DataRow)")]
        public async Task LiveRecompute_DetailSourceEdit_RecomputesDetailComputedField()
        {
            var rowId = Guid.NewGuid();
            var dataSet = new DataSet(OrderProgId);
            dataSet.Tables.Add(BuildOrderMasterTable(rowId, price: 0m, qty: 0m, amount: 0m));
            var detail = new DataTable("OrderItem");
            detail.Columns.Add(SysFields.RowId, typeof(Guid));
            detail.Columns.Add(SysFields.MasterRowId, typeof(Guid));
            detail.Columns.Add("price", typeof(decimal));
            detail.Columns.Add("qty", typeof(decimal));
            detail.Columns.Add("amount", typeof(decimal));
            detail.Rows.Add(Guid.NewGuid(), rowId, 7m, 2m, 14m);
            dataSet.Tables.Add(detail);
            dataSet.AcceptChanges();
            var connector = new FakeFormApiConnector
            {
                GetDataHandler = _ => new GetDataResponse { DataSet = dataSet },
            };
            var computedSchema = BuildComputedSchema(withDetail: true);
            var view = new TestFormView
            {
                Schema = computedSchema,
                FormConnector = connector,
                Layout = FormLayoutGenerator.Generate(computedSchema, TestProgId),
            };

            await view.EditAsync(rowId);
            var detailRow = view.DataObject!.DataSet.Tables["OrderItem"]!.Rows[0];
            view.DataObject!.SetField(detailRow, "qty", "4");

            Assert.Equal(28m, detailRow["amount"]);
        }

        [Theory]
        [InlineData(true, 28)]
        [InlineData(false, 14)]
        [DisplayName("Editing a detail row in the edit form recomputes its computed field during the session, and Cancel rolls it back")]
        public async Task LiveRecompute_DetailRowEditSession_RecomputesProposedValue(bool commit, int expectedAfter)
        {
            var rowId = Guid.NewGuid();
            var dataSet = new DataSet(OrderProgId);
            dataSet.Tables.Add(BuildOrderMasterTable(rowId, price: 0m, qty: 0m, amount: 0m));
            var detail = new DataTable("OrderItem");
            detail.Columns.Add(SysFields.RowId, typeof(Guid));
            detail.Columns.Add(SysFields.MasterRowId, typeof(Guid));
            detail.Columns.Add("price", typeof(decimal));
            detail.Columns.Add("qty", typeof(decimal));
            detail.Columns.Add("amount", typeof(decimal));
            detail.Rows.Add(Guid.NewGuid(), rowId, 7m, 2m, 14m);
            dataSet.Tables.Add(detail);
            dataSet.AcceptChanges();
            var connector = new FakeFormApiConnector
            {
                GetDataHandler = _ => new GetDataResponse { DataSet = dataSet },
            };
            var computedSchema = BuildComputedSchema(withDetail: true);
            var view = new TestFormView
            {
                Schema = computedSchema,
                FormConnector = connector,
                Layout = FormLayoutGenerator.Generate(computedSchema, TestProgId),
            };

            await view.EditAsync(rowId);
            var dataObject = view.DataObject!;
            var detailRow = dataObject.DataSet.Tables["OrderItem"]!.Rows[0];
            dataObject.BeginRowEdit(detailRow);
            dataObject.SetField(detailRow, "qty", "4");

            Assert.Equal(28m, detailRow["amount"]);
            if (commit)
                dataObject.CommitRowEdit(detailRow);
            else
                dataObject.CancelRowEdit(detailRow);
            Assert.Equal((decimal)expectedAfter, detailRow["amount"]);
        }

        [Fact]
        [DisplayName("Tier 2: with CurrencySettings injected, the computed field rounds to the currency's decimals (BHD 3 places, Tier 1 would be 2)")]
        public async Task LiveRecompute_Tier2Currency_RoundsByCurrencyDecimals()
        {
            var rowId = Guid.NewGuid();
            var schema = new FormSchema(OrderProgId, OrderProgId);
            var master = schema.Tables!.Add(OrderProgId, OrderProgId);
            master.Fields!.Add(SysFields.RowId, "Row Id", FieldDbType.Guid);
            master.Fields.Add("curr", "Currency", FieldDbType.String);
            master.Fields.Add("price", "Price", FieldDbType.Currency);
            master.Fields.Add("qty", "Qty", FieldDbType.Decimal);
            master.Fields!.Add(new FormField("amount", "Amount", FieldDbType.Currency)
            {
                NumberKind = NumberKind.Amount,
                CurrencyField = "curr",
                ValueExpression = "price * qty",
                ReadOnly = true,
            });

            var table = new DataTable(OrderProgId);
            table.Columns.Add(SysFields.RowId, typeof(Guid));
            table.Columns.Add("curr", typeof(string));
            table.Columns.Add("price", typeof(decimal));
            table.Columns.Add("qty", typeof(decimal));
            table.Columns.Add("amount", typeof(decimal));
            table.Rows.Add(rowId, "BHD", 2.1235m, 2m, 4.247m);
            var dataSet = new DataSet(OrderProgId);
            dataSet.Tables.Add(table);
            dataSet.AcceptChanges();

            var connector = new FakeFormApiConnector
            {
                GetDataHandler = _ => new GetDataResponse { DataSet = dataSet },
            };
            var currencies = new CurrencySettings { new CurrencyItem("BHD", 0.001m) };
            var view = new TestFormView
            {
                Schema = schema,
                FormConnector = connector,
                Layout = FormLayoutGenerator.Generate(schema, TestProgId),
                RoundingContextOverride = new RoundingContext { CurrencySettings = currencies },
            };

            await view.EditAsync(rowId);
            // `price` 2.1235 * `qty` 1 = 2.1235, rounded away from zero to the 3 decimals of BHD gives 2.124 (Tier 1 with 2 decimals would give 2.12).
            view.DataObject!.SetField("qty", "1");

            Assert.Equal(2.124m, view.DataObject!.MasterRow!["amount"]);
        }

        [Fact]
        [DisplayName("A Layout already set by the host is rendered without resolving one from the definition source")]
        public async Task ResolveLayout_HostSuppliedLayout_IsUsedWithoutResolving()
        {
            var connector = new FakeFormApiConnector
            {
                GetDataHandler = _ => new GetDataResponse { DataSet = BuildServerDataSet(Guid.NewGuid(), "n") },
            };
            var schema = BuildSchema();
            var supplied = FormLayoutGenerator.Generate(schema, TestProgId);
            supplied.Caption = "host-supplied";
            // No connector-backed define access and no DefinitionLoader: the only layout available is
            // the one set here, which is exactly the backend-less host case the property exists for.
            var view = new TestFormView { Schema = schema, FormConnector = connector, Layout = supplied };

            await view.EditAsync(Guid.NewGuid());

            Assert.Equal("host-supplied", GetPrivateField<FormLayout>(view, "_formLayout").Caption);
        }

        [Fact]
        [DisplayName("The view degrades a copy of a host-supplied Layout, so the host's instance is left unchanged")]
        public async Task EnsureDataObject_HostSuppliedLayout_LeavesHostInstanceUnchanged()
        {
            var connector = new FakeFormApiConnector
            {
                GetDataHandler = _ => new GetDataResponse { DataSet = BuildServerDataSet(Guid.NewGuid(), "n") },
            };
            var schema = BuildSchema();
            var supplied = FormLayoutGenerator.Generate(schema, TestProgId);
            var view = new TestFormView { Schema = schema, FormConnector = connector, Layout = supplied };

            await view.EditAsync(Guid.NewGuid());

            // The capability applier writes `Visible` and `ReadOnly` into the layout the view renders.
            // Writing them here stands in for it without the process-wide capability snapshot.
            var rendered = GetPrivateField<FormLayout>(view, "_formLayout");
            Assert.NotSame(supplied, rendered);
            foreach (var field in rendered.Sections!.SelectMany(section => section.Fields!))
            {
                field.Visible = false;
                field.ReadOnly = true;
            }
            Assert.All(supplied.Sections!.SelectMany(section => section.Fields!), field =>
            {
                Assert.True(field.Visible);
                Assert.False(field.ReadOnly);
            });
        }

        [Fact]
        [DisplayName("Save with an empty required field names it on the view and does not send the save")]
        public async Task Save_RequiredFieldEmpty_ShowsPromptAndDoesNotSave()
        {
            using var culture = new CultureScope("en-US");
            var saveCalled = false;
            var connector = new FakeFormApiConnector
            {
                GetNewDataHandler = () => new GetNewDataResponse { DataSet = BuildNewDataSet(name: "  ") },
                SaveHandler = _ =>
                {
                    saveCalled = true;
                    return new SaveResponse();
                },
            };
            var view = BuildView(connector);
            view.Schema!.MasterTable!.Fields!["sys_name"].Required = true;
            await view.NewAsync();

            var saved = false;
            Exception? reported = null;
            view.Saved += (_, _) => saved = true;
            view.ErrorOccurred += (_, ex) => reported = ex;

            await InvokePrivateAsync(view, "OnSaveClickedAsync");

            Assert.False(saveCalled);
            Assert.False(saved);
            Assert.Null(reported);
            var label = GetPrivateField<MessageBar>(view, "_errorLabel");
            Assert.True(label.IsVisible);
            Assert.Equal("Fill in the required fields: Category Name", label.Text);
        }

        [Fact]
        [DisplayName("Save with every required field filled sends the save")]
        public async Task Save_RequiredFieldFilled_Saves()
        {
            var saveCalled = false;
            var connector = new FakeFormApiConnector
            {
                GetNewDataHandler = () => new GetNewDataResponse { DataSet = BuildNewDataSet(name: "Beverages") },
                SaveHandler = _ =>
                {
                    saveCalled = true;
                    return new SaveResponse();
                },
            };
            var view = BuildView(connector);
            view.Schema!.MasterTable!.Fields!["sys_name"].Required = true;
            await view.NewAsync();

            await InvokePrivateAsync(view, "OnSaveClickedAsync");

            Assert.True(saveCalled);
        }

        [Fact]
        [DisplayName("A cancelled load throws OperationCanceledException to the caller instead of reporting an error")]
        public async Task EditAsync_Cancelled_ThrowsToCallerWithoutReporting()
        {
            var connector = new FakeFormApiConnector
            {
                GetDataHandler = _ => throw new OperationCanceledException(),
            };
            var view = BuildView(connector);
            Exception? reported = null;
            view.ErrorOccurred += (_, ex) => reported = ex;
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => view.EditAsync(Guid.NewGuid(), cancellation.Token));

            Assert.Null(reported);
        }

        // A new record as the server's `GetNewData` returns it: one added master row.
        private static DataSet BuildNewDataSet(string name)
        {
            var dataSet = new DataSet(TestProgId);
            var master = new DataTable(TestProgId);
            master.Columns.Add(SysFields.RowId, typeof(Guid));
            master.Columns.Add("sys_id", typeof(string));
            master.Columns.Add("sys_name", typeof(string));
            master.Rows.Add(Guid.NewGuid(), "C01", name);
            dataSet.Tables.Add(master);
            return dataSet;
        }

        private sealed class TestFormView : FormView
        {
            public int ModeChangedCount { get; private set; }
            public SingleFormMode? LastMode { get; private set; }

            private double? _viewportWidthOverride;

            /// <summary>
            /// Drives the responsive switch without a real layout pass. Assigning re-applies the
            /// compact state (mirroring what a real Bounds change would do).
            /// </summary>
            public double? ViewportWidthOverride
            {
                get => _viewportWidthOverride;
                set
                {
                    _viewportWidthOverride = value;
                    ApplyResponsiveState();
                }
            }

            protected override double GetViewportWidth()
                => _viewportWidthOverride ?? base.GetViewportWidth();

            protected override Task<FormSchema?> ResolveSchemaAsync(string progId, CancellationToken cancellationToken)
                => Task.FromResult<FormSchema?>(null);

            protected override IFormApiConnector? ResolveFormConnector(string progId)
                => throw new InvalidOperationException("The registered connector factory must not be reached in unit tests.");

            /// <summary>Injects a rounding context for live preview without touching the registered services.</summary>
            public RoundingContext? RoundingContextOverride { get; set; }

            protected override Task<RoundingContext> ResolveRoundingContextAsync(CancellationToken cancellationToken)
                => Task.FromResult(RoundingContextOverride ?? new RoundingContext());

            protected override void OnFormModeChanged(SingleFormMode formMode)
            {
                base.OnFormModeChanged(formMode);
                ModeChangedCount++;
                LastMode = formMode;
            }
        }

        /// <summary>
        /// Test double overriding every virtual round-trip on <see cref="FormApiConnector"/>
        /// so the in-process transport of its client is never reached.
        /// </summary>
        private sealed class FakeFormApiConnector : FormApiConnector
        {
            public FakeFormApiConnector() : base(Polhem.Api.Client.PolhemApiClient.CreateLocal(Polhem.Tests.Shared.EmptyServiceProvider.Instance), TestProgId) { }

            public Func<Guid, GetDataResponse>? GetDataHandler { get; set; }
            public Func<GetNewDataResponse>? GetNewDataHandler { get; set; }
            public Func<DataSet, SaveResponse>? SaveHandler { get; set; }
            public Func<string, FieldValueChangeResponse>? FieldValueChangeHandler { get; set; }

            public override Task<GetDataResponse> GetDataAsync(Guid rowId, CancellationToken cancellationToken = default)
                => Task.FromResult((GetDataHandler ?? (_ => new GetDataResponse()))(rowId));

            public override Task<GetNewDataResponse> GetNewDataAsync(CancellationToken cancellationToken = default)
                => Task.FromResult((GetNewDataHandler ?? (() => new GetNewDataResponse()))());

            public override Task<SaveResponse> SaveAsync(DataSet dataSet, CancellationToken cancellationToken = default)
                => Task.FromResult((SaveHandler ?? (_ => new SaveResponse()))(dataSet));

            public override Task<FieldValueChangeResponse> FieldValueChangeAsync(string tableName, string fieldName,
                string value, DataTable? row, CancellationToken cancellationToken = default)
                => Task.FromResult((FieldValueChangeHandler ?? (_ => new FieldValueChangeResponse()))(value));
        }
    }
}
