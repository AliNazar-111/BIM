using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;

namespace BIMDesigner.Core.Architecture;

/// <summary>One member's bars as fitted: the element, the field - "Top Bars", "Bottom Bars", "Links", "Bars" - and the bars written as a drawing has them.</summary>
public sealed record FittedBars(Element Element, string Field, string Spec, string Why);

/// <summary>
/// Bars chosen for a concrete frame from its analysis (round 181): what each face of each beam, each column and each slab needs, met by the
/// fewest bars of the least size that fit, as a detailer would first try -
/// <list type="bullet">
/// <item>a beam's face: two bars at the least, one layer, the clear gap between them at least the bar, 20 mm and the 20 mm aggregate's 5 more
/// (BS EN 1992-1-1 8.2(2)), or 1 in, the bar and 4/3 of 3/4 in aggregate (ACI 318-19 25.2.1); its top bars for its greatest hogging, its
/// bottom for its greatest sagging, a top face with nothing to carry two hangers of the least size;</item>
/// <item>a beam's links two-legged, 8 mm (#3), at what the shear needs, no further apart than 0.75 d (9.2.2(6)) or d/2 (9.7.6.2.2), to 25 mm down;</item>
/// <item>a column's bars four at the least, at a corner each (9.5.2(4); ACI 10.7.3.1), six round a circle, at least 0.2% of the section
/// (9.5.2(2)) or 1% (ACI 10.6.1.1), 12 mm the least (the UK National Annex's 9.5.2(1)); its links a quarter of the bar and 6 mm at the least
/// (9.5.3(1)), at twenty bars, the least side or 400 mm (9.5.3(3), as recommended) - sixteen bars, forty-eight ties or the least side (ACI 25.7.2.1);</item>
/// <item>a slab's face at centres - 10, 12 or 16 mm (#4 to #6) - no further apart than 3h and 400 mm (9.3.1.1(3)) or 2h and 18 in (ACI 8.7.2.2),
/// its top bars only where its top needs more than the least steel.</item>
/// </list>
/// Only what is not given already is fitted; what is given is the engineer's.
/// </summary>
public static class ConcreteBars
{
    private static readonly int[] UkBeamBars = { 12, 16, 20, 25, 32 };
    private static readonly int[] UsBeamBars = { 4, 5, 6, 7, 8, 9, 10 };
    private static readonly int[] UkSlabBars = { 10, 12, 16 };
    private static readonly int[] UsSlabBars = { 4, 5, 6 };

    private static BarSpec Size(int bar, bool us, int count = 1) => BarSpec.Parse(us ? $"{count} #{bar}" : $"{count} H{bar}")!;

    /// <summary>A beam face's bars: the fewest of the least size giving the area, in one layer across the width inside its links; none where none fit.</summary>
    public static string? Face(double needed, double width, double linkDiameter, bool us)
    {
        var inside = width - 2 * (Reinforcement.CoverInside + linkDiameter);
        foreach (var bar in us ? UsBeamBars : UkBeamBars)
        {
            var size = Size(bar, us);
            var count = Math.Max(2, (int)Math.Ceiling(needed / size.BarArea - 1e-9));
            var gap = us ? Math.Max(25.4, size.Diameter) : Math.Max(size.Diameter, 25);
            if (count * size.Diameter + (count - 1) * gap <= inside) return Size(bar, us, count).ToString();
        }

        return null;
    }

    /// <summary>A beam's two-legged links: the spacing the shear asks of them, no further apart than the code lets them be, to 25 mm down.</summary>
    public static string Links(double perMetre, double effectiveDepth, bool us)
    {
        var link = us ? Size(3, true) : Size(8, false);
        var most = us ? effectiveDepth / 2 : 0.75 * effectiveDepth;
        var asked = perMetre > 0 ? 2 * link.BarArea / perMetre * 1000 : most;
        var spacing = Math.Max(75, Math.Floor(Math.Min(asked, most) / 25) * 25);
        return us ? $"#3 @ {spacing / 25.4:0.#} in" : $"H8 @ {spacing:0}";
    }

