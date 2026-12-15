using System.ComponentModel;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Schedules;
using BIMDesigner.Infrastructure.Serialization;
using BIMDesigner.UI;
using BIMDesigner.UI.ViewModels;

namespace BIMDesigner.Tests;

/// <summary>
/// Schedules sorted by several fields in turn, each level grouping or not, its groups headed, footed
/// and spaced as it asks (round 233). Five walls on two floors, of two types, each a length:
///
///   W1 Ground Floor, Interior - Partition 125mm, 2000
///   W2 First Floor,  Interior - Partition 125mm, 6000
///   W3 First Floor,  Generic - 200mm,            4000
///   W4 Ground Floor, Generic - 200mm,            1000
///   W5 First Floor,  Generic - 200mm,            3000
///
/// "First Floor" comes before "Ground Floor", and "Generic" before "Interior", by the alphabet.
/// </summary>
public class MultiSortScheduleTests
{
    private const string First = "First Floor", Ground = "Ground Floor", Generic = "Generic - 200mm", Partition = "Interior - Partition 125mm";

    internal static BimDocument FiveWalls()
    {
        var document = BimDocument.CreateDefault();
        var level = document.Levels.ToDictionary(each => each.Name, each => each.Id);
        var type = document.TypesOf<WallType>().ToDictionary(each => each.Name, each => each.Id);
        var y = 0.0;
        foreach (var (mark, floor, kind, length) in new[]
                 {
                     ("W1", Ground, Partition, 2000.0), ("W2", First, Partition, 6000.0), ("W3", First, Generic, 4000.0),
                     ("W4", Ground, Generic, 1000.0), ("W5", First, Generic, 3000.0)
                 })
        {
            document.Add(new Wall { Start = new Point2D(0, y), End = new Point2D(length, y), TypeId = type[kind], LevelId = level[floor], Mark = mark });
            y += 2000;
        }

        return document;
    }

    private static ScheduleDefinition Walls(params ScheduleSortLevel[] levels)
    {
        var schedule = new ScheduleDefinition("Walls by floor", BuiltInCategory.Walls, "Mark", "Base Constraint", "Type Name", "Length");
        schedule.Sorting.AddRange(levels);
        return schedule;
    }

    private static string[] Marks(IEnumerable<ScheduleRow> rows) => rows.Select(row => row.Text("Mark")).ToArray();

    [Fact]
    public void RowsSortByEachLevelInTurnTheLaterOnlyAmongThoseAlikeInTheEarlier()
    {
        var document = FiveWalls();
        Assert.Equal(new[] { First, Ground }, Schedule.Run(document, Walls()).Rows.Select(row => row.Text("Base Constraint")).Distinct().Order(StringComparer.OrdinalIgnoreCase));

        // Floor, then type, then the longest first: First Floor's Generic walls W3 (4 m) and W5 (3 m), its Partition W2; then Ground's W4, W1.
        var result = Schedule.Run(document, Walls(new("Base Constraint"), new("Type Name"), new("Length", descending: true)));
        Assert.Equal(new[] { "W3", "W5", "W2", "W4", "W1" }, Marks(result.Rows));

        // Ground Floor first: W4 and W1 there, Generic first; then First Floor's.
        result = Schedule.Run(document, Walls(new("Base Constraint", descending: true), new("Type Name"), new("Length", descending: true)));
        Assert.Equal(new[] { "W4", "W1", "W3", "W5", "W2" }, Marks(result.Rows));

        // Only putting rows in order parts them into no groups.
        Assert.Empty(result.Groups);

        // By length alone, shortest first: 1, 2, 3, 4, 6 m.
        Assert.Equal(new[] { "W4", "W1", "W5", "W3", "W2" }, Marks(Schedule.Run(document, Walls(new ScheduleSortLevel("Length"))).Rows));
    }

