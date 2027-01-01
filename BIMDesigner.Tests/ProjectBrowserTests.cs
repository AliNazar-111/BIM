using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;
using BIMDesigner.UI;
using BIMDesigner.UI.Controls;

namespace BIMDesigner.Tests;

/// <summary>
/// The Project Browser kept through an edit, not rebuilt (round 254): the entries that are the same ones stay, given the new
/// text; only what has changed is made anew; what the user opened, closed or picked stands; an entry kept does what the new
/// one would; and an area plan scheme's storeys are measured only once it is opened.
/// </summary>
[Collection("Wpf")]
public class ProjectBrowserTests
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

    private static MainWindow Opened(BimDocument document)
    {
        var window = new MainWindow();
        typeof(MainWindow).GetMethod("LoadDocument", Hidden)!.Invoke(window, new object?[] { document, null, false });
        return window;
    }

    private static void Refresh(MainWindow window) => typeof(MainWindow).GetMethod("RefreshProjectBrowser", Hidden)!.Invoke(window, null);

    /// <summary>What the window has put off until it is idle, done.</summary>
    private static void Settle()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static TreeViewItem Root(MainWindow window) => (TreeViewItem)Assert.Single(Field<TreeView>(window, "ProjectBrowser").Items);

    private static TreeViewItem Named(TreeViewItem at, string header) => at.Items.OfType<TreeViewItem>().Single(item => item.Header as string == header);

    private static TreeViewItem Of(TreeViewItem at, Level level) => at.Items.OfType<TreeViewItem>().Single(item => ReferenceEquals(item.Tag, level));

    private static int Walls(TreeViewItem entry) => int.Parse(Regex.Match((string)entry.Header, @"(\d+) walls").Groups[1].Value);

    private static void Pick(TreeViewItem entry) =>
        entry.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });

    [Fact]
    public void AnEditKeepsTheBrowsersEntriesAndChangesOnlyWhatItChanged()
    {
        OnUiThread(() =>
        {
            var document = ConstructionTests.House();
            var window = Opened(document);
            var (ground, first) = (document.Levels[0], document.Levels[1]);
            var project = Root(window);
            var plans = Named(project, "Floor Plans");
            var (downstairs, upstairs) = (Of(plans, ground), Of(plans, first));
            Assert.Equal(4, Walls(downstairs));
            Assert.Equal(FontWeights.SemiBold, downstairs.FontWeight);

            // A wall put in downstairs: the same entries, the storey's now counting five walls.
            var outside = document.Walls.First().TypeId;
            Field<UndoStack>(window, "_history").Execute(new AddElementCommand(document,
                new Wall { Start = new Point2D(5000, 0), End = new Point2D(5000, 8000), TypeId = outside, LevelId = ground.Id, UnconnectedHeight = 3000 }, "Wall"));
            Refresh(window);
            Assert.Same(project, Root(window));
            Assert.Same(plans, Named(project, "Floor Plans"));
            Assert.Same(downstairs, Of(plans, ground));
            Assert.Same(upstairs, Of(plans, first));
            Assert.Equal(5, Walls(downstairs));

            // Closed and picked by the user: that stands through a refresh, the code asking for neither again.
            plans.IsExpanded = false;
            upstairs.IsSelected = true;
            Refresh(window);
            Assert.False(plans.IsExpanded);
            Assert.True(upstairs.IsSelected);

            // What the code itself changes is shown: upstairs the plan's storey now, made bold and picked.
            downstairs.IsSelected = upstairs.IsSelected = false;
            Field<PlanView>(window, "Plan").ActiveLevelId = first.Id;
            Refresh(window);
            Assert.Equal(FontWeights.SemiBold, upstairs.FontWeight);
            Assert.Equal(FontWeights.Normal, downstairs.FontWeight);
            Assert.True(upstairs.IsSelected);
            Assert.False(plans.IsExpanded);

            // A storey put in on top comes first, the others kept below it; taken out, it goes and they stay.
            var top = new Level { Name = "Roof Storey", Elevation = 90000 };
            document.AddLevel(top);
            Refresh(window);
            Assert.Same(top, ((TreeViewItem)plans.Items[0]).Tag);
            Assert.Same(downstairs, Of(plans, ground));
            Assert.Same(upstairs, Of(plans, first));
            Assert.Equal(document.Levels.Count, plans.Items.Count);
            document.RemoveLevel(top);
            Refresh(window);
            Assert.DoesNotContain(plans.Items.OfType<TreeViewItem>(), item => ReferenceEquals(item.Tag, top));
            Assert.Same(downstairs, Of(plans, ground));
            Assert.Equal(document.Levels.Count, plans.Items.Count);
        });
    }

    [Fact]
    public void APurgeTakesItsTypesOutOfTheBrowserAndMovesNoOtherEntry()
    {
        OnUiThread(() =>
        {
            // Round 266: those gone are taken out first - one gone from the middle of a long list no longer moves every one after it.
            var document = ConstructionTests.House();
            var window = Opened(document);
            var families = Named(Root(window), "Families");
            var before = families.Items.OfType<TreeViewItem>().SelectMany(family => family.Items.OfType<TreeViewItem>()).ToList();
            var changes = new List<System.Collections.Specialized.NotifyCollectionChangedAction>();
            foreach (var family in families.Items.OfType<TreeViewItem>())
                ((System.Collections.Specialized.INotifyCollectionChanged)family.Items).CollectionChanged += (_, args) => changes.Add(args.Action);

            var tools = (IReadOnlySet<Guid>)typeof(MainWindow).GetMethod("ToolTypes", Hidden)!.Invoke(window, null)!;
            var unused = Purging.Find(document, tools);
            Assert.True(unused.Types.Count > 50, $"{unused.Types.Count} types unused");
            Field<UndoStack>(window, "_history").Execute(Purging.Purge(document, unused.Types, unused.Materials, tools));
            Refresh(window);
            Settle();

            // Each type left has the entry it had, in the order it had; the purged have none; nothing was put in or moved, only taken out.
            var purged = unused.Types.Select(type => type.Id).ToHashSet();
            var after = families.Items.OfType<TreeViewItem>().SelectMany(family => family.Items.OfType<TreeViewItem>()).ToList();
            Assert.Equal(before.Where(entry => entry.Tag is not Core.Elements.ElementType type || !purged.Contains(type.Id)), after);
            Assert.Equal(document.ElementTypes.Count, after.Count);
            Assert.All(changes, change => Assert.Equal(System.Collections.Specialized.NotifyCollectionChangedAction.Remove, change));
            Assert.True(changes.Count >= purged.Count - families.Items.Count);

            // Undone: each put back where it belongs, those kept still the same ones.
            Field<UndoStack>(window, "_history").Undo();
            Refresh(window);
            var again = families.Items.OfType<TreeViewItem>().SelectMany(family => family.Items.OfType<TreeViewItem>()).ToList();
            Assert.Equal(before.Select(entry => entry.Tag), again.Select(entry => entry.Tag));
            Assert.All(after, entry => Assert.Contains(entry, again));
        });
    }

    [Fact]
    public void AnotherProjectsEntriesArePutInWholeAndTheSameReadAgainKeepsWhatWasOpened()
    {
        OnUiThread(() =>
        {
            var window = Opened(ConstructionTests.House());
            var project = Root(window);
            var materials = Named(project, "Materials");
            materials.IsExpanded = true;
            Named(project, "Floor Plans").IsExpanded = false;

            // The same project read again - a new reading of it, under the same name: its entries kept, as opened and closed.
            var reread = ConstructionTests.House();
            typeof(MainWindow).GetMethod("LoadDocument", Hidden)!.Invoke(window, new object?[] { reread, null, false });
            Assert.Same(project, Root(window));
            Assert.Same(materials, Named(project, "Materials"));
            Assert.True(materials.IsExpanded);
            Assert.False(Named(project, "Floor Plans").IsExpanded);
            Assert.All(Named(project, "Floor Plans").Items.OfType<TreeViewItem>(), entry => Assert.Contains((Level)entry.Tag, reread.Levels));

            // Another project: its own entries, put in whole, as a new browser has them.
            var other = ConstructionTests.House();
            other.ProjectInformation.Name = "Harbour Business Park";
            typeof(MainWindow).GetMethod("LoadDocument", Hidden)!.Invoke(window, new object?[] { other, null, false });
            var fresh = Root(window);
            Assert.NotSame(project, fresh);
            Assert.Equal("Harbour Business Park", fresh.Header);
            Assert.False(Named(fresh, "Materials").IsExpanded);
            Assert.True(Named(fresh, "Floor Plans").IsExpanded);
            Assert.Equal(other.ElementTypes.Count, Named(fresh, "Families").Items.OfType<TreeViewItem>().Sum(family => family.Items.Count));
        });
    }

    [Fact]
    public void AnEntryKeptDoesWhatItsNewOneWould()
    {
        OnUiThread(() =>
        {
            var document = ConstructionTests.House();
            var window = Opened(document);
            var (ground, first) = (document.Levels[0], document.Levels[1]);
            var plans = Named(Root(window), "Floor Plans");
            var upstairs = Of(plans, first);

            // Renamed, the storey's entry is kept with the new name - and picking it still shows that storey.
            first.Name = "Upper Floor";
            Refresh(window);
            Assert.Same(upstairs, Of(plans, first));
            Assert.StartsWith("Upper Floor", (string)upstairs.Header);
            Pick(upstairs);
            Assert.Equal(first.Id, Field<PlanView>(window, "Plan").ActiveLevelId);
            Pick(Of(plans, ground));
            Assert.Equal(ground.Id, Field<PlanView>(window, "Plan").ActiveLevelId);
        });
    }

    [Fact]
    public void AnAreaPlanSchemesStoreysAreMeasuredOnlyOnceItIsOpened()
    {
        OnUiThread(() =>
        {
            var document = ConstructionTests.House();
            var window = Opened(document);
            var areas = Named(Root(window), "Area Plans");
            Assert.False(areas.IsExpanded);
            var scheme = areas.Items.OfType<TreeViewItem>().First();
            var waiting = Assert.Single(scheme.Items.OfType<TreeViewItem>());
            Assert.False(waiting.IsEnabled);

            // Opened, then the scheme in it: its storeys are measured, each one shown with its area.
            areas.IsExpanded = true;
            Settle();
            Assert.Same(waiting, Assert.Single(scheme.Items.OfType<TreeViewItem>()));
            scheme.IsExpanded = true;
            Settle();
            Assert.Same(scheme, areas.Items.OfType<TreeViewItem>().First());
            var storeys = scheme.Items.OfType<TreeViewItem>().ToList();
            Assert.Equal(2, storeys.Count);
            Assert.All(storeys, storey => Assert.Contains("—", (string)storey.Header));

            // Kept through a refresh, and picking one still shows that storey's area plan.
            Refresh(window);
            Assert.Same(storeys[^1], scheme.Items.OfType<TreeViewItem>().Last());
            Pick(storeys[^1]);
            var plan = Field<PlanView>(window, "Plan");
            Assert.Equal(AreaPlans.Schemes(document)[0], plan.ActiveAreaScheme);
            Assert.Equal(ground(document).Id, plan.ActiveLevelId);

            // Closed again: put away unmeasured, until it is next opened.
            plan.ActiveAreaScheme = null;
            areas.IsExpanded = scheme.IsExpanded = false;
            Refresh(window);
            Assert.Same(scheme, areas.Items.OfType<TreeViewItem>().First());
            Assert.False(Assert.Single(scheme.Items.OfType<TreeViewItem>()).IsEnabled);

            static Level ground(BimDocument document) => document.Levels.OrderBy(level => level.Elevation).First();
        });
    }
}