    /// <summary>A column's bars: the fewest - four, six, eight... - of the least size giving the area and the code's least, 12 mm (#5) at the least.</summary>
    public static string ColumnBars(double needed, double width, double depth, bool round, bool us)
    {
        var area = round ? Math.PI * width * width / 4 : width * depth;
        var least = us ? 0.01 * area : 0.002 * area;
        var want = Math.Max(needed, least);
        // The fewest bars first - four at the corners before more along the faces - each of the least size that gives the area.
        for (var count = round ? 6 : 4; count <= 16; count += 2)
            foreach (var bar in us ? new[] { 5, 6, 7, 8, 9, 10, 11 } : new[] { 12, 16, 20, 25, 32, 40 })
                if (count * Size(bar, us).BarArea >= want) return Size(bar, us, count).ToString();

        return us ? "16 #11" : "16 H40";
    }

    /// <summary>A column's links: a quarter of the bar and 6 mm at the least, at the code's most spacing, to 25 mm down.</summary>
    public static string ColumnLinks(BarSpec bars, double width, double depth, bool us)
    {
        var least = Math.Min(width, depth);
        if (us)
        {
            var tie = bars.Diameter > 32.3 ? 4 : 3;
            var most = Math.Min(Math.Min(16 * bars.Diameter, 48 * Size(tie, true).Diameter), least);
            return $"#{tie} @ {Math.Floor(most / 25.4):0} in";
        }

        var link = UkDiameterAtLeast(Math.Max(6, bars.Diameter / 4));
        var spacing = Math.Floor(Math.Min(Math.Min(20 * bars.Diameter, least), 400) / 25) * 25;
        return $"H{link} @ {spacing:0}";
    }

    private static int UkDiameterAtLeast(double diameter) => Reinforcement.UkDiameters.First(each => each >= diameter - 1e-9);

    /// <summary>A slab face's bars at centres: the lightest of the sizes and spacings giving the area, no further apart than the code's most.</summary>
    public static string SlabFace(double needed, double thickness, bool us)
    {
        var most = us ? Math.Min(2 * thickness, 18 * 25.4) : Math.Min(3 * thickness, 400);
        var best = (Area: double.PositiveInfinity, Spec: string.Empty);
        foreach (var bar in us ? UsSlabBars : UkSlabBars)
        {
            var size = Size(bar, us);
            for (var spacing = us ? 4 * 25.4 : 100; spacing <= most + 1e-9; spacing += us ? 25.4 : 25)
            {
                var area = size.BarArea / spacing * 1000;
                if (area >= needed && area < best.Area)
                    best = (area, us ? $"#{bar} @ {spacing / 25.4:0} in" : $"H{bar} @ {spacing:0}");
            }
        }

        return best.Spec.Length > 0 ? best.Spec : us ? "#6 @ 4 in" : "H16 @ 100";
    }

