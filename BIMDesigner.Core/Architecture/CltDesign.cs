using System.Globalization;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>A floor of CLT panels, checked (round 240): its type and level, its panels, its longest span between what carries it, its depth, mm, and its checks.</summary>
public sealed record CltCheck(string Name, Floor Floor, CltType Panel, double Span, double Depth, string Grade, string By, IReadOnlyList<StrengthCheck> Checks, string Limits)
    : ISpanningFloorCheck
{
    public StrengthCheck? Worst => Checks.Count == 0 ? null : Checks.MaxBy(check => check.Ratio);

    public double Ratio => Worst?.Ratio ?? 0;

    public bool Enough => Ratio <= 1 + 1e-9;

    public string Kind => "CLT";

    public string Of => Panel.Name;
}

/// <summary>A lengthwise part of a CLT section: how far down from its face its top is and how thick it is, mm, its γ and how far its middle is from the neutral axis, below it positive.</summary>
public readonly record struct CltPart(double Top, double Thickness, double Gamma, double Offset);

/// <summary>
/// A metre width of CLT by the γ method of BS EN 1995-1-1 Annex B over a span: its lengthwise layers the parts, each cross layer between two of them
/// the joint, slipping by its rolling shear - s / K = t / (GR b) - and taking no stress of its own. Its effective bending stiffness, N mm², its lengthwise
/// area, mm², where its neutral axis is from its face, mm, and its parts; the cross layers between parts, their tops and thicknesses.
/// </summary>
public sealed record CltSection(IReadOnlyList<CltPart> Parts, IReadOnlyList<(double Top, double Thickness)> Joints, double Stiffness, double Area, double Axis, double Modulus)
{
    /// <summary>The most stress at an edge of a part under a moment, N mm a metre: σi + σm,i, (B.7) and (B.8).</summary>
    public double EdgeStress(double moment) => Parts.Max(part => Math.Abs(part.Gamma * part.Offset) + part.Thickness / 2) * Modulus * moment / Stiffness;

    /// <summary>The most rolling shear in a cross layer under a shear, N a metre: what crosses it, the parts on one side, Σ γi E Ai ai, over (EI)ef b.</summary>
    public double RollingShear(double shear)
    {
        var most = 0.0;
        for (var k = 0; k < Parts.Count - 1; k++)
            most = Math.Max(most, Math.Abs(Parts.Take(k + 1).Sum(part => part.Gamma * part.Thickness * part.Offset)) * CltDesign.Width * Modulus * shear / (Stiffness * CltDesign.Width));
        return most;
    }

    /// <summary>The shear at the neutral axis where it lies in a lengthwise part, N a metre: (B.9), the parts under it and the part's own timber below the axis; nothing where it lies in a cross layer.</summary>
    public double LengthwiseShear(double shear)
    {
        for (var i = 0; i < Parts.Count; i++)
        {
            var part = Parts[i];
            if (Axis <= part.Top || Axis >= part.Top + part.Thickness) continue;
            var below = Parts.Skip(i + 1).Sum(each => each.Gamma * each.Thickness * Math.Abs(each.Offset)) * CltDesign.Width;
            var depth = part.Top + part.Thickness - Axis;
            return shear * Modulus * (below + 0.5 * CltDesign.Width * depth * depth) / (CltDesign.Width * Stiffness);
        }

        return 0;
    }
}

/// <summary>
/// CLT floors and walls by BS EN 1995-1-1 and its UK National Annex, a metre at a time, the section by the γ method of Annex B. A floor's panels
/// simply supported over the longest span between what they bear on: their bending - the outer lamellas' edge stress - rolling shear in the cross layers
/// and shear in the lengthwise ones, at the worse of their own weight alone at kmod 0.6 and with the imposed load at 0.8; how far they sag, net final,
/// creep by kdef 0.8, against span/250; their vibration by 7.3.3 as a plate; and what is left of them in a fire by BS EN 1995-1-2, charring from the soffit
/// at β0 0.65 mm a minute, each lamella falling away as the char reaches its glue line and the next charring at twice that for its first 25 mm. A wall's
/// panels standing a storey high, pinned top and foot: compression with buckling on its lengthwise layers, with the wind between its floors, the
/// floor's panels it stands on in compression across their grain, and the same left in a fire. γM 1.25 and kdef 0.8 as glued products are taken.
/// </summary>
public static class CltDesign
{
    /// <summary>The width worked on, mm: a metre.</summary>
    public const double Width = 1000;

