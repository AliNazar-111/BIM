using System.Globalization;
using System.Text.RegularExpressions;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;

namespace BIMDesigner.Core.Architecture;

/// <summary>What kind of steel joint: a beam's end on a partial depth end plate or a fin plate, a column's foot on its base plate and holding-down bolts.</summary>
public enum SteelJointKind
{
    EndPlate,
    FinPlate,
    BasePlate
}

/// <summary>
/// A steel joint as it is made (round 182), mm: its plate <paramref name="Width"/> across, <paramref name="Depth"/> deep and <paramref name="Thickness"/> thick in
/// <paramref name="Grade"/>; <paramref name="Bolts"/> bolts <paramref name="Bolt"/> across in <paramref name="BoltGrade"/>, in <paramref name="Rows"/> rows
/// <paramref name="Pitch"/> apart, their outer lines <paramref name="Gauge"/> apart; fillet welds <paramref name="Weld"/> in leg. A beam's end plate stands square to
/// it, its width across the beam; a fin plate stands beside its web, its width along the beam; a base plate lies under a column, its width across the column's
/// flanges and its depth along its web, a row of bolts each side of its middle.
/// </summary>
public sealed record SteelJoint(SteelJointKind Kind, double Width, double Depth, double Thickness, string Grade, int Bolts, double Bolt, string BoltGrade, int Rows, double Pitch, double Gauge, double Weld)
{
    /// <summary>How many lines of bolts run across it.</summary>
    public int Lines => Rows <= 0 ? 0 : Math.Max(1, Bolts / Rows);

    /// <summary>Whether it is set out in US grades: ASTM plate, bolts and rods.</summary>
    public bool Us => SteelJoints.IsUsGrade(Grade) || SteelJoints.IsUsGrade(BoltGrade);

    /// <summary>Its bolts' holes, mm: 2 mm clearance to M24 and 3 past it (BS EN 1090-2 Table 11); 1/16 in in the US (AISC 360-16 Table J3.3).</summary>
    public double Hole => Us ? Math.Round(Bolt + 1.5875, 1) : Bolt <= 24 ? Bolt + 2 : Bolt + 3;

    /// <summary>A bolt's tensile stress area, mm² (BS EN ISO 898-1); in the US its nominal area, which AISC 360-16 Table J3.2 goes by.</summary>
    public double TensileArea => Us ? Math.Round(Math.PI * Bolt * Bolt / 4) : SteelJoints.StressArea(Bolt);

    public string Name => SteelJoints.NameOf(Kind);

    /// <summary>The bolt as a drawing names it: "M20 8.8", "3/4" A325-N".</summary>
    public string BoltName => Us ? $"{SteelJoints.Inches(Bolt)} {BoltGrade}" : $"M{Bolt.ToString("0.#", CultureInfo.InvariantCulture)} {BoltGrade}";

    /// <summary>The plate's yield and ultimate strengths, N/mm², for its grade and thickness.</summary>
    public (double Fy, double Fu) PlateStrength => SteelJoints.PlateStrength(Grade, Thickness);

    /// <summary>The plate's mass, kg, at 7850 kg/m³, its holes left in.</summary>
    public double PlateMass => Width * Depth * Thickness * 7.85e-6;

    /// <summary>As it is written in a member's Properties: "End plate 150 x 250 x 10 S275, 6 M20 8.8 in 3 rows at 70, 90 gauge, 6 fillets".</summary>
    public override string ToString() => SteelJoints.Write(this);

    /// <summary>A joint as written, in mm - or in inches where its lengths are marked ", as a US drawing writes them; null where it cannot be read.</summary>
    public static SteelJoint? Parse(string? text) => SteelJoints.Read(text);
}

/// <summary>A joint's plate in the model: its centre, the unit ways its width, depth and thickness run, and those sizes, mm.</summary>
public sealed record PlatePart(Point3D Centre, Point3D Across, Point3D Up, Point3D Through, double Width, double Depth, double Thickness)
{
    /// <summary>Its eight corners, each side of its thickness in turn.</summary>
    public IReadOnlyList<Point3D> Corners =>
        new[] { -1.0, 1.0 }.SelectMany(through => new[] { (-1.0, -1.0), (1.0, -1.0), (1.0, 1.0), (-1.0, 1.0) }.Select(corner => At(corner.Item1, corner.Item2, through))).ToList();

