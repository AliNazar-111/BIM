using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>A joint or bearing checked: where it is, what kind, its checks, what it wants that the model does not hold, and what is left out.</summary>
public sealed record JointCheck(string Name, string Kind, IReadOnlyList<StrengthCheck> Checks, string Wants, string Limits, IReadOnlyList<AnalyticalMember>? Joined = null)
{
    public StrengthCheck? Worst => Checks.Count == 0 ? null : Checks.MaxBy(check => check.Ratio);

    public double Ratio => Worst?.Ratio ?? 0;

    public bool Enough => Ratio <= 1 + 1e-9;

    /// <summary>The steel joint it is: as given in the model, or as designed here where none is (round 182).</summary>
    public SteelJoint? Joint { get; init; }

    /// <summary>The member whose field holds that joint, and the field: a beam's Start Joint or End Joint, a column's Base Plate.</summary>
    public Element? Holder { get; init; }

    public string? Field { get; init; }

    /// <summary>Whether the joint was given in the model rather than designed here.</summary>
    public bool Given { get; init; }
}

/// <summary>A cavity wall tie, by what PD 6697 asks of each type: its declared tension and compression, kN, and the tallest building it is for, m.</summary>
public sealed record TieType(string Name, double Tension, double Compression, double Height);

/// <summary>
/// What holds one thing to another. The model holds no padstones, lintels, ties, end plates, base plates or hangers, so like a slab's punching links
/// each joint says what it wants, from the forces at it. Where a beam lands on masonry, BS EN 1996-1-1 6.1.3, a padstone where it comes to one; over each opening in a loaded masonry
/// wall, the lintel it wants and its bearing; each cavity wall's ties by (6.20) and PD 6697; timber across the grain, BS EN 1995-1-1 6.1.5 or the NDS 3.10;
/// a steel beam's end as a partial depth end plate, BS EN 1993-1-8 or AISC 360-16 Chapter J; and a steel column's base plate.
/// </summary>
public static class JointDesign
{
    private const double Psi = 0.00689476;

    /// <summary>What a lintel bears on at each end, mm, as lintel makers ask.</summary>
    public const double LintelBearing = 150;

    /// <summary>The least a concentrated load may bear on a wall, mm (8.1.6).</summary>
    public const double LeastBearing = 90;

    /// <summary>The least ties a square metre of cavity wall in the UK, 900 by 450, as PD 6697 is quoted.</summary>
    public const double LeastTies = 2.5;

    /// <summary>Lightest first, as PD 6697:2019 Table 12 is quoted.</summary>
    public static readonly IReadOnlyList<TieType> TieTypes = new[]
    {
        new TieType("Type 4", 0.65, 0.35, 10), new TieType("Type 3", 1.1, 0.65, 15), new TieType("Type 2", 1.8, 1.05, 15), new TieType("Type 1", 2.5, 2.0, double.PositiveInfinity)
    };

    // ---- on masonry --------------------------------------------------------------------

    /// <summary>The effective length of a bearing at mid height of a wall, mm: the load spreading at 60° to the horizontal each way, as far as the wall goes (Figure 6.2).</summary>
    public static double EffectiveLength(double bearing, double toNearEnd, double toFarEnd, double height)
    {
        var spread = height / 2 * Math.Tan(Math.PI / 6);
        return bearing + Math.Min(toNearEnd, spread) + Math.Min(toFarEnd, spread);
    }

    /// <summary>
    /// BS EN 1996-1-1 (6.11): β = (1 + 0.3 a1/hc)(1.5 - 1.1 Ab/Aef), Ab/Aef no more than 0.45, β at least 1 and no more than the lesser of 1.25 + a1/2hc and 1.5.
    /// </summary>
    public static double Enhancement(double a1, double height, double loaded, double effective)
    {
        var beta = (1 + 0.3 * a1 / height) * (1.5 - 1.1 * Math.Min(0.45, loaded / effective));
        return Math.Clamp(beta, 1, Math.Min(1.25 + a1 / (2 * height), 1.5));
    }

    /// <summary>
    /// A load landing on a masonry wall, kN, on so much of its length and all of its thickness. Where the wall alone will not take it, a padstone by 6.1.3(7): as wide as the wall, over 200 high,
    /// over three times the bearing long, the stress beneath it no more than 1.5 fd. What is said of it is what it wants.
    /// </summary>
    public static (StrengthCheck Check, string Wants) OnMasonry(double force, double bearing, double t, double toNearEnd, double toFarEnd, double height, double fd)
    {
        var (loaded, effective) = (bearing * t, EffectiveLength(bearing, toNearEnd, toFarEnd, height) * t);
        var beta = Enhancement(toNearEnd, height, loaded, effective);
        var carries = beta * loaded * fd / 1000;
        var said = $"β {beta:0.00} on {bearing:0} by {t:0} mm, fd {fd:0.00}, taken as a solid unit";
        if (force <= carries) return (new StrengthCheck("Bearing on the wall", force, carries, "kN", "6.1.3", said), string.Empty);

        var length = Math.Ceiling(Math.Max(3 * bearing, force * 1000 / (1.5 * fd * t)) / 25) * 25;
        if (length > bearing + toNearEnd + toFarEnd)
            return (new StrengthCheck("Bearing on the wall", force, carries, "kN", "6.1.3", $"{said}; a padstone would want {length:0} mm, more than the wall has"), string.Empty);
        return (new StrengthCheck("Bearing on a padstone", force, 1.5 * fd * t * length / 1000, "kN", "6.1.3(7)", $"needs a padstone: the wall alone takes {carries:0.0} kN"), $"a padstone {length:0} long, 215 high and {t:0} wide");
    }

    /// <summary>A lintel's end on a masonry wall, and the bearing it wants if 150 will not do.</summary>
    public static (StrengthCheck Check, double Bearing) LintelEnd(double force, double t, double toNearEnd, double toFarEnd, double height, double fd)
    {
        for (var bearing = LintelBearing; bearing <= Math.Min(600, LintelBearing + toFarEnd); bearing += 25)
        {
            var (loaded, effective) = (bearing * t, EffectiveLength(bearing, toNearEnd, toFarEnd, height) * t);
            var carries = Enhancement(toNearEnd, height, loaded, effective) * loaded * fd / 1000;
            if (force <= carries) return (new StrengthCheck("Lintel's end on the wall", force, carries, "kN", "6.1.3", $"bearing {bearing:0} mm, fd {fd:0.00}"), bearing);
        }

        var (first, area) = (LintelBearing * t, EffectiveLength(LintelBearing, toNearEnd, toFarEnd, height) * t);
        return (new StrengthCheck("Lintel's end on the wall", force, Enhancement(toNearEnd, height, first, area) * first * fd / 1000, "kN", "6.1.3", "no bearing the wall has is enough"), LintelBearing);
    }

    /// <summary>
    /// The lightest tie for a wind on the wall, kN/m², and a building so tall, m: nt = WEd / Fd by (6.20), Fd the lesser declared value over γM 3.0; 2.5 a square metre where that will do, else as many as it comes to of the heaviest.
    /// WEd is what passes between the leaves.
    /// </summary>
    public static (TieType Type, double Density, double Needed) TiesFor(double wind, double height)
    {
        foreach (var type in TieTypes.Where(each => height <= each.Height))
        {
            var needed = wind / (Math.Min(type.Tension, type.Compression) / 3);
            if (needed <= LeastTies) return (type, LeastTies, needed);
        }

        var heaviest = TieTypes[^1];
        var most = wind / (Math.Min(heaviest.Tension, heaviest.Compression) / 3);
        return (heaviest, Math.Ceiling(most * 2) / 2, most);
    }

    /// <summary>A tie's length for a cavity, mm, as Approved Document A's Table 5 is quoted, and the cavity and 125 past it.</summary>
    public static double TieLength(double cavity) => cavity switch
    {
        <= 75 => 200,
        <= 100 => 225,
        <= 125 => 250,
        <= 150 => 275,
        <= 175 => 300,
        _ => cavity + 125
    };

    // ---- timber ------------------------------------------------------------------------

    /// <summary>
    /// A timber end across the grain by BS EN 1995-1-1 6.1.5: its contact length and 30 mm on its side towards the span, no more than the contact itself, against kc,90 fc,90,d;
    /// kc,90 1.5 for solid softwood and 1.75 for glulam on discrete supports, fc,90,k 2.5 in C24 and GL24h. With it, the contact that would do.
    /// </summary>
    public static (StrengthCheck Check, double Wants) TimberEndEurocode(double force, double width, double contact, TimberGrade grade, double kmod)
    {
        var fd = kmod * 2.5 / grade.GammaM;
        var k = grade.Glulam ? 1.75 : 1.5;
        var effective = contact + Math.Min(30, contact);
        var wanted = force * 1000 / (width * k * fd);
        return (new StrengthCheck("Across the grain", force * 1000 / (width * effective), k * fd, "N/mm²", "6.1.5", $"{contact:0} mm of contact and {effective - contact:0} past it, kc,90 {k:0.00}, kmod {kmod:0.0}"), Math.Max(wanted - 30, wanted / 2));
    }

    /// <summary>A timber end across the grain by the NDS 3.10, LRFD: Fc⊥ 625 psi, KF 1.67, φ 0.90, no time effect and no bearing area factor at an end.</summary>
    public static (StrengthCheck Check, double Wants) TimberEndNds(double force, double width, double contact)
    {
        var strength = 625 * Psi * 1.67 * 0.9;
        return (new StrengthCheck("Across the grain", force * 1000 / (width * contact), strength, "N/mm²", "NDS 3.10", $"{contact:0} mm of contact, Fc⊥ 625 psi, KF 1.67, φ 0.90"), force * 1000 / (width * strength));
    }

    // ---- steel -------------------------------------------------------------------------

    /// <summary>An 8.8 bolt in shear by BS EN 1993-1-8 Table 3.4, kN: 0.6 fub As / γM2, the shear plane through its thread, γM2 1.25.</summary>
    public static double BoltShearEurocode(double tensileArea) => 0.6 * 800 * tensileArea / 1.25 / 1000;

    /// <summary>
    /// A bolt bearing on a plate by BS EN 1993-1-8 Table 3.4, kN: k1 αb fu d t / γM2. An end bolt's αd is e1/3d0, the smallest of that, fub/fu and 1; k1 at an edge the least of 2.8 e2/d0 - 1.7 and 2.5.
    /// </summary>
    public static double BoltBearingEurocode(double d, double hole, double t, double fu, double e1, double e2, double fub = 800)
    {
        var alpha = Math.Min(Math.Min(e1 / (3 * hole), fub / fu), 1);
        var k1 = Math.Min(2.8 * e2 / hole - 1.7, 2.5);
        return k1 * alpha * fu * d * t / 1.25 / 1000;
    }

    /// <summary>
    /// What a rolled beam's web carries bearing on something by BS EN 1993-1-5 section 6, kN, in S355: fyw Leff tw / γM1, γM1 1.0. Leff is χF ly, χF 0.5 / λF and no more than 1, λF √(ly tw fyw / Fcr),
    /// Fcr 0.9 kF E tw³ / hw. Away from an end, type (a), kF 6 + 2 (hw/a)², ly ss + 2 tf (1 + √(m1 + m2)); at an end with nothing past the bearing, type (c), kF 2 + 6 ss/hw and no more than 6, ly the lesser of (6.12) and (6.13);
    /// m1 bf / tw and m2 0.02 (hw/tf)², none under λF 0.5. <paramref name="stiff"/> is the length of stiff bearing, <paramref name="panel"/> the distance between stiffeners, here the span.
    /// </summary>
    public static double WebBearingEurocode(SteelSection beam, double stiff, double panel, bool atEnd)
    {
        const double fy = 355, e = 210000;
        var hw = beam.H - 2 * beam.Tf;
        var kf = atEnd ? Math.Min(6, 2 + 6 * stiff / hw) : 6 + 2 * Math.Pow(hw / panel, 2);
        var critical = 0.9 * kf * e * Math.Pow(beam.Tw, 3) / hw;
        var m1 = beam.B / beam.Tw;
        double Stiff(double m2)
        {
            if (!atEnd) return stiff + 2 * beam.Tf * (1 + Math.Sqrt(m1 + m2));
            var end = Math.Min(kf * e * beam.Tw * beam.Tw / (2 * fy * hw), stiff);
            return Math.Min(end + beam.Tf * Math.Sqrt(m1 / 2 + Math.Pow(end / beam.Tf, 2) + m2), end + beam.Tf * Math.Sqrt(m1 + m2));
        }

        var length = Stiff(0.02 * Math.Pow(hw / beam.Tf, 2));
        var slender = Math.Sqrt(length * beam.Tw * fy / critical);
        if (slender <= 0.5)
        {
            length = Stiff(0);
            slender = Math.Sqrt(length * beam.Tw * fy / critical);
        }

        return fy * Math.Min(1, 0.5 / slender) * length * beam.Tw / 1000;
    }

