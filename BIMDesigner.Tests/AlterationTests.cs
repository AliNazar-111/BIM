using System.Globalization;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using CoreWindow = BIMDesigner.Core.Architecture.Window;

namespace BIMDesigner.Tests;

/// <summary>
/// The bill measures the work (round 259): what was there before it and is kept is not measured, nor what comes after; what it takes down
/// is demolition (NRM2 WS3) and alteration (WS4) - openings cut in what is kept, and filled where a door or window comes out; and a new dig
/// states what is kept in the ground it meets (5.6).
/// </summary>
public class AlterationTests
{
    private static IEnumerable<BillItem> Items(Bill bill) => bill.Sections.SelectMany(section => section.Items);

    private static BillItem Item(Bill bill, string rule, string? containing = null) =>
        Items(bill).Single(item => item.Rule == rule && (containing is null || item.Description.Contains(containing, StringComparison.Ordinal)));

    private static string Mm(double millimetres) => millimetres.ToString("0.#", CultureInfo.InvariantCulture);

    /// <summary>The house of the excavation tests - four 200 block walls 10 x 8 m on 600 x 225 strips 1,000 down, a 250 floor - all there before the work.</summary>
    private static BimDocument Existing()
    {
        var document = ExcavationTests.House();
        foreach (var element in document.Elements.Where(element => element is Wall or Floor || Footings.IsFoundation(element))) element.PhaseCreated = DesignPhase.Existing;
        return document;
    }

    private static Wall WallAt(BimDocument document, double x1, double y1) =>
        document.All<Wall>().Single(wall => wall.Start.DistanceTo(new Point2D(x1, y1)) < 1);

