using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>
/// The site's edges and ends (round 262): kerbs and edgings along hard surfaces' free edges (NRM2 35.1, 35.2); gates (36.5) and fences' special
/// supports - their ends, corners and gate posts (36.2), or a gate's own posts (36.3); and tree stumps grubbed up (5.3).
/// </summary>
public class SiteEdgesTests
{
    private static IEnumerable<BillItem> Items(Bill bill) => bill.Sections.SelectMany(section => section.Items);

    private static BillItem Item(Bill bill, string rule, string? containing = null) =>
        Items(bill).Single(item => item.Rule == rule && (containing is null || item.Description.Contains(containing, StringComparison.Ordinal)));

    private static Point2D[] Box(double x0, double y0, double x1, double y1) => new[] { new Point2D(x0, y0), new Point2D(x1, y0), new Point2D(x1, y1), new Point2D(x0, y1) };

    private static GroundRegion Region(BimDocument document, GroundSurface surface, Point2D[] outline, PavingLaid laid = PavingLaid.AsItsSurface)
    {
        var region = new GroundRegion { LevelId = document.Levels[0].Id, Surface = surface, Laid = laid };
        region.SetBoundary(outline);
        document.Add(region);
        return region;
    }

    private static Railing Fence(BimDocument document, string type, params Point2D[] path)
    {
        var railing = new Railing { LevelId = document.Levels[0].Id, TypeId = document.TypesOf<RailingType>().Single(each => each.Name == type).Id };
        railing.SetPath(path, Enumerable.Repeat(0.0, path.Length - 1));
        document.Add(railing);
        return railing;
    }

    private static Component Piece(BimDocument document, string type, double x, double y, double rotation = 0, DesignPhase created = DesignPhase.New, DesignPhase? demolished = null)
    {
        var kind = document.TypesOf<ComponentType>().Single(each => each.Name == type);
        var piece = new Component { TypeId = kind.Id, TypeKind = kind.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Rotation = rotation, PhaseCreated = created, PhaseDemolished = demolished };
        document.Add(piece);
        return piece;
    }

    private static object? Row(Element element, BimDocument document, string name) => element.GetInstanceParameters(document).Single(parameter => parameter.Definition.Name == name).Value;

