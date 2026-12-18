using System.Windows;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.UI;
using BIMDesigner.UI.Controls;

namespace BIMDesigner.Tests;

/// <summary>Stacks and risers on the plan of every storey they stand in, and drawn upright with the Pipe and Duct tools (round 246).</summary>
[Collection("Wpf")]
public class RisersTests
{
    /// <summary>Storeys at 0, 3 and 6 m.</summary>
    private static (BimDocument Document, List<Level> Levels) Building()
    {
        var document = BimDocument.CreateDefault();
        foreach (var level in document.Levels.OrderBy(level => level.Elevation).Skip(1).ToList()) document.RemoveLevel(level);
        for (var i = 1; i < 3; i++) document.AddLevel(new Level { Name = $"Storey {i}", Elevation = i * 3000 });
        return (document, document.Levels.OrderBy(level => level.Elevation).ToList());
    }

    private static ComponentType Type(BimDocument document, string name) => document.TypesOf<ComponentType>().First(type => type.Name == name);

    private static Pipe Pipe(BimDocument document, Level level, Point3D from, Point3D to, MepSystem? system = null, double diameter = 110)
    {
        var pipe = new Pipe
        {
            TypeId = document.TypesOf<PipeType>().First(type => type.Material == PipeMaterial.PvcU).Id, LevelId = level.Id, Start = new Point2D(from.X, from.Y), End = new Point2D(to.X, to.Y),
            StartOffset = from.Z, EndOffset = to.Z, Diameter = diameter, Kind = SystemKind.Foul, SystemId = system?.Id
        };
        document.Add(pipe);
        return pipe;
    }

    [Fact]
    public void AnUprightRunIsOnThePlanOfEachStoreyItStandsIn()
    {
        var (document, levels) = Building();
        string On(Core.Elements.Element element) => string.Concat(levels.Select(level => Risers.ShownOn(document, element, level.Id) ? "x" : "-"));

        // From the ground floor's plan: up to 9.5 m, on all three; 400 to 3400, into the first floor's; 3400 to 6400, over the ground's and into the second's; to 2700, the ground's alone.
        foreach (var (foot, top, shown) in new[] { (-600.0, 9500.0, "xxx"), (400, 3400, "xx-"), (3400, 6400, "xxx"), (0, 2700, "x--"), (6400, 9500, "x-x") })
            Assert.Equal(shown, On(Pipe(document, levels[0], new Point3D(0, 0, foot), new Point3D(0, 0, top))));

        // From the first floor's, heights from it: down to the ground; 300 down into the ground floor's ceiling, not on its plan; up 400 over the second's.
        foreach (var (foot, top, shown) in new[] { (-3000.0, 300.0, "xx-"), (-300, 300, "-x-"), (0, 3400, "-xx") })
            Assert.Equal(shown, On(Pipe(document, levels[1], new Point3D(0, 0, foot), new Point3D(0, 0, top))));

        // One running along, on its own alone, however high it climbs; and a slab's structural level is no storey of its own.
        Assert.Equal("x--", On(Pipe(document, levels[0], new Point3D(0, 0, 0), new Point3D(5000, 0, 9000))));
        var structural = new Level { Name = "Structural", Elevation = 2850 };
        document.AddLevel(structural);
        var drop = Pipe(document, levels[1], new Point3D(0, 0, 100), new Point3D(0, 0, 800));
        Assert.False(Risers.ShownOn(document, drop, structural.Id));

        // Ducts and electrical runs likewise.
        var duct = new Duct { TypeId = document.TypesOf<DuctType>().First().Id, LevelId = levels[0].Id, StartOffset = 2600, EndOffset = 5600, Width = 200, Height = 200 };
        var conduit = new Conduit { TypeId = document.TypesOf<ConduitType>().First().Id, LevelId = levels[0].Id, StartOffset = 0, EndOffset = 3300, Diameter = 20 };
        document.Add(duct);
        document.Add(conduit);
        Assert.Equal(("xx-", "xx-"), (On(duct), On(conduit)));
    }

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
            catch (Exception exception) { failure = exception; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw new Exception("Failed on the UI thread.", failure);
    }