    /// <summary>γM for a glued product, BS EN 1995-1-1 Table 2.3 with the UK National Annex as glulam's; kdef in service class 1, Table 3.2 as plywood's, as makers' assessments take CLT.</summary>
    public const double GammaM = 1.25, Creep = 0.8;

    /// <summary>In a fire: kfi of BS EN 1995-1-2 Table 2.1 as glulam's; the one-dimensional charring rate β0 of Table 3.1, mm a minute; the zero strength layer d0 of 4.2.2, mm; and ηfi of 2.4.2(3).</summary>
    public const double FireStrength = 1.15, Charring = 0.65, ZeroStrength = 7, FireShare = 0.6;

    /// <summary>βc of BS EN 1995-1-1 (6.29) for a glued product, its lamellas straight.</summary>
    public const double Straightness = 0.1;

    /// <summary>kcr for shear in its lengthwise layers, 6.1.7(2).</summary>
    private const double Cracking = 0.67;

    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    public static IReadOnlyList<CltCheck> Of(BimDocument document, StructuralAnalysis analysis) => Of(document, analysis.Loading);

    public static IReadOnlyList<CltCheck> Of(BimDocument document, StructuralLoading loading)
    {
        var checks = new List<CltCheck>();
        foreach (var span in loading.Spans)
        {
            if (span.Span <= 0 || document.FindType<SlabType>(span.Floor.TypeId) is not { } type || Clts.In(document, type.Structure) is not { } found) continue;
            checks.Add(Check(document, span, type, found.Panel));
        }

        return checks;
    }

    /// <summary>A section's lengthwise parts by Annex B over a span, its layers from its face, a cross layer's modulus taken as nothing; null where no layer runs along it.</summary>
    public static CltSection? Section(IReadOnlyList<(double Thickness, bool Along)> layers, double span, double modulus, double rolling)
    {
        var tops = new List<(double Top, double Thickness)>();
        var joints = new List<(double Top, double Thickness)>();
        var at = 0.0;
        double? gapTop = null;
        var gap = 0.0;
        foreach (var (thickness, along) in layers)
        {
            if (thickness <= 0) continue;
            if (along)
            {
                if (tops.Count > 0 && gap <= 0) tops[^1] = (tops[^1].Top, tops[^1].Thickness + thickness);
                else
                {
                    if (tops.Count > 0) joints.Add((gapTop!.Value, gap));
                    tops.Add((at, thickness));
                }

                (gapTop, gap) = (null, 0);
            }
            else if (tops.Count > 0)
            {
                gapTop ??= at;
                gap += thickness;
            }

            at += thickness;
        }

        if (tops.Count == 0) return null;

        // The middle part is held, γ 1 - the lower of two - and each other slips against it over the cross layers between, (B.5).
        var held = tops.Count == 2 ? 1 : tops.Count / 2;
        var gammas = new double[tops.Count];
        for (var i = 0; i < tops.Count; i++)
        {
            if (i == held) { gammas[i] = 1; continue; }
            var between = joints.Skip(Math.Min(i, held)).Take(Math.Abs(held - i)).Sum(joint => joint.Thickness);
            var area = Width * tops[i].Thickness;
            gammas[i] = 1 / (1 + Math.PI * Math.PI * modulus * area * between / (rolling * Width * span * span));
        }

        var weighted = tops.Select((part, i) => gammas[i] * part.Thickness).ToList();
        var axis = tops.Select((part, i) => weighted[i] * (part.Top + part.Thickness / 2)).Sum() / weighted.Sum();
        var parts = tops.Select((part, i) => new CltPart(part.Top, part.Thickness, gammas[i], part.Top + part.Thickness / 2 - axis)).ToList();
        var stiffness = parts.Sum(part => modulus * Width * (Math.Pow(part.Thickness, 3) / 12 + part.Gamma * part.Thickness * part.Offset * part.Offset));
        return new CltSection(parts, joints, stiffness, Width * tops.Sum(part => part.Thickness), axis, modulus);
    }

