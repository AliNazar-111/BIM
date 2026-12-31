using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>
/// What the site is planted with (round 263): hedges by their length - their plants, how far apart and in how many rows (NRM 2 37.8) - and
/// standing up off the ground in 3D; planting beds by area, their plants so many to the square metre (37.9); hedges grubbed out with the site's
/// clearance (5.4); and a channel laid along a kerb (35.3).
/// </summary>
public class SitePlantingTests
{
    private static IEnumerable<BillItem> Items(Bill bill) => bill.Sections.SelectMany(section => section.Items);

    private static BillItem Item(Bill bill, string rule, string? containing = null) =>
        Items(bill).Single(item => item.Rule == rule && (containing is null || item.Description.Contains(containing, StringComparison.Ordinal)));

    private static Point2D[] Box(double x0, double y0, double x1, double y1) => new[] { new Point2D(x0, y0), new Point2D(x1, y0), new Point2D(x1, y1), new Point2D(x0, y1) };

    private static GroundRegion Region(BimDocument document, GroundSurface surface, Point2D[] outline)
    {
        var region = new GroundRegion { LevelId = document.Levels[0].Id, Surface = surface };
        region.SetBoundary(outline);
        document.Add(region);
        return region;
    }

    private static GroundRegion Hedge(BimDocument document, double width, params Point2D[] line)
    {
        var hedge = new GroundRegion { LevelId = document.Levels[0].Id, Surface = GroundSurface.Hedge };
        hedge.SetPath(line, width);
        document.Add(hedge);
        return hedge;
    }

    private static ParameterValue Parameter(Element element, BimDocument document, string name) =>
        element.GetInstanceParameters(document).Single(parameter => parameter.Definition.Name == name);

