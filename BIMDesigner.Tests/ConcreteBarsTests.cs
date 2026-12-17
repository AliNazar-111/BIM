using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>Round 181: bars in a concrete frame - beams, columns and slabs - chosen from the analysis, laid, scheduled, checked and written to IFC.</summary>
public class ConcreteBarsTests
{
    [Fact]
    public void BarsAreChosenAsADetailerWouldFirstTry()
    {
        // A face needing 900 mm² in a 300 wide beam, inside 30 cover and H8 links: 224 mm across. 8 H12 would need 8 x 12 + 7 x 25 = 271 - too wide;
        // 5 H16, 1005 mm², 5 x 16 + 4 x 25 = 180 - in.
        Assert.Equal("5 H16", ConcreteBars.Face(900, 300, 8, us: false));
        // Links for 400 mm²/m with d 440: two legs of H8, 100.5 mm², at 100.5 / 0.4 = 251 - to 25 down, 250 - within 0.75 d = 330.
        Assert.Equal("H8 @ 250", ConcreteBars.Links(400, 440, us: false));
        // A 300 square column needing 1000 mm²: four bars first - 4 H20, 1257 mm² - not ten H12; links H6 (a quarter of 20, 6 at the least) at
        // the least of 20 x 20, 300 and 400: 300.
        Assert.Equal("4 H20", ConcreteBars.ColumnBars(1000, 300, 300, round: false, us: false));
        Assert.Equal("H6 @ 300", ConcreteBars.ColumnLinks(BarSpec.Parse("4 H20")!, 300, 300, us: false));
        // A 200 slab needing 300 mm²/m, no wider than 3h and 400: H10 @ 250 gives 314, H12 @ 375 gives 301.6 - the lighter.
        Assert.Equal("H12 @ 375", ConcreteBars.SlabFace(300, 200, us: false));
    }

    private static (BimDocument Document, Beam Beam, List<Column> Columns, Floor Slab) Frame()
    {
        var document = BimDocument.CreateDefault();
        var (ground, first) = (document.Levels[0], document.Levels[1]);
        var columnType = document.TypesOf<ColumnType>().First(type => type.Name == "Concrete 300 x 300");
        var beamType = document.TypesOf<BeamType>().First(type => type.Name == "Concrete 300x500");
        var corners = new[] { new Point2D(0, 0), new Point2D(6000, 0), new Point2D(6000, 4000), new Point2D(0, 4000) };
        var columns = corners.Select(corner => new Column { TypeId = columnType.Id, LevelId = ground.Id, TopLevelId = first.Id, Location = corner, Structural = true }).ToList();
        foreach (var column in columns) document.Add(column);
        foreach (var column in columns) document.Add(Footings.Fit(document, column));
        var beams = Enumerable.Range(0, 4).Select(i => new Beam { TypeId = beamType.Id, LevelId = first.Id, Start = corners[i], End = corners[(i + 1) % 4] }).ToList();
        foreach (var beam in beams) document.Add(beam);
        // A slab of 250 mm of concrete: the library's floors have 100 and 150, too thin to span 6 by 4 m off four columns.
        var concrete = document.TypesOf<FloorType>().First(type => type.Name == "Floor - Screed on Slab 250mm").Structure.Layers.First(layer => layer.Function == Core.Materials.LayerFunction.Structure).MaterialId;
        var slabType = new FloorType("Slab - Concrete 250", new Core.Materials.CompoundStructure(new Core.Materials.MaterialLayer(Core.Materials.LayerFunction.Structure, concrete, 250)));
        document.AddType(slabType);
        var slab = new Floor { TypeId = slabType.Id, LevelId = first.Id };
        slab.SetBoundary(corners);
        document.Add(slab);
        return (document, beams[0], columns, slab);
    }

