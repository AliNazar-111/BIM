using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Sheets;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Collaboration;
using BIMDesigner.UI;
using BIMDesigner.UI.Controls;

namespace BIMDesigner.Tests;

/// <summary>
/// The same project read again - the others' changes reloaded, round 256: the views open on it stay open, as they were - the tabs,
/// the plan, section and sheet framed where they were, the 3D view in its own window looked through from where it was left, the
/// plan windows editing into the history the project now has, the component library and Compare, what was picked, and the types
/// the tools put in. What the others have taken away is put away with it; another project opened still closes them all.
/// </summary>
[Collection("Wpf")]
public class ReadAgainTests : IDisposable
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"read-again-{Guid.NewGuid():N}");

    public ReadAgainTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { }
    }

    private static void OnUiThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null) new App().InitializeComponent();
                action();
            }
            catch (Exception exception) { failure = exception; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw new Exception("The window failed on the UI thread.", failure);
    }

    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden)!.GetValue(owner)!;

    private static T? Prop<T>(object owner, string name) => (T?)owner.GetType().GetProperty(name, Hidden)!.GetValue(owner);

    private static BimDocument Doc(MainWindow main) => Field<BimDocument>(main, "_document");

    private static object? Call(object owner, string name, params object?[] arguments) =>
        owner.GetType().GetMethods(Hidden).First(method => method.Name == name && method.GetParameters().Length == arguments.Length).Invoke(owner, arguments);

    private static void Idle()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => frame.Continue = false);
        Dispatcher.PushFrame(frame);
    }

    /// <summary>The coordination tests' house with a section across it, a sheet and a 3D view of its own.</summary>
    private static BimDocument House()
    {
        var document = ConstructionTests.House();
        document.Add(new SectionMarker { Name = "A", LevelId = document.Levels[0].Id, Start = new Point2D(-1000, 4000), End = new Point2D(11000, 4000) });
        document.Add(new Sheet { Number = "A-101", Name = "General Arrangement", PaperSize = PaperSize.A3 });
        document.Add(new View3D { Name = "Corner", Camera = new Camera3D(new Point3D(-8000, -6000, 9000), new Point3D(5000, 4000, 1500)) });
        return document;
    }

    /// <summary>Ann's window on the house, shared, with Bob's local copy of it beside.</summary>
    private (MainWindow Main, WorkshareSession Bob, UndoStack BobsHistory) Shared()
    {
        var main = new MainWindow();
        Call(main, "LoadDocument", House(), null, false);
        typeof(MainWindow).GetProperty("WorkshareUser", Hidden)!.SetValue(main, "ann");
        typeof(MainWindow).GetProperty("LocalCopiesFolder", Hidden)!.SetValue(main, Path.Combine(_folder, "ann"));
        var central = Path.Combine(_folder, "house.bimx");
        Call(main, "EnableWorksharing", central);
        var bob = WorkshareSession.CreateLocal(central, "bob", Path.Combine(_folder, "bob"));
        return (main, bob, new UndoStack { Hold = _ => (null, bob.Borrow()) });
    }

    private static IReadOnlyList<(string Title, bool Shown)> Tabs(MainWindow main) => (IReadOnlyList<(string Title, bool Shown)>)Call(main, "OpenViews")!;

    /// <summary>Ann's views: the first floor's mechanical plan, then the Corner view in its own window, the sheet, and the section.</summary>
    private static void OpenViews(MainWindow main)
    {
        var document = Doc(main);
        var first = document.Levels[1];
        Field<ComboBox>(main, "LevelPicker").SelectedItem = first;
        Tabs(main);
        Call(main, "ShowServicesPlan", first, Discipline.Mechanical);
        Tabs(main);
        Call(main, "Show3D", document.All<View3D>().Single(view => view.Name == "Corner"));
        Call(main, "FloatModel");
        Call(main, "ShowSheet", document.All<Sheet>().Single());
        Call(main, "ShowSection", document.All<SectionMarker>().Single());
        Idle();
    }

    [Fact]
    public void ReadAgainWithTheOthersChangesEverythingOpenStaysAsItWas()
    {
        OnUiThread(() =>
        {
            var (main, bob, history) = Shared();
            OpenViews(main);
            var before = Doc(main);
            var (plan, section, sheetView, model) = (Field<PlanView>(main, "Plan"), Field<SectionView>(main, "Section"), Field<SheetView>(main, "SheetSurface"), Field<ModelView>(main, "Model3D"));

            // Framed where Ann left them; a date of the programme; a wall picked; another door to put in; a plan window, the library and Compare open.
            plan.Framing = (new Point2D(1234, 5678), 0.123);
            section.Framing = (new Point(2500, 1800), 0.21);
            sheetView.Framing = (new Point2D(150, 120), 2.4);
            model.ConstructionDate = new DateOnly(2027, 3, 1);
            var picked = before.Walls.First(wall => wall.LevelId == before.Levels[1].Id);
            plan.Select(picked);
            var doors = Field<ComboBox>(main, "DoorTypePicker");
            var door = doors.Items.OfType<DoorType>().First(type => type != doors.SelectedItem);
            doors.SelectedItem = door;
            Assert.Equal(door.Id, plan.ActiveDoorTypeId);

            Call(main, "OnPlanOwnWindow", main, new RoutedEventArgs());
            var planWindow = Field<IEnumerable<System.Windows.Window>>(main, "_planWindows").Single();
            var windowPlan = Prop<PlanView>(planWindow, "Plan")!;
            var library = (System.Windows.Window)Call(main, "ShowComponentLibrary")!;
            Call(main, "OnCompare", main, new RoutedEventArgs());
            var compare = Field<System.Windows.Window>(main, "_compareWindow");
            Idle();
            windowPlan.Framing = (new Point2D(4000, 3000), 0.08);
            (library.Left, library.Top, library.Width, library.Height) = (137, 91, 1100, 600);
            Idle();
            Call(compare, "Run", (int?)0);
            Assert.NotNull(Prop<object>(compare, "Comparison"));
            Assert.NotNull(plan.Comparison);

            var camera = model.View.Camera!;
            var floating = Field<System.Windows.Window>(main, "_modelWindow");
            var tabs = Tabs(main);
            Assert.Contains(tabs, tab => tab.Title == "Floor Plan: First Floor");
            Assert.Contains(tabs, tab => tab.Title == "Mechanical Plan: First Floor");
            Assert.Contains(tabs, tab => tab.Title == "Corner");
            Assert.Contains(tabs, tab => tab.Title == "Sheet: A-101 - General Arrangement");
            Assert.Contains(tabs, tab => tab.Title == "Section: A");

            // Bob moves a wall on the ground floor and sends it; Ann brings it in.
            var moved = bob.Document.Walls.First(wall => wall.LevelId == bob.Document.Levels[0].Id);
            history.Execute(new MoveElementsCommand(new Element[] { moved }, new Vector2D(0, -500), "Move", bob.Document));
            bob.Synchronize("Moved a wall", relinquish: true);
            Call(main, "ReloadLatest");
            Idle();

            var after = Doc(main);
            Assert.NotSame(before, after);
            Assert.Equal(moved.Start.Y, after.Walls.First(wall => wall.Id == moved.Id).Start.Y, 3);

            // The same tabs, and the same views in them, framed where they were.
            Assert.Equal(tabs, Tabs(main));
            Assert.Equal((new Point2D(1234, 5678), 0.123), plan.Framing);
            Assert.Equal(before.Levels[1].Id, plan.ActiveLevelId);
            Assert.Equal(Discipline.Mechanical, plan.ActiveDiscipline);
            Assert.Same(after.All<SectionMarker>().Single(), section.Marker);
            Assert.Equal(Visibility.Visible, Field<FrameworkElement>(main, "SectionPanel").Visibility);
            Assert.Equal((new Point(2500, 1800), 0.21), section.Framing);
            Assert.Same(after.All<Sheet>().Single(), sheetView.Sheet);
            Assert.Equal(Visibility.Visible, Field<FrameworkElement>(main, "SheetPanel").Visibility);
            Assert.Equal((new Point2D(150, 120), 2.4), sheetView.Framing);

            // The 3D view still in its own window, the new reading's Corner, looked through from where it was, on the same date.
            Assert.Same(floating, Field<System.Windows.Window>(main, "_modelWindow"));
            Assert.True(floating.IsLoaded);
            Assert.Same(after.All<View3D>().Single(view => view.Name == "Corner"), model.View);
            Assert.Same(after, model.Document);
            Assert.Equal(camera.Eye.X, model.View.Camera!.Eye.X, 0);
            Assert.Equal(camera.Eye.Z, model.View.Camera.Eye.Z, 0);
            Assert.Equal(camera.Target.Y, model.View.Camera.Target.Y, 0);
            Assert.Equal(new DateOnly(2027, 3, 1), model.ConstructionDate);

            // The wall still picked, as this reading has it; the other door still the one to put in.
            Assert.Same(after.FindElement(picked.Id), Assert.Single(plan.SelectedElements));
            Assert.Equal(door.Id, plan.ActiveDoorTypeId);
            Assert.Equal(door.Id, ((DoorType)doors.SelectedItem).Id);
            Assert.Contains(doors.SelectedItem, doors.Items.OfType<DoorType>().Where(type => after.ElementTypes.Contains(type)));

            // The plan window on the new reading, framed where it was, editing into the history the project now has.
            Assert.True(planWindow.IsLoaded);
            Assert.Same(after, windowPlan.Document);
            Assert.Same(Field<UndoStack>(main, "_history"), windowPlan.History);
            Assert.Equal((new Point2D(4000, 3000), 0.08), windowPlan.Framing);

            // The library opened again on this reading, where it stood; Compare open still, what it found put away.
            var reopened = Field<System.Windows.Window>(main, "_library");
            Assert.NotSame(library, reopened);
            Assert.True(reopened.IsLoaded);
            Assert.Same(after, Field<BimDocument>(reopened, "_document"));
            Assert.Equal((137.0, 91.0, 1100.0, 600.0), (reopened.Left, reopened.Top, reopened.Width, reopened.Height));
            Assert.Same(compare, Field<System.Windows.Window>(main, "_compareWindow"));
            Assert.True(compare.IsLoaded);
            Assert.Null(Prop<object>(compare, "Comparison"));
            Assert.Null(plan.Comparison);
            Assert.Contains("read again", Field<TextBlock>(compare, "_problem").Text);

            // A tab picked brings back the view as this reading has it.
            Assert.True((bool)Call(main, "PickViewTab", "Floor Plan: First Floor")!);
            Assert.Equal(Discipline.Architectural, plan.ActiveDiscipline);
            Assert.Equal(before.Levels[1].Id, plan.ActiveLevelId);
            Assert.True((bool)Call(main, "PickViewTab", "Section: A")!);
            Assert.Same(after.All<SectionMarker>().Single(), section.Marker);

            // Another project opened in its place: everything open on this one closes.
            Call(main, "LoadDocument", ConstructionTests.House(), null, false);
            Idle();
            Assert.Null(main.GetType().GetField("_modelWindow", Hidden)!.GetValue(main));
            Assert.Empty(Field<IEnumerable<System.Windows.Window>>(main, "_planWindows"));
            Assert.False(planWindow.IsLoaded);
            Assert.False(reopened.IsLoaded);
            Assert.False(compare.IsLoaded);
            Assert.Equal(Visibility.Collapsed, Field<FrameworkElement>(main, "SectionPanel").Visibility);
            Assert.Equal(Visibility.Collapsed, Field<FrameworkElement>(main, "SheetPanel").Visibility);
            Assert.DoesNotContain(Tabs(main), tab => tab.Title is "Corner" or "Section: A" || tab.Title.StartsWith("Sheet", StringComparison.Ordinal));
        });
    }

    [Fact]
    public void WhatTheOthersHaveDeletedClosesAndTheRestStays()
    {
        OnUiThread(() =>
        {
            var (main, bob, history) = Shared();
            OpenViews(main);
            var plan = Field<PlanView>(main, "Plan");
            plan.Framing = (new Point2D(2000, 3000), 0.05);
            var kept = Doc(main).Walls.First(wall => wall.LevelId == Doc(main).Levels[1].Id);
            plan.Select(kept);

            // Bob deletes the section, the sheet and the Corner view, and sends it.
            foreach (var gone in new Element[] { bob.Document.All<SectionMarker>().Single(), bob.Document.All<Sheet>().Single(), bob.Document.All<View3D>().Single(view => view.Name == "Corner") })
                history.Execute(new DeleteElementCommand(bob.Document, gone));
            bob.Synchronize("Tidied up", relinquish: true);
            Call(main, "ReloadLatest");
            Idle();

            var after = Doc(main);
            Assert.Empty(after.All<SectionMarker>());
            Assert.Equal(Visibility.Collapsed, Field<FrameworkElement>(main, "SectionPanel").Visibility);
            Assert.Equal(Visibility.Collapsed, Field<FrameworkElement>(main, "SheetPanel").Visibility);
            Assert.Null(Field<SectionView>(main, "Section").Marker);
            Assert.Null(Field<SheetView>(main, "SheetSurface").Sheet);

            // The 3D view, still in its own window, gives way to {3D}; the plan stays as it was, the wall still picked.
            var model = Field<ModelView>(main, "Model3D");
            Assert.Same(after.Default3D, model.View);
            Assert.NotNull(main.GetType().GetField("_modelWindow", Hidden)!.GetValue(main));
            Assert.Equal((new Point2D(2000, 3000), 0.05), plan.Framing);
            Assert.Equal(Discipline.Mechanical, plan.ActiveDiscipline);
            Assert.Same(after.FindElement(kept.Id), Assert.Single(plan.SelectedElements));

            var tabs = Tabs(main).Select(tab => tab.Title).ToList();
            Assert.DoesNotContain("Section: A", tabs);
            Assert.DoesNotContain("Sheet: A-101 - General Arrangement", tabs);
            Assert.DoesNotContain("Corner", tabs);
            Assert.Contains("{3D}", tabs);
            Call(main, "DockModel");
        });
    }
}