    [Fact]
    public void HedgesArePlantedByLengthAndBedsByArea()
    {
        // A beech hedge 600 wide drawn along 10 m and turning 5 m more: 15 m, its strip 9 m²; 400 apart in two staggered rows, 38 a row. A bed of
        // lavender 4 x 3 m, 7 to the m²; a hedge and a bed with nothing said.
        var document = BimDocument.CreateDefault();
        var beech = Hedge(document, 600, new Point2D(0, 0), new Point2D(10000, 0), new Point2D(10000, 5000));
        beech.PlantedWith = "Fagus sylvatica";
        beech.PlantSize = "60-80cm transplant, bare root";
        var lavender = Region(document, GroundSurface.Planting, Box(0, 10000, 4000, 13000));
        lavender.PlantedWith = "Lavandula angustifolia 'Hidcote'";
        lavender.PlantSize = "9cm pot";
        lavender.PlantDensity = 7;
        var bare = Hedge(document, 500, new Point2D(0, 20000), new Point2D(6000, 20000));
        Region(document, GroundSurface.Planting, Box(20000, 10000, 22000, 12000));

        var bill = BillOfQuantities.Of(document);
        var hedge = Item(bill, "37.8.1.5", "Fagus");
        Assert.Equal(("Hedge plants; Fagus sylvatica; 60-80cm transplant, bare root, at 400mm centres, in two staggered rows", 15.0, "m"), (hedge.Description, hedge.Quantity, hedge.Unit));
        Assert.Equal(new[] { beech.Id }, hedge.From);
        var strips = Items(bill).Single(item => item.Rule == "37.1.1.1" && item.Description.EndsWith("for hedges", StringComparison.Ordinal));
        Assert.Equal(12, strips.Quantity);
        Assert.Equal(new[] { beech.Id, bare.Id }, strips.From);
        var plants = Item(bill, "37.9.1.7");
        Assert.Equal(("Plants; Lavandula angustifolia 'Hidcote'; 9cm pot, 7 per m2", 12.0, "m2"), (plants.Description, plants.Quantity, plants.Unit));
        Assert.Equal(new[] { lavender.Id }, plants.From);

        // Nothing said: the hedge measured all the same, and asked after; the bed listed.
        Assert.Equal(("Hedge plants; botanical name not given; size at planting not given, at 400mm centres, in two staggered rows", 6.0),
            (Item(bill, "37.8.1.5", "not given").Description, Item(bill, "37.8.1.5", "not given").Quantity));
        Assert.Equal(new[] { bare.Id }, Item(bill, "37.8.1.5", "not given").From);
        Assert.Contains("A hedge 6m long: its plants' botanical name and size at planting are not given - give them in Properties to describe them (37.8)", bill.NotMeasured);
        Assert.Contains("Planting beds: 1 with nothing said or drawn planted in it - give what it is Planted With in Properties, its size and how many to the m², or place the shrubs (37.9)", bill.NotMeasured);

        // In Properties: what it is planted with and how; how many plants it takes, set out in a single row - and what will not do.
        Assert.Equal((400.0, "Two Staggered Rows", 76.0, 1500.0, 15000.0), ((double)Parameter(beech, document, "Plant Spacing").Value!, (string)Parameter(beech, document, "Planted In").Value!,
            (double)Parameter(beech, document, "Hedge Plants").Value!, (double)Parameter(beech, document, "Hedge Height").Value!, (double)Parameter(beech, document, "Hedge Length").Value!));
        Assert.True(Parameter(beech, document, "Planted In").TrySet("Single Row"));
        Assert.True(Parameter(beech, document, "Plant Spacing").TrySet(300.0));
        Assert.False(Parameter(beech, document, "Plant Spacing").TrySet(50.0));
        Assert.False(Parameter(beech, document, "Hedge Height").TrySet(100.0));
        Assert.Equal(51.0, (double)Parameter(beech, document, "Hedge Plants").Value!);
        Assert.Equal("Hedge plants; Fagus sylvatica; 60-80cm transplant, bare root, at 300mm centres, in a single row", Item(BillOfQuantities.Of(document), "37.8.1.5", "Fagus").Description);
        Assert.Equal(7.0, (double)Parameter(lavender, document, "Plants per m²").Value!);
        Assert.False(Parameter(lavender, document, "Plants per m²").TrySet(0.0));
        Assert.DoesNotContain(lavender.GetInstanceParameters(document), parameter => parameter.Definition.Name == "Plant Spacing");
        Assert.DoesNotContain(Region(document, GroundSurface.Lawn, Box(40000, 0, 42000, 2000)).GetInstanceParameters(document), parameter => parameter.Definition.Name.StartsWith("Planted", StringComparison.Ordinal));

        // A hedge drawn by its outline: half the way round it, 8.6 m.
        Assert.Equal(8600, Plantings.Length(Region(document, GroundSurface.Hedge, Box(0, 30000, 8000, 30600))), 6);

        // Kept with the project, carried by a copy; a pad is no hedge.
        var again = ProjectFile.FromJson(ProjectFile.ToJson(document)).Elements.OfType<GroundRegion>().ToDictionary(region => region.Id);
        Assert.Equal(("Fagus sylvatica", "60-80cm transplant, bare root", 300.0, HedgeLayout.SingleRow, (double?)null),
            (again[beech.Id].PlantedWith, again[beech.Id].PlantSize, again[beech.Id].HedgeSpacing, again[beech.Id].HedgeLayout, again[beech.Id].HedgeHeight));
        Assert.Equal((7.0, "9cm pot", HedgeLayout.TwoStaggeredRows), (again[lavender.Id].PlantDensity, again[lavender.Id].PlantSize, again[bare.Id].HedgeLayout));
        Assert.Equal(15000, Plantings.Length(again[beech.Id]), 6);
        var copy = Assert.IsType<GroundRegion>(ElementCopy.Clone(beech));
        Assert.Equal(("Fagus sylvatica", 300.0, HedgeLayout.SingleRow), (copy.PlantedWith, copy.HedgeSpacing, copy.HedgeLayout));
        Assert.DoesNotContain("Hedge", SitePads.Surfaces);
        var pad = new SitePad { LevelId = document.Levels[0].Id };
        pad.SetBoundary(Box(50000, 0, 52000, 2000));
        Assert.False(pad.GetInstanceParameters(document).Single(parameter => parameter.Definition.Name == "Surface").TrySet("Hedge") && pad.Surface == GroundSurface.Hedge);
    }