    [Fact]
    public void EachGroupingLevelPartsTheRowsWithinTheGroupsOfTheOneBefore()
    {
        var document = FiveWalls();
        var result = Schedule.Run(document, Walls(
            new("Base Constraint") { Header = true, Footer = true },
            new("Type Name") { Header = true, Footer = true },
            new("Length", descending: true)));

        Assert.Equal(new[] { First, Ground }, result.Groups.Select(group => group.Heading));
        var (first, ground) = (result.Groups[0], result.Groups[1]);
        Assert.Equal(new[] { "W3", "W5", "W2" }, Marks(first.Rows));
        Assert.Equal(13000, first.Subtotals["Length"], 6);
        Assert.Equal(3000, ground.Subtotals["Length"], 6);

        // Within each floor, its types: First Floor's Generic 4 + 3 = 7 m and Partition 6 m; Ground's 1 m and 2 m.
        Assert.Equal(new[] { (Generic, 7000.0, 1), (Partition, 6000.0, 1) }, first.Groups.Select(group => (group.Heading, Math.Round(group.Subtotals["Length"], 6), group.Depth)));
        Assert.Equal(new[] { (Generic, 1000.0), (Partition, 2000.0) }, ground.Groups.Select(group => (group.Heading, Math.Round(group.Subtotals["Length"], 6))));
        Assert.Equal(new[] { "W3", "W5" }, Marks(first.Groups[0].Rows));
        Assert.All(result.Groups.SelectMany(group => group.Groups), group => Assert.Empty(group.Groups));

        // Subtotals add up, depth by depth, to the total: the document does not contradict itself.
        Assert.Equal(16000, result.Totals["Length"], 6);
        Assert.Equal(result.Totals["Length"], result.Groups.Sum(group => group.Subtotals["Length"]), 6);
        Assert.Equal(result.Totals["Length"], result.Groups.SelectMany(group => group.Groups).Sum(group => group.Subtotals["Length"]), 6);
        Assert.Equal(new[] { First, Generic, Partition, Ground, Generic, Partition }, result.AllGroups().Select(group => group.Heading));
    }

    [Fact]
    public void ASortOnlyLevelBetweenTwoGroupingLevelsKeepsApartRunsAlikeInTheLaterField()
    {
        // Three 2 m walls on the ground floor: A and C Generic, B Partition.
        var document = BimDocument.CreateDefault();
        var ground = document.Levels.Single(level => level.Name == Ground).Id;
        var types = document.TypesOf<WallType>().ToDictionary(type => type.Name, type => type.Id);
        foreach (var (mark, kind, y) in new[] { ("A", Generic, 0.0), ("B", Partition, 2000.0), ("C", Generic, 4000.0) })
            document.Add(new Wall { Start = new Point2D(0, y), End = new Point2D(2000, y), TypeId = types[kind], LevelId = ground, Mark = mark });

        // Grouped by floor, put in order of type without grouping, grouped by length: under Ground Floor, the
        // Generic walls' 2 m and the Partition's 2 m are two groups, not one - they are not together in the list.
        var result = Schedule.Run(document, Walls(new("Base Constraint") { Header = true }, new("Type Name"), new("Length") { Header = true, Footer = true }));
        var floor = Assert.Single(result.Groups);
        Assert.Equal(2, floor.Groups.Count);
        Assert.Equal(floor.Groups[0].Heading, floor.Groups[1].Heading);
        Assert.Equal(new[] { "A", "C" }, Marks(floor.Groups[0].Rows));
        Assert.Equal(new[] { "B" }, Marks(floor.Groups[1].Rows));
    }

