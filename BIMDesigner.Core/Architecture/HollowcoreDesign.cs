using System.Globalization;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Materials;

namespace BIMDesigner.Core.Architecture;

/// <summary>A floor of hollowcore units, checked (round 239): its type and level, its units, its longest span between what carries it, its depths, mm, and its checks.</summary>
public sealed record HollowcoreCheck(string Name, Floor Floor, HollowcoreType Unit, double Span, double Depth, double Topping, string Grade, string By, IReadOnlyList<StrengthCheck> Checks, string Limits)
    : ISpanningFloorCheck
{
    public StrengthCheck? Worst => Checks.Count == 0 ? null : Checks.MaxBy(check => check.Ratio);

    public double Ratio => Worst?.Ratio ?? 0;

    public bool Enough => Ratio <= 1 + 1e-9;

    public string Kind => Topping > 0 ? "Hollowcore, topped" : "Hollowcore";

    public string Of => Unit.Name;
}

/// <summary>
/// Precast prestressed hollowcore floors by BS EN 1992-1-1 and BS EN 1168, each unit over the longest span between the beams or walls it bears on,
/// simply supported as such units are; per metre of floor, its units' figures over their width. Its strands' pull first, as they are cut free on the
/// bed - its top's tension and its soffit's compression where the whole of it has reached the concrete, its own weight not yet bending it (7.1(2),
/// 5.10.2.2(5)). Then in service, the prestress less its losses: its soffit kept uncracked under the frequent loads, within fctm, as units without
/// links are (7.1(2)), and its top's compression under the quasi-permanent within 0.45 fck (7.2(3)). At the ultimate limit state its bending, the
/// strands' strain from their prestress and the concrete's at 0.0035, their stress at most fp0.1k / γs (6.1, 3.3.6(7)), the concrete's rectangular
/// block round the cores (3.1.7(3)); and its webs' shear uncracked, their prestress growing over its transmission length (6.2.2(2), 8.10.2.2). How
/// far it sags, the strands' camber against what is on it, at the long-term modulus Ecm / (1 + φ), against span/250, and what comes after the floor is
/// finished against span/500 (7.4.1(4), (5)); and its strands' axis distance for the fire resistance the building wants (BS EN 1992-1-2 Table 5.8).
/// A structural topping is taken as weight on the units, not working with them: on the safe side.
/// </summary>
public static class HollowcoreDesign
{
    /// <summary>The creep coefficient taken for its long-term sag: a unit indoors, loaded at a few weeks old.</summary>
    public const double Creep = 2.0;

    /// <summary>The strain the concrete crushes at, εcu3 (BS EN 1992-1-1 Table 3.1), and γP,fav, the prestress's partial factor where it helps (2.4.2.2(1), the UK National Annex).</summary>
    private const double Crushing = 0.0035, Favourable = 0.9;

    public static IReadOnlyList<HollowcoreCheck> Of(BimDocument document, StructuralAnalysis analysis) => Of(document, analysis.Loading);

    public static IReadOnlyList<HollowcoreCheck> Of(BimDocument document, StructuralLoading loading)
    {
        var checks = new List<HollowcoreCheck>();
        foreach (var span in loading.Spans)
        {
            if (span.Span <= 0 || document.FindType<SlabType>(span.Floor.TypeId) is not { } type || Hollowcores.In(document, type.Structure) is not { } found) continue;
            checks.Add(Check(document, span, type, found.Index, found.Layer, found.Unit));
        }

        return checks;
    }

    /// <summary>The concrete's mean tensile strength, fctm, N/mm² (BS EN 1992-1-1 Table 3.1).</summary>
    public static double TensileMean(double fck) => fck <= 50 ? 0.30 * Math.Pow(fck, 2.0 / 3) : 2.12 * Math.Log(1 + (fck + 8) / 10);

    /// <summary>Its mean modulus, Ecm, N/mm² (Table 3.1).</summary>
    public static double Modulus(double fck) => 22000 * Math.Pow((fck + 8) / 10, 0.3);

    /// <summary>A cylinder strength as its class, C fck / fck,cube.</summary>
    public static string GradeOf(double fck) => fck switch
    {
        30 => "C30/37", 35 => "C35/45", 40 => "C40/50", 45 => "C45/55", 50 => "C50/60", 55 => "C55/67", 60 => "C60/75", 70 => "C70/85",
        _ => $"fck {fck.ToString("0.#", CultureInfo.InvariantCulture)}"
    };

