using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Schedules;
using BIMDesigner.Infrastructure.Collaboration;
using BIMDesigner.UI;
using BIMDesigner.UI.Controls;
using BIMDesigner.UI.ViewModels;

namespace BIMDesigner.Tests;

/// <summary>
/// The windows that stand open beside the plan, round 248: closed with their project when another is opened in its place, and
/// kept, following it, when the same one is read again - synchronised with its central model, or the others' changes brought in.
/// </summary>
[Collection("Wpf")]
public class ToolWindowsTests : IDisposable
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"tool-windows-{Guid.NewGuid():N}");

    public ToolWindowsTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { }
    }

    /// <summary>Every window that stands open on a project, and what opens it.</summary>
    private static readonly Dictionary<string, string> Openers = new()
    {
        ["AnalyticalModelWindow"] = "OnAnalyticalLoads", ["AnalysisWindow"] = "OnAnalyse", ["BarScheduleWindow"] = "OnBarSchedule", ["BillWindow"] = "OnBillOfQuantities",
        ["ClashDetectiveWindow"] = "OnClashDetective", ["CompareWindow"] = "OnCompare", ["ComponentLibraryWindow"] = "OnComponentLibrary", ["ConstructionScheduleWindow"] = "OnConstructionProgramme",
        ["CoordinationReviewWindow"] = "OpenCoordinationReview", ["CostPlanWindow"] = "OnCostPlan", ["DaylightWindow"] = "OnDaylight", ["DynamicOverheatingWindow"] = "OpenDynamicOverheating",
        ["EditingRequestsWindow"] = "OnEditingRequests", ["ElectricalWindow"] = "OnElectrical", ["EnergyRatingWindow"] = "OnEnergyRating", ["FillPatternsWindow"] = "OnFillPatterns",
        ["HandoverWindow"] = "OnHandover", ["HeatLossWindow"] = "OnHeatLoss", ["IssuesWindow"] = "OnIssues", ["LineStylesWindow"] = "OnLineStyles", ["ManageLinksWindow"] = "OnManageLinks", ["MaterialsWindow"] = "OnMaterials",
        ["PlanningWindow"] = "OnPlanningDrawings", ["PlanWindow"] = "OnPlanOwnWindow", ["PurgeWindow"] = "OnPurgeUnused", ["ReadinessWindow"] = "OnReadiness", ["RenderWindow"] = "OnRender",
        ["RoomColoursWindow"] = "OnPlanRoomColours", ["SignedSetWindow"] = "OnExportSignedSet", ["SystemsWindow"] = "OnSystemBrowser", ["WarningsWindow"] = "OnWarnings", ["WorksetsWindow"] = "OnWorksets"
    };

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

    private static object? Call(object owner, string name, params object?[] arguments) =>
        owner.GetType().GetMethods(Hidden).First(method => method.Name == name && method.GetParameters().Length == arguments.Length).Invoke(owner, arguments);

    private static void Idle()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => frame.Continue = false);
        Dispatcher.PushFrame(frame);
    }

    /// <summary>The coordination tests' house with a steel frame beside it, to analyse.</summary>
    private static BimDocument House()
    {
        var document = ConstructionTests.House();
        var (ground, first) = (document.Levels[0], document.Levels[1]);
        var column = document.TypesOf<ColumnType>().First(type => type.Name == "Concrete 300 x 300");
        var beam = document.TypesOf<BeamType>().First();
        foreach (var x in new[] { 20000.0, 25000.0 })
            document.Add(new Column { TypeId = column.Id, LevelId = ground.Id, TopLevelId = first.Id, Location = new Point2D(x, 0), Structural = true });
        document.Add(new Beam { TypeId = beam.Id, LevelId = first.Id, Start = new Point2D(20000, 0), End = new Point2D(25000, 0) });
        document.Add(new Room { Location = new Point2D(2000, 6000), LevelId = ground.Id, Name = "Living Room" });
        return document;
    }

    private static MainWindow Open(BimDocument document)
    {
        var window = new MainWindow();
        Call(window, "LoadDocument", document, null, false);
        return window;
    }

    private static void OpenTool(MainWindow main, string opener)
    {
        var method = typeof(MainWindow).GetMethods(Hidden).First(each => each.Name == opener);
        method.Invoke(main, method.GetParameters().Length == 0 ? null : new object[] { main, new RoutedEventArgs() });
    }

    /// <summary>The tool windows the main window has open, by their kind.</summary>
    private static Dictionary<string, System.Windows.Window> OpenTools(MainWindow main) =>
        typeof(MainWindow).GetFields(Hidden).Where(field => Openers.ContainsKey(field.FieldType.Name)).Select(field => field.GetValue(main)).OfType<System.Windows.Window>()
            .Concat(Field<IEnumerable<System.Windows.Window>>(main, "_planWindows")).Where(window => window.IsLoaded).ToDictionary(window => window.GetType().Name);

    [Fact]
    public void EveryWindowOpenOnAProjectClosesWhenAnotherIsOpened()
    {
        OnUiThread(() =>
        {
            var main = Open(House());
            foreach (var opener in Openers.Values) OpenTool(main, opener);
            OpenTool(main, "OnKeyboardShortcuts");
            var open = OpenTools(main);
            Assert.Equal(Openers.Keys.Order(), open.Keys.Order());
            OpenTool(main, "OnToggleSchedules");
            Assert.NotEmpty(Scheduled(main));

            Call(main, "LoadDocument", ConstructionTests.House(), null, false);
            Idle();
            Assert.Empty(OpenTools(main).Keys);

            // The schedule under the plan is the new project's.
            var shown = Field<BimDocument>(main, "_document");
            Assert.NotEmpty(Scheduled(main));
            Assert.All(Scheduled(main), element => Assert.True(Has(shown, element)));

            // The keyboard's shortcuts are the app's, not the project's: they stay.
            Assert.True(Field<System.Windows.Window>(main, "_shortcutsWindow").IsLoaded);
            Field<System.Windows.Window>(main, "_shortcutsWindow").Close();
        });
    }

    /// <summary>A project with no schedule leaves none of the last one's rows to type into.</summary>
    [Fact]
    public void AProjectWithNoScheduleShowsNoneOfTheLastOnesRows()
    {
        OnUiThread(() =>
        {
            var main = Open(House());
            OpenTool(main, "OnToggleSchedules");
            Assert.NotEmpty(Scheduled(main));
            var bare = BimDocument.CreateDefault();
            bare.Schedules.Clear();
            Call(main, "LoadDocument", bare, null, false);
            Assert.Empty(Scheduled(main));
            Assert.Empty(Field<DataGrid>(main, "ScheduleGrid").Columns);
        });
    }

    /// <summary>What the rows of the schedule under the plan are of.</summary>
    private static List<Element> Scheduled(MainWindow main) => Field<DataGrid>(main, "ScheduleGrid").Items.OfType<ScheduleRowView>().Select(row => row.Element).OfType<Element>().ToList();

    /// <summary>What a window's lists hold of a project: the elements, types and materials their rows are of.</summary>
    private static IEnumerable<object> Held(System.Windows.Window window)
    {
        IEnumerable<object> Of(object? item) => item switch
        {
            Element or ElementType or Material => new[] { item },
            Warning warning => warning.Elements,
            TreeViewItem branch => Of(branch.Tag).Concat(branch.Items.Cast<object>().SelectMany(Of)),
            FrameworkElement row => Of(row.Tag),
            _ => Array.Empty<object>()
        };

        foreach (var field in window.GetType().GetFields(Hidden))
            switch (field.GetValue(window))
            {
                case ItemsControl list:
                    foreach (var held in list.Items.Cast<object>().SelectMany(Of)) yield return held;
                    break;
                case List<(CheckBox Box, object Item)> checks:
                    foreach (var held in checks.SelectMany(check => Of(check.Item))) yield return held;
                    break;
            }
    }

    private static bool Has(BimDocument document, object held) => held switch
    {
        Element element => ReferenceEquals(document.FindElement(element.Id), element),
        ElementType type => document.ElementTypes.Any(each => ReferenceEquals(each, type)),
        Material material => document.Materials.Any(each => ReferenceEquals(each, material)),
        _ => true
    };

    [Fact]
    public void ASharedProjectReadAgainKeepsItsWindowsAndTheyFollowIt()
    {
        OnUiThread(() =>
        {
            var main = Open(House());
            typeof(MainWindow).GetProperty("WorkshareUser", Hidden)!.SetValue(main, "ann");
            typeof(MainWindow).GetProperty("LocalCopiesFolder", Hidden)!.SetValue(main, Path.Combine(_folder, "ann"));
            var central = Path.Combine(_folder, "house.bimx");
            Call(main, "EnableWorksharing", central);
            foreach (var (kind, opener) in Openers)
                if (kind is not ("PlanWindow" or "CompareWindow" or "ComponentLibraryWindow")) OpenTool(main, opener);
            OpenTool(main, "OnToggleSchedules");
            var schedules = Field<ComboBox>(main, "SchedulePicker");
            schedules.SelectedItem = schedules.Items.Cast<ScheduleDefinition>().First(each => each.Category == BuiltInCategory.Windows);
            Assert.NotEqual(0, schedules.SelectedIndex);
            var before = Field<BimDocument>(main, "_document");
            var schedule = ((ScheduleDefinition)schedules.SelectedItem).Id;
            var open = OpenTools(main);
            var holding = open.Where(each => Held(each.Value).Any()).Select(each => each.Key).ToList();
            foreach (var kind in new[] { "MaterialsWindow", "PurgeWindow", "WarningsWindow", "HeatLossWindow", "SystemsWindow" }) Assert.Contains(kind, holding);

            // The warnings take too long to check at every change: how long is not left to the machine running this.
            var warnings = open["WarningsWindow"];
            var took = warnings.GetType().GetField("_took", Hidden)!;
            took.SetValue(warnings, TimeSpan.FromSeconds(10));

            // Bob moves a wall and sends it; Ann brings it in.
            var bob = WorkshareSession.CreateLocal(central, "bob", Path.Combine(_folder, "bob"));
            var history = new UndoStack { Hold = _ => (null, bob.Borrow()) };
            var wall = bob.Document.Walls.First();
            history.Execute(new MoveElementsCommand(new Element[] { wall }, new Vector2D(0, -500), "Move", bob.Document));
            bob.Synchronize("Moved a wall", relinquish: true);
            Call(main, "ReloadLatest");
            Idle();

            var after = Field<BimDocument>(main, "_document");
            Assert.NotSame(before, after);
            Assert.Equal(wall.Start.Y, after.Walls.First(each => each.Id == wall.Id).Start.Y, 3);
            Assert.Equal(open.Keys.Order(), OpenTools(main).Keys.Order());

            // They say they are out of date, and one picked is still what is in the model.
            Assert.Contains("Check Again", Field<TextBlock>(warnings, "_said").Text);
            var listed = Field<ListBox>(warnings, "_list");
            listed.SelectedItem = listed.Items.OfType<ListBoxItem>().First(item => item.Tag is Warning { Elements.Count: > 0 });
            var plan = Field<PlanView>(main, "Plan");
            Assert.NotEmpty(plan.SelectedElements);
            Assert.All(plan.SelectedElements, element => Assert.True(Has(after, element)));
            Call(warnings, "Check");

            var stale = open.Where(each => Held(each.Value).Any(held => !Has(after, held))).Select(each => each.Key).ToList();
            Assert.Empty(stale);

            // The same schedule under the plan, its rows what is in the project now.
            Assert.Equal(schedule, ((ScheduleDefinition)schedules.SelectedItem).Id);
            Assert.NotEmpty(Scheduled(main));
            Assert.All(Scheduled(main), element => Assert.True(Has(after, element)));

            // And an edit made since reaches them too, the warnings checked again by themselves where that is quick.
            took.SetValue(warnings, TimeSpan.Zero);
            var checkedLast = Field<object>(warnings, "_warnings");
            var made = new Material("Made since");
            Field<UndoStack>(main, "_history").Execute(new AddMaterialCommand(after, made));
            Assert.Contains(made, Held(open["MaterialsWindow"]));
            Assert.Contains(made, Held(open["PurgeWindow"]));
            for (var clock = Stopwatch.StartNew(); ReferenceEquals(checkedLast, Field<object>(warnings, "_warnings")) && clock.Elapsed < TimeSpan.FromMinutes(1); Thread.Sleep(50)) Idle();
            Assert.NotSame(checkedLast, Field<object>(warnings, "_warnings"));
            foreach (var window in OpenTools(main).Values) window.Close();
        });
    }
}
