using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>Excavating and filling, NRM2 work section 5 (round 252): what is dug for the building and what goes back, from the ground as it was.</summary>
public class ExcavationTests
{
    private static BillItem Item(Bill bill, string rule, string? containing = null) =>
        bill.Sections.SelectMany(section => section.Items).Single(item => item.Rule == rule && (containing is null || item.Description.Contains(containing, StringComparison.Ordinal)));

    private static IReadOnlyList<BillItem> Earthworks(Bill bill) => bill.Sections.Where(section => section.Number == 5).SelectMany(section => section.Items).ToList();

    /// <summary>
    /// A house 10 x 8 m on the walls' middle lines: four 200 block walls on 600 x 225 strip footings with their undersides 1,000 below the
    /// level - each run on 300 past its wall's ends into the corners - and a 250 ground floor over the walls' middle lines.
    /// </summary>
    internal static BimDocument House(string? floorType = null)
    {
        var document = BimDocument.CreateDefault();
        var ground = document.Levels[0];
        var block = document.Materials.First(material => material.Name == "Concrete Block");
        var type = new WallType("Block 200", new CompoundStructure(new MaterialLayer(LayerFunction.Structure, block.Id, 200))) { Function = WallFunction.Exterior };
        document.AddType(type);
        var corners = new[] { new Point2D(0, 0), new Point2D(10000, 0), new Point2D(10000, 8000), new Point2D(0, 8000) };
        var walls = Enumerable.Range(0, 4).Select(i => new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = type.Id, LevelId = ground.Id, UnconnectedHeight = 2500, StructuralUsage = StructuralUsage.Bearing }).ToList();
        foreach (var wall in walls) document.Add(wall);
        var strip = new FootingType("Strip 600", FootingKind.Strip) { Width = 600, Thickness = 225 };
        document.AddType(strip);
        foreach (var wall in walls) document.Add(new WallFooting { WallId = wall.Id, LevelId = ground.Id, TypeId = strip.Id, Depth = 1000 });
        var floor = new Floor { TypeId = document.TypesOf<FloorType>().First(each => each.Name == (floorType ?? "Floor - Screed on Slab 250mm")).Id, LevelId = ground.Id };
        floor.SetBoundary(corners);
        document.Add(floor);
        return document;
    }

    [Fact]
    public void AHouseOnNoGroundIsDugFromItsLevelItsTopsoilFirst()
    {
        var document = House();
        document.ProjectInformation.TopsoilDepth = 150;
        var works = Excavations.Of(document);

        // The footings' ring: 10,600 x 8,600 outside, 9,400 x 7,400 inside - 21.6 m², 10.44 of it under the floor, where the floor is dug to its
        // underside, 250 down; 11.16 outside, where only the topsoil is off, 150 down. To their undersides, 1,000 down: 10.44 x 0.75 + 11.16 x 0.85.
        Assert.False(works.GroundModelled);
        Assert.Equal(10.44 * 0.75 + 11.16 * 0.85, works.Foundations.Sum(dig => dig.Volume) / 1e9, 6);
        Assert.Equal(850, works.Foundations.Max(dig => dig.Deepest), 6);

        // The walls' masonry on them, 200 wide, run on into the corners: 7.2 m² of the ring. Round it, up from the footings' top, 775 down: 525 inside, 625 outside.
        Assert.Equal((10.44 - 3.56) * 0.525 + (11.16 - 3.64) * 0.625, works.Backfill / 1e9, 6);

        // The floor dug from the topsoil's underside to its own: 80 m² x 100.
        Assert.Equal(8.0, works.Beds.Single().Volume / 1e9, 6);
        Assert.Equal(80 + 11.16, works.TopsoilArea / 1e6, 6);

        // The trench faces: 38.4 m round the outside 850 high, 33.6 m round the inside 750 high.
        Assert.Equal(38.4 * 0.85 + 33.6 * 0.75, works.Foundations.Sum(dig => dig.Faces) / 1e6, 6);

        var bill = BillOfQuantities.Of(document);
        Assert.Equal(91, Item(bill, "5.5.2.1").Quantity);
        Assert.Equal("Site preparation; remove topsoil, average depth 150mm; to temporary spoil heaps on site", Item(bill, "5.5.2.1").Description);
        Assert.Equal(14, Item(bill, "5.10.1.1").Quantity);
        Assert.Equal(8, Item(bill, "5.6.1.1").Quantity);
        Assert.Equal("Excavation, starting at stripped level, 150mm below original ground level; bulk excavation to reduce levels under the building, not exceeding 2m deep", Item(bill, "5.6.1.1").Description);
        Assert.Equal(17, Item(bill, "5.6.2.1").Quantity);
        Assert.Equal("Excavation, starting at stripped level, 150mm below original ground level; foundation excavation (strip foundations), not exceeding 2m deep", Item(bill, "5.6.2.1").Description);
        Assert.Equal(4, Item(bill, "5.6.2.1").From.Count);
        Assert.Equal(58, Item(bill, "5.8.1.1.3").Quantity);
        Assert.Equal("Support to faces of excavation; maximum depth not exceeding 1m; to foundation excavations (strip foundations); distance between opposing faces less than 2m", Item(bill, "5.8.1.1.3").Description);

        // Backfilled over 500 deep: by volume, from what was dug; the rest - 25.3 - 8.3 = 17.0 m³ - off site. The topsoil spread back outside, round the walls.
        Assert.Equal(8, Item(bill, "5.11.2.1").Quantity);
        Assert.Equal(17, Item(bill, "5.9.2").Quantity);
        Assert.Equal(8, Item(bill, "5.11.1.1", "topsoil").Quantity);
        Assert.Contains(bill.NotMeasured, said => said.StartsWith("Excavation: no ground is modelled", StringComparison.Ordinal));

        // No groundwater found: nothing extra over for it.
        Assert.DoesNotContain(Earthworks(bill), item => item.Rule is "5.7.1.3" or "5.9.1.1");
    }

    [Fact]
    public void WhatIsDugBelowTheGroundwaterIsExtraOverAndItsWaterTakenAway()
    {
        // The groundwater 600 down: the trenches' bottom 400 of 21.6 m² is below it; the floor's dig, to 250, is not.
        var document = House();
        document.ProjectInformation.GroundwaterDepth = 600;
        var works = Excavations.Of(document);
        Assert.Equal(21.6 * 0.4, works.BelowWater / 1e9, 6);
        var bill = BillOfQuantities.Of(document);
        Assert.Equal(9, Item(bill, "5.7.1.3").Quantity);
        Assert.Equal("Extra over all types of excavation irrespective of depth; excavating below groundwater level", Item(bill, "5.7.1.3").Description);
        Assert.Equal("Disposal; groundwater; 600mm below original ground level", Item(bill, "5.9.1.1").Description);
        Assert.Equal("item", Item(bill, "5.9.1.1").Unit);

        // With no topsoil, the floor's dig starts at the ground as it was, said as nothing: 80 m² x 250.
        Assert.Equal("Excavation; bulk excavation to reduce levels under the building, not exceeding 2m deep", Item(bill, "5.6.1.1").Description);
        Assert.Equal(20, Item(bill, "5.6.1.1").Quantity);
    }

    [Fact]
    public void GroundBelowTheFloorIsMadeUpUnderItAndTheShallowBackfillIsByArea()
    {
        // The ground surveyed level 300 below the floor's level; the topsoil, 150, off it: 450 down. The floor's underside 250 down: 200 made
        // up under it, brought in. The trenches dug from 450 down to 1,000 - 550 x 21.6 m² - and backfilled 325 over the footings' tops. (Stepped,
        // the footings would rise to 450 under the lower ground, as the rules let them: kept at their depth here.)
        var document = House();
        foreach (var footing in document.All<WallFooting>()) footing.Stepped = false;
        document.ProjectInformation.TopsoilDepth = 150;
        var surface = new Toposurface { LevelId = document.Levels[0].Id };
        surface.SetPoints(new[] { new Point3D(-6000, -6000, -300), new Point3D(16000, -6000, -300), new Point3D(16000, 14000, -300), new Point3D(-6000, 14000, -300) });
        document.Add(surface);

        var works = Excavations.Of(document);
        Assert.True(works.GroundModelled);
        Assert.Equal(0, works.Beds.Single().Volume, 6);
        Assert.Equal(80 * 0.2, works.FillUnder / 1e9, 6);
        Assert.Equal(21.6 * 0.55, works.Foundations.Sum(dig => dig.Volume) / 1e9, 6);
        Assert.Equal(14.4 * 0.325, works.Backfill / 1e9, 6);
        Assert.All(works.Foundations, dig => Assert.False(dig.FromReduced));
        Assert.Empty(works.Open.Where(dig => dig.Cut > 0 || dig.Fill > 0));

        var bill = BillOfQuantities.Of(document);
        Assert.Equal(16, Item(bill, "5.12.2.1.1", "under ground floors").Quantity);
        Assert.Equal("Imported filling; beds and voids over 50mm but not exceeding 500mm thick; level; to make up levels under ground floors", Item(bill, "5.12.2.1.1", "under ground floors").Description);
        Assert.Equal(14, Item(bill, "5.11.1.1", "backfilling").Quantity);
        Assert.Contains("average 330mm finished thickness", Item(bill, "5.11.1.1", "backfilling").Description);
        Assert.Equal(7, Item(bill, "5.9.2").Quantity);
        Assert.DoesNotContain(bill.NotMeasured, said => said.StartsWith("Excavation:", StringComparison.Ordinal));
    }

    [Fact]
    public void WhereTheFloorIsDugDeeperThanTheGroundTheTrenchesUnderItStartAtReducedLevel()
    {
        // No ground modelled, so the level is the ground; the floor's underside 250 down, so under it the trenches start there. The outer walls'
        // footings are half under the floor and half outside, and start at the ground; an inner wall's, 8,000 of its 8,600 under the floor, at reduced level.
        var document = House();
        var ground = document.Levels[0];
        var type = document.TypesOf<WallType>().Single(each => each.Name == "Block 200");
        var inner = new Wall { Start = new Point2D(5000, 0), End = new Point2D(5000, 8000), TypeId = type.Id, LevelId = ground.Id, UnconnectedHeight = 2500, StructuralUsage = StructuralUsage.Bearing };
        document.Add(inner);
        var strip = document.TypesOf<FootingType>().Single(each => each.Name == "Strip 600");
        var footing = new WallFooting { WallId = inner.Id, LevelId = ground.Id, TypeId = strip.Id, Depth = 1000 };
        document.Add(footing);

        var works = Excavations.Of(document);
        Assert.True(works.Foundations.Single(dig => ReferenceEquals(dig.Foundation, footing)).FromReduced);
        var bill = BillOfQuantities.Of(document);
        Assert.Contains(Earthworks(bill), item => item.Description == "Excavation, starting at reduced level; foundation excavation (strip foundations), not exceeding 2m deep");
    }

    [Fact]
    public void ARaftIsDugToItsSlabAndDeeperAtItsEdgeAndAPilesTopIsCutOff()
    {
        // A raft 10 x 8 m, 200 thick, its edge 450 wide taken 600 down, its top at the level - no ground modelled, so the level is the ground.
        // 80 m² x 0.2, and the edge's ring, 80 - 9.1 x 7.1 = 15.39 m², 400 deeper. Faces: round the outside 36 m x 600; round the edge's inside,
        // 32.4 m x 400, the step down from the slab's underside.
        var document = BimDocument.CreateDefault();
        var ground = document.Levels[0];
        var raft = new RaftFoundation { LevelId = ground.Id, Thickness = 200, EdgeWidth = 450, EdgeDepth = 600, ThickenUnderWalls = false };
        raft.SetOutline(new[] { new Point2D(0, 0), new Point2D(10000, 0), new Point2D(10000, 8000), new Point2D(0, 8000) });
        document.Add(raft);
        document.Add(new Pile { LevelId = ground.Id, Location = new Point2D(20000, 0), Diameter = 300, Length = 3000 });
        document.Add(new Pile { LevelId = ground.Id, Location = new Point2D(22000, 0), Diameter = 300, Length = 3000 });

        var dig = Excavations.Of(document).Foundations.Single();
        Assert.Equal(80 * 0.2 + 15.39 * 0.4, dig.Volume / 1e9, 6);
        Assert.Equal(0, dig.Backfill, 6);
        Assert.Equal(36 * 0.6 + 32.4 * 0.4, dig.Faces / 1e6, 6);
        Assert.Equal(450, dig.Opposing);

        var bill = BillOfQuantities.Of(document);
        Assert.Equal(22, Item(bill, "5.6.2.1").Quantity);
        Assert.Equal("Excavation; foundation excavation (raft foundations), not exceeding 2m deep", Item(bill, "5.6.2.1").Description);
        Assert.Equal(2, Item(bill, "5.20.1").Quantity);
        Assert.Equal("Cutting off tops of piles; 300mm diameter", Item(bill, "5.20.1").Description);

        // What is dug for it, in its Properties.
        Assert.Equal(dig.Volume, (double)raft.GetInstanceParameters(document).Single(parameter => parameter.Name == "Excavation").Value!, 3);
    }

    [Fact]
    public void AGroundFloorsHardcoreAndMembraneAreBilledAsFillingAndItsDigGoesUnderThem()
    {
        // The floor laid on 150 of hardcore with a polythene damp-proof membrane over it: 400 deep overall, so its dig is 80 m² x 400.
        var document = BimDocument.CreateDefault();
        var concrete = document.Materials.First(material => material.Name.Contains("Concrete", StringComparison.OrdinalIgnoreCase) && !material.Name.Contains("Block", StringComparison.OrdinalIgnoreCase));
        var hardcore = new Material("Hardcore");
        var polythene = new Material("Polythene DPM, 1200 gauge");
        document.AddMaterial(hardcore);
        document.AddMaterial(polythene);
        var type = new FloorType("Ground Floor - Slab on Hardcore", new CompoundStructure(
            new MaterialLayer(LayerFunction.Structure, concrete.Id, 150),
            new MaterialLayer(LayerFunction.Membrane, polythene.Id, 0),
            new MaterialLayer(LayerFunction.Substrate, hardcore.Id, 250)));
        document.AddType(type);
        var floor = new Floor { TypeId = type.Id, LevelId = document.Levels[0].Id };
        floor.SetBoundary(new[] { new Point2D(0, 0), new Point2D(10000, 0), new Point2D(10000, 8000), new Point2D(0, 8000) });
        document.Add(floor);

        var bill = BillOfQuantities.Of(document);
        Assert.Equal(20, Item(bill, "5.12.2.1.1", "Hardcore").Quantity);
        Assert.Equal("Imported filling; beds and voids over 50mm but not exceeding 500mm thick, 250mm finished thickness; level; Hardcore, under ground floor slabs", Item(bill, "5.12.2.1.1", "Hardcore").Description);
        Assert.Equal(80, Item(bill, "5.16.2.1").Quantity);
        Assert.Equal("Damp-proof membrane; over 500mm wide, Polythene DPM, 1200 gauge; horizontal", Item(bill, "5.16.2.1").Description);
        Assert.Equal(32, Item(bill, "5.6.1.1").Quantity);
    }

    [Fact]
    public void APadsPierAndAGroundBeamsWallStandInTheirDigAndTheBeamsVoidIsDugToo()
    {
        // A 1,200 square pad 400 thick, its underside 1,000 down under a column - its pier, the column's size and 75 round, standing up from its top,
        // 600 down. A ground beam 450 x 600, its top 150 down, on a 150 void, under a 200 wall 6 m long: run on 225 past each end, 6,450 x 450,
        // dug to 900 down; the wall on it from 150 down.
        var document = BimDocument.CreateDefault();
        var (ground, first) = (document.Levels[0], document.Levels[1]);
        var columnType = document.TypesOf<ColumnType>().First(type => type.Structural);
        var column = new Column { TypeId = columnType.Id, LevelId = ground.Id, TopLevelId = first.Id, Location = new Point2D(20000, 20000), Structural = true };
        document.Add(column);
        var padType = new FootingType("Pad 1200", FootingKind.Pad) { Width = 1200, Length = 1200, Thickness = 400 };
        document.AddType(padType);
        var pad = new PadFooting { ColumnId = column.Id, LevelId = ground.Id, TypeId = padType.Id, Depth = 1000 };
        document.Add(pad);

        var block = document.Materials.First(material => material.Name == "Concrete Block");
        var wallType = new WallType("Block 200", new CompoundStructure(new MaterialLayer(LayerFunction.Structure, block.Id, 200)));
        document.AddType(wallType);
        var wall = new Wall { Start = new Point2D(0, 0), End = new Point2D(6000, 0), TypeId = wallType.Id, LevelId = ground.Id, UnconnectedHeight = 2500 };
        document.Add(wall);
        var beam = new GroundBeam { WallId = wall.Id, LevelId = ground.Id, Width = 450, Depth = 600, TopDepth = 150, Void = 150 };
        document.Add(beam);

        var works = Excavations.Of(document);
        var padDig = works.Foundations.Single(dig => ReferenceEquals(dig.Foundation, pad));
        var (across, along) = Footings.PierSize(document, pad)!.Value;
        Assert.Equal(1.44, padDig.Volume / 1e9, 6);
        Assert.Equal((1.44 - across * along / 1e6) * 0.6, padDig.Backfill / 1e9, 6);
        Assert.Equal(4.8, padDig.Faces / 1e6, 6);
        Assert.Equal("pad foundations", padDig.Kind);

        var beamDig = works.Foundations.Single(dig => ReferenceEquals(dig.Foundation, beam));
        Assert.Equal(6.45 * 0.45 * 0.9, beamDig.Volume / 1e9, 6);
        Assert.Equal((6.45 * 0.45 - 6.0 * 0.2) * 0.15, beamDig.Backfill / 1e9, 6);
        Assert.Equal(2 * (6.45 + 0.45) * 0.9, beamDig.Faces / 1e6, 6);
        Assert.Equal(450, beamDig.Opposing);

        // Each foundation's dig in its Properties, as the bill has it.
        Assert.Equal(beamDig.Volume, (double)beam.GetInstanceParameters(document).Single(parameter => parameter.Name == "Excavation").Value!, 3);
        Assert.Equal(padDig.Backfill, (double)pad.GetInstanceParameters(document).Single(parameter => parameter.Name == "Backfill").Value!, 3);
    }

    [Fact]
    public void ABasementIsDugInBulkItsFacesSupportedAndAllOfItTakenAway()
    {
        // The ground level with the ground floor's level; a basement 3 m below it, its 250 floor 8 x 6 m: 48 m² x 3.25 m, its 28 m round
        // supported 3.25 m high, 6 m apart at the least. Nothing goes back: all of it off site.
        var document = BimDocument.CreateDefault();
        var ground = document.Levels[0];
        var basement = new Level { Name = "Basement", Elevation = ground.Elevation - 3000 };
        document.AddLevel(basement);
        var surface = new Toposurface { LevelId = ground.Id };
        surface.SetPoints(new[] { new Point3D(-10000, -10000, 0), new Point3D(20000, -10000, 0), new Point3D(20000, 20000, 0), new Point3D(-10000, 20000, 0) });
        document.Add(surface);
        var floor = new Floor { TypeId = document.TypesOf<FloorType>().First(each => each.Name == "Floor - Screed on Slab 250mm").Id, LevelId = basement.Id };
        floor.SetBoundary(new[] { new Point2D(0, 0), new Point2D(8000, 0), new Point2D(8000, 6000), new Point2D(0, 6000) });
        document.Add(floor);

        var bed = Excavations.Of(document).Beds.Single();
        Assert.True(bed.Basement);
        Assert.Equal(48 * 3.25, bed.Volume / 1e9, 6);
        Assert.Equal(28 * 3.25, bed.Faces / 1e6, 6);

        var bill = BillOfQuantities.Of(document);
        Assert.Equal(156, Item(bill, "5.6.1.2").Quantity);
        Assert.Equal("Excavation; bulk excavation to form basements, over 2m not exceeding 4m deep", Item(bill, "5.6.1.2").Description);
        Assert.Equal(91, Item(bill, "5.8.1.1.5").Quantity);
        Assert.Equal("Support to faces of excavation; maximum depth over 3m not exceeding 4m; to bulk excavation to form basements; distance between opposing faces over 4m", Item(bill, "5.8.1.1.5").Description);
        Assert.Equal(156, Item(bill, "5.9.2").Quantity);
    }

    [Fact]
    public void ABasementIsDugOutToItsWallsFootingsAndTheirTrenchesStartAtItsFormation()
    {
        // The same basement walled round on its floor's edges, 250 thick, on 600 x 225 footings 600 below its level. Its dig reaches the
        // footings' outer edges, 300 out: 8,600 x 6,600 x 3.25 m, faced all round. The trenches dug from its formation, 3,250 down, to 3,600:
        // the footings' ring, 8,600 x 6,600 less 7,400 x 5,400 = 16.8 m², 350 deep - backfilled 125 deep over the footings either side of the
        // walls, 16.8 - 7.0 m². Above them, outside the walls' faces, 8,250 x 6,250, the ground filled back up to the formation: 5.1975 m²,
        // 3.25 m deep. What goes off site: 184.47 + 5.88 dug, less 1.225 + 16.89 filled back.
        var document = BimDocument.CreateDefault();
        var ground = document.Levels[0];
        var basement = new Level { Name = "Basement", Elevation = ground.Elevation - 3000 };
        document.AddLevel(basement);
        var surface = new Toposurface { LevelId = ground.Id };
        surface.SetPoints(new[] { new Point3D(-10000, -10000, 0), new Point3D(20000, -10000, 0), new Point3D(20000, 20000, 0), new Point3D(-10000, 20000, 0) });
        document.Add(surface);
        var corners = new[] { new Point2D(0, 0), new Point2D(8000, 0), new Point2D(8000, 6000), new Point2D(0, 6000) };
        var floor = new Floor { TypeId = document.TypesOf<FloorType>().First(each => each.Name == "Floor - Screed on Slab 250mm").Id, LevelId = basement.Id };
        floor.SetBoundary(corners);
        document.Add(floor);
        var block = document.Materials.First(material => material.Name == "Concrete Block");
        var type = new WallType("Block 250", new CompoundStructure(new MaterialLayer(LayerFunction.Structure, block.Id, 250))) { Function = WallFunction.Retaining };
        document.AddType(type);
        var strip = new FootingType("Strip 600", FootingKind.Strip) { Width = 600, Thickness = 225 };
        document.AddType(strip);
        foreach (var i in Enumerable.Range(0, 4))
        {
            var wall = new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = type.Id, LevelId = basement.Id, TopLevelId = ground.Id, StructuralUsage = StructuralUsage.Bearing };
            document.Add(wall);
            document.Add(new WallFooting { WallId = wall.Id, LevelId = basement.Id, TypeId = strip.Id, Depth = 600, Stepped = false });
        }

        var works = Excavations.Of(document);
        var bed = works.Beds.Single();
        Assert.Equal(8.6 * 6.6 * 3.25, bed.Volume / 1e9, 6);
        Assert.Equal(30.4 * 3.25, bed.Faces / 1e6, 6);
        Assert.Equal(16.8 * 0.35, works.Foundations.Sum(dig => dig.Volume) / 1e9, 6);
        Assert.All(works.Foundations, dig => Assert.True(dig.FromReduced));
        Assert.Equal((16.8 - 7.0) * 0.125, works.Foundations.Sum(dig => dig.Backfill) / 1e9, 6);
        Assert.Equal(5.1975, bed.BackfillArea / 1e6, 6);
        Assert.Equal(5.1975 * 3.25, bed.Backfill / 1e9, 6);
        Assert.Equal((30.4 + 25.6) * 0.35, works.Foundations.Sum(dig => dig.Faces) / 1e6, 6);

        var bill = BillOfQuantities.Of(document);
        Assert.Equal(184, Item(bill, "5.6.1.2").Quantity);
        Assert.Equal(6, Item(bill, "5.6.2.1").Quantity);
        Assert.Equal("Excavation, starting at reduced level; foundation excavation (strip foundations), not exceeding 2m deep", Item(bill, "5.6.2.1").Description);
        Assert.Equal(99, Item(bill, "5.8.1.1.5").Quantity);
        Assert.Equal(20, Item(bill, "5.8.1.1.3").Quantity);
        Assert.Equal(17, Item(bill, "5.11.2.1", "backfilling against basement walls").Quantity);
        Assert.Equal(172, Item(bill, "5.9.2").Quantity);

        // With topsoil stripped first, it comes off all the dig, 8,600 x 6,600, and goes back over the backfill.
        document.ProjectInformation.TopsoilDepth = 100;
        bill = BillOfQuantities.Of(document);
        Assert.Equal(57, Item(bill, "5.5.2.1").Quantity);
        Assert.Equal(5, Item(bill, "5.11.1.1", "topsoil from temporary spoil heaps").Quantity);
    }

    [Fact]
    public void GroundCutDownAboutTheBuildingIsStrippedFirstAndItsTopsoilSpreadBack()
    {
        // A site 20 m square that was 500 higher, graded level: 400 m² cut 500 - its topsoil, 150, stripped first and spread back over it, the
        // ground under it cut the same 500 so the finished ground is where it is drawn. All of it off site.
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.TopsoilDepth = 150;
        var surface = new Toposurface { LevelId = document.Levels[0].Id };
        var corners = new[] { new Point2D(0, 0), new Point2D(20000, 0), new Point2D(20000, 20000), new Point2D(0, 20000) };
        surface.SetPoints(corners.Select(corner => new Point3D(corner.X, corner.Y, 0)));
        surface.SetExistingPoints(corners.Select(corner => new Point3D(corner.X, corner.Y, 500)));
        document.Add(surface);

        var open = Excavations.Of(document).Open.Single();
        Assert.Equal(400 * 0.5, open.Cut / 1e9, 6);
        Assert.Equal(400, open.Stripped / 1e6, 6);
        Assert.Equal(400, open.Spread / 1e6, 6);

        var bill = BillOfQuantities.Of(document);
        Assert.Equal(200, Item(bill, "5.6.1.1").Quantity);
        Assert.Equal("Excavation, starting at stripped level, 150mm below original ground level; bulk excavation to reduce levels about the building, not exceeding 2m deep", Item(bill, "5.6.1.1").Description);
        Assert.Equal(400, Item(bill, "5.5.2.1").Quantity);
        Assert.Equal(400, Item(bill, "5.11.1.1", "topsoil").Quantity);
        Assert.Equal(200, Item(bill, "5.9.2").Quantity);

        // The other way - 600 lower, made up - what is made up is brought in, there being nothing dug to make it up with.
        surface.SetExistingPoints(corners.Select(corner => new Point3D(corner.X, corner.Y, -600)));
        bill = BillOfQuantities.Of(document);
        Assert.Equal(240, Item(bill, "5.12.3.1.1").Quantity);
        Assert.Equal("Imported filling; beds and voids exceeding 500mm thick; level; to make up levels about the building", Item(bill, "5.12.3.1.1").Description);
        Assert.DoesNotContain(Earthworks(bill), item => item.Rule == "5.9.2");
    }

    [Fact]
    public void ExcavationIsBandedAsNrm2Has()
    {
        Assert.Equal((1, "not exceeding 2m deep"), Excavations.DepthBand(2000));
        Assert.Equal((2, "over 2m not exceeding 4m deep"), Excavations.DepthBand(2001));
        Assert.Equal((3, "over 4m not exceeding 6m deep"), Excavations.DepthBand(5500));
        Assert.Equal((3, "over 6m not exceeding 8m deep"), Excavations.DepthBand(6500));
        Assert.Equal("maximum depth not exceeding 1m", Excavations.SupportBand(1000));
        Assert.Equal("maximum depth over 2m not exceeding 3m", Excavations.SupportBand(2400));
        Assert.Equal((3, "distance between opposing faces less than 2m"), Excavations.Apart(1999));
        Assert.Equal((4, "distance between opposing faces 2-4m"), Excavations.Apart(4000));
        Assert.Equal((5, "distance between opposing faces over 4m"), Excavations.Apart(4001));
    }

    [Fact]
    public void TheTopsoilAndGroundwaterAreSavedWithTheProject()
    {
        var document = House();
        document.ProjectInformation.TopsoilDepth = 225;
        document.ProjectInformation.GroundwaterDepth = 1800;
        var reopened = ProjectFile.FromJson(ProjectFile.ToJson(document));
        Assert.Equal(225, reopened.ProjectInformation.TopsoilDepth);
        Assert.Equal(1800, reopened.ProjectInformation.GroundwaterDepth);
        Assert.Equal(BillOfQuantities.Of(document).Sections.Single(section => section.Number == 5).Items.Select(item => (item.Rule, item.Quantity)),
            BillOfQuantities.Of(reopened).Sections.Single(section => section.Number == 5).Items.Select(item => (item.Rule, item.Quantity)));
    }
}
