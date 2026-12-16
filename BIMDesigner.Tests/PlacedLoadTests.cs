using System.IO;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>
/// Loads placed on the structure (round 236): at a point, along a line and over an area, each put in the case of its nature on what is under it at its
/// height. A storey of steel frame, 6 by 4 m on four posts, a UB 254x146x31 round its head and a brace up each face; every figure here worked by hand.
/// </summary>
public class PlacedLoadTests
{
    private static readonly Point2D A = new(0, 0), B = new(6000, 0), C = new(6000, 4000), D = new(0, 4000);

    private static BimDocument Frame(out Beam[] beams)
    {
        var document = BimDocument.CreateDefault();
        var post = new ColumnType("SHS 150x150x8", ColumnShape.HollowRectangular, 150, 150) { Structural = true, StructuralMaterial = BeamMaterial.Steel, WallThickness = 8 };
        document.AddType(post);
        foreach (var at in new[] { A, B, C, D })
        {
            var column = new Column { TypeId = post.Id, LevelId = document.Levels[0].Id, TopLevelId = document.Levels[1].Id, Location = at, Structural = true };
            document.Add(column);
            document.Add(Footings.Fit(document, column));
        }

        var ub = document.TypesOf<BeamType>().Single(type => type.Name == "UB 254x146x31");
        var corners = new[] { A, B, C, D };
        beams = Enumerable.Range(0, 4).Select(i => new Beam { TypeId = ub.Id, LevelId = document.Levels[1].Id, Start = corners[i], End = corners[(i + 1) % 4] }).ToArray();
        foreach (var beam in beams) document.Add(beam);
        var chs = document.TypesOf<BeamType>().Single(each => each.Name == "CHS 114.3x6.3");
        for (var i = 0; i < 4; i++)
            document.Add(new Beam
            {
                LevelId = document.Levels[0].Id, EndLevelId = document.Levels[1].Id, TypeId = chs.Id, Start = corners[i], End = corners[(i + 1) % 4],
                Usage = BeamUsage.Brace, Justification = BeamJustification.Centre
            });
        return document;
    }

    private static Floor Slab(BimDocument document, FloorAnalysis analyse = FloorAnalysis.Automatic)
    {
        var floor = new Floor { TypeId = document.TypesOf<FloorType>().First(type => type.Name == "Floor - Screed on Slab 250mm").Id, LevelId = document.Levels[1].Id, AnalyseAs = analyse };
        floor.SetBoundary(new[] { A, B, C, D });
        document.Add(floor);
        return floor;
    }

    private static PlacedLoad Place(BimDocument document, PlacedLoadKind kind, LoadNature nature, double value, Level level, params Point2D[] points)
    {
        var load = new PlacedLoad { Kind = kind, Nature = nature, Value = value, LevelId = level.Id, Points = points.ToList() };
        document.Add(load);
        return load;
    }

    private static Point2D[] Square(double x0, double y0, double x1, double y1) => new[] { new Point2D(x0, y0), new Point2D(x1, y0), new Point2D(x1, y1), new Point2D(x0, y1) };

    private static AnalyticalMember MemberOf(AnalyticalModel model, Element element) => model.Members.Single(member => member.Element == element);

    [Fact]
    public void APointLoadHalfWayAlongABeamBendsItAsTheTablesSay()
    {
        // 20 kN imposed half way along the 6 m beam at the frame's head: on the beam, 3 m along it, in Q1.
        var document = Frame(out var beams);
        var load = Place(document, PlacedLoadKind.Point, LoadNature.Imposed, 20, document.Levels[1], new Point2D(3000, 0));
        var model = AnalyticalModel.Of(document);
        var loading = StructuralLoading.Of(document, model);
        var point = Assert.Single(loading.PointLoads);
        Assert.Same(MemberOf(model, beams[0]), point.Member);
        Assert.Same(load, point.Source);
        Assert.Equal("Q1", point.Case.Name);
        Assert.Equal(3000, point.Along, 6);
        Assert.Equal((0.0, 0.0, -20.0), (point.Force.X, point.Force.Y, point.Force.Z));
        Assert.Equal(20, loading.Total(point.Case), 6);
        Assert.Equal(new[] { MemberOf(model, beams[0]).Name }, loading.On(load));
        Assert.Contains(loading.Notes, note => note.StartsWith("Placed loads: 1", StringComparison.Ordinal) && note.Contains("Placed point load, 20 kN down on", StringComparison.Ordinal));
        Assert.DoesNotContain(loading.Problems, problem => problem.Elements.Contains(load));

        // The beam pinned to the posts at its ends: M = PL/4 = 30 kNm under the load, V = P/2 = 10 kN; it deflects PL³/48EI from the line of its ends - its mesh has a
        // node where the load is, so what it does is read there.
        var analysis = StructuralAnalysis.Run(document, model, loading);
        var result = analysis.MemberOf(MemberOf(model, beams[0]), point.Case);
        Assert.Equal(30, Math.Max(Math.Abs(result.MomentY), Math.Abs(result.MomentZ)), 2);
        Assert.Equal(10, Math.Max(Math.Abs(result.ShearY), Math.Abs(result.ShearZ)), 2);
        var section = MemberOf(model, beams[0]).Section;
        var expected = 20000 * Math.Pow(6000, 3) / (48 * section.Material.Modulus * section.Iy);
        Assert.InRange(result.Deflection, expected * 0.98, expected * 1.03);
        Assert.Equal(-20, analysis.TotalLoad(point.Case).Z, 6);
        Assert.Equal(20, analysis.TotalReaction(point.Case).Z, 3);
    }

