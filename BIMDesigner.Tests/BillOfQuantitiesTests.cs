using System.IO;
using System.IO.Compression;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Infrastructure.Interoperability;
using CoreWindow = BIMDesigner.Core.Architecture.Window;

namespace BIMDesigner.Tests;

/// <summary>The bill of quantities by NRM2 (round 188): items by their tabulated rules, quantities rounded as 3.2.1 asks, voids deducted as each work section has it.</summary>
public class BillOfQuantitiesTests
{
    private static BillItem Item(Bill bill, string rule, string? containing = null) =>
        bill.Sections.SelectMany(section => section.Items).Single(item => item.Rule == rule && (containing is null || item.Description.Contains(containing, StringComparison.Ordinal)));

    [Fact]
    public void QuantitiesAreWholeUnitsOneAtLeastAndTonnesToTwoPlaces()
    {
        Assert.Equal(23, BillOfQuantities.Rounded(23.11, "m2"));
        Assert.Equal(24, BillOfQuantities.Rounded(23.5, "m2"));
        Assert.Equal(1, BillOfQuantities.Rounded(0.3, "m3"));
        Assert.Equal(0.35, BillOfQuantities.Rounded(0.3451, "t"));
        Assert.Equal(0.01, BillOfQuantities.Rounded(0.002, "t"));
        Assert.Equal((1230.0, 1240.0, 1230.0), (BillOfQuantities.Nearest10(1234), BillOfQuantities.Nearest10(1235), BillOfQuantities.Nearest10(1225 + 4.9)));
    }

    [Fact]
    public void ACavityWallIsBilledSkinBySkinItsCavityAndFinishesDeductingVoidsAsEachSectionHasThem()
    {
        var document = BimDocument.CreateDefault();
        var ground = document.Levels[0].Id;
        var type = document.TypesOf<WallType>().First(each => each.Name == "Exterior - Brick on Block 330mm");
        var wall = new Wall { Start = new Point2D(0, 0), End = new Point2D(10000, 0), TypeId = type.Id, LevelId = ground, UnconnectedHeight = 2500 };
        document.Add(wall);
        var doorType = document.TypesOf<DoorType>().First(each => each.Width == 900);
        document.Add(new Door { TypeId = doorType.Id, LevelId = ground, HostWallId = wall.Id, DistanceAlongWall = 2000 });
        var small = document.TypesOf<WindowType>().OrderBy(each => each.Width * each.Height).First();
        document.Add(new CoreWindow { TypeId = small.Id, LevelId = ground, HostWallId = wall.Id, DistanceAlongWall = 6000, SillHeight = 1200 });

        var bill = BillOfQuantities.Of(document);
        var gross = wall.GetArea(document) / 1e6;
        var door = doorType.Width * doorType.Height / 1e6;
        var window = small.Width * small.Height / 1e6;

        // Masonry: voids over 0.50 m² deducted - the door, and the window too where it is larger.
        var masonry = gross - door - (window > 0.5 ? window : 0);
        Assert.Equal(BillOfQuantities.Rounded(masonry, "m2"), Item(bill, "14.1.1.1").Quantity);
        Assert.Contains("Walls, 100mm thick; brickwork in Brick, Common; skins of hollow walls", Item(bill, "14.1.1.1").Description);
        Assert.Equal(BillOfQuantities.Rounded(masonry, "m2"), Item(bill, "14.1.2.1").Quantity);
        Assert.Equal("Forming cavity; 75mm wide; with wall ties", Item(bill, "14.14.1").Description);
        Assert.Equal("Cavity insulation; Rigid Insulation, 50mm thick", Item(bill, "14.15.1").Description);

        // The plaster inside: voids over 1 m² deducted.
        var plaster = Item(bill, "28.7.2");
        Assert.Equal(BillOfQuantities.Rounded(gross - (door > 1 ? door : 0) - (window > 1 ? window : 0), "m2"), plaster.Quantity);
        Assert.Contains("Cement Plaster, 15mm", plaster.Description);
        Assert.Contains("internal face", plaster.Description);

        // The door set and the window, numbered.
        Assert.Contains($"structural opening {doorType.Width:0} x {doorType.Height:0}mm; background: masonry", Item(bill, "24.1.1.1").Description);
        Assert.Equal((1.0, "nr"), (Item(bill, "24.1.1.1").Quantity, Item(bill, "24.1.1.1").Unit));
        Assert.Equal(1, Item(bill, "23.1.1").Quantity);
        Assert.Contains(wall.Id, Item(bill, "14.1.1.1").From);
    }