    /// <summary>A metre of panel's stiffness across it, N mm²: its cross layers bending about their own middle, its lengthwise ones taken as nothing.</summary>
    public static double CrossStiffness(CltType panel)
    {
        var across = new List<(double Thickness, double Middle)>();
        var at = 0.0;
        foreach (var (thickness, along) in panel.Layers)
        {
            if (!along) across.Add((thickness, at + thickness / 2));
            at += thickness;
        }

        if (across.Count == 0) return 0;
        var middle = across.Sum(layer => layer.Thickness * layer.Middle) / across.Sum(layer => layer.Thickness);
        return panel.TimberGrade.E0Mean * Width * across.Sum(layer => Math.Pow(layer.Thickness, 3) / 12 + layer.Thickness * Math.Pow(layer.Middle - middle, 2));
    }

    /// <summary>
    /// How far a fire has charred into a panel from its face after so many minutes, mm, and that with the zero strength layer: its layers from the
    /// face burning. At β0 from the start; behind plasterboard of type A or H counted, from when it falls (3.11), at twice that until min(2 tch,
    /// tch + 25 / 2β0) (3.8); and each lamella falling away as the char reaches its glue line, the next charring at twice the rate for its first 25 mm.
    /// The zero strength layer 7 mm, grown to over the first 20 minutes, or to the start of charring where that is later (4.2.2).
    /// </summary>
    public static (double Charred, double Effective) Burnt(IReadOnlyList<double> fromFace, double minutes, double lining = 0)
    {
        var start = lining > 0 ? TimberFire.StartOfCharring(lining) : 0;
        var zero = (start > 20 ? Math.Min(1, minutes / start) : Math.Min(1, minutes / 20)) * ZeroStrength;
        if (minutes <= start) return (0, zero);

        var glues = new List<double>();
        var sum = 0.0;
        foreach (var t in fromFace.Take(Math.Max(0, fromFace.Count - 1))) glues.Add(sum += t);
        var fastUntilTime = lining > 0 ? Math.Min(2 * start, start + 25 / (2 * Charring)) : start;
        var fastUntilDepth = 0.0;
        double time = start, depth = 0;
        for (var guard = 0; guard < 1000 && time < minutes - 1e-12; guard++)
        {
            var fast = time < fastUntilTime - 1e-12 || depth < fastUntilDepth - 1e-12;
            var rate = fast ? 2 * Charring : Charring;
            var step = minutes - time;
            if (time < fastUntilTime - 1e-12) step = Math.Min(step, fastUntilTime - time);
            if (depth < fastUntilDepth - 1e-12) step = Math.Min(step, (fastUntilDepth - depth) / rate);
            var glue = glues.FirstOrDefault(each => each > depth + 1e-9);
            if (glue > 0) step = Math.Min(step, (glue - depth) / rate);
            time += step;
            depth += rate * step;
            if (glue > 0 && Math.Abs(depth - glue) < 1e-9) fastUntilDepth = Math.Max(fastUntilDepth, glue + 25);
        }

        return (depth, depth + zero);
    }