    [Fact]
    public void OnAFloorThatSpansAPointLoadGoesToTheBeamsEitherSideByTheLeverRule()
    {
        // A concrete floor set to span one way, across its short way onto the beams along A-B and C-D. 12 kN dead 1 m in from A-B and 3 m from C-D: 9 kN to A-B and
        // 3 kN to C-D, each square across from it, 2 m along.
        var document = Frame(out var beams);
        Slab(document, FloorAnalysis.OneWay);
        var load = Place(document, PlacedLoadKind.Point, LoadNature.Dead, 12, document.Levels[1], new Point2D(2000, 1000));
        var model = AnalyticalModel.Of(document);
        var loading = StructuralLoading.Of(document, model);
        var placed = loading.PointLoads.Where(each => each.Source == load).ToList();
        Assert.Equal(2, placed.Count);
        var near = Assert.Single(placed, each => each.Member == MemberOf(model, beams[0]));
        var far = Assert.Single(placed, each => each.Member == MemberOf(model, beams[2]));
        Assert.Equal("G2", near.Case.Name);
        Assert.Equal(-9, near.Force.Z, 6);
        Assert.Equal(-3, far.Force.Z, 6);
        Assert.Equal((2000.0, 0.0), (near.At.X, near.At.Y));
        Assert.Equal((2000.0, 4000.0), (far.At.X, far.At.Y));
        Assert.Equal(2000, near.Along, 6);
        Assert.Equal(4000, far.Along, 6);

        // A line load across the same floor, 4 kN/m from (1000, 2000) to (5000, 2000) - half way between them: 2 kN/m on each beam over x 1000 to 5000, in steps joined.
        var line = Place(document, PlacedLoadKind.Line, LoadNature.Imposed, 4, document.Levels[1], new Point2D(1000, 2000), new Point2D(5000, 2000));
        model = AnalyticalModel.Of(document);
        loading = StructuralLoading.Of(document, model);
        var spread = loading.LineLoads.Where(each => each.Source == line).ToList();
        Assert.Equal(2, spread.Count);
        Assert.All(spread, each => Assert.Equal(-2, each.Force.Z, 6));
        var onNear = Assert.Single(spread, each => each.Member == MemberOf(model, beams[0]));
        Assert.Equal((1000.0, 5000.0), (Math.Round(onNear.Start, 6), Math.Round(onNear.End, 6)));
        Assert.Equal(16, spread.Sum(each => -each.Force.Z * each.Length / 1000), 6);
    }