    [Fact]
    public void AGroundSlabIsConcretePouredOnEarthWithItsEdgesItsInsulationAndItsScreed()
    {
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<FloorType>().First(each => each.Name == "Floor - Screed on Slab 250mm");
        var floor = new Floor { TypeId = type.Id, LevelId = document.Levels.OrderBy(level => level.Elevation).First().Id };
        floor.SetBoundary(new[] { new Point2D(0, 0), new Point2D(5000, 0), new Point2D(5000, 4000), new Point2D(0, 4000) });
        document.Add(floor);

        // 5 x 4 = 20 m²: its 100 of concrete 2 m³, its edges 18 m, its 100 of insulation and its 50 of screed 20 m² each.
        var bill = BillOfQuantities.Of(document);
        Assert.Equal((2.0, "m3"), (Item(bill, "11.2.1.2.1").Quantity, Item(bill, "11.2.1.2.1").Unit));
        Assert.Contains("poured on or against earth or unblinded hardcore", Item(bill, "11.2.1.2.1").Description);
        Assert.Equal((18.0, "m"), (Item(bill, "11.15.1").Quantity, Item(bill, "11.15.1").Unit));
        Assert.Equal(20, Item(bill, "31.1.1.1.1").Quantity);
        Assert.Equal(20, Item(bill, "28.1.2.1").Quantity);
        Assert.DoesNotContain(bill.Sections.SelectMany(section => section.Items), item => item.Rule.StartsWith("11.16", StringComparison.Ordinal));
    }

    [Fact]
    public void SteelIsBilledInTonnesByItsLengthAndWeightAMetreAndPadsAsConcreteOnEarth()
    {
        var document = BimDocument.CreateDefault();
        var (ground, first) = (document.Levels[0], document.Levels[1]);
        var beamType = document.TypesOf<BeamType>().First(type => type.Section == BeamSection.IBeam);
        var beams = new[] { (new Point2D(0, 0), new Point2D(6000, 0)), (new Point2D(0, 4000), new Point2D(6000, 4000)), (new Point2D(0, 8000), new Point2D(10000, 8000)) }
            .Select(ends => new Beam { TypeId = beamType.Id, LevelId = first.Id, Start = ends.Item1, End = ends.Item2 }).ToList();
        foreach (var beam in beams) document.Add(beam);

        var bill = BillOfQuantities.Of(document);
        var mass = beamType.MassPerMetre;
        var band = mass <= 25 ? 1 : mass <= 50 ? 2 : mass <= 100 ? 3 : 4;

        // Two 6 m beams in lengths over 1 m but not exceeding 9 m, one of 10 m over 9 m: each band its own item, in tonnes to two places.
        var shorter = Item(bill, $"15.1.2.{band}.2");
        Assert.Equal(Math.Round(2 * 6 * mass / 1000, 2, MidpointRounding.AwayFromZero), shorter.Quantity);
        Assert.Equal("t", shorter.Unit);
        Assert.Contains("lengths over 1m but not exceeding 9m", shorter.Description);
        Assert.Equal(Math.Round(10 * mass / 1000, 2, MidpointRounding.AwayFromZero), Item(bill, $"15.1.3.{band}.2").Quantity);
        Assert.Equal(Math.Round(22 * mass / 1000, 2, MidpointRounding.AwayFromZero), Item(bill, "15.2").Quantity);
        _ = ground;
    }