    /// <summary>
    /// What a rolled beam's web carries bearing on something by AISC 360-16, kN, in A992: the lesser of local yielding (J10.2), φ 1.0, Fy tw (5k + lb), or 2.5k at an end, and crippling (J10.3), φ 0.75, 0.80 tw² (1 + 3 (lb/d)(tw/tf)^1.5) √(E Fy tf/tw),
    /// at an end 0.40 of the same form, and past lb/d 0.2 with (4 lb/d - 0.2) for 3 lb/d.
    /// </summary>
    public static double WebBearingAisc(SteelSection beam, double bearing, bool atEnd)
    {
        const double e = 200000;
        var fy = 50000 * Psi;
        var k = beam.Tf + beam.Root;
        var yielding = fy * beam.Tw * ((atEnd ? 2.5 : 5) * k + bearing);
        var ratio = bearing / beam.H;
        var form = !atEnd ? 0.80 * (1 + 3 * ratio * Math.Pow(beam.Tw / beam.Tf, 1.5))
            : ratio <= 0.2 ? 0.40 * (1 + 3 * ratio * Math.Pow(beam.Tw / beam.Tf, 1.5))
            : 0.40 * (1 + (4 * ratio - 0.2) * Math.Pow(beam.Tw / beam.Tf, 1.5));
        var crippling = 0.75 * form * beam.Tw * beam.Tw * Math.Sqrt(e * fy * beam.Tf / beam.Tw);
        return Math.Min(yielding, crippling) / 1000;
    }

    /// <summary>
    /// A steel beam's end as a partial depth end plate by BS EN 1993-1-8: 150 wide and 10 thick in S275, M20 8.8 bolts at 90 gauge and 70 pitch, 40 from the plate's ends, as few rows as carry it, deep at least 0.6 of the beam (P358 as quoted,
    /// which takes each bolt at 0.8 for the tension a simple joint's small moment puts in it); the beam's web at 0.9 of the plate's depth and the plate at 1/1.27 of it, as P358 has them; 6 mm fillets each side of the web. What it bolts to is so thick.
    /// </summary>
    public static (IReadOnlyList<StrengthCheck> Checks, string Wants) EndPlateEurocode(double shear, SteelSection beam, double supporter, SteelJoint? given = null)
    {
        const double fy = 355, fu = 470, first = 40;
        var joint = given ?? SteelJoints.EndPlate(beam, SteelJoints.EndPlateRows(shear, beam, false), false);
        var (fyPlate, fuPlate) = joint.PlateStrength;
        var (thick, depth, bolts, rows, weld, hole) = (joint.Thickness, joint.Depth, joint.Bolts, joint.Rows, joint.Weld, joint.Hole);
        var fub = SteelJoints.BoltStrength(joint.BoltGrade).Fub;
        var edge = (joint.Width - joint.Gauge) / 2;
        var (each, onPlate, onSupporter) = (SteelJoints.ShearEurocode(joint), BoltBearingEurocode(joint.Bolt, hole, thick, fuPlate, first, edge, fub), BoltBearingEurocode(joint.Bolt, hole, supporter, fu, 200, edge, fub));
        var clear = beam.H - 2 * (beam.Tf + beam.Root);
        var throat = 0.7 * weld;
        var checks = new List<StrengthCheck>
        {
            new("Bolts in shear", shear, 0.8 * bolts * each, "kN", "Table 3.4", $"{bolts} {joint.BoltName}, 0.8 of {each:0.0} kN each, as P358 is quoted"),
            new("Bolts bearing on the plate", shear, bolts * onPlate, "kN", "Table 3.4", $"{thick:0.#} mm {joint.Grade}, {onPlate:0.0} kN a bolt"),
            new("Bolts bearing on what it bolts to", shear, bolts * onSupporter, "kN", "Table 3.4", $"{supporter:0.0} mm of S355"),
            new("Web in shear at the plate", shear, 0.9 * depth * beam.Tw * fy / Math.Sqrt(3) / 1000, "kN", "EC3-1-1 6.2.6", $"{depth:0} deep, {beam.Tw:0.0} web"),
            new("Plate in shear", shear, 2 * depth * thick * fyPlate / 1.27 / Math.Sqrt(3) / 1000, "kN", "P358", "as P358 is quoted"),
            new("Plate's block tearing", shear, 2 * (fuPlate * thick * (edge - hole / 2) / 1.25 + fyPlate * thick * (depth - first - (rows - 0.5) * hole) / Math.Sqrt(3)) / 1000, "kN", "3.10.2 (3.9)",
                $"each side, {edge:0} to its edge, sheared from its top row to its foot"),
            new("Welds to the web", shear, 2 * fu / Math.Sqrt(3) / (0.9 * 1.25) * throat * (depth - 2 * weld) / 1000, "kN", "4.5.3.3", $"{weld:0} mm fillets, βw 0.9")
        };
        if (depth > clear) checks.Add(new StrengthCheck("Plate within the web", depth, clear, "mm", "P358", "between its root radii; past them, a full depth plate"));
        if (given is not null) checks.AddRange(SetOut(given, first, first));
        return (checks, given is not null ? string.Empty : $"a partial depth end plate 150 by {depth:0} by 10, {bolts} M20 8.8, 6 mm fillets");
    }

    /// <summary>
    /// A joint as written, set out: its bolts no closer than BS EN 1993-1-8 Table 3.3 lets them be - 2.2 d0 apart in a row's way and 2.4 d0 across, 1.2 d0 to an edge - or
    /// AISC 360-16 J3.3, 2 2/3 d; and its rows within its plate, so far from its top and its foot.
    /// </summary>
    private static IEnumerable<StrengthCheck> SetOut(SteelJoint joint, double top, double foot)
    {
        var us = joint.Us;
        var (along, across) = us ? (8.0 / 3 * joint.Bolt, 8.0 / 3 * joint.Bolt) : (2.2 * joint.Hole, 2.4 * joint.Hole);
        var clause = us ? "AISC 360-16 J3.3" : "Table 3.3";
        if (joint.Rows > 1) yield return new StrengthCheck("Bolts' pitch", along, joint.Pitch, "mm", clause, $"its {joint.Rows} rows at the least so far apart");
        if (joint.Lines > 1) yield return new StrengthCheck("Bolts' gauge", across, joint.Gauge / (joint.Lines - 1), "mm", clause, "its lines at the least so far apart");
        yield return new StrengthCheck("Bolts within the plate", top + (joint.Rows - 1) * joint.Pitch + foot, joint.Depth, "mm", clause, $"its rows with {top:0} above them and {foot:0} below");
    }

    /// <summary>
    /// A steel beam's end on a fin plate as SCI P358 sets one out, by BS EN 1993-1-8: 10 mm S275 welded to what holds it, M20 8.8 bolts in one line at 70, 40 from the plate's ends and 50 from its
    /// edge, the bolt line 60 from the face it is welded to, the plate at least 0.6 of the beam deep. The bolt group in shear and in bearing with its eccentricity z, β = 6z / n(n + 1)p1; the plate's
    /// shear, gross by 1.27, net and by block tearing (3.10.2(3)); its bending where it is short of 2.73 z; the beam web's bearing and shear; the supporting web's own shear; 6 mm fillets
    /// each side, more than half the plate's thickness. P358's own method as remembered, BS EN 1993-1-8's clauses read.
    /// </summary>
    public static (IReadOnlyList<StrengthCheck> Checks, string Wants) FinPlateEurocode(double shear, SteelSection beam, double supporter, SteelJoint? given = null)
    {
        const double fyb = 355, fub = 470, e1 = 40, e2 = 50, gm2 = 1.25;
        var joint = given ?? SteelJoints.FinPlate(beam, false);
        var (fyp, fup) = joint.PlateStrength;
        var (tp, d0, p1, n, rows, lines, hp, d) = (joint.Thickness, joint.Hole, joint.Pitch, joint.Bolts, joint.Rows, joint.Lines, joint.Depth, joint.Bolt);
        var boltFub = SteelJoints.BoltStrength(joint.BoltGrade).Fub;
        var spread = lines > 1 ? joint.Gauge : 0;
        var z = joint.Width - e2 - spread / 2;
        var clear = beam.H - 2 * (beam.Tf + beam.Root);
        var each = SteelJoints.ShearEurocode(joint);
        var (alpha, beta) = Eccentric(joint, z);
        double Bearing(double t, double fu, double endVertical, double endHorizontal)
        {
            var vertical = Math.Min(2.8 * endHorizontal / d0 - 1.7, 2.5) * Math.Min(Math.Min(endVertical / (3 * d0), p1 / (3 * d0) - 0.25), Math.Min(boltFub / fu, 1)) * fu * d * t / gm2 / 1000;
            var horizontal = Math.Min(Math.Min(2.8 * endVertical / d0 - 1.7, 1.4 * p1 / d0 - 1.7), 2.5) * Math.Min(endHorizontal / (3 * d0), Math.Min(boltFub / fu, 1)) * fu * d * t / gm2 / 1000;
            return n / Math.Sqrt(Math.Pow((1 + alpha * n) / vertical, 2) + Math.Pow(beta * n / horizontal, 2));
        }

        var web = (beam.H - 2 * beam.Tf) * beam.Tw;
        var checks = new List<StrengthCheck>
        {
            new("Bolt group in shear", shear, n * each / Math.Sqrt(Math.Pow(1 + alpha * n, 2) + Math.Pow(beta * n, 2)), "kN", "3.6.1, Table 3.4", $"{n} {joint.BoltName}, z {z:0}, β {beta:0.000}"),
            new("Bolts bearing on the plate", shear, Bearing(tp, fup, e1, e2), "kN", "Table 3.4", "vertical and horizontal together"),
            new("Bolts bearing on the beam's web", shear, Bearing(beam.Tw, fub, 1000, 50), "kN", "Table 3.4", $"{beam.Tw:0.0} web, 50 to its end"),
            new("Plate in shear, gross", shear, hp * tp * fyp / (1.27 * Math.Sqrt(3)) / 1000, "kN", "P358", "1.27 for the moment its eccentricity puts on it"),
            new("Plate in shear, net", shear, tp * (hp - rows * d0) * fup / (Math.Sqrt(3) * gm2) / 1000, "kN", "6.2.6"),
            new("Plate's block tearing", shear, (0.5 * fup * tp * (e2 + spread - (lines - 0.5) * d0) / gm2 + fyp * tp * (hp - e1 - (rows - 0.5) * d0) / Math.Sqrt(3)) / 1000, "kN", "3.10.2 (3.10)", "eccentric, 0.5 of the tension face"),
            new("Beam's web in shear, net", shear, (web - rows * d0 * beam.Tw) * fub / (Math.Sqrt(3) * gm2) / 1000, "kN", "6.2.6", $"{web - rows * d0 * beam.Tw:0} mm² net"),
            new("Supporting web in shear", shear, hp * supporter * fyb / Math.Sqrt(3) / 1000, "kN", "P358", $"{supporter:0.0} mm over the plate's depth"),
            new("Welds to what holds it", shear, 2 * fup / Math.Sqrt(3) / (0.85 * gm2) * 0.7 * joint.Weld * (hp - 2 * joint.Weld) / 1000, "kN", "4.5.3.3", $"{joint.Weld:0} mm fillets each side, βw 0.85")
        };
        if (hp > clear) checks.Add(new StrengthCheck("Plate within the beam's web", hp, clear, "mm", "P358", "between its root radii; past them, the beam's flanges notched"));
        if (hp < 2.73 * z) checks.Add(new StrengthCheck("Plate in bending", shear, tp * hp * hp / 6 * fyp / z / 1000, "kN", "P358", $"hp {hp:0} short of 2.73 z"));
        if (given is not null) checks.AddRange(SetOut(given, e1, e1));
        return (checks, given is not null ? string.Empty : $"a fin plate {hp:0} deep by {z + e2:0} by 10 S275, {n} M20 8.8 in one line at 70, 6 mm fillets each side");
    }