    [Fact]
    public void AnAreaLoadOnPartOfAPlateLoadsThatPartAndWhatIsOffItIsSaid()
    {
        // A concrete slab over the frame as a plate. 5 kN/m² over a 2 by 2 m square of it, 20 kN; snow, so the case holds it alone.
        var document = Frame(out _);
        Slab(document);
        var part = Place(document, PlacedLoadKind.Area, LoadNature.Snow, 5, document.Levels[1], Square(1000, 1000, 3000, 3000));

        // 2 kN/m² over a square half off the slab's edge: 2 m² of it lands, 4 kN; the rest is said.
        var half = Place(document, PlacedLoadKind.Area, LoadNature.Snow, 2, document.Levels[1], Square(5000, 1000, 7000, 3000));

        // And 1 kN/m² over the whole slab as drawn: a load on the whole plate.
        var whole = Place(document, PlacedLoadKind.Area, LoadNature.RoofImposed, 1, document.Levels[1], A, B, C, D);

        var model = AnalyticalModel.Of(document);
        var loading = StructuralLoading.Of(document, model);
        var onPart = Assert.Single(loading.SurfaceLoads, each => each.Source == part);
        Assert.NotNull(onPart.Region);
        Assert.Equal(4e6, onPart.LoadedArea, 3);
        var onHalf = Assert.Single(loading.SurfaceLoads, each => each.Source == half);
        Assert.Equal(2e6, onHalf.LoadedArea, 3);
        Assert.Contains(loading.Problems, problem => problem.Elements.Contains(half) && problem.Said.StartsWith("Only 50% of it lands", StringComparison.Ordinal));
        Assert.DoesNotContain(loading.Problems, problem => problem.Elements.Contains(part) || problem.Elements.Contains(whole));
        var onWhole = Assert.Single(loading.SurfaceLoads, each => each.Source == whole);
        Assert.Null(onWhole.Region);
        Assert.Equal(24e6, onWhole.LoadedArea, 3);

        // Each triangle of the mesh takes what of it the region covers: the case's loads come to 24 kN and 24 kN exactly, and the supports take them.
        var analysis = StructuralAnalysis.Run(document, model, loading);
        var snow = loading.Cases.Single(each => each.Name == "S1");
        var roof = loading.Cases.Single(each => each.Name == "Q2");
        Assert.Equal(24, loading.Total(snow), 6);
        Assert.Equal(-24, analysis.TotalLoad(snow).Z, 6);
        Assert.Equal(24, analysis.TotalReaction(snow).Z, 3);
        Assert.Equal(-24, analysis.TotalLoad(roof).Z, 6);
    }

    [Fact]
    public void ALineLoadGoesAlongTheBeamItRunsOnOrAcrossThePlateItIsOver()
    {
        var document = Frame(out var beams);
        Slab(document);

        // Along A-B, 100 mm in from the beam's line: on the beam, the whole of it; dead.
        var along = Place(document, PlacedLoadKind.Line, LoadNature.Dead, 2, document.Levels[1], new Point2D(0, 100), new Point2D(6000, 100));

        // Across the slab, 3 kN/m over 4 m: on the plate, from end to end, 12 kN.
        var across = Place(document, PlacedLoadKind.Line, LoadNature.RoofImposed, 3, document.Levels[1], new Point2D(1000, 2000), new Point2D(5000, 2000));
        var model = AnalyticalModel.Of(document);
        var loading = StructuralLoading.Of(document, model);
        var onBeam = Assert.Single(loading.LineLoads, each => each.Source == along);
        Assert.Same(MemberOf(model, beams[0]), onBeam.Member);
        Assert.Equal((0.0, 6000.0), (Math.Round(onBeam.Start, 6), Math.Round(onBeam.End, 6)));
        Assert.Equal(-2, onBeam.Force.Z, 6);
        var onPlate = Assert.Single(loading.LineLoads, each => each.Source == across);
        Assert.Null(onPlate.Member);
        Assert.NotNull(onPlate.Across);
        Assert.Equal(4000, onPlate.Length, 6);
        Assert.Equal(new Point3D(1000, 2000, onPlate.Across!.Value.From.Z), onPlate.Line.From);

        var analysis = StructuralAnalysis.Run(document, model, loading);
        var roof = loading.Cases.Single(each => each.Name == "Q2");
        Assert.Equal(-12, analysis.TotalLoad(roof).Z, 6);
        Assert.Equal(12, analysis.TotalReaction(roof).Z, 3);
    }

    [Fact]
    public void ALoadOnNothingIsSaidAboveTheGroundAndCarriedByItOnIt()
    {
        var document = Frame(out _);
        var air = Place(document, PlacedLoadKind.Point, LoadNature.Imposed, 5, document.Levels[1], new Point2D(20000, 20000));
        var ground = Place(document, PlacedLoadKind.Point, LoadNature.Imposed, 5, document.Levels[0], new Point2D(20000, 20000));
        var loading = StructuralLoading.Of(document, AnalyticalModel.Of(document));
        Assert.Contains(loading.Problems, problem => problem.Elements.Contains(air) && problem.Said.StartsWith("It lands on nothing", StringComparison.Ordinal));
        Assert.DoesNotContain(loading.Problems, problem => problem.Elements.Contains(ground));
        Assert.Contains(loading.Notes, note => note.Contains("Placed point load, 5 kN down on the ground", StringComparison.Ordinal));
        Assert.Empty(loading.PointLoads);
    }