    [Fact]
    public void TheSheetTableHeadsFootsAndSpacesEachGroupAsItsLevelAsks()
    {
        var document = FiveWalls();
        var schedule = Walls(
            new("Base Constraint") { Header = true, Footer = true, FooterShows = ScheduleFooter.TitleAndTotals, BlankLine = true },
            new("Type Name") { Header = true, Footer = true, FooterShows = ScheduleFooter.CountAndTotals },
            new("Length", descending: true));
        schedule.GrandTotalShows = ScheduleFooter.TotalsOnly;
        var result = Schedule.Run(document, schedule);
        var length = result.Columns.Single(column => column.Field == "Length");
        string L(double mm) => Schedule.TotalText(length, mm);

        var table = ScheduleTable.Of(result, withFormats: false);
        var kinds = table.Lines.Select(line => line.Kind).ToArray();
        const ScheduleLineKind Heading = ScheduleLineKind.GroupHeading, Row = ScheduleLineKind.Row, Sub = ScheduleLineKind.Subtotal, Blank = ScheduleLineKind.Blank;
        Assert.Equal(new[]
        {
            ScheduleLineKind.Title, ScheduleLineKind.Header,
            Heading, Heading, Row, Row, Sub, Heading, Row, Sub, Sub, Blank,
            Heading, Heading, Row, Sub, Heading, Row, Sub, Sub, Blank,
            ScheduleLineKind.Total
        }, kinds);

        // The headings: each floor, each type within it set further in.
        var headings = table.Lines.Where(line => line.Kind == Heading).Select(line => (line.Cells[0], line.Indent)).ToArray();
        Assert.Equal(new[] { (First, 0.0), (Generic, 3.0), (Partition, 3.0), (Ground, 0.0), (Generic, 3.0), (Partition, 3.0) }, headings);

        // The footers: each type's its count, each floor's its name, each with its length; the grand total its length alone.
        var footers = table.Lines.Where(line => line.Kind is Sub or ScheduleLineKind.Total).Select(line => (line.Cells[0], line.Cells[3])).ToArray();
        Assert.Equal(new[]
        {
            ("2", L(7000)), ("1", L(6000)), (First, L(13000)),
            ("1", L(1000)), ("1", L(2000)), (Ground, L(3000)),
            ("", L(16000))
        }, footers);
        Assert.Equal(new[] { "W3", "W5", "W2", "W4", "W1" }, table.Lines.Where(line => line.Kind == Row).Select(line => line.Cells[0]));

        // The CSV is the same lines: title, a gap, the headings, then line for line.
        static string Csv(string text) => text.Contains(',') ? $"\"{text}\"" : text;
        var csv = ScheduleCsv.Write(result).Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
        Assert.Equal(table.Lines.Count + 1, csv.Length);
        Assert.Equal(new[] { "Walls by floor", "", "Mark,Base Constraint,Type Name,Length", First, Generic, $"W3,{First},{Generic},{Csv(L(4000))}" }, csv.Take(6));
        Assert.Equal($"{First},,,{Csv(L(13000))}", csv[11]);
        Assert.Equal("", csv[12]);
        Assert.Equal($",,,{Csv(L(16000))}", csv[^1]);

        // Footers saying title, count and totals, the grand total called what it is told to.
        schedule.Sorting[0].FooterShows = ScheduleFooter.TitleCountAndTotals;
        schedule.Sorting[1].FooterShows = ScheduleFooter.TotalsOnly;
        (schedule.GrandTotalShows, schedule.GrandTotalTitle) = (ScheduleFooter.TitleCountAndTotals, "All walls");
        footers = ScheduleTable.Of(document, schedule).Lines.Where(line => line.Kind is Sub or ScheduleLineKind.Total).Select(line => (line.Cells[0], line.Cells[3])).ToArray();
        Assert.Equal(("", L(7000)), footers[0]);
        Assert.Equal(($"{First}: 3", L(13000)), footers[2]);
        Assert.Equal(("All walls: 5", L(16000)), footers[^1]);
    }

