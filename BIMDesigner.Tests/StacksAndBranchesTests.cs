using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>
/// Discharge stacks and the branches into them (round 246): what a stack carries by Approved Document H Table 3 in a home and BS EN 12056-2 Tables 11 and 12 in any other
/// building, the branches several appliances share by Table 2, the clearances at a stack's foot and its offsets, branches facing each other, stub stacks, ventilating
/// stacks and air admittance valves.
/// </summary>
[Collection("Wpf")]
public class StacksAndBranchesTests
{
    private const double Storey = 3000;

    private const string Wc = "WC - Close Coupled", Basin = "Basin - Pedestal", Bath = "Bath - 1700 x 700";

    private static ComponentType Type(BimDocument document, string name) => document.TypesOf<ComponentType>().First(type => type.Name == name);

    private static void Slab(BimDocument document, Level level, double half)
    {
        var floor = new Floor { LevelId = level.Id, TypeId = document.TypesOf<FloorType>().First().Id };
        floor.SetBoundary(new[] { new Point2D(-half, -half), new Point2D(half, -half), new Point2D(half, half), new Point2D(-half, half) });
        document.Add(floor);
    }

    private static Level StoreyOf(BimDocument document, int storey) => document.Levels.OrderBy(level => level.Elevation).ElementAt(storey);

    /// <summary>A building of a use with so many storeys 3 m apart, each with a floor 40 m square about the origin, and a foul system draining to a sewer 20 m away.</summary>
    private static (BimDocument Document, MepSystem Foul) Building(string use, int storeys = 1)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = use;
        foreach (var level in document.Levels.OrderBy(level => level.Elevation).Skip(1).ToList()) document.RemoveLevel(level);
        for (var i = 1; i < storeys; i++) document.AddLevel(new Level { Name = $"Storey {i}", Elevation = i * Storey });
        foreach (var level in document.Levels.ToList()) Slab(document, level, 20000);

