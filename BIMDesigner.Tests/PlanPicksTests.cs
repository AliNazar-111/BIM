using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BIMDesigner.Core.Annotation;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Views;
using BIMDesigner.UI;
using BIMDesigner.UI.Controls;
using static BIMDesigner.Tests.StairTests;

namespace BIMDesigner.Tests;

/// <summary>
/// Something picked or let go on a plan is drawn again alone, in its place in the drawing kept, and not the whole storey
/// with it (round 265): the plan so drawn is the plan drawn afresh, pixel for pixel, whatever is picked, panned or not.
/// </summary>
[Collection("Wpf")]
public class PlanPicksTests
{
    private static void OnUi(Action act)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null) new App().InitializeComponent();
                act();
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start(); thread.Join();
        if (failure is not null) throw failure;
    }

    private static byte[] Pixels(PlanView plan)
    {
        plan.InvalidateVisual();
        plan.UpdateLayout();
        var bitmap = new RenderTargetBitmap(500, 400, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(plan);
        var pixels = new byte[500 * 400 * 4];
        bitmap.CopyPixels(pixels, 500 * 4, 0);
        return pixels;
    }

    private static int DrawnWhole(PlanView plan) => (int)typeof(PlanView).GetField("_drawnWhole", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(plan)!;

    /// <summary>The house of the stair tests with one of most things a plan draws in it, and a skirting placed along its north wall.</summary>
    private static (BimDocument Document, List<Element> Drawn, PlacedSweep Skirting) Furnished()
    {
        var (document, _) = House();
        var ground = document.Levels[0].Id;
        var walls = document.Walls.ToList();
        var drawn = new List<Element>(walls);
        T Add<T>(T element) where T : Element
        {
            document.Add(element);
            drawn.Add(element);
            return element;
        }

        var door = Add(new Door { TypeId = document.TypesOf<DoorType>().First().Id, LevelId = ground, HostWallId = walls[0].Id, DistanceAlongWall = 2000, Mark = "D1" });
        Add(new Core.Architecture.Window { TypeId = document.TypesOf<WindowType>().First().Id, LevelId = ground, HostWallId = walls[1].Id, DistanceAlongWall = 2500, SillHeight = 900 });
        Add(new Room { LevelId = ground, Location = new Point2D(1500, 2500), Name = "Hall" });
        drawn.Add(Put(document, 4200, 600));
        Add(new Column { TypeId = document.TypesOf<ColumnType>().First(type => type.Structural).Id, LevelId = ground, TopLevelId = document.Levels[1].Id, Location = new Point2D(3000, 4000), Structural = true });
        var family = document.TypesOf<ComponentType>().First();
        Add(new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = ground, Location = new Point2D(1500, 1200), Elevation = family.DefaultElevation });
        Add(new Pipe { TypeId = document.TypesOf<PipeType>().First().Id, LevelId = ground, Start = new Point2D(500, 4500), End = new Point2D(3000, 4500), StartOffset = 2400, EndOffset = 2400, Diameter = 22 });
        Add(new Dimension { Start = DimensionReference.ToWall(walls[0], atStart: true), End = DimensionReference.ToWall(walls[0], atStart: false), LevelId = ground });
        Add(new TextNote { Text = "Hall", Position = new Point2D(1500, 3500), LevelId = ground });
        Add(new Tag { TargetId = door.Id, Field = "Mark", LevelId = ground });
        Add(new Grid { Name = "A", Start = new Point2D(-1000, -1000), End = new Point2D(-1000, 6000) });
        Add(new SectionMarker { LevelId = ground, Start = new Point2D(-500, 2500), End = new Point2D(6500, 2500) });
        Add(new DetailLine { LevelId = ground, Start = new Point2D(500, 500), End = new Point2D(2500, 500), Style = DetailLineStyle.Hidden });
        Add(new RoomSeparator { LevelId = ground, Start = new Point2D(3000, 0), End = new Point2D(3000, 2000) });

        var skirting = new PlacedSweep { TypeId = document.TypesOf<WallSweepType>().First(type => type.Name.StartsWith("Skirting")).Id, LevelId = ground, Side = WallSide.Interior };
        skirting.HostWallIds.Add(walls[2].Id);
        document.Add(skirting);
        return (document, drawn, skirting);
    }

    private static PlanView Plan(BimDocument document)
    {
        var plan = new PlanView { Document = document, ActiveLevelId = document.Levels[0].Id, History = new UndoStack(), Width = 500, Height = 400, ShowUnderlay = false };
        plan.Measure(new Size(500, 400));
        plan.Arrange(new Rect(0, 0, 500, 400));
        plan.ZoomToFit();
        return plan;
    }

    [Fact]
    public void EachThingPickedIsDrawnAgainAloneAndThePlanIsAsIfDrawnAfresh() => OnUi(() =>
    {
        var (document, drawn, _) = Furnished();
        var plan = Plan(document);
        var nothing = Pixels(plan);

        var showed = 0;
        foreach (var element in drawn)
        {
            // Picked - and the one before let go: drawn again alone, the whole not made again.
            var whole = DrawnWhole(plan);
            plan.Select(element);
            var picked = Pixels(plan);
            Assert.True(DrawnWhole(plan) == whole, $"{element.GetType().Name}: the whole plan drawn again for a pick");
            if (!picked.SequenceEqual(nothing)) showed++;

            // The same as the plan drawn afresh with it picked.
            plan.RefreshModel();
            Assert.True(picked.SequenceEqual(Pixels(plan)), $"{element.GetType().Name}: picked, not as drawn afresh");
        }

        // Each drawn in the selection's colour - all but none - and let go, the plan as it was.
        Assert.True(showed >= drawn.Count - 1, $"{showed} of {drawn.Count} showed being picked");
        var wholeBefore = DrawnWhole(plan);
        plan.Select(null);
        Assert.Equal(nothing, Pixels(plan));
        Assert.Equal(wholeBefore, DrawnWhole(plan));
    });

    [Fact]
    public void SeveralPickedAndPannedAreDrawnAgainInTheirPlaces() => OnUi(() =>
    {
        var (document, drawn, _) = Furnished();
        var plan = Plan(document);
        Pixels(plan);
        var whole = DrawnWhole(plan);

        // Panned, then two picked: each drawn again where the drawing kept has it, moved with the view.
        typeof(PlanView).GetProperty("ViewCentre")!.SetValue(plan, new Point2D(plan.ViewCentre.X + 1000, plan.ViewCentre.Y - 700));
        plan.SelectMany(new Element[] { drawn.OfType<Door>().Single(), drawn.OfType<Stair>().Single() });
        var picked = Pixels(plan);
        Assert.Equal(whole, DrawnWhole(plan));
        plan.RefreshModel();
        Assert.Equal(picked, Pixels(plan));

        // Panned back, one let go and a wall picked besides.
        typeof(PlanView).GetProperty("ViewCentre")!.SetValue(plan, new Point2D(plan.ViewCentre.X - 1000, plan.ViewCentre.Y + 700));
        Pixels(plan);
        whole = DrawnWhole(plan);
        plan.SelectMany(new Element[] { drawn.OfType<Stair>().Single(), document.Walls.First() });
        picked = Pixels(plan);
        Assert.Equal(whole, DrawnWhole(plan));
        plan.RefreshModel();
        Assert.Equal(picked, Pixels(plan));
    });

    [Fact]
    public void OneWhosePickShowsInAnothersDrawingHasTheWholeDrawnAgain() => OnUi(() =>
    {
        // A skirting placed on a wall is drawn with the wall: picked, the whole is drawn again, and shows it.
        var (document, _, skirting) = Furnished();
        var plan = Plan(document);
        var nothing = Pixels(plan);
        var whole = DrawnWhole(plan);
        plan.Select(skirting);
        var picked = Pixels(plan);
        Assert.Equal(whole + 1, DrawnWhole(plan));
        Assert.NotEqual(nothing, picked);
        plan.RefreshModel();
        Assert.Equal(picked, Pixels(plan));

        // An edit still has the whole drawn again, picked or not.
        whole = DrawnWhole(plan);
        plan.History!.Execute(new MoveElementsCommand(new[] { document.Walls.First() }, new Vector2D(300, 0)));
        Pixels(plan);
        Assert.Equal(whole + 1, DrawnWhole(plan));
    });
}