    [Fact]
    public void ABeamAColumnAndASlabHaveTheirBarsLaidAndScheduled()
    {
        var (document, beam, columns, slab) = Frame();
        (beam.TopBars, beam.BottomBars, beam.Links) = ("2 H12", "3 H20", "H8 @ 200");
        var column = columns[0];
        (column.Bars, column.Links) = ("4 H16", "H8 @ 200");

        // The beam, 6 m: three bottom and two top bars, 38 in from its ends (30 cover and the link) - 5924 long; links at 200 from 30 in, (6000 - 60) / 200 + 1 = 30.
        var bars = Reinforcement.Bars(document, beam);
        Assert.Equal(5, bars.Count(bar => !bar.Link));
        Assert.Equal(30, bars.Count(bar => bar.Link));
        var main = bars.First(bar => !bar.Link);
        Assert.Equal(5924, Math.Sqrt(Math.Pow(main.Points[1].X - main.Points[0].X, 2) + Math.Pow(main.Points[1].Y - main.Points[0].Y, 2)), 6);

        // Its schedule: the links shape 51, 440 by 240 out to out - 500 and 300 less 30 cover each side - to the nearest 5 as BS 8666 has it,
        // their hooks C the 115 an H8 link is given (Table 2), so 2(440 + 240 + 115) - 2.5 x 16 - 5 x 8 = 1510 long, scheduled up to 1525.
        var lines = Reinforcement.Schedule(document).Where(line => line.Member == Reinforcement.MemberLabel(document, beam)).ToList();
        var link = Assert.Single(lines, line => line.Shape == "51");
        Assert.Equal((30, 440.0, 240.0, 115.0, 1525.0), (link.Each, link.A, link.B, link.C, link.Length));
        Assert.Contains(lines, line => line is { Shape: "00", Size: "H20", Each: 3, Length: 5925 });

        // The column, 3 m: four bars at its corners, 30 + 8 + 8 in - 104 off its middle each way; links from 34 up to 30 below its top at 200: 15.
        var posts = Reinforcement.Bars(document, column);
        Assert.Equal(4, posts.Count(bar => !bar.Link));
        Assert.All(posts.Where(bar => !bar.Link), bar => Assert.Equal((104.0, 104.0), (Math.Round(Math.Abs(bar.Points[0].X)), Math.Round(Math.Abs(bar.Points[0].Y)))));
        Assert.Equal(15, posts.Count(bar => bar.Link));

        // The slab, with a 1 m square opening: no bar crosses it.
        slab.SetHoles(new[] { new[] { new Point2D(2000, 1000), new Point2D(3000, 1000), new Point2D(3000, 2000), new Point2D(2000, 2000) } });
        slab.BottomBars = "H12 @ 200";
        var mesh = Reinforcement.Bars(document, slab);
        Assert.NotEmpty(mesh);
        Assert.DoesNotContain(mesh, bar => Enumerable.Range(1, 9).Select(k => new Point2D(bar.Points[0].X + (bar.Points[1].X - bar.Points[0].X) * k / 10, bar.Points[0].Y + (bar.Points[1].Y - bar.Points[0].Y) * k / 10))
            .Any(at => at.X > 2000 && at.X < 3000 && at.Y > 1000 && at.Y < 2000));

        // Kept in the project file.
        var kept = ProjectFile.FromJson(ProjectFile.ToJson(document));
        Assert.Equal(("2 H12", "3 H20", "H8 @ 200"), kept.All<Beam>().Single(each => each.Id == beam.Id) is var b ? (b.TopBars, b.BottomBars, b.Links) : default);
        Assert.Equal(("4 H16", "H8 @ 200"), kept.All<Column>().Single(each => each.Id == column.Id) is var c ? (c.Bars, c.Links) : default);
        Assert.Equal("H12 @ 200", kept.All<Floor>().Single().BottomBars);

        // And in the IFC, as the beam's parts: 5 bars and 30 links.
        using var model = IfcExport.Build(document);
        var ifcBeam = model.Instances.OfType<IIfcBeam>().Single(each => each.GlobalId == model.Instances.OfType<IIfcBeam>().First().GlobalId && each.IsDecomposedBy.SelectMany(r => r.RelatedObjects).OfType<IIfcReinforcingBar>().Any());
        Assert.Equal(35, ifcBeam.IsDecomposedBy.SelectMany(relation => relation.RelatedObjects).OfType<IIfcReinforcingBar>().Count());
    }

