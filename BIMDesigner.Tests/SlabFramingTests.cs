using BIMDesigner.Core;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;

namespace BIMDesigner.Tests;

/// <summary>
/// Floors' joists and roofs' rafters as members (round 251): where each is, how long, the timbers round openings, what ties a roof, and how
/// far they may go - the US's figures against the IRC's own tables, the UK's worked by hand.
/// </summary>
public class SlabFramingTests
{
    private static IReadOnlyList<Point2D> Rectangle(double width, double depth, double x = 0, double y = 0) =>
        new[] { new Point2D(x, y), new Point2D(x + width, y), new Point2D(x + width, y + depth), new Point2D(x, y + depth) };

    /// <summary>A floor of a type, with no walls under it.</summary>
    private static (BimDocument Document, Floor Floor) Bare(double width, double depth, string type = "Floor - Timber 220mm")
    {
        var document = BimDocument.CreateDefault();
        var floor = new Floor { LevelId = document.Levels[1].Id, TypeId = document.TypesOf<FloorType>().First(t => t.Name == type).Id };
        floor.SetBoundary(Rectangle(width, depth));
        document.Add(floor);
        return (document, floor);
    }

    private static SlabFraming Frame(BimDocument document, Slab slab)
    {
        Assert.Null(SlabFramings.WhyNot(document, slab));
        var framing = SlabFramings.New(document, slab);
        document.Add(framing);
        return framing;
    }

    /// <summary>A roof over a rectangle at a pitch, its long sides sloping - and its short ones, for a hip - overhanging them all.</summary>
    private static (BimDocument Document, Roof Roof) Pitched(double width, double depth, double pitch, bool hipped = false, double overhang = 0, string type = "Roof - Slate on Timber Rafters 150mm")
    {
        var document = BimDocument.CreateDefault();
        var roof = new Roof { LevelId = document.Levels[1].Id, TypeId = document.TypesOf<RoofType>().First(t => t.Name == type).Id };
        roof.SetBoundary(Rectangle(width, depth, -overhang, -overhang).Select(p => new Point2D(p.X, p.Y)));
        roof.SetEdges(Enumerable.Range(0, 4).Select(i => new RoofEdge { DefinesSlope = hipped || i % 2 == 1, SlopeDegrees = pitch, Overhang = overhang }));
        document.Add(roof);
        return (document, roof);
    }

    private static List<FrameMember> Of(BimDocument document, SlabFraming framing, FrameRole role) => SlabFramings.Layout(document, framing).Where(member => member.Role == role).ToList();

    // ---- how far they go --------------------------------------------------------------------

    /// <summary>A span as the tables print it, feet and inches, to the inch.</summary>
    private static string Feet(AllowedSpan goes)
    {
        var inches = (int)Math.Round(goes.Span / 25.4);
        return $"{inches / 12}-{inches % 12}";
    }

    [Theory]
    [InlineData("DF-L No. 2", 40, 12, "10-9", "14-2", "18-0", "20-11")]
    [InlineData("DF-L No. 2", 40, 16, "9-9", "12-9", "15-7", "18-1")]
    [InlineData("DF-L No. 2", 30, 16, "10-9", "14-2", "17-5", "20-3")]
    public void FloorJoistsGoAsFarAsTheIrcsTables(string grade, double live, double spacing, params string[] spans)
    {
        var sizes = JoistSection.Catalogue.Where(section => section.Grade == grade && section.Depth > 100).ToList();
        Assert.Equal(spans, sizes.Select(size => Feet(JoistSpans.Us(size, spacing * 25.4, live * 0.04788, 10 * 0.04788, 1, 360))));
    }

    [Theory]
    // Table R802.4.1(3): 30 psf of snow on the ground, 10 psf dead, no ceiling on them, L/180.
    [InlineData("DF-L No. 2", 12, "9-6", "14-0", "17-8", "21-7", "25-1")]
    [InlineData("DF-L No. 2", 16, "8-3", "12-1", "15-4", "18-9", "21-8")]
    [InlineData("Hem-fir No. 2", 16, "8-0", "11-9", "14-11", "18-2", "21-1")]
    [InlineData("Southern Pine No. 2", 16, "7-6", "11-2", "14-2", "16-10", "19-10")]
    [InlineData("SPF No. 2", 16, "8-2", "11-11", "15-1", "18-5", "21-5")]
    public void RaftersGoAsFarAsTheIrcsTables(string grade, double spacing, params string[] spans)
    {
        var sizes = JoistSection.Catalogue.Where(section => section.Grade == grade).ToList();
        Assert.Equal(spans, sizes.Select(size => Feet(JoistSpans.Us(size, spacing * 25.4, 30 * 0.04788, 10 * 0.04788, 1.15, 180))));
    }

