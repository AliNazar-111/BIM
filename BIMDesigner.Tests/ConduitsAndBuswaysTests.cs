using System.IO;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Schedules;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using BIMDesigner.UI.Controls;
using Xbim.Ifc;
using Xbim.Ifc4.Interfaces;
using static BIMDesigner.Tests.VentilationTests;

namespace BIMDesigner.Tests;

/// <summary>
/// Conduits and busways (round 245): how full conduit, trunking and trays are by the On-Site Guide's Appendix E and the NEC's Chapter 9; conduits traced between boxes;
/// the bends, tees, boxes and units found where runs meet; the current along a busway and the voltage it drops; and both drawn, sized, saved, copied, followed, held up,
/// billed, scheduled and sent out as IFC.
/// </summary>
[Collection("Wpf")]
public class ConduitsAndBuswaysTests
{
    private static MepSystem Circuit(BimDocument document, CableMethod method, double breaker, string cable, params Component[] fittings)
    {
        var (system, refusal) = MepSystems.Make(document, SystemKind.Power, fittings);
        Assert.True(system is not null, refusal);
        (system!.Method, system.Breaker, system.Cable) = (method, breaker, cable);
        document.Add(system);
        return system;
    }

    private static Conduit Pipe(BimDocument document, ConduitMaterial material, Point3D from, Point3D to, double diameter = 20, params MepSystem[] circuits)
    {
        var level = document.Levels[0];
        var conduit = new Conduit
        {
            TypeId = document.TypesOf<ConduitType>().First(type => type.Material == material).Id, LevelId = level.Id, Diameter = diameter,
            Start = new Point2D(from.X, from.Y), End = new Point2D(to.X, to.Y), StartOffset = from.Z - level.Elevation, EndOffset = to.Z - level.Elevation
        };
        conduit.Circuits.AddRange(circuits.Select(circuit => circuit.Id));
        document.Add(conduit);
        return conduit;
    }

    private static CableTray Tray(BimDocument document, string type, Point3D from, Point3D to, double width, double height)
    {
        var level = document.Levels[0];
        var tray = new CableTray
        {
            TypeId = document.TypesOf<CableTrayType>().First(each => each.Name == type).Id, LevelId = level.Id, Width = width, Height = height,
            Start = new Point2D(from.X, from.Y), End = new Point2D(to.X, to.Y), StartOffset = from.Z - level.Elevation, EndOffset = to.Z - level.Elevation
        };
        document.Add(tray);
        return tray;
    }

    private static Busway Bars(BimDocument document, Point3D from, Point3D to, double rating, Component? source = null, bool american = false)
    {
        var level = document.Levels[0];
        var busway = new Busway
        {
            TypeId = document.TypesOf<BuswayType>().First(type => type.American == american).Id, LevelId = level.Id, Rating = rating, SourceId = source?.Id,
            Start = new Point2D(from.X, from.Y), End = new Point2D(to.X, to.Y), StartOffset = from.Z - level.Elevation, EndOffset = to.Z - level.Elevation
        };
        document.Add(busway);
        return busway;
    }

    private const string Perforated = "Cable Tray - Perforated, Galvanised", Trunking = "Cable Trunking - Galvanised";

    // ---- the tables ------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(20, 1, 1, 303)]
    [InlineData(20, 1, 10, 196)]
    [InlineData(20, 2, 6, 182)]
    [InlineData(20, 2, 10, 141)]
    [InlineData(20, 0, 10, 244)]
    [InlineData(25, 1, 10, 358)]
    [InlineData(25, 1, 6, 422)]
    [InlineData(32, 0, 10, 783)]
    [InlineData(20, 0, 3, 460)]
    [InlineData(32, 0, 1, 1400)]
    public void AConduitsFactorIsTheOnSiteGuides(double size, int bends, double metres, double factor) => Assert.Equal(factor, CableFills.ConduitFactor(size, metres, bends));

    [Theory]
    [InlineData(50, 50, 1037)]
    [InlineData(75, 75, 2371)]
    [InlineData(100, 50, 2091)]
    [InlineData(100, 100, 4252)]
    [InlineData(150, 50, 3091)]
    [InlineData(150, 75, 4743)]
    [InlineData(150, 150, 9697)]
    [InlineData(225, 150, 14652)]
    [InlineData(300, 150, 19607)]
    public void TrunkingsFactorIsTheOnSiteGuides(double width, double height, double factor) => Assert.Equal(factor, CableFills.TrunkingFactor(width, height));

    [Fact]
    public void ConduitsComeInTheirSizesAndTheUsOnesWithChapterNinesBores()
    {
        var document = BimDocument.CreateDefault();
        var types = document.TypesOf<ConduitType>().ToList();
        Assert.Equal(5, types.Count);
        ConduitType Of(ConduitMaterial material) => types.Single(type => type.Material == material);
        double Square(ConduitMaterial material, string size) => ConduitSizes.Of(Of(material)).Single(each => each.Name == size).Bore / 645.16;

        // 40% of a 3/4, a 1 and a 1-1/4 EMT, and of a 1-1/4 rigid metal conduit, as Chapter 9 Table 4 gives them, in².
        Assert.Equal(0.213, 0.4 * Square(ConduitMaterial.Emt, "3/4\""), 3);
        Assert.Equal(0.346, 0.4 * Square(ConduitMaterial.Emt, "1\""), 3);
        Assert.Equal(0.598, 0.4 * Square(ConduitMaterial.Emt, "1-1/4\""), 3);
        Assert.Equal(0.610, 0.4 * Square(ConduitMaterial.Rmc, "1-1/4\""), 3);

        // A 20 mm steel conduit of a 1.6 wall: 16.8 clear; its bends at three diameters on their centre, 2.5 inside.
        var steel = ConduitSizes.Nearest(Of(ConduitMaterial.GalvanisedSteel), 20);
        Assert.Equal((16.8, 60.0), (Math.Round(steel.Inside, 6), steel.BendRadius));
        Assert.Equal("Pr_65_70_11_71", Of(ConduitMaterial.GalvanisedSteel).ClassificationCode);
        Assert.Equal("Pr_60_70_48_66", document.TypesOf<BuswayType>().First(type => !type.American).ClassificationCode);
    }

    // ---- how full ----------------------------------------------------------------------------------------------

