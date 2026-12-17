using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Architecture;

/// <summary>A bar's bending dimensions as a schedule gives them, mm, each out to out of the bar: A to E, as its shape code names them.</summary>
public readonly record struct BarDims(double A, double B = 0, double C = 0, double D = 0, double E = 0)
{
    /// <summary>Each to the nearest 5 mm, as a schedule gives them.</summary>
    public BarDims Rounded => new(BarShapes.Dimension(A), BarShapes.Dimension(B), BarShapes.Dimension(C), BarShapes.Dimension(D), BarShapes.Dimension(E));
}

/// <summary>A shape code: its form in words, the dimensions it is given by - the one left free to take up the rounding last - and its length.</summary>
public sealed record BarShape(string Code, string Name, string Dimensions, string Free, Func<BarDims, double, double, double> Length);

/// <summary>How a member's bars end: straight, or bent at their ends into it.</summary>
public enum BarEnds
{
    Straight,
    Bent
}

/// <summary>
/// The shapes bars are bent to (round 241): BS 8666's shape codes, each bar given by its dimensions out to out and its length along its
/// centreline worked out by its code's formula from them, its diameter d and the radius r it is bent round - the least a bar of its size
/// may be, 2d to 16 mm and 3.5d from 20 mm (the formers of BS EN 1992-1-1 Table 8.1N, 4φ and 7φ). A leg is at least the end projection
/// P its size asks; a link's hooks the longer one its 135° bends ask. Dimensions are given to the nearest 5 mm and the length rounded
/// up to the next 25. The formulas and the table of radii and projections are those BS 8666:2000 and :2005 share; BS 8666:2020 amended
/// some codes, so its own are to be checked before bars are ordered. A US project's bars are bent round ACI 318-19 Table 25.3.1's
/// diameters and their hooks given its extensions.
/// </summary>
public static class BarShapes
{
    /// <summary>The codes worked out here, by their formulas: r the bend radius, d the bar's diameter.</summary>
    public static readonly IReadOnlyDictionary<string, BarShape> Codes = new[]
    {
        new BarShape("00", "Straight", "A", "A", (s, d, r) => s.A),
        new BarShape("01", "Straight, a stock length", "A", "A", (s, d, r) => s.A),
        new BarShape("11", "One 90° bend, an L", "A, B", "B", (s, d, r) => s.A + s.B - 0.5 * r - d),
        new BarShape("12", "One 90° bend of a larger radius", "A, B, R", "B", (s, d, r) => s.A + s.B - 0.43 * r - 1.2 * d),
        new BarShape("13", "One 180° bend", "A, B, C", "C", (s, d, r) => s.A + 0.57 * s.B + s.C - 1.6 * d),
        new BarShape("15", "One bend of an angle given", "A, C", "C", (s, d, r) => s.A + s.C),
        new BarShape("21", "Two 90° bends, a U", "A, B, C", "C", (s, d, r) => s.A + s.B + s.C - r - 2 * d),
        new BarShape("26", "Cranked", "A, B, C", "C", (s, d, r) => s.A + s.B + s.C),
        new BarShape("31", "Three 90° bends", "A, B, C, D", "D", (s, d, r) => s.A + s.B + s.C + s.D - 1.5 * r - 3 * d),
        new BarShape("41", "Four 90° bends", "A, B, C, D, E", "E", (s, d, r) => s.A + s.B + s.C + s.D + s.E - 2 * r - 4 * d),
        new BarShape("51", "Closed link, its ends hooked", "A, B, C", "C", (s, d, r) => 2 * (s.A + s.B + s.C) - 2.5 * r - 5 * d),
        new BarShape("77", "Helix, C turns of diameter A at pitch B", "A, B, C", "-", (s, d, r) =>
            s.B > s.A / 5 ? s.C * Math.Sqrt(Math.Pow(Math.PI * (s.A - d), 2) + s.B * s.B) : s.C * Math.PI * (s.A - d))
    }.ToDictionary(shape => shape.Code);

    // Bar size d: the least radius r it is bent round, the least end projection P beyond a bend, and the least hook of a link bent through
    // 90° to 150° - 10d past the bend - each rounded to 5 mm (BS 8666:2000/2005 Table 2).
    private static readonly IReadOnlyDictionary<int, (double Radius, double Projection, double Hook)> Least = new Dictionary<int, (double, double, double)>
    {
        [6] = (12, 110, 110), [8] = (16, 115, 115), [10] = (20, 120, 130), [12] = (24, 125, 155), [16] = (32, 140, 210),
        [20] = (70, 190, 290), [25] = (87, 235, 365), [32] = (112, 305, 465), [40] = (140, 380, 580), [50] = (175, 475, 725)
    };

    /// <summary>The radius a bar is bent round, mm, inside the bend: BS 8666's least; in the US half ACI 318-19 Table 25.3.1's inside diameter - 6db to #8, 8db to #11, 10db over.</summary>
    public static double Radius(double d, bool us = false) =>
        us ? (d <= 25.5 ? 3 : d <= 36 ? 4 : 5) * d
        : Least.TryGetValue((int)Math.Round(d), out var least) ? least.Radius : (d <= 16 ? 2 : 3.5) * d;