    /// <summary>
    /// The bars to give each concrete beam, column and slab that has none in a field, from the analysis: every beam face, beam's links, column's
    /// bars and links, slab face - with why, the steel it needs.
    /// </summary>
    public static IReadOnlyList<FittedBars> Fit(BimDocument document, StructuralAnalysis analysis, SecondOrderAnalysis? secondOrder = null)
    {
        // A structure nothing holds up has no forces worth designing to.
        if (analysis.Unsupported) return Array.Empty<FittedBars>();
        var second = secondOrder ?? SecondOrderAnalysis.Run(document, analysis);
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var fitted = new List<FittedBars>();

        // Beams: the worst of their members' stations each face, and the worst shear.
        var beams = new Dictionary<Beam, (double Top, double Bottom, double Links, double Depth, double Width, double Fck)>();
        foreach (var member in analysis.Model.Members.Where(member => member.Section.Material.Kind == AnalyticalMaterialKind.Concrete))
        {
            var fck = ConcreteDesign.StrengthOf(member.Section.Material.Quality);
            var d = member.Section.Dimensions;
            if (member.Element is Beam beam && Reinforcement.IsConcrete(document, beam) && member.Section.Shape == "Rectangle")
            {
                var (depth, width) = (d[0], d[1]);
                var effective = depth - Reinforcement.CoverInside - 8 - 10;
                var worst = beams.GetValueOrDefault(beam, (0, 0, 0, depth, width, fck));
                foreach (var (_, f) in second.StationsOf(member))
                {
                    var moment = Math.Abs(f.My);
                    var least = us ? ConcreteDesign.LeastAci(width, effective, fck) : ConcreteDesign.LeastEurocode(width, effective, fck);
                    var (needed, problem) = us ? ConcreteDesign.Aci(moment, width, effective, fck, least) : ConcreteDesign.Eurocode(moment, width, effective, fck, least);
                    if (problem is not null) needed = double.PositiveInfinity;
                    if (moment < 1e-3) needed = 0;
                    if (f.TopInTension) worst.Top = Math.Max(worst.Top, needed);
                    else worst.Bottom = Math.Max(worst.Bottom, needed);
                    var (_, links, _) = us ? ConcreteDesign.ShearAci(Math.Abs(f.Vz), width, effective, fck, null) : ConcreteDesign.ShearEurocode(Math.Abs(f.Vz), width, effective, fck, null);
                    worst.Links = Math.Max(worst.Links, links);
                }
                beams[beam] = worst;
            }
            else if (member.Element is Column column && Reinforcement.IsConcrete(document, column) && column.Bars.Length == 0)
            {
                var round = member.Section.Shape == "Circle";
                var (depth, width) = round ? (d[0], d[0]) : (d[0], d[1]);
                var needed = ConcreteDesign.ColumnSteel(member, us, MemberStrength.LengthsOf(analysis.Model, member), second.StationsOf(member), fck);
                if (double.IsInfinity(needed)) continue;
                var bars = ColumnBars(needed, width, depth, round, us);
                fitted.Add(new FittedBars(column, "Bars", bars, $"needs {needed:0} mm²"));
                if (column.Links.Length == 0) fitted.Add(new FittedBars(column, "Links", ColumnLinks(BarSpec.Parse(bars)!, width, depth, us), "ties its bars"));
            }
        }

        foreach (var (beam, worst) in beams)
        {
            var linkDiameter = us ? Size(3, true).Diameter : 8;
            if (beam.BottomBars.Length == 0 && !double.IsInfinity(worst.Bottom) && Face(Math.Max(worst.Bottom, 1), worst.Width, linkDiameter, us) is { } bottom)
                fitted.Add(new FittedBars(beam, "Bottom Bars", bottom, $"needs {worst.Bottom:0} mm²"));
            if (beam.TopBars.Length == 0 && !double.IsInfinity(worst.Top) && Face(Math.Max(worst.Top, 1), worst.Width, linkDiameter, us) is { } top)
                fitted.Add(new FittedBars(beam, "Top Bars", top, worst.Top > 0 ? $"needs {worst.Top:0} mm²" : "hangers for the links"));
            if (beam.Links.Length == 0)
                fitted.Add(new FittedBars(beam, "Links", Links(worst.Links, worst.Depth - Reinforcement.CoverInside - linkDiameter - 10, us), $"needs {worst.Links:0} mm²/m"));
        }

        // Slabs: their plates' worst each face, top bars where the top needs more than the least.
        foreach (var plate in PlateDesign.Of(document, second))
        {
            if (plate.Panel.Element is not Floor floor || !Reinforcement.IsConcrete(document, floor)) continue;
            var thickness = plate.Panel.Thickness;
            var fck = ConcreteDesign.StrengthOf(plate.Panel.Material.Quality);
            var d = thickness - Reinforcement.CoverInside - 12;
            var least = us ? 0.0018 * 1000 * thickness : ConcreteDesign.LeastEurocode(1000, d, fck);
            var (bottom, top) = (Math.Max(plate.BottomX, plate.BottomY), Math.Max(plate.TopX, plate.TopY));
            if (floor.BottomBars.Length == 0 && double.IsFinite(bottom)) fitted.Add(new FittedBars(floor, "Bottom Bars", SlabFace(bottom, thickness, us), $"needs {bottom:0} mm²/m"));
            if (floor.TopBars.Length == 0 && double.IsFinite(top) && top > least * 1.05) fitted.Add(new FittedBars(floor, "Top Bars", SlabFace(top, thickness, us), $"needs {top:0} mm²/m"));
        }

        return fitted;
    }

    /// <summary>Puts fitted bars on their members; the same, given the bars they had, takes them off.</summary>
    public static void Apply(IEnumerable<FittedBars> bars)
    {
        foreach (var each in bars)
            switch (each.Element, each.Field)
            {
                case (Beam beam, "Top Bars"): beam.TopBars = each.Spec; break;
                case (Beam beam, "Bottom Bars"): beam.BottomBars = each.Spec; break;
                case (Beam beam, "Links"): beam.Links = each.Spec; break;
                case (Column column, "Bars"): column.Bars = each.Spec; break;
                case (Column column, "Links"): column.Links = each.Spec; break;
                case (Floor floor, "Bottom Bars"): floor.BottomBars = each.Spec; break;
                case (Floor floor, "Top Bars"): floor.TopBars = each.Spec; break;
            }
    }
}