    [Fact]
    public void PipesAreMeasuredOverTheirFittingsAndTheFittingsCountedAsEachSectionAsks()
    {
        var document = BimDocument.CreateDefault();
        Pipe Lay(PipeMaterial material, Point3D from, Point3D to, double diameter, SystemKind kind, string? name = null)
        {
            var pipe = new Pipe
            {
                TypeId = document.TypesOf<PipeType>().First(type => type.Material == material && (name is null || type.Name.Contains(name))).Id, LevelId = document.Levels[0].Id,
                Start = new Point2D(from.X, from.Y), End = new Point2D(to.X, to.Y), StartOffset = from.Z, EndOffset = to.Z, Diameter = diameter, Kind = kind
            };
            document.Add(pipe);
            return pipe;
        }

        // Cold water round a corner: 3 m of pipework and a bend, as an alternative - pipe fitting (WS38 items 3, 4).
        Lay(PipeMaterial.Copper, new Point3D(0, 0, 2400), new Point3D(1000, 0, 2400), 22, SystemKind.ColdWater);
        Lay(PipeMaterial.Copper, new Point3D(1000, 0, 2400), new Point3D(1000, 2000, 2400), 22, SystemKind.ColdWater);

        // A waste pipe with a branch, above the ground: 4 m, and a three-ended fitting extra over, ≤ 65 (WS33 items 1, 3).
        Lay(PipeMaterial.PvcU, new Point3D(5000, 0, 500), new Point3D(7000, 0, 480), 43, SystemKind.Foul, "1329");
        Lay(PipeMaterial.PvcU, new Point3D(7000, 0, 480), new Point3D(9000, 0, 460), 43, SystemKind.Foul, "1329");
        Lay(PipeMaterial.PvcU, new Point3D(7000, 0, 480), new Point3D(7000, 1000, 500), 43, SystemKind.Foul, "1329");

        var bill = BillOfQuantities.Of(document);
        Assert.Equal(3, Item(bill, "38.3.1").Quantity);
        Assert.Contains("fittings measured separately", Item(bill, "38.3.1").Description);
        Assert.Contains("90° bend, Copper - BS EN 1057, 22", Item(bill, "38.4.1").Description);
        Assert.Equal(5, Item(bill, "33.1.1").Quantity);
        var tee = Item(bill, "33.3.1.3");
        Assert.Equal((1.0, "nr"), (tee.Quantity, tee.Unit));
        Assert.Contains("fittings, nominal pipe size ≤ 65mm; three ends (swept branch", tee.Description);
    }

    [Fact]
    public void APartitionIsOneProprietaryItemAndWhatCannotBeMeasuredIsSaid()
    {
        var document = BimDocument.CreateDefault();
        var ground = document.Levels[0].Id;
        var partition = document.TypesOf<WallType>().First(each => each.Name == "Interior - Partition 125mm");
        document.Add(new Wall { Start = new Point2D(0, 0), End = new Point2D(4000, 0), TypeId = partition.Id, LevelId = ground, UnconnectedHeight = 2400 });
        var roofType = document.TypesOf<RoofType>().First(each => each.Name == "Roof - Slate on Timber Rafters 150mm");
        var roof = new Roof { TypeId = roofType.Id, LevelId = ground };
        roof.SetBoundary(new[] { new Point2D(0, 0), new Point2D(6000, 0), new Point2D(6000, 4000), new Point2D(0, 4000) });
        document.Add(roof);

        var bill = BillOfQuantities.Of(document);
        var item = Item(bill, "20.1");
        Assert.Equal(10, item.Quantity);
        Assert.Contains("125mm finished thickness; height 2-3m; 2 x 12.5mm Gypsum Plasterboard", item.Description);
        Assert.Contains(bill.NotMeasured, note => note.StartsWith("Roof - Slate on Timber Rafters 150mm: its rafters", StringComparison.Ordinal));
        Assert.Equal(BillOfQuantities.WorkSections[20], bill.Sections.Single(section => section.Number == 20).Title);
    }

    [Fact]
    public void TheBillGoesOutAsAnUnpricedWorkbook()
    {
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<WallType>().First(each => each.Name == "Exterior - Brick on Block 330mm");
        document.Add(new Wall { Start = new Point2D(0, 0), End = new Point2D(6000, 0), TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 2500 });

        using var stream = new MemoryStream();
        BillReports.WriteXlsx(stream, document);
        stream.Position = 0;
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var sheet = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open()).ReadToEnd();
        Assert.Contains("WORK SECTION 14: MASONRY", sheet);
        Assert.Contains("14.14.1", sheet);
        Assert.Contains("Rate", sheet);
        Assert.NotNull(zip.GetEntry("xl/worksheets/sheet2.xml"));
    }
}