    /// <summary>
    /// A bolt group's eccentricity by the elastic method, its bolts' line of action <paramref name="z"/> from the centre of the group: the share of the force on its outermost bolt across
    /// its rows, α = z x / Ip, and along them, β = z y / Ip, Ip the sum of each bolt's x² + y². For one line of n at p1, α 0 and β 6z / n(n + 1)p1, as P358 has it.
    /// </summary>
    private static (double Alpha, double Beta) Eccentric(SteelJoint joint, double z)
    {
        var (rows, lines) = (joint.Rows, joint.Lines);
        var spacing = lines > 1 ? joint.Gauge / (lines - 1) : 0;
        var polar = 0.0;
        for (var row = 0; row < rows; row++)
        for (var line = 0; line < lines; line++)
        {
            var (x, y) = ((line - (lines - 1) / 2.0) * spacing, (row - (rows - 1) / 2.0) * joint.Pitch);
            polar += x * x + y * y;
        }

        if (polar < 1e-9) return (0, 0);
        return (z * (lines - 1) * spacing / 2 / polar, z * (rows - 1) * joint.Pitch / 2 / polar);
    }

    /// <summary>
    /// A steel beam's end on a single plate, a shear tab, by AISC 360-16 in the Manual's conventional configuration: 3/8 in A36 welded to what holds it, 3/4 in A325-N bolts in one line at 3 in, 1 1/2 in
    /// from the plate's ends and edge, the bolt line a = 3 in from the weld; the bolt group by the elastic method with e = a; bolt bearing and tearout (J3.10), the plate's shear yielding and rupture
    /// (J4.2), block shear (J4.3), its flexure on Fy Z, and 5/8 of its thickness in fillets each side. As the Manual is remembered.
    /// </summary>
    public static (IReadOnlyList<StrengthCheck> Checks, string Wants) FinPlateAisc(double shear, SteelSection beam, double supporter, SteelJoint? given = null)
    {
        const double fub = 448, end = 38.1;
        var joint = given ?? SteelJoints.FinPlate(beam, true);
        var (fy, fu) = joint.PlateStrength;
        var (tp, d, hole, pitch, depth, n, rows, lines) = (joint.Thickness, joint.Bolt, joint.Hole, joint.Pitch, joint.Depth, joint.Bolts, joint.Rows, joint.Lines);
        var spread = lines > 1 ? joint.Gauge : 0;
        var a = joint.Width - end - spread / 2;
        var clear = beam.H - 2 * (beam.Tf + beam.Root);
        var each = 0.75 * SteelJoints.UsShearStress(joint.BoltGrade) * joint.TensileArea / 1000;
        var (alpha, beta) = Eccentric(joint, a);
        var share = 1 / Math.Sqrt(Math.Pow(1 + alpha * n, 2) + Math.Pow(beta * n, 2));
        var group = n * each * share;
        double Bearing(double t, double fuOf, double edge) =>
            share * 0.75 * (lines * Math.Min(1.2 * (edge - hole / 2) * t * fuOf, 2.4 * d * t * fuOf) + (n - lines) * Math.Min(1.2 * (pitch - hole) * t * fuOf, 2.4 * d * t * fuOf)) / 1000;
        var (gross, net) = (depth * tp, (depth - rows * hole) * tp);
        var (nv, nt) = ((depth - end - (rows - 0.5) * hole) * tp, (end + spread - (lines - 0.5) * hole) * tp);
        var checks = new List<StrengthCheck>
        {
            new("Bolt group in shear", shear, group, "kN", "J3.6, elastic method", $"{n} {joint.BoltName}, e = a = {SteelJoints.Inches(a)}"),
            new("Bolts bearing on the plate", shear, Bearing(tp, fu, end), "kN", "J3.10", "bearing and tearout, by C / n for the eccentricity"),
            new("Bolts bearing on the beam's web", shear, Bearing(beam.Tw, fub, 1000), "kN", "J3.10", $"{beam.Tw:0.0} web"),
            new("Plate's shear yielding", shear, 1.0 * 0.6 * fy * gross / 1000, "kN", "J4.2(a)"),
            new("Plate's shear rupture", shear, 0.75 * 0.6 * fu * net / 1000, "kN", "J4.2(b)"),
            new("Plate's block shear", shear, 0.75 * Math.Min(0.6 * fu * nv + fu * nt, 0.6 * fy * (depth - end) * tp + fu * nt) / 1000, "kN", "J4.3", "Ubs 1.0"),
            new("Plate in flexure", shear * a, 0.9 * fy * tp * depth * depth / 4 / 1000, "kN mm", "Manual Part 10", "Fy Z on the bolt line's eccentricity")
        };
        if (depth > clear) checks.Add(new StrengthCheck("Plate within the beam's web", depth, clear, "mm", "Manual Part 10", "the beam's T; past it, its flanges coped"));
        if (given is not null) checks.AddRange(SetOut(given, end, end));
        return (checks, given is not null ? string.Empty : $"a single plate {depth / 25.4:0.#} in deep by 4 1/2 by 3/8 in A36, {n} 3/4 in A325-N at 3 in, 1/4 in fillets each side");
    }