    [Theory]
    // Table R802.5.1(1): 10 psf live, 5 dead, L/240.
    [InlineData("DF-L No. 2", 12, "12-5", "19-6", "25-8")]
    [InlineData("DF-L No. 2", 16, "11-3", "17-8", "23-4")]
    [InlineData("Southern Pine No. 2", 16, "10-9", "16-11", "21-7")]
    public void CeilingJoistsGoAsFarAsTheIrcsTables(string grade, double spacing, params string[] spans)
    {
        var sizes = JoistSection.Catalogue.Where(section => section.Grade == grade).Take(3).ToList();
        Assert.Equal(spans, sizes.Select(size => Feet(SlabFramings.CeilingGoes(size, spacing * 25.4, us: true))));
    }

    [Fact]
    public void AUkJoistGoesAsFarAsItsDeflectionLets()
    {
        // 47 x 195 C24 at 400, 1.5 put on it and 0.5 of floor, strutted. A metre carries 2.0 x 0.4 = 0.8 kN and its own
        // 0.047 x 0.195 x 420 x 9.81 = 0.0378: 0.8378 N/mm. I = 47 x 195^3 / 12 = 29.04e6 mm4, A = 9165 mm2, E = 11000, G = 687.5.
        // At 4,500: 5 x 0.8378 x 4500^4 / (384 x 11000 x 29.04e6) = 14.00, and shear 1.2 x 0.8378 x 4500^2 / (8 x 687.5 x 9165) = 0.40: 14.4, over 14.
        // At 4,467: 13.60 + 0.40 = 14.0; 0.003 of it is 13.4 - so that governs: 0.003 L = 13.2 at 4,400, where it bends 12.80 + 0.39 = 13.2.
        var goes = JoistSpans.UkFloor(JoistSection.Named("47 x 195 C24"), 400, 1.5, 0.5, strutted: true);
        Assert.InRange(goes.Span, 4390, 4410);
        Assert.Contains("0.003", goes.By);

        // One published figure: 75 x 195 C16 at 400 goes 4.68 m clear under 1.5 kN/m² and up to 0.5 of dead load. A little less here, the
        // joist's own weight counted as well.
        Assert.InRange(JoistSpans.UkFloor(JoistSection.Named("75 x 195 C16"), 400, 1.5, 0.5, strutted: true).Span, 4680 * 0.98, 4680);

        // Without strutting it is kept to 12 mm: a longer one is cut back.
        var deep = JoistSection.Named("47 x 220 C24");
        Assert.True(JoistSpans.UkFloor(deep, 400, 1.5, 0.5, strutted: false).Span < JoistSpans.UkFloor(deep, 400, 1.5, 0.5, strutted: true).Span - 100);
    }

    // ---- floors -----------------------------------------------------------------------------

    [Fact]
    public void AFloorsJoistsRunTheShortWayAtTheirCentres()
    {
        var (document, floor) = Bare(6000, 4000);
        var framing = Frame(document, floor);

        // 180 of space between them: 47 x 170, 400 apart.
        Assert.Equal("47 x 170 C24", framing.Section);
        Assert.Equal(400, framing.Spacing);

        // One flush with each side, and fourteen more at 400 from the first: 16 of them 4 m long.
        var joists = Of(document, framing, FrameRole.Joist);
        Assert.Equal(16, joists.Count);
        Assert.All(joists, joist => Assert.Equal(4000, joist.Length, 3));
        var places = joists.Select(joist => joist.From.X).OrderBy(x => x).ToList();
        Assert.Equal(23.5, places[0], 3);
        Assert.Equal(423.5, places[1], 3);
        Assert.Equal(5623.5, places[14], 3);
        Assert.Equal(5976.5, places[15], 3);

        // Four metres clear: a row of strutting halfway, between every two.
        var struts = Of(document, framing, FrameRole.Strutting);
        Assert.Equal(15, struts.Count);
        Assert.All(struts, strut => Assert.Equal(2000, strut.From.Y, 3));
        Assert.Equal(14 * 353 + 306, struts.Sum(strut => strut.Length), 3);

        // Built from under the 20 of boarding down.
        var solids = SlabFramings.Solids(document, framing).Where(solid => solid.Member.Role == FrameRole.Joist).ToList();
        var top = floor.GetTopElevation(document) - 20;
        Assert.All(solids, solid => Assert.Equal((top - 170, top), (solid.Bottom.HeightAt(default), solid.Top.HeightAt(default))));

        // Turned, they run the long way: 6 m, one row fewer apart. And a span direction drawn says so.
        framing.Turned = true;
        Assert.All(Of(document, framing, FrameRole.Joist), joist => Assert.Equal(6000, joist.Length, 3));
        framing.Turned = false;
        floor.SpanDirection = 0;
        Assert.All(Of(document, framing, FrameRole.Joist), joist => Assert.Equal(6000, joist.Length, 3));
    }

