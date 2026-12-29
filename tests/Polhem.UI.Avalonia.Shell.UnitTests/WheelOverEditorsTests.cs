using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Polhem.Core.Data;
using Polhem.Definition.Collections;
using Polhem.Definition.Forms;
using Polhem.UI.Avalonia.Controls;
using Polhem.UI.Avalonia.Controls.Editors;
using Polhem.UI.Core.DataObjects;

namespace Polhem.UI.Avalonia.Shell.UnitTests;

/// <summary>
/// The mouse wheel over the drop-downs of <c>Polhem.UI.Avalonia</c>, in a window, because the wheel only reaches a control
/// that has been laid out.
/// </summary>
[Collection(AvaloniaControlsCollection.Name)]
public class WheelOverEditorsTests(HeadlessSessionFixture session)
{
    [Fact]
    [DisplayName("The mouse wheel over a closed form drop-down keeps the field's value and scrolls the form")]
    public Task DropDownEdit_WheelWhileClosed_KeepsValueAndScrolls() => session.RunAsync(() =>
    {
        var data = BuildDataObject();
        var editor = new DropDownEdit();
        editor.Bind(data, "dept_id");
        var scroll = ShowInScroll(editor, out var window);

        Wheel(window, editor);

        Assert.True(editor.IsFocused);
        Assert.Equal("D0", data.GetField("dept_id"));
        Assert.True(scroll.Offset.Y > 0);
        window.Close();
    });

    [Fact]
    [DisplayName("The mouse wheel over a closed property grid drop-down keeps the property's value")]
    public Task PropertyGrid_WheelWhileClosed_KeepsValue() => session.RunAsync(() =>
    {
        var subject = new Subject { Day = DayOfWeek.Monday };
        var grid = new PropertyGridControl { SelectedObject = subject };
        ShowInScroll(grid, out var window);

        Wheel(window, grid.GetVisualDescendants().OfType<ComboBox>().Single());

        Assert.Equal(DayOfWeek.Monday, subject.Day);
        window.Close();
    });

    [Fact]
    [DisplayName("The mouse wheel still scrolls the open list of a form drop-down")]
    public Task DropDownEdit_WheelWhileOpen_ScrollsList() => session.RunAsync(() =>
    {
        var data = BuildDataObject();
        var editor = new DropDownEdit { MaxDropDownHeight = 100 };
        editor.Bind(data, "dept_id");
        ShowInScroll(editor, out var window);
        editor.Focus();
        editor.IsDropDownOpen = true;
        Dispatcher.UIThread.RunJobs();
        var item = editor.ContainerFromIndex(1)!;
        var list = item.FindAncestorOfType<ScrollViewer>()!;
        var root = TopLevel.GetTopLevel(item)!;

        root.MouseWheel(item.TranslatePoint(new Point(5, 5), root)!.Value, new Vector(0, -1));
        Dispatcher.UIThread.RunJobs();

        Assert.True(list.Offset.Y > 0);
        Assert.Equal("D0", data.GetField("dept_id"));
        window.Close();
    });

    [Fact]
    [DisplayName("The mouse wheel over a property grid number box keeps the number and scrolls, and its buttons still step it")]
    public Task PropertyGridNumber_Wheel_KeepsValueAndScrolls() => session.RunAsync(() =>
    {
        var subject = new NumberSubject { Count = 5 };
        var grid = new PropertyGridControl { SelectedObject = subject };
        var scroll = ShowInScroll(grid, out var window);
        var number = grid.GetVisualDescendants().OfType<NumericUpDown>().Single();

        Wheel(window, number.GetVisualDescendants().OfType<TextBox>().Single());

        Assert.True(number.IsKeyboardFocusWithin);
        Assert.Equal(5, subject.Count);
        Assert.True(scroll.Offset.Y > 0);

        var spinner = number.GetVisualDescendants().OfType<ButtonSpinner>().Single();
        spinner.RaiseEvent(new SpinEventArgs(Spinner.SpinEvent, SpinDirection.Increase));

        Assert.Equal(6, subject.Count);
        window.Close();
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [DisplayName("The mouse wheel over a number box without buttons or a calendar date box keeps the value and scrolls")]
    public Task WheelSafeBox_Wheel_KeepsValueAndScrolls(bool isNumber) => session.RunAsync(() =>
    {
        var number = new WheelSafeNumericUpDown { Value = 5, ShowButtonSpinner = false };
        var date = new WheelSafeCalendarDatePicker { SelectedDate = new DateTime(2026, 1, 5, 0, 0, 0, DateTimeKind.Unspecified) };
        Control box = isNumber ? number : date;
        var scroll = ShowInScroll(box, out var window);

        Wheel(window, box.GetVisualDescendants().OfType<TextBox>().First());

        Assert.True(box.IsKeyboardFocusWithin);
        Assert.Equal(5, number.Value);
        Assert.Equal(5, date.SelectedDate!.Value.Day);
        Assert.True(scroll.Offset.Y > 0);
        window.Close();
    });

    private static ScrollViewer ShowInScroll(Control control, out Window window)
    {
        control.Width = 300;
        var scroll = new ScrollViewer { Content = new StackPanel { Children = { control, new Border { Height = 2000 } } } };
        window = new Window { Width = 400, Height = 300, Content = scroll };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return scroll;
    }

    private static void Wheel(Window window, InputElement over)
    {
        over.Focus();
        window.MouseWheel(over.TranslatePoint(new Point(20, 10), window)!.Value, new Vector(0, -1));
        Dispatcher.UIThread.RunJobs();
    }

    private static FormDataObject BuildDataObject()
    {
        var schema = new FormSchema("Employee", "Employee");
        var field = schema.Tables!.Add("Employee", "Employee").Fields!.Add("dept_id", "Department", FieldDbType.String);
        for (var i = 0; i < 30; i++) { field.ListItems!.Add($"D{i}", $"Department {i}"); }
        var data = new FormDataObject(schema);
        data.InitializeNewMaster();
        data.SetField("dept_id", "D0");
        return data;
    }

    private sealed class Subject
    {
        public DayOfWeek Day { get; set; }
    }

    private sealed class NumberSubject
    {
        public int Count { get; set; }
    }
}