    /// <summary>
    /// How far along its strands their prestress takes to reach the concrete, lpt, mm (BS EN 1992-1-1 8.10.2.2): α1 α2 φ σpm0 / fbpt - α1 1.25 as they
    /// are cut free, α2 0.19 for seven-wire strand, fbpt = ηp1 η1 fctd(t), ηp1 3.2, η1 1.0, fctd(t) = 0.7 fctm(t) / 1.5.
    /// </summary>
    public static double TransmissionLength(HollowcoreType unit)
    {
        var bond = 3.2 * 1.0 * 0.7 * TensileMean(unit.TransferStrength) / 1.5;
        return 1.25 * 0.19 * unit.StrandDiameter * unit.Prestress / bond;
    }

    /// <summary>
    /// A unit's plastic moment resistance, N mm, the depth of its neutral axis, mm, and the stress its strands reach, N/mm²: the concrete's block
    /// 0.8 x deep at 0.85 fck / 1.5 (3.1.7(3), αcc 0.85 by the UK National Annex) across the unit less the cores it reaches into; the strands strained
    /// by their prestress less its losses and by the concrete crushing at 0.0035 at the top, at Ep ε but at most fp0.1k / 1.15 (3.3.6(7)).
    /// </summary>
    public static (double Moment, double Axis, double Stress) Bending(HollowcoreType unit)
    {
        var dp = unit.Depth - unit.StrandHeight;
        var fcd = 0.85 * unit.Strength / 1.5;
        var fpd = HollowcoreType.ProofStress / 1.15;
        var pre = unit.Prestress * (1 - unit.Losses / 100) / HollowcoreType.StrandModulus;
        double Stress(double x) => Math.Min(fpd, HollowcoreType.StrandModulus * (pre + Crushing * (dp - x) / x));

        var (low, high) = (1e-3, dp);
        for (var i = 0; i < 80; i++)
        {
            var x = (low + high) / 2;
            if (Compressed(unit, 0.8 * x).Area * fcd > unit.SteelArea * Stress(x)) high = x;
            else low = x;
        }

        var axis = (low + high) / 2;
        var (area, moment) = Compressed(unit, 0.8 * axis);
        var force = unit.SteelArea * Stress(axis);
        return (force * (dp - moment / area), axis, Stress(axis));
    }

    /// <summary>The concrete of a unit from its top down so deep, mm², and its first moment about the top, mm³: in thin slices, each the unit's width less the cores' chords.</summary>
    public static (double Area, double Moment) Compressed(HollowcoreType unit, double depth)
    {
        depth = Math.Min(depth, unit.Depth);
        var steps = Math.Max(1, (int)Math.Ceiling(depth / 0.25));
        var dy = depth / steps;
        var (r, middle) = (unit.CoreDiameter / 2, unit.Depth / 2);
        double area = 0, moment = 0;
        for (var i = 0; i < steps; i++)
        {
            var y = (i + 0.5) * dy;
            var off = Math.Abs(y - middle);
            var width = unit.Width - (off < r ? unit.Cores * 2 * Math.Sqrt(r * r - off * off) : 0);
            area += width * dy;
            moment += width * dy * y;
        }

        return (area, moment);
    }

    /// <summary>The axis distance a one-way slab simply supported wants for so long in a fire, mm, reinforcing steel's (BS EN 1992-1-2 Table 5.8): strands want 15 more (5.2(5)).</summary>
    public static double AxisFor(int minutes) => minutes switch
    {
        <= 30 => 10,
        <= 60 => 20,
        <= 90 => 30,
        <= 120 => 40,
        <= 180 => 55,
        _ => 65
    };