    /// <summary>A panel's layers from its top or outer face as they are left once so much has gone from its other face - its soffit, or a wall's inner face.</summary>
    public static IReadOnlyList<(double Thickness, bool Along)> Left(IReadOnlyList<(double Thickness, bool Along)> layers, double gone)
    {
        var left = layers.ToList();
        while (left.Count > 0 && gone > 1e-9)
        {
            var (thickness, along) = left[^1];
            if (thickness <= gone + 1e-9)
            {
                gone -= thickness;
                left.RemoveAt(left.Count - 1);
            }
            else
            {
                left[^1] = (thickness - gone, along);
                gone = 0;
            }
        }

        return left;
    }

    private static string F(double value, string format) => value.ToString(format, C);

    private static CltCheck Check(BimDocument document, FloorSpan span, SlabType type, CltType panel)
    {
        var name = $"{type.Name}, {document.FindLevel(span.Floor.LevelId)?.Name ?? "no level"}";
        var grade = $"{panel.Grade} lamellas, {panel.LayUp}";
        if (document.ProjectInformation.ClearanceStandard.IsUs())
            return new CltCheck(name, span.Floor, panel, span.Span, panel.Thickness, grade, "the NDS", Array.Empty<StrengthCheck>(),
                "In a US project CLT floors are designed by the NDS (Chapter 10) from their maker's ANSI/APA PRG 320 values: not worked out here.");

        var timber = panel.TimberGrade;
        var e = timber.E0Mean;
        var length = span.Span;
        var section = Section(panel.Layers, length, e, panel.RollingModulus)!;
        var list = new List<StrengthCheck>();

        // Its loads: its own weight and what is fixed on it alone at kmod 0.6, or with the imposed load at 0.8, the worse of 6.10a and 6.10b as the UK
        // National Annex has them - whichever asks more of it asks it of all three, each check's strength being kmod's share of the same.
        var psi = StructuralLoading.Psi(document, LoadNature.Imposed);
        var (g, q) = (span.Dead, span.Imposed);
        var (lasting, with) = (1.35 * g, Math.Max(1.35 * g + 1.5 * psi.Combination * q, 1.25 * g + 1.5 * q));
        var (load, kmod, under) = lasting / 0.6 > with / 0.8
            ? (lasting, 0.6, $"{F(lasting, "0.00")} kN/m² - 1.35 G, G {F(g, "0.00")}, alone, kmod 0.6")
            : (with, 0.8, $"{F(with, "0.00")} kN/m² - G {F(g, "0.00")}, Q {F(q, "0.00")} ({span.Said}) - by BS EN 1990 6.10a/b, kmod 0.8");
        var moment = load * length * length / 8;
        var shear = load * length / 2;
        double Design(double characteristic) => kmod * characteristic / GammaM;
        var outer = section.Parts.MinBy(part => part.Gamma);
        var stiffness = $"(EI)ef {F(section.Stiffness / 1e12, "0.000")} x 10¹² N mm² a metre, γ {F(outer.Gamma, "0.00")} its outer layers";
        list.Add(new StrengthCheck("Bending", section.EdgeStress(moment), Design(timber.Fm), "N/mm²", "BS EN 1995-1-1 6.1.6, Annex B (B.7), (B.8)", stiffness, under));
        if (section.Joints.Count > 0)
            list.Add(new StrengthCheck("Rolling shear", section.RollingShear(shear), Design(panel.RollingShear), "N/mm²", "BS EN 1995-1-1 6.1.7, Annex B",
                $"its cross layers, fr,k {F(panel.RollingShear, "0.00")}, GR {F(panel.RollingModulus, "0")} N/mm²", under));
        if (section.LengthwiseShear(shear) is var lengthwise and > 0)
            list.Add(new StrengthCheck("Shear along its middle layer", lengthwise, Design(Cracking * timber.Fv), "N/mm²", "BS EN 1995-1-1 6.1.7, Annex B (B.9)", $"kcr {F(Cracking, "0.00")}", under));

        // How far it sags, net final: its permanent load by 1 + kdef, the imposed by 1 + ψ2 kdef.
        double Sag(double each) => 5 * each * Math.Pow(length, 4) / (384 * section.Stiffness);
        var (byG, byQ) = (Sag(g), Sag(q));
        var final = byG * (1 + Creep) + byQ * (1 + psi.QuasiPermanent * Creep);
        list.Add(new StrengthCheck("Sag, net final", final, length / 250, "mm", "BS EN 1995-1-1 2.2.3, UK National Annex Table NA.5",
            $"{F(byG, "0.0")} mm under G and {F(byQ, "0.0")} under Q at once, kdef {F(Creep, "0.0")}, ψ2 {F(psi.QuasiPermanent, "0.0")}", "span/250 net final"));

        // Vibration by 7.3.3 as a plate: unloaded, the mass of its build-up; its frequency by (7.5); a 1 kN point load spread over bef = ℓ / 1.1 (EIB / EIℓ)^¼;
        // its unit impulse velocity by (7.6) and (7.7) - the UK National Annex's a and b as the joisted floors take them.
        var mass = Loads.Weight(document, type.Structure) * 1000 / 9.81;
        var (along, across) = (section.Stiffness * 1e-6, CrossStiffness(panel) * 1e-6);
        var metres = length / 1000;
        var (_, way) = Decks.Ways(span.Floor);
        var breadth = span.Floor.Boundary.Count >= 3 ? (span.Floor.Boundary.Max(p => Decks.V(p, way)) - span.Floor.Boundary.Min(p => Decks.V(p, way))) / 1000 : 1;
        var frequency = Math.PI / (2 * metres * metres) * Math.Sqrt(along / Math.Max(mass, 1));
        var spread = Math.Min(breadth, across > 0 ? metres / 1.1 * Math.Pow(across / along, 0.25) : breadth);
        var deflection = 1000 * Math.Pow(length, 3) / (48 * section.Stiffness / Width * spread * 1000);
        var a = length <= 4000 ? 1.8 : 16500 / Math.Pow(length, 1.1);
        var b = a <= 1 ? 180 - 60 * a : 160 - 40 * a;
        var n40 = across > 0 && frequency < 40 ? Math.Pow((Math.Pow(40 / frequency, 2) - 1) * Math.Pow(breadth / metres, 4) * along / across, 0.25) : 0;
        var velocity = 4 * (0.4 + 0.6 * n40) / (mass * breadth * metres + 200);
        var limit = Math.Pow(b, frequency * 0.02 - 1);
        list.Add(new StrengthCheck("Fundamental frequency", 8, frequency, "Hz", "BS EN 1995-1-1 7.3.3(1), (7.5)",
            frequency > 8 ? $"{F(frequency, "0.0")} Hz, over 8 Hz, {F(mass, "0")} kg/m² unloaded" : $"{F(frequency, "0.0")} Hz: under 8 Hz a special investigation is to be made"));
        list.Add(new StrengthCheck("Deflection under 1 kN", deflection, a, "mm", "BS EN 1995-1-1 7.3.3(2), (7.3)", $"spread over {F(spread, "0.00")} m, a {F(a, "0.00")} mm/kN"));
        list.Add(new StrengthCheck("Unit impulse velocity", velocity * 1000, limit * 1000, "mm/Ns²", "BS EN 1995-1-1 7.3.3(2), (7.4)", $"n40 {F(n40, "0.0")}, b {F(b, "0")}, ζ 0.02, {F(breadth, "0.0")} m wide"));

        // What is left of it in the fire the building wants, from its soffit: at 20th percentile strength, kfi 1.15, kmod,fi and γM,fi 1.0, under G + ψ1 Q.
        var period = FireDesign.PeriodOf(document);
        if (period.Minutes > 0)
        {
            var lining = TimberFire.Counted(FireDesign.BoardsAfter(document, type.Structure));
            var (charred, gone) = Burnt(panel.Lamellas.AsEnumerable().Reverse().ToList(), period.Minutes, lining);
            var left = Left(panel.Layers, gone);
            var fire = g + psi.Frequent * q;
            var behind = lining > 0 ? $" behind {F(lining, "0.#")} mm of plasterboard counted" : string.Empty;
            var said = $"REI {period.Minutes}: {F(charred, "0.0")} mm charred from its soffit{behind}, {F(gone, "0.0")} with the zero strength layer, {CltType.LayUpText(left.Select(layer => Math.Round(layer.Thickness, 1)))} left";
            var fireUnder = $"{F(fire, "0.00")} kN/m², G + ψ1 Q, ψ1 {F(psi.Frequent, "0.0")}";
            if (Section(left, length, e, panel.RollingModulus) is not { } hot)
                list.Add(new StrengthCheck("In fire: burnt through", gone, panel.Thickness, "mm", "BS EN 1995-1-2 3.4, 4.2.2", said, fireUnder));
            else
            {
                var (fireMoment, fireShear) = (fire * length * length / 8, fire * length / 2);
                list.Add(new StrengthCheck("In fire: bending", hot.EdgeStress(fireMoment), FireStrength * timber.Fm, "N/mm²", "BS EN 1995-1-2 4.2.2, 2.3", said, fireUnder));
                if (hot.Joints.Count > 0)
                    list.Add(new StrengthCheck("In fire: rolling shear", hot.RollingShear(fireShear), FireStrength * panel.RollingShear, "N/mm²", "BS EN 1995-1-2 4.2.2, 2.3", said, fireUnder));
            }
        }

        var notes = new List<string>
        {
            $"{panel.Name} panels, {panel.Grade} lamellas, spanning {Units.Metres(length, "0.00")} between the walls or beams they bear on, simply supported, their outer layers along the span",
            "the γ method of Annex B over that span, the cross layers' rolling shear the slip between the lengthwise ones and their own stiffness taken as nothing"
        };
        if (span.Overhang > 300) notes.Add($"it runs {Units.Metres(span.Overhang, "0.00")} past a support to its edge: a cantilever is not checked");
        notes.Add("its panels' joints and their screws, its bearings across the grain, holes cut in it and point loads on it are its maker's and designer's to check");
        var limits = char.ToUpperInvariant(notes[0][0]) + string.Join("; ", notes)[1..] + ".";
        return new CltCheck(name, span.Floor, panel, length, panel.Thickness, grade, "BS EN 1995-1-1, BS EN 1995-1-2 and the UK National Annex", list, limits);
    }