    [Fact]
    public void APlacedLoadTurnsMirrorsCopiesAndIsSaved()
    {
        var document = Frame(out _);
        var load = Place(document, PlacedLoadKind.Line, LoadNature.Snow, 1.5, document.Levels[1], new Point2D(1000, 0), new Point2D(3000, 0));
        load.Way = new Direction3D(1, 0, 0);
        load.Offset = 250;
        load.Description = "sliding snow";

        // Turned a quarter about the origin: its ends turn, and it pushes +Y.
        ElementTransforms.Rotate(load, new Point2D(0, 0), 90);
        Assert.Equal(1000, load.Points[0].Y, 6);
        Assert.Equal(0, load.Points[0].X, 6);
        Assert.Equal("+Y", PlacedLoads.WaySaid(load.Way));

        // Mirrored in the X axis: it pushes -Y; down stays down.
        ElementTransforms.Mirror(load, new Line2D(new Point2D(0, 0), new Vector2D(1, 0)));
        Assert.Equal("-Y", PlacedLoads.WaySaid(load.Way));
        Assert.Equal(-1000, load.Points[0].Y, 6);

        var copy = (PlacedLoad)ElementCopy.Clone(load)!;
        Assert.Equal((load.Kind, load.Nature, load.Value, load.Way, load.Offset, load.Description), (copy.Kind, copy.Nature, copy.Value, copy.Way, copy.Offset, copy.Description));
        Assert.Equal(load.Points, copy.Points);

        var path = Path.Combine(Path.GetTempPath(), $"placed-{Guid.NewGuid():N}.bimx");
        try
        {
            ProjectFile.Save(document, path);
            var opened = ProjectFile.Load(path).Find<PlacedLoad>(load.Id)!;
            Assert.Equal((PlacedLoadKind.Line, LoadNature.Snow, 1.5, 250.0, "sliding snow"), (opened.Kind, opened.Nature, opened.Value, opened.Offset, opened.Description));
            Assert.Equal(load.Points, opened.Points);
            Assert.Equal("-Y", PlacedLoads.WaySaid(opened.Way));
            Assert.Equal(3.0, opened.Total, 6);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void PlacedLoadsGoOutToSafAndIfc()
    {
        var document = Frame(out var beams);
        Slab(document);
        Place(document, PlacedLoadKind.Point, LoadNature.Imposed, 20, document.Levels[1], new Point2D(3000, 0));
        Place(document, PlacedLoadKind.Point, LoadNature.Imposed, 8, document.Levels[1], new Point2D(3000, 2000));
        Place(document, PlacedLoadKind.Line, LoadNature.RoofImposed, 3, document.Levels[1], new Point2D(1000, 2000), new Point2D(5000, 2000));
        Place(document, PlacedLoadKind.Area, LoadNature.Snow, 5, document.Levels[1], Square(1000, 1000, 3000, 3000));
        var model = AnalyticalModel.Of(document);

        // SAF: on the beam at a point; free on the slab at a point, along a line, over an area.
        var sheets = SafExport.Build(document);
        var onBeam = Assert.Single(sheets.Single(sheet => sheet.Name == "StructuralPointAction").Rows);
        Assert.Equal(new object?[] { "F1", "Standard", "Z", "On beam", null, MemberOf(model, beams[0]).Name, -20.0, "Q1", "Global", "From start", "Absolute", 3.0, 1 }, onBeam);
        var free = Assert.Single(sheets.Single(sheet => sheet.Name == "StructuralPointActionFree").Rows);
        Assert.Equal(new object?[] { "FF1", "Standard", "Z", -8.0, "Q1", 3.0, 2.0, 3.0 }, free.Take(8));
        var freeLine = Assert.Single(sheets.Single(sheet => sheet.Name == "StructuralCurveActionFree").Rows);
        Assert.Equal(new object?[] { "LF1", "Standard", "Uniform", "Z", -3.0, "Q2", "1; 5", "2; 2", "3; 3", "Line", "Global", "Length" }, freeLine);
        var freeArea = Assert.Single(sheets.Single(sheet => sheet.Name == "StructuralSurfaceActionFree").Rows);
        Assert.Equal(new object?[] { "SF1", "Z", "Snow", "Uniform", "-5", "S1", "1; 3; 3; 1", "1; 1; 3; 3", "3; 3; 3; 3", "Line; Line; Line; Line", "Global", "Length" }, freeArea);

        // IFC4's structural analysis view: the point loads as single forces, the area on its region's face.
        using var ifc = IfcExport.Build(document, new IfcExportOptions { Analytical = true });
        var points = ifc.Instances.OfType<IIfcStructuralPointAction>().ToList();
        Assert.Equal(2, points.Count);
        Assert.Contains(points, action => action.AppliedLoad is IIfcStructuralLoadSingleForce { ForceZ: { } z } && Math.Abs((double)z.Value - -20) < 1e-9);
        Assert.Contains(ifc.Instances.OfType<IIfcStructuralPlanarAction>(), action => action.Description == "Placed area load, 5 kN/m² down");
        Assert.Contains(ifc.Instances.OfType<IIfcStructuralLinearAction>(), action => action.Description == "Placed line load, 3 kN/m down");
    }
}
