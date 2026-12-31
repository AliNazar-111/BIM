using System.Text.RegularExpressions;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>
/// The site (round 261): what the work lays hard measured by what it is laid as (NRM2 WS35), its sub-base brought in (5.12) and the ground dug to
/// take it (5.6); fences as fencing (WS36); lawns, planting beds, trees and shrubs (WS37); and paving and fences taken up (5.5.3, 5.5.4).
/// </summary>
public class SiteWorksTests
{
    private static IEnumerable<BillItem> Items(Bill bill) => bill.Sections.SelectMany(section => section.Items);

    private static BillItem Item(Bill bill, string rule, string? containing = null) =>
        Items(bill).Single(item => item.Rule == rule && (containing is null || item.Description.Contains(containing, StringComparison.Ordinal)));

    private static Point2D[] Box(double x0, double y0, double x1, double y1) => new[] { new Point2D(x0, y0), new Point2D(x1, y0), new Point2D(x1, y1), new Point2D(x0, y1) };

    private static GroundRegion Region(BimDocument document, GroundSurface surface, Point2D[] outline, DesignPhase created = DesignPhase.New, DesignPhase? demolished = null)
    {
        var region = new GroundRegion { LevelId = document.Levels[0].Id, Surface = surface, PhaseCreated = created, PhaseDemolished = demolished };
        region.SetBoundary(outline);
        document.Add(region);
        return region;
    }

    private static Railing Fence(BimDocument document, string type, Point2D from, Point2D to, double bulge = 0, DesignPhase created = DesignPhase.New, DesignPhase? demolished = null)
    {
        var railing = new Railing { LevelId = document.Levels[0].Id, TypeId = document.TypesOf<RailingType>().Single(each => each.Name == type).Id, PhaseCreated = created, PhaseDemolished = demolished };
        railing.SetPath(new[] { from, to }, new[] { bulge });
        document.Add(railing);
        return railing;
    }