    [Fact]
    public void KerbsAndEdgingsRunAlongWhatAHardSurfaceHasFreeOfTheBuildingAndOtherPaving()
    {
        // A house 10 x 8 m, its walls on their lines. Behind it a patio of blocks 6 x 3 m against its back wall: edged on its other three sides,
        // but for the metre a gravel path 6 x 1 m meets it - 11 m. The path in timber, but for that metre - 13 m. A drive of blocks 3 x 6 m off on
        // its own, kerbed all round - 18 m. A patio of flags, not edged; another with a steel edging said - 4 x 2 m, 12 m.
        var document = BimDocument.CreateDefault();
        var ground = document.Levels[0];
        var cavity = document.TypesOf<WallType>().First(type => type.Name == "Cavity Wall - Brick on Medium Dense Block 315mm");
        var corners = Box(0, 0, 10000, 8000);
        for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = cavity.Id, LevelId = ground.Id, UnconnectedHeight = 2700 });
        var floor = new Floor { LevelId = ground.Id, TypeId = document.TypesOf<FloorType>().First(type => type.Name == "Floor - Screed on Slab 250mm").Id };
        floor.SetBoundary(Box(157.5, 157.5, 9842.5, 7842.5));
        document.Add(floor);

        var patio = Region(document, GroundSurface.Paving, Box(0, 8000, 6000, 11000), PavingLaid.ConcreteBlocks);
        var path = Region(document, GroundSurface.Gravel, Box(6000, 9000, 12000, 10000));
        var drive = Region(document, GroundSurface.Driveway, Box(12000, -6000, 15000, 0));
        Region(document, GroundSurface.Paving, Box(20000, 0, 24000, 2000));
        var edged = Region(document, GroundSurface.Paving, Box(20000, 5000, 24000, 7000));
        edged.Edging = PavingEdging.SteelEdging;

        var bill = BillOfQuantities.Of(document);
        var edgings = Item(bill, "35.2.1", "precast");
        Assert.Equal(("Edgings; precast concrete edgings to BS EN 1340, 50 x 150mm round top, straight; bedded and haunched in concrete on a concrete foundation 150 x 100mm", 11.0, "m"),
            (edgings.Description, edgings.Quantity, edgings.Unit));
        Assert.Equal(new[] { patio.Id }, edgings.From);
        Assert.Equal(("Edgings; treated softwood edging boards, 25 x 150mm, straight; fixed to 50 x 50 x 450mm treated softwood pegs at not more than 1m centres", 13.0),
            (Item(bill, "35.2.1", "softwood").Description, Item(bill, "35.2.1", "softwood").Quantity));
        Assert.Equal(new[] { path.Id }, Item(bill, "35.2.1", "softwood").From);
        var kerbs = Item(bill, "35.1.1");
        Assert.Equal(("Kerbs; precast concrete kerbs to BS EN 1340, 125 x 255mm half battered, straight; bedded and haunched in concrete on a concrete foundation 300 x 150mm", 18.0),
            (kerbs.Description, kerbs.Quantity));
        Assert.Equal(new[] { drive.Id }, kerbs.From);
        Assert.Equal(12, Item(bill, "35.2.1", "steel").Quantity);
        Assert.Equal(new[] { edged.Id }, Item(bill, "35.2.1", "steel").From);
        Assert.DoesNotContain(bill.NotMeasured, note => note.StartsWith("Kerbs", StringComparison.Ordinal));

        // In Properties, beside its make-up, and said in it; kept with the project and carried by a copy.
        Assert.Equal("As Its Surface", Row(patio, document, "Edged With"));
        Assert.Equal("concrete paving blocks 60mm thick, on 30mm of sharp sand, on 100mm of Type 1 granular sub-base; edged with precast concrete edgings to BS EN 1340, 50 x 150mm round top",
            Row(patio, document, "Made Up Of"));
        Assert.EndsWith("; no edging", (string)Row(Region(document, GroundSurface.Paving, Box(30000, 0, 31000, 1000)), document, "Made Up Of")!, StringComparison.Ordinal);
        Assert.True(patio.GetInstanceParameters(document).Single(parameter => parameter.Definition.Name == "Edged With").TrySet("None"));
        Assert.Equal(PavingEdging.None, patio.Edging);
        Assert.DoesNotContain(Items(BillOfQuantities.Of(document)), item => item.Rule == "35.2.1" && item.From.Contains(patio.Id));
        var again = ProjectFile.FromJson(ProjectFile.ToJson(document));
        Assert.Equal((PavingEdging.None, PavingEdging.SteelEdging, PavingEdging.AsItsSurface),
            (again.Elements.OfType<GroundRegion>().Single(region => region.Id == patio.Id).Edging, again.Elements.OfType<GroundRegion>().Single(region => region.Id == edged.Id).Edging,
                again.Elements.OfType<GroundRegion>().Single(region => region.Id == path.Id).Edging));
        Assert.Equal(PavingEdging.SteelEdging, Assert.IsType<GroundRegion>(ElementCopy.Clone(edged)).Edging);

        // A lawn has none to say.
        Assert.DoesNotContain(Region(document, GroundSurface.Lawn, Box(40000, 0, 42000, 2000)).GetInstanceParameters(document), parameter => parameter.Definition.Name == "Edged With");
    }

    [Fact]
    public void GatesAreTakenOutOfTheirFencesAndHungOnTheirGatePosts()
    {
        // A close-board fence 20 m with its gate, 900 wide, in it: 19.1 m of fence, a post each side of the gate and at each end. Two picket fences
        // 4.5 m long with a picket gate 1 m wide between them: their ends at the gate its posts, their far ends end posts. A mesh fence turning a
        // corner, and two more meeting at one: two corners, four ends. A pair of steel gates standing on their own; an old gate taken off.
        var document = BimDocument.CreateDefault();
        Fence(document, "Fence 1800 - Close Board Timber", new Point2D(0, 0), new Point2D(20000, 0));
        var gate = Piece(document, "Gate - Timber Close Board, 900", 5000, 0);
        Fence(document, "Fence 1200 - Timber Picket", new Point2D(0, 5000), new Point2D(4500, 5000));
        Fence(document, "Fence 1200 - Timber Picket", new Point2D(5500, 5000), new Point2D(10000, 5000));
        Piece(document, "Gate - Timber Picket, 1000", 5000, 5000);
        Fence(document, "Fence 1800 - Steel Mesh", new Point2D(0, 10000), new Point2D(10000, 10000), new Point2D(10000, 15000));
        Fence(document, "Fence 1800 - Steel Mesh", new Point2D(0, 20000), new Point2D(8000, 20000));
        Fence(document, "Fence 1800 - Steel Mesh", new Point2D(8000, 20000), new Point2D(8000, 26000));
        Piece(document, "Gate - Steel, Pair 3000", 30000, 0);
        var old = Piece(document, "Gate - Timber Picket, 1000", 40000, 0, created: DesignPhase.Existing, demolished: DesignPhase.New);

        var bill = BillOfQuantities.Of(document);
        Assert.Equal(19, Item(bill, "36.1.1.1", "Close Board").Quantity);
        Assert.Equal(9, Item(bill, "36.1.1.1", "Picket").Quantity);
        Assert.Equal(("Gates; Gate - Timber Close Board, 900; 1800mm high, 900mm wide", 1.0, "nr"),
            (Item(bill, "36.5.1.1", "Close Board").Description, Item(bill, "36.5.1.1", "Close Board").Quantity, Item(bill, "36.5.1.1", "Close Board").Unit));
        Assert.Equal(new[] { gate.Id }, Item(bill, "36.5.1.1", "Close Board").From);
        Assert.Equal(3, Items(bill).Where(item => item.Rule == "36.5.1.1").Sum(item => item.Quantity));

        var closeBoard = "Extra over fencing for special supports; Fence 1800 - Close Board Timber; 100mm, 1800mm high, 600mm deep";
        Assert.Equal(2, Item(bill, "36.2.1.3", "Close Board").Quantity);
        Assert.Equal($"{closeBoard}; integral gate posts", Item(bill, "36.2.1.3", "Close Board").Description);
        Assert.Equal(2, Item(bill, "36.2.1.1", "Close Board").Quantity);
        Assert.Equal($"{closeBoard}; end posts", Item(bill, "36.2.1.1", "Close Board").Description);
        Assert.Equal(2, Item(bill, "36.2.1.3", "Picket").Quantity);
        Assert.Equal(2, Item(bill, "36.2.1.1", "Picket").Quantity);
        Assert.Equal(4, Item(bill, "36.2.1.1", "Mesh").Quantity);
        Assert.Equal(("Extra over fencing for special supports; Fence 1800 - Steel Mesh; 60mm, 1800mm high, 600mm deep; angle or corner posts", 2.0),
            (Item(bill, "36.2.1.2").Description, Item(bill, "36.2.1.2").Quantity));
        Assert.Equal(("Independent gate posts; 150mm, 1800mm high, 750mm deep", 2.0), (Item(bill, "36.3.1").Description, Item(bill, "36.3.1").Quantity));

        // The old gate taken off; no gate a fitting or a fixture, nor its removal an alteration.
        var removed = Item(bill, "5.5.4.1");
        Assert.Equal(("Site preparation; remove specific items; gate, Gate - Timber Picket, 1000, 1200mm high, 1000mm wide; off site", 1.0), (removed.Description, removed.Quantity));
        Assert.Equal(new[] { old.Id }, removed.From);
        Assert.DoesNotContain(Items(bill), item => item.Rule.StartsWith("32.", StringComparison.Ordinal) || item.Rule.StartsWith("4.", StringComparison.Ordinal));
        Assert.DoesNotContain(bill.NotMeasured, note => note.StartsWith("Fencing", StringComparison.Ordinal));

        // Turned across the fence, it is not in it: a gate of its own, on posts of its own.
        gate.Rotation = 90;
        bill = BillOfQuantities.Of(document);
        Assert.Equal(20, Item(bill, "36.1.1.1", "Close Board").Quantity);
        Assert.Equal(4, Items(bill).Where(item => item.Rule == "36.3.1").Sum(item => item.Quantity));
    }

    [Fact]
    public void AFenceDrawnInTwoRunsIsOneFenceAndAGateInItBreaksIt()
    {
        // A close-board fence drawn in two runs meeting in a line - 5 m, then 7 m turning a corner and 4 m on: two ends and the corner, no post
        // where the runs meet.
        var document = BimDocument.CreateDefault();
        var west = Fence(document, "Fence 1800 - Close Board Timber", new Point2D(0, 0), new Point2D(5000, 0));
        var east = Fence(document, "Fence 1800 - Close Board Timber", new Point2D(5000, 0), new Point2D(12000, 0), new Point2D(12000, 4000));
        var picket = Fence(document, "Fence 1200 - Timber Picket", new Point2D(0, 10000), new Point2D(4500, 10000));
        var bill = BillOfQuantities.Of(document);
        Assert.Equal(16, Item(bill, "36.1.1.1", "Close Board").Quantity);
        Assert.Equal(2, Item(bill, "36.2.1.1", "Close Board").Quantity);
        Assert.Equal(1, Item(bill, "36.2.1.2", "Close Board").Quantity);

        // A gate 900 wide on the join: 450 out of each run, hung on a post of each; the fence built open either side of it, its posts outside the
        // gate's leaves - the close-board posts 100 square, so 500 either side of its middle.
        var gate = Piece(document, "Gate - Timber Close Board, 900", 5000, 0);
        Piece(document, "Gate - Timber Picket, 1000", 5000, 10000);
        bill = BillOfQuantities.Of(document);
        Assert.Equal(15, Item(bill, "36.1.1.1", "Close Board").Quantity);
        Assert.Equal(2, Item(bill, "36.2.1.3", "Close Board").Quantity);
        Assert.Equal((2.0, 1.0), (Item(bill, "36.2.1.1", "Close Board").Quantity, Item(bill, "36.2.1.2", "Close Board").Quantity));
        Assert.Equal(new[] { (new Point2D(0, 0), new Point2D(4500, 0)) }, Railings.Segments(document, west));
        Assert.Equal(new[] { (new Point2D(5500, 0), new Point2D(12000, 0)), (new Point2D(12000, 0), new Point2D(12000, 4000)) }, Railings.Segments(document, east));
        Assert.DoesNotContain(Railings.Posts(document, east, Railings.TypeOf(document, east)), post => post.X > 4500 && post.X < 5500 && post.Y == 0);
        Assert.Equal(new[] { gate }, Railings.GatesIn(document, west).Select(each => each.Gate));

        // The picket gate just past the picket fence's end leaves it as it is drawn: hung on the fence's end, closing on a post of its own.
        Assert.Equal(new[] { (new Point2D(0, 10000), new Point2D(4500, 10000)) }, Railings.Segments(document, picket));
        Assert.Equal((1.0, 1.0), (Item(bill, "36.2.1.3", "Picket").Quantity, Item(bill, "36.2.1.1", "Picket").Quantity));
        Assert.Equal(("Independent gate posts; 100mm, 1200mm high, 600mm deep", 1.0), (Item(bill, "36.3.1").Description, Item(bill, "36.3.1").Quantity));

        // Turned across the fence, the gate is not in it: the fence built as drawn.
        gate.Rotation = 90;
        Assert.Equal(new[] { (new Point2D(0, 0), new Point2D(5000, 0)) }, Railings.Segments(document, west));
    }

    [Fact]
    public void AGateAndAStumpAreDrawnAsWhatTheyAre()
    {
        var document = BimDocument.CreateDefault();
        var gate = document.TypesOf<ComponentType>().Single(type => type.Name == "Gate - Steel, Pair 3000");
        var single = document.TypesOf<ComponentType>().Single(type => type.Name == "Gate - Timber Close Board, 900");
        var stump = document.TypesOf<ComponentType>().Single(type => type.Name == "Tree Stump");

        // A pair of leaves swinging out, and one; the stump's rings, round.
        var frame = new ComponentModel.Frame(new Point2D(0, 0), Vector2D.UnitX, 0);
        Assert.Equal(1 + 2 * 2, ComponentModel.PlanOutlines(gate, frame).Count);
        Assert.Equal(1 + 2, ComponentModel.PlanOutlines(single, frame).Count);
        Assert.Equal(2, ComponentModel.Parts(gate).Count(part => part.Top == gate.Height));

        // Ledged at foot, middle and head; latched where it shuts - a pair where its leaves meet, one against its post.
        Assert.Equal((6, 3), (ComponentModel.Parts(gate).Count(part => part.Back < -gate.Depth / 4 && part.Finish != ComponentModel.PartFinish.Dark),
            ComponentModel.Parts(single).Count(part => part.Back < -single.Depth / 4 && part.Finish != ComponentModel.PartFinish.Dark)));
        Assert.Equal(new[] { (-125.0, -5.0), (5.0, 125.0) }, ComponentModel.Parts(gate).Where(part => part.Finish == ComponentModel.PartFinish.Dark).Select(part => (part.From, part.To)));
        Assert.Equal(new[] { (325.0, 445.0) }, ComponentModel.Parts(single).Where(part => part.Finish == ComponentModel.PartFinish.Dark).Select(part => (part.From, part.To)));
        Assert.True(ComponentModel.PlanOutlines(stump, frame)[0].Count > 4);

        // Coded and made of what they are; the stump no product, and its diameter at the top its own to say.
        Assert.Equal(("Pr_30_59_34", "Powder-coated steel", "Timber"), (gate.ClassificationCode, gate.MadeOf, single.MadeOf));
        Assert.Equal(string.Empty, stump.MadeOf);
        Assert.Equal(600.0, stump.GetTypeParameters(document).Single(parameter => parameter.Definition.Name == "Stem Diameter").Value);
        Assert.DoesNotContain(stump.GetTypeParameters(document), parameter => parameter.Definition.Name == "Botanical Name");
    }

    [Fact]
    public void StumpsAreGrubbedUpByTheirGirthAtTheTop()
    {
        // A house's slab with topsoil stripped round it; the library's stump - 600 across, 1,885 round - grubbed up, a small one of 120 across with
        // the site's clearance, and one kept.
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.TopsoilDepth = 150;
        var floor = new Floor { LevelId = document.Levels[0].Id, TypeId = document.TypesOf<FloorType>().First(type => type.Name == "Floor - Screed on Slab 250mm").Id };
        floor.SetBoundary(Box(0, 0, 10000, 8000));
        document.Add(floor);
        var stump = Piece(document, "Tree Stump", 15000, 0, created: DesignPhase.Existing, demolished: DesignPhase.New);
        var library = document.TypesOf<ComponentType>().Single(type => type.Name == "Tree Stump");
        var small = (ComponentType)library.Duplicate("Tree Stump - Small");
        small.StemDiameter = 120;
        document.AddType(small);
        document.Add(new Component { TypeId = small.Id, TypeKind = small.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(18000, 0), PhaseCreated = DesignPhase.Existing, PhaseDemolished = DesignPhase.New });
        Piece(document, "Tree Stump", 20000, 0, created: DesignPhase.Existing);

        var bill = BillOfQuantities.Of(document);
        var grubbed = Item(bill, "5.3.2.1");
        Assert.Equal(("Removing tree stumps; girth 1,500mm to 3,000mm, at the top, from its diameter; grubbing up the roots, filling voids with excavated material", 1.0, "nr"),
            (grubbed.Description, grubbed.Quantity, grubbed.Unit));
        Assert.Equal(new[] { stump.Id }, grubbed.From);
        Assert.EndsWith("where the topsoil is stripped for the work, including 1 tree stump under 500mm girth", Item(bill, "5.4.1.1").Description, StringComparison.Ordinal);
        Assert.Equal(("5.3.1.1", "500mm to 1,500mm"), BillOfQuantities.TreeGirth(1500, stump: true));
        Assert.DoesNotContain(Items(bill), item => item.Rule.StartsWith("5.2.", StringComparison.Ordinal) || item.Rule.StartsWith("37.", StringComparison.Ordinal) || item.Rule.StartsWith("4.", StringComparison.Ordinal));

        // A stump of no diameter cannot be measured, and says so.
        small.StemDiameter = 0;
        Assert.Contains("Tree Stump - Small: its diameter at the top is not given, so its girth is not known - give it to measure grubbing it up (5.3)", BillOfQuantities.Of(document).NotMeasured);
    }
}