        var outfall = new Component { TypeId = Type(document, "Outfall - Foul Sewer").Id, LevelId = StoreyOf(document, 0).Id, Location = new Point2D(0, -20000) };
        document.Add(outfall);
        var (foul, refusal) = MepSystems.Make(document, SystemKind.Foul, new[] { outfall });
        Assert.True(foul is not null, refusal);
        document.Add(foul!);
        return (document, foul!);
    }

    private static double Outside(double bore) => PipeSizes.Of(PipeMaterial.PvcU).First(size => size.Inside == bore).Outside;

    /// <summary>A PVC-U pipe from one place to another, heights from the ground floor.</summary>
    private static Pipe Run(BimDocument document, Point3D from, Point3D to, MepSystem system, double bore = 100, bool vent = false)
    {
        var type = document.TypesOf<PipeType>().First(each => each.Material == PipeMaterial.PvcU);
        var pipe = new Pipe
        {
            TypeId = type.Id, LevelId = StoreyOf(document, 0).Id, Start = new Point2D(from.X, from.Y), End = new Point2D(to.X, to.Y), StartOffset = from.Z, EndOffset = to.Z,
            Diameter = Outside(bore), Kind = system.Kind, SystemId = system.Id, Vent = vent
        };
        document.Add(pipe);
        return pipe;
    }

    /// <summary>A stack at the origin from 600 under the ground floor up to a height, and the drain from its foot 20 m to the sewer at 1:40.</summary>
    private static void Stack(BimDocument document, MepSystem foul, double top, double bore = 100)
    {
        var foot = new Point3D(0, 0, -600);
        Run(document, foot, new Point3D(0, -20000, -1100), foul);
        Run(document, foot, new Point3D(0, 0, top), foul, bore);
    }

    /// <summary>A stack cut at a height, so what joins it there meets an end of it.</summary>
    private static Point3D Tee(BimDocument document, double z, double x = 0)
    {
        var piece = document.All<Pipe>().First(pipe => pipe.Upright && !pipe.Vent && pipe.Start.DistanceTo(new Point2D(x, 0)) < 1
                                                       && Math.Min(pipe.StartOffset, pipe.EndOffset) < z - 1 && z + 1 < Math.Max(pipe.StartOffset, pipe.EndOffset));
        new SplitPipeCommand(document, piece, piece.Start, z).Redo();
        return new Point3D(x, 0, z);
    }

    /// <summary>
    /// Appliances on a branch into a stack at a height: the branch running out from it along the X axis at a fall, each appliance's waste dropping 60 on to it so far from the
    /// stack. The branch's pipes, the one into the stack first, and the appliances.
    /// </summary>
    private static (List<Pipe> Pipes, List<Component> Fittings) Branch(BimDocument document, MepSystem foul, double z, double fall, double bore, (string Type, double At)[] fittings, double x = 0, int storey = 0)
    {
        var at = Tee(document, z, x);
        var pipes = new List<Pipe>();
        var placed = new List<Component>();
        foreach (var (name, away) in fittings.OrderBy(entry => entry.At))
        {
            var type = Type(document, name);
            var fitting = new Component { TypeId = type.Id, TypeKind = type.Kind, LevelId = StoreyOf(document, storey).Id, Location = new Point2D(0, 0), Elevation = type.DefaultElevation };
            document.Add(fitting);
            new EditSystemCommand(foul, "Add", system => system.Members.Add(fitting.Id)).Redo();
            Point3D Waste() => Connectors.Placed(document, fitting).First(connector => connector.Connector.Kind == SystemKind.Foul).At;
            var next = new Point3D(x + away, 0, z + away * fall / 1000);
            var first = Waste();
            fitting.Location = new Point2D(next.X - first.X, next.Y - first.Y);
            fitting.Elevation += Math.Max(0, next.Z + 60 - first.Z);
            pipes.Add(Run(document, next, at, foul, bore));
            Run(document, Waste(), next, foul, Drainage.TrapSize(type.Form));
            placed.Add(fitting);
            at = next;
        }

        return (pipes, placed);
    }

    private static (string Type, double At)[] Row(string type, int count, double from = 1000, double apart = 900) => Enumerable.Range(0, count).Select(i => (type, from + i * apart)).ToArray();

    private static List<string> Texts(BimDocument document, Core.Elements.Element? on = null) =>
        MepSystems.Problems(document).Where(problem => on is null || problem.Element == on).Select(problem => problem.Text).ToList();

    /// <summary>A gym of three storeys, six WCs on a branch of each into one 100 stack: 18 × 1.7 = 30.6 discharge units, used by the public at K 1.0 - √30.6 = 5.53 l/s.</summary>
    private static (BimDocument Document, MepSystem Foul) Gym(double top = 9500)
    {
        var (document, foul) = Building("Gym", 3);
        Stack(document, foul, top);
        for (var storey = 0; storey < 3; storey++) Branch(document, foul, storey * Storey + 400, 20, 100, Row(Wc, 6), storey: storey);
        return (document, foul);
    }

    private static Roof FlatRoof(BimDocument document, Level level, double height, double half)
    {
        var roof = new Roof { LevelId = level.Id, TypeId = document.TypesOf<RoofType>().First(type => type.Name.Contains("Flat")).Id, HeightOffset = height };
        roof.SetBoundary(new[] { new Point2D(-half, -half), new Point2D(half, -half), new Point2D(half, half), new Point2D(-half, half) });
        document.Add(roof);
        return roof;
    }

    private static Component Valve(BimDocument document, double height)
    {
        var valve = new Component { TypeId = Type(document, "Air Admittance Valve - 110").Id, LevelId = StoreyOf(document, 0).Id, Location = new Point2D(0, 0), Elevation = height };
        document.Add(valve);
        return valve;
    }

    [Fact]
    public void AStackTakesWhatTheTablesSay()
    {
        // Approved Document H Table 3, in a home; BS EN 12056-2 Table 11 in any other building, swept and square; Table 12 with a ventilating stack as big as it asks.
        Assert.Equal(new[] { 1.2, 3.4, 5.3, 7.2 }, new[] { 50.0, 75, 90, 100 }.Select(bore => Drainage.StackCapacity(bore, true, true).Takes));
        Assert.Equal(new[] { 2.6, 3.5, 5.2, 7.6, 12.4, 21.0 }, new[] { 75.0, 90, 100, 125, 150, 200 }.Select(bore => Drainage.StackCapacity(bore, false, true).Takes));
        Assert.Equal(new[] { 2.0, 2.7, 4.0, 5.8, 9.5, 16.0 }, new[] { 75.0, 90, 100, 125, 150, 200 }.Select(bore => Drainage.StackCapacity(bore, false, false).Takes));
        Assert.Equal((7.3, "BS EN 12056-2 Table 12"), Drainage.StackCapacity(100, false, true, 50));
        Assert.Equal((5.6, "BS EN 12056-2 Table 12"), Drainage.StackCapacity(100, false, false, 50));

        // A 150's is 80 (75 bore): with a 50 it is ventilated by its stack vent alone.
        Assert.Equal((12.4, "BS EN 12056-2 Table 11"), Drainage.StackCapacity(150, false, true, 50));
        Assert.Equal((18.3, "BS EN 12056-2 Table 12"), Drainage.StackCapacity(150, false, true, 75));

        // Under the table's DN 60, Table 3's; a home's over 100, the greater - a 125 with square entries 5.8, less than a 100's 7.2.
        Assert.Equal((1.2, "Approved Document H Table 3"), Drainage.StackCapacity(50, false, true));
        Assert.Equal((7.2, "Approved Document H Table 3"), Drainage.StackCapacity(125, true, false));
        Assert.Equal((12.4, "BS EN 12056-2 Table 11"), Drainage.StackCapacity(150, true, true));

        // Geberit's worked example: a stadium's 50 six litre WCs and 100 washbasins, 50 × 1.7 + 100 × 0.3 = 115, K 1.0: √115 = 10.7 l/s - a 150 stack, with swept entries.
        var stadium = new PipeLoad(0, 0, 0, 0) { Wcs = 50, Fittings = 150, DischargeUnits = 50 * 1.7 + 100 * 0.3, LargestUnit = 1.7, Frequency = 1 };
        var flow = Drainage.Flow(SystemKind.Foul, stadium)!.Value;
        Assert.Equal(10.724, flow, 3);
        Assert.Equal(150, new[] { 75.0, 100, 125, 150, 200 }.First(bore => Drainage.StackCapacity(bore, false, true).Takes >= flow));
        Assert.Equal(200, new[] { 75.0, 100, 125, 150, 200 }.First(bore => Drainage.StackCapacity(bore, false, false).Takes >= flow));
    }

    [Fact]
    public void AGymsStackCarriesNoMoreThanTable11Lets()
    {
        // 5.53 l/s: a 100 stack takes 5.2 with swept entries. Only under the ground floor's branch - over it 12 WCs, √20.4 = 4.52.
        var (document, foul) = Gym();
        var lowest = document.All<Pipe>().Single(pipe => pipe.Upright && Math.Min(pipe.StartOffset, pipe.EndOffset) == -600);
        var said = Assert.Single(Texts(document), text => text.Contains("the stack carries"));
        Assert.Equal("the stack carries 5.5 l/s - 1.0 √30.6 discharge units by BS EN 12056-2 - and a 100 with swept entries takes 5.2 (BS EN 12056-2 Table 11): 150 carries it, or a 50 ventilating stack beside it lets it take 7.3 (Table 12)", said);
        Assert.Contains(said, Texts(document, lowest));
        Assert.StartsWith("18 appliances, all WCs: 5.5 l/s - 1.0 √30.6 discharge units by BS EN 12056-2 - a 100 stack with swept entries takes 5.2 (BS EN 12056-2 Table 11); ", PipeNetworks.Describe(document, lowest));
        Assert.Equal("100 with 18 appliances, 5.5 l/s - more than the 5.2 it takes (BS EN 12056-2 Table 11)", Drainage.Summary(document, foul));

        // Three WCs fewer: 15 × 1.7 = 25.5, 5.05 - carried.
        var taken = foul.Members.Take(3).ToList();
        new EditSystemCommand(foul, "Take off", system => system.Members.RemoveAll(taken.Contains)).Redo();
        Assert.DoesNotContain(Texts(document), text => text.Contains("the stack carries"));

        // With square entries, 4.0: too much again - and Approved Document H 1.17 sweeps a 100 into a 100.
        Assert.Contains(ServiceFittings.Of(document), fitting => fitting.Sweep == ServiceFittings.StackSweep);
        foul.Entries = StackEntries.Square;
        Assert.Contains(Texts(document), text => text.Contains("the stack carries 5.0 l/s") && text.Contains("a 100 with square entries takes 4.0") && text.Contains("lets it take 5.6 (Table 12)"));
        Assert.Contains(Texts(document), text => text.Contains("its entry into the 100 stack is square - Approved Document H (1.17)"));
        Assert.DoesNotContain(ServiceFittings.Of(document), fitting => fitting.Sweep == ServiceFittings.StackSweep);
        Assert.Contains(ServiceFittings.Of(document), fitting => fitting.Name == "Branch" && fitting.Legs.Count == 3);
    }

    [Fact]
    public void AHomesStackIsHeldToTable3()
    {
        // A house's WC, basin and bath: one dwelling's 2.5 l/s (Table 5), and a 100 stack takes 7.2 (Table 3). On 75, a WC wants 100 (1.28); 2.5 is under its 3.4.
        var (document, foul) = Building("House", 2);
        Stack(document, foul, 6500);
        Branch(document, foul, 3400, 20, 100, new[] { (Wc, 900.0), (Basin, 1800.0) }, storey: 1);
        Assert.Equal("100 with 2 appliances, 2.5 l/s of the 7.2 it takes (Approved Document H Table 3)", Drainage.Summary(document, foul));
        var lowest = document.All<Pipe>().Single(pipe => pipe.Upright && Math.Min(pipe.StartOffset, pipe.EndOffset) == -600);
        Assert.StartsWith("2 appliances, 1 of them a WC: 2.5 l/s - a dwelling's by Approved Document H Table 5 - a 100 stack takes 7.2 (Approved Document H Table 3); ", PipeNetworks.Describe(document, lowest));
        Assert.DoesNotContain(Texts(document), text => text.Contains("the stack carries"));
    }

    [Fact]
    public void SizePipesMakesAStackAndItsDrainLargeEnoughAndNothingSmaller()
    {
        var (document, foul) = Gym();
        double BoreAt(double z) => Drainage.Bore(document, document.All<Pipe>().Single(pipe =>
            pipe.Upright && pipe.Start == new Point2D(0, 0) && Math.Min(pipe.StartOffset, pipe.EndOffset) < z && z < Math.Max(pipe.StartOffset, pipe.EndOffset)));

        // Under the ground floor's branch 5.53 l/s wants 150, and the drain is no smaller than the stack into it; over it 12 WCs, 4.52, stay on 100, as does the dry part.
        var sizing = new SetPipeSizesCommand(PipeNetworks.Sized(document, new[] { foul }));
        sizing.Redo();
        Assert.Equal((150.0, 100.0, 100.0, 100.0), (BoreAt(0), BoreAt(2000), BoreAt(5000), BoreAt(8000)));
        Assert.Equal(150, Drainage.Bore(document, document.All<Pipe>().Single(pipe => pipe.End == new Point2D(0, -20000))));
        Assert.Equal(2, sizing.Count);
        Assert.DoesNotContain(Texts(document), text => text.Contains("the stack carries") || text.Contains("(1.28)"));
        Assert.Empty(PipeNetworks.Sized(document, new[] { foul }));
        sizing.Undo();
        Assert.Contains(Texts(document), text => text.Contains("the stack carries"));
    }

    [Fact]
    public void AVentilatingStackBesideItLetsAStackTakeTable12s()
    {
        // A 50 from the stack 200 under its lowest branch, across and up beside it, and back into it at 8.5 m, over the top floor's WCs; joined across at 5 m too.
        var (document, foul) = Gym();
        var foot = Tee(document, 200);
        var back = Tee(document, 8500);
        var cross = Tee(document, 5000);
        var vent = new[]
        {
            Run(document, foot, new Point3D(-300, 0, 220), foul, 50, true), Run(document, new Point3D(-300, 0, 220), new Point3D(-300, 0, 5020), foul, 50, true),
            Run(document, cross, new Point3D(-300, 0, 5020), foul, 50, true), Run(document, new Point3D(-300, 0, 5020), new Point3D(-300, 0, 8480), foul, 50, true),
            Run(document, new Point3D(-300, 0, 8480), back, foul, 50, true)
        };
        var problems = MepSystems.Problems(document).ToList();
        Assert.DoesNotContain(problems, problem => problem.Text.Contains("the stack carries"));
        Assert.DoesNotContain(problems, problem => problem.Element is Pipe pipe && vent.Contains(pipe) && !problem.Text.Contains("no opening cut for it"));
        Assert.Equal("100 with 18 appliances, 5.5 l/s of the 7.3 it takes (BS EN 12056-2 Table 12)", Drainage.Summary(document, foul));

        // In 40 it is neither Table 12's 50 nor 1.29's.
        foreach (var pipe in vent) pipe.Diameter = Outside(40);
        Assert.Contains("a ventilating stack of 40 - Approved Document H (1.29) asks 50 at least", Texts(document));
        Assert.Contains(Texts(document), text => text.Contains("and its 40 ventilating stack takes 5.2"));

        // In a block of flats 32 does (A8).
        document.ProjectInformation.BuildingType = "Flats";
        Assert.DoesNotContain(Texts(document), text => text.Contains("a ventilating stack of 40"));
    }

    [Fact]
    public void AVentilatingStacksFootIsUnderTheLowestBranch()
    {
        var (document, foul) = Building("Flats", 2);
        Stack(document, foul, 6500);
        for (var storey = 0; storey < 2; storey++) Branch(document, foul, storey * Storey + 400, 20, 100, Row(Wc, 1), storey: storey);
        var high = Tee(document, 1400);
        var top = Tee(document, 5500);
        var first = Run(document, high, new Point3D(-300, 0, 1420), foul, 50, true);
        Run(document, new Point3D(-300, 0, 1420), new Point3D(-300, 0, 5480), foul, 50, true);
        Run(document, new Point3D(-300, 0, 5480), top, foul, 50, true);
        Assert.Contains(Texts(document, first), text => text.StartsWith("it joins the stack 1.00 m over its lowest branch - Approved Document H (A9)"));
        Assert.DoesNotContain(Texts(document), text => text.Contains("from the trap of"));
    }

    [Fact]
    public void ADryStackVentilatesTheBranchesJoinedToIt()
    {
        // Two storeys' basins 2.4 m from the stack on 32 - past Table 2's 1.7 - each ventilated at its trap's foot into one dry stack of 32, out into the main stack at 7 m.
        var (document, foul) = Building("Flats", 2);
        Stack(document, foul, 7500);
        var basins = new List<Component>();
        for (var storey = 0; storey < 2; storey++) basins.AddRange(Branch(document, foul, storey * Storey + 400, 20, 32, new[] { (Basin, 2400.0) }, storey: storey).Fittings);
        Assert.Equal(2, basins.Count(basin => Texts(document, basin).Any(text => text.Contains("unventilated, Approved Document H (Diagram 3, Table 2)"))));

        var top = Tee(document, 7000);
        Run(document, new Point3D(2400, 0, 448), new Point3D(2400, -300, 460), foul, 32, true);
        Run(document, new Point3D(2400, -300, 460), new Point3D(2400, -300, 3460), foul, 32, true);
        Run(document, new Point3D(2400, 0, 3448), new Point3D(2400, -300, 3460), foul, 32, true);
        Run(document, new Point3D(2400, -300, 3460), new Point3D(2400, -300, 6900), foul, 32, true);
        Run(document, new Point3D(2400, -300, 6900), top, foul, 32, true);
        Assert.DoesNotContain(basins, basin => Texts(document, basin).Any(text => text.Contains("unventilated")));
        Assert.DoesNotContain(MepSystems.Problems(document), problem => problem.Element is Pipe { Vent: true } && !problem.Text.Contains("no opening cut for it"));
    }

    [Fact]
    public void TheLowestBranchIsKeptOverTheBendAtAStacksFoot()
    {
        // The stack's foot is 600 down, its invert half the 100 pipe under that. A branch at -100 is 550 over it: enough in a house (1.11), short of a block's 750 (A5).
        foreach (var (use, storeys, asked) in new[] { ("House", 2, 450), ("Flats", 2, 750), ("Office", 1, 450), ("Office", 3, 750) })
        {
            var (document, foul) = Building(use, storeys);
            Stack(document, foul, storeys * Storey + 500);
            var branch = Run(document, new Point3D(800, 0, -80), Tee(document, -100), foul, 50);
            Assert.Equal(asked > 550, Texts(document, branch).Any(text => text.Contains("it joins the stack 550 mm above its foot - Approved Document H (A5) keeps branches 750 mm")));

            // At -300, 350: short of either.
            var low = Run(document, new Point3D(800, 0, -280), Tee(document, -300), foul, 50);
            Assert.Contains(Texts(document, low), text => text.Contains("it joins the stack 350 mm above its foot") && text.Contains($"keeps branches {asked} mm"));
        }
    }

    [Fact]
    public void OverFiveStoreysTheGroundFloorHasAStackOfItsOwn()
    {
        foreach (var (storeys, said) in new[] { (5, false), (6, true) })
        {
            var (document, foul) = Building("Flats", storeys);
            Stack(document, foul, storeys * Storey + 500);
            var branches = Enumerable.Range(0, storeys).Select(storey => Branch(document, foul, storey * Storey + 400, 20, 100, Row(Wc, 1), storey: storey).Pipes[0]).ToList();
            Assert.Equal(said, Texts(document, branches[0]).Any(text => text.StartsWith("a ground floor appliance discharges into a stack serving the storeys over it - in a building of 6 storeys Approved Document H (A6)")));
            Assert.DoesNotContain(branches.Skip(1), branch => Texts(document, branch).Any(text => text.Contains("(A6)")));
        }
    }

    [Fact]
    public void BranchesFacingEachOtherAreOffset()
    {
        // A WC's 100 on one side at 600; a basin's 32 facing it 150 under: inside 1.10's 200 mm. At 200 under it, or level with it, or on its side, or square to it: not.
        foreach (var (z, from, said) in new[]
                 {
                     (450.0, new Point2D(-800, 0), true), (400.0, new Point2D(-800, 0), false), (600.0, new Point2D(-800, 0), false), (450.0, new Point2D(800, 0), false), (450.0, new Point2D(0, -800), false)
                 })
        {
            var (document, foul) = Building("House", 2);
            Stack(document, foul, 6500);
            Branch(document, foul, 600, 20, 100, Row(Wc, 1));
            var waste = Run(document, new Point3D(from.X, from.Y, z + 16), z == 600 ? new Point3D(0, 0, 600) : Tee(document, z), foul, 32);
            Assert.Equal(said, Texts(document, waste).Any(text => text.StartsWith("it comes into the stack facing the 100 branch 150 mm over it") && text.Contains("offsets a branch 200 mm under one over 65 mm")));
            Assert.Equal(said, Texts(document).Any(text => text.Contains("(1.10, Diagram 2)")));
        }

        // Two wastes of 40 facing each other on a 100 stack: 110 mm apart at the least. 100 is short, 110 does, and level is not offset at all.
        foreach (var (apart, said) in new[] { (100.0, true), (110.0, false), (0.0, true) })
        {
            var (document, foul) = Building("House", 2);
            Stack(document, foul, 6500);
            Run(document, new Point3D(800, 0, 616), Tee(document, 600), foul, 40);
            Run(document, new Point3D(-800, 0, 616 - apart), apart == 0 ? new Point3D(0, 0, 600) : Tee(document, 600 - apart), foul, 40);
            Assert.Equal(said, Texts(document).Any(text => text.Contains("offsets facing branches 110 mm on a 100 stack")));
        }
    }

    [Fact]
    public void WcsShareABranchAsTable2Has()
    {
        // Eight on 100 at 20 mm a metre, 1 m from the stack and 900 apart, 7.3 m: as Table 2 has it. Nine are one too many.
        foreach (var (count, said) in new[] { (8, false), (9, true) })
        {
            var (document, foul) = Building("Office");
            Stack(document, foul, 4000);
            var (branch, _) = Branch(document, foul, 400, 20, 100, Row(Wc, count));
            Assert.Equal(said, Texts(document, branch[0]).Any(text => text.StartsWith("it carries 9 WCs, unventilated - Approved Document H (Table 2) puts 8 at most on one branch")));
        }

        // Two, the further 15.5 m off: past 15. Falling 12 a metre, 14 m off: allowed, with more than one on it; 8 is not, nor 95.
        foreach (var (fall, at, expected) in new[]
                 {
                     (12.0, 15500.0, "it runs 15.5 m from its furthest WC, unventilated - Approved Document H (Table 2) keeps a branch of WCs to 15 m"), (12.0, 14000.0, ""),
                     (8.0, 6000.0, "it falls 8 mm a metre"), (95.0, 6000.0, "it falls 95 mm a metre")
                 })
        {
            var (document, foul) = Building("Office");
            Stack(document, foul, 4000);
            var (_, wcs) = Branch(document, foul, 400, fall, 100, new[] { (Wc, 1000.0), (Wc, at) });
            var texts = Texts(document).Where(text => text.Contains("Table 2)")).ToList();
            if (expected.Length == 0) Assert.Empty(texts);
            else Assert.Contains(texts, text => text.StartsWith(expected));
            Assert.DoesNotContain(wcs, wc => Texts(document, wc).Any(text => text.Contains("Diagram 3")));
        }
    }

    [Fact]
    public void ABranchAWcSharesIs100AndSizePipesMakesItSo()
    {
        // A basin on a WC's branch, the branch in 75.
        var (document, foul) = Building("House");
        Stack(document, foul, 4000);
        var (shared, _) = Branch(document, foul, 400, 20, 75, new[] { (Basin, 800.0), (Wc, 1800.0) });
        Assert.Contains("a branch of 75 carrying a WC and shared - Approved Document H (Table 2) asks 100 at least", Texts(document, shared[0]));
        foreach (var (pipe, diameter) in PipeNetworks.Sized(document, new[] { foul })) pipe.Diameter = diameter;
        Assert.DoesNotContain(Texts(document), text => text.Contains("asks 100 at least"));
        Assert.Equal((100.0, 100.0), (Drainage.Bore(document, shared[0]), Drainage.Bore(document, shared[1])));
    }

    [Fact]
    public void WashbasinsShareABranchAsTable2Has()
    {
        // Three on 40 within 3 m, four on 50 within 4; a fourth on 40 is one too many, and 3.4 m too far; at 60 a metre, over 44.
        foreach (var (count, apart, bore, fall, starts, ends) in new[]
                 {
                     (3, 900.0, 40.0, 20.0, "", ""), (4, 900.0, 50.0, 20.0, "", ""),
                     (4, 600.0, 40.0, 20.0, "it carries 4 washbasins, unventilated - Approved Document H (Table 2) puts 3 at most on 40, 4 on 50", ""),
                     (5, 600.0, 50.0, 20.0, "it carries 5 washbasins, unventilated - Approved Document H (Table 2) puts 4 at most on 50:", ""),
                     (3, 1200.0, 40.0, 20.0, "it runs 3.40 m from its furthest washbasin, unventilated - Approved Document H (Table 2) keeps 40 to 3.0 m", ""),
                     (3, 900.0, 40.0, 60.0, "it falls 60 mm a metre, shared by", "lays it no steeper than 44"), (3, 900.0, 40.0, 15.0, "it falls 15 mm a metre, shared by", "lays it at 18 at the least")
                 })
        {
            var (document, foul) = Building("Office");
            Stack(document, foul, 4000);
            var (pipes, _) = Branch(document, foul, 300, fall, bore, Row(Basin, count, 1000, apart));
            var texts = pipes.SelectMany(pipe => Texts(document, pipe)).ToList();
            if (starts.Length == 0) Assert.Empty(texts);
            else Assert.Contains(texts, text => text.StartsWith(starts) && text.EndsWith(ends));
        }
    }

    [Fact]
    public void AnApplianceSharingABranchIsNoFurtherFromTheStackThanItMayBeAlone()
    {
        // A bath 3.5 m off sharing a 40 with a basin near the stack: 2.7 m to the basin's, but 3.5 to the stack, over Diagram 3's 3 m. On 50, within 4.
        foreach (var (bore, said) in new[] { (40.0, true), (50.0, false) })
        {
            var (document, foul) = Building("House");
            Stack(document, foul, 4000);
            var (branch, _) = Branch(document, foul, 150, 20, bore, new[] { (Basin, 800.0), (Bath, 3500.0) });
            Assert.Equal(said, Texts(document, branch[0]).Any(text => text.StartsWith("Bath - 1700 x 700 drains 3.50 m to the stack along a branch 2 appliances share") && text.Contains("keeps it to 3.0 m at 40")));
        }
    }

    [Fact]
    public void AStackIsNoSmallerThanWhatRunsIntoItNorItsVentButInASmallHouse()
    {
        // A 75 with a basin's 100 branch into it.
        var (document, foul) = Building("House", 2);
        Stack(document, foul, 6500, 75);
        Branch(document, foul, 400, 20, 100, Row(Basin, 1));
        Assert.Contains(Texts(document), text => text.StartsWith("it is 75, smaller than the 100 coming into it - Approved Document H (1.28)"));

        // A WC's 100 stack, its vent over the highest branch 75: allowed in a house of two storeys (1.32), not in one of three nor an office; nor 50 anywhere.
        foreach (var (use, storeys, bore, expected) in new[]
                 {
                     ("House", 2, 75.0, ""), ("House", 3, 75.0, "its vent part over the highest branch is 75, smaller than the 100 stack"), ("Office", 2, 75.0, "its vent part over the highest branch is 75, smaller than the 100 stack"),
                     ("House", 2, 50.0, "its vent part over the highest branch is 50 - Approved Document H (1.32) lets a house's be reduced to 75 at the least")
                 })
        {
            (document, foul) = Building(use, storeys);
            Stack(document, foul, storeys * Storey + 500);
            Branch(document, foul, 400, 20, 100, Row(Wc, 1));
            document.All<Pipe>().Single(pipe => pipe.Upright && Math.Max(pipe.StartOffset, pipe.EndOffset) == storeys * Storey + 500).Diameter = Outside(bore);
            var texts = Texts(document).Where(text => text.Contains("(1.32)") || text.Contains("(1.28)")).ToList();
            if (expected.Length == 0) Assert.Empty(texts);
            else Assert.StartsWith(expected, Assert.Single(texts));
        }
    }

    [Fact]
    public void AnOffsetStackIsOneStackWithNoBranchNearItsOffset()
    {
        // Down from the roof at x = 2 m to 2.8 m, across falling 40 to x = 0, and on down. The lower length stops under the roof, ventilated through the upper.
        var (document, foul) = Building("House", 2);
        var foot = new Point3D(0, 0, -600);
        Run(document, foot, new Point3D(0, -20000, -1100), foul);
        Run(document, new Point3D(0, 0, 2760), foot, foul);
        var across = Run(document, new Point3D(2000, 0, 2800), new Point3D(0, 0, 2760), foul);
        Run(document, new Point3D(2000, 0, 7000), new Point3D(2000, 0, 2800), foul);
        Branch(document, foul, 3600, 20, 100, Row(Wc, 1), x: 2000, storey: 1);
        FlatRoof(document, StoreyOf(document, 1), 3000, 5000);

        var stacks = Drainage.StacksOf(document, PipeNetworks.Trace(document, foul));
        Assert.Equal(2, stacks.Count);
        var upper = stacks.Single(run => run.At.X > 1000);
        Assert.Equal(stacks.Single(run => run != upper), upper.Below);
        Assert.Equal(new[] { across }, upper.Offset);
        Assert.DoesNotContain(Texts(document), text => text.Contains("not ventilated") || text.Contains("(1.27)"));

        // A basin's waste 500 over the offset: 1.27 keeps it 750 off.
        var near = Run(document, new Point3D(2800, 0, 3316), Tee(document, 3300, 2000), foul, 32);
        Assert.Contains("it joins the stack 500 mm from its offset - Approved Document H (1.27) keeps branches 750 mm from an offset in the wet part of a stack", Texts(document, near));

        // Over three storeys it wants a ventilating stack joined either side of it instead.
        for (var i = 2; i < 5; i++)
        {
            var level = new Level { Name = $"Storey {i}", Elevation = i * Storey };
            document.AddLevel(level);
            Slab(document, level, 5000);
        }

        Assert.Contains(Texts(document, across), text => text.Contains("in a building of 5 storeys Approved Document H (1.27) may want a ventilating stack joined to it above and below the offset"));
        Assert.DoesNotContain(Texts(document, near), text => text.Contains("from its offset"));
    }

    [Fact]
    public void AStubStackNeedsNoVentOfItsOwnOnAVentilatedDrain()
    {
        // A stack open over the roof at x = 0; a stub at x = -4 m, up to 1.2 m under the roof, its foot 500 down on a drain to the main stack's: a WC on it, its floor 550 over the invert.
        var (document, foul) = Building("House");
        Stack(document, foul, 5000);
        Branch(document, foul, 400, 20, 100, Row(Wc, 1));
        FlatRoof(document, StoreyOf(document, 0), 3000, 8000);
        Run(document, new Point3D(-4000, 0, -500), new Point3D(0, 0, -600), foul);
        Run(document, new Point3D(-4000, 0, 1200), new Point3D(-4000, 0, -500), foul);
        Branch(document, foul, 400, 20, 100, Row(Wc, 1), x: -4000);
        Assert.DoesNotContain(Texts(document), text => text.Contains("not ventilated"));

        // Carried up to 2.1 m, and a sink's waste into it at 1.65, 2.2 over the invert: past 2 m (1.30).
        var stub = document.All<Pipe>().Single(pipe => pipe.Upright && Math.Max(pipe.StartOffset, pipe.EndOffset) == 1200);
        if (stub.StartOffset == 1200) stub.StartOffset = 2100;
        else stub.EndOffset = 2100;
        Run(document, new Point3D(-4800, 0, 1666), Tee(document, 1650, -4000), foul, 40);
        Assert.Contains(Texts(document), text => text.Contains("it is not ventilated") && text.EndsWith("a stub stack (1.30) needs neither, but its highest branch is 2.20 m above the drain's invert, over 2 m"));

        // With the main stack closed by a valve, the drain has no open stack.
        Valve(document, 5000);
        Assert.Contains(Texts(document), text => text.EndsWith("a stub stack (1.30) needs neither, but the drain it joins has no other stack open to the air"));
    }

    [Fact]
    public void AnAirAdmittanceValveLetsInEightTimesTheFlow()
    {
        // Durgo's worked example: 0.5 √19.2 = 2.19 l/s of water, 8 × it 17.5 of air. Here the gym's 5.53 l/s: 44.3, more than the 43.2 a 110 valve lets in.
        Assert.Equal(17.5, Drainage.StackAir * 0.5 * Math.Sqrt(19.2), 1);
        var (document, _) = Gym(8800);
        var valve = Valve(document, 8800);
        var type = Type(document, "Air Admittance Valve - 110");
        Assert.Equal(new[] { "it lets in 43.2 l/s of air - BS EN 12056-2 asks 8 times the 5.5 l/s the stack carries, 44.3: a larger valve, or a vent open to the air" }, Texts(document, valve));
        type.Airflow = 48;
        Assert.Empty(Texts(document, valve));

        // Saved and opened; an older project's, none said, by its size.
        Assert.Equal(48, Type(ProjectFile.FromJson(ProjectFile.ToJson(document)), type.Name).Airflow);
        type.Airflow = 0;
        Assert.Equal((43.2, 40.1, 9.5), (Drainage.ValveAirflow(type), Drainage.ValveAirflow(Type(document, "Air Admittance Valve - 82")), Drainage.ValveAirflow(Type(document, "Air Admittance Valve - 50"))));
    }

    [Fact]
    public void AnAirAdmittanceValveIsInsideABuildingOfUpToFiveStoreys()
    {
        var (document, foul) = Building("Flats", 6);
        Stack(document, foul, 18500);
        Branch(document, foul, 3400, 20, 100, Row(Wc, 1), storey: 1);
        var valve = Valve(document, 18500);
        Assert.StartsWith("it closes a stack in a building of 6 storeys - makers' certificates take an air admittance valve on a stack up to five", Assert.Single(Texts(document, valve)));

        // The floors stopping a metre short of it: outside, where neither the valve nor the stack of a building over three storeys goes.
        foreach (var floor in document.All<Floor>()) floor.SetBoundary(new[] { new Point2D(1000, -5000), new Point2D(9000, -5000), new Point2D(9000, 5000), new Point2D(1000, 5000) });
        Assert.Contains(Texts(document, valve), text => text.StartsWith("it is outside the building - Approved Document H (1.33)"));
        Assert.Contains(Texts(document), text => text.Contains("Approved Document H (1.27) puts the discharge stacks of a building over 3 storeys, as this of 6, inside it"));
    }

    [Fact]
    public void FiveHomesWantOneStackOpenToTheAir()
    {
        foreach (var (homes, said) in new[] { (4, false), (5, true) })
        {
            var (document, foul) = Building("Flats", homes);
            Stack(document, foul, homes * Storey + 500);
            var corners = new[] { new Point2D(-3000, -3000), new Point2D(3000, -3000), new Point2D(3000, 3000), new Point2D(-3000, 3000) };
            for (var storey = 0; storey < homes; storey++)
            {
                var level = StoreyOf(document, storey);
                for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = document.TypesOf<WallType>().First().Id, LevelId = level.Id, UnconnectedHeight = 2700 });
                document.Add(new Room { LevelId = level.Id, Location = new Point2D(-1000, -1000), Name = "Bathroom", Dwelling = $"Flat {storey + 1}" });
                Branch(document, foul, storey * Storey + 400, 20, 100, Row(Wc, 1), storey: storey);
            }

            Valve(document, homes * Storey + 500);
            Assert.Equal(homes, PipeNetworks.Trace(document, foul).Loads.Values.Max(load => load.Dwellings));
            Assert.Equal(said, Texts(document).Any(text => text.StartsWith($"no stack on {foul.Name} is open to the air") && text.EndsWith("as this serves 5")));
        }
    }

    [Fact]
    public void ASystemsEntriesAreSavedCopiedAndUndone()
    {
        var (document, foul) = Building("Office");
        Assert.Equal("Swept", foul.GetInstanceParameters(document).Single(parameter => parameter.Name == "Branch Entries").Value);
        Assert.Equal("None", foul.GetInstanceParameters(document).Single(parameter => parameter.Name == "Discharge Stacks").Value);
        var before = foul.Capture();
        foul.Entries = StackEntries.Square;
        Assert.Equal(StackEntries.Square, ProjectFile.FromJson(ProjectFile.ToJson(document)).Find<MepSystem>(foul.Id)!.Entries);
        Assert.Equal(StackEntries.Square, ((MepSystem)ElementCopy.Clone(foul)!).Entries);
        foul.Restore(before);
        Assert.Equal(StackEntries.Swept, foul.Entries);

        // Not a thing of a cold water system, nor of a US project's.
        Assert.DoesNotContain(new MepSystem { Kind = SystemKind.ColdWater }.GetInstanceParameters(document), parameter => parameter.Name == "Branch Entries");
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        Assert.DoesNotContain(foul.GetInstanceParameters(document), parameter => parameter.Name == "Branch Entries");
    }
}