    /// <summary>The least leg beyond a bend, out to out, mm: BS 8666's end projection P; in the US the bend and a standard hook's 12db (ACI 318-19 Table 25.3.1).</summary>
    public static double EndProjection(double d, bool us = false) =>
        us ? Radius(d, true) + d + 12 * d
        : Least.TryGetValue((int)Math.Round(d), out var least) ? least.Projection : Radius(d) + 6 * d;

    /// <summary>A link's hook, out to out, mm: BS 8666's for a bend under 150°, 10d past it; in the US a 135° hook's 6db, 3 in at least (ACI 318-19 Table 25.3.2).</summary>
    public static double LinkHook(double d, bool us = false) =>
        us ? 2 * d + d + Math.Max(6 * d, 76.2)
        : Least.TryGetValue((int)Math.Round(d), out var least) ? least.Hook : Radius(d) + 11 * d;

    /// <summary>Why a leg is not bent: "a 54 mm leg is shorter than the 125 an H12 bar is bent to at least (BS 8666's end projection P)".</summary>
    public static string ShortLegSaid(double leg, double d, string size, bool us = false)
    {
        var an = size.Length > 0 && "FHLMNRSX".Contains(char.ToUpperInvariant(size[0])) ? "an" : "a";
        return $"a {leg:0} mm leg is shorter than the {EndProjection(d, us):0} {an} {size} bar is bent to at least ({(us ? "a standard hook's, ACI 318-19 Table 25.3.1" : "BS 8666's end projection P")})";
    }

    /// <summary>A bending dimension as a schedule gives it: to the nearest 5 mm.</summary>
    public static double Dimension(double mm) => Math.Round(mm / 5, MidpointRounding.AwayFromZero) * 5;

    /// <summary>A bar's length by its shape code's formula from its dimensions, mm, before it is rounded up; a link bent round a tie's radius in the US.</summary>
    public static double Length(string code, double d, BarDims dims, bool us = false) =>
        Codes.TryGetValue(code, out var shape) ? shape.Length(dims, d, us && code == "51" ? 2 * d : Radius(d, us)) : dims.A;

    /// <summary>
    /// A bar's centreline bent round its corners: each corner rounded at a radius about its centreline - the bend's inside radius and half
    /// the bar - in a few straight steps, so a bar drawn or swept along it bends as it is bent.
    /// </summary>
    public static IReadOnlyList<Point3D> Filleted(IReadOnlyList<Point3D> corners, double radius, int steps = 4)
    {
        if (corners.Count < 3 || radius <= 0) return corners;
        static (double X, double Y, double Z) Unit(double x, double y, double z)
        {
            var length = Math.Sqrt(x * x + y * y + z * z);
            return length < 1e-9 ? (0, 0, 0) : (x / length, y / length, z / length);
        }

        var path = new List<Point3D> { corners[0] };
        for (var i = 1; i + 1 < corners.Count; i++)
        {
            var (p, q, n) = (corners[i - 1], corners[i], corners[i + 1]);
            var u = Unit(q.X - p.X, q.Y - p.Y, q.Z - p.Z);
            var v = Unit(n.X - q.X, n.Y - q.Y, n.Z - q.Z);
            var cos = Math.Clamp(u.X * v.X + u.Y * v.Y + u.Z * v.Z, -1, 1);
            var turn = Math.Acos(cos);
            if (turn < 1e-6)
            {
                path.Add(q);
                continue;
            }

            // The arc from where it leaves the line in to where it meets the line out, about a centre off both by the radius.
            var reach = radius * Math.Tan(turn / 2);
            var w = Unit(v.X - u.X * cos, v.Y - u.Y * cos, v.Z - u.Z * cos);
            var start = new Point3D(q.X - u.X * reach, q.Y - u.Y * reach, q.Z - u.Z * reach);
            var centre = new Point3D(start.X + w.X * radius, start.Y + w.Y * radius, start.Z + w.Z * radius);
            for (var step = 0; step <= steps; step++)
            {
                var angle = turn * step / steps;
                var (c, s) = (Math.Cos(angle), Math.Sin(angle));
                path.Add(new Point3D(centre.X - w.X * radius * c + u.X * radius * s, centre.Y - w.Y * radius * c + u.Y * radius * s, centre.Z - w.Z * radius * c + u.Z * radius * s));
            }
        }

        path.Add(corners[^1]);
        return path;
    }

    /// <summary>A shape as a US bar list says it, in words; a BS 8666 code where it has none.</summary>
    public static string UsSaid(string code) => code switch
    {
        "00" => "Straight",
        "11" => "Hooked one end",
        "21" => "U, hooked both ends",
        "51" => "Closed tie",
        "99" => "Round tie",
        _ => code
    };
}

/// <summary>How a member's bars are bent, in its Properties.</summary>
public static class BarShapeParameters
{
    public static readonly ParameterDefinition TopBarEnds = new("Top Bar Ends", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition BottomBarEnds = new("Bottom Bar Ends", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition BarEnds = new("Bar Ends", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition Shapes = new("Bar Shapes", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Structural);

    /// <summary>A choice of how a member's bars end: straight, or bent as said - "Bent Down", "Bent Up", "Bent Down at Edges".</summary>
    public static ParameterValue Ends(ParameterDefinition definition, string bent, Func<BarEnds> get, Action<BarEnds> set) =>
        ParameterValue.BindChoice(definition, () => get() == Architecture.BarEnds.Bent ? bent : "Straight",
            v => set(v == bent ? Architecture.BarEnds.Bent : Architecture.BarEnds.Straight), new[] { "Straight", bent });
}