    private static PlanView View(BimDocument document, Level level, PlanTool tool)
    {
        var plan = new PlanView { Width = 1000, Height = 800, Document = document, History = new UndoStack() };
        plan.Measure(new Size(1000, 800));
        plan.Arrange(new Rect(0, 0, 1000, 800));
        plan.ActiveLevelId = level.Id;
        plan.SetTool(tool);
        return plan;
    }

    [Fact]
    public void AStackIsDrawnUpFromItsDrainAndJoinedFromTheFloorOver() => OnUi(() =>
    {
        var (document, levels) = Building();
        var outfall = new Component { TypeId = Type(document, "Outfall - Foul Sewer").Id, LevelId = levels[0].Id, Location = new Point2D(0, -8000) };
        document.Add(outfall);
        var foul = MepSystems.Make(document, SystemKind.Foul, new[] { outfall }).System!;
        document.Add(foul);
        var drain = Pipe(document, levels[0], new Point3D(0, 0, -600), new Point3D(0, -8000, -800), foul);

        // From the drain's head, the Offset set to 9500 and clicked straight over: one pipe up to there, on the drain's system and of its size.
        var plan = View(document, levels[0], PlanTool.Pipe);
        var said = string.Empty;
        plan.HintChanged += (_, hint) => said = hint;
        Assert.True(plan.ClickPipe(new Point2D(0, 0)));
        Assert.Contains("set the Offset and click straight over it: it goes up", said);
        plan.NewPipeOffset = 9500;
        Assert.True(plan.ClickPipe(new Point2D(0, 0)));
        var stack = document.All<Pipe>().Single(pipe => pipe != drain);
        Assert.Equal((true, -600.0, 9500.0, foul.Id, 110.0), (stack.Upright, stack.StartOffset, stack.EndOffset, stack.SystemId, stack.Diameter));
        Assert.Contains("Soil", document.FindType<PipeType>(stack.TypeId)!.Name);

        // Clicked over it again with nothing changed, nothing; and not down, where it drains up.
        Assert.False(plan.ClickPipe(new Point2D(0, 0)));
        plan.NewPipeOffset = 4000;
        Assert.False(plan.ClickPipe(new Point2D(0, 0)));
        Assert.Contains("5.50 m lower than the pipe is here: it would drain uphill", said);
        Assert.Equal(2, document.All<Pipe>().Count());

        // On the first floor's plan: a WC's branch into the stack, cut where it comes in.
        var wc = new Component { TypeId = Type(document, "WC - Close Coupled").Id, TypeKind = Type(document, "WC - Close Coupled").Kind, LevelId = levels[1].Id, Location = new Point2D(1500, 0), Rotation = 90 };
        document.Add(wc);
        var waste = Connectors.Placed(document, wc).First(placed => placed.Connector.Kind == SystemKind.Foul).At;
        plan = View(document, levels[1], PlanTool.Pipe);
        plan.NewPipeFall = 20;
        Assert.True(plan.ClickPipe(new Point2D(waste.X, waste.Y)));
        Assert.True(plan.ClickPipe(new Point2D(0, 0)));
        Assert.Contains(wc.Id, foul.Members);
        var branch = document.All<Pipe>().Single(pipe => !pipe.Upright && pipe != drain);
        var height = branch.Ends(document).End.Z;
        Assert.InRange(height, 3000, 3300);
        Assert.Equal(new[] { -600, height, 9500 }, document.All<Pipe>().Where(pipe => pipe.Upright && pipe.Start == new Point2D(0, 0)).SelectMany(pipe => new[] { pipe.Ends(document).Start.Z, pipe.Ends(document).End.Z }).Distinct().Order());
        var run = Assert.Single(Drainage.StacksOf(document, PipeNetworks.Trace(document, foul)));
        Assert.Equal((1, 1), (run.Load.Wcs, run.Branches.Count));

        // A drain drawn back from the sewer, below the ground, in drain pipe.
        plan = View(document, levels[0], PlanTool.Pipe);
        plan.NewPipeOffset = -900;
        Assert.True(plan.ClickPipe(new Point2D(0, -8000)));
        Assert.True(plan.ClickPipe(new Point2D(5000, -8000)));
        Assert.Contains("Drain", document.FindType<PipeType>(document.All<Pipe>().Single(pipe => pipe.End == new Point2D(5000, -8000)).TypeId)!.Name);
        plan = View(document, levels[1], PlanTool.Pipe);
        plan.NewPipeFall = 20;

        // Started from the stack, at the Offset, and drawn out: a tee there, rising away from it.
        plan.NewPipeOffset = 1500;
        Assert.True(plan.ClickPipe(new Point2D(0, 0)));
        Assert.True(plan.ClickPipe(new Point2D(0, 2000)));
        var away = document.All<Pipe>().Single(pipe => !pipe.Upright && pipe.Start.DistanceTo(new Point2D(0, 0)) < 1 && pipe.End == new Point2D(0, 2000));
        Assert.Equal((1500.0, 1540.0), (Math.Round(away.StartOffset), Math.Round(away.EndOffset)));
    });

