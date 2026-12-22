using BIMDesigner.Core.Documents;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A size joists and rafters are sawn to, and its grade: its name as it is ordered, its thickness and its depth, mm. The UK's by their finished size,
/// 47 or 75 thick, C16 or C24; the US's by their nominal size, 2x4 to 2x12, No. 2 of the four species groups the IRC's tables give.
/// </summary>
public sealed record JoistSection(string Name, string Size, double Thickness, double Depth, string Grade, bool Us)
{
    private static readonly string[] UkGrades = { "C16", "C24" };

    /// <summary>The species groups of the IRC's span tables, No. 2 of each.</summary>
    public static readonly string[] UsGrades = { "DF-L No. 2", "SPF No. 2", "Hem-fir No. 2", "Southern Pine No. 2" };

    public static IReadOnlyList<JoistSection> Catalogue { get; } =
        UkGrades.SelectMany(grade => new[] { (47, 97), (47, 122), (47, 147), (47, 170), (47, 195), (47, 220), (75, 147), (75, 170), (75, 195), (75, 220) }
                .Select(size => new JoistSection($"{size.Item1} x {size.Item2} {grade}", $"{size.Item1} x {size.Item2}", size.Item1, size.Item2, grade, false)))
            .Concat(UsGrades.SelectMany(grade => new[] { ("2x4", 89), ("2x6", 140), ("2x8", 184), ("2x10", 235), ("2x12", 286) }
                .Select(size => new JoistSection($"{size.Item1} {grade} (38 x {size.Item2})", size.Item1, 38, size.Item2, grade, true))))
            .ToList();

    public static JoistSection Named(string? name, bool us = false) =>
        Catalogue.FirstOrDefault(section => section.Name == name) ?? Catalogue.First(section => section.Us == us && section.Depth >= 140);

    /// <summary>The sizes of a grade and a thickness, shallowest first.</summary>
    public static IReadOnlyList<JoistSection> Family(JoistSection like) =>
        Catalogue.Where(section => section.Us == like.Us && section.Grade == like.Grade && Math.Abs(section.Thickness - like.Thickness) < 0.5).OrderBy(section => section.Depth).ToList();

    /// <summary>The size that best fills a depth: the deepest that goes in it, a couple of millimetres' play allowed, or the shallowest - C24 in the UK, Douglas fir-larch in the US.</summary>
    public static JoistSection Fitting(bool us, double depth)
    {
        var family = Family(Named(null, us) with { Grade = us ? UsGrades[0] : "C24", Thickness = us ? 38 : 47 });
        return family.LastOrDefault(section => section.Depth <= depth + 2.5) ?? family[0];
    }

    /// <summary>The shallowest of its grade and thickness at least so deep; the deepest where none is.</summary>
    public JoistSection AtLeast(double depth)
    {
        var family = Family(this);
        return family.FirstOrDefault(section => section.Depth >= depth - 0.5) ?? family[^1];
    }
}

/// <summary>How far a size of timber goes, clear between what holds it up, and what stops it going further.</summary>
public readonly record struct AllowedSpan(double Span, string By);

/// <summary>
/// How far joists and rafters go.
/// <para>
/// In the US as the IRC's tables are made (R502.3.1, R802.4.1, R802.5.1): the NDS's allowable stresses, 1.15 for repetitive members, its size factors, 1.25 for a
/// roof live load and 1.15 for snow, and the live load's deflection to L/360 on a floor, L/240 on a ceiling or a rafter with one fixed to it, L/180 on a rafter
/// without; the shear a depth from the support; a rafter's span on its horizontal projection. It gives the tables' own figures.
/// </para>
/// <para>
/// In the UK by BS EN 1995-1-1: bending with load sharing 1.1 and shear with kcr 0.67, 1.35 of the dead load and 1.5 of what is put on; a floor joist's deflection under both,
/// with its shear's, to 0.003 of its span and no more than 14 mm - 12 without strutting - as NHBC's Standards and its span tables keep it; a rafter's or a
/// ceiling joist's final deflection to 1/250 of its span, 1/150 with no ceiling on it (National Annex, Table NA.5).
/// </para>
/// </summary>
public static class JoistSpans
{
    private const double Psf = 0.04788;

    /// <summary>What a species group's No. 2 bears, psi: bending - before its size factor - its modulus and its shear (NDS Supplement, Tables 4A and 4B).</summary>
    private static (double Fb, double E, double Fv, double Size) Nds(JoistSection section)
    {
        var size = section.Depth switch { < 100 => 1.5, < 150 => 1.3, < 200 => 1.2, < 240 => 1.1, _ => 1.0 };
        return section.Grade switch
        {
            "SPF No. 2" => (875, 1.4e6, 135, size),
            "Hem-fir No. 2" => (850, 1.3e6, 150, size),

            // Southern pine's are given size by size.
            "Southern Pine No. 2" => (section.Depth switch { < 100 => 1100, < 150 => 1000, < 200 => 925, < 240 => 800, _ => 750 }, 1.4e6, 175, 1),
            _ => (900, 1.6e6, 180, size)
        };
    }

    /// <summary>
    /// How far a US size goes, by the NDS's allowable stresses: the live and dead load, kN/m² of plan, how long the load lasts, and the live load's
    /// deflection as a share of the span.
    /// </summary>
    public static AllowedSpan Us(JoistSection section, double spacing, double live, double dead, double duration, double deflection)
    {
        var (fb, e, fv, size) = Nds(section);
        var (b, d, s) = (section.Thickness >= 37 ? 1.5 : section.Thickness / 25.4, UsDepth(section), spacing / 25.4);
        var (total, alone) = ((live + dead) / Psf * s / 144, Math.Max(1e-6, live / Psf * s / 144));
        var bending = Math.Sqrt(8 * fb * size * 1.15 * duration * b * d * d / 6 / total);
        var bent = Math.Pow(384 * e * b * d * d * d / 12 / (5 * alone * deflection), 1.0 / 3);
        var shear = 2 * (fv * duration * b * d * 2 / 3) / total + 2 * d;
        var least = Math.Min(bending, Math.Min(bent, shear));
        return new AllowedSpan(least * 25.4, least == bending ? "bending" : least == bent ? "deflection" : "shear");
    }