    /// <summary>A wall's lengthwise layers' least radius of gyration, mm, and kc for its buckling over a height (6.3.2): λrel = λ / π √(fc,0,k / E0,05), βc 0.1.</summary>
    public static (double Radius, double Relative, double Kc) Buckling(CltSection section, TimberGrade timber, double height)
    {
        var radius = Math.Sqrt(section.Stiffness / (section.Modulus * section.Area));
        var relative = height / radius / Math.PI * Math.Sqrt(timber.Fc0 / timber.E05);
        if (relative <= 0.3) return (radius, relative, 1);
        var k = 0.5 * (1 + Straightness * (relative - 0.3) + relative * relative);
        return (radius, relative, Math.Min(1, 1 / (k + Math.Sqrt(k * k - relative * relative))));
    }

    /// <summary>fc,90,k of the lamellas, N/mm², BS EN 338:2016 Table 1.</summary>
    public static double AcrossGrain(TimberGrade timber) => timber.Name == "C16" ? 2.2 : 2.5;

    /// <summary>
    /// A metre of CLT wall: its load, kN a metre, the wind on it, kN/m², at kmod, so high between its floors, its lengthwise layers upright. Compression
    /// with buckling (6.3.2), and with the wind's bending between its floors (6.23), the rolling shear the wind brings; standing on a CLT floor, that
    /// floor's top lamellas in compression across their grain under it, its thickness and 30 mm spread to one side (6.1.5), kc,90 1.0.
    /// </summary>
    public static IEnumerable<StrengthCheck> WallChecks(CltType panel, double height, double load, double wind, double kmod, bool onClt = false)
    {
        var timber = panel.TimberGrade;
        var section = Section(panel.Layers, height, timber.E0Mean, panel.RollingModulus)!;
        var (_, relative, kc) = Buckling(section, timber, height);
        double Design(double characteristic) => kmod * characteristic / GammaM;
        var compression = load * 1000 / section.Area;
        var fc = Design(timber.Fc0);
        yield return new StrengthCheck("Compression with buckling", compression, kc * fc, "N/mm²", "BS EN 1995-1-1 6.3.2",
            $"kc {F(kc, "0.00")}, λrel {F(relative, "0.00")}, {F(section.Area / Width, "0")} mm of it upright, (EI)ef by Annex B over {F(height, "0")} mm, kmod {F(kmod, "0.0")}");
        if (wind > 0)
        {
            var bending = section.EdgeStress(wind * height * height / 8);
            var fm = Design(timber.Fm);
            yield return new StrengthCheck("Buckling with bending", compression / (kc * fc) + bending / fm, 1, "", "BS EN 1995-1-1 6.3.2 (6.23)",
                $"{F(wind, "0.00")} kN/m² of wind between its floors, σm {F(bending, "0.00")} N/mm²");
            yield return new StrengthCheck("Rolling shear under the wind", section.RollingShear(wind * height / 2), Design(panel.RollingShear), "N/mm²", "BS EN 1995-1-1 6.1.7, Annex B", "its cross layers");
        }

        if (onClt)
            yield return new StrengthCheck("Bearing on the floor's panels", load / (panel.Thickness + 30), Design(AcrossGrain(timber)), "N/mm²", "BS EN 1995-1-1 6.1.5",
                $"{F(panel.Thickness + 30, "0")} mm of the floor, its thickness and 30 to one side, kc,90 1.0, fc,90,k {F(AcrossGrain(timber), "0.0")}");
    }