    [Fact]
    public void AWaterPipeOrADuctGoesUpWhereTheOffsetSays() => OnUi(() =>
    {
        var (document, levels) = Building();
        var plan = View(document, levels[0], PlanTool.Pipe);
        plan.NewPipeKind = SystemKind.ColdWater;
        plan.NewPipeOffset = 250;
        Assert.True(plan.ClickPipe(new Point2D(0, 0)));
        Assert.True(plan.ClickPipe(new Point2D(4000, 0)));
        Assert.False(plan.ClickPipe(new Point2D(4000, 0)));
        plan.NewPipeOffset = 3250;
        Assert.True(plan.ClickPipe(new Point2D(4000, 0)));
        Assert.True(plan.ClickPipe(new Point2D(4000, 3000)));
        Assert.Equal(new[] { (250.0, 250.0), (250, 3250), (3250, 3250) }, document.All<Pipe>().Select(pipe => (pipe.StartOffset, pipe.EndOffset)));

        // A soil pipe begun in the open goes up or down, as it is asked to.
        var foul = View(document, levels[0], PlanTool.Pipe);
        foul.NewPipeKind = SystemKind.Foul;
        foul.NewPipeOffset = 6000;
        Assert.True(foul.ClickPipe(new Point2D(8000, 0)));
        foul.NewPipeOffset = -500;
        Assert.True(foul.ClickPipe(new Point2D(8000, 0)));
        Assert.Equal((6000.0, -500.0), document.All<Pipe>().Where(pipe => pipe.Kind == SystemKind.Foul).Select(pipe => (pipe.StartOffset, pipe.EndOffset)).Single());

        plan = View(document, levels[0], PlanTool.Duct);
        plan.NewDuctOffset = 2600;
        Assert.True(plan.ClickDuct(new Point2D(0, 5000)));
        Assert.True(plan.ClickDuct(new Point2D(3000, 5000)));
        Assert.False(plan.ClickDuct(new Point2D(3000, 5000)));
        plan.NewDuctOffset = 5600;
        Assert.True(plan.ClickDuct(new Point2D(3000, 5000)));
        Assert.Equal(new[] { (2600.0, 2600.0), (2600, 5600) }, document.All<Duct>().Select(duct => (duct.StartOffset, duct.EndOffset)));

        // On the first floor's plan the duct goes on from its top, 2600 over that floor.
        plan = View(document, levels[1], PlanTool.Duct);
        plan.NewDuctOffset = 2600;
        Assert.True(plan.ClickDuct(new Point2D(3000, 5000)));
        Assert.True(plan.ClickDuct(new Point2D(6000, 5000)));
        Assert.Equal((levels[1].Id, 2600.0), document.All<Duct>().Where(duct => duct.End == new Point2D(6000, 5000)).Select(duct => (duct.LevelId, duct.StartOffset)).Single());
    });
}