    [Fact]
    public void AnOpeningIsFramedWithDoubledTimbers()
    {
        // A stair 1000 by 2000, from 2500 to 3500 along and 1000 to 3000 up the joists.
        var (document, floor) = Bare(6000, 4000);
        floor.SetHoles(new[] { Rectangle(1000, 2000, 2500, 1000) });
        var framing = Frame(document, floor);
        framing.Strutting = false;

        var trimmers = Of(document, framing, FrameRole.Trimmer).OrderBy(member => member.From.X).ToList();
        Assert.Equal(new[] { 2500 - 1.5 * 47, 2500 - 0.5 * 47, 3500 + 0.5 * 47, 3500 + 1.5 * 47 }, trimmers.Select(member => Math.Round(member.From.X, 3)));
        Assert.All(trimmers, trimmer => Assert.Equal(4000, trimmer.Length, 3));

        var headers = Of(document, framing, FrameRole.Header).OrderBy(member => member.From.Y).ToList();
        Assert.Equal(new[] { 1000 - 1.5 * 47, 1000 - 0.5 * 47, 3000 + 0.5 * 47, 3000 + 1.5 * 47 }, headers.Select(member => Math.Round(member.From.Y, 3)));
        Assert.All(headers, header => Assert.Equal(1000, header.Length, 3));

        // The joists at 2823.5 and 3223.5 are cut: a piece each side, from the edge to the back of the doubled header. Those at 2423.5 and
        // 3623.5: the first is where a trimmer is, 2406 to 2500, and left out; the second is clear of one ending at 3594.
        var joists = Of(document, framing, FrameRole.Joist);
        var cut = joists.Where(joist => joist.Length < 3999).ToList();
        Assert.Equal(4, cut.Count);
        Assert.All(cut, joist => Assert.Equal(1000 - 94, joist.Length, 3));
        Assert.DoesNotContain(joists, joist => Math.Abs(joist.From.X - 2423.5) < 1);
        Assert.Contains(joists, joist => Math.Abs(joist.From.X - 3623.5) < 1);
        Assert.All(cut, joist => Assert.True(joist.FromHeld != joist.ToHeld));

        // No two of them in the same place.
        var all = SlabFramings.Layout(document, framing).ToList();
        for (var i = 0; i < all.Count; i++)
        for (var j = i + 1; j < all.Count; j++)
            Assert.True(PolygonBoolean.Combine(all[i].Outline, all[j].Outline, BooleanOperation.Intersection).Sum(region => region.Area) < 1, $"{all[i].Role} and {all[j].Role} overlap");
    }

    // ---- roofs --------------------------------------------------------------------------------