    /// <summary>A point on it by halves: -1 to 1 across, up and through.</summary>
    public Point3D At(double across, double up, double through) => new(
        Centre.X + Across.X * across * Width / 2 + Up.X * up * Depth / 2 + Through.X * through * Thickness / 2,
        Centre.Y + Across.Y * across * Width / 2 + Up.Y * up * Depth / 2 + Through.Y * through * Thickness / 2,
        Centre.Z + Across.Z * across * Width / 2 + Up.Z * up * Depth / 2 + Through.Z * through * Thickness / 2);
}

/// <summary>A bolt, or a holding-down bolt cast into the concrete, from its head's end to the end past its nut, and its diameter, mm.</summary>
public sealed record BoltPart(Point3D From, Point3D To, double Diameter, bool Anchor)
{
    public double Length => Math.Sqrt((To.X - From.X) * (To.X - From.X) + (To.Y - From.Y) * (To.Y - From.Y) + (To.Z - From.Z) * (To.Z - From.Z));
}

/// <summary>A joint laid in the model: the member it is on and the field it is written in, what it is, its plate and bolts, and what it joins the member to.</summary>
public sealed record LaidJoint(Element Member, string Field, SteelJoint Joint, PlatePart Plate, IReadOnlyList<BoltPart> Bolts, Element? HeldBy);

/// <summary>A joint chosen from the analysis for a member's end or foot that had none: where it goes, as written, and why.</summary>
public sealed record FittedJoint(Element Element, string Field, string Text, string Why);

/// <summary>
/// Steel joints as objects (round 182): each steel beam's ends and each steel column's foot hold the joint they are made with - written in their Properties,
/// fitted from the analysis where none is, checked as given, laid in the model as a plate and its bolts, and written to the IFC. The setting out is
/// <list type="bullet">
/// <item>a partial depth end plate as SCI P358 has one: 150 wide, 10 thick in S275, M20 8.8 bolts two to a row at 90 gauge and 70 pitch, the first
/// row 40 below its top, which is under the beam's top flange; in the US a shear end plate 6 in wide, 3/8 in A36, 3/4 in A325-N at 3 1/2 in gauge and 3 in pitch;</item>
/// <item>a fin plate beside the web, 10 thick, its bolts in one line 60 from the face it is welded to and 50 from its free edge; in the US a single plate
/// 4 1/2 in wide, its bolts 3 in from the weld;</item>
/// <item>a nominally pinned base plate with four holding-down bolts: in the UK M20 grade 4.6 cast in 300 inside the column's profile, either side of its web,
/// clear of its flanges and root radii by 35; outside a hollow section's profile; in the US four 3/4 in F1554 grade 36 rods 1 1/2 in in from the plate's edges;</item>
/// <item>a fixed base as its moment joint lays it out: a row of bolts outside each flange (P398), or two rods outside each (Design Guide 1).</item>
/// </list>
/// </summary>
public static class SteelJoints
{
    private const double Psi = 0.00689476;

    /// <summary>The fields a joint is written in, as their Properties name them.</summary>
    public const string StartField = "Start Joint", EndField = "End Joint", BaseField = "Base Plate";

    public static string NameOf(SteelJointKind kind) => kind switch
    {
        SteelJointKind.EndPlate => "End plate",
        SteelJointKind.FinPlate => "Fin plate",
        _ => "Base plate"
    };

    /// <summary>Whether a grade is an ASTM one - A36, A572-50, A325-N, A490-N, F1554-36.</summary>
    public static bool IsUsGrade(string grade) => grade.StartsWith('A') || grade.StartsWith('a') || grade.StartsWith('F') || grade.StartsWith('f');

    /// <summary>A metric bolt's tensile stress area, mm², BS EN ISO 898-1.</summary>
    public static double StressArea(double bolt) => bolt switch
    {
        <= 12 => 84.3,
        <= 16 => 157,
        <= 20 => 245,
        <= 22 => 303,
        <= 24 => 353,
        <= 27 => 459,
        <= 30 => 561,
        _ => 817
    };

    /// <summary>A plate's yield and ultimate strengths, N/mm²: S275 and S355 by BS EN 10025-2 for its thickness; A36 and A572 Grade 50 by their specifications.</summary>
    public static (double Fy, double Fu) PlateStrength(string grade, double thickness) => grade.ToUpperInvariant() switch
    {
        "S355" => (thickness <= 16 ? 355 : thickness <= 40 ? 345 : 335, 470),
        "A36" => (248, 400),
        "A572-50" or "A572" => (345, 450),
        _ => (thickness <= 16 ? 275 : thickness <= 40 ? 265 : 255, 410)
    };

