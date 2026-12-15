using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Tests;

/// <summary>
/// Cladding on a frame (round 235): outside walls not bearing, and curtain walls, passing the wind on them to the beams along their heads and feet, or across to the
/// columns along them, and standing their weight on the beam under them. The wind taken as a qp of 1.0 kPa set, no wind speed, so each pressure is its coefficients;
/// every figure here worked by hand.
/// </summary>
public class CladdingTests
{
    private static readonly Point2D A = new(0, 0), B = new(6000, 0), C = new(6000, 4000), D = new(0, 4000);

    private static BimDocument Document()
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BasicWindSpeed = 0;
        document.ProjectInformation.WindPressure = 1.0;
        return document;
    }

    private static Column[] Posts(BimDocument document, Level top, params Point2D[] at)
    {
        var post = new ColumnType("SHS 150x150x8", ColumnShape.HollowRectangular, 150, 150) { Structural = true, StructuralMaterial = BeamMaterial.Steel, WallThickness = 8 };
        document.AddType(post);
        var columns = at.Select(point => new Column { TypeId = post.Id, LevelId = document.Levels[0].Id, TopLevelId = top.Id, Location = point, Structural = true }).ToArray();
        foreach (var column in columns) document.Add(column);
        foreach (var column in columns) document.Add(Footings.Fit(document, column));
        return columns;
    }

    private static Beam[] Ring(BimDocument document, Level level)
    {
        var ub = document.TypesOf<BeamType>().Single(type => type.Name == "UB 254x146x31");
        var corners = new[] { A, B, C, D };
        var beams = Enumerable.Range(0, 4).Select(i => new Beam { TypeId = ub.Id, LevelId = level.Id, Start = corners[i], End = corners[(i + 1) % 4] }).ToArray();
        foreach (var beam in beams) document.Add(beam);
        return beams;
    }

    private static Wall[] Walls(BimDocument document, Level level, double height, params (Point2D From, Point2D To)[] runs)
    {
        var type = document.TypesOf<WallType>().Single(each => each.Name == "Exterior - Brick on Block 330mm");
        var walls = runs.Select(run => new Wall { Start = run.From, End = run.To, TypeId = type.Id, LevelId = level.Id, UnconnectedHeight = height }).ToArray();
        foreach (var wall in walls) document.Add(wall);
        return walls;
    }

    private static readonly (Point2D, Point2D)[] Round = { (A, B), (B, C), (C, D), (D, A) };

    private static Beam Brace(BimDocument document, Point2D foot, Point2D head)
    {
        var brace = new Beam
        {
            LevelId = document.Levels[0].Id, EndLevelId = document.Levels[1].Id, TypeId = document.TypesOf<BeamType>().Single(each => each.Name == "CHS 114.3x6.3").Id,
            Start = foot, End = head, Usage = BeamUsage.Brace, Justification = BeamJustification.Centre
        };
        document.Add(brace);
        return brace;
    }

    private static AnalyticalMember MemberOf(AnalyticalModel model, Element element) => model.Members.Single(member => member.Element == element);

    private static LineLoad On(StructuralLoading loading, AnalyticalModel model, string caseName, Element element) =>
        Assert.Single(loading.LineLoads, load => load.Case.Name == caseName && load.Member == MemberOf(model, element)
                                         && (load.Said.StartsWith("cladding", StringComparison.Ordinal) || load.Said.StartsWith("curtain wall", StringComparison.Ordinal)));

    [Fact]
    public void TheWindOnCladdingGoesHalfToTheBeamAlongItsHeadAndDownTheBraces()
    {
        // A storey of frame, 6 by 4 m, braced up each face; brick on block round it on the ground, 3 m high to the beams, set Non-bearing as walls are drawn.
        var document = Document();
        Posts(document, document.Levels[1], A, B, C, D);
        var beams = Ring(document, document.Levels[1]);
        Walls(document, document.Levels[0], 3000, Round);
        var braces = new[] { Brace(document, A, B), Brace(document, B, C), Brace(document, C, D), Brace(document, D, A) };
        var model = AnalyticalModel.Of(document);
        var loading = StructuralLoading.Of(document, model);

        // W1 along +X. h 3 m, d 6 m along it, b 4 m across: h/d 0.5, Table 7.1 cpe D 0.7 + 0.1 x 0.25/0.75 = 0.7333 and E 0.3 + 0.2 x 0.25/0.75 = 0.3667, by 0.85 for
        // their lack of correlation: 0.6233 into the windward wall, 0.3117 out of the leeward. Each wall's foot on the ground, its head at the beam: the beam takes 1.5 m of it.
        var windward = On(loading, model, "W1", beams[3]);
        Assert.Equal(0.85 * (0.7 + 0.1 * 0.25 / 0.75) * 1.5, windward.Force.X, 6);
        Assert.Equal((0.0, 0.0), (windward.Force.Y, windward.Force.Z));
        Assert.Equal((0.0, 4000.0), (windward.Start, windward.End));
        Assert.Equal(0.85 * (0.3 + 0.2 * 0.25 / 0.75) * 1.5, On(loading, model, "W1", beams[1]).Force.X, 6);

        // The side walls drawn off: e the lesser of b and 2h, 4 m; A -1.2 to 0.8 m, B -0.8 to 4 m, C -0.5 to 6: (0.8 x 1.2 + 3.2 x 0.8 + 2 x 0.5) / 6 = 0.7533, outward.
        Assert.Equal(-0.7533 * 1.5, On(loading, model, "W1", beams[0]).Force.Y, 3);
        Assert.Equal(0.7533 * 1.5, On(loading, model, "W1", beams[2]).Force.Y, 3);

        // On the ground, nothing of their weight is on the frame; and it is said where the wind went.
        Assert.DoesNotContain(loading.LineLoads, load => load.Case.Nature == LoadNature.Dead && load.Said.StartsWith("cladding", StringComparison.Ordinal));
        Assert.Contains(loading.Notes, note => note.StartsWith("Cladding: 4 outside walls", StringComparison.Ordinal));

        // Down the braces: (0.935 + 0.4675) x 4 = 5.61 kN along X, all of it through the two in the long faces - the posts pinned top and foot - half each by symmetry,
        // N = 2.805 x 6708.2 / 6000 = 3.136 kN, the one up the way the wind goes pulled, the other pushed.
        var analysis = StructuralAnalysis.Run(document, model, loading);
        var w1 = loading.Cases.Single(each => each.Name == "W1");
        double Axial(Beam brace) => analysis.MemberOf(MemberOf(model, brace), w1).Axial;
        Assert.Equal(5.61, (Axial(braces[0]) - Axial(braces[2])) * 6000 / 6708.2, 2);
        Assert.Equal(3.136, Axial(braces[0]), 1);
        Assert.Equal(-3.136, Axial(braces[2]), 1);
    }

    [Fact]
    public void CladdingStandingOnABeamPutsItsWeightThereAndSpansToTheBeamsOverIt()
    {
        // Two storeys of frame, the brick on block on the first floor's beams, up to the roof's.
        var document = Document();
        var roof = new Level { Name = "Roof", Elevation = 6000 };
        document.AddLevel(roof);
        Posts(document, roof, A, B, C, D);
        var first = Ring(document, document.Levels[1]);
        var top = Ring(document, roof);
        var walls = Walls(document, document.Levels[1], 3000, Round);
        var model = AnalyticalModel.Of(document);
        var loading = StructuralLoading.Of(document, model);

        // Its weight: brick 100 at 1900, cavity 25 at 1.2, insulation 50 at 32, aircrete 140 at 600, plaster 15 at 1900 - 304.13 kg/m², 2.9835 kN/m² - 3 m high: 8.951 kN/m
        // on each first-floor beam, G2.
        foreach (var beam in first)
        {
            var weight = Assert.Single(loading.LineLoads, load => load.Case.Name == "G2" && load.Member == MemberOf(model, beam));
            Assert.Equal(-8.951, weight.Force.Z, 3);
            Assert.Contains("standing on it", weight.Said);
        }

        Assert.DoesNotContain(loading.LineLoads, load => load.Case.Name == "G2" && top.Any(beam => load.Member == MemberOf(model, beam)));

        // The wind: h 6 m over d 6 m, cpe D 0.8, E 0.5, by 0.85 - 0.68 into it; held at its foot and at its head, each beam takes half its 3 m.
        Assert.Equal(0.68 * 1.5, On(loading, model, "W1", first[3]).Force.X, 3);
        Assert.Equal(0.68 * 1.5, On(loading, model, "W1", top[3]).Force.X, 3);
        Assert.Equal(0.425 * 1.5, On(loading, model, "W1", top[1]).Force.X, 3);
        Assert.Equal(4, walls.Length);
    }

    [Fact]
    public void WithNothingAlongItsHeadItSpansAcrossToTheColumns()
    {
        // Three posts along the front and three along the back, their beams running back across the building: nothing along the front wall's head or the back's - those
        // span across to the posts, as sheeting rails do; the ends have a beam over them, and span up to it.
        // The posts run on up to a roof 6 m up: the cladding, a storey high, is on their lower half.
        var document = Document();
        var roof = new Level { Name = "Roof", Elevation = 6000 };
        document.AddLevel(roof);
        var front = new[] { A, new Point2D(3000, 0), B };
        var back = new[] { D, new Point2D(3000, 4000), C };
        var posts = Posts(document, roof, front.Concat(back).ToArray());
        var ub = document.TypesOf<BeamType>().Single(type => type.Name == "UB 254x146x31");
        var beams = Enumerable.Range(0, 3).Select(i => new Beam { TypeId = ub.Id, LevelId = document.Levels[1].Id, Start = front[i], End = back[i] }).ToArray();
        foreach (var beam in beams) document.Add(beam);
        Walls(document, document.Levels[0], 3000, Round);
        var model = AnalyticalModel.Of(document);
        var loading = StructuralLoading.Of(document, model);

        // W3 along +Y: d 4 m, h/d 0.75 - cpe D 0.7 + 0.1 x 0.5/0.75 = 0.7667, by 0.85: 0.6517 into the front. Its posts at 0, 3 and 6 m along it take 1.5, 3 and 1.5 m of it,
        // up the 3 m of them it stands against: 0.9775, 1.955 and 0.9775 kN/m - 11.73 kN in all, 0.6517 x 6 x 3.
        var loads = posts.Take(3).Select(post => On(loading, model, "W3", post)).ToList();
        Assert.Equal(new[] { 0.9775, 1.955, 0.9775 }, loads.Select(load => Math.Round(load.Force.Y, 4)));
        Assert.Equal(6000, MemberOf(model, posts[0]).Length, 6);
        Assert.All(loads, load => Assert.Equal((0.0, 3000.0), (Math.Round(load.Start, 6), Math.Round(load.End, 6))));
        Assert.Equal(0.6517 * 18, loads.Sum(load => load.Force.Y * load.Length / 1000), 2);
        Assert.Contains("m of it wide", loads[1].Said);

        // To SAF as a line action on the post over the 3 m of it - a span of it, not the whole, measured up the post as SAF measures it.
        var actions = BIMDesigner.Infrastructure.Interoperability.SafExport.Build(document).Single(sheet => sheet.Name == "StructuralCurveAction").Rows;
        var middle = Assert.Single(actions, row => (string?)row[6] == MemberOf(model, posts[1]).Name && (string?)row[9] == "W3" && (string?)row[4] == "Y");
        Assert.Equal((1.955, "Span", 0.0, 3.0), (Convert.ToDouble(middle[5]), (string?)middle[14], Convert.ToDouble(middle[15]), Convert.ToDouble(middle[16])));

        // The back out of the wind: cpe E 0.3 + 0.2 x 0.5/0.75 = 0.4333 by 0.85, 0.3683; its middle post 3 m of it, 1.105 kN/m.
        Assert.Equal(1.105, On(loading, model, "W3", posts[4]).Force.Y, 3);

        // The ends, under the beams along them: half their height to the beam. W3 draws them off: e the lesser of b, 6 m across it, and 2h, 6 m - A -1.2 for e/5, 1.2 m,
        // B -0.8 to the 4 m they run: (1.2 x 1.2 + 2.8 x 0.8) / 4 = 0.92, outward.
        Assert.Equal(-0.92 * 1.5, On(loading, model, "W3", beams[0]).Force.X, 6);
    }

    [Fact]
    public void ACurtainWallsWindGoesToTheBeamButAWallHeldByNothingIsSaid()
    {
        var document = Document();
        Posts(document, document.Levels[1], A, B, C, D);
        var beams = Ring(document, document.Levels[1]);
        var walls = Walls(document, document.Levels[0], 3000, Round);
        var glazed = document.TypesOf<CurtainWallType>().First();
        walls[1].TypeId = glazed.Id;

        // A garden wall well away from the frame: nothing runs along its head and no column along it.
        var garden = Walls(document, document.Levels[0], 3000, (new Point2D(0, 9000), new Point2D(6000, 9000)))[0];
        var model = AnalyticalModel.Of(document);
        var loading = StructuralLoading.Of(document, model);

        // The curtain wall, leeward in W1, passes its wind to the beam over it as the brick did; no weight is given it.
        var curtain = On(loading, model, "W1", beams[1]);
        Assert.StartsWith("curtain wall", curtain.Said);
        Assert.True(curtain.Force.X > 0);
        Assert.Contains(loading.Notes, note => note.StartsWith("The wind on 1 outside wall not bearing reaches nothing of the structure", StringComparison.Ordinal));
        Assert.Equal(2, garden.Start.DistanceTo(garden.End) / 3000);
    }
}