    [Fact]
    public void AGablesRaftersMeetAtItsRidge()
    {
        // 6 m across, 5 m long, both long sides up at 30 degrees to a ridge halfway: 120 of rafter, 47 x 122 C24.
        var (document, roof) = Pitched(6000, 5000, 30);
        var framing = Frame(document, roof);
        Assert.Equal("47 x 122 C24", framing.Section);
        var cos = Math.Cos(Math.PI / 6);

        // The ridge as deep as the rafters' plumb cuts: 122 / cos 30 = 140.9, so 147.
        var ridge = Assert.Single(Of(document, framing, FrameRole.RidgeBoard));
        Assert.Equal(5000, ridge.Length, 3);
        Assert.Equal(147, ridge.Section.Depth);

        // Fourteen a side - flush at each gable, twelve at 400 between - each from the eave to the ridge board's face, up the slope.
        var rafters = Of(document, framing, FrameRole.Rafter);
        Assert.Equal(28, rafters.Count);
        Assert.All(rafters, rafter => Assert.Equal((3000 - 23.5) / cos, rafter.Length, 3));

        // Each has its fellow over the ridge.
        var (left, right) = (rafters.Where(member => member.From.X < 3000).Select(member => Math.Round(member.From.Y, 3)).OrderBy(y => y), rafters.Where(member => member.From.X > 3000).Select(member => Math.Round(member.From.Y, 3)).OrderBy(y => y));
        Assert.Equal(left, right);

        // As solids they are their size: 47 x 122 by their length.
        var solids = SlabFramings.Solids(document, framing).Where(solid => solid.Member.Role == FrameRole.Rafter).ToList();
        double Volume(FrameSolid solid)
        {
            var middle = Polygon2D.Centroid(solid.Outline, solid.Outline[0]);
            return Polygon2D.Area(solid.Outline) * (solid.Top.HeightAt(middle) - solid.Bottom.HeightAt(middle));
        }

        Assert.Equal(28 * 47 * 122 * (3000 - 23.5) / cos, solids.Sum(Volume), 0);
        Assert.Equal(rafters.Sum(member => member.Volume), solids.Sum(Volume), 0);

        // A ceiling joist beside each pair but the far gable's, wall to wall, standing where the rafters come down at the eave: their 122 in the
        // 120 layer's place over a 12 lining, 150 - 18 - 122 = 10 square to the slope, 10 / cos 30 = 11.5 up.
        var ceilings = Of(document, framing, FrameRole.CeilingJoist);
        Assert.Equal(13, ceilings.Count);
        Assert.All(ceilings, joist => Assert.Equal(roof.BaseElevation(document) + 10 / cos + joist.Section.Depth, joist.Level!.Value, 3));
        Assert.Equal(23.5 + 47, ceilings.Min(joist => joist.From.Y), 3);

        // Collars at every third pair, 1200 apart: a third of the way down from the ridge to the rafters' feet, those 10 / cos 30 up.
        framing.Ties = RafterTies.CollarTies;
        framing.TieSection = "47 x 97 C24";
        var collars = Of(document, framing, FrameRole.CollarTie);
        Assert.Equal(new[] { 1200.0, 1200, 1200 }, collars.OrderBy(member => member.From.Y).Zip(collars.OrderBy(member => member.From.Y).Skip(1), (a, b) => Math.Round(b.From.Y - a.From.Y, 3)));
        Assert.All(collars, collar => Assert.Equal(roof.BaseElevation(document) + 2.0 / 3 * 3000 * Math.Tan(Math.PI / 6) + 10 / cos / 3 + 97, collar.Level!.Value, 3));
    }

    [Fact]
    public void AHipsRaftersAreCutToItsHips()
    {
        // 6 by 9 m, 35 degrees all round: a ridge 3 m long, four hips, and rafters set out from the ridge's ends.
        var (document, roof) = Pitched(6000, 9000, 35, hipped: true, overhang: 0);
        var framing = Frame(document, roof);
        var rise = Math.Tan(35 * Math.PI / 180);

        Assert.Equal(3000, Assert.Single(Of(document, framing, FrameRole.RidgeBoard)).Length, 3);
        var hips = Of(document, framing, FrameRole.HipRafter);
        Assert.Equal(4, hips.Count);

        // 3 m along each way in plan, and 3 m of rise at the pitch.
        Assert.All(hips, hip => Assert.Equal(Math.Sqrt(3000 * 3000 * 2 + 3000 * 3000 * rise * rise), hip.Length, 0));

        // On the long sides one at each end of the ridge; on a short side one down its middle. Jacks both sides alike, shorter by the
        // spacing each time: 400 along is 400 up in plan.
        var rafters = Of(document, framing, FrameRole.Rafter);
        var side = rafters.Where(member => member.From.X < 1 && member.To.X > 1).OrderBy(member => member.From.Y).ToList();
        Assert.Contains(side, member => Math.Abs(member.From.Y - 3000) < 0.01);
        var end = rafters.Where(member => member.From.Y < 1).OrderBy(member => member.From.X).ToList();
        Assert.Contains(end, member => Math.Abs(member.From.X - 3000) < 0.01);
        Assert.Equal(end.Select(member => Math.Round(member.From.X, 2)), end.Select(member => Math.Round(6000 - member.From.X, 2)).Reverse());
        Assert.Equal(400, end[2].To.Y - end[1].To.Y, 2);
        Assert.All(rafters, rafter => Assert.True(rafter.ToHeld));
        Assert.All(hips, hip => Assert.True(hip.Section.Depth * hip.Stretch >= 122 * Math.Sqrt(1 + rise * rise)));
    }
}
