using System.Windows;
using BIMDesigner.Core;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using BIMDesigner.UI;
using BIMDesigner.UI.Controls;
using Xbim.Ifc4.Interfaces;
using Xbim.Ifc4.ProductExtension;
using Xbim.Ifc4.SharedBldgElements;

namespace BIMDesigner.Tests;

/// <summary>
/// The timber frames of floors and roofs in a building (round 251): onto its walls, checked, shown, saved, copied, billed, exported, and
/// kept clear of by its services.
/// </summary>
[Collection("Wpf")]
public class FramedBuildingTests
{
    private const string Cavity = "Cavity Wall - Brick on Medium Dense Block 315mm", Studs = "Timber Frame - Siding 183mm";

    /// <summary>A storey of four walls, so wide and deep from middle to middle, 3 m high.</summary>
    private static (BimDocument Document, List<Wall> Walls) Box(double width, double depth, string wallType = Cavity, bool us = false)
    {
        var document = BimDocument.CreateDefault();
        if (us) document.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        var type = document.TypesOf<WallType>().First(t => t.Name == wallType);
        var corners = new[] { new Point2D(0, 0), new Point2D(width, 0), new Point2D(width, depth), new Point2D(0, depth) };
        var walls = Enumerable.Range(0, 4).Select(i => new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000, Flipped = true }).ToList();
        foreach (var wall in walls) document.Add(wall);
        return (document, walls);
    }

    /// <summary>A timber floor over it, drawn to its walls' faces, its top 3 m up.</summary>
    private static Floor Over(BimDocument document, double width, double depth, double face, string type = "Floor - Timber 220mm")
    {
        var floor = new Floor { LevelId = document.Levels[0].Id, HeightOffset = 3000, TypeId = document.TypesOf<FloorType>().First(t => t.Name == type).Id };
        floor.SetBoundary(new[] { new Point2D(face, face), new Point2D(width - face, face), new Point2D(width - face, depth - face), new Point2D(face, depth - face) });
        document.Add(floor);
        return floor;
    }

    /// <summary>A roof on it: gabled to its short sides or hipped, 450 out past its walls' faces.</summary>
    private static Roof Roofed(BimDocument document, List<Wall> walls, double width, double depth, bool hipped = false, double pitch = 35, string type = "Roof - Slate on Timber Rafters 150mm")
    {
        var past = document.GetWallType(walls[0])!.Width / 2 + 450;
        var roof = new Roof { LevelId = document.Levels[0].Id, HeightOffset = 3000, TypeId = document.TypesOf<RoofType>().First(t => t.Name == type).Id };
        roof.SetBoundary(new[] { new Point2D(-past, -past), new Point2D(width + past, -past), new Point2D(width + past, depth + past), new Point2D(-past, depth + past) });
        roof.SetEdges(Enumerable.Range(0, 4).Select(i => new RoofEdge { DefinesSlope = hipped || i % 2 == 0, SlopeDegrees = pitch, WallId = walls[i].Id, OnLeftOfWall = false, Overhang = 450 }));
        document.Add(roof);
        return roof;
    }

    private static SlabFraming Frame(BimDocument document, Slab slab)
    {
        Assert.Null(SlabFramings.WhyNot(document, slab));
        var framing = SlabFramings.New(document, slab);
        document.Add(framing);
        return framing;
    }

    private static List<FrameMember> Of(BimDocument document, SlabFraming framing, params FrameRole[] roles) =>
        SlabFramings.Layout(document, framing).Where(member => roles.Contains(member.Role)).ToList();

    // ---- onto its walls -----------------------------------------------------------------------

    [Fact]
    public void JoistsGoIntoABlockLeafAndStandClearOfTheWallTheyRunBeside()
    {
        // The wall's middle 157.5 from its plaster, the plaster 15: the block's face 142.5 in from the middle.
        var (document, walls) = Box(6315, 4315);
        Assert.Equal(15, document.GetWallType(walls[0])!.Structure.Layers[^1].Thickness);
        var framing = Frame(document, Over(document, 6315, 4315, 157.5));
        Assert.False(framing.RimJoists);

        // The short way, 4315 - 2 x 142.5 = 4030 clear, 90 into the block each end.
        var joists = Of(document, framing, FrameRole.Joist);
        Assert.All(joists, joist => Assert.Equal(4210, joist.Length, 1));
        Assert.All(joists, joist => Assert.Equal(52.5, Math.Min(joist.From.Y, joist.To.Y), 1));

        // The first and last 50 off the block beside them: 142.5 + 50 + 23.5 in.
        Assert.Equal(216, joists.Min(joist => joist.From.X), 1);
        Assert.Equal(6315 - 216, joists.Max(joist => joist.From.X), 1);
        Assert.Equal(4030, SlabFramings.LongestSpan(document, framing), 1);

        // 47 x 170 C24 at 400 does not go 4030; 47 x 195, in a deeper floor, does.
        var said = Assert.Single(SlabFramings.Problems(document, framing), problem => problem.Contains("span"));
        Assert.Contains("BS EN 1995-1-1", said);
        Assert.Contains("47 x 195 C24 at 400", said);
        Assert.Contains("deeper build-up", said);
        Assert.Contains(Warnings.Regulations(document), warning => warning.Said.Contains("Its joists span"));

        // Closer, they do.
        framing.Spacing = 300;
        Assert.DoesNotContain(SlabFramings.Problems(document, framing), problem => problem.Contains("span"));
    }

    [Fact]
    public void JoistsRunOutOverAStudWallToARim()
    {
        var (document, walls) = Box(6096, 3000, Studs, us: true);
        var type = document.GetWallType(walls[0])!;
        var core = type.Structure.GetLayerOffsets().First(entry => entry.Layer.Function == Core.Materials.LayerFunction.Structure);
        var outer = type.Width / 2 - core.Start;
        var framing = Frame(document, Over(document, 6096, 3000, type.Width / 2));

        Assert.True(framing.RimJoists);
        Assert.Equal(406.4, framing.Spacing);
        var rims = Of(document, framing, FrameRole.RimJoist);
        Assert.Equal(2, rims.Count);
        Assert.All(rims, rim => Assert.Equal(6096 + 2 * outer, rim.Length, 0));

        // The joists between the rims, 38 less each end.
        Assert.All(Of(document, framing, FrameRole.Joist), joist => Assert.Equal(3000 + 2 * outer - 76, joist.Length, 0));
        Assert.Equal("Meets the rules checked: spans, bearings, ties and openings", SlabFramings.Verdict(document, framing));
    }

    [Fact]
    public void JoistsAtAnInsideCornerReachTheWallTheyEndOn()
    {
        // An L, its joists all along x: those ending on the short wall at x 5500 beside the wing's corner go into its block as the rest do.
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<WallType>().First(t => t.Name == Cavity);
        (double X, double Y)[] corners = { (0, 0), (9500, 0), (9500, 4300), (5500, 4300), (5500, 7900), (0, 7900) };
        for (var i = 0; i < 6; i++)
            document.Add(new Wall { Start = new Point2D(corners[i].X, corners[i].Y), End = new Point2D(corners[(i + 1) % 6].X, corners[(i + 1) % 6].Y), TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000, Flipped = true });
        document.Add(new Wall { Start = new Point2D(5500, 0), End = new Point2D(5500, 4300), TypeId = document.TypesOf<WallType>().First(t => t.Name == "Block Wall - Dense 100mm").Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 2780, StructuralUsage = StructuralUsage.Bearing });

        const double face = 157.5;
        var floor = new Floor { LevelId = document.Levels[0].Id, HeightOffset = 3000, SpanDirection = 0, TypeId = document.TypesOf<FloorType>().First(t => t.Name == "Floor - Timber 220mm").Id };
        floor.SetBoundary(new[] { new Point2D(face, face), new Point2D(9500 - face, face), new Point2D(9500 - face, 4300 - face), new Point2D(5500 - face, 4300 - face), new Point2D(5500 - face, 7900 - face), new Point2D(face, 7900 - face) });
        document.Add(floor);
        var framing = Frame(document, floor);

        foreach (var spacing in new[] { 400.0, 300, 230 })
        {
            framing.Spacing = spacing;
            Assert.DoesNotContain(SlabFramings.Problems(document, framing), problem => problem.Contains("nothing holds"));

            // Past the corner: from 90 into the block at one side to 90 into it at the other, 5500 - 2 x 142.5 + 180.
            var there = Of(document, framing, FrameRole.Joist).Where(joist => joist.From.Y > 4300 && joist.Length > 1000).ToList();
            Assert.NotEmpty(there);
            Assert.All(there, joist => Assert.Equal(5395, joist.Length, 1));
        }
    }

    [Fact]
    public void ARoofIsFramedDownToItsWallsAndOneTheyStopShortOfSaysSo()
    {
        // At 35 degrees, bearing on the walls' outer faces at 3000. The plate, 97 on the block's inside, starts 157.5 + 142.5 - 97 = 203 in:
        // 203 tan 35 = 142.1 up, and the rafters' undersides 10 / cos 35 = 12.2 over the roof's. A plate 47 thick is 107 over the walls' tops.
        var (document, walls) = Box(8000, 6000);
        var roof = Roofed(document, walls, 8000, 6000);
        var framing = Frame(document, roof);
        var level = 3000 + 203 * Math.Tan(35 * Math.PI / 180) + 10 / Math.Cos(35 * Math.PI / 180);
        Assert.Equal(3154.35, level, 2);
        Assert.All(Of(document, framing, FrameRole.WallPlate), plate => Assert.Equal(level, plate.Level!.Value, 2));
        Assert.All(Of(document, framing, FrameRole.CeilingJoist), joist => Assert.Equal(level + joist.Section.Depth, joist.Level!.Value, 2));
        Assert.Contains(SlabFramings.Problems(document, framing), problem => problem.Contains("stop up to 107 short of its rafters and the plate under them"));

        // Attached, they come up to it.
        foreach (var wall in walls) wall.TopAttachedTo = roof.Id;
        Assert.DoesNotContain(SlabFramings.Problems(document, framing), problem => problem.Contains("short"));

        // Clear between the blocks' insides on plan, less the ridge board's half: 3000 - 142.5 - 23.5.
        Assert.Equal(2834, SlabFramings.LongestSpan(document, framing), 0);
    }

    [Fact]
    public void ARoofDrawnByLinesFindsTheWallsUnderIt()
    {
        // The same outline drawn, not picked off the walls: it bears at its edges, 450 out, so passes 450 tan 35 higher over the walls.
        var (document, walls) = Box(8000, 6000);
        var roof = Roofed(document, walls, 8000, 6000);
        var picked = Frame(document, roof);
        var (joists, level) = (Of(document, picked, FrameRole.CeilingJoist), Of(document, picked, FrameRole.WallPlate)[0].Level!.Value);

        roof.SetEdges(roof.Edges.Select(edge => new RoofEdge { DefinesSlope = edge.DefinesSlope, SlopeDegrees = edge.SlopeDegrees }).ToList());
        var plates = Of(document, picked, FrameRole.WallPlate);
        Assert.Equal(2 * 8000, plates.Sum(plate => plate.Length), 1);
        Assert.All(plates, plate => Assert.Equal(level + 450 * Math.Tan(35 * Math.PI / 180), plate.Level!.Value, 2));
        var there = Of(document, picked, FrameRole.CeilingJoist);
        Assert.Equal(joists.Count, there.Count);
        Assert.Equal(joists[0].Length, there[0].Length, 1);
        Assert.Contains(SlabFramings.Problems(document, picked), problem => problem.Contains("Attach Top"));
    }

    [Fact]
    public void RaftersOffAValleyBearOnTheWallTheyComeInOver()
    {
        // An L, gabled at one end. The wing, 6300 deep, is the widest: from its block's inside to its ridge board 6300 / 2 - 142.5 - 23.5 =
        // 2984 on plan, and no further for a jack that starts in the valley out past the wall.
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<WallType>().First(t => t.Name == Cavity);
        (double X, double Y)[] corners = { (0, 0), (10500, 0), (10500, 6300), (5500, 6300), (5500, 9900), (0, 9900) };
        var walls = Enumerable.Range(0, 6).Select(i => new Wall { Start = new Point2D(corners[i].X, corners[i].Y), End = new Point2D(corners[(i + 1) % 6].X, corners[(i + 1) % 6].Y), TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000, Flipped = true }).ToList();
        foreach (var wall in walls) document.Add(wall);
        const double out_ = 557.5;
        var roof = new Roof { LevelId = document.Levels[0].Id, HeightOffset = 3000, TypeId = document.TypesOf<RoofType>().First(t => t.Name == "Roof - Insulated Slate on Rafters 230mm").Id };
        roof.SetBoundary(new[] { new Point2D(-out_, -out_), new Point2D(10500 + out_, -out_), new Point2D(10500 + out_, 6300 + out_), new Point2D(5500 + out_, 6300 + out_), new Point2D(5500 + out_, 9900 + out_), new Point2D(-out_, 9900 + out_) });
        roof.SetEdges(Enumerable.Range(0, 6).Select(i => new RoofEdge { DefinesSlope = i != 4, SlopeDegrees = 40, Overhang = 400, WallId = walls[i].Id, OnLeftOfWall = false }));
        document.Add(roof);
        var framing = Frame(document, roof);
        Assert.NotEmpty(Of(document, framing, FrameRole.ValleyRafter));
        Assert.Equal(2984, SlabFramings.LongestSpan(document, framing), 0);

        // The wing's ceiling joists run on under the main block's rafters, with no wall at their ends there.
        foreach (var wall in walls) wall.TopAttachedTo = roof.Id;
        Assert.Equal(2984, SlabFramings.LongestSpan(document, framing), 0);
        Assert.Contains(SlabFramings.Problems(document, framing), problem => problem.StartsWith("15 ceiling joists have ends nothing holds"));

        // A block wall across under them, built up to the roof: they end on it, and all is met.
        var across = new Wall { Start = new Point2D(5500, 0), End = new Point2D(5500, 6300), TypeId = document.TypesOf<WallType>().First(t => t.Name == "Block Wall - Dense 100mm").Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000, StructuralUsage = StructuralUsage.Bearing, TopAttachedTo = roof.Id };
        document.Add(across);
        Assert.All(Of(document, framing, FrameRole.CeilingJoist).Where(joist => joist.From.Y < 6300 && joist.To.Y < 6300 && Math.Abs(joist.From.Y - joist.To.Y) < 1), joist => Assert.Equal(5550, Math.Max(joist.From.X, joist.To.X), 0));
        Assert.Equal("Meets the rules checked: spans, bearings, ties and openings", SlabFramings.Verdict(document, framing));
    }

    [Fact]
    public void AStairStandsOnTheTrimmersRoundItsOpening()
    {
        var (document, _) = Box(8000, 6000);
        document.Levels[1].Elevation = 3000;
        var floor = Over(document, 8000, 6000, 157.5);
        floor.LevelId = document.Levels[1].Id;
        floor.HeightOffset = 0;
        var stair = new Stair { TypeId = document.TypesOf<StairType>().First(t => t.Construction == StairConstruction.Timber).Id, LevelId = document.Levels[0].Id, TopLevelId = document.Levels[1].Id, Start = new Point2D(3000, 1200), Angle = 90, Width = 900 };
        document.Add(stair);
        var framing = Frame(document, floor);
        Assert.NotEmpty(Of(document, framing, FrameRole.Trimmer));
        Assert.NotEmpty(Of(document, framing, FrameRole.Header));

        List<Clash> Found() => ClashDetective.Defaults().SelectMany(test => ClashDetective.Run(document, test, new DateTime(2026, 12, 21))).Where(clash => clash.ElementA == framing.Id || clash.ElementB == framing.Id).ToList();
        Assert.Empty(Found());

        // With no opening made for it, it runs through the joists.
        stair.CutsFloorAbove = false;
        Assert.Contains(Found(), clash => clash.ElementA == stair.Id || clash.ElementB == stair.Id);
    }

    [Fact]
    public void ARoofsFeetAreTiedOrItsProblemIsSaid()
    {
        var (document, walls) = Box(8000, 6000);
        var roof = Roofed(document, walls, 8000, 6000);
        var framing = Frame(document, roof);

        // Ceiling joists across, and plates on the block: nothing about thrust.
        Assert.Equal(RafterTies.CeilingJoists, framing.Ties);
        Assert.NotEmpty(Of(document, framing, FrameRole.CeilingJoist));
        var plates = Of(document, framing, FrameRole.WallPlate);
        Assert.Equal(2, plates.Select(plate => Math.Round(plate.From.Y)).Distinct().Count());
        Assert.Equal(2 * 8000, plates.Sum(plate => plate.Length), 1);
        Assert.DoesNotContain(SlabFramings.Problems(document, framing), problem => problem.Contains("push"));

        framing.Ties = RafterTies.None;
        Assert.Contains(SlabFramings.Problems(document, framing), problem => problem.Contains("push"));
    }

    [Fact]
    public void AnEavesRafterTailsAreTheFramesOwn()
    {
        var (document, walls) = Box(8000, 6000);
        var roof = Roofed(document, walls, 8000, 6000);
        var type = document.TypesOf<EaveType>().Single(each => each.Name == "Eave - Open, Rafters 47 x 150 at 400");
        var eave = new Eave { RoofId = roof.Id, LevelId = roof.LevelId, TypeId = type.Id };
        eave.EdgeIds.AddRange(Eaves.EaveEdges(document, roof));
        document.Add(eave);

        var framing = Frame(document, roof);
        framing.Spacing = 600;
        var rafters = Of(document, framing, FrameRole.Rafter);
        var strips = Eaves.Strips(document, eave);
        Assert.Equal(2, strips.Count);
        foreach (var strip in strips)
        {
            var stations = Eaves.RafterStations(strip, type).Select(at => Math.Round((strip.A + strip.Along * at).X, 1)).OrderBy(x => x).ToList();
            var own = rafters.Where(rafter => Math.Abs(rafter.From.Y - strip.A.Y) < 5).Select(rafter => Math.Round(rafter.From.X, 1)).OrderBy(x => x).ToList();
            Assert.Equal(own, stations);
        }

        Assert.Equal(rafters.Count, Eaves.RafterCount(document, eave));

        // The frame stops at the wall's face, where the eave takes its rafters on.
        var mesh = SlabFramings.Mesh(document, framing)!;
        Assert.Equal(-document.GetWallType(walls[0])!.Width / 2, mesh.Bounds()!.Value.Min.Y, 0);
    }

    // ---- shown --------------------------------------------------------------------------------

    [Fact]
    public void TheFrameIsShownWhereItsLayerWas()
    {
        var (document, walls) = Box(8000, 6000);
        var floor = Over(document, 8000, 6000, 157.5);
        var roof = Roofed(document, walls, 8000, 6000, type: "Roof - Insulated Slate on Rafters 230mm");
        int Layers(Slab slab) => ModelMeshBuilder.Build(document).Count(mesh => mesh.ElementId == slab.Id);
        var (floorLayers, roofLayers) = (Layers(floor), Layers(roof));

        var (joists, rafters) = (Frame(document, floor), Frame(document, roof));
        Assert.Equal(floorLayers - 1, Layers(floor));
        Assert.Equal(roofLayers - 1, Layers(roof));
        foreach (var framing in new[] { joists, rafters })
        {
            var mesh = Assert.Single(ModelMeshBuilder.Build(document), each => each.ElementId == framing.Id);
            Assert.Equal(MeshKind.Framing, mesh.Kind);
        }

        // Its category off, the layer is back and the frame gone.
        var without = ModelMeshBuilder.Build(document, element => element is not SlabFraming);
        Assert.Equal(floorLayers, without.Count(mesh => mesh.ElementId == floor.Id));
        Assert.DoesNotContain(without, mesh => mesh.ElementId == joists.Id);

        // A section along the building cuts the joists across, each 47 wide and 170 deep, the space between them left; and the rafters, the
        // insulation between them behind.
        var marker = new SectionMarker { LevelId = document.Levels[0].Id, Start = new Point2D(-2000, 2500), End = new Point2D(10000, 2500) };
        var drawing = SectionProjection.Build(document, marker).Pieces.Where(piece => piece.Depth == SectionDepth.Cut).ToList();
        var cut = drawing.Where(piece => piece.ElementId == joists.Id).ToList();
        Assert.Equal(Of(document, joists, FrameRole.Joist).Count, cut.Count);
        Assert.All(cut, piece => Assert.Equal((47.0, 170.0), (Math.Round(piece.Bounds.Width, 1), Math.Round(piece.Bounds.Height, 1))));
        Assert.DoesNotContain(drawing, piece => piece.ElementId == floor.Id && piece.Description == "Air Cavity");
        Assert.Contains(drawing, piece => piece.ElementId == rafters.Id);
        Assert.Contains(drawing, piece => piece.ElementId == roof.Id && piece.Description == "Timber Rafters with PIR Between");
    }

    // ---- kept ---------------------------------------------------------------------------------

    [Fact]
    public void ItIsSavedAndCopiedWithWhatItFrames()
    {
        var (document, walls) = Box(8000, 6000);
        var roof = Roofed(document, walls, 8000, 6000);
        var framing = Frame(document, roof);
        framing.Section = "75 x 195 C16";
        framing.Spacing = 450;
        framing.TrimmerPlies = 3;
        framing.RidgeBoard = false;
        framing.Ties = RafterTies.CollarTies;
        framing.TieSection = "47 x 122 C24";
        framing.WallPlates = false;
        framing.Strutting = false;
        framing.Turned = framing.RimJoists = true;
        framing.Mark = "R1";

        var back = ProjectFile.FromJson(ProjectFile.ToJson(document));
        var read = Assert.Single(back.All<SlabFraming>());
        Assert.Equal((framing.Id, roof.Id, "75 x 195 C16", 450.0, 3, false), (read.Id, read.HostId, read.Section, read.Spacing, read.TrimmerPlies, read.RidgeBoard));
        Assert.Equal((RafterTies.CollarTies, "47 x 122 C24", false, false, true, true, "R1"), (read.Ties, read.TieSection, read.WallPlates, read.Strutting, read.Turned, read.RimJoists, read.Mark));
        Assert.Equal(SlabFramings.Layout(document, framing).Count, SlabFramings.Layout(back, read).Count);

        // One whose roof is gone, or a second on one roof, is not read.
        back.Remove(back.All<Roof>().Single());
        Assert.Empty(ProjectFile.FromJson(ProjectFile.ToJson(back)).All<SlabFraming>());

        // Copied with its roof, it frames the copy; on its own it is not copied. A wall's frame the same.
        var studs = WallFramings.New(document, walls[0]);
        document.Add(studs);
        var copies = ElementCopy.Duplicate(document, new Element[] { roof, walls[0] });
        var copiedRoof = Assert.Single(copies.OfType<Roof>());
        Assert.Equal(copiedRoof.Id, Assert.Single(copies.OfType<SlabFraming>()).HostId);
        Assert.Equal(Assert.Single(copies.OfType<Wall>()).Id, Assert.Single(copies.OfType<WallFraming>()).HostId);
        Assert.Empty(ElementCopy.Duplicate(document, new Element[] { framing, studs }));

        // Deleted with its roof, back with it.
        var delete = new DeleteElementCommand(document, roof);
        delete.Redo();
        Assert.Empty(document.All<SlabFraming>());
        delete.Undo();
        Assert.Single(document.All<SlabFraming>());
    }

    // ---- counted ------------------------------------------------------------------------------

    [Fact]
    public void ItIsBilledTimberByTimber()
    {
        var (document, walls) = Box(8000, 6000);
        var floor = Over(document, 8000, 6000, 157.5);
        var roof = Roofed(document, walls, 8000, 6000, type: "Roof - Insulated Slate on Rafters 230mm");
        Assert.Contains(BillOfQuantities.Of(document).NotMeasured, note => note.Contains("Frame Roof"));

        var (joists, rafters) = (Frame(document, floor), Frame(document, roof));
        var bill = BillOfQuantities.Of(document);
        Assert.DoesNotContain(bill.NotMeasured, note => note.Contains("rafters are drawn as a layer") || note.Contains("its joists are not modelled"));
        var items = bill.Sections.SelectMany(section => section.Items).ToList();

        double Measured(string rule, SlabFraming framing) => items.Where(item => item.Rule == rule && item.From.Contains(framing.Id)).Sum(item => item.Quantity);
        double Lengths(SlabFraming framing, params FrameRole[] roles) => Of(document, framing, roles).Sum(member => member.Length) / 1000;
        Assert.Equal(Lengths(rafters, FrameRole.Rafter, FrameRole.RidgeBoard), Measured("16.1.1.1", rafters), 0.05 * Measured("16.1.1.1", rafters));
        Assert.Equal(Lengths(rafters, FrameRole.WallPlate), Measured("16.1.1.3", rafters), 1.0);

        // The joists, and the loft's ceiling joists with them; the strutting measured through them, 47 more a piece.
        Assert.Equal(Lengths(joists, FrameRole.Joist) + Lengths(rafters, FrameRole.CeilingJoist), items.Where(item => item.Rule == "16.1.1.4").Sum(item => item.Quantity), 2.0);
        var struts = Of(document, joists, FrameRole.Strutting);
        Assert.Equal(struts.Sum(strut => strut.Length + 47) / 1000, Measured("16.1.1.8", joists), 1.0);

        // What is between the rafters: the roof's slopes, the 47 of each rafter and of the ridge taken off.
        var insulation = Assert.Single(items, item => item.Rule == "31.1.1.3.3");
        Assert.Contains("laid between rafters at 400mm centres; sloping", insulation.Description);
        var slopes = roof.SlopingArea(document) / 1e6;
        var timber = (Of(document, rafters, FrameRole.Rafter).Sum(rafter => rafter.Length) * 47 + Of(document, rafters, FrameRole.RidgeBoard).Sum(ridge => ridge.Length) * 47 / Math.Cos(35 * Math.PI / 180)) / 1e6;
        Assert.InRange(insulation.Quantity, slopes - timber - 1.5, slopes - timber + 1.5);

        // On the cut list, by what each is.
        var cut = SlabFramings.CutList(document, new[] { joists, rafters });
        Assert.Equal(Of(document, rafters, FrameRole.Rafter).Count, cut.Where(row => row.Member == "Rafter").Sum(row => row.Quantity));
        Assert.Equal(SlabFramings.Layout(document, joists).Count + SlabFramings.Layout(document, rafters).Count, cut.Sum(row => row.Quantity));

        // Costed with the floors and the roof, not the frame.
        Assert.Equal("2.2", CostPlanning.Nrm1(document, joists).Code);
        Assert.Equal("2.3", CostPlanning.Nrm1(document, rafters).Code);
    }

    [Fact]
    public void ItGoesToIfcAsMembers()
    {
        var (document, walls) = Box(8000, 6000);
        var (joists, rafters) = (Frame(document, Over(document, 8000, 6000, 157.5)), Frame(document, Roofed(document, walls, 8000, 6000, hipped: true)));
        var studs = WallFramings.New(document, walls[0]);
        document.Add(studs);

        using (var model = IfcExport.Build(document))
        {
            IfcElementAssembly Assembly(Element framing) => Assert.Single(model.Instances.OfType<IfcElementAssembly>(), each => each.GlobalId.ToString() == Xbim.Ifc4.UtilityResource.IfcGloballyUniqueId.ConvertToBase64(framing.Id));
            List<IIfcElement> Parts(IfcElementAssembly assembly) => assembly.IsDecomposedBy.SelectMany(relation => relation.RelatedObjects).OfType<IIfcElement>().ToList();

            var floor = Assembly(joists);
            Assert.Equal(IfcElementAssemblyTypeEnum.BEAM_GRID, floor.PredefinedType);
            Assert.Equal(Of(document, joists, FrameRole.Joist).Count, Parts(floor).OfType<IfcBeam>().Count(beam => beam.PredefinedType == IfcBeamTypeEnum.JOIST));
            Assert.Equal(Of(document, joists, FrameRole.Strutting).Count, Parts(floor).OfType<IfcMember>().Count(member => member.PredefinedType == IfcMemberTypeEnum.STRUT));

            var roof = Assembly(rafters);
            Assert.Equal((IfcElementAssemblyTypeEnum.USERDEFINED, "ROOF_FRAME"), (roof.PredefinedType!.Value, roof.ObjectType.ToString()));
            var parts = Parts(roof);
            Assert.Equal(Of(document, rafters, FrameRole.Rafter, FrameRole.HipRafter).Count, parts.OfType<IfcMember>().Count(member => member.PredefinedType == IfcMemberTypeEnum.RAFTER));
            Assert.Equal(Of(document, rafters, FrameRole.WallPlate).Count, parts.OfType<IfcMember>().Count(member => member.PredefinedType == IfcMemberTypeEnum.PLATE));
            Assert.All(parts, part => Assert.NotNull(part.Representation));
            Assert.Equal(parts.Count, parts.Select(part => part.GlobalId.ToString()).Distinct().Count());

            // A common rafter's slope, in its common set, is the roof's; its length, in its quantities, its own.
            var common = parts.OfType<IfcMember>().First(member => member.Name == "Rafter");
            var slope = common.IsDefinedBy.Select(by => by.RelatingPropertyDefinition).OfType<Xbim.Ifc4.Kernel.IfcPropertySet>().Single(set => set.Name == "Pset_MemberCommon")
                .HasProperties.OfType<Xbim.Ifc4.PropertyResource.IfcPropertySingleValue>().Single(property => property.Name == "Slope");
            Assert.Equal(35 * Math.PI / 180, (double)slope.NominalValue!.Value, 4);
            Assert.Contains(common.IsDefinedBy.Select(by => by.RelatingPropertyDefinition).OfType<IfcElementQuantity>(), set => set.Name == "Qto_MemberBaseQuantities");

            var wall = Assembly(studs);
            Assert.Equal(WallFramings.Layout(document, studs).Count, Parts(wall).Count);
            Assert.Equal(WallFramings.Layout(document, studs).Count(member => member.IsUpright), Parts(wall).OfType<IfcMember>().Count(member => member.PredefinedType == IfcMemberTypeEnum.STUD));
        }

        using var older = Ifc2x3Export.Build(document);
        Assert.Equal(3, older.Instances.OfType<Xbim.Ifc2x3.ProductExtension.IfcElementAssembly>().Count());
    }

    // ---- with the rest ------------------------------------------------------------------------

    [Fact]
    public void ServicesThroughItsJoistsAreNotchesAndHolesNotClashes()
    {
        var (document, _) = Box(6315, 4315);
        var framing = Frame(document, Over(document, 6315, 4315, 157.5));
        var level = document.Levels[0].Id;

        // Its joists' tops at 2980, 170 deep: a 32 pipe 1.3 m from the wall on their centre line, 2895 up, is a hole in each it crosses.
        var pipe = new Pipe { LevelId = level, Start = new Point2D(300, 1445), End = new Point2D(5000, 1445), StartOffset = 2895, EndOffset = 2895, Diameter = 32 };
        document.Add(pipe);
        var cuts = Notching.Cuts(document);
        Assert.Equal(Of(document, framing, FrameRole.Joist).Count(joist => joist.From.X is > 300 and < 5000), cuts.Count);
        Assert.All(cuts, cut => Assert.Same(framing, cut.Joists));
        Assert.All(cuts, cut => Assert.False(cut.Notch));
        Assert.All(cuts, cut => Assert.Equal(170, cut.Depth));

        // No clash with it, nor the frame with the walls it is built into; a steel beam through its joists is not one either - it bears on it.
        var test = new ClashTest { Kind = ClashKind.Hard, Tolerance = 5 };
        test.SelectionA.Add(BuiltInCategory.StructuralFraming);
        test.SelectionB.AddRange(new[] { BuiltInCategory.Pipes, BuiltInCategory.Walls, BuiltInCategory.Floors });
        Assert.Empty(ClashDetective.Run(document, test, new DateTime(2026, 12, 21)));

        // A column up through the floor is.
        document.Add(new Column { LevelId = level, TypeId = document.TypesOf<ColumnType>().First().Id, Structural = true, Location = new Point2D(3000, 2000), UnconnectedHeight = 4000 });
        test.SelectionB.Add(BuiltInCategory.StructuralColumns);
        Assert.Single(ClashDetective.Run(document, test, new DateTime(2026, 12, 21)));
    }

    [Fact]
    public void AJoistIsPickedInPlanBeforeTheFloorItIsIn()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null) new App().InitializeComponent();
                var (document, _) = Box(6315, 4315);
                var floor = Over(document, 6315, 4315, 157.5);
                var framing = Frame(document, floor);
                var plan = new PlanView { Document = document, ActiveLevelId = document.Levels[0].Id };
                var joist = Of(document, framing, FrameRole.Joist)[5];
                var hits = (IEnumerable<Element>)typeof(PlanView).GetMethod("HitCandidates", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)!
                    .Invoke(plan, new object[] { new Point2D(joist.From.X, 1000) })!;
                var picked = hits.ToList();
                Assert.Contains(framing, picked);
                Assert.True(picked.IndexOf(framing) < picked.IndexOf(floor));
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw new Exception(failure.ToString());
    }
}