    [Fact]
    public void AShareOfItsGroupIsOfTheRowsAlikeDownToTheFirstLevelThatGroups()
    {
        var document = FiveWalls();
        var schedule = Walls(new("Base Constraint"), new("Type Name") { Header = true, Footer = true }, new("Length", descending: true));
        schedule.Calculated.Add(new CalculatedField { Name = "Share", Kind = CalculatedKind.Percentage, PercentageOf = "Length", ByGroup = true });
        schedule.Fields.Add("Share");

        // First Floor's Generic walls are 4 m and 3 m: 4/7 and 3/7 of theirs - not of every Generic wall's 8 m, as grouping by type alone would have it.
        var shares = Schedule.Run(document, schedule).Rows.ToDictionary(row => row.Text("Mark"), row => Schedule.Numeric(row["Share"])!.Value);
        Assert.Equal(400.0 / 7, shares["W3"], 6);
        Assert.Equal(300.0 / 7, shares["W5"], 6);
        Assert.Equal(new[] { 100.0, 100.0, 100.0 }, new[] { shares["W2"], shares["W4"], shares["W1"] });
    }

    [Fact]
    public void BlanksComeLastWhicheverWayALevelRuns()
    {
        var document = FiveWalls();
        foreach (var wall in document.All<Wall>().Where(wall => wall.Mark is "W2" or "W4")) wall.Mark = string.Empty;
        var schedule = new ScheduleDefinition("Marks", BuiltInCategory.Walls, "Mark", "Length");

        schedule.Sorting.Add(new ScheduleSortLevel("Mark"));
        Assert.Equal(new[] { "W1", "W3", "W5", "", "" }, Marks(Schedule.Run(document, schedule).Rows));
        schedule.Sorting[0].Descending = true;
        Assert.Equal(new[] { "W5", "W3", "W1", "", "" }, Marks(Schedule.Run(document, schedule).Rows));

        // Grouped, those with none are the last group, "(none)".
        schedule.Sorting[0].Header = true;
        Assert.Equal(new[] { "W5", "W3", "W1", "(none)" }, Schedule.Run(document, schedule).Groups.Select(group => group.Heading));
    }

    [Fact]
    public void TheOneSortAndGroupSayAndSetTheFirstLevels()
    {
        // Grouped by system and sorted by size: the system's level first, headed and subtotalled, then the size's.
        var pipes = new ScheduleDefinition("Pipes", BuiltInCategory.Pipes, "System", "Size", "Length") { SortBy = "Size", GroupBy = "System" };
        Assert.Equal(new[] { ("System", true, true, false), ("Size", false, false, false) }, pipes.Sorting.Select(level => (level.Field, level.Header, level.Footer, level.Descending)));
        Assert.Equal(("Size", "System"), (pipes.SortBy, pipes.GroupBy));

        // Sorted and grouped by the same field, in either order: one level.
        foreach (var same in new[]
                 {
                     new ScheduleDefinition("A", BuiltInCategory.Walls, "Type Name") { SortBy = "Type Name", GroupBy = "Type Name" },
                     new ScheduleDefinition("B", BuiltInCategory.Walls, "Type Name") { GroupBy = "Type Name", SortBy = "Type Name" }
                 })
        {
            var level = Assert.Single(same.Sorting);
            Assert.Equal(("Type Name", true), (level.Field, level.Groups));
            Assert.Equal(("Type Name", "Type Name"), (same.SortBy, same.GroupBy));
        }

        // Sorted by something else: that level changed, the group kept.
        pipes.SortBy = "Length";
        Assert.Equal(new[] { "System", "Length" }, pipes.Sorting.Select(level => level.Field));
        pipes.GroupBy = null;
        Assert.Equal(new[] { "Length" }, pipes.Sorting.Select(level => level.Field));

        // The schedules a project starts with sort and group as they did.
        var defaults = ScheduleDefinition.Defaults().ToDictionary(schedule => schedule.Name);
        Assert.Equal(("Type Name", "Type Name", 1), (defaults["Wall Schedule"].SortBy, defaults["Wall Schedule"].GroupBy, defaults["Wall Schedule"].Sorting.Count));
        Assert.Equal(new[] { "System", "Size" }, defaults["Pipe Schedule"].Sorting.Select(level => level.Field));
        Assert.Equal(("Mark", null), (defaults["Door Schedule"].SortBy, defaults["Door Schedule"].GroupBy));
    }