    /// <summary>
    /// Whether a wall stands on a floor of CLT panels: one whose top is at its foot, under its middle - or, as a platform's walls stand over those
    /// below, on its edge, within half the wall's thickness of it.
    /// </summary>
    public static bool OnClt(BimDocument document, Wall wall)
    {
        var foot = wall.GetBaseElevation(document);
        var middle = new Point2D((wall.Start.X + wall.End.X) / 2, (wall.Start.Y + wall.End.Y) / 2);
        var half = (document.GetWallType(wall)?.Width ?? 0) / 2 + 1;
        bool Under(Floor floor) => Polygon2D.Contains(floor.Boundary, middle)
                                   || floor.Boundary.Select((p, i) => Line2D.DistanceFromSegment(middle, p, floor.Boundary[(i + 1) % floor.Boundary.Count])).Min() <= half;
        return document.All<Floor>().Any(floor => Clts.In(document, floor) is not null && Math.Abs(floor.GetTopElevation(document) - foot) <= 50
                                                  && floor.Boundary.Count >= 3 && Under(floor));
    }

    /// <summary>A CLT wall by its analysis: the most its foot or any band of it carries under each combination, the wind on it, and the floor it stands on.</summary>
    public static WallCheck Wall(BimDocument document, SecondOrderAnalysis second, AnalyticalPanel panel, CltType clt)
    {
        var analysis = second.Analysis;
        if (document.ProjectInformation.ClearanceStandard.IsUs())
            return new WallCheck(panel, clt.Name, string.Empty, Array.Empty<StrengthCheck>(), 0, clt.Thickness,
                "Not checked: in a US project CLT walls are designed by the NDS (Chapter 10) from their maker's ANSI/APA PRG 320 values.");

        var (height, held, _, _) = MasonryDesign.Holding(analysis.Model, panel);
        var effective = held ? height : 2 * height;
        var onClt = panel.Element is Wall wall && OnClt(document, wall);
        var bands = second.WallStretches(panel, height);
        var worst = MemberStrength.Worst(bands.Select(entry =>
        {
            var load = entry.Bands.Select(band => Math.Max(0, -band.Vertical)).DefaultIfEmpty(0).Max();
            var wind = TimberWallDesign.WindOn(analysis.Loading, panel, entry.Combination);
            var kmod = TimberDesign.Accidental(entry.Combination) ? TimberDesign.Instantaneous : TimberDesign.Kmod(entry.Combination);
            return (entry.Combination.Name, WallChecks(clt, effective, load, wind, kmod, onClt));
        })).ToList();
        return new WallCheck(panel, $"{clt.Name}, {clt.Grade} lamellas", "BS EN 1995-1-1 and its UK National Annex", worst, effective, clt.Thickness,
            $"Its panels' lengthwise layers upright, {(held ? "held at its top and foot" : "free at its top, its effective height twice its height")}; its load taken on its middle, the wind on it between its floors by statics. " +
            "Its racking is its panels' joints, hold-downs and angle brackets, which are its maker's to design; holes cut in it are not checked. In the analysis it bends up its lengthwise layers at their own stiffness, and across them at its cross layers'.");
    }