    /// <summary>
    /// Where one steel column stands on another, its splice: in compression the two bear on each other, their ends prepared, the splice carrying a quarter of the most it carries by BS EN 1993-1-8
    /// 6.2.7.1(14); in tension what lifts it and, in a Consequence Class 2b or 3 building in England, the tie Approved Document A asks of a column, the most a storey brings down on it under the
    /// accidental combination (BS EN 1991-1-7 A.6(2)); whichever is most carried by flange cover plates, 10 mm S275 as wide as the
    /// narrower flange with two M20 8.8 bolts each side of the joint on each, by BS EN 1993-1-8 Table 3.4 and 6.2.3; in the US four 3/4 in A325-N bolts each side, the uplift alone (AISC J1.4).
    /// </summary>
    private static IEnumerable<JointCheck> Splices(BimDocument document, SecondOrderAnalysis second, bool us)
    {
        var model = second.Analysis.Model;
        var columns = model.Members.Where(member => member.Kind == AnalyticalMemberKind.Column && member.Section.Material.Kind == AnalyticalMaterialKind.Steel).ToList();
        AnalyticalNode Bottom(AnalyticalMember column) => column.Start.At.Z <= column.End.At.Z ? column.Start : column.End;
        AnalyticalNode Top(AnalyticalMember column) => column.Start.At.Z <= column.End.At.Z ? column.End : column.Start;
        var (storeys, _) = FireDesign.HeightOf(document);
        var cc = us ? string.Empty : Robustness.ClassOf(FireDesign.UseOf(document), storeys);
        var tied = cc is "2b" or "3";
        var accidental = tied ? FireDesign.Combination(document, second.Analysis.Loading) : null;

        // Each combination's axial force at a column's foot, kN, tension positive.
        IReadOnlyList<(string Combination, double N)> FootForces(AnalyticalMember column)
        {
            var stations = second.StationsOf(column);
            var pieces = second.Analysis.BeamsOf(column).Count();
            var forces = new List<(string, double)>();
            for (var k = 0; pieces > 0 && k + 2 * pieces <= stations.Count; k += 2 * pieces)
            {
                var (variant, f) = column.Start.At.Z <= column.End.At.Z ? stations[k] : stations[k + 2 * pieces - 1];
                forces.Add((variant.Name, f.N));
            }

            return forces;
        }

        foreach (var upper in columns)
        {
            var foot = Bottom(upper);
            var lower = columns.FirstOrDefault(each => !ReferenceEquals(each, upper) && ReferenceEquals(Top(each), foot));
            if (lower is null || SteelSection.Of(upper.Section) is not { } top || SteelSection.Of(lower.Section) is not { } below) continue;
            var forces = FootForces(upper);
            if (forces.Count == 0) continue;
            var uplift = forces.Max(each => each.N);
            var tie = accidental is null ? 0 : Robustness.LargestStorey(second.Analysis, upper, accidental);
            var tension = Math.Max(Math.Max(uplift, tie), 0);
            var compression = Math.Max(0, -forces.Min(each => each.N));
            var quarter = us ? 0 : 0.25 * compression;
            var carried = Math.Max(tension, quarter);
            var governs = carried <= 0.01 ? "nothing pulls it apart" : quarter >= tension ? "a quarter of its compression" : uplift >= tie ? "what lifts it" : "its vertical tie";
            var under = carried <= 0.01 ? string.Empty : quarter >= tension ? forces.MinBy(each => each.N).Combination : uplift >= tie ? forces.MaxBy(each => each.N).Combination : accidental!.Name;
            var width = Math.Min(top.B, below.B);
            var checks = us
                ? new List<StrengthCheck>
                {
                    new("Bolts in shear, each side", carried, 4 * 0.75 * 372 * 285 / 1000, "kN", "AISC 360-16 J3.6", $"4 3/4 in A325-N each side of the joint, for {governs}"),
                    new("Cover plates in tension", carried, 2 * 0.75 * 400 * 9.525 * (width - 2 * 20.6) / 1000, "kN", "J4.1(b)", "3/8 in A36 on each flange, net")
                }
                : new List<StrengthCheck>
                {
                    new("Bolts in shear, each side", carried, 4 * BoltShearEurocode(245), "kN", "BS EN 1993-1-8 Table 3.4", $"two M20 8.8 on each flange each side of the joint, for {governs}"),
                    new("Cover plates in tension", carried, 2 * 0.9 * 410 * 10 * (width - 2 * 22) / 1.25 / 1000, "kN", "BS EN 1993-1-1 6.2.3", "10 mm S275 on each flange, net")
                };
            var differs = Math.Abs(top.H - below.H) > 10;
            yield return new JointCheck($"{upper.Name} on {lower.Name}", "Column splice", checks.Select(check => check with { Under = under }).ToList(), Joined: new[] { upper, lower }, Wants:
                $"flange cover plates {width:0} wide{(differs ? " with a division plate between the two sections" : string.Empty)}",
                Limits: $"In compression the ends bear on each other, prepared to bear{(differs ? "; the sections differ in depth, so a division plate carries the flange forces across" : string.Empty)}{(us ? ", the splice holding them in line (J1.4(a))" : $", the splice carrying a quarter of the most it carries, {compression:0.0} kN, as 6.2.7.1(14) of BS EN 1993-1-8 asks")}. In tension: {(uplift > 0.01 ? $"{uplift:0.0} kN lifts it" : "nothing lifts it")}{(tied ? $", and as a Class {cc} building's vertical tie the most a storey brings down on it under the accidental combination, {tie:0.0} kN (Approved Document A 5.1, BS EN 1991-1-7 A.6(2))" : string.Empty)}. Moment at the splice is not worked out.");
        }
    }

    /// <summary>
    /// A steel beam's end as a shear end plate by AISC 360-16, LRFD: 3/4 in A325-N bolts at 3 in pitch, 1 1/4 in from the plate's ends (J3.6, Table J3.2, φ 0.75, 54 ksi), bearing and tearout (J3.10), 3/8 in A36;
    /// the web in shear over the plate (G2.1, φ 1.0) and 1/4 in E70 fillets each side (J2.4, φ 0.75).
    /// </summary>
    public static (IReadOnlyList<StrengthCheck> Checks, string Wants) EndPlateAisc(double shear, SteelSection beam, double supporter, SteelJoint? given = null)
    {
        const double end = 31.75;
        var joint = given ?? SteelJoints.EndPlate(beam, SteelJoints.EndPlateRows(shear, beam, true), true);
        var (d, hole, thick, pitch, weld, rows, bolts, depth) = (joint.Bolt, joint.Hole, joint.Thickness, joint.Pitch, joint.Weld, joint.Rows, joint.Bolts, joint.Depth);
        var (fyPlate, fuPlate) = joint.PlateStrength;
        var (fy, fu) = (50000 * Psi, 65000 * Psi);
        var each = 0.75 * SteelJoints.UsShearStress(joint.BoltGrade) * joint.TensileArea / 1000;
        double Bearing(double t, double strength, double clearEdge) => 0.75 * Math.Min(1.2 * clearEdge * t * strength, 2.4 * d * t * strength) / 1000;
        var clear = beam.H - 2 * (beam.Tf + beam.Root);
        var edge = end - hole / 2;
        var onPlate = joint.Lines * Bearing(thick, fuPlate, edge) + (bolts - joint.Lines) * Bearing(thick, fuPlate, pitch - hole);
        var checks = new List<StrengthCheck>
        {
            new("Bolts in shear", shear, bolts * each, "kN", "J3.6", $"{bolts} {joint.BoltName}, {each:0.0} kN each"),
            new("Bolts bearing on the plate", shear, onPlate, "kN", "J3.10", $"{SteelJoints.Inches(thick)} {joint.Grade}, tearout at its ends"),
            new("Bolts bearing on what it bolts to", shear, bolts * Bearing(supporter, fu, 1e6), "kN", "J3.10", $"{supporter:0.0} mm of A992"),
            new("Web in shear at the plate", shear, 0.6 * fy * depth * beam.Tw / 1000, "kN", "G2.1", $"{depth:0} deep, {beam.Tw:0.0} web"),
            new("Plate in shear", shear, 2 * 0.6 * fyPlate * depth * thick / 1000, "kN", "J4.2", "its gross section, φ 1.0"),
            new("Welds to the web", shear, 2 * 0.75 * 0.6 * 70000 * Psi * 0.7071 * weld * (depth - 2 * weld) / 1000, "kN", "J2.4", $"{SteelJoints.Inches(weld)} E70 fillets")
        };
        if (depth > clear) checks.Add(new StrengthCheck("Plate within the web", depth, clear, "mm", "Manual Part 10", "the beam's T; past it, a full depth plate"));
        if (given is not null) checks.AddRange(SetOut(given, end, end));
        return (checks, given is not null ? string.Empty : $"a shear end plate {depth / 25.4:0.#} in deep, 3/8 in A36, {bolts} 3/4 in A325-N, 1/4 in fillets");
    }

    /// <summary>
    /// The limiting width c round a steel section on a base plate by BS EN 1993-1-8 6.2.5, mm: tp √(fy / (3 fjd γM0)), as P398's (5.2) has it.
    /// </summary>
    public static double BaseWidth(double thickness, double fy, double fjd) => thickness * Math.Sqrt(fy / (3 * fjd));

    /// <summary>The area under an I section bearing through its plate, mm²: its flanges and web each with c round them, or the whole of it where they run together.</summary>
    public static double BaseArea(SteelSection column, double c)
    {
        var whole = (column.B + 2 * c) * (column.H + 2 * c);
        if (!column.IsI) return whole;
        var web = column.H - 2 * column.Tf - 2 * c;
        return web <= 0 ? whole : 2 * (column.B + 2 * c) * (column.Tf + 2 * c) + web * (column.Tw + 2 * c);
    }

    /// <summary>
    /// A steel column's base plate under axial load by BS EN 1993-1-8 6.2.5: fjd = fcd = 0.85 fck / 1.5, as P398 takes it for a foundation of usual proportions, the thinnest S275 plate whose T-stubs carry it, at least 100 more than the column each way for its bolts.
    /// </summary>
    public static (StrengthCheck Check, string Wants) BasePlateEurocode(double force, SteelSection column, double fck, SteelJoint? given = null)
    {
        var fjd = 0.85 * fck / 1.5;
        if (given is not null)
        {
            var c = Math.Min(BaseWidth(given.Thickness, given.PlateStrength.Fy, fjd), Math.Max(0, Math.Min((given.Width - column.B) / 2, (given.Depth - column.H) / 2)));
            return (new StrengthCheck("Column on its base plate", force, BaseArea(column, c) * fjd / 1000, "kN", "6.2.5", $"fjd {fjd:0.0} N/mm², c {c:0} mm, {given.Thickness:0} mm {given.Grade}"), string.Empty);
        }

        var (thick, wide, deep, carries) = BasePlateSizeEurocode(force, column, fck);
        var c0 = BaseWidth(thick, thick <= 16 ? 275.0 : 265, fjd);
        return carries >= force
            ? (new StrengthCheck("Column on its base plate", force, carries, "kN", "6.2.5", $"fjd {fjd:0.0} N/mm², c {c0:0} mm"), $"a base plate {wide:0} by {deep:0} by {thick:0}")
            : (new StrengthCheck("Column on its base plate", force, carries, "kN", "6.2.5", "more than a 40 mm plate carries"), string.Empty);
    }

    /// <summary>
    /// The base plate <see cref="BasePlateEurocode"/> chooses: the thinnest from 10 to 40 whose T-stubs carry the force, at least 100 more than the column each way - 40 where none
    /// does - and what it carries, kN.
    /// </summary>
    public static (double Thickness, double Wide, double Deep, double Carries) BasePlateSizeEurocode(double force, SteelSection column, double fck)
    {
        var fjd = 0.85 * fck / 1.5;
        foreach (var thick in new[] { 10.0, 12, 15, 20, 25, 30, 40 })
        {
            var c = BaseWidth(thick, thick <= 16 ? 275.0 : 265, fjd);
            var carries = BaseArea(column, c) * fjd / 1000;
            if (carries >= force || thick >= 40)
                return (thick, Math.Ceiling((column.B + Math.Max(2 * c, 100)) / 10) * 10, Math.Ceiling((column.H + Math.Max(2 * c, 100)) / 10) * 10, carries);
        }

        return (40, column.B + 100, column.H + 100, 0);
    }

    // ---- from the model ----------------------------------------------------------------

    /// <summary>Every joint this looks at, those over their limits first.</summary>
    public static IReadOnlyList<JointCheck> Of(BimDocument document, SecondOrderAnalysis second)
    {
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var joints = new List<JointCheck>();
        joints.AddRange(Landings(document, second, us));
        joints.AddRange(UnderWalls(second, us));
        joints.AddRange(BaseOf(document, second, us));
        joints.AddRange(Splices(document, second, us));
        joints.AddRange(MomentJoints.Of(document, second, us));
        joints.AddRange(BeamSplices.Of(document, second, us));
        foreach (var panel in second.Analysis.Model.Panels.Where(panel => panel.Kind == AnalyticalPanelKind.Wall && panel.Material.Kind == AnalyticalMaterialKind.Timber && TimberWallDesign.FrameOf(document, panel, us) is not null))
        {
            joints.AddRange(Headers(document, second, panel, us));
            if (TieDown(document, second, panel, us) is { } tie) joints.Add(tie);
        }
        foreach (var panel in second.Analysis.Model.Panels.Where(panel => panel.Kind == AnalyticalPanelKind.Wall && panel.Material.Kind == AnalyticalMaterialKind.Masonry))
        {
            joints.AddRange(Lintels(document, second, panel, us));
            if (Ties(document, second.Analysis, panel, us) is { } ties) joints.Add(ties);
        }

        return joints;
    }

    private static double WidthOf(AnalyticalSection section) => section.Dimensions.Count switch
    {
        >= 4 => section.Dimensions[1],
        >= 2 => section.Dimensions[1],
        1 => section.Dimensions[0],
        _ => 100
    };

    private static bool IsJoist(AnalyticalMember member) => member.Kind == AnalyticalMemberKind.Joist;

    /// <summary>The wall going down from a node, if any.</summary>
    private static AnalyticalPanel? WallUnder(AnalyticalModel model, AnalyticalNode node) => model.Panels.FirstOrDefault(panel =>
        panel.Kind == AnalyticalPanelKind.Wall && (panel.Outline.Contains(node) || panel.Inside.Contains(node)) && panel.Outline.Min(each => each.At.Z) < node.At.Z - 100);

    /// <summary>Where each beam lands, a run of the same joists on the same thing being one row, the worst of them.</summary>
    private static IEnumerable<JointCheck> Landings(BimDocument document, SecondOrderAnalysis second, bool us)
    {
        var worst = new Dictionary<string, (JointCheck Joint, int Count)>();
        foreach (var (key, joint) in Landed(document, second, us)) Keep(worst, key, joint);
        return worst.Values.Select(entry => entry.Count > 1 ? entry.Joint with { Name = $"{entry.Joint.Name}, and {entry.Count - 1} like it" } : entry.Joint);
    }

    /// <summary>Every steel beam's end and steel column's foot this designs, one by one - not gathered as <see cref="Of"/> gathers joints alike - for <see cref="SteelJoints.Fit"/>.</summary>
    internal static IEnumerable<JointCheck> Each(BimDocument document, SecondOrderAnalysis second)
    {
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        return Landed(document, second, us).Select(each => each.Joint).Concat(BaseOf(document, second, us)).Where(joint => joint.Joint is not null);
    }

    /// <summary>Whether an analytical node is at a beam's start rather than its end, by which of the two it is nearer in plan.</summary>
    private static bool StartOf(Beam beam, AnalyticalNode node)
    {
        var at = new Point2D(node.At.X, node.At.Y);
        return at.DistanceTo(beam.Start) <= at.DistanceTo(beam.End);
    }

    /// <summary>Each landing's joint, with the key its like are gathered under.</summary>
    private static IEnumerable<(string Key, JointCheck Joint)> Landed(BimDocument document, SecondOrderAnalysis second, bool us)
    {
        var model = second.Analysis.Model;
        // A truss's chords bear as the truss does: not a beam's joint (round 237).
        foreach (var member in model.Members.Where(member => member.Kind is AnalyticalMemberKind.Beam or AnalyticalMemberKind.Joist && member.TrussRole is null))
        {
            var landings = second.LandingsOf(member);
            var run = IsJoist(member) ? member.Section.Name : member.Element.Id.ToString();
            foreach (var node in member.Nodes)
            {
                if (WallUnder(model, node) is { } wall)
                {
                    if (AlongWall(member, wall)) continue;
                    if (OnWall(document, member, node, wall, landings, us) is { } onWall) yield return ($"{run}|{wall.Name}", onWall);
                    continue;
                }

                // What is under it: a column there, or a beam it ends on partway along. Two beams meeting end to end hold nothing up, and a beam passing another is not its joint.
                var others = model.Members.Where(each => !ReferenceEquals(each, member) && each.Nodes.Contains(node)).ToList();
                var ends = ReferenceEquals(node, member.Start) || ReferenceEquals(node, member.End);
                var passing = others.FirstOrDefault(each => each.Kind != AnalyticalMemberKind.Column && !ReferenceEquals(each.Start, node) && !ReferenceEquals(each.End, node));
                bool TopAt(AnalyticalMember column) => ReferenceEquals(column.Start.At.Z >= column.End.At.Z ? column.Start : column.End, node);
                var below = others.FirstOrDefault(each => each.Kind == AnalyticalMemberKind.Column && TopAt(each));
                var post = below ?? others.FirstOrDefault(each => each.Kind == AnalyticalMemberKind.Column);
                var through = below is not null && others.Any(each => each.Kind == AnalyticalMemberKind.Column && !TopAt(each));
                var under = ends ? passing ?? post : post is not null && (ReferenceEquals(post.Start, node) || ReferenceEquals(post.End, node)) ? post : null;
                if (under is null || MomentJoints.Carries(model, member, node)) continue;
                var connection = member.Element is Beam drawn && document.FindType<BeamType>(drawn.TypeId) is { } beamType ? beamType.Connection : BeamConnection.EndPlate;
                if (OnMember(member, under, node, landings, us, connection, through) is { } onMember) yield return ($"{run}|{under.Name}", onMember);
            }
        }
    }

    private static void Keep(Dictionary<string, (JointCheck Joint, int Count)> worst, string key, JointCheck joint)
    {
        if (!worst.TryGetValue(key, out var held)) worst[key] = (joint, 1);
        else worst[key] = (joint.Ratio > held.Joint.Ratio ? joint : held.Joint, held.Count + 1);
    }

    private static bool AlongWall(AnalyticalMember member, AnalyticalPanel wall)
    {
        var (a, b) = (member.Start.At, member.End.At);
        var length = Math.Max(1, AnalyticalModel.Distance(a, b));
        return Math.Abs((b.X - a.X) * wall.U.X + (b.Y - a.Y) * wall.U.Y + (b.Z - a.Z) * wall.U.Z) / length > 0.7;
    }

    private static (LoadCombination Combination, double Down) WorstOn(IReadOnlyList<(LoadCombination Combination, IReadOnlyDictionary<AnalyticalNode, double> Down)> landings, AnalyticalNode node) =>
        landings.Select(each => (each.Combination, Down: each.Down.GetValueOrDefault(node))).MaxBy(each => each.Down);

    private static JointCheck? OnWall(BimDocument document, AnalyticalMember member, AnalyticalNode node, AnalyticalPanel wall, IReadOnlyList<(LoadCombination Combination, IReadOnlyDictionary<AnalyticalNode, double> Down)> landings, bool us)
    {
        var (combination, down) = WorstOn(landings, node);
        if (down <= 0.01) return null;
        var checks = new List<StrengthCheck>();
        var wants = new List<string>();
        var width = WidthOf(member.Section);
        var flat = wall.FlatOutline;
        var along = wall.Flat(node.At).X;
        var (first, last) = (flat.Min(p => p.X), flat.Max(p => p.X));
        var near = Math.Max(0, Math.Min(along - first, last - along) - width / 2);
        var far = Math.Max(0, Math.Max(along - first, last - along) - width / 2);
        var height = node.At.Z - wall.Outline.Min(each => each.At.Z);
        var masonry = wall.Material.Kind == AnalyticalMaterialKind.Masonry;
        var limits = string.Empty;

        if (masonry && !IsJoist(member))
        {
            if (us) limits = "Bearing on the masonry is not checked: TMS 402's strengths could not be confirmed.";
            else
            {
                var fd = MasonryDesign.Characteristic(MasonryDesign.LoadedUnitOf(document, wall)) / MasonryDesign.GammaCompression;
                var (check, wanted) = OnMasonry(down, width, wall.Thickness, near, far, height, fd);
                checks.Add(check with { Under = combination.Name });
                if (wanted.Length > 0) wants.Add(wanted);
            }
        }

        if (member.Section.Material.Kind == AnalyticalMaterialKind.Steel && !IsJoist(member) && SteelSection.Of(member.Section) is { } steel)
        {
            var atEnd = ReferenceEquals(node, member.Start) || ReferenceEquals(node, member.End);
            var carries = us ? WebBearingAisc(steel, wall.Thickness, atEnd) : WebBearingEurocode(steel, wall.Thickness, member.Length, atEnd);
            checks.Add(new StrengthCheck("Beam's web on the wall", down, carries, "kN", us ? "AISC J10.2, J10.3" : "EN 1993-1-5 6", $"{wall.Thickness:0} mm of stiff bearing", combination.Name));
        }

        if (member.Section.Material.Kind == AnalyticalMaterialKind.Timber)
        {
            var (check, wanted, under) = TimberEnd(member, node, landings, Math.Min(wall.Thickness, 100), us);
            checks.Add(check with { Under = under });
            wants.Add($"{Math.Ceiling(Math.Max(wanted, LeastBearing) / 5) * 5:0} mm of bearing or a hanger rated {down:0.0} kN");
        }

        if (checks.Count == 0 && limits.Length == 0) return null;
        return new JointCheck($"{member.Name} on {wall.Name}", IsJoist(member) ? "Joist on a wall" : "Beam on a wall", checks, string.Join("; ", wants), limits);
    }

    /// <summary>A timber end across the grain, under the combination that is worst for it: not the heaviest, which may be the shortest, but the heaviest for how long it lasts.</summary>
    private static (StrengthCheck Check, double Wanted, string Under) TimberEnd(AnalyticalMember member, AnalyticalNode node, IReadOnlyList<(LoadCombination Combination, IReadOnlyDictionary<AnalyticalNode, double> Down)> landings, double contact, bool us)
    {
        var width = WidthOf(member.Section);
        if (us)
        {
            var (combination, down) = WorstOn(landings, node);
            var (check, wanted) = TimberEndNds(down, width, contact);
            return (check, wanted, combination.Name);
        }

        var grade = member.Section.Material.Quality.StartsWith("GL", StringComparison.Ordinal) ? TimberDesign.Gl24h : TimberDesign.C24;
        var worst = landings.MaxBy(each => each.Down.GetValueOrDefault(node) / TimberDesign.Kmod(each.Combination));
        var (eurocode, needs) = TimberEndEurocode(worst.Down.GetValueOrDefault(node), width, contact, grade, TimberDesign.Kmod(worst.Combination));
        return (eurocode, needs, worst.Combination.Name);
    }

    private static JointCheck? OnMember(AnalyticalMember member, AnalyticalMember other, AnalyticalNode node, IReadOnlyList<(LoadCombination Combination, IReadOnlyDictionary<AnalyticalNode, double> Down)> landings, bool us,
        BeamConnection connection = BeamConnection.EndPlate, bool through = false)
    {
        var (combination, down) = WorstOn(landings, node);
        var (mine, theirs) = (member.Section.Material.Kind, other.Section.Material.Kind);
        var name = $"{member.Name} to {other.Name}";

        // On a column's top, unless the column runs on above it: then the beam frames into its side. A plate at a beam's end carries its shear whichever way it acts - next to a stiff floor a
        // beam's end can be held down at a column rather than resting on it - where what sits on a post or a beam only bears on it going down.
        var onTop = other.Kind == AnalyticalMemberKind.Column && !through && (ReferenceEquals(other.Start, node) || ReferenceEquals(other.End, node));
        if (mine == AnalyticalMaterialKind.Steel && theirs == AnalyticalMaterialKind.Steel && !onTop)
        {
            var most = landings.Select(each => (each.Combination, Down: each.Down.GetValueOrDefault(node))).MaxBy(each => Math.Abs(each.Down));
            (combination, down) = (most.Combination, Math.Abs(most.Down));
        }

        if (down <= 0.01)
        {
            var lifted = -landings.Select(each => each.Down.GetValueOrDefault(node)).DefaultIfEmpty(0).Min();
            return onTop && mine == AnalyticalMaterialKind.Steel && theirs == AnalyticalMaterialKind.Steel && lifted > 0.01
                ? new JointCheck(name, "Beam on a post", Array.Empty<StrengthCheck>(), $"a cap plate bolted to hold {lifted:0.0} kN down",
                    "It is held down on the post's top rather than resting on it: the cap plate's bolts in tension are not worked out.")
                : null;
        }
        if (mine == AnalyticalMaterialKind.Timber)
        {
            var seat = theirs == AnalyticalMaterialKind.Steel && SteelSection.Of(other.Section) is { } flange ? Math.Max(40, (flange.B - flange.Tw) / 2) : Math.Min(WidthOf(other.Section), 100);
            var (check, wanted, under) = TimberEnd(member, node, landings, seat, us);
            return new JointCheck(name, IsJoist(member) ? "Joist on a beam" : "Beam on a beam", new[] { check with { Under = under } }, $"{Math.Ceiling(wanted / 5) * 5:0} mm of bearing or a hanger rated {down:0.0} kN", string.Empty);
        }

        if (mine == AnalyticalMaterialKind.Steel && theirs == AnalyticalMaterialKind.Steel && SteelSection.Of(member.Section) is { } beam && SteelSection.Of(other.Section) is { } support)
        {
            if (onTop)
            {
                const double plate = 15;
                var atEnd = ReferenceEquals(node, member.Start) || ReferenceEquals(node, member.End);
                var stiff = Math.Min(support.H, support.B) + 2 * plate;
                var carries = us ? WebBearingAisc(beam, stiff, atEnd) : WebBearingEurocode(beam, stiff, member.Length, atEnd);
                var web = new StrengthCheck("Beam's web on the post", down, carries, "kN", us ? "AISC J10.2, J10.3" : "EN 1993-1-5 6", $"{stiff:0} mm of stiff bearing through a {plate:0} plate, {(atEnd ? "at its end" : "along it")}", combination.Name);
                var wanted = $"a cap plate {Math.Max(support.B, beam.B) + 50:0} by {support.H + 50:0} by {plate:0} for {down:0.0} kN{(web.Ratio > 1 ? ", and web stiffeners over the post" : string.Empty)}";
                var knee = (ReferenceEquals(node, member.Start) ? member.StartRelease : member.EndRelease) == MemberRelease.Fixed;
                return new JointCheck(name, "Beam on a post", new[] { web }, Joined: new[] { member, other }, Wants: wanted, Limits: "The plate's own bending and its fixings are for whoever details it. A web carrying moment there as well wants 7.2 of EN 1993-1-5, not worked out."
                    + (knee ? " It is modelled fixed on the post's top, a knee: the moment there, a haunched joint in a portal frame, is not worked out here." : string.Empty));
            }

            var thick = other.Kind == AnalyticalMemberKind.Column ? support.Tf : support.Tw;

            // The joint as the beam's end holds it, where it does; else as its type says, designed here.
            var holder = member.Element as Beam;
            var atStart = holder is not null && StartOf(holder, node);
            var given = holder is not null && SteelJoint.Parse(atStart ? holder.StartJoint : holder.EndJoint) is { Kind: SteelJointKind.EndPlate or SteelJointKind.FinPlate } written ? written : null;
            var fin = given is not null ? given.Kind == SteelJointKind.FinPlate : connection == BeamConnection.FinPlate;
            var (checks, wants) = fin ? us ? FinPlateAisc(down, beam, thick, given) : FinPlateEurocode(down, beam, thick, given) : us ? EndPlateAisc(down, beam, thick, given) : EndPlateEurocode(down, beam, thick, given);
            var designed = given ?? (fin ? SteelJoints.FinPlate(beam, us) : SteelJoints.EndPlate(beam, SteelJoints.EndPlateRows(down, beam, us), us));
            var fixedEnd = ReferenceEquals(node, member.Start) ? member.StartRelease == MemberRelease.Fixed : member.EndRelease == MemberRelease.Fixed;
            var limits = fin
                ? "Tying forces and the fin plate's lateral torsional buckling, it being short (z no more than tp / 0.15), are not worked out."
                : "Tying forces and the supporting member's own local checks are not worked out.";
            if (fixedEnd)
                limits = other.Kind == AnalyticalMemberKind.Column
                    ? $"It is modelled fixed into the column's web, or askew to it, and this plate is for shear alone: a moment joint there is not worked out here. {limits}"
                    : $"It is modelled fixed, and this plate is for shear alone: the moment at it wants a joint of its own, not worked out here. {limits}";
            return new JointCheck(name, fin ? "Fin plate" : "Steel end plate", checks.Select(check => check with { Under = combination.Name }).ToList(), wants, limits, new[] { member, other })
            {
                Joint = designed, Holder = holder, Field = holder is null ? null : atStart ? SteelJoints.StartField : SteelJoints.EndField, Given = given is not null
            };
        }

        return new JointCheck(name, "Not worked out", Array.Empty<StrengthCheck>(), string.Empty, $"A {mine.ToString().ToLowerInvariant()} member on a {theirs.ToString().ToLowerInvariant()} one is not worked out here.");
    }

    /// <summary>
    /// A beam a wall stands on, by statics. In the plates a wall over a beam is a deep beam, spanning between its returns with the beam for its tie, and the beam reads next to nothing; but that
    /// wants tension along its foot that masonry does not have. So it is also put to carry all that wall brings down, as a load along it, nothing taken for arching, by the same checks as any member,
    /// held along its top by the wall. Worst of the ultimate combinations, with what the analysis finds in it besides.
    /// </summary>
    private static IEnumerable<JointCheck> UnderWalls(SecondOrderAnalysis second, bool us)
    {
        var analysis = second.Analysis;
        var model = analysis.Model;
        foreach (var member in model.Members.Where(member => member.Kind == AnalyticalMemberKind.Beam && member.TrussRole is null))
        {
            var height = member.Start.At.Z;
            var middle = new Point3D((member.Start.At.X + member.End.At.X) / 2, (member.Start.At.Y + member.End.At.Y) / 2, height);
            var wall = model.Panels.FirstOrDefault(panel => panel.Kind == AnalyticalPanelKind.Wall && panel.Material.Kind == AnalyticalMaterialKind.Masonry && AlongWall(member, panel)
                && Math.Abs(panel.Outline.Min(node => node.At.Z) - height) <= 5
                && Math.Abs(AnalyticalModel.Dot(AnalyticalModel.Minus(middle, panel.Origin), panel.Normal)) <= 5
                && panel.Flat(middle).X > panel.FlatOutline.Min(p => p.X) && panel.Flat(middle).X < panel.FlatOutline.Max(p => p.X));
            if (wall is null) continue;

            var flat = wall.FlatOutline;
            var long_ = (flat.Max(p => p.X) - flat.Min(p => p.X)) / 1000;
            var span = member.Length / 1000;
            var factored = analysis.Loading.Combinations.Where(combination => combination.Factored).ToList();
            if (factored.Count == 0) continue;
            double On(LoadCombination combination) => combination.Terms.Sum(term => term.Factor * (
                (term.Case.Nature == LoadNature.SelfWeight ? wall.SelfWeight * wall.Area / 1e6 : 0)
                + analysis.Loading.SurfaceLoads.Where(load => ReferenceEquals(load.Panel, wall) && load.Case == term.Case).Sum(load => -load.Force.Z) * wall.Area / 1e6
                + analysis.Loading.LineLoads.Where(load => ReferenceEquals(load.Panel, wall) && load.Case == term.Case).Sum(load => -load.Force.Z * (load.End - load.Start) / 1000)));
            var worst = factored.MaxBy(On)!;
            var line = On(worst) / long_;
            var inMember = analysis.MemberOf(member, worst);
            var forces = new MemberForces(0, 0, line * span / 2 + Math.Abs(inMember.ShearZ), 0, line * span * span / 8 + Math.Abs(inMember.MomentY), 0, false);
            var lengths = new MemberLengths(member.Length, member.Length, 0, 0);
            IEnumerable<StrengthCheck>? checks = null;
            if (member.Section.Material.Kind == AnalyticalMaterialKind.Steel && SteelSection.Of(member.Section) is { } steel)
                checks = us ? SteelDesign.Aisc(steel, lengths, forces, 1) : SteelDesign.Eurocode(steel, lengths, forces);
            else if (member.Section.Material.Kind == AnalyticalMaterialKind.Timber && member.Section.Dimensions.Count >= 2)
            {
                var glulam = member.Section.Material.Quality.StartsWith("GL", StringComparison.Ordinal) || member.Section.Material.Quality.StartsWith("24F", StringComparison.Ordinal);
                var (depth, width) = (member.Section.Dimensions[0], member.Section.Dimensions[1]);
                checks = us ? TimberDesign.Nds(depth, width, glulam, false, false, lengths, member.Length, forces, TimberDesign.TimeEffect(worst))
                    : TimberDesign.Eurocode(glulam ? TimberDesign.Gl24h : TimberDesign.C24, depth, width, false, lengths, forces, TimberDesign.Kmod(worst));
            }
            else if (member.Section.Material.Kind == AnalyticalMaterialKind.Concrete && member.Section.Dimensions.Count >= 2)
                checks = ConcreteUnderWall(member, forces, us);

            var said = $"{line:0.0} kN/m of {wall.Name} on {span:0.00} m";
            yield return new JointCheck($"{member.Name} under {wall.Name}", "Beam under a wall", (checks ?? Array.Empty<StrengthCheck>()).Select(check => check with { Under = worst.Name, Note = member.Section.Material.Kind == AnalyticalMaterialKind.Concrete ? $"{said}, {check.Note}" : said }).ToList(),
                $"to carry {line:0.0} kN/m of the wall on it, with nothing for arching",
                checks is null ? "A beam of this section under a wall is not worked out this way." : "By statics, the wall a load on it: masonry has no tension to make a deep beam of itself with the beam for its tie, whatever the plates say.");
        }
    }

    /// <summary>A concrete beam's bending and shear as a load puts them on it, the steel and links it comes to said; the model holds none for it. Its depth less 50 for its cover, links and bar.</summary>
    private static IEnumerable<StrengthCheck> ConcreteUnderWall(AnalyticalMember member, MemberForces forces, bool us)
    {
        var (depth, width) = (member.Section.Dimensions[0], member.Section.Dimensions[1]);
        var d = depth - 50;
        var fc = ConcreteDesign.StrengthOf(member.Section.Material.Quality);
        var (moment, shear) = (Math.Abs(forces.My), Math.Abs(forces.Vz));
        var (needed, problem) = us ? ConcreteDesign.Aci(moment, width, d, fc, ConcreteDesign.LeastAci(width, d, fc)) : ConcreteDesign.Eurocode(moment, width, d, fc, ConcreteDesign.LeastEurocode(width, d, fc));
        var most = us ? 0.9 * 0.85 * fc * width * 0.375 * ConcreteDesign.Beta1(fc) * d * (d - 0.375 * ConcreteDesign.Beta1(fc) * d / 2) / 1e6 : 0.167 * width * d * d * fc / 1e6;
        yield return new StrengthCheck("Bending", moment, most, "kNm", us ? "22.2" : "6.1", problem ?? $"needs {needed:0} mm²");
        var (crushing, links, _) = us ? ConcreteDesign.ShearAci(shear, width, d, fc, null) : ConcreteDesign.ShearEurocode(shear, width, d, fc, null);
        yield return new StrengthCheck("Shear", shear, crushing, "kN", us ? "22.5" : "6.2.3", $"needs links of {links:0} mm²/m");
    }

    /// <summary>Each steel column's base plate.</summary>
    private static IEnumerable<JointCheck> BaseOf(BimDocument document, SecondOrderAnalysis second, bool us)
    {
        var model = second.Analysis.Model;
        foreach (var member in model.Members.Where(member => member.Kind == AnalyticalMemberKind.Column && member.Section.Material.Kind == AnalyticalMaterialKind.Steel))
        {
            var node = member.Start.At.Z <= member.End.At.Z ? member.Start : member.End;
            var support = model.Supports.FirstOrDefault(each => ReferenceEquals(each.Node, node));
            if (support is null || SteelSection.Of(member.Section) is not { } column) continue;
            var landings = second.LandingsOf(member);
            var reinforced = support.Foundation is PadFooting { Reinforced: true } or RaftFoundation or Pile;
            var strength = us ? (reinforced ? 27.6 : 20.7) : reinforced ? 28.0 : 16;

            // The base plate as the column's foot holds it, where it does; designed here where it does not.
            var holder = member.Element as Column;
            var given = holder is not null && SteelJoint.Parse(holder.BasePlate) is { Kind: SteelJointKind.BasePlate } written ? written : null;
            JointCheck Held(JointCheck joint, SteelJoint? designed) =>
                joint with { Joint = designed, Holder = holder, Field = holder is null ? null : SteelJoints.BaseField, Given = given is not null };

            // Fixed at its foot: a moment base plate, its bolts with it.
            if (support.Fixity == SupportFixity.Fixed)
            {
                var feet = MomentJoints.AtNode(second, member, node).Where(each => each.Combination.Factored).Select(each => (each.Combination.Name, each.Forces)).ToList();
                var footing = support.Foundation is PadFooting padded ? document.FindType<FootingType>(padded.TypeId) : null;
                var (padWidth, padThickness) = footing is null ? (3000.0, 600.0) : (Math.Min(footing.Width, footing.Length), footing.Thickness);
                var fixedBase = us ? ColumnBases.Us($"{member.Name} base", column, feet, strength, padThickness, given) : ColumnBases.Uk($"{member.Name} base", column, feet, strength, padWidth, padThickness, given);
                yield return Held(fixedBase with { Joined = new[] { member } }, fixedBase.Joint);
                continue;
            }
            var (combination, down) = WorstOn(landings, node);
            SteelJoint designed;
            if (given is not null) designed = given;
            else if (us)
            {
                var (thick, breadth, length) = BasePlateSizeAisc(Math.Max(0, down), column);
                designed = SteelJoints.SimpleBase(column, thick, breadth, length, true);
            }
            else
            {
                var (thick, wide, deep, _) = BasePlateSizeEurocode(Math.Max(0, down), column, strength);
                designed = SteelJoints.SimpleBase(column, thick, wide, deep, false);
            }

            if (down > 0.01)
            {
                var (check, wants) = us ? BasePlateAisc(down, column, strength, given) : BasePlateEurocode(down, column, strength, given);
                var checks = new List<StrengthCheck> { check with { Under = combination.Name } };
                if (given is not null && us)
                    checks.Add(new StrengthCheck("Plate thickness", BasePlateNeedAisc(down, column, given.Width, given.Depth), given.Thickness, "mm", "Design Guide 1", "l √(2 Pu / 0.9 Fy B N)", combination.Name));
                yield return Held(new JointCheck($"{member.Name} base", "Base plate", checks, wants,
                    us ? "Under axial load, the concrete's area under the plate taken as the plate's own, √(A2/A1) as 1." : "Under axial load; any moment at the base is not worked out."), designed);
            }

            // Its holding-down bolts, under what lifts it and what pushes it along: each combination's down at its foot and its shear there, the worst of each check kept.
            var stations = second.StationsOf(member);
            var pieces = second.Analysis.BeamsOf(member).Count();
            var shears = new Dictionary<string, double>();
            for (var k = 0; pieces > 0 && k + 2 * pieces <= stations.Count; k += 2 * pieces)
            {
                var (variant, forces) = member.Start.At.Z <= member.End.At.Z ? stations[k] : stations[k + 2 * pieces - 1];
                shears[variant.Name] = Math.Max(shears.GetValueOrDefault(variant.Name), Math.Sqrt(forces.Vy * forces.Vy + forces.Vz * forces.Vz));
            }

            var pad = support.Foundation as PadFooting;
            var padType = pad is null ? null : document.FindType<FootingType>(pad.TypeId);
            var spacing = Math.Max(designed.Pitch * (designed.Rows - 1), designed.Lines > 1 ? designed.Gauge : 0);
            var edge = padType is null ? 1e9 : Math.Min(padType.Width, padType.Length) / 2 - spacing / 2;
            var thickness = padType?.Thickness ?? 600;
            var asked = landings.Select(each => (each.Combination.Name, Down: each.Down.GetValueOrDefault(node), Shear: shears.GetValueOrDefault(each.Combination.Name))).Where(each => each.Down < -0.01 || each.Shear > 0.01).ToList();
            if (asked.Count == 0) continue;
            var bolts = MemberStrength.Worst(asked.Select(each => (each.Name, (IEnumerable<StrengthCheck>)(us
                ? HoldingDownAci(Math.Max(0, -each.Down), each.Shear, spacing, edge, thickness, strength, designed).Checks
                : HoldingDownEurocode(Math.Max(0, -each.Down), each.Shear, Math.Max(0, each.Down), spacing, edge, thickness, strength, designed).Checks))));
            if (bolts.Count == 0) continue;
            yield return Held(new JointCheck($"{member.Name} holding down", "Holding-down bolts", bolts,
                given is not null ? string.Empty : us ? "4 3/4 in F1554 grade 36 anchor rods with heavy hex nuts" : "4 M20 grade 4.6 holding-down bolts, cast in 300 with 50 x 50 washer plates",
                $"Taken as {designed.Bolts} at {designed.Pitch:0} by {designed.Gauge:0}, {(edge > 1e8 ? "far from an edge" : $"{Math.Max(0, edge):0} from the pad's edge")}, the concrete cracked{(us ? "; concrete breakout in shear (17.7.2) and pryout are not worked out" : "; their bearing on the plate and the concrete's edge in shear are not worked out")}."), designed);
        }
    }

    /// <summary>
    /// Four M20 grade 4.6 holding-down bolts at a square spacing, cast in with 50 x 50 washer plates, what lifts the column and what pushes it along: by BS EN 1993-1-8 Table 3.4 each bolt's
    /// tension, 0.9 fub As / γM2; the cone of concrete they pull out by BS EN 1992-4, k1 8.9 √fck hef^1.5 for cracked concrete, its area of (s + 2c)² against (3 hef)² with c no more than 1.5 hef and
    /// an edge's ψs = 0.7 + 0.3 c / 1.5 hef, γMc 1.5; the washer plates pulling through, k2 7.5 Ah fck; the shear by 6.2.2(6) to (8), friction 0.2 of what bears with each bolt's αb fub As / γM2,
    /// αb = 0.44 - 0.0003 fyb; and shear and tension together. BS EN 1992-4's figures as remembered.
    /// </summary>
    public static (IReadOnlyList<StrengthCheck> Checks, string Wants) HoldingDownEurocode(double uplift, double shear, double compression, double spacing, double edge, double thickness, double fck, SteelJoint? bolts = null)
    {
        var n = bolts?.Bolts ?? 4;
        var area = bolts?.TensileArea ?? 245;
        var (fyb, fub) = bolts is null ? (240.0, 400.0) : SteelJoints.BoltStrength(bolts.BoltGrade);
        var (along, across) = bolts is null ? (spacing, spacing) : (bolts.Pitch * (bolts.Rows - 1), bolts.Lines > 1 ? bolts.Gauge : 0);
        var (hole, washer) = bolts is null ? (22.0, 50.0) : (bolts.Hole, Math.Max(50, 2.5 * bolts.Bolt));
        var name = bolts is null ? "4 M20 grade 4.6" : $"{n} {bolts.BoltName}";
        var hef = Math.Min(300, Math.Max(100, thickness - 100));
        var tension = 0.9 * fub * area / 1.25 / 1000;
        var checks = new List<StrengthCheck>();
        if (uplift > 0.01)
        {
            checks.Add(new StrengthCheck("Bolts in tension", uplift, n * tension, "kN", "BS EN 1993-1-8 Table 3.4", $"{name}, {tension:0.0} kN each"));
            var reach = 1.5 * hef;
            var near = Math.Min(Math.Max(edge, 0), reach);
            var spread = Math.Min((along + 2 * near) * (across + 2 * near) / Math.Pow(2 * reach, 2), n);
            var cone = 8.9 * Math.Sqrt(fck) * Math.Pow(hef, 1.5) / 1000 * spread * Math.Min(1, 0.7 + 0.3 * near / reach) / 1.5;
            checks.Add(new StrengthCheck("Concrete cone", uplift, cone, "kN", "BS EN 1992-4 7.2.1.4", $"hef {hef:0} mm, cracked, k1 8.9, γMc 1.5"));
            checks.Add(new StrengthCheck("Washer plates pulling through", uplift, n * 7.5 * (washer * washer - Math.PI * hole * hole / 4) * fck / 1000 / 1.5, "kN", "BS EN 1992-4 7.2.1.5", "k2 7.5, γMc 1.5"));
        }

        if (shear > 0.01)
        {
            var friction = 0.2 * Math.Max(0, compression);
            var each = (0.44 - 0.0003 * fyb) * fub * area / 1.25 / 1000;
            checks.Add(new StrengthCheck("Shear at the base", shear, friction + n * each, "kN", "BS EN 1993-1-8 6.2.2(6) to (8)", $"friction 0.2 x {Math.Max(0, compression):0} kN, {each:0.0} kN a bolt"));
            if (uplift > 0.01)
                checks.Add(new StrengthCheck("Bolts in shear and tension", Math.Max(0, shear - friction) / n / each + uplift / n / (1.4 * tension), 1, "", "BS EN 1993-1-8 Table 3.4"));
        }

        return (checks, $"{name} holding-down bolts");
    }

    /// <summary>
    /// Four 3/4 in F1554 grade 36 anchor rods with heavy hex nuts, by ACI 318-19 Chapter 17: steel in tension, φ 0.75 Ase futa; concrete breakout, Nb = 10 √f'c hef^1.5 for a cast-in anchor in
    /// cracked concrete, its projected area against 9 hef² and ψed,N = 0.7 + 0.3 ca,min / 1.5 hef, φ 0.70; pullout, 8 Abrg f'c, φ 0.70; steel in shear, 0.6 Ase futa by 0.8 for a grout pad, φ 0.65;
    /// and the two together by 17.8.3. As remembered.
    /// </summary>
    public static (IReadOnlyList<StrengthCheck> Checks, string Wants) HoldingDownAci(double uplift, double shear, double spacing, double edge, double thickness, double fc, SteelJoint? bolts = null)
    {
        var n = bolts?.Bolts ?? 4;
        var area = bolts is null ? 215.5 : 215.5 * Math.Pow(bolts.Bolt / 19.05, 2);
        var futa = bolts is null ? 400 : SteelJoints.RodStrength(bolts.BoltGrade);
        var bearing = bolts is null ? 422 : 422 * Math.Pow(bolts.Bolt / 19.05, 2);
        var (along, across) = bolts is null ? (spacing, spacing) : (bolts.Pitch * (bolts.Rows - 1), bolts.Lines > 1 ? bolts.Gauge : 0);
        var name = bolts is null ? "4 3/4 in F1554 grade 36" : $"{n} {bolts.BoltName}";
        var hef = Math.Min(305, Math.Max(100, thickness - 75));
        var checks = new List<StrengthCheck>();
        var tension = double.PositiveInfinity;
        if (uplift > 0.01)
        {
            var steel = 0.75 * n * area * futa / 1000;
            var reach = 1.5 * hef;
            var near = Math.Min(Math.Max(edge, 0), reach);
            var spread = Math.Min((along + 2 * near) * (across + 2 * near) / Math.Pow(2 * reach, 2), n);
            var breakout = 0.70 * 10 * Math.Sqrt(fc) * Math.Pow(hef, 1.5) / 1000 * spread * (edge < reach ? 0.7 + 0.3 * near / reach : 1);
            var pullout = 0.70 * n * 8 * bearing * fc / 1000;
            tension = Math.Min(steel, Math.Min(breakout, pullout));
            checks.Add(new StrengthCheck("Anchor rods in tension", uplift, steel, "kN", "ACI 318-19 17.6.1", $"{name}, φ 0.75"));
            checks.Add(new StrengthCheck("Concrete breakout", uplift, breakout, "kN", "ACI 318-19 17.6.2", $"hef {hef:0} mm, cracked, φ 0.70"));
            checks.Add(new StrengthCheck("Pullout", uplift, pullout, "kN", "ACI 318-19 17.6.3", "heavy hex nuts, φ 0.70"));
        }

        if (shear > 0.01)
        {
            var steelShear = 0.65 * n * 0.6 * area * futa * 0.8 / 1000;
            checks.Add(new StrengthCheck("Anchor rods in shear", shear, steelShear, "kN", "ACI 318-19 17.7.1", "φ 0.65, 0.8 for a grout pad"));
            if (uplift > 0.01 && uplift > 0.2 * tension && shear > 0.2 * steelShear)
                checks.Add(new StrengthCheck("Tension and shear together", uplift / tension + shear / steelShear, 1.2, "", "ACI 318-19 17.8.3"));
        }

        return (checks, bolts is null ? "4 3/4 in anchor rods" : $"{name} anchor rods");
    }

    /// <summary>
    /// A US column's base plate under axial load by AISC Design Guide 1: the plate 6 in more than the column each way, the concrete bearing φ 0.65 x 0.85 f'c A1 (J8), and its thickness
    /// l √(2 Pu / 0.9 Fy B N) with l the largest of m, n and n' = √(d bf) / 4, A36 plate.
    /// </summary>
    public static (StrengthCheck Check, string Wants) BasePlateAisc(double force, SteelSection column, double fc, SteelJoint? given = null)
    {
        var (thick, breadth, length) = given is null ? BasePlateSizeAisc(force, column) : (given.Thickness, given.Width, given.Depth);
        var bearing = 0.65 * 0.85 * fc * length * breadth / 1000;
        return (new StrengthCheck("Column on its base plate", force, bearing, "kN", "AISC 360-16 J8, Design Guide 1", $"φ 0.65 x 0.85 f'c on {breadth / 25.4:0.#} x {length / 25.4:0.#} in"),
            given is not null ? string.Empty : $"a base plate {breadth / 25.4:0} by {length / 25.4:0} by {thick / 25.4:0.###} in");
    }

    /// <summary>
    /// The plate <see cref="BasePlateAisc"/> chooses, mm: 6 in more than the column each way, to the inch, and as thick as l √(2 Pu / 0.9 Fy B N) asks, l the largest of m, n and
    /// n' = √(d bf) / 4, from the plates rolled.
    /// </summary>
    public static (double Thickness, double Breadth, double Length) BasePlateSizeAisc(double force, SteelSection column)
    {
        var (d, bf) = (column.H, column.B);
        var (length, breadth) = (Math.Ceiling((d + 152.4) / 25.4) * 25.4, Math.Ceiling((bf + 152.4) / 25.4) * 25.4);
        var need = BasePlateNeedAisc(force, column, breadth, length);
        var thick = new[] { 12.7, 15.875, 19.05, 22.225, 25.4, 31.75, 38.1, 44.45, 50.8 }.FirstOrDefault(t => t >= need, Math.Ceiling(need / 3.175) * 3.175);
        return (thick, breadth, length);
    }

    /// <summary>The thickness Design Guide 1 asks of a plate under axial load, mm: l √(2 Pu / 0.9 Fy B N), A36.</summary>
    public static double BasePlateNeedAisc(double force, SteelSection column, double breadth, double length)
    {
        var l = Math.Max((length - 0.95 * column.H) / 2, Math.Max((breadth - 0.8 * column.B) / 2, Math.Sqrt(column.H * column.B) / 4));
        return l * Math.Sqrt(2 * Math.Max(0, force) * 1000 / (0.9 * 250 * breadth * length));
    }

    /// <summary>The lintel each opening in a masonry wall wants: what comes down on it spread along it, no arching taken, and its end on the wall.</summary>
    private static IEnumerable<JointCheck> Lintels(BimDocument document, SecondOrderAnalysis second, AnalyticalPanel wall, bool us)
    {
        var analysis = second.Analysis;
        var flat = wall.FlatOutline;
        var (first, last, foot, top) = (flat.Min(p => p.X), flat.Max(p => p.X), flat.Min(p => p.Y), flat.Max(p => p.Y));
        var line = LineDown(document, analysis, wall, us);
        var weight = (us ? 1.2 : 1.35) * (wall.SelfWeight + analysis.Loading.SurfaceLoads.Where(load => ReferenceEquals(load.Panel, wall) && !load.Case.Lateral && load.Case.Nature != LoadNature.Imposed).Sum(load => Math.Abs(load.Force.Z)));
        var fd = us ? 0 : MasonryDesign.Characteristic(MasonryDesign.LoadedUnitOf(document, wall)) / MasonryDesign.GammaCompression;
        var opening = 0;
        foreach (var hole in wall.Cuts.Select(hole => hole.Select(wall.Flat).ToList()).OrderBy(hole => hole.Min(p => p.X)))
        {
            opening++;
            var (left, right, head) = (hole.Min(p => p.X), hole.Max(p => p.X), hole.Max(p => p.Y));
            if (head >= top - 50) continue;
            var clear = right - left;
            var load = Math.Max(0, line - weight * (head - foot) / 1000);
            var span = (clear + 2 * JointDesign.LintelBearing) / 1000;
            var end = load * span / 2;
            var name = $"{wall.Name} over opening {opening}";
            var kind = "Lintel";
            var said = $"a lintel {span * 1000:0} long over {clear:0}, to carry {load:0.0} kN/m at the ultimate";
            if (us)
            {
                yield return new JointCheck(name, kind, Array.Empty<StrengthCheck>(), $"{said}, {end:0.0} kN at each end", "Its bearing on the masonry is not checked: TMS 402's strengths could not be confirmed.");
                continue;
            }

            var (near, far) = (Math.Max(0, Math.Min(left - first, last - right) - LintelBearing), Math.Max(left - first, last - right) + clear);
            var (check, bearing) = LintelEnd(end, wall.Thickness, near, far, head - foot, fd);
            yield return new JointCheck(name, kind, new[] { check }, $"{said}, bearing {bearing:0} each end", "The lintel itself is to its maker's declared load (BS EN 845-2). Nothing is taken for the masonry arching over it.");
        }
    }

    /// <summary>What comes down a wall, kN a metre at the ultimate: what its foot holds up, or by the take-down for a wall that stands on something else.</summary>
    private static double LineDown(BimDocument document, StructuralAnalysis analysis, AnalyticalPanel wall, bool us)
    {
        var flat = wall.FlatOutline;
        var length = (flat.Max(p => p.X) - flat.Min(p => p.X)) / 1000;
        var factored = analysis.Loading.Combinations.Where(combination => combination.Factored).ToList();
        var supports = analysis.Model.Supports.Where(support => ReferenceEquals(support.Panel, wall)).ToList();
        var line = factored.Count == 0 || supports.Count == 0 ? 0 : factored.Max(combination => supports.Sum(support => analysis.ReactionOf(support, combination).Fz)) / Math.Max(length, 1e-3);
        return line <= 0 && wall.Element is Wall model ? (us ? 1.6 : 1.5) * Loads.OnWall(document, model) : line;
    }

    /// <summary>What comes down a wall in use, kN a metre: what its foot holds up under every load but the wind, or by the take-down for a wall that stands on something else.</summary>
    private static double LineInUse(BimDocument document, StructuralAnalysis analysis, AnalyticalPanel wall)
    {
        var flat = wall.FlatOutline;
        var length = (flat.Max(p => p.X) - flat.Min(p => p.X)) / 1000;
        var supports = analysis.Model.Supports.Where(support => ReferenceEquals(support.Panel, wall)).ToList();
        var line = supports.Sum(support => analysis.ReactionOf(support, analysis.Total).Fz) / Math.Max(length, 1e-3);
        return line <= 0 && wall.Element is Wall model ? Loads.OnWall(document, model) : line;
    }

    /// <summary>Each opening's header in a stud wall: the depth the frame gives it, two studs wide, on jacks, through the same checks as a timber beam, what comes down the wall carried along it.</summary>
    private static IEnumerable<JointCheck> Headers(BimDocument document, SecondOrderAnalysis second, AnalyticalPanel wall, bool us)
    {
        var analysis = second.Analysis;
        if (TimberWallDesign.FrameOf(document, wall, us) is not { } frame) yield break;
        var flat = wall.FlatOutline;
        var top = flat.Max(p => p.Y);
        var line = LineDown(document, analysis, wall, us);
        var opening = 0;
        foreach (var hole in wall.Cuts.Select(hole => hole.Select(wall.Flat).ToList()).OrderBy(hole => hole.Min(p => p.X)))
        {
            opening++;
            var head = hole.Max(p => p.Y);
            if (head >= top - 50) continue;
            var clear = hole.Max(p => p.X) - hole.Min(p => p.X);
            var depth = WallFramings.HeaderDepth(FramingMaterial.Timber, clear);
            var width = 2 * frame.Section.Thickness;
            var span = (clear + width) / 1000;
            var forces = new MemberForces(0, 0, line * span / 2, 0, line * span * span / 8, 0, false);
            var lengths = new MemberLengths(span * 1000, span * 1000, 0, 0);
            var grade = frame.Section.Name.Contains("C16", StringComparison.Ordinal) ? TimberDesign.C16 : TimberDesign.C24;
            var checks = (us ? TimberDesign.Nds(depth, width, false, false, false, lengths, span * 1000, forces, 0.8) : TimberDesign.Eurocode(grade, depth, width, false, lengths, forces, 0.8)).ToList();
            var rows = checks.Select(check => check with { Note = $"{line:0.0} kN/m on {span:0.00} m" }).ToList();

            // How far it sags, final: the load on it in use, and creep at BS EN 1995-1-1 Table 3.2's kdef of 0.6 for a dry building. The IBC's span/240 is on the total load, with no creep.
            var served = LineInUse(document, analysis, wall);
            var second_ = width * depth * depth * depth / 12;
            var sag = 5 * served * Math.Pow(span * 1000, 4) / (384 * grade.E0Mean * second_) * (us ? 1 : 1.6);
            var allowed = span * 1000 / (us ? 240 : 250);
            rows.Add(new StrengthCheck("Sag", sag, allowed, "mm", us ? "IBC Table 1604.3" : "7.2, Table NA.5", $"{served:0.0} kN/m in use on {span:0.00} m"));

            // Each end on its jack: as a stud as tall as the opening's head, held across by the sheathing, and the header's own bearing on it.
            var reaction = line * span / 2;
            var (jackWidth, jackDepth) = (frame.Section.Thickness, frame.Section.Depth);
            var tall = head - flat.Min(p => p.Y);
            var jackLengths = new MemberLengths(tall, Math.Min(600, tall), 0, 0);
            var downJack = new MemberForces(-reaction, 0, 0, 0, 0, 0, false);
            var jack = (us ? TimberDesign.Nds(jackDepth, jackWidth, false, true, true, jackLengths, tall, downJack, 0.8) : TimberDesign.Eurocode(grade, jackDepth, jackWidth, true, jackLengths, downJack, 0.8))
                .Where(check => check.Name.Contains("uckling", StringComparison.Ordinal)).Select(check => check with { Name = $"Jack: {check.Name.ToLowerInvariant()}", Note = $"{reaction:0.0} kN on {tall:0} of stud" }).ToList();
            rows.AddRange(jack);
            var bearing = us ? TimberWallDesign.FootNds(reaction, jackWidth, jackDepth) : TimberWallDesign.FootEurocode(reaction, jackWidth, jackDepth, grade, 0.8);
            rows.Add(bearing with { Name = "Header on its jack" });

            var jacks = jack.Any(check => check.Ratio > 1) || bearing.Ratio > 1 ? "two jacks" : "a jack";
            yield return new JointCheck($"{wall.Name} over opening {opening}", "Header", rows, $"a header {width:0} by {depth:0} over {clear:0}, on {jacks} each side", "All the wall brings down taken along it, medium term. Jacks with one stud on each side, or two where it says.");
        }

    }

    /// <summary>
    /// What ties the ends of a stud wall down: (9.23) with the storeys above it, less what stands on it. BS EN 1995-1-1 9.2.4.2(1) applies its racking only to a wall tied down at its ends, or held down by its load; SDPWS by v h. Where a tension is left, the two end studs
    /// carry it to a tie-down the model does not hold, and it says how much that has to take.
    /// </summary>
    private static JointCheck? TieDown(BimDocument document, SecondOrderAnalysis second, AnalyticalPanel wall, bool us)
    {
        if (TimberWallDesign.FrameOf(document, wall, us) is not { } frame) return null;
        var ends = TimberWallDesign.EndsOf(document, second, wall);
        if (ends.Count == 0) return null;
        var worst = ends.MaxBy(each => each.Uplift)!;
        if (worst.Force <= 0.01) return null;
        var (width, depth) = (frame.Section.Thickness, frame.Section.Depth);
        var said = $"{worst.Force:0.0} kN at an end from {worst.Moment:0.0} kNm over its lengths, {worst.Line:0.0} kN/m on it";
        if (worst.Uplift <= 0)
            return new JointCheck($"{wall.Name} ends", "Tie-down", new[] { new StrengthCheck("Held down by its load", worst.Force, worst.Line * worst.Length / 2000, "kN", us ? "SDPWS 4.3.6" : "9.2.4.2(2)", said, worst.Under) }, string.Empty, "What stands on it holds its ends down, nothing else being asked of it.");

        var grade = frame.Section.Name.Contains("C16", StringComparison.Ordinal) ? TimberDesign.C16 : TimberDesign.C24;
        var strength = us ? 575 * TimberDesign.SizeFactors(depth, width).Tension * 2.70 * 0.80 * Psi : 1.1 * grade.Ft0 / grade.GammaM;
        return new JointCheck($"{wall.Name} ends", "Tie-down", new[] { new StrengthCheck("End studs in tension", worst.Uplift, strength * 2 * width * depth / 1000, "kN", us ? "SDPWS 4.3.6" : "(9.23)", said, worst.Under) },
            $"a tie-down for {worst.Uplift:0.0} kN at each end of each {worst.Length / 1000:0.0} m length, into what is below", "The tie-down itself is to its maker's rated load; its bolts and what they fix into are for whoever details it.");
    }

    /// <summary>A cavity wall's ties, by the wind that passes between its leaves.</summary>
    private static JointCheck? Ties(BimDocument document, StructuralAnalysis analysis, AnalyticalPanel wall, bool us)
    {
        var (outer, outerT) = MasonryDesign.OuterLeafOf(document, wall);
        if (outer is null || wall.Element is not Wall model || document.GetWallType(model) is not { } type) return null;
        if (us) return new JointCheck($"{wall.Name} ties", "Wall ties", Array.Empty<StrengthCheck>(), string.Empty, "Not checked: TMS 402 could not be confirmed.");

        var wind = analysis.Loading.SurfaceLoads.Where(load => ReferenceEquals(load.Panel, wall) && load.Case.Nature == LoadNature.Wind)
            .Select(load => Math.Sqrt(load.Force.X * load.Force.X + load.Force.Y * load.Force.Y)).DefaultIfEmpty(0).Max();
        var share = Math.Pow(wall.Thickness, 3) / (Math.Pow(wall.Thickness, 3) + Math.Pow(outerT, 3));
        var design = 1.5 * wind * share;
        var height = analysis.Model.Panels.Where(panel => panel.Kind == AnalyticalPanelKind.Wall).Max(panel => panel.Outline.Max(node => node.At.Z));
        var (tie, density, needed) = TiesFor(design, height / 1000);
        var cavity = type.Structure.TotalWidth - wall.Thickness - outerT;
        var openings = wall.Cuts.Select(hole => hole.Select(wall.Flat).ToList()).ToList();
        var extra = openings.Sum(hole => 2 * (int)Math.Ceiling((hole.Max(p => p.Y) - hole.Min(p => p.Y)) / 300));
        var count = (int)Math.Ceiling(wall.Area / 1e6 * density);
        return new JointCheck($"{wall.Name} ties", "Wall ties", new[] { new StrengthCheck("Ties a square metre", needed, density, "/m²", "6.5, (6.20)", $"{design:0.00} kN/m² between the leaves, {share:P0} of the wind, {tie.Name}") },
            $"{tie.Name} ties {TieLength(cavity):0} long, {density:0.0} a m²: {count}, and {extra} more at its openings", "Cavity width and wind speed limits of each type are for whoever specifies them.");
    }
}