    /// <summary>A US size's depth as dressed, inches.</summary>
    private static double UsDepth(JoistSection section) => section.Size switch { "2x4" => 3.5, "2x6" => 5.5, "2x8" => 7.25, "2x10" => 9.25, "2x12" => 11.25, _ => section.Depth / 25.4 };

    private static TimberGrade Grade(JoistSection section) => section.Grade == "C16" ? TimberDesign.C16 : TimberDesign.C24;

    /// <summary>The longest span something is still true of, to a millimetre.</summary>
    private static double Longest(Func<double, bool> holds)
    {
        var (low, high) = (100.0, 15000.0);
        if (!holds(low)) return low;
        while (high - low > 0.5)
        {
            var middle = (low + high) / 2;
            if (holds(middle)) low = middle;
            else high = middle;
        }

        return low;
    }

    /// <summary>How far a UK floor joist goes: what is on it and what is put on it, kN/m², the joist's own weight counted besides.</summary>
    public static AllowedSpan UkFloor(JoistSection section, double spacing, double imposed, double dead, bool strutted)
    {
        var (g, q) = (dead * spacing / 1000 + SelfWeight(section), imposed * spacing / 1000);
        var limit = strutted ? 14.0 : 12.0;
        var strength = Longest(span => Strong(section, span, g, q, 0.8));
        var bent = Longest(span => Deflection(section, span, g + q) <= Math.Min(0.003 * span, limit));
        return bent <= strength ? new AllowedSpan(bent, 0.003 * bent < limit - 0.01 ? "deflection, 0.003 of the span" : $"deflection, {limit:0} mm") : new AllowedSpan(strength, "strength");
    }

    /// <summary>
    /// How far a UK rafter goes along its slope: what it carries a square metre of its slope, and what is put on it - snow, or people keeping it up - a square metre
    /// of its plan, kN/m²; whether a ceiling is fixed to it.
    /// </summary>
    public static AllowedSpan UkRafter(JoistSection section, double spacing, double pitch, double imposed, double dead, bool ceiling)
    {
        var cos = Math.Cos(pitch * Math.PI / 180);
        var (g, q) = ((dead * spacing / 1000 + SelfWeight(section)) * cos, imposed * spacing / 1000 * cos * cos);
        return Final(section, g, q, 0.9, ceiling ? 250 : 150);
    }

    /// <summary>How far a UK ceiling joist goes: the ceiling and what is laid on it, 0.25 kN/m² put on it, and someone up there, 0.9 kN where it bends it most.</summary>
    public static AllowedSpan UkCeiling(JoistSection section, double spacing, double dead)
    {
        var (g, q) = (dead * spacing / 1000 + SelfWeight(section), 0.25 * spacing / 1000);
        var strength = Longest(span => Strong(section, span, g, q, 0.8) && Strong(section, span, g, 0, 0.9, 0.9));
        var bent = Longest(span => 1.6 * Deflection(section, span, g) + Deflection(section, span, q) <= span / 250);
        return bent <= strength ? new AllowedSpan(bent, "deflection, 1/250 of the span") : new AllowedSpan(strength, "strength");
    }

    private static AllowedSpan Final(JoistSection section, double g, double q, double kmod, double ratio)
    {
        var strength = Longest(span => Strong(section, span, g, q, kmod));

        // Its final deflection: the dead load's with its creep, kdef 0.6, the snow's as it comes - ψ2 is nought for it below 1000 m.
        var bent = Longest(span => 1.6 * Deflection(section, span, g) + Deflection(section, span, q) <= span / ratio);
        return bent <= strength ? new AllowedSpan(bent, $"deflection, 1/{ratio:0} of the span") : new AllowedSpan(strength, "strength");
    }

    /// <summary>What a metre of a size weighs, kN.</summary>
    public static double SelfWeight(JoistSection section) =>
        section.Thickness * section.Depth / 1e6 * (section.Us ? 500 : section.Grade == "C16" ? 370 : 420) * 9.81 / 1000;

    /// <summary>A joist's deflection halfway along, mm, under a load along it, kN/m, its shear's with it: E the grade's mean, G a sixteenth of it.</summary>
    private static double Deflection(JoistSection section, double span, double load)
    {
        var e = Grade(section).E0Mean;
        var area = section.Thickness * section.Depth;
        return 5 * load * Math.Pow(span, 4) / (384 * e * area * section.Depth * section.Depth / 12) + 1.2 * load * span * span / (8 * e / 16 * area);
    }

    private static bool Strong(JoistSection section, double span, double g, double q, double kmod, double point = 0)
    {
        var grade = Grade(section);
        bool Holds(double load, double at, double k)
        {
            var moment = load * span * span / 8 + at * 1000 * span / 4;
            var shear = load * span / 2 + at * 1000;
            var bending = moment / (section.Thickness * section.Depth * section.Depth / 6);
            var fm = k * grade.Fm * 1.1 * TimberDesign.DepthFactor(grade, section.Depth) / grade.GammaM;
            return bending <= fm && 1.5 * shear / (0.67 * section.Thickness * section.Depth) <= k * grade.Fv / grade.GammaM;
        }

        return Holds(1.35 * g + 1.5 * q, 1.5 * point, kmod) && Holds(1.35 * g, 0, 0.6);
    }
}