    private static Component Put(BimDocument document, string type, double x, double y, DesignPhase phase = DesignPhase.Existing)
    {
        var component = new Component { TypeId = document.TypesOf<ComponentType>().First(each => each.Name == type).Id, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), PhaseCreated = phase };
        document.Add(component);
        return component;
    }

    [Fact]
    public void WhatWasThereBeforeAndIsKeptIsNotMeasuredNorWhatComesAfter()
    {
        // Built new, the house is walling, a floor and strips dug for; there before and kept, it is nothing to measure.
        Assert.Contains(Items(BillOfQuantities.Of(ExcavationTests.House())), item => item.Rule.StartsWith("14.", StringComparison.Ordinal));
        var document = Existing();
        var bill = BillOfQuantities.Of(document);
        Assert.Empty(bill.Sections);
        Assert.Empty(Excavations.Of(document).Foundations);
        Assert.Null(Excavations.For(document, document.All<WallFooting>().First()));

        // Its floor laid new: the floor dug for - 80 m² x 250 - and not the strips kept, which lie below its dig (their tops 775 down).
        var floor = document.All<Floor>().Single();
        floor.PhaseCreated = DesignPhase.New;
        bill = BillOfQuantities.Of(document);
        Assert.Equal(20, Item(bill, "5.6.1.1").Quantity);
        Assert.Equal("Excavation; bulk excavation to reduce levels under the building, not exceeding 2m deep", Item(bill, "5.6.1.1").Description);
        Assert.DoesNotContain(Items(bill), item => item.Rule.StartsWith("5.6.2", StringComparison.Ordinal) || item.Rule.StartsWith("14.", StringComparison.Ordinal));

        // A wall for a later phase is not this work's either.
        var later = new Wall { Start = new Point2D(20000, 0), End = new Point2D(25000, 0), TypeId = WallAt(document, 0, 0).TypeId, LevelId = document.Levels[0].Id, UnconnectedHeight = 2500, PhaseCreated = DesignPhase.Future };
        document.Add(later);
        Assert.DoesNotContain(Items(BillOfQuantities.Of(document)), item => item.From.Contains(later.Id));
    }

    [Fact]
    public void ANewDigThatMeetsAFoundationOrAManholeKeptStatesItsObstructions()
    {
        // A new column 600 out from the west wall's middle line, on a 1,200 square pad 1,000 down: its pit, -1,200 to 0 across, meets the west
        // wall's strip kept - 300 either side of its line, its top 775 down - over 300 x 1,200. Another far off meets nothing.
        var document = Existing();
        var (ground, first) = (document.Levels[0], document.Levels[1]);
        var columnType = document.TypesOf<ColumnType>().First(type => type.Structural);
        var padType = new FootingType("Pad 1200", FootingKind.Pad) { Width = 1200, Length = 1200, Thickness = 400 };
        document.AddType(padType);
        foreach (var at in new[] { new Point2D(-600, 4000), new Point2D(20000, 20000) })
        {
            var column = new Column { TypeId = columnType.Id, LevelId = ground.Id, TopLevelId = first.Id, Location = at, Structural = true };
            document.Add(column);
            document.Add(new PadFooting { ColumnId = column.Id, LevelId = ground.Id, TypeId = padType.Id, Depth = 1000 });
        }

        var digs = Excavations.Of(document).Foundations;
        Assert.Equal(new[] { "existing strip foundation" }, digs.Single(dig => ((PadFooting)dig.Foundation).ColumnId == document.All<Column>().First().Id).Obstructions);
        Assert.Empty(digs.Single(dig => ((PadFooting)dig.Foundation).ColumnId == document.All<Column>().Last().Id).Obstructions);
        var bill = BillOfQuantities.Of(document);
        Assert.Equal("Excavation; foundation excavation (pad foundations), not exceeding 2m deep; obstructions in the ground: existing strip foundation",
            Item(bill, "5.6.2.1", "obstructions").Description);
        Assert.Equal(1, Item(bill, "5.6.2.1", "obstructions").Quantity);
        var clear = Items(bill).Single(item => item.Rule == "5.6.2.1" && !item.Description.Contains("obstructions", StringComparison.Ordinal));
        Assert.Equal("Excavation; foundation excavation (pad foundations), not exceeding 2m deep", clear.Description);

        // A manhole kept in the house - 1,200 x 675, its cover at the level - and the floor laid new over it: the floor's dig, 250 down, meets it.
        Put(document, "Manhole - 1200 x 675 Precast", 5000, 4000);
        document.All<Floor>().Single().PhaseCreated = DesignPhase.New;
        bill = BillOfQuantities.Of(document);
        Assert.Equal("Excavation; bulk excavation to reduce levels under the building, not exceeding 2m deep; obstructions in the ground: existing manhole", Item(bill, "5.6.1.1").Description);
    }

    [Fact]
    public void ANewPadUnderAFloorKeptIsDugFromTheFloorsUndersideAndItsOpeningCut()
    {
        // A new column in the middle of the house on a 1,200 square pad 1,000 down, under the floor kept - 250 thick. With 150 of topsoil
        // set: none stripped under the floor; the pit dug from the floor's underside, 1.2 x 1.2 x 0.75 = 1.08 m³; its opening cut in the floor.
        var document = Existing();
        document.ProjectInformation.TopsoilDepth = 150;
        var (ground, first) = (document.Levels[0], document.Levels[1]);
        var column = new Column { TypeId = document.TypesOf<ColumnType>().First(type => type.Structural).Id, LevelId = ground.Id, TopLevelId = first.Id, Location = new Point2D(5000, 4000), Structural = true };
        document.Add(column);
        var padType = new FootingType("Pad 1200", FootingKind.Pad) { Width = 1200, Length = 1200, Thickness = 400 };
        document.AddType(padType);
        var pad = new PadFooting { ColumnId = column.Id, LevelId = ground.Id, TypeId = padType.Id, Depth = 1000 };
        document.Add(pad);

        var dig = Excavations.For(document, pad)!;
        Assert.Equal(1.08, dig.Volume / 1e9, 6);
        Assert.Equal(1.44, dig.ThroughArea / 1e6, 6);
        Assert.Same(document.All<Floor>().Single(), dig.Through);
        Assert.Equal(0, dig.Stripped);

        var bill = BillOfQuantities.Of(document);
        Assert.Equal("Excavation, starting at the underside of the existing floor; foundation excavation (pad foundations), not exceeding 2m deep", Item(bill, "5.6.2.1").Description);
        Assert.Equal(1, Item(bill, "5.6.2.1").Quantity);
        Assert.Equal("Cutting or forming openings; 1200 x 1200mm; in existing floor, Floor - Screed on Slab 250mm, 250mm thick; for a new pad foundation", Item(bill, "4.3").Description);
        Assert.Equal((1.0, "nr"), (Item(bill, "4.3").Quantity, Item(bill, "4.3").Unit));
        Assert.DoesNotContain(Items(bill), item => item.Rule.StartsWith("5.5.2", StringComparison.Ordinal));
    }

    [Fact]
    public void PartsOfTheBuildingTakenDownAreOneItemDescribedToTheirLowestLevel()
    {
        // The south wall taken down, 10 m x 2.5 m, and its strip, to its underside 1,000 down; the rest kept.
        var document = Existing();
        var south = WallAt(document, 0, 0);
        var strip = document.All<WallFooting>().Single(footing => footing.WallId == south.Id);
        south.PhaseDemolished = DesignPhase.New;
        strip.PhaseDemolished = DesignPhase.New;
        Assert.Equal(25, south.GetArea(document) / 1e6, 6);

        var bill = BillOfQuantities.Of(document);
        var item = Item(bill, "3.1.3");
        Assert.Equal("Demolitions; parts of structures: walls - Block 200 25 m2; strip foundations - Strip 600 10 m; lowest level -1.00m, the underside of the strip foundation", item.Description);
        Assert.Equal((1.0, "item"), (item.Quantity, item.Unit));
        Assert.Equal(new[] { south.Id, strip.Id }.OrderBy(id => id), item.From.OrderBy(id => id));
        Assert.Contains(bill.NotMeasured, said => said.StartsWith("Demolitions: temporary support of the parts of the building kept (3.2.1)", StringComparison.Ordinal));

        // Nothing of it measured as new work, nor dug for.
        Assert.Equal(new[] { 3 }, bill.Sections.Select(section => section.Number));
    }

    [Fact]
    public void AllOfTheBuildingTakenDownIsAllStructuresItsFittingsWithIt()
    {
        // Every wall, the floor and the strips: the walls 2 x 10 + 2 x 8 m long, 2.5 m high; the strips under them as long; the floor 10 x 8.
        var document = Existing();
        var wc = Put(document, "WC - Close Coupled", 2000, 2000);
        foreach (var element in document.Elements.Where(element => element is Wall or Floor or Component || Footings.IsFoundation(element))) element.PhaseDemolished = DesignPhase.New;
        Assert.Equal(90, document.All<Wall>().Sum(wall => wall.GetArea(document)) / 1e6, 6);

        var bill = BillOfQuantities.Of(document);
        var item = Item(bill, "3.1.1");
        Assert.Equal("Demolitions; all structures: walls - Block 200 90 m2; floors - Floor - Screed on Slab 250mm 80 m2; strip foundations - Strip 600 36 m; lowest level -1.00m, the underside of the strip foundation",
            item.Description);
        Assert.Equal(9, item.From.Count);
        Assert.Equal(1, item.Quantity);

        // The WC goes with it: no alterations, and no support for what is not kept.
        Assert.Equal(new[] { 3 }, bill.Sections.Select(section => section.Number));
        Assert.DoesNotContain(Items(bill), each => each.From.Contains(wc.Id));
        Assert.DoesNotContain(bill.NotMeasured, said => said.StartsWith("Demolitions:", StringComparison.Ordinal));
    }

    [Fact]
    public void OpeningsAreCutInWallsKeptAndFilledInWhereTheirDoorsAndWindowsComeOut()
    {
        var document = Existing();
        var ground = document.Levels[0].Id;
        var wide = document.TypesOf<DoorType>().First(each => each.Width == 900);
        var narrow = document.TypesOf<DoorType>().Where(each => each.Width < 900).OrderByDescending(each => each.Width).First();
        var window = document.TypesOf<WindowType>().OrderBy(each => each.Width * each.Height).First();
        var (south, east, north, west) = (WallAt(document, 0, 0), WallAt(document, 10000, 0), WallAt(document, 10000, 8000), WallAt(document, 0, 8000));

        // A new door in the south wall: its opening cut. A window taken out of the north wall: its opening filled.
        var cut = new Door { TypeId = wide.Id, LevelId = ground, HostWallId = south.Id, DistanceAlongWall = 2000 };
        document.Add(cut);
        var gone = new CoreWindow { TypeId = window.Id, LevelId = ground, HostWallId = north.Id, DistanceAlongWall = 5000, SillHeight = 900, PhaseCreated = DesignPhase.Existing, PhaseDemolished = DesignPhase.New };
        document.Add(gone);

        // In the east wall a narrower door taken out for the 900 in its place: the old one removed, its opening made bigger.
        var old = new Door { TypeId = narrow.Id, LevelId = ground, HostWallId = east.Id, DistanceAlongWall = 4000, PhaseCreated = DesignPhase.Existing, PhaseDemolished = DesignPhase.New };
        var replacement = new Door { TypeId = wide.Id, LevelId = ground, HostWallId = east.Id, DistanceAlongWall = 4000 };
        document.Add(old);
        document.Add(replacement);

        // A window kept in the west wall: nothing.
        var kept = new CoreWindow { TypeId = window.Id, LevelId = ground, HostWallId = west.Id, DistanceAlongWall = 4000, SillHeight = 900, PhaseCreated = DesignPhase.Existing };
        document.Add(kept);

        var bill = BillOfQuantities.Of(document);
        var wall = "in existing Block 200, 200mm thick";
        var opened = Items(bill).Single(item => item.Rule == "4.3" && !item.Description.Contains("enlarging", StringComparison.Ordinal));
        Assert.Equal($"Cutting or forming openings; {Mm(wide.Width)} x {Mm(wide.Height)}mm; {wall}; for a new door", opened.Description);
        Assert.Equal(new[] { cut.Id }, opened.From);
        Assert.Equal($"Cutting or forming openings; enlarging an opening of {Mm(narrow.Width)} x {Mm(narrow.Height)}mm to {Mm(wide.Width)} x {Mm(wide.Height)}mm; {wall}; for a new door",
            Item(bill, "4.3", "enlarging").Description);
        Assert.Equal($"Removing; fittings and fixtures; door and frame, {Mm(narrow.Width)} x {Mm(narrow.Height)}mm, for a new door in its opening", Item(bill, "4.2.1").Description);
        Assert.Equal(new[] { old.Id }, Item(bill, "4.2.1").From);
        Assert.Equal($"Filling in openings; {Mm(window.Width)} x {Mm(window.Height)}mm, where a window is taken out; {wall}; new work to match the existing", Item(bill, "4.6").Description);
        Assert.Equal(new[] { gone.Id }, Item(bill, "4.6").From);

        // The two new doors are door sets; no window is.
        Assert.Equal(2, Item(bill, "24.1.1.1").Quantity);
        Assert.DoesNotContain(Items(bill), item => item.Rule == "23.1.1" || item.From.Contains(kept.Id));
        Assert.Equal(new[] { 4, 24 }, bill.Sections.Select(section => section.Number));
    }

    [Fact]
    public void WhatIsTakenOutOfTheBuildingKeptIsRemovedAndANewRunJoinedToAnOldOneHasItsFittingMeasured()
    {
        var document = Existing();
        var ground = document.Levels[0].Id;
        var wc = Put(document, "WC - Close Coupled", 2000, 2000);
        var light = Put(document, "Downlight - Recessed", 5000, 4000);
        var desk = Put(document, "Desk - 1500 x 750", 7000, 6000);
        var keptWc = Put(document, "WC - Close Coupled", 3000, 2000);
        var ceiling = new Ceiling { LevelId = ground, TypeId = document.TypesOf<CeilingType>().First().Id, HeightOffset = 2400, PhaseCreated = DesignPhase.Existing };
        ceiling.SetBoundary(new[] { new Point2D(0, 0), new Point2D(10000, 0), new Point2D(10000, 8000), new Point2D(0, 8000) });
        document.Add(ceiling);
        Pipe Lay(Point3D from, Point3D to, DesignPhase phase)
        {
            var pipe = new Pipe
            {
                TypeId = document.TypesOf<PipeType>().First(type => type.Material == PipeMaterial.Copper).Id, LevelId = ground, Start = new Point2D(from.X, from.Y), End = new Point2D(to.X, to.Y),
                StartOffset = from.Z, EndOffset = to.Z, Diameter = 22, Kind = SystemKind.ColdWater, PhaseCreated = phase
            };
            document.Add(pipe);
            return pipe;
        }

        // 3 m of cold water taken out; a run kept, and a new one round the corner from it.
        var gonePipe = Lay(new Point3D(0, 1000, 2300), new Point3D(3000, 1000, 2300), DesignPhase.Existing);
        var keptPipe = Lay(new Point3D(0, 3000, 2300), new Point3D(1000, 3000, 2300), DesignPhase.Existing);
        var newPipe = Lay(new Point3D(1000, 3000, 2300), new Point3D(1000, 5000, 2300), DesignPhase.New);
        var duct = new Duct
        {
            TypeId = document.TypesOf<DuctType>().First(type => type.Shape == DuctShape.Round).Id, LevelId = ground, Start = new Point2D(0, 6000), End = new Point2D(4000, 6000),
            StartOffset = 2300, EndOffset = 2300, Width = 200, Height = 200, Kind = SystemKind.SupplyAir, PhaseCreated = DesignPhase.Existing
        };
        document.Add(duct);
        foreach (var element in new Element[] { wc, light, desk, ceiling, gonePipe, duct }) element.PhaseDemolished = DesignPhase.New;

        var bill = BillOfQuantities.Of(document);
        var pipeType = document.FindType<PipeType>(gonePipe.TypeId)!;
        Assert.Equal("Removing; plumbing items or installations; WC - Close Coupled", Item(bill, "4.2.2", "WC").Description);
        Assert.Equal((1.0, "nr"), (Item(bill, "4.2.2", "WC").Quantity, Item(bill, "4.2.2", "WC").Unit));
        Assert.Equal(new[] { wc.Id }, Item(bill, "4.2.2", "WC").From);
        Assert.Equal($"Removing; plumbing items or installations; cold water pipework, {pipeType.Name}, {gonePipe.SizeName(pipeType).Split(" x ")[0]}mm", Item(bill, "4.2.2", "pipework").Description);
        Assert.Equal((3.0, "m"), (Item(bill, "4.2.2", "pipework").Quantity, Item(bill, "4.2.2", "pipework").Unit));
        Assert.Equal("Removing; electrical items or installations; Downlight - Recessed", Item(bill, "4.2.3").Description);
        Assert.Equal("Removing; fittings and fixtures; Desk - 1500 x 750", Item(bill, "4.2.1").Description);
        Assert.Equal($"Removing; finishes; ceilings, {document.TypesOf<CeilingType>().First().Name}", Item(bill, "4.2.4").Description);
        Assert.Equal((80.0, "m2"), (Item(bill, "4.2.4").Quantity, Item(bill, "4.2.4").Unit));
        Assert.Contains(bill.NotMeasured, said => said.StartsWith("Removing ductwork: NRM2 4.2 has no item for ventilation", StringComparison.Ordinal));

        // The WC kept is not measured; the new run is, 2 m, and the bend joining it to the run kept, from it.
        Assert.DoesNotContain(Items(bill), item => item.From.Contains(keptWc.Id) || item.From.Contains(keptPipe.Id));
        Assert.Equal(2, Item(bill, "38.3.1").Quantity);
        Assert.Equal(new[] { newPipe.Id }, Item(bill, "38.4.1").From);

        // Both runs kept: the bend is not this work's.
        newPipe.PhaseCreated = DesignPhase.Existing;
        Assert.DoesNotContain(Items(BillOfQuantities.Of(document)), item => item.Rule.StartsWith("38.", StringComparison.Ordinal));
    }
}