    [Fact]
    public void AHedgeStandsUpOffTheGroundToItsHeight()
    {
        // Ground rising 1 in 100 to the east; a hedge 800 wide along 10 m of it, grown to 1500: 1500 over the ground at its west end, 1600 up at
        // its east; its body 800 wide to 85% of its height, its top 640 wide. One mesh, its region's.
        var document = BimDocument.CreateDefault();
        var surface = new Toposurface { LevelId = document.Levels[0].Id };
        var points = new List<Point3D>();
        for (var x = -5000.0; x <= 15000; x += 5000)
        for (var y = -5000.0; y <= 5000; y += 5000)
            points.Add(new Point3D(x, y, x / 100));
        surface.SetPoints(points);
        document.Add(surface);
        var hedge = Hedge(document, 800, new Point2D(0, 0), new Point2D(10000, 0));

        var meshes = Terrains.Meshes(document, surface).Where(mesh => mesh.ElementId == hedge.Id).ToList();
        var mesh = Assert.Single(meshes);
        Assert.Equal(1500, mesh.Positions.Where(point => Math.Abs(point.X) < 1).Max(point => point.Z), 3);
        Assert.Equal(1600, mesh.Positions.Where(point => Math.Abs(point.X - 10000) < 1).Max(point => point.Z), 3);
        Assert.Equal(400, mesh.Positions.Max(point => Math.Abs(point.Y)), 3);
        Assert.All(mesh.Positions.Where(point => point.Z > point.X / 100 + 1500 * 0.85 + 1), point => Assert.True(Math.Abs(point.Y) <= 320 + 1e-6));

        // Higher, said; and lower ground under a bed is no hedge.
        hedge.HedgeHeight = 2400;
        Assert.Equal(2400, Terrains.Meshes(document, surface).Single(each => each.ElementId == hedge.Id).Positions.Where(point => Math.Abs(point.X) < 1).Max(point => point.Z), 3);
        var bed = Region(document, GroundSurface.Planting, Box(0, 2000, 4000, 4000));
        Assert.True(Terrains.Meshes(document, surface).Single(each => each.ElementId == bed.Id).Positions.Max(point => point.Z) < 200);
    }

    [Fact]
    public void AHedgeTakenOutIsClearedWithTheSite()
    {
        // A house's slab with topsoil stripped round it; an old hedge 15 m long grubbed out with the clearance - nothing planted of it.
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.TopsoilDepth = 150;
        var floor = new Floor { LevelId = document.Levels[0].Id, TypeId = document.TypesOf<FloorType>().First(type => type.Name == "Floor - Screed on Slab 250mm").Id };
        floor.SetBoundary(Box(0, 0, 10000, 8000));
        document.Add(floor);
        var old = Hedge(document, 600, new Point2D(20000, 0), new Point2D(35000, 0));
        old.PhaseCreated = DesignPhase.Existing;
        old.PhaseDemolished = DesignPhase.New;

        var bill = BillOfQuantities.Of(document);
        Assert.EndsWith("where the topsoil is stripped for the work, including 15m of hedge", Item(bill, "5.4.1.1").Description, StringComparison.Ordinal);
        Assert.DoesNotContain(Items(bill), item => item.Rule.StartsWith("37.", StringComparison.Ordinal));

        // No topsoil stripped: listed instead.
        document.ProjectInformation.TopsoilDepth = 0;
        Assert.Contains(BillOfQuantities.Of(document).NotMeasured, note => note.StartsWith("Site clearance: trees and stumps under 500mm girth, shrubs and hedges are taken down", StringComparison.Ordinal));
    }

    [Fact]
    public void AKerbCanHaveAChannelAlongIt()
    {
        // A drive 3 x 6 m kerbed with a channel along its kerbs: 18 m of each, the channel on the kerb's foundation; said in its make-up.
        var document = BimDocument.CreateDefault();
        var drive = Region(document, GroundSurface.Driveway, Box(0, 0, 3000, 6000));
        drive.Edging = PavingEdging.ConcreteKerbsAndChannels;

        var bill = BillOfQuantities.Of(document);
        Assert.Equal(("Kerbs; precast concrete kerbs to BS EN 1340, 125 x 255mm half battered, straight; bedded and haunched in concrete on a concrete foundation 500 x 150mm, the channel's with it", 18.0),
            (Item(bill, "35.1.1").Description, Item(bill, "35.1.1").Quantity));
        var channels = Item(bill, "35.3.1");
        Assert.Equal(("Channels; precast concrete channels to BS EN 1340, 255 x 125mm, straight; bedded in concrete on the kerb's foundation", 18.0, "m"), (channels.Description, channels.Quantity, channels.Unit));
        Assert.Equal(new[] { drive.Id }, channels.From);
        Assert.Equal("concrete paving blocks 80mm thick, on 30mm of sharp sand, on 150mm of Type 1 granular sub-base; edged with precast concrete kerbs to BS EN 1340, 125 x 255mm half battered and precast concrete channels to BS EN 1340, 255 x 125mm",
            Parameter(drive, document, "Made Up Of").Value);
        Assert.Contains("Paving accessories (35.4): none are drawn, so none are measured", bill.NotMeasured);
        Assert.Equal(PavingEdging.ConcreteKerbsAndChannels, ProjectFile.FromJson(ProjectFile.ToJson(document)).Elements.OfType<GroundRegion>().Single().Edging);
    }
}