    /// <summary>
    /// A CLT wall in the fire the building wants, from its inner face, behind the plasterboard counted there: what is left of its panels upright, under ηfi 0.6 of the most it carries
    /// (BS EN 1995-1-2 2.4.2(3)), at 20th percentile strength - kfi 1.15, kmod,fi and γM,fi 1.0 - buckling over its height as cold.
    /// </summary>
    public static FireCheck WallInFire(BimDocument document, SecondOrderAnalysis second, AnalyticalPanel panel, WallType type, CltType clt, int minutes)
    {
        var analysis = second.Analysis;
        var (height, held, _, _) = MasonryDesign.Holding(analysis.Model, panel);
        var effective = held ? height : 2 * height;
        var timber = clt.TimberGrade;
        var lining = TimberFire.Counted(FireDesign.BoardsAfter(document, type.Structure));
        var (charred, gone) = Burnt(clt.Lamellas.AsEnumerable().Reverse().ToList(), minutes, lining);
        var left = Left(clt.Layers, gone);
        var most = second.WallStretches(panel, height).SelectMany(entry => entry.Bands).Select(band => Math.Max(0, -band.Vertical)).DefaultIfEmpty(0).Max();
        var load = FireShare * most;
        var behind = lining > 0 ? $" behind {F(lining, "0.#")} mm of plasterboard counted" : string.Empty;
        var said = $"{F(charred, "0.0")} mm charred from its inner face{behind}, {F(gone, "0.0")} with the zero strength layer, {CltType.LayUpText(left.Select(layer => Math.Round(layer.Thickness, 1)))} left";
        var limits = "A fire from its inner face, the lamellas falling away as the char reaches their glue lines. A tested wall takes a Fire Rating on its type.";
        if (Section(left, effective, timber.E0Mean, clt.RollingModulus) is not { } hot)
            return new FireCheck(panel.Name, "Wall", minutes, new[] { new StrengthCheck("Burnt through", gone, clt.Thickness, "mm", "BS EN 1995-1-2 3.4, 4.2.2", said) },
                $"a lining, or a Fire Rating for {minutes} minutes", limits);

        var (_, relative, kc) = Buckling(hot, timber, effective);
        var check = new StrengthCheck("In fire: compression with buckling", load * 1000 / hot.Area, kc * FireStrength * timber.Fc0, "N/mm²", "BS EN 1995-1-2 4.2.2, 2.4.2(3)",
            $"{said}; {F(load, "0.0")} kN/m, ηfi 0.6 of {F(most, "0.0")}, kc {F(kc, "0.00")}, λrel {F(relative, "0.00")}");
        return new FireCheck(panel.Name, "Wall", minutes, new[] { check }, check.Ratio <= 1 ? string.Empty : $"a lining, or a Fire Rating for {minutes} minutes", limits);
    }
}