    [Fact]
    public void BarsAreFittedFromTheAnalysisAndCheckedAgainst()
    {
        var (document, beam, columns, slab) = Frame();
        var model = AnalyticalModel.Of(document);
        var analysis = StructuralAnalysis.Run(document, model, StructuralLoading.Of(document, model));
        var fitted = ConcreteBars.Fit(document, analysis);
        ConcreteBars.Apply(fitted);

        // Every beam face and its links, every column's bars and links, the slab's bottom - each as a drawing writes it.
        var said = string.Join(" | ", fitted.Select(each => $"{each.Element.GetType().Name} {each.Field} {each.Spec} ({each.Why})"));
        Assert.All(new[] { beam.BottomBars, beam.TopBars, beam.Links, columns[0].Bars, columns[0].Links, slab.BottomBars }, spec => Assert.True(BarSpec.Parse(spec) is not null, said));

        // Checked against them: the bottom bars' capacity the bars given, and enough.
        var checks = MemberStrength.Of(document, analysis);
        var beamCheck = checks.First(check => check.Member.Element == beam);
        var bottom = beamCheck.Checks.Single(check => check.Name == "Bottom bars");
        var given = BarSpec.Parse(beam.BottomBars)!;
        Assert.Equal(given.Count!.Value * given.BarArea, bottom.Capacity, 6);
        Assert.True(bottom.Ratio <= 1);
        Assert.Contains(checks.First(check => check.Member.Element == columns[0]).Checks, check => check.Name == "Bars given" && check.Ratio <= 1);

        // Fitting again gives nothing: what is given is the engineer's.
        Assert.Empty(ConcreteBars.Fit(document, analysis).Where(each => each.Element == beam));
    }

    [Fact]
    public void AStructureNothingHoldsUpIsGivenNoBars()
    {
        // The frame with its footings taken away: a mechanism, its forces nothing to design to.
        var (document, _, _, _) = Frame();
        foreach (var pad in document.All<PadFooting>().ToList()) document.Remove(pad);
        var model = AnalyticalModel.Of(document);
        var analysis = StructuralAnalysis.Run(document, model, StructuralLoading.Of(document, model));
        Assert.True(analysis.Unsupported);
        Assert.Empty(ConcreteBars.Fit(document, analysis));
    }

    [Fact]
    public void ABeamsTopIsInTensionWhereItHogsAndItsBottomWhereItSags()
    {
        // A steel beam over two 6 m spans on three founded columns, its own weight, 0.39 kN/m: over the middle column wL²/8 = 0.39 x 36 / 8 = 1.76 kNm,
        // its top in tension; along each span 9wL²/128 = 0.99 kNm at the most, its bottom in tension (the second-order run of round 28).
        var document = BimDocument.CreateDefault();
        var (ground, first) = (document.Levels[0], document.Levels[1]);
        foreach (var x in new[] { 0.0, 6000, 12000 })
        {
            var column = new Column { TypeId = document.TypesOf<ColumnType>().First(type => type.Name == "UC 203 x 203 x 46").Id, LevelId = ground.Id, TopLevelId = first.Id, Location = new Point2D(x, 0), Structural = true };
            document.Add(column);
            document.Add(Footings.Fit(document, column));
        }
        var beam = new Beam { TypeId = document.TypesOf<BeamType>().First(type => type.Name == "UB 305x165x40").Id, LevelId = first.Id, Start = new Point2D(0, 0), End = new Point2D(12000, 0) };
        document.Add(beam);
        var model = AnalyticalModel.Of(document);
        var analysis = StructuralAnalysis.Run(document, model, StructuralLoading.Of(document, model));
        var member = model.Members.Single(each => each.Element == beam);
        var dead = analysis.Loading.Cases.First();

        // First order, the dead load alone: the moment at the middle column and the greatest along a span.
        var pieces = analysis.BeamsOf(member).ToList();
        var middle = pieces.First(piece => Math.Abs(piece.From - 6000) < 1);
        // The hand sums take the columns as rigid; theirs give a little - within 3% of them.
        Assert.InRange(-analysis.BeamForces(middle.Beam, dead)[4] / 1e6, 1.76 * 0.97, 1.76 * 1.03);
        var sagging = pieces.Where(piece => piece.To <= 6000).Min(piece => -analysis.BeamForces(piece.Beam, dead)[4] / 1e6);
        Assert.InRange(sagging, -0.99 * 1.03, -0.99 * 0.97);

        // The stations say so: the middle column's top in tension, the spans' bottoms.
        var stations = SecondOrderAnalysis.Run(document, analysis).StationsOf(member).Where(station => station.Combination.Name == "ULS1 +x").ToList();
        var atMiddle = stations[2 * pieces.IndexOf(middle)].Forces;
        Assert.True(atMiddle.TopInTension);
        Assert.True(atMiddle.My > 0);
        var midSpan = stations.Where((_, i) => i % 2 == 0).MinBy(station => station.Forces.My).Forces;
        Assert.False(midSpan.TopInTension);
    }
}