    /// <summary>A metric bolt's yield and ultimate strengths, N/mm², BS EN 1993-1-8 Table 3.1: 4.6, 5.6, 8.8 and 10.9.</summary>
    public static (double Fyb, double Fub) BoltStrength(string grade) => grade switch
    {
        "4.6" => (240, 400),
        "5.6" => (300, 500),
        "10.9" => (900, 1000),
        _ => (640, 800)
    };

    /// <summary>A metric bolt's shear resistance in one plane through its threads, kN: αv fub As / γM2, αv 0.6 for 4.6, 5.6 and 8.8 and 0.5 for 10.9 (Table 3.4).</summary>
    public static double ShearEurocode(SteelJoint joint) => (joint.BoltGrade == "10.9" ? 0.5 : 0.6) * BoltStrength(joint.BoltGrade).Fub * joint.TensileArea / 1.25 / 1000;

    /// <summary>A US bolt's nominal shear stress, N/mm², AISC 360-16 Table J3.2: A325 54 ksi with its threads in the shear plane (N), 68 with them excluded (X); A490 68 and 84.</summary>
    public static double UsShearStress(string grade) => grade.ToUpperInvariant() switch
    {
        "A325-X" or "A490-N" => 469,
        "A490-X" => 579,
        _ => 372
    };

    /// <summary>An anchor rod's specified tensile strength futa, N/mm²: F1554 grade 36 58 ksi, grade 55 75 ksi, grade 105 125 ksi.</summary>
    public static double RodStrength(string grade) => grade.ToUpperInvariant() switch
    {
        "F1554-55" => 517,
        "F1554-105" => 862,
        _ => 400
    };

    // ---- written and read -----------------------------------------------------------------

    /// <summary>A joint as its Properties write it, in mm or - set out in US grades - in inches.</summary>
    public static string Write(SteelJoint joint)
    {
        var us = joint.Us;
        string L(double mm) => us ? Inches(mm) : mm.ToString("0.#", CultureInfo.InvariantCulture);
        var rows = joint.Rows == 1 ? "in 1 row" : $"in {joint.Rows} rows at {L(joint.Pitch)}";
        var gauge = joint.Lines > 1 ? $", {L(joint.Gauge)} gauge" : string.Empty;
        return $"{joint.Name} {L(joint.Width)} x {L(joint.Depth)} x {L(joint.Thickness)} {joint.Grade}, {joint.Bolts} {joint.BoltName} {rows}{gauge}, {L(joint.Weld)} fillets";
    }

    /// <summary>So many millimetres in inches as a US drawing writes them, to the sixteenth: 3/4", 5 1/2", 14".</summary>
    public static string Inches(double mm)
    {
        var sixteenths = (long)Math.Round(Math.Abs(mm) / 25.4 * 16, MidpointRounding.AwayFromZero);
        var (whole, part) = (sixteenths / 16, (int)(sixteenths % 16));
        if (part == 0) return $"{whole}\"";
        var (top, bottom) = (part, 16);
        while (top % 2 == 0)
        {
            top /= 2;
            bottom /= 2;
        }

        return whole == 0 ? $"{top}/{bottom}\"" : $"{whole} {top}/{bottom}\"";
    }

    private const string Length = @"(?:\d+(?:\.\d+)?(?:\s+\d+/\d+)?|\d+/\d+)""?";

    private static readonly Regex Spec = new(
        $@"^\s*(?<kind>end\s+plate|fin\s+plate|base\s+plate)\s+(?<w>{Length})\s*x\s*(?<d>{Length})\s*x\s*(?<t>{Length})\s*(?<grade>(?!in\b)[A-Za-z][A-Za-z0-9-]*)?\s*,"
        + $@"\s*(?<n>\d+)\s+(?:M(?<m>\d+(?:\.\d+)?)|(?<b>{Length}))\s*(?<bg>\d+\.\d|(?!in\b)[A-Za-z][A-Za-z0-9-]*)?\s*(?:in\s+(?<rows>\d+)\s+rows?(?:\s+at\s+(?<p>{Length}))?)?"
        + $@"\s*(?:,\s*(?<g>{Length})\s+gauge)?\s*(?:,\s*(?<weld>{Length})\s+fillets?)?\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>A length as written in a joint: in inches where it is marked " or is a fraction, else in mm.</summary>
    private static double Measure(string text)
    {
        text = text.Trim();
        if (text.EndsWith('"')) return Units.TryParseLength(text, out var marked) ? Math.Round(marked, 6) : double.NaN;
        if (text.Contains('/')) return Units.TryParseLength(text + "\"", out var fraction) ? Math.Round(fraction, 6) : double.NaN;
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var mm) ? mm : double.NaN;
    }

