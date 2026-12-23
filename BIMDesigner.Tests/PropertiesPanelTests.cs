using System.ComponentModel;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.UI;
using BIMDesigner.UI.Controls;
using BIMDesigner.UI.ViewModels;
using Xunit.Abstractions;

namespace BIMDesigner.Tests;

/// <summary>
/// The Properties panel kept from one pick to the next, not made again (round 255): the rows that are the same rows given the new values,
/// only those not shown before made - and what it shows each time just what a panel made afresh would show.
/// </summary>
[Collection("Wpf")]
public class PropertiesPanelTests(ITestOutputHelper output)
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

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
        if (failure is not null) throw new Exception("Failed on the UI thread.", failure);
    }

    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden)!.GetValue(owner)!;

    /// <summary>What a list of the panel shows, group by group in order: each row's group, name and value.</summary>
    private static List<string> Shown(ItemsControl list) => list.ItemsSource is ICollectionView { Groups: { } groups }
        ? groups.OfType<CollectionViewGroup>().SelectMany(group => group.Items.OfType<ParameterRow>().Select(row => $"{group.Name} | {row.Name} | {row.Text}")).ToList()
        : new List<string>();

    [Fact]
    public void PickingOneThingAfterAnotherKeepsThePanelAndShowsWhatAFreshOneWould()
    {
        OnUiThread(() =>
        {
            var document = LargeModelTests.Rooms(2);
            var ground = document.Levels.OrderBy(level => level.Elevation).First();
            document.Add(new Room { LevelId = ground.Id, Location = new Point2D(2000, 2000), Name = "Office" });
            var window = new MainWindow();
            typeof(MainWindow).GetMethod("LoadDocument", Hidden)!.Invoke(window, new object?[] { document, null, false });
            var plan = Field<PlanView>(window, "Plan");
            var (own, ofType) = (Field<ItemsControl>(window, "InstanceParameterList"), Field<ItemsControl>(window, "TypeParameterList"));

            var walls = document.Walls.Where(wall => wall.LevelId == ground.Id).ToList();
            var inside = walls.Where(wall => document.GetWallType(wall)!.Function == WallFunction.Interior).ToList();
            var outside = walls.First(wall => document.GetWallType(wall)!.Function == WallFunction.Exterior);
            var picks = new (string Name, Element? Element)[]
            {
                ("a partition", inside[0]), ("another partition", inside[1]), ("an outside wall", outside), ("a door", document.All<Door>().First()),
                ("a window", document.All<BIMDesigner.Core.Architecture.Window>().First()), ("a room", document.All<Room>().First()), ("a floor", document.All<Floor>().First()),
                ("nothing", null), ("a partition", inside[0]), ("a door", document.All<Door>().First()), ("another door", document.All<Door>().Last())
            };

            var kept = new List<string>();
            foreach (var (name, element) in picks)
            {
                var before = own.ItemsSource;
                plan.Select(element);
                var shown = Shown(own);
                if (ReferenceEquals(before, own.ItemsSource)) kept.Add(name);
                output.WriteLine($"{name}: {(ReferenceEquals(before, own.ItemsSource) ? "kept" : "made afresh")}, {shown.Count} rows");

                // Made afresh, the panel shows the same.
                own.ItemsSource = null;
                ofType.ItemsSource = null;
                typeof(MainWindow).GetMethod("RefreshProperties", Hidden)!.Invoke(window, null);
                var fresh = Shown(own);
                if (!shown.SequenceEqual(fresh))
                    output.WriteLine("  differs:\n    " + string.Join("\n    ", shown.Zip(fresh).Where(pair => pair.First != pair.Second).Take(6).Select(pair => $"{pair.First}  <>  {pair.Second}")));
                Assert.Equal(fresh, shown);
            }

            // Kept from one wall to the next, from a door to a window and from door to door; made afresh where fewer rows would be kept than
            // changed - a wall after the view's own, a door after a wall, a room, a floor.
            Assert.Equal(new[] { "another partition", "an outside wall", "a window", "another door" }, kept);
        });
    }

    [Fact]
    public void AnEditInThePanelKeepsItsRowsAndShowsTheNewValue()
    {
        OnUiThread(() =>
        {
            var document = LargeModelTests.Rooms(2);
            var window = new MainWindow();
            typeof(MainWindow).GetMethod("LoadDocument", Hidden)!.Invoke(window, new object?[] { document, null, false });
            var own = Field<ItemsControl>(window, "InstanceParameterList");
            var wall = document.Walls.First();
            Field<PlanView>(window, "Plan").Select(wall);
            var view = own.ItemsSource;
            var rows = ((ICollectionView)view!).SourceCollection.Cast<ParameterRow>().ToList();
            var offset = rows.Single(row => row.Name == "Base Offset");
            var comments = rows.Single(row => row.Name == "Comments");
            var changes = new List<string>();
            offset.PropertyChanged += (_, args) => changes.Add(args.PropertyName ?? "");
            string Fresh(string name)
            {
                var list = new ItemsControl();
                typeof(MainWindow).GetMethod("ShowRows", Hidden)!.Invoke(window, new object?[] { list, new[] { (IReadOnlyList<BIMDesigner.Core.Parameters.ParameterValue>)wall.GetInstanceParameters(document).ToList() } });
                return ((ICollectionView)list.ItemsSource!).SourceCollection.Cast<ParameterRow>().Single(row => row.Name == name).Text;
            }

            // A new offset typed in: the model takes it, the panel is shown again over the same rows, and the row says what a fresh one would.
            var was = offset.Text;
            offset.Text = "150";
            Assert.Equal(150, wall.BaseOffset, 6);
            Assert.Same(view, own.ItemsSource);
            Assert.Equal(rows, ((ICollectionView)own.ItemsSource!).SourceCollection.Cast<ParameterRow>());
            Assert.Contains(string.Empty, changes);
            Assert.NotEqual(was, offset.Text);
            Assert.Equal(Fresh("Base Offset"), offset.Text);

            // Undone, the same rows say what it was; a comment written stays written, and with it.
            System.Windows.Input.ApplicationCommands.Undo.Execute(null, window);
            Assert.Equal(0, wall.BaseOffset, 6);
            Assert.Same(view, own.ItemsSource);
            Assert.Equal(was, offset.Text);
            comments.Text = "Check the head";
            Assert.Equal("Check the head", wall.Comments);
            Assert.Equal("Check the head", comments.Text);
            Assert.Same(view, own.ItemsSource);
        });
    }
}