    [Fact]
    public void AFileKeepsItsLevelsAndAnOlderFilesSortAndGroupBecomeLevels()
    {
        var document = FiveWalls();
        var schedule = Walls(
            new("Base Constraint", descending: true) { Header = true, Footer = true, FooterShows = ScheduleFooter.TitleAndTotals, BlankLine = true },
            new("Type Name") { Footer = true, FooterShows = ScheduleFooter.TotalsOnly },
            new("Length", descending: true));
        (schedule.GrandTotalShows, schedule.GrandTotalTitle) = (ScheduleFooter.CountAndTotals, "All walls");
        document.Schedules.Add(schedule);

        static object Said(ScheduleSortLevel level) => (level.Field, level.Descending, level.Header, level.Footer, level.FooterShows, level.BlankLine);
        var json = ProjectFile.ToJson(document);
        var kept = ProjectFile.FromJson(json).Schedules.Single(each => each.Id == schedule.Id);
        Assert.Equal(schedule.Sorting.Select(Said), kept.Sorting.Select(Said));
        Assert.Equal((ScheduleFooter.CountAndTotals, "All walls"), (kept.GrandTotalShows, kept.GrandTotalTitle));

        // A file from before the levels: its one sort and one group, read as the group's level then the sort's -
        // not subtotalled, as it was not totalled.
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        var saved = node["schedules"]!.AsArray().Single(each => each!["id"]!.GetValue<Guid>() == schedule.Id)!.AsObject();
        Assert.True(saved.Remove("sorting"));
        saved.Remove("grandTotalShows");
        saved.Remove("grandTotalTitle");
        saved["sortBy"] = "Mark";
        saved["sortDescending"] = true;
        saved["groupBy"] = "Type Name";
        saved["showTotals"] = false;
        var older = ProjectFile.FromJson(node.ToJsonString()).Schedules.Single(each => each.Id == schedule.Id);
        Assert.Equal(new object[] { ("Type Name", false, true, false, ScheduleFooter.TitleCountAndTotals, false), ("Mark", true, false, false, ScheduleFooter.TitleCountAndTotals, false) },
            older.Sorting.Select(Said));
        Assert.Equal((ScheduleFooter.TitleCountAndTotals, "Total", false), (older.GrandTotalShows, older.GrandTotalTitle, older.ShowTotals));

        // Copied, the copy's levels are its own; an edit to them is a step to undo.
        var copy = schedule.Copy("Copy");
        copy.Sorting[0].Field = "Mark";
        copy.Sorting.RemoveAt(2);
        Assert.Equal("Base Constraint", schedule.Sorting[0].Field);
        var history = new UndoStack();
        history.Execute(ScheduleCommands.Change(schedule, copy));
        Assert.Equal(new[] { "Mark", "Type Name" }, schedule.Sorting.Select(level => level.Field));
        history.Undo();
        Assert.Equal(new[] { "Base Constraint", "Type Name", "Length" }, schedule.Sorting.Select(level => level.Field));
        Assert.Equal("All walls", schedule.GrandTotalTitle);
    }
}