    /// <summary>A joint as written; null where it cannot be read, or what it says cannot be made.</summary>
    public static SteelJoint? Read(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || Spec.Match(text) is not { Success: true } match) return null;
        var kind = Regex.Replace(match.Groups["kind"].Value.ToLowerInvariant(), @"\s+", " ") switch
        {
            "fin plate" => SteelJointKind.FinPlate,
            "base plate" => SteelJointKind.BasePlate,
            _ => SteelJointKind.EndPlate
        };
        double? Optional(string group) => match.Groups[group].Success ? Measure(match.Groups[group].Value) : null;
        var (width, depth, thickness) = (Measure(match.Groups["w"].Value), Measure(match.Groups["d"].Value), Measure(match.Groups["t"].Value));
        var bolt = match.Groups["m"].Success ? double.Parse(match.Groups["m"].Value, CultureInfo.InvariantCulture) : Measure(match.Groups["b"].Value);
        var marked = text.Contains('"') || !match.Groups["m"].Success;
        var grade = match.Groups["grade"].Success ? match.Groups["grade"].Value : null;
        var boltGrade = match.Groups["bg"].Success ? match.Groups["bg"].Value.ToUpperInvariant() : null;
        var us = marked || (grade is not null && IsUsGrade(grade)) || (boltGrade is not null && IsUsGrade(boltGrade));
        grade = grade is null ? us ? "A36" : "S275" : grade.ToUpperInvariant();
        boltGrade ??= kind == SteelJointKind.BasePlate ? us ? "F1554-36" : "4.6" : us ? "A325-N" : "8.8";
        var bolts = int.Parse(match.Groups["n"].Value, CultureInfo.InvariantCulture);
        var rows = match.Groups["rows"].Success ? int.Parse(match.Groups["rows"].Value, CultureInfo.InvariantCulture)
            : kind == SteelJointKind.FinPlate ? bolts : kind == SteelJointKind.BasePlate || bolts % 2 == 0 ? Math.Min(2, bolts) : bolts;
        if (kind == SteelJointKind.EndPlate && !match.Groups["rows"].Success && bolts % 2 == 0) rows = bolts / 2;
        var pitch = Optional("p") ?? (rows > 1 ? us ? 76.2 : 70 : 0);
        var lines = rows <= 0 ? 0 : bolts / Math.Max(1, rows);
        var gauge = Optional("g") ?? (lines > 1 ? us ? 88.9 : 90 : 0);
        var weld = Optional("weld") ?? (us ? 6.35 : 6);
        var sizes = new[] { width, depth, thickness, bolt, pitch, gauge, weld };
        if (sizes.Any(size => !double.IsFinite(size) || size < 0) || width <= 0 || depth <= 0 || thickness <= 0 || width > 3000 || depth > 3000 || thickness > 150) return null;
        if (bolt < 8 || bolt > 64 || bolts < 1 || bolts > 64 || rows < 1 || bolts % rows != 0 || (rows > 1 && pitch <= 0) || (lines > 1 && gauge <= 0)) return null;
        return new SteelJoint(kind, width, depth, thickness, grade, bolts, bolt, boltGrade, rows, pitch, gauge, weld);
    }

    /// <summary>A joint typed in a member's Properties: none where it is blank, tidied as it is written where it can be read; false where it cannot.</summary>
    public static bool Take(string value, Action<string> set)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            set(string.Empty);
            return true;
        }

        if (Read(value) is not { } joint) return false;
        set(joint.ToString());
        return true;
    }

    // ---- designed ---------------------------------------------------------------------------

    /// <summary>The rows of bolts an end plate wants for a shear, kN, as <see cref="JointDesign.EndPlateEurocode"/> and <see cref="JointDesign.EndPlateAisc"/> choose them: two at the least, as many as carry it and fit in the web.</summary>
    public static int EndPlateRows(double shear, SteelSection beam, bool us)
    {
        var clear = beam.H - 2 * (beam.Tf + beam.Root);
        var rows = 2;
        if (us)
        {
            var each = 0.75 * 54000 * Psi * Math.PI * 19.05 * 19.05 / 4 / 1000;
            while (2 * rows * each < shear && 2 * 31.75 + rows * 76.2 <= clear) rows++;
            return rows;
        }

        var shearEach = JointDesign.BoltShearEurocode(245);
        while (0.8 * 2 * rows * shearEach < shear && 80 + rows * 70 <= clear) rows++;
        return rows;
    }

    /// <summary>The end plate designed with so many rows: SCI P358's in the UK, at least 0.6 of the beam deep where its web lets it, to the whole millimetre; the Manual's in the US.</summary>
    public static SteelJoint EndPlate(SteelSection beam, int rows, bool us)
    {
        if (us) return new SteelJoint(SteelJointKind.EndPlate, 152.4, 2 * 31.75 + (rows - 1) * 76.2, 9.525, "A36", 2 * rows, 19.05, "A325-N", rows, 76.2, 88.9, 6.35);
        var clear = beam.H - 2 * (beam.Tf + beam.Root);
        var deep = Math.Min(Math.Round(Math.Min(0.6 * beam.H, clear)), Math.Floor(clear));
        return new SteelJoint(SteelJointKind.EndPlate, 150, Math.Max(80 + (rows - 1) * 70.0, deep), 10, "S275", 2 * rows, 20, "8.8", rows, 70, 90, 6);
    }

    /// <summary>How many bolts a fin plate has, in its one line: as many as make it 0.6 of the beam deep (half in the US) and fit in the web, two at the least.</summary>
    public static int FinPlateBolts(SteelSection beam, bool us)
    {
        var clear = beam.H - 2 * (beam.Tf + beam.Root);
        var n = 2;
        if (us)
        {
            while (2 * 38.1 + (n - 1) * 76.2 < 0.5 * beam.H && 2 * 38.1 + n * 76.2 <= clear) n++;
            return n;
        }

        while (2 * 40 + (n - 1) * 70.0 < 0.6 * beam.H && 2 * 40 + n * 70.0 <= clear) n++;
        return n;
    }

    /// <summary>The fin plate designed for a beam: 110 wide, its bolt line 60 from the weld, 10 thick in S275; in the US 4 1/2 in wide, the bolts 3 in from the weld, 3/8 in A36.</summary>
    public static SteelJoint FinPlate(SteelSection beam, bool us)
    {
        var n = FinPlateBolts(beam, us);
        return us
            ? new SteelJoint(SteelJointKind.FinPlate, 114.3, 2 * 38.1 + (n - 1) * 76.2, 9.525, "A36", n, 19.05, "A325-N", n, 76.2, 0, 6.35)
            : new SteelJoint(SteelJointKind.FinPlate, 110, 2 * 40 + (n - 1) * 70.0, 10, "S275", n, 20, "8.8", n, 70, 0, 6);
    }

    /// <summary>
    /// A nominally pinned base plate of so many by so many by so thick, with its four bolts: in the UK M20 grade 4.6 inside an I section's profile, either side of its web, clear of
    /// its flanges and their root radii by 35 for the nut and washer - outside any other section's, 60 off it, the plate grown to keep 50 round them; in the US four 3/4 in F1554 grade 36
    /// rods 1 1/2 in in from the plate's edges.
    /// </summary>
    public static SteelJoint SimpleBase(SteelSection column, double thickness, double wide, double deep, bool us)
    {
        if (us) return new SteelJoint(SteelJointKind.BasePlate, wide, deep, thickness, "A36", 4, 19.05, "F1554-36", 2, deep - 76.2, wide - 76.2, 6.35);
        if (!column.IsI)
        {
            var (along, across) = (column.H + 120, column.B + 120);
            return new SteelJoint(SteelJointKind.BasePlate, Math.Max(wide, across + 100), Math.Max(deep, along + 100), thickness, "S275", 4, 20, "4.6", 2, along, across, 6);
        }

        var pitch = Math.Max(50, Math.Floor((column.H - 2 * (column.Tf + column.Root) - 70) / 5) * 5);
        var gauge = Math.Ceiling((column.Tw + 2 * column.Root + 70) / 5) * 5;
        return new SteelJoint(SteelJointKind.BasePlate, wide, deep, thickness, "S275", 4, 20, "4.6", 2, pitch, gauge, 6);
    }

    /// <summary>A P398 moment base's layout as a joint: its plate, and a row of its bolts outside each flange.</summary>
    public static SteelJoint FromLayout(BaseLayout layout, SteelSection column) =>
        new(SteelJointKind.BasePlate, layout.Width, layout.Depth(column), layout.Thickness, "S275", 2 * layout.Across, layout.Bolt, layout.Fub switch { 400 => "4.6", 1000 => "10.9", _ => "8.8" },
            2, 2 * layout.BoltLine(column), layout.Across > 1 ? layout.Pitch * (layout.Across - 1) : 0, layout.Weld);

    /// <summary>A base plate as written, as P398's layout: its two rows each a flange's, the plate's ends past them, its bolts' grade; null where it is not two rows outside the flanges.</summary>
    public static BaseLayout? ToLayout(SteelJoint joint, SteelSection column)
    {
        if (joint.Kind != SteelJointKind.BasePlate || joint.Rows != 2 || joint.Pitch <= column.H) return null;
        var (out_, edge) = ((joint.Pitch - column.H) / 2, (joint.Depth - joint.Pitch) / 2);
        return new BaseLayout(joint.Bolt, joint.Lines, joint.Thickness, out_, edge, joint.Width, joint.Weld)
        {
            Fub = BoltStrength(joint.BoltGrade).Fub,
            PitchAcross = joint.Lines > 1 ? joint.Gauge / (joint.Lines - 1) : 0
        };
    }

    /// <summary>Whether a column is a structural steel one, which a base plate is for.</summary>
    public static bool IsSteel(BimDocument document, Column column) =>
        column.Structural && document.FindType<ColumnType>(column.TypeId) is { StructuralMaterial: BeamMaterial.Steel, Structural: true };

    // ---- fitted -----------------------------------------------------------------------------

    /// <summary>What a member's field holds now.</summary>
    public static string Current(Element element, string field) => (element, field) switch
    {
        (Beam beam, StartField) => beam.StartJoint,
        (Beam beam, EndField) => beam.EndJoint,
        (Column column, BaseField) => column.BasePlate,
        _ => string.Empty
    };

    /// <summary>
    /// The joints this analysis asks for at each steel beam's end and steel column's foot that has none, as its joint design designs them; none for a structure nothing holds up.
    /// What is given already is the engineer's, and is left as it is.
    /// </summary>
    public static IReadOnlyList<FittedJoint> Fit(BimDocument document, StructuralAnalysis analysis, SecondOrderAnalysis? secondOrder = null)
    {
        if (analysis.Unsupported) return Array.Empty<FittedJoint>();
        var second = secondOrder ?? SecondOrderAnalysis.Run(document, analysis);
        var fitted = new Dictionary<(Guid, string), FittedJoint>();
        foreach (var joint in JointDesign.Each(document, second))
        {
            if (joint is not { Joint: { } designed, Holder: { } holder, Field: { } field, Given: false } || Current(holder, field).Length > 0) continue;
            var why = joint.Worst is { } worst ? $"{joint.Kind}: {worst.Name.ToLowerInvariant()} {worst.Demand:0.#} of {worst.Capacity:0.#}{(worst.Unit.Length > 0 ? " " + worst.Unit : string.Empty)}" : joint.Kind;
            fitted.TryAdd((holder.Id, field), new FittedJoint(holder, field, designed.ToString(), why));
        }

        return fitted.Values.ToList();
    }

    /// <summary>Puts fitted joints on their members; the same, given what they had, takes them off.</summary>
    public static void Apply(IEnumerable<FittedJoint> joints)
    {
        foreach (var each in joints)
            switch (each.Element, each.Field)
            {
                case (Beam beam, StartField): beam.StartJoint = each.Text; break;
                case (Beam beam, EndField): beam.EndJoint = each.Text; break;
                case (Column column, BaseField): column.BasePlate = each.Text; break;
            }
    }

    // ---- laid ---------------------------------------------------------------------------------

    private readonly record struct V(double X, double Y, double Z)
    {
        public static V operator +(V a, V b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

        public static V operator -(V a, V b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        public static V operator *(V a, double s) => new(a.X * s, a.Y * s, a.Z * s);

        public Point3D P => new(X, Y, Z);

        public static V Of(Point2D at, double z) => new(at.X, at.Y, z);

        public static V Of(Vector2D way) => new(way.X, way.Y, 0);

        public static readonly V Up = new(0, 0, 1);
    }

    /// <summary>The joints a beam's ends or a column's foot hold, laid where they are: their plates and bolts.</summary>
    public static IReadOnlyList<LaidJoint> Laid(BimDocument document, Element element) => element switch
    {
        Beam beam => BeamEnds(document, beam),
        Column column => ColumnBase(document, column) is { } laid ? new[] { laid } : Array.Empty<LaidJoint>(),
        _ => Array.Empty<LaidJoint>()
    };

    /// <summary>
    /// A steel beam's end joints. An end plate stands at the face the beam is cut back to, its thickness inside it, its top under the beam's top flange, its bolts through it and
    /// what holds the beam - a column's flange, or its web where the beam meets it side on; a beam's web - with a nut and washer past it. A fin plate stands beside the web, welded to
    /// that face, its bolts across through the web.
    /// </summary>
    private static IReadOnlyList<LaidJoint> BeamEnds(BimDocument document, Beam beam)
    {
        var type = Beams.TypeOf(document, beam);
        if (type.Section != BeamSection.IBeam || beam.Length < 1) return Array.Empty<LaidJoint>();
        var laid = new List<LaidJoint>();
        var (start, end) = Beams.Ends(document, beam);
        foreach (var atStart in new[] { true, false })
        {
            if (Read(atStart ? beam.StartJoint : beam.EndJoint) is not { Kind: SteelJointKind.EndPlate or SteelJointKind.FinPlate } joint) continue;
            var (face, other) = atStart ? (start, end) : (end, start);
            var way = (face - other).NormalisedOrDefault(Vector2D.UnitX);
            var (u, a) = (V.Of(way), V.Of(way.PerpendicularLeft()));
            var top = Beams.Top(document, beam, Beams.Along(beam, face)) - type.FlangeThickness;
            var held = Beams.HeldBy(document, beam, atStart);
            var grip = Grip(document, held, way);
            var bolts = new List<BoltPart>();
            PlatePart plate;
            if (joint.Kind == SteelJointKind.EndPlate)
            {
                var first = joint.Us ? 31.75 : 40;
                plate = new PlatePart((V.Of(face, top - joint.Depth / 2) - u * (joint.Thickness / 2)).P, a.P, V.Up.P, u.P, joint.Width, joint.Depth, joint.Thickness);
                for (var row = 0; row < joint.Rows; row++)
                for (var line = 0; line < joint.Lines; line++)
                {
                    var at = V.Of(face, top - first - row * joint.Pitch) + a * Spread(joint, line);
                    bolts.Add(new BoltPart((at - u * (joint.Thickness + joint.Bolt)).P, (at + u * (grip + 1.4 * joint.Bolt)).P, joint.Bolt, false));
                }
            }
            else
            {
                var (first, edge) = joint.Us ? (38.1, 38.1) : (40.0, 50.0);
                var side = type.WebThickness / 2;
                plate = new PlatePart((V.Of(face, top - joint.Depth / 2) - u * (joint.Width / 2) + a * (side + joint.Thickness / 2)).P, (u * -1).P, V.Up.P, a.P, joint.Width, joint.Depth, joint.Thickness);
                var spacing = joint.Lines > 1 ? joint.Gauge / (joint.Lines - 1) : 0;
                for (var row = 0; row < joint.Rows; row++)
                for (var line = 0; line < joint.Lines; line++)
                {
                    var at = V.Of(face, top - first - row * joint.Pitch) - u * (joint.Width - edge - line * spacing);
                    bolts.Add(new BoltPart((at - a * (side + joint.Bolt)).P, (at + a * (side + joint.Thickness + 1.4 * joint.Bolt)).P, joint.Bolt, false));
                }
            }

            laid.Add(new LaidJoint(beam, atStart ? StartField : EndField, joint, plate, bolts, held));
        }

        return laid;
    }

    /// <summary>A line's way across a plate from its middle: none for one line, the outer two the gauge apart and the rest between.</summary>
    private static double Spread(SteelJoint joint, int line) => joint.Lines <= 1 ? 0 : -joint.Gauge / 2 + line * joint.Gauge / (joint.Lines - 1);

    /// <summary>How thick what an end plate bolts to is: a column's flange where the beam meets it face on, its web where side on; a beam's web; 10 where it is not known.</summary>
    private static double Grip(BimDocument document, Element? held, Vector2D way)
    {
        switch (held)
        {
            case Column column when document.FindType<ColumnType>(column.TypeId) is { } type && type.FlangeThickness > 0:
                var along = new Vector2D(column.Across.Y, -column.Across.X);
                return Math.Abs(way.Dot(along)) > 0.7 ? type.FlangeThickness : Math.Max(type.WebThickness, 5);
            case Beam carrier when Beams.TypeOf(document, carrier) is { WebThickness: > 0 } carried:
                return carried.WebThickness;
            default:
                return 10;
        }
    }

    /// <summary>
    /// A steel column's base plate, under its foot - the column stands on it - its width across its flanges, its depth along its web; its holding-down bolts down into the
    /// concrete, 300 for M20 grade 4.6 cast in with washer plates, P398 Table 5.1's lengths for 8.8, 12 in for a US rod, and up through the plate past their nuts.
    /// </summary>
    private static LaidJoint? ColumnBase(BimDocument document, Column column)
    {
        if (Read(column.BasePlate) is not { Kind: SteelJointKind.BasePlate } joint || document.FindType<ColumnType>(column.TypeId) is null) return null;
        var bottom = column.GetBaseElevation(document);
        var across = column.Across;
        var along = new Vector2D(across.Y, -across.X);
        var plate = new PlatePart(V.Of(column.Location, bottom + joint.Thickness / 2).P, V.Of(across).P, V.Of(along).P, V.Up.P, joint.Width, joint.Depth, joint.Thickness);
        var embedded = joint.Us ? 304.8 : joint.BoltGrade == "4.6" ? 300 : joint.Bolt <= 20 ? 300 : joint.Bolt <= 24 ? 375 : 450;
        var bolts = new List<BoltPart>();
        for (var row = 0; row < joint.Rows; row++)
        for (var line = 0; line < joint.Lines; line++)
        {
            var at = column.Location + across * Spread(joint, line) + along * ((row - (joint.Rows - 1) / 2.0) * joint.Pitch);
            bolts.Add(new BoltPart(V.Of(at, bottom - embedded).P, V.Of(at, bottom + joint.Thickness + 1.5 * joint.Bolt).P, joint.Bolt, true));
        }

        return new LaidJoint(column, BaseField, joint, plate, bolts, null);
    }

    /// <summary>Every joint in the model, laid.</summary>
    public static IReadOnlyList<LaidJoint> All(BimDocument document) =>
        document.All<Beam>().Cast<Element>().Concat(document.All<Column>()).SelectMany(element => Laid(document, element)).ToList();

    /// <summary>A member's joints in 3D, as the member's own - picking a plate picks its beam or column - each a plate and its bolts as hexagonal bars.</summary>
    public static IReadOnlyList<Mesh3D> Meshes(BimDocument document, Element member)
    {
        var meshes = new List<Mesh3D>();
        foreach (var laid in Laid(document, member))
        {
            var mesh = new Mesh3D(member.Id, member.LevelId, MeshKind.Joint, Steel, laid.Joint.Name);
            AddPlate(mesh, laid.Plate);
            foreach (var bolt in laid.Bolts) mesh.AddTube(new[] { bolt.From, bolt.To }, bolt.Diameter / 2, 6);
            meshes.Add(mesh);
        }

        return meshes;
    }

    private static readonly ColourRgb Steel = new(96, 104, 112);

    /// <summary>A plate's six faces, each wound to face out.</summary>
    public static void AddPlate(Mesh3D mesh, PlatePart plate)
    {
        Point3D C(double x, double y, double z) => plate.At(x, y, z);
        Point3D Out(Point3D way, double sign) => new(way.X * sign, way.Y * sign, way.Z * sign);
        foreach (var sign in new[] { -1.0, 1.0 })
        {
            mesh.AddFace(C(-1, -1, sign), C(1, -1, sign), C(1, 1, sign), C(-1, 1, sign), Out(plate.Through, sign));
            mesh.AddFace(C(sign, -1, -1), C(sign, 1, -1), C(sign, 1, 1), C(sign, -1, 1), Out(plate.Across, sign));
            mesh.AddFace(C(-1, sign, -1), C(1, sign, -1), C(1, sign, 1), C(-1, sign, 1), Out(plate.Up, sign));
        }
    }
}