    private static HollowcoreCheck Check(BimDocument document, FloorSpan span, SlabType type, int index, MaterialLayer layer, HollowcoreType unit)
    {
        var structure = type.Structure;
        var topping = Hollowcores.ToppingOf(document, structure, index);
        var over = topping?.Thickness ?? 0;
        var depth = unit.Depth + over;
        var c = CultureInfo.InvariantCulture;
        var grade = $"{GradeOf(unit.Strength)} units, {unit.Strands} x {unit.StrandDiameter.ToString("0.0", c)} mm strands";
        var name = $"{type.Name}, {document.FindLevel(span.Floor.LevelId)?.Name ?? "no level"}";
        if (document.ProjectInformation.ClearanceStandard.IsUs())
            return new HollowcoreCheck(name, span.Floor, unit, span.Span, depth, over, grade, "ACI 318-19", Array.Empty<StrengthCheck>(),
                "In a US project hollowcore units are chosen from their maker's load tables, designed by ACI 318 and the PCI Design Handbook: not worked out here.");

        var length = span.Span / 1000;
        var k = unit.Width / 1000;
        var (fck, fci) = (unit.Strength, unit.TransferStrength);
        var (fctm, fctmTransfer) = (TensileMean(fck), TensileMean(fci));
        var (area, inertia, modulus, e) = (unit.Area, unit.Inertia, unit.Modulus, unit.Eccentricity);
        var dp = unit.Depth - unit.StrandHeight;
        var transfer = unit.Prestress * unit.SteelArea;
        var lasting = transfer * (1 - unit.Losses / 100);
        var list = new List<StrengthCheck>();
        var notes = new List<string>();

        // As the strands are cut free: the whole prestress where it has reached the concrete, the unit's own weight bending it next to nothing so near its end.
        var top = transfer / area - transfer * e / modulus;
        var soffit = transfer / area + transfer * e / modulus;
        var cut = $"P0 {(transfer / 1000).ToString("0", c)} kN a unit, σpm0 {unit.Prestress.ToString("0", c)} N/mm²";
        list.Add(new StrengthCheck("Top tension as the strands are cut", Math.Max(0, -top), fctmTransfer, "N/mm²", "BS EN 1992-1-1 7.1(2)", $"within fctm(t) at fck(t) {fci.ToString("0", c)} N/mm²", cut));
        list.Add(new StrengthCheck("Soffit compression as the strands are cut", soffit, 0.6 * fci, "N/mm²", "BS EN 1992-1-1 5.10.2.2(5)", $"0.6 fck(t), fck(t) {fci.ToString("0", c)} N/mm²", cut));

        // Its loads, the worse of 6.10a and 6.10b as the UK National Annex has them; and in service, per metre of floor.
        var psi = StructuralLoading.Psi(document, LoadNature.Imposed);
        var (g, q) = (span.Dead, span.Imposed);
        var ultimate = Math.Max(1.35 * g + 1.5 * psi.Combination * q, 1.25 * g + 1.5 * q);
        var under = $"{ultimate.ToString("0.00", c)} kN/m² - G {g.ToString("0.00", c)}, Q {q.ToString("0.00", c)} ({span.Said}) - by BS EN 1990 6.10a/b";
        var (frequent, quasi) = (g + psi.Frequent * q, g + psi.QuasiPermanent * q);
        double Moment(double load) => load * length * length / 8;
        double PerMetre(double unitMoment) => unitMoment / 1e6 / k;

        var lastingSaid = $"P {(lasting / 1000).ToString("0", c)} kN a unit, {unit.Losses.ToString("0", c)}% lost";
        list.Add(new StrengthCheck("Soffit uncracked", Moment(frequent), PerMetre(modulus * (lasting / area + lasting * e / modulus + fctm)), "kNm/m", "BS EN 1992-1-1 7.1(2)",
            $"its tension within fctm {fctm.ToString("0.00", c)} N/mm², {lastingSaid}", $"{frequent.ToString("0.00", c)} kN/m², the frequent loads, ψ1 {psi.Frequent.ToString("0.0", c)}"));
        list.Add(new StrengthCheck("Top compression", Moment(quasi), PerMetre(modulus * (0.45 * fck - lasting / area + lasting * e / modulus)), "kNm/m", "BS EN 1992-1-1 7.2(3)",
            $"within 0.45 fck, its creep linear, {lastingSaid}", $"{quasi.ToString("0.00", c)} kN/m², the quasi-permanent loads, ψ2 {psi.QuasiPermanent.ToString("0.0", c)}"));

        // Bending at the ultimate limit state.
        var (resistance, axis, stress) = Bending(unit);
        list.Add(new StrengthCheck("Bending", Moment(ultimate), PerMetre(resistance), "kNm/m", "BS EN 1992-1-1 6.1, 3.3.6(7)",
            $"dp {dp.ToString("0", c)} mm, x {axis.ToString("0.0", c)} mm, strands at {stress.ToString("0", c)} N/mm²", under));

        // Shear in its webs, uncracked: where 45 degrees from the bearing's inner edge reaches the centroid, the prestress so far along its transmission length.
        var transmission = 1.2 * TransmissionLength(unit);
        var reach = unit.Bearing + unit.Depth / 2;
        var share = Math.Min(1, reach / transmission);
        var compression = Favourable * lasting / area;
        var fctd = 0.7 * fctm / 1.5;
        var webs = inertia * unit.WebWidth / unit.FirstMoment * Math.Sqrt(fctd * fctd + share * compression * fctd);
        list.Add(new StrengthCheck("Shear", ultimate * length / 2, webs / 1000 / k, "kN/m", "BS EN 1992-1-1 6.2.2(2), 8.10.2.2",
            $"bw {unit.WebWidth.ToString("0", c)} mm a unit, αl {share.ToString("0.00", c)} - lx {reach.ToString("0", c)} of lpt2 {transmission.ToString("0", c)} mm - σcp {compression.ToString("0.00", c)} N/mm²", under));

        // How far it sags, long term: what is on it down, the strands' pull up, both at Ecm / (1 + φ).
        var lasts = Modulus(fck) / (1 + Creep);
        double Sag(double load) => 5 * load * k * Math.Pow(span.Span, 4) / (384 * lasts * inertia);
        var camber = lasting * e * span.Span * span.Span / (8 * lasts * inertia);
        var down = Sag(quasi);
        var own = unit.WeightOf(document.FindMaterial(layer.MaterialId)?.Density ?? 2400);
        var cast = topping is null ? 0 : topping.Thickness / 1000 * (document.FindMaterial(topping.MaterialId)?.Density ?? 2400) * 9.81 / 1000;
        var later = Math.Max(0, g - own - cast) + psi.QuasiPermanent * q;
        var after = Sag(later);
        list.Add(new StrengthCheck("Sag, all told", Math.Max(0, down - camber), span.Span / 250, "mm", "BS EN 1992-1-1 7.4.1(4)",
            $"{down.ToString("0.0", c)} mm down, {camber.ToString("0.0", c)} up from the strands, at Ecm / (1 + φ), φ {Creep.ToString("0.0", c)}", $"{quasi.ToString("0.00", c)} kN/m², the quasi-permanent loads"));
        if (camber > down) notes.Add($"it stays {(camber - down).ToString("0.0", c)} mm cambered up");
        list.Add(new StrengthCheck("Sag after it is finished", after, span.Span / 500, "mm", "BS EN 1992-1-1 7.4.1(5)", string.Empty,
            $"{later.ToString("0.00", c)} kN/m² - finishes, partitions and ψ2 of the imposed load"));

        // Its strands' cover for the fire resistance the building wants of it.
        var period = FireDesign.PeriodOf(document);
        if (period.Minutes > 0)
        {
            var wants = AxisFor(period.Minutes) + 15;
            list.Add(new StrengthCheck("Strands' axis distance in a fire", wants, unit.StrandHeight, "mm", "BS EN 1992-1-2 Table 5.8, 5.2(5)",
                $"REI {period.Minutes}: {AxisFor(period.Minutes).ToString("0", c)} mm, 15 more for strands", string.Empty));
        }

        if (topping is not null) notes.Add($"its {over.ToString("0", c)} mm structural topping is taken as weight on the units, not working with them");
        if (span.Overhang > 300) notes.Add($"it runs {Units.Metres(span.Overhang, "0.00")} past a beam to its edge: a cantilever is not checked");
        notes.Add($"its {unit.Bearing.ToString("0", c)} mm bearings, the grouted joints and ties between the units, holes cut in them, and the bursting and splitting where the strands are anchored (BS EN 1168 4.3.3) are its maker's to check");
        var said = $"{unit.Name} units, {unit.Strands} strands of {unit.StrandDiameter.ToString("0.0", c)} mm at {unit.StrandHeight.ToString("0", c)} mm over their soffit, "
                   + $"spanning {Units.Metres(span.Span, "0.00")} between the beams or walls they bear on{(topping is null ? string.Empty : $" under {over.ToString("0", c)} mm of concrete cast on them")}. "
                   + char.ToUpperInvariant(notes[0][0]) + string.Join("; ", notes)[1..] + ".";
        return new HollowcoreCheck(name, span.Floor, unit, span.Span, depth, over, grade, "BS EN 1992-1-1, BS EN 1168", list, said);
    }
}