/// <summary>The levels set in the schedule's properties, and the grid grouped by each that groups.</summary>
[Collection("Wpf")]
public class MultiSortScheduleWindowTests
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static object? Call(object target, string name, params object?[] arguments) =>
        target.GetType().GetMethods(Hidden).First(method => method.Name == name && method.GetParameters().Length == arguments.Length).Invoke(target, arguments);

    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden)!.GetValue(target)!;

    /// <summary>What was put off to the dispatcher, done.</summary>
    private static void Settle()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, () => frame.Continue = false);
        Dispatcher.PushFrame(frame);
    }

    [Fact]
    public void LevelsAreSetInThePropertiesAndTheGridGroupsByEach()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null) new App().InitializeComponent();
                var document = MultiSortScheduleTests.FiveWalls();
                var window = new MainWindow();
                Call(window, "LoadDocument", document, null, false);

                // In the Sorting/Grouping tab: by floor, headed and footed; then by type, headed; then the longest first.
                var schedule = new ScheduleDefinition("Walls by floor", BuiltInCategory.Walls, "Mark", "Base Constraint", "Type Name", "Length");
                Func<ScheduleEditorWindow, bool> accept = editor =>
                {
                    var tab = (StackPanel)editor.FindName("SortingDetails");
                    List<ComboBox> Picks() => tab.Children.OfType<StackPanel>().SelectMany(row => row.Children.OfType<ComboBox>()).Where(box => box.Width == 240).ToList();
                    List<CheckBox> Ticks(int level) => tab.Children.OfType<StackPanel>().Where(row => row.Children.OfType<CheckBox>().Any(box => Equals(box.Content, "Header")))
                        .ElementAt(level).Children.OfType<CheckBox>().ToList();

                    Assert.Equal(4, Picks().Count);
                    Assert.Equal(new[] { true, false, false, false }, Picks().Select(box => box.IsEnabled));
                    Picks()[0].SelectedItem = "Base Constraint";
                    Settle();
                    Ticks(0)[0].IsChecked = true;
                    Ticks(0)[0].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Ticks(0)[1].IsChecked = true;
                    Ticks(0)[1].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Picks()[1].SelectedItem = "Type Name";
                    Settle();
                    Ticks(1)[0].IsChecked = true;
                    Ticks(1)[0].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Picks()[2].SelectedItem = "Length";
                    Settle();
                    var order = tab.Children.OfType<StackPanel>().SelectMany(row => row.Children.OfType<ComboBox>()).Where(box => box.Width == 110).ElementAt(2);
                    order.SelectedIndex = 1;
                    Assert.Equal(new[] { true, true, true, true }, Picks().Select(box => box.IsEnabled));

                    // A level taken away moves those after it up.
                    Picks()[3].SelectedItem = "Mark";
                    Settle();
                    Assert.Equal(4, editor.Schedule.Sorting.Count);
                    Picks()[3].SelectedItem = "(none)";
                    Settle();
                    return true;
                };
                Assert.True((bool)Call(window, "EditSchedule", schedule, true, accept)!);
                Call(window, "ShowSchedule", schedule);
                Assert.Equal(new[] { ("Base Constraint", false, true, true), ("Type Name", false, true, false), ("Length", true, false, false) },
                    schedule.Sorting.Select(level => (level.Field, level.Descending, level.Header, level.Footer)));

                // The grid: grouped by floor, and within each by type, each heading what its rows add up to.
                var grid = Field<DataGrid>(window, "ScheduleGrid");
                var view = (ICollectionView)grid.ItemsSource;
                Assert.Equal(2, view.GroupDescriptions.Count);
                var floors = view.Groups!.Cast<CollectionViewGroup>().ToList();
                Assert.Equal(new[] { "First Floor", "Ground Floor" }, floors.Select(group => ((ScheduleGridHeading)group.Name).Text.Split("  —  ")[0]));
                Assert.Contains("Length:", ((ScheduleGridHeading)floors[0].Name).Text);
                var types = floors[0].Items.Cast<CollectionViewGroup>().ToList();
                Assert.Equal(new[] { "Generic - 200mm", "Interior - Partition 125mm" }, types.Select(group => ((ScheduleGridHeading)group.Name).Text.Split("  —  ")[0]));
                Assert.Equal(1, ((ScheduleGridHeading)types[0].Name).Depth);
                Assert.Equal(new[] { "W3", "W5" }, types[0].Items.Cast<ScheduleRowView>().Select(row => row["Mark"]));
            }
            catch (Exception exception) { failure = exception; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw new Exception("The window failed on the UI thread.", failure);
    }
}