    [Fact]
    public void ARingInConduitIsCountedAsSixCoresAndTheConduitSizedByItsLengthAndBends()
    {
        var (document, _, _) = Row("Generic - 200mm", "Living Room");
        var ring = Circuit(document, CableMethod.InConduit, 32, "2.5 mm² singles", Put(document, "Consumer Unit - 12 Way", 300, 1500), Put(document, "Socket - Double", 1000, 200), Put(document, "Socket - Double", 3000, 200));
        Assert.Equal(CircuitUse.RingFinal, ring.Use);

        // Well clear of the fittings, so that only its own ends are where it is pulled: 10 m with one bend.
        var first = Pipe(document, ConduitMaterial.GalvanisedSteel, new Point3D(0, 9000, 2500), new Point3D(5000, 9000, 2500), 20, ring);
        var second = Pipe(document, ConduitMaterial.GalvanisedSteel, new Point3D(5000, 9000, 2500), new Point3D(5000, 14000, 2500), 20, ring);
        var cable = Assert.Single(CableFills.CablesIn(document, first));
        Assert.Equal((6, true, 2.5), (cable.Count, cable.Single, cable.Conductor));

        // Six of 30 each, 180, of the 196 a 20 mm conduit has over 10 m with a bend.
        var fill = CableFills.Of(document, first)!;
        Assert.Equal((180.0, 196.0), (fill.Used, fill.Allowed));
        Assert.Null(fill.Wrong);
        Assert.Contains("Table E4, 10.0 m with 1 bend", fill.Said);
        Assert.Empty(CableFills.Sized(document, document.All<Conduit>()));

        // Half of it turned down at its end: 10 m with two bends, 141 - too little, and a 25 mm conduit's 19000 / (33 + 2 × 20) = 260 enough, for all of it alike.
        (second.End, second.EndOffset) = (new Point2D(5000, 12000), 2500);
        var third = Pipe(document, ConduitMaterial.GalvanisedSteel, new Point3D(5000, 12000, 2500), new Point3D(5000, 12000, 500), 20, ring);
        Assert.Equal(141, CableFills.Of(document, third)!.Allowed);
        Assert.Contains("Table E4", CableFills.Of(document, third)!.Wrong);
        Assert.Equal("25", CableFills.Smallest(document, third)!.Name);
        Assert.Contains(MepSystems.Problems(document), problem => problem.Element is Conduit && problem.Text.Contains("its cables' factors come to 180", StringComparison.OrdinalIgnoreCase));
        var sized = CableFills.Sized(document, new[] { first });
        Assert.Equal(3, sized.Count);
        var command = new SetConduitSizesCommand(sized);
        command.Redo();
        Assert.All(document.All<Conduit>(), conduit => Assert.Equal(25, conduit.Diameter));
        Assert.DoesNotContain(MepSystems.Problems(document), problem => problem.Element is Conduit && problem.Text.Contains("factors"));
        command.Undo();
        Assert.All(document.All<Conduit>(), conduit => Assert.Equal(20, conduit.Diameter));

        // A box where the second meets the third: 8 m with one bend and 2 m straight, and the 20 mm conduit takes it: 10000 / (31 + 16) = 213; straight and short, 43 each of 460.
        second.BoxAtEnd = true;
        Assert.Equal(213, CableFills.Of(document, first)!.Allowed);
        Assert.Equal((258.0, 460.0), (CableFills.Of(document, third)!.Used, CableFills.Of(document, third)!.Allowed));
        Assert.Empty(CableFills.Sized(document, document.All<Conduit>()));
    }