    private static Component Plant(BimDocument document, string type, double x, double y, DesignPhase created = DesignPhase.New)
    {
        var kind = document.TypesOf<ComponentType>().Single(each => each.Name == type);
        var plant = new Component { TypeId = kind.Id, TypeKind = kind.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), PhaseCreated = created };
        document.Add(plant);
        return plant;
    }

    private static ParameterValueOf Row(Element element, BimDocument document, string name) => new(element.GetInstanceParameters(document).Single(parameter => parameter.Definition.Name == name));

    private sealed record ParameterValueOf(BIMDesigner.Core.Parameters.ParameterValue Parameter)
    {
        public object? Value => Parameter.Value;
        public bool Set(object value) => Parameter.TrySet(value);
    }

    [Fact]
    public void HardSurfacesAreMeasuredByWhatTheyAreLaidAsAndTheGroundDugToTakeThem()
    {
        // No ground modelled: each lies on its level. A patio of flags 4 x 5 m - 50 on 30 of mortar on 100 of sub-base, 180 down; a drive of asphalt
        // 3 x 8 m - 80 for cars on 150, 230 down; a gravel path 10 m long and 300 wide - 50 on 120, as said, 170 down; a pad of concrete 2 x 2 m -
        // 100 on 100, 200 down.
        var document = BimDocument.CreateDefault();
        var patio = Region(document, GroundSurface.Paving, Box(0, 0, 4000, 5000));
        var drive = Region(document, GroundSurface.Driveway, Box(6000, 0, 9000, 8000));
        drive.Laid = PavingLaid.Asphalt;
        var path = new GroundRegion { LevelId = document.Levels[0].Id, Surface = GroundSurface.Gravel, SubBaseThickness = 120 };
        path.SetPath(new[] { new Point2D(0, 10000), new Point2D(10000, 10000) }, 300);
        document.Add(path);
        var slab = Region(document, GroundSurface.Paving, Box(12000, 0, 14000, 2000));
        slab.Laid = PavingLaid.Concrete;

        var bill = BillOfQuantities.Of(document);
        Assert.Equal("Interlocking brick and blocks, slabs, bricks, blocks, setts and cobbles; precast concrete paving flags, 50mm thick; over 300mm wide; pavings; bedding 30mm thick, sand and cement mortar; level and to falls only; excavation and disposal measured separately (work section 5)",
            Item(bill, "35.14.1.2.2").Description);
        Assert.Equal((20.0, "m2"), (Item(bill, "35.14.1.2.2").Quantity, Item(bill, "35.14.1.2.2").Unit));
        Assert.Equal("Coated macadam and asphalt; over 300mm wide, 80mm thick; roads; asphalt in binder and surface courses; level and to falls only", Item(bill, "35.12.1.1.1").Description);
        Assert.Equal(24, Item(bill, "35.12.1.1.1").Quantity);
        Assert.Equal("Gravel, hoggin and woodchip; not exceeding 300mm wide, 300mm wide, 50mm thick; pavings; gravel; level and to falls only", Item(bill, "35.13.2.2.1").Description);
        Assert.Equal((10.0, "m"), (Item(bill, "35.13.2.2.1").Quantity, Item(bill, "35.13.2.2.1").Unit));
        Assert.Equal("In-situ concrete, as work section 11 measures it; plain in-situ concrete; horizontal work not exceeding 300mm thick, 100mm thick; in pavings", Item(bill, "35.6").Description);
        Assert.Equal((1.0, "m3"), (Item(bill, "35.6").Quantity, Item(bill, "35.6").Unit));

        // The sub-bases brought in: 100 under the patio and the slab, 2.4 m³; 150 under the drive, 3.6; 120 under the path, 0.36.
        Assert.Equal("Imported filling; beds and voids over 50mm but not exceeding 500mm thick, 100mm finished thickness; level or to falls; Type 1 granular sub-base, under pavings",
            Item(bill, "5.12.2.1.1", "100mm").Description);
        Assert.Equal(2, Item(bill, "5.12.2.1.1", "100mm").Quantity);
        Assert.Equal(4, Item(bill, "5.12.2.1.1", "150mm finished thickness; level or to falls; Type 1 granular sub-base, under roads").Quantity);
        Assert.Equal(1, Item(bill, "5.12.2.1.1", "120mm").Quantity);

        // The ground dug to take them: 0.18 x 20 + 0.23 x 24 + 0.17 x 3 + 0.2 x 4 = 10.43 m³, all of it off site.
        var works = Excavations.Of(document);
        Assert.Equal(10.43, works.Pavings.Sum(dig => dig.Cut) / 1e9, 6);
        Assert.Equal(0.51, works.Pavings.Single(dig => dig.Region == path).Cut / 1e9, 6);
        Assert.Equal("Excavation; bulk excavation to reduce levels for pavings, not exceeding 2m deep", Item(bill, "5.6.1.1").Description);
        Assert.Equal(10, Item(bill, "5.6.1.1").Quantity);
        Assert.Equal(10, Item(bill, "5.9.2").Quantity);
        Assert.Contains(bill.NotMeasured, note => note.StartsWith("Paving accessories (35.4)", StringComparison.Ordinal));

        // The topsoil, 150, stripped first: only what goes deeper is dug - 0.03 x 20 + 0.08 x 24 + 0.02 x 3 + 0.05 x 4 = 2.78 m³ - over 51 m² cleared and stripped.
        document.ProjectInformation.TopsoilDepth = 150;
        bill = BillOfQuantities.Of(document);
        Assert.Equal(2.78, Excavations.Of(document).Pavings.Sum(dig => dig.Cut) / 1e9, 6);
        Assert.Equal("Excavation, starting at stripped level, 150mm below original ground level; bulk excavation to reduce levels for pavings, not exceeding 2m deep", Item(bill, "5.6.1.1").Description);
        Assert.Equal(3, Item(bill, "5.6.1.1").Quantity);
        Assert.Equal(51, Item(bill, "5.5.2.1").Quantity);
        Assert.Equal(51, Item(bill, "5.4.1.1").Quantity);
        Assert.Equal(8, Item(bill, "5.10.1.1").Quantity);

        // The patio raised 300 as a terrace: made up 270 to its formation, 5.4 m³ - from the 2.18 m³ the others dig, the rest brought in; none goes off site.
        patio.Offset = 300;
        works = Excavations.Of(document);
        var raised = works.Pavings.Single(dig => dig.Region == patio);
        Assert.Equal((0.0, 5.4, 270.0), (raised.Cut, raised.Fill / 1e9, raised.FillThickest));
        bill = BillOfQuantities.Of(document);
        Assert.Equal(8, Item(bill, "5.11.1.1", "to make up levels under pavings").Quantity);
        Assert.Contains("average 270mm finished thickness", Item(bill, "5.11.1.1", "to make up levels under pavings").Description, StringComparison.Ordinal);
        Assert.Equal(3, Item(bill, "5.12.2.1.1", "; level; to make up levels under pavings").Quantity);
        Assert.DoesNotContain(Items(bill), item => item.Rule == "5.9.2");
    }

    [Fact]
    public void AHardSurfacesMakeUpIsSaidInPropertiesKeptAndCopied()
    {
        var document = BimDocument.CreateDefault();
        var patio = Region(document, GroundSurface.Paving, Box(0, 0, 4000, 5000));
        Assert.Equal("As Its Surface", Row(patio, document, "Laid As").Value);
        Assert.Equal(50.0, Row(patio, document, "Paving Thickness").Value);
        Assert.Equal(30.0, Row(patio, document, "Bedding Thickness").Value);
        Assert.Equal(100.0, Row(patio, document, "Sub-base Thickness").Value);
        Assert.Equal("precast concrete paving flags 50mm thick, on 30mm of sand and cement mortar, on 100mm of Type 1 granular sub-base; no edging", Row(patio, document, "Made Up Of").Value);

        // Laid as setts, thicker: what is not said goes as setts usually do - 40 of mortar.
        Assert.True(Row(patio, document, "Laid As").Set("Stone Setts"));
        Assert.True(Row(patio, document, "Paving Thickness").Set(125.0));
        Assert.False(Row(patio, document, "Paving Thickness").Set(-5.0));
        Assert.False(Row(patio, document, "Sub-base Thickness").Set(1500.0));
        Assert.Equal((PavingLaid.StoneSetts, 125.0, (double?)null), (patio.Laid, patio.PavingThickness, patio.BeddingThickness));
        Assert.Equal("natural stone setts 125mm thick, on 40mm of sand and cement mortar, on 100mm of Type 1 granular sub-base; edged with precast concrete edgings to BS EN 1340, 50 x 150mm round top",
            Row(patio, document, "Made Up Of").Value);

        // Asphalt has no bedding to set; a lawn has no make-up at all.
        Assert.True(Row(patio, document, "Laid As").Set("Asphalt"));
        Assert.DoesNotContain(patio.GetInstanceParameters(document), parameter => parameter.Definition.Name == "Bedding Thickness");
        var lawn = Region(document, GroundSurface.Lawn, Box(5000, 0, 9000, 5000));
        Assert.DoesNotContain(lawn.GetInstanceParameters(document), parameter => parameter.Definition.Name is "Laid As" or "Paving Thickness");

        // A pad says its own, as a drive: blocks 80 on 30 of sand on 150.
        var pad = new SitePad { LevelId = document.Levels[0].Id, Surface = GroundSurface.Driveway, SubBaseThickness = 225 };
        pad.SetBoundary(Box(10000, 0, 15000, 6000));
        document.Add(pad);
        Assert.Equal("concrete paving blocks 80mm thick, on 30mm of sharp sand, on 225mm of Type 1 granular sub-base; edged with precast concrete kerbs to BS EN 1340, 125 x 255mm half battered",
            Row(pad, document, "Made Up Of").Value);

        // Kept with the project, and carried by a copy.
        var path = Path.Combine(Path.GetTempPath(), $"paving-{Guid.NewGuid():N}.bimx");
        try
        {
            ProjectFile.Save(document, path);
            var loaded = ProjectFile.Load(path);
            var patioAgain = loaded.Elements.OfType<GroundRegion>().Single(region => region.Id == patio.Id);
            Assert.Equal((PavingLaid.Asphalt, 125.0, (double?)null, (double?)null), (patioAgain.Laid, patioAgain.PavingThickness, patioAgain.BeddingThickness, patioAgain.SubBaseThickness));
            var padAgain = loaded.Elements.OfType<SitePad>().Single();
            Assert.Equal((PavingLaid.AsItsSurface, 225.0), (padAgain.Laid, padAgain.SubBaseThickness));
            Assert.Equal(PavingLaid.AsItsSurface, loaded.Elements.OfType<GroundRegion>().Single(region => region.Id == lawn.Id).Laid);
        }
        finally
        {
            File.Delete(path);
        }

        var copy = Assert.IsType<GroundRegion>(ElementCopy.Clone(patio));
        Assert.Equal((PavingLaid.Asphalt, 125.0), (copy.Laid, copy.PavingThickness));
        Assert.Equal(225.0, Assert.IsType<SitePad>(ElementCopy.Clone(pad)).SubBaseThickness);
    }

    [Fact]
    public void OverTheGroundPavingIsDugWithTheGroundAboutTheBuilding()
    {
        // Ground 20 m square, level at 0, its topsoil 150. Flags laid on it, 4 x 5 m, 180 down: 30 dug below the stripped topsoil, 0.6 m³. A drive
        // graded as a pad at 0, 5 x 6 m, blocks 80 on 30 on 150, 260 down - but a lawn of 2 x 2 m laid in it is left unpaved: 26 m² dug 110, 2.86 m³.
        // Its topsoil stripped off all 50 m², and spread back only on the lawn.
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.TopsoilDepth = 150;
        var ground = new Toposurface { LevelId = document.Levels[0].Id };
        ground.SetPoints(Box(0, 0, 20000, 20000).Select(corner => new Point3D(corner.X, corner.Y, 0)));
        document.Add(ground);
        var patio = Region(document, GroundSurface.Paving, Box(1000, 1000, 5000, 6000));
        var pad = new SitePad { LevelId = document.Levels[0].Id, Surface = GroundSurface.Driveway, HeightOffset = 0 };
        pad.SetBoundary(Box(10000, 10000, 15000, 16000));
        document.Add(pad);
        var lawn = Region(document, GroundSurface.Lawn, Box(11000, 11000, 13000, 13000));
        Region(document, GroundSurface.Paving, Box(16000, 1000, 18000, 3000), DesignPhase.Existing);

        var works = Excavations.Of(document);
        Assert.Empty(works.Pavings);
        var open = works.Open.Single();
        Assert.Equal(0.6 + 2.86, open.Cut / 1e9, 6);
        Assert.Equal(50, open.Stripped / 1e6, 6);
        Assert.Equal(4, open.Spread / 1e6, 6);

        var bill = BillOfQuantities.Of(document);
        Assert.Equal(3, Item(bill, "5.6.1.1", "about the building").Quantity);
        Assert.Equal(50, Item(bill, "5.5.2.1").Quantity);
        Assert.Equal(4, Item(bill, "5.11.1.1", "topsoil").Quantity);
        Assert.Equal(20, Item(bill, "35.14.1.2.2").Quantity);
        Assert.Equal("Interlocking brick and blocks, slabs, bricks, blocks, setts and cobbles; concrete paving blocks, 80mm thick; over 300mm wide; roads; bedding 30mm thick, sharp sand; level and to falls only; excavation and disposal measured separately (work section 5)",
            Item(bill, "35.14.1.1.2").Description);
        Assert.Equal(26, Item(bill, "35.14.1.1.2").Quantity);
        Assert.Equal(2, Item(bill, "5.12.2.1.1", "under pavings").Quantity);
        Assert.Equal(4, Item(bill, "5.12.2.1.1", "under roads").Quantity);
        Assert.Equal(4, Item(bill, "37.4.1").Quantity);
        Assert.Equal(new[] { lawn.Id }, Item(bill, "37.4.1").From);
    }

    [Fact]
    public void AMakeUpAsDeepAsTheTopsoilIsNeitherDugNorMadeUp()
    {
        // Ground falling 1 in 100, recorded as it was; a drive pad graded into it 300 down, which has the ground worked out again. Gravel laid on
        // it, 50 on 100 of sub-base: its formation is the ground stripped of its 150 of topsoil - nothing to dig or make up there, however the
        // two surfaces of the ground happen to differ by a hair.
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.TopsoilDepth = 150;
        var ground = new Toposurface { LevelId = document.Levels[0].Id };
        var points = new List<Point3D>();
        for (var x = -10000.0; x <= 30000; x += 5000)
        for (var y = -10000.0; y <= 20000; y += 5000)
            points.Add(new Point3D(x, y, (y - 4000) / 100));
        ground.SetPoints(points);
        ground.SetExistingPoints(points);
        document.Add(ground);
        var pad = new SitePad { LevelId = document.Levels[0].Id, Surface = GroundSurface.Driveway, HeightOffset = -300 };
        pad.SetBoundary(Box(11000, -8000, 15000, -500));
        document.Add(pad);
        Region(document, GroundSurface.Gravel, Box(0, 8000, 12000, 16000));

        var open = Excavations.Of(document).Open.Single();
        Assert.Equal((0.0, 0.0), (open.Fill, open.FillArea));
        var bill = BillOfQuantities.Of(document);
        Assert.DoesNotContain(Items(bill), item => item.Description.Contains("to make up levels", StringComparison.Ordinal));
        Assert.Equal(96, Item(bill, "35.13.1.2.1").Quantity);
    }

    [Fact]
    public void FencesAreFencingByTheirTypeHeightAndPosts()
    {
        // A close-board fence 20 m along; a picket fence 2.5 m, no longer than 3; a mesh fence bowed a quarter turn over a 10 m chord - 10 facets of
        // 1,109.6, 11.1 m; a guard railing on a terrace, still a balustrade. And an old mesh fence of 12 m taken down; another kept.
        var document = BimDocument.CreateDefault();
        Fence(document, "Fence 1800 - Close Board Timber", new Point2D(0, 0), new Point2D(20000, 0));
        Fence(document, "Fence 1200 - Timber Picket", new Point2D(0, 5000), new Point2D(2500, 5000));
        var bowed = Fence(document, "Fence 1800 - Steel Mesh", new Point2D(0, 10000), new Point2D(10000, 10000), Math.Tan(Math.PI / 8));
        Fence(document, "Guard 1100 - Steel Balusters", new Point2D(0, 15000), new Point2D(5000, 15000));
        var old = Fence(document, "Fence 1800 - Steel Mesh", new Point2D(0, 20000), new Point2D(12000, 20000), created: DesignPhase.Existing, demolished: DesignPhase.New);
        Fence(document, "Fence 1800 - Steel Mesh", new Point2D(0, 25000), new Point2D(12000, 25000), created: DesignPhase.Existing);

        var bill = BillOfQuantities.Of(document);
        Assert.Equal("Fencing; Fence 1800 - Close Board Timber; 1800mm high; posts 100mm at not more than 1800mm centres, 1800mm high, 600mm deep", Item(bill, "36.1.1.1").Description);
        Assert.Equal((20.0, "m"), (Item(bill, "36.1.1.1").Quantity, Item(bill, "36.1.1.1").Unit));
        Assert.Equal("Fencing; Fence 1200 - Timber Picket; 1200mm high; posts 90mm at not more than 1800mm centres, 1200mm high, 450mm deep; lengths not exceeding 3m", Item(bill, "36.1.1.1.4").Description);
        Assert.Equal(3, Item(bill, "36.1.1.1.4").Quantity);
        Assert.Equal(2 * 7071.0678 * Math.Sin(Math.PI / 40) * 10, Railings.Length(bowed), 1);
        Assert.Equal("Fencing; Fence 1800 - Steel Mesh; 1800mm high; posts 60mm at not more than 2500mm centres, 1800mm high, 600mm deep; set to curve but straight between posts", Item(bill, "36.1.1.1.1").Description);
        Assert.Equal(11, Item(bill, "36.1.1.1.1").Quantity);
        Assert.Equal("Balustrades; Guard 1100 - Steel Balusters, 1100mm high", Assert.Single(Items(bill), item => item.Rule == "25.7.1").Description);

        // The old fence: a specific item taken up - not the building's structure demolished.
        var removed = Item(bill, "5.5.4.1");
        Assert.Equal(("Site preparation; remove specific items; fence, Fence 1800 - Steel Mesh, 1800mm high, 12.00m long; off site", 1.0, "nr"), (removed.Description, removed.Quantity, removed.Unit));
        Assert.Equal(new[] { old.Id }, removed.From);
        Assert.DoesNotContain(Items(bill), item => item.Rule.StartsWith("3.", StringComparison.Ordinal));
        Assert.DoesNotContain(bill.NotMeasured, note => note.StartsWith("Fencing", StringComparison.Ordinal));

        // How deep a fence's posts go is its type's to say; a guard has no such thing.
        var closeBoard = document.TypesOf<RailingType>().Single(type => type.Name == "Fence 1800 - Close Board Timber");
        Assert.True(closeBoard.GetTypeParameters(document).Single(parameter => parameter.Definition.Name == "Post Depth in Ground").TrySet(750.0));
        Assert.DoesNotContain(document.TypesOf<RailingType>().Single(type => type.Name == "Guard 1100 - Steel Balusters").GetTypeParameters(document),
            parameter => parameter.Definition.Name == "Post Depth in Ground");
        Assert.EndsWith("1800mm high, 750mm deep", Item(BillOfQuantities.Of(document), "36.1.1.1").Description, StringComparison.Ordinal);

        // Kept with the project; a project saved before fences said so has its posts as deep as the library's fence of the name.
        var json = ProjectFile.ToJson(document);
        Assert.Equal(750, ProjectFile.FromJson(json).TypesOf<RailingType>().Single(type => type.Name == closeBoard.Name).PostDepth);
        var older = ProjectFile.FromJson(Regex.Replace(json, "\"postDepth\": [0-9.]+,\\s*", string.Empty));
        Assert.Equal(600, older.TypesOf<RailingType>().Single(type => type.Name == closeBoard.Name).PostDepth);
        Assert.Equal(450, older.TypesOf<RailingType>().Single(type => type.Name == "Fence 1200 - Timber Picket").PostDepth);
    }

    [Fact]
    public void AFenceOnGroundSteeperThan15DegreesIsSaidToBe()
    {
        // Ground rising 1 in 2 - 26.6° - and a fence 2 m up it: on sloping ground, which is said over its being short.
        var document = BimDocument.CreateDefault();
        var ground = new Toposurface { LevelId = document.Levels[0].Id };
        ground.SetPoints(new[] { new Point3D(-1000, -1000, -500), new Point3D(3000, -1000, 1500), new Point3D(3000, 1000, 1500), new Point3D(-1000, 1000, -500) });
        document.Add(ground);
        Fence(document, "Fence 1200 - Timber Picket", new Point2D(0, 0), new Point2D(2000, 0));
        var item = Item(BillOfQuantities.Of(document), "36.1.1.1.3");
        Assert.EndsWith("450mm deep; ground sloping over 15° from horizontal", item.Description, StringComparison.Ordinal);
        Assert.Equal(2, item.Quantity);
    }

    [Fact]
    public void LawnsAndPlantingAreCultivatedAndWhatIsPlantedDescribed()
    {
        var document = BimDocument.CreateDefault();
        Region(document, GroundSurface.Lawn, Box(0, 0, 10000, 8000));
        var bed = Region(document, GroundSurface.Planting, Box(12000, 0, 14000, 5000));
        Plant(document, "Tree - Oak, English", 5000, 20000);
        Plant(document, "Tree - Ash", 9000, 20000, DesignPhase.Existing);

        var bill = BillOfQuantities.Of(document);
        Assert.Equal(80, Item(bill, "37.1.1.1", "Cultivating; 150mm deep; to a fine tilth; for turfing").Quantity);
        Assert.Equal(("Turfing; cultivated turf, 25mm thick", 80.0), (Item(bill, "37.4.1").Description, Item(bill, "37.4.1").Quantity));
        Assert.Equal(10, Item(bill, "37.1.1.1", "Cultivating; 300mm deep; to a fine tilth; planting beds").Quantity);
        Assert.Contains("Planting beds: 1 with nothing said or drawn planted in it - give what it is Planted With in Properties, its size and how many to the m², or place the shrubs (37.9)", bill.NotMeasured);

        // The oak by its botanical name - the library's - its size at planting not yet said; the ash kept is not planted.
        Assert.Equal("Trees; Quercus robur; size at planting not given", Item(bill, "37.5.1.1").Description);
        Assert.Equal(1, Item(bill, "37.5.1.1").Quantity);
        Assert.DoesNotContain(Items(bill), item => item.Description.Contains("Fraxinus", StringComparison.Ordinal));
        Assert.Contains("Tree - Oak, English: planted, but its size at planting is not given - give it on its type to describe what is planted (37.5 to 37.7)", bill.NotMeasured);

        // A shrub in the bed: it is planted; a shrub of no name says so.
        Plant(document, "Shrub - 1200", 13000, 2500);
        var oak = document.TypesOf<ComponentType>().Single(type => type.Name == "Tree - Oak, English");
        Assert.True(oak.GetTypeParameters(document).Single(parameter => parameter.Definition.Name == "Size at Planting (BS 3936-1)").TrySet("Selected standard, 10-12cm girth, rootballed"));
        var birch = document.TypesOf<ComponentType>().Single(type => type.Name == "Tree - Birch, Silver");
        birch.NurserySize = "Feathered, 150-180cm, container grown";
        Plant(document, "Tree - Birch, Silver", 7000, 20000);
        bill = BillOfQuantities.Of(document);
        Assert.DoesNotContain(bill.NotMeasured, note => note.StartsWith("Planting beds", StringComparison.Ordinal));
        Assert.Equal("Shrubs; Shrub - 1200; size at planting not given", Item(bill, "37.7.1.3").Description);
        Assert.Contains("Shrub - 1200: planted, but its botanical name and size at planting are not given - give them on its type to describe what is planted (37.5 to 37.7)", bill.NotMeasured);
        Assert.Equal("Trees; Quercus robur; Selected standard, 10-12cm girth, rootballed", Item(bill, "37.5.1.1").Description);
        Assert.DoesNotContain(bill.NotMeasured, note => note.StartsWith("Tree - Oak", StringComparison.Ordinal));
        Assert.Equal("Young nursery stock trees; Betula pendula; Feathered, 150-180cm, container grown", Item(bill, "37.6.1.3").Description);
        Assert.Equal("Quercus robur", oak.GetTypeParameters(document).Single(parameter => parameter.Definition.Name == "Botanical Name").Value);

        // Kept with the project; and a project from before the library named its trees has them named, once.
        var json = ProjectFile.ToJson(document);
        var again = ProjectFile.FromJson(json).TypesOf<ComponentType>().Single(type => type.Name == oak.Name);
        Assert.Equal(("Quercus robur", "Selected standard, 10-12cm girth, rootballed"), (again.BotanicalName, again.NurserySize));
        oak.BotanicalName = string.Empty;
        json = ProjectFile.ToJson(document);
        Assert.Equal(string.Empty, ProjectFile.FromJson(json).TypesOf<ComponentType>().Single(type => type.Name == oak.Name).BotanicalName);
        var older = ProjectFile.FromJson(json.Replace($"\"libraryEdition\": {ProjectFile.CurrentLibraryEdition},", "\"libraryEdition\": 2,"));
        Assert.Equal("Quercus robur", older.TypesOf<ComponentType>().Single(type => type.Name == oak.Name).BotanicalName);
    }

    [Fact]
    public void PavingTakenUpGoesOffSiteItsSubBaseDugOut()
    {
        // An old patio of flags, 5 x 4 m, taken up: 80 thick with its bedding, and its 100 of sub-base dug out, 2 m³. An old drive pad of blocks
        // 6 x 5 m: 110 thick, and 150 of sub-base, 4.5 m³. Both off site, 6.5 m³. A lawn where the patio was; old gravel kept; an old lawn lifted.
        var document = BimDocument.CreateDefault();
        var patio = Region(document, GroundSurface.Paving, Box(0, 0, 5000, 4000), DesignPhase.Existing, DesignPhase.New);
        var drive = new SitePad { LevelId = document.Levels[0].Id, Surface = GroundSurface.Driveway, PhaseCreated = DesignPhase.Existing, PhaseDemolished = DesignPhase.New };
        drive.SetBoundary(Box(10000, 0, 16000, 5000));
        document.Add(drive);
        Region(document, GroundSurface.Lawn, Box(0, 0, 5000, 4000));
        Region(document, GroundSurface.Gravel, Box(20000, 0, 22000, 2000), DesignPhase.Existing);
        Region(document, GroundSurface.Lawn, Box(30000, 0, 32000, 2000), DesignPhase.Existing, DesignPhase.New);

        var bill = BillOfQuantities.Of(document);
        var flags = Item(bill, "5.5.3.2", "flags");
        Assert.Equal(("Site preparation; remove hard surface paving, 80mm thick; precast concrete paving flags; off site", 20.0, "m2"), (flags.Description, flags.Quantity, flags.Unit));
        Assert.Equal(new[] { patio.Id }, flags.From);
        Assert.Equal(("Site preparation; remove hard surface paving, 110mm thick; concrete paving blocks; off site", 30.0), (Item(bill, "5.5.3.2", "blocks").Description, Item(bill, "5.5.3.2", "blocks").Quantity));
        Assert.Equal("Excavation; bulk excavation to reduce levels, the sub-base of paving taken up, 100mm thick, not exceeding 2m deep", Item(bill, "5.6.1.1", "100mm").Description);
        Assert.Equal(2, Item(bill, "5.6.1.1", "100mm").Quantity);
        Assert.Equal(5, Item(bill, "5.6.1.1", "150mm").Quantity);
        Assert.Equal(7, Item(bill, "5.9.2").Quantity);
        Assert.Equal(20, Item(bill, "37.4.1").Quantity);
        Assert.Equal(2, Items(bill).Count(item => item.Rule == "5.5.3.2"));

        // The lawn laid where the patio was: the ground made up again as deep as the patio went - 50 + 30 + 100 - with topsoil, 3.6 m³ (round 262).
        var topsoil = Item(bill, "5.12.2.1.1", "where paving is taken up");
        Assert.Equal(("Imported filling; beds and voids over 50mm but not exceeding 500mm thick, 180mm finished thickness; level or to falls; topsoil, to make up the ground where paving is taken up, under turfing", 4.0),
            (topsoil.Description, topsoil.Quantity));
        Assert.DoesNotContain(Items(bill), item => item.Rule.StartsWith("35.", StringComparison.Ordinal) || item.Rule.StartsWith("3.", StringComparison.Ordinal));
    }
}