    [Fact]
    public void InTheUsConductorsShareOneGroundAndFillFortyPercent()
    {
        var (document, _, _) = Row("Generic - 200mm", "Kitchen");
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        var panel = Put(document, "Load Center - 200 A 40 Space", 300, 1500);
        var one = Circuit(document, CableMethod.InConduit, 20, "12 AWG", panel, Put(document, "Socket - Double", 1000, 200));
        var two = Circuit(document, CableMethod.InConduit, 20, "12 AWG", panel, Put(document, "Socket - Double", 3000, 200));
        var conduit = Pipe(document, ConduitMaterial.Emt, new Point3D(0, 9000, 2500), new Point3D(6000, 9000, 2500), 18, one, two);

        // Two hots, two neutrals and one 12 AWG ground of 0.0133 in² each, in a 1/2 EMT of 0.622 in.
        var fill = CableFills.Of(document, conduit)!;
        Assert.Equal(5 * 0.0133, fill.Used, 6);
        Assert.Equal(0.4 * Math.PI * 0.622 * 0.622 / 4, fill.Allowed, 6);
        Assert.Null(fill.Wrong);

        // One 2 ft long is a nipple, 60%.
        var nipple = Pipe(document, ConduitMaterial.Emt, new Point3D(0, 12000, 2500), new Point3D(600, 12000, 2500), 18, one, two);
        Assert.Equal(0.6 * Math.PI * 0.622 * 0.622 / 4, CableFills.Of(document, nipple)!.Allowed, 6);

        // Five quarter bends between pull points: one more than 358.26 has.
        var at = new Point3D(0, 20000, 2500);
        foreach (var (dx, dy, dz) in new[] { (1000, 0, 0), (0, 1000, 0), (1000, 0, 0), (0, 1000, 0), (1000, 0, 0), (0, 1000, 0) })
        {
            var next = new Point3D(at.X + dx, at.Y + dy, at.Z + dz);
            Pipe(document, ConduitMaterial.Emt, at, next, 18, one);
            at = next;
        }

        var bent = Assert.Single(MepSystems.Problems(document), problem => problem.Text.Contains("358.26"));
        Assert.Contains("it turns 450°", bent.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ATraysCablesLieInOneLayerAndSinglesAreKeptOffIt()
    {
        var (document, _, _) = Row("Generic - 200mm", "Living Room");
        var board = Put(document, "Consumer Unit - 12 Way", 300, 1500);
        var sheathed = Circuit(document, CableMethod.ClippedDirect, 32, "2.5 mm²", board, Put(document, "Socket - Double", 1000, 200), Put(document, "Socket - Double", 3000, 200));
        var singles = Circuit(document, CableMethod.InConduit, 16, "2.5 mm² singles", board, Put(document, "Socket - Double", 1500, 2800));
        singles.Use = CircuitUse.Radial;
        var tray = Tray(document, Perforated, new Point3D(0, 9000, 2700), new Point3D(6000, 9000, 2700), 100, 50);
        tray.Circuits.Add(sheathed.Id);

        // A ring's two flat cables, 11.5 mm wide each, of the tray's 100.
        var fill = CableFills.Of(document, tray)!;
        Assert.Equal((23.0, 100.0), (fill.Used, fill.Allowed));
        Assert.DoesNotContain(CarrierRules.Problems(document, tray), problem => problem.Contains("521.10.1"));
        tray.Circuits.Add(singles.Id);
        Assert.Contains(CarrierRules.Problems(document, tray), problem => problem.Contains("521.10.1"));

        // In 50 x 50 trunking both at 45% of its inside, the flat cable not in the tables; its single-core cables alone by their factors, three of 12.6 of its 1037.
        var trunking = Tray(document, Trunking, new Point3D(0, 10000, 2700), new Point3D(6000, 10000, 2700), 50, 50);
        trunking.Circuits.Add(singles.Id);
        var enclosed = CableFills.Of(document, trunking)!;
        Assert.Equal(3 * 12.6, enclosed.Used, 6);
        Assert.Equal(1037, enclosed.Allowed);
        Assert.Contains("Table E6", enclosed.Said);

        // Rated clipped direct, it is asked to be rated as it runs: in trunking; and two together grouped as two.
        trunking.Circuits.Add(sheathed.Id);
        var asked = CarrierRules.Problems(document, trunking);
        Assert.Contains(asked, problem => problem.Contains("523.8"));
        Assert.Contains(asked, problem => problem.Contains("Table 4C1") && problem.Contains("set Grouped With to 2"));
        (singles.Grouped, sheathed.Grouped) = (2, 2);
        Assert.DoesNotContain(CarrierRules.Problems(document, trunking), problem => problem.Contains("4C1"));
    }

    // ---- the fittings --------------------------------------------------------------------------------------------

    [Fact]
    public void ConduitsAreTracedBetweenBoxesAndBentAtTheirRadius()
    {
        var document = BimDocument.CreateDefault();
        var up = Pipe(document, ConduitMaterial.GalvanisedSteel, new Point3D(0, 0, 500), new Point3D(0, 0, 2500));
        var along = Pipe(document, ConduitMaterial.GalvanisedSteel, new Point3D(0, 0, 2500), new Point3D(4000, 0, 2500));
        Pipe(document, ConduitMaterial.GalvanisedSteel, new Point3D(4000, 0, 2500), new Point3D(4000, 0, 1000));
        var trace = Assert.Single(ConduitRuns.All(document));
        Assert.Equal((3, 7500.0, 180.0, 2), (trace.Conduits.Count, trace.Length, Math.Round(trace.Turn, 6), trace.Bends));

        // Two bends of 60 on the centre line, each taking 60 off both its lengths and 94.2 round.
        var bends = CarrierFittings.Of(document);
        Assert.Equal(2, bends.Count);
        Assert.All(bends, bend => Assert.Equal((CarrierFittingKind.Bend, "90° bend", "20"), (bend.Kind, bend.Name, bend.SizeName)));
        Assert.Equal((60.0, 60 * Math.PI / 2), (Math.Round(bends[0].Radius, 6), bends[0].Length));
        Assert.Equal((60.0, 60.0), (Math.Round(CarrierFittings.TrimOf(document, along).Start, 6), Math.Round(CarrierFittings.TrimOf(document, along).End, 6)));
        var (low, high) = ConduitModel.Mesh(document, along)!.Bounds()!.Value;
        Assert.Equal((60.0, 3940.0), (Math.Round(low.X, 3), Math.Round(high.X, 3)));
        var round = CarrierFittings.Mesh(document, bends.First(bend => bend.At.X < 1))!.Bounds()!.Value;
        foreach (var (wanted, found) in new[] { (-10, round.Min.X), (60, round.Max.X), (2440, round.Min.Z), (2510, round.Max.Z) }) Assert.InRange(found, wanted - 1, wanted + 1);

        // A box at the first bend: two pulls, and a 65 mm box there in its place.
        up.BoxAtEnd = true;
        Assert.Equal(new[] { 2000.0, 5500.0 }, ConduitRuns.All(document).Select(each => each.Length).OrderBy(length => length));
        var box = Assert.Single(CarrierFittings.Of(document), fitting => fitting.Kind == CarrierFittingKind.Box);
        Assert.Equal(("Draw-in box", 65.0), (box.Name, box.Length));
        Assert.Equal(32.5, CarrierFittings.TrimOf(document, along).Start, 6);

        // A third conduit off it makes it three-way; a pull ends there without its being asked.
        up.BoxAtEnd = false;
        Pipe(document, ConduitMaterial.GalvanisedSteel, new Point3D(0, 0, 2500), new Point3D(0, 3000, 2500));
        Assert.Contains(CarrierFittings.Of(document), fitting => fitting.Name == "3-way box");
        Assert.Equal(3, ConduitRuns.All(document).Count);
    }

    [Fact]
    public void TraysTurnTeeRiseAndReduceByTheirWidthAndDepth()
    {
        var document = BimDocument.CreateDefault();
        var main = Tray(document, Perforated, new Point3D(0, 0, 2700), new Point3D(3000, 0, 2700), 300, 50);
        var turned = Tray(document, Perforated, new Point3D(3000, 0, 2700), new Point3D(3000, 4000, 2700), 300, 50);

        // Bent flat round 50 inside: 200 on the centre line of a 300 mm tray, and 200 off each.
        var bend = Assert.Single(CarrierFittings.Of(document));
        Assert.Equal(("90° flat bend", "300 x 50", 200.0), (bend.Name, bend.SizeName, Math.Round(bend.Radius, 6)));
        Assert.Equal(2800, CableTrayModel.Mesh(document, main)!.Bounds()!.Value.Max.X, 3);
        var (low, high) = CarrierFittings.Mesh(document, bend)!.Bounds()!.Value;
        Assert.Equal((2800.0, 200.0), (Math.Round(low.X, 6), Math.Round(high.Y, 6)));
        Assert.InRange(high.X, 3149, 3150);
        Assert.InRange(low.Y, -150, -149);

        // A third off the corner, 150 wide: a tee, each end out past the widest beside it and the round between.
        var branch = Tray(document, Perforated, new Point3D(3000, 0, 2700), new Point3D(6000, 0, 2700), 150, 50);
        var tee = Assert.Single(CarrierFittings.Of(document));
        Assert.Equal((CarrierFittingKind.Tee, "Tee"), (tee.Kind, tee.Name));
        Assert.Equal((200.0, 200.0), (Math.Round(CarrierFittings.TrimOf(document, main).End, 6), Math.Round(CarrierFittings.TrimOf(document, branch).Start, 6)));
        var (outline, open) = CarrierFittings.Outline(tee);
        Assert.Equal(3, open.Count(each => each));
        Assert.True(Polygon2D.SignedArea(outline) > 0);

        // Up and over: an inside riser turns towards the tray's top, its depth and 50 over it; an outside one away from it, 50.
        document.Remove(branch);
        document.Remove(turned);
        var riser = Tray(document, Perforated, new Point3D(3000, 0, 2700), new Point3D(3000, 0, 4000), 300, 50);
        var rise = Assert.Single(CarrierFittings.Of(document));
        Assert.Equal(("90° inside riser", 100.0), (rise.Name, Math.Round(rise.Radius, 6)));
        (riser.StartOffset, riser.EndOffset) = (2700, 1000);
        var drop = Assert.Single(CarrierFittings.Of(document));
        Assert.Equal(("90° outside riser", 50.0), (drop.Name, Math.Round(drop.Radius, 6)));

        // Straight on into one half as wide: a reducer as long as they differ, each side.
        (riser.End, riser.StartOffset, riser.EndOffset, riser.Width) = (new Point2D(6000, 0), 2700, 2700, 150);
        var reducer = Assert.Single(CarrierFittings.Of(document));
        Assert.Equal(("Reducer", "300 x 50 / 150 x 50", 300.0), (reducer.Name, reducer.SizeName, Math.Round(reducer.Length, 6)));

        // Trunking is mitred: half its width and the 50 mm spigot it is joined by.
        var other = BimDocument.CreateDefault();
        Tray(other, Trunking, new Point3D(0, 0, 2700), new Point3D(3000, 0, 2700), 100, 100);
        Tray(other, Trunking, new Point3D(3000, 0, 2700), new Point3D(3000, 4000, 2700), 100, 100);
        Assert.Equal((0.0, 100.0), (CarrierFittings.Of(other).Single().Radius, Math.Round(CarrierFittings.Of(other).Single().Legs[0].Trim, 6)));
    }

    // ---- busways ---------------------------------------------------------------------------------------------------

    /// <summary>A main board, a busway 20 m long over it, and boards along it each with a 9.5 kW shower: 9500 / 230 = 41.3 A on one phase.</summary>
    private static (BimDocument Document, Busway Busway, Component Main, List<Component> Boards) Fed(double rating, params double[] along)
    {
        var document = BimDocument.CreateDefault();
        var main = Put(document, "Consumer Unit - 12 Way", 0, 0);
        main.Mark = "DB-Main";
        var busway = Bars(document, new Point3D(0, 0, 2600), new Point3D(20000, 0, 2600), rating, main);
        var boards = new List<Component>();
        foreach (var x in along)
        {
            var board = Put(document, "Consumer Unit - 12 Way", x, 600);
            board.Mark = $"DB{boards.Count + 1}";
            boards.Add(board);
            var shower = Circuit(document, CableMethod.ClippedDirect, 45, "10 mm²", board, Put(document, "Shower - Electric 9.5 kW", x + 1000, 2000));
            shower.Use = CircuitUse.Shower;
            busway.Boards.Add(board.Id);
        }

        return (document, busway, main, boards);
    }

    [Fact]
    public void ABuswaysCurrentIsItsBoardsBeyondAndItsVoltageDropsInPhaseAndNeutral()
    {
        var (document, busway, main, boards) = Fed(160, 8000, 16000);
        var network = Assert.Single(Busways.Of(document));
        Assert.Same(main, network.Source);
        Assert.True(network.Fed.AtStart);
        const double amps = 9500 / 230.0;

        // Each board on a phase of its own: both to 8 m, one to 16, none beyond.
        Assert.Equal(new[] { 8000.0, 16000, 20000 }, network.Pieces.Select(piece => Math.Round(piece.To, 3)).OrderBy(to => to));
        var first = network.Pieces.Single(piece => piece.From < 1);
        Assert.Equal(new[] { 0.0, amps, amps }, first.Amps.OrderBy(each => each).Select(each => each), (a, b) => Math.Abs(a - b) < 1e-6);
        Assert.Equal(amps, network.Pieces.Single(piece => Math.Abs(piece.From - 8000) < 1).Most, 6);

        // 160 A aluminium: 0.77 mΩ/m resistance and 0.15 reactance at a power factor of 0.9. To 8 m, two phases alike: the phase's current and half of it back in the
        // neutral with it; on to 16 m one alone, as much in the neutral.
        var ohms = (0.77 * 0.9 + 0.15 * Math.Sqrt(1 - 0.81)) / 1000;
        var near = network.Taps.Single(tap => tap.Board == boards[0]);
        var far = network.Taps.Single(tap => tap.Board == boards[1]);
        Assert.Equal(8 * ohms * 1.5 * amps, near.Drop, 6);
        Assert.Equal(8 * ohms * 1.5 * amps + 8 * ohms * 2 * amps, far.Drop, 6);
        Assert.Equal(far.Drop / (400 / Math.Sqrt(3)), far.Share, 9);
        Assert.Equal(63, far.Rating);
        Assert.Contains("DB2", Busways.DropSaid(document, busway));
        Assert.Contains("26% of its 160", Busways.LoadSaid(document, busway).Replace(" %", "%"));

        // Three boards at one place are even on the three phases: nothing in the neutral.
        var (even, _, _, _) = Fed(160, 10000, 10000, 10000);
        Assert.All(Busways.Of(even).Single().Taps, tap => Assert.Equal(10 * ohms * amps, tap.Drop, 6));

        // Schneider's own figure for it at 100 A: 0.138 V for 100 m and 1 A, the load spread evenly along it - half what it would be at the end, between phases.
        var ks = BuswaySizes.Of(document.TypesOf<BuswayType>().First(type => !type.American)).First(size => size.Rating == 100);
        Assert.Equal(0.138, Math.Sqrt(3) * ks.Resistance / 1000 * 100 / 2, 3);
    }

    [Fact]
    public void ABuswayCarryingMoreThanItsRatingIsSaidAndSizeBuswaysPutsItRight()
    {
        // Nine showers, three a phase: 123.9 A on a 100 A busway.
        var (document, busway, _, _) = Fed(100, 2000, 4000, 6000, 8000, 10000, 12000, 14000, 16000, 18000);
        var problem = Assert.Single(Busways.Problems(document, busway), each => each.Contains("433.1.1"));
        Assert.StartsWith("It carries 124 A", problem);
        var sized = Assert.Single(Busways.Sized(document, new[] { busway }));
        Assert.True(sized.Rating >= 160);
        new SetBuswayRatingsCommand(new[] { sized }).Redo();
        Assert.Empty(Busways.Problems(document, busway));
        Assert.Empty(Busways.Sized(document, new[] { busway }));

        // Half of them on at once: 62 A, and 100 A carries it.
        busway.DiversityFactor = 0.5;
        Assert.Equal(123.91 / 2, Busways.Of(document).Single().Pieces.Max(piece => piece.Most), 1);

        // Fed from nothing, it is asked what feeds it; a board on two busways, which.
        busway.SourceId = null;
        Assert.Contains(Busways.Problems(document, busway), each => each.Contains("It is not said what feeds it"));
        var second = Bars(document, new Point3D(0, 5000, 2600), new Point3D(20000, 5000, 2600), 100);
        second.Boards.Add(busway.Boards[0]);
        Assert.Contains(Busways.Problems(document, second), each => each.Contains("tapped off another busway as well"));
    }

    [Fact]
    public void InTheUsABusDropsAsItsCatalogueSays()
    {
        // I-Line copper plug-in, its load at the end: 225 A at unity 1.58 V in 100 ft between phases; 400 A at 0.8, 2.14.
        var type = BimDocument.CreateDefault().TypesOf<BuswayType>().First(each => each.American);
        double Drop(double rating, double pf)
        {
            var size = BuswaySizes.Of(type).Single(each => Math.Abs(each.Rating - rating) < 1);
            return Math.Sqrt(3) * rating * (size.Resistance * pf + size.Reactance * Math.Sqrt(1 - pf * pf)) / 1000 * 30.48;
        }

        Assert.Equal(1.58, Drop(225, 1), 1);
        Assert.Equal(2.14, Drop(400, 0.8), 1);
    }

    [Fact]
    public void BuswaysTurnTeeAndHaveUnitsWhereTheyFeedAndAreFed()
    {
        var (document, busway, _, boards) = Fed(250, 8000);
        Bars(document, new Point3D(20000, 0, 2600), new Point3D(20000, 5000, 2600), 250);
        var fittings = CarrierFittings.Of(document);
        Assert.Equal(new[] { "90° elbow", "End feed unit", "Tap-off unit" }, fittings.Select(fitting => fitting.Name).OrderBy(name => name, StringComparer.Ordinal));
        var tap = fittings.Single(fitting => fitting.Kind == CarrierFittingKind.TapOff);
        Assert.Equal((8000.0, "63 A"), (Math.Round(tap.At.X, 3), tap.SizeName));
        Assert.Same(boards[0], tap.Board);

        // On the side its board is, 150 out from the 54 mm casing.
        var (low, high) = CarrierFittings.Mesh(document, tap)!.Bounds()!.Value;
        Assert.Equal((27.0, 177.0, 7850.0, 8150.0), (Math.Round(low.Y, 1), Math.Round(high.Y, 1), Math.Round(low.X, 1), Math.Round(high.X, 1)));

        // Joined, the two are one busway, the second fed through the first; a 100 A length past it wants its own protection.
        Assert.Equal(2, Assert.Single(Busways.Of(document)).Runs.Count);
        Bars(document, new Point3D(20000, 5000, 2600), new Point3D(20000, 9000, 2600), 100);
        Assert.Contains(CarrierFittings.Of(document), fitting => fitting.Name == "Reducer, with its protection" && fitting.SizeName == "250 A x 100 A");
        Assert.Contains("63 A tap-off unit to DB1", CarrierFittings.Describe(document, busway));
    }

    // ---- kept, copied, moved ------------------------------------------------------------------------------------------

    [Fact]
    public void ConduitsAndBuswaysAreSavedAndCopiedWithWhatTheyCarryAndFeed()
    {
        var (document, busway, main, boards) = Fed(250, 8000);
        (busway.PowerFactor, busway.DiversityFactor, busway.FireStopped, busway.Mark) = (0.85, 0.7, true, "BB1");
        var circuit = document.All<MepSystem>().First();
        var conduit = Pipe(document, ConduitMaterial.Pvc, new Point3D(0, 3000, 2500), new Point3D(4000, 3000, 2400), 25, circuit);
        (conduit.BoxAtStart, conduit.BoxAtEnd, conduit.FireStopped) = (true, true, true);
        var tray = Tray(document, Perforated, new Point3D(0, 4000, 2700), new Point3D(4000, 4000, 2700), 300, 50);
        tray.FireStopped = true;

        var path = Path.Combine(Path.GetTempPath(), $"runs-{Guid.NewGuid():N}.bimx");
        try
        {
            ProjectFile.Save(document, path);
            var opened = ProjectFile.Load(path);
            var (pipe, bar) = (opened.All<Conduit>().Single(), opened.All<Busway>().Single());
            Assert.Equal((25.0, true, true, true, 2500.0, 2400.0), (pipe.Diameter, pipe.BoxAtStart, pipe.BoxAtEnd, pipe.FireStopped, pipe.StartOffset, pipe.EndOffset));
            Assert.Equal(new[] { circuit.Id }, pipe.Circuits);
            Assert.Equal((250.0, 0.85, 0.7, true, "BB1", main.Id), (bar.Rating, bar.PowerFactor, bar.DiversityFactor, bar.FireStopped, bar.Mark, bar.SourceId));
            Assert.Equal(new[] { boards[0].Id }, bar.Boards);
            Assert.True(opened.All<CableTray>().Single().FireStopped);
            Assert.Equal((5, 2), (opened.TypesOf<ConduitType>().Count(), opened.TypesOf<BuswayType>().Count()));
            Assert.Equal(Busways.DropSaid(document, busway), Busways.DropSaid(opened, bar));
        }
        finally
        {
            File.Delete(path);
        }

        // Copied with its boards, the copy feeds their copies and is fed from the copy of what feeds it; alone, the same ones.
        var copies = ElementCopy.Duplicate(document, new Element[] { busway, main, boards[0] });
        var copy = copies.OfType<Busway>().Single();
        Assert.Equal(copies.OfType<Component>().Select(each => each.Id).OrderBy(id => id), copy.Boards.Append(copy.SourceId!.Value).OrderBy(id => id));
        var alone = (Busway)ElementCopy.Clone(busway)!;
        Assert.Equal((main.Id, boards[0].Id, 250.0, 0.7), (alone.SourceId, alone.Boards.Single(), alone.Rating, alone.DiversityFactor));
        var again = (Conduit)ElementCopy.Clone(conduit)!;
        Assert.Equal((25.0, true, true, circuit.Id), (again.Diameter, again.BoxAtStart, again.BoxAtEnd, again.Circuits.Single()));
    }

    [Fact]
    public void ARunIsCutInTwoForATeeAndFollowsWhatItMeetsWhenThatMoves()
    {
        var (document, busway, _, boards) = Fed(250, 5000, 15000);
        var split = new SplitElectricalRunCommand(document, busway, new Point2D(10000, 0));
        split.Redo();
        var second = (Busway)split.Second;
        Assert.Equal((10000.0, 10000.0, 20000.0), (busway.End.X, second.Start.X, second.End.X));
        Assert.Equal((boards[0].Id, boards[1].Id), (busway.Boards.Single(), second.Boards.Single()));
        Assert.Equal(2, Assert.Single(Busways.Of(document)).Taps.Count);
        split.Undo();
        Assert.Equal((20000.0, 2), (busway.End.X, busway.Boards.Count));
        Assert.Single(document.All<Busway>());

        // A conduit's box at its end goes with its second part.
        var conduit = Pipe(document, ConduitMaterial.Pvc, new Point3D(0, 3000, 2500), new Point3D(4000, 3000, 2500));
        conduit.BoxAtEnd = true;
        var cut = new SplitElectricalRunCommand(document, conduit, new Point2D(1000, 3000));
        cut.Redo();
        Assert.Equal((false, false, true), (conduit.BoxAtEnd, ((Conduit)cut.Second).BoxAtStart, ((Conduit)cut.Second).BoxAtEnd));
        cut.Undo();
        Assert.True(conduit.BoxAtEnd);

        // A socket moved takes the conduit dropping to it, upright, and the run along the ceiling with it.
        var socket = Put(document, "Socket - Double", 3000, 9000);
        var port = Connectors.Placed(document, socket).First(placed => placed.Connector.Domain == ConnectorDomain.Electrical).At;
        var drop = Pipe(document, ConduitMaterial.Pvc, port, port with { Z = 2500 });
        var run = Pipe(document, ConduitMaterial.Pvc, port with { Z = 2500 }, new Point3D(9000, port.Y, 2500));
        var move = new MoveElementsCommand(new Element[] { socket }, new Vector2D(-500, 0), document: document);
        move.Redo();
        Assert.Equal((port.X - 500, port.X - 500, port.X - 500), (drop.Start.X, drop.End.X, run.Start.X));
        Assert.Equal(9000, run.End.X, 6);
        move.Undo();
        Assert.Equal((port.X, port.X), (drop.Start.X, run.Start.X));
    }

    // ---- with the rest of the model -----------------------------------------------------------------------------------

    [Fact]
    public void RunsAreHeldUpSealedThroughFireWallsAndClearOfDucts()
    {
        var (document, _, partitions) = Row("Generic - 200mm", "Living Room", "Kitchen");

        // The On-Site Guide's Appendix D: 20 mm steel 1.75 m along and 2 up, PVC 1.5 and 1.75; a 50 x 50 steel trunking 1.75; a tray 1.5; a busway its maker's 3.
        var steel = Pipe(document, ConduitMaterial.GalvanisedSteel, new Point3D(500, 1500, 2500), new Point3D(7500, 1500, 2500), 32);
        Assert.Equal((2000.0, 2250.0), (Supports.Spacing(document, steel)!.Value.Along, Supports.Spacing(document, steel)!.Value.Up));
        steel.Diameter = 20;
        Assert.Equal((1750.0, 2000.0), (Supports.Spacing(document, steel)!.Value.Along, Supports.Spacing(document, steel)!.Value.Up));
        var tray = Tray(document, Perforated, new Point3D(500, 2000, 2600), new Point3D(7500, 2000, 2600), 100, 50);
        Assert.Equal(1500, Supports.Spacing(document, tray)!.Value.Along);
        var bars = Bars(document, new Point3D(500, 2500, 2600), new Point3D(7500, 2500, 2600), 160);
        Assert.Equal(3000, Supports.Spacing(document, bars)!.Value.Along);

        // Each wants an opening through the wall between the rooms, as wide as it is and its gap.
        Assert.Equal(3, Penetrations.All(document).Count);
        var hole = Assert.Single(Penetrations.Of(document, bars));
        Assert.Equal((54 + 2 * Penetrations.Gap, 146 + 2 * Penetrations.Gap), (Math.Round(hole.Width, 3), Math.Round(hole.Height, 3)));
        Assert.DoesNotContain(Penetrations.Problems(document), problem => problem.Text.Contains("527.2"));

        // The wall made one keeping fire back: each asked to be sealed, the busway inside too, the small conduit not; and not once they are.
        document.GetWallType(partitions[0])!.Separating = true;
        string Said(Element run) => string.Join(" ", Penetrations.Problems(document).Where(problem => problem.Element == run).Select(problem => problem.Text));
        Assert.Contains("527.2.3", Said(steel));
        Assert.Contains("527.2.2 the inside of it as well", Said(bars));
        Assert.Contains("527.2.1", Said(tray));
        steel.FireStopped = bars.FireStopped = tray.FireStopped = true;
        Assert.DoesNotContain(Penetrations.Problems(document), problem => problem.Text.Contains("527.2"));

        // A duct across them hits each; a conduit that leaves a tray at its side does not.
        var test = ClashDetective.Defaults().Single(each => each.Name == "Pipes and ducts into each other");
        Assert.Empty(ClashDetective.Search(document, test));
        Pipe(document, ConduitMaterial.GalvanisedSteel, new Point3D(2000, 2050, 2625), new Point3D(2000, 2300, 2625));
        Assert.Empty(ClashDetective.Search(document, test));
        document.Add(new Duct
        {
            TypeId = document.TypesOf<DuctType>().First().Id, LevelId = document.Levels[0].Id, Start = new Point2D(3000, 500), End = new Point2D(3000, 2900), StartOffset = 2600, EndOffset = 2600,
            Width = 200, Height = 200, Kind = SystemKind.SupplyAir
        });
        Assert.Equal(3, ClashDetective.Search(document, test).Count);

        // On the storey's own plan they are faint, as pipes are; on its electrical plan in their own colour, the rest of the services faint.
        var plain = ServicesPlans.StyleFor(document, Discipline.Architectural)!;
        var electrical = ServicesPlans.StyleFor(document, Discipline.Electrical)!;
        Assert.True(plain(tray).Halftone);
        Assert.False(electrical(tray).Halftone);
        Assert.True(electrical(document.All<Duct>().Single()).Halftone);
        Assert.True(ServicesPlans.StyleFor(document, Discipline.Mechanical)!(bars).Halftone);
    }

    [Fact]
    public void TheyAreBilledScheduledCostedAndProgrammed()
    {
        var (document, busway, _, _) = Fed(250, 8000);
        Pipe(document, ConduitMaterial.GalvanisedSteel, new Point3D(0, 3000, 2500), new Point3D(4000, 3000, 2500)).BoxAtEnd = true;
        var items = BillOfQuantities.Of(document).Sections.SelectMany(section => section.Items).ToList();
        Assert.Equal((4.0, "m"), (items.Single(item => item.Rule == "39.3.1").Quantity, items.Single(item => item.Rule == "39.3.1").Unit));
        Assert.Equal(1, items.Single(item => item.Rule == "39.4.1").Quantity);
        Assert.Equal(20, items.Single(item => item.Rule == "39.9.1").Quantity, 6);
        Assert.Equal(2, items.Where(item => item.Rule == "39.10.1").Sum(item => item.Quantity));

        var conduits = Schedule.Run(document, document.Schedules.First(each => each.Name == "Conduit Schedule"));
        Assert.Equal("20", Assert.Single(conduits.Rows).Text("Size"));
        Assert.Equal("250 A", Assert.Single(Schedule.Run(document, document.Schedules.First(each => each.Name == "Busway Schedule")).Rows).Text("Rating"));
        Assert.Equal("Draw-in box", Assert.Single(Schedule.Run(document, document.Schedules.First(each => each.Name == "Conduit Fitting Schedule")).Rows).Text("Fitting"));
        Assert.Equal(2, Schedule.Run(document, document.Schedules.First(each => each.Name == "Busway Fitting Schedule")).Rows.Count);

        var line = CostPlanning.Lines(document).Single(each => each.Element == busway);
        Assert.Equal(20, line.Quantity, 6);
        Assert.Equal("5.8", CostPlanning.Nrm1(document, busway).Code);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheyGoOutAsTheirOwnIfcClasses(bool old)
    {
        var (document, _, _, boards) = Fed(250, 8000);
        var circuit = document.All<MepSystem>().First();
        Pipe(document, ConduitMaterial.GalvanisedSteel, new Point3D(0, 3000, 2500), new Point3D(4000, 3000, 2500), 20, circuit);
        Pipe(document, ConduitMaterial.GalvanisedSteel, new Point3D(4000, 3000, 2500), new Point3D(4000, 3000, 1000), 20, circuit).BoxAtEnd = true;
        var path = Path.Combine(Path.GetTempPath(), $"runs-{Guid.NewGuid():N}.ifc");
        try
        {
            if (old)
            {
                Ifc2x3Export.Save(document, path);
                var lines = File.ReadAllLines(path);
                Assert.Equal(3, lines.Count(line => line.Contains("=IFCFLOWSEGMENT(", StringComparison.Ordinal)));
                Assert.Contains(lines, line => line.Contains(".CONDUITSEGMENT.", StringComparison.Ordinal));
                return;
            }

            IfcExport.Save(document, path);
            using var model = IfcStore.Open(path);
            var segments = model.Instances.OfType<IIfcCableCarrierSegment>().ToList();
            Assert.Equal(2, segments.Count(segment => segment.PredefinedType == IfcCableCarrierSegmentTypeEnum.CONDUITSEGMENT));
            Assert.Equal(IfcCableCarrierFittingTypeEnum.BEND, Assert.Single(model.Instances.OfType<IIfcCableCarrierFitting>()).PredefinedType);
            Assert.Single(model.Instances.OfType<IIfcJunctionBox>());
            Assert.Equal(IfcCableSegmentTypeEnum.BUSBARSEGMENT, Assert.Single(model.Instances.OfType<IIfcCableSegment>()).PredefinedType);
            Assert.Equal(2, model.Instances.OfType<IIfcCableFitting>().Count());

            // The busway a system with its board in it; the conduits with their circuit.
            var system = Assert.Single(model.Instances.OfType<IIfcDistributionSystem>(), each => each.Name?.ToString() == "Busway from DB-Main");
            var members = system.IsGroupedBy.SelectMany(relation => relation.RelatedObjects).OfType<IIfcRoot>().ToList();
            Assert.Contains(members, member => member is IIfcCableSegment);
            Assert.Contains(members, member => member.GlobalId.ToString() == Xbim.Ifc4.UtilityResource.IfcGloballyUniqueId.ConvertToBase64(boards[0].Id));
            var wired = model.Instances.OfType<IIfcDistributionCircuit>().Single(each => each.Name?.ToString() == circuit.Name).IsGroupedBy.SelectMany(relation => relation.RelatedObjects).ToList();
            Assert.Equal(2, wired.OfType<IIfcCableCarrierSegment>().Count());
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ---- drawn --------------------------------------------------------------------------------------------------------

    private static void OnThePlan(Action<BimDocument, PlanView, List<string>> check)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (System.Windows.Application.Current is null) new BIMDesigner.UI.App().InitializeComponent();
                var (document, _, _) = Row("Generic - 200mm", "Living Room", "Kitchen");
                var plan = new PlanView { Width = 1000, Height = 800, Document = document, History = new UndoStack() };
                plan.Measure(new System.Windows.Size(1000, 800));
                plan.Arrange(new System.Windows.Rect(0, 0, 1000, 800));
                plan.ActiveLevelId = document.Levels[0].Id;
                var hints = new List<string>();
                plan.HintChanged += (_, hint) => hints.Add(hint);
                check(document, plan, hints);
            }
            catch (Exception exception) { failure = exception; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw new Exception("Failed on the UI thread.", failure);
    }

    private static Point2D PortOf(BimDocument document, Component fitting)
    {
        var at = Connectors.Placed(document, fitting).First(placed => placed.Connector.Domain == ConnectorDomain.Electrical).At;
        return new Point2D(at.X, at.Y);
    }

    [Fact]
    public void TheConduitToolRisesFromABoardAndDropsToASocketWithItsCircuit() => OnThePlan((document, plan, hints) =>
    {
        var board = Put(document, "Consumer Unit - 12 Way", 300, 1500);
        var (socket, other) = (Put(document, "Socket - Double", 3000, 200), Put(document, "Socket - Double", 5500, 200));
        var one = Circuit(document, CableMethod.InConduit, 16, "2.5 mm² singles", board, socket);
        Circuit(document, CableMethod.InConduit, 16, "2.5 mm² singles", board, other);
        plan.SetTool(PlanTool.Conduit);
        Assert.True(plan.ClickConduit(PortOf(document, board)));
        Assert.True(plan.ClickConduit(new Point2D(3000, 1500)));

        // While the board's circuits could be any, the first lengths carry none: up to 2500, and along.
        var started = document.All<Conduit>().ToList();
        Assert.Equal(2, started.Count);
        Assert.All(started, conduit => Assert.Empty(conduit.Circuits));
        Assert.Equal(2500, started[0].EndOffset, 6);

        // On to the socket: along and down to it, all of it carrying the socket's circuit.
        Assert.True(plan.ClickConduit(PortOf(document, socket)));
        var made = document.All<Conduit>().ToList();
        Assert.Equal(4, made.Count);
        Assert.All(made, conduit => Assert.Equal(one.Id, Assert.Single(conduit.Circuits)));
        Assert.Contains("It carries " + one.Name, hints[^1]);
        Assert.Single(ConduitRuns.All(document));

        // From part of the way along it to the other socket: cut in two there, for a three-way box; and the last click taken back undoes both.
        Assert.True(plan.ClickConduit(new Point2D(1700, 1500)));
        Assert.Equal(5, document.All<Conduit>().Count());
        Assert.True(plan.ClickConduit(PortOf(document, other)));
        Assert.Contains(CarrierFittings.Of(document), fitting => fitting.Name == "3-way box");

        // From a cable tray's side, on the side it goes to, at half its height.
        var tray = Tray(document, Perforated, new Point3D(500, 2500, 2700), new Point3D(7500, 2500, 2700), 100, 50);
        plan.SetTool(PlanTool.Conduit);
        Assert.True(plan.ClickConduit(new Point2D(4500, 2510)));
        Assert.True(plan.ClickConduit(new Point2D(4500, 2000)));
        var off = document.All<Conduit>().Last();
        Assert.Equal((4500.0, 2450.0, 2725.0), (Math.Round(off.Start.X, 3), Math.Round(off.Start.Y, 3), Math.Round(off.StartOffset, 3)));
        _ = tray;
    });

    [Fact]
    public void ConduitsFromOneBoardStandSideBySideAndKeepSquare() => OnThePlan((document, plan, _) =>
    {
        // A board on the top wall, its width along it; two sockets below, a light to its right.
        var board = Put(document, "Consumer Unit - 12 Way", 2000, 2600);
        var (one, two) = (Put(document, "Socket - Double", 2000, 200), Put(document, "Socket - Double", 4000, 200));
        var port = PortOf(document, board);
        plan.SetTool(PlanTool.Conduit);

        // Down to the first socket: at the board's own connection, and the socket's.
        Assert.True(plan.ClickConduit(port));
        Assert.True(plan.ClickConduit(PortOf(document, one)));

        // Then to the right, and on: 40 mm beside it on the side it goes to, along as it was clicked.
        Assert.True(plan.ClickConduit(port));
        Assert.True(plan.ClickConduit(new Point2D(4000, port.Y)));
        Assert.True(plan.ClickConduit(PortOf(document, two)));

        // And a third downwards: on the other side - the right is taken - its length square, aside by the same 40.
        Assert.True(plan.ClickConduit(port));
        Assert.True(plan.ClickConduit(new Point2D(port.X, 1500)));
        plan.SetTool(PlanTool.Select);

        var risers = document.All<Conduit>().Where(conduit => conduit.Upright && Math.Abs(conduit.Start.Y - port.Y) < 1).ToList();
        Assert.Equal(new[] { port.X, port.X + 40, port.X - 40 }, risers.Select(conduit => Math.Round(conduit.Start.X, 3)));
        var last = document.All<Conduit>().Last();
        Assert.Equal((port.X - 40, port.X - 40, 1500.0), (Math.Round(last.Start.X, 3), Math.Round(last.End.X, 3), Math.Round(last.End.Y, 3)));

        // Each a bend over the board and no box where they would have met; each pulled by itself.
        Assert.All(CarrierFittings.Of(document), fitting => Assert.Equal("90° bend", fitting.Name));
        Assert.Equal(3, ConduitRuns.All(document).Count);

        // On from the first socket to the second, whose own drop is there: both ends beside, and the length between square to the wall.
        plan.SetTool(PlanTool.Conduit);
        Assert.True(plan.ClickConduit(PortOf(document, one)));
        Assert.True(plan.ClickConduit(PortOf(document, two)));
        var between = document.All<Conduit>().ToList()[^2];
        Assert.Equal((PortOf(document, one).X + 40, PortOf(document, two).X - 40), (Math.Round(between.Start.X, 3), Math.Round(between.End.X, 3)));
        Assert.Equal(between.Start.Y, between.End.Y, 6);
    });

    [Fact]
    public void AConduitComingToATakenConnectionTurnsItsCornerFortyMillimetresOn() => OnThePlan((document, plan, _) =>
    {
        var socket = Put(document, "Socket - Double", 4000, 200);
        var port = Connectors.Placed(document, socket).First(placed => placed.Connector.Domain == ConnectorDomain.Electrical).At;
        Pipe(document, ConduitMaterial.Pvc, port, port with { Z = 2500 });
        plan.SetTool(PlanTool.Conduit);
        Assert.True(plan.ClickConduit(new Point2D(1000, 1500)));
        Assert.True(plan.ClickConduit(new Point2D(port.X, 1500)));
        Assert.True(plan.ClickConduit(new Point2D(port.X, port.Y)));
        var made = document.All<Conduit>().Skip(1).ToList();
        Assert.Equal(3, made.Count);
        Assert.Equal((port.X + 40, 1500.0), (Math.Round(made[0].End.X, 3), Math.Round(made[0].End.Y, 3)));
        Assert.All(made.Skip(1), conduit => Assert.Equal((port.X + 40, port.X + 40), (Math.Round(conduit.Start.X, 3), Math.Round(conduit.End.X, 3))));
        Assert.Equal(new[] { "90° bend", "90° bend" }, CarrierFittings.Of(document).Select(fitting => fitting.Name));

        // Taken back, the corner is where it was clicked.
        plan.History!.Undo();
        Assert.Equal(port.X, made[0].End.X, 6);
    });

    [Fact]
    public void ConduitsBesideAFittingsConnectionGoAndTurnWithItButNotWithAnother()
    {
        var (document, _, _) = Row("Generic - 200mm", "Living Room", "Kitchen");
        var board = Put(document, "Consumer Unit - 12 Way", 2000, 1500);
        var port = Connectors.Placed(document, board).First(placed => placed.Connector.Domain == ConnectorDomain.Electrical).At;
        var (at, beside) = (Pipe(document, ConduitMaterial.Pvc, port, port with { Z = 2500 }), Pipe(document, ConduitMaterial.Pvc, port with { X = port.X + 40 }, port with { X = port.X + 40, Z = 2500 }));
        var along = Pipe(document, ConduitMaterial.Pvc, port with { X = port.X + 40, Z = 2500 }, new Point3D(6000, port.Y, 2500));
        var move = new MoveElementsCommand(new Element[] { board }, new Vector2D(300, 0), document: document);
        move.Redo();
        Assert.Equal((port.X + 300, port.X + 340, port.X + 340, port.X + 340), (at.End.X, beside.Start.X, beside.End.X, along.Start.X));
        move.Undo();
        Assert.Equal((port.X, port.X + 40, 6000.0), (at.End.X, beside.Start.X, along.End.X));

        // Turned a quarter round, the one beside is 40 mm along its width still, which is the other way now.
        var runs = RunsFollowing.For(document, new Element[] { board });
        board.Rotation += 90;
        runs.Follow();
        var turned = Connectors.Placed(document, board).First(placed => placed.Connector.Domain == ConnectorDomain.Electrical).At;
        Assert.Equal((turned.X, turned.Y + 40), (beside.End.X, beside.End.Y), Near);
        Assert.Equal((turned.X, turned.Y), (at.End.X, at.End.Y), Near);

        // One 70 mm from a socket but at another's connection stays with that one.
        var (moved, kept) = (Put(document, "Socket - Double", 5000, 200), Put(document, "Socket - Double", 5070, 200));
        var its = Connectors.Placed(document, kept).First(placed => placed.Connector.Domain == ConnectorDomain.Electrical).At;
        var drop = Pipe(document, ConduitMaterial.Pvc, its, its with { Z = 2500 });
        Assert.Empty(RunsFollowing.For(document, new Element[] { moved }).Runs);
        Assert.Same(drop, Assert.Single(RunsFollowing.For(document, new Element[] { kept }).Runs));
    }

    private static readonly IEqualityComparer<(double X, double Y)> Near = new NearPoint();

    private sealed class NearPoint : IEqualityComparer<(double X, double Y)>
    {
        public bool Equals((double X, double Y) a, (double X, double Y) b) => Math.Abs(a.X - b.X) < 1e-6 && Math.Abs(a.Y - b.Y) < 1e-6;

        public int GetHashCode((double X, double Y) point) => 0;
    }

    [Fact]
    public void ABoxIsSizedTheLargestFirstAndTheRunsAreSolidInThreeDimensions()
    {
        // Two alike boxes, their conduits drawn in different orders: one size, so one item.
        var (document, _, _) = Row("Generic - 200mm", "Living Room", "Kitchen");
        foreach (var (x, sizes) in new[] { (2000.0, new[] { 20.0, 25, 20 }), (5000, new[] { 25.0, 20, 20 }) })
        {
            var at = new Point3D(x, 1500, 2500);
            Pipe(document, ConduitMaterial.Pvc, at, at with { X = x - 800 }, sizes[0]);
            Pipe(document, ConduitMaterial.Pvc, at, at with { X = x + 800 }, sizes[1]);
            Pipe(document, ConduitMaterial.Pvc, at, at with { Y = 700 }, sizes[2]);
        }

        Assert.Equal(new[] { "25 x 20 x 20", "25 x 20 x 20" }, CarrierFittings.Of(document).Select(fitting => fitting.SizeName));

        // Faint on the floor plan, solid in 3D.
        var conduit = document.All<Conduit>().First();
        Assert.True(document.ViewSettings.StyleFor(document, BIMDesigner.Core.Sheets.ViewReference.FloorPlan(document.Levels[0].Id))(conduit).Halftone);
        Assert.False(document.ViewSettings.StyleFor(document, new BIMDesigner.Core.Sheets.ViewReference(BIMDesigner.Core.Sheets.ViewKind.Model3D, Guid.Empty, string.Empty))(conduit).Halftone);
    }

    [Fact]
    public void TheBuswayToolIsFedFromItsBoardAndEditSystemTapsTheRestOff() => OnThePlan((document, plan, hints) =>
    {
        var (main, one, two) = (Put(document, "Consumer Unit - 12 Way", 300, 1500), Put(document, "Consumer Unit - 12 Way", 3000, 2700), Put(document, "Consumer Unit - 12 Way", 6000, 2700));
        (main.Mark, one.Mark, two.Mark) = ("Main", "A", "B");
        plan.SetTool(PlanTool.Busway);
        plan.NewBuswayRating = 250;
        Assert.True(plan.ClickBusway(main.Location));
        Assert.True(plan.ClickBusway(new Point2D(300, 2000)));
        Assert.True(plan.ClickBusway(new Point2D(7500, 2000)));
        var runs = document.All<Busway>().ToList();
        Assert.Equal(3, runs.Count);
        Assert.True(runs[0].Upright);
        Assert.All(runs, run => Assert.Equal((main.Id, 250.0), (run.SourceId, run.Rating)));
        Assert.Equal(2600, runs[2].StartOffset, 6);
        Assert.Same(main, Assert.Single(Busways.Of(document)).Source);

        // Boards clicked on and off it; what feeds it is not one it feeds.
        plan.EditBusway(runs[2]);
        Assert.True(plan.ClickSystemMember(one.Location));
        Assert.True(plan.ClickSystemMember(two.Location));
        Assert.Equal(new[] { one.Id, two.Id }, runs[2].Boards);
        Assert.False(plan.ClickSystemMember(main.Location));
        Assert.True(plan.ClickSystemMember(one.Location));
        Assert.Equal(new[] { two.Id }, runs[2].Boards);
        plan.History!.Undo();
        Assert.Equal(2, runs[2].Boards.Count);

        // Another board feeds it: all of it, but not one tapped off it.
        plan.PickBuswaySource(runs[2]);
        Assert.False(plan.ClickSystemSource(two.Location));
        Assert.Contains("tapped off this busway", hints[^1]);
        var spare = Put(document, "Consumer Unit - 12 Way", 1500, 300);
        Assert.True(plan.ClickSystemSource(spare.Location));
        Assert.All(runs, run => Assert.Equal(spare.Id, run.SourceId));
        Assert.Equal(PlanTool.Select, plan.ActiveTool);
    });

    [Fact]
    public void ATrayDrawnFromPartOfTheWayAlongAnotherTeesOffItWithItsCircuits() => OnThePlan((document, plan, _) =>
    {
        var board = Put(document, "Consumer Unit - 12 Way", 300, 1500);
        var circuit = Circuit(document, CableMethod.ClippedDirect, 32, "2.5 mm²", board, Put(document, "Socket - Double", 1000, 200), Put(document, "Socket - Double", 3000, 200));
        var main = Tray(document, Perforated, new Point3D(500, 1000, 2700), new Point3D(7500, 1000, 2700), 300, 50);
        main.Circuits.Add(circuit.Id);
        plan.SetTool(PlanTool.CableTray);
        Assert.True(plan.ClickCableTray(new Point2D(3500, 1050)));
        Assert.True(plan.ClickCableTray(new Point2D(3500, 2800)));
        Assert.Equal(3, document.All<CableTray>().Count());
        Assert.Equal((3500.0, 1000.0), (main.End.X, main.End.Y));
        Assert.Equal(circuit.Id, Assert.Single(document.All<CableTray>().Last().Circuits));
        Assert.Equal("Tee", Assert.Single(CarrierFittings.Of(document)).Name);
    });
}
