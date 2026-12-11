using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A hole through an extrusion's outline: its corners as fractions of the solid's box, as the
/// outline's are, and how much each of its sides bows into an arc.
/// </summary>
public sealed class SketchLoop
{
    public List<Point2D> Points { get; set; } = new();

    /// <summary>Each side's bulge, from each corner to the next: see <see cref="SketchArcs"/>. Missing ones are straight.</summary>
    public List<double> Bulges { get; set; } = new();

    public SketchLoop Copy() => new() { Points = Points.ToList(), Bulges = Bulges.ToList() };
}

/// <summary>
/// Sides of a sketch bowed into arcs. Each side's arc is kept as its bulge: the tangent of a
/// quarter of the angle it turns through - 0 straight, 1 a half circle - plus bowing to the right
/// of the way the side runs, minus to the left; so a side's sagitta, how far its middle stands off
/// the straight, is its bulge times half its length. A bulge is applied in millimetres, so an arc
/// stays an arc whatever size its family is made.
/// </summary>
public static class SketchArcs
{
    /// <summary>Straight sides to a whole circle, as a round solid has.</summary>
    public const int SidesToACircle = 32;

    /// <summary>The most a side bows: past a half circle, to most of a whole one.</summary>
    public const double MostBulge = 4;

    /// <summary>A side's bulge: none for one with none given, or none that is a number.</summary>
    public static double BulgeOf(IReadOnlyList<double>? bulges, int side) =>
        bulges is not null && side >= 0 && side < bulges.Count && double.IsFinite(bulges[side]) ? Math.Clamp(bulges[side], -MostBulge, MostBulge) : 0;

    /// <summary>Whether any side bows.</summary>
    public static bool AnyArc(IReadOnlyList<double>? bulges) => bulges is not null && bulges.Any(bulge => double.IsFinite(bulge) && Math.Abs(bulge) > 1e-9);

    /// <summary>
    /// The corners with each side that bows made a run of short straight ones along its arc - an
    /// outline or a loop coming back to its first corner, or a path left open.
    /// </summary>
    public static List<Point2D> Expand(IReadOnlyList<Point2D> corners, IReadOnlyList<double>? bulges, bool closed)
    {
        var points = new List<Point2D>(corners.Count);
        if (!AnyArc(bulges))
        {
            points.AddRange(corners);
            return points;
        }

        var sides = closed ? corners.Count : corners.Count - 1;
        for (var i = 0; i < corners.Count; i++)
        {
            points.Add(corners[i]);
            if (i < sides) points.AddRange(Along(corners[i], corners[(i + 1) % corners.Count], BulgeOf(bulges, i)));
        }

        return points;
    }

    /// <summary>The points along a side's arc, not its ends: a corner for each 1/32 of a turn, two at least.</summary>
    public static IEnumerable<Point2D> Along(Point2D a, Point2D b, double bulge)
    {
        var chord = a.DistanceTo(b);
        if (chord < 1e-9 || Math.Abs(bulge) < 1e-9 || !double.IsFinite(bulge)) yield break;
        bulge = Math.Clamp(bulge, -MostBulge, MostBulge);

        var (centre, radius, sweep) = Circle(a, b, bulge);
        var steps = Math.Max(2, (int)Math.Ceiling(Math.Abs(sweep) / (2 * Math.PI / SidesToACircle) - 1e-9));
        var start = Math.Atan2(a.Y - centre.Y, a.X - centre.X);
        for (var i = 1; i < steps; i++)
        {
            var angle = start + sweep * i / steps;
            yield return new Point2D(centre.X + radius * Math.Cos(angle), centre.Y + radius * Math.Sin(angle));
        }
    }

    /// <summary>
    /// The circle a side's arc is part of: its centre, its radius, and the angle the arc turns
    /// through from the side's start to its end - anticlockwise plus.
    /// </summary>
    public static (Point2D Centre, double Radius, double Sweep) Circle(Point2D a, Point2D b, double bulge)
    {
        var chord = a.DistanceTo(b);
        var (dx, dy) = ((b.X - a.X) / chord, (b.Y - a.Y) / chord);
        var (rightX, rightY) = (dy, -dx);
        var half = chord / 2;
        var sagitta = bulge * half;

        // Its middle stands off the side's middle by the sagitta, to the right for a bulge more than nought.
        var radius = (half * half + sagitta * sagitta) / (2 * sagitta);
        var middle = new Point2D((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        var centre = new Point2D(middle.X + rightX * (sagitta - radius), middle.Y + rightY * (sagitta - radius));

        // Bowing right of the way it runs, it goes round its centre anticlockwise from start to end; left, clockwise.
        var turn = 4 * Math.Atan(Math.Abs(bulge));
        return (centre, Math.Abs(radius), bulge > 0 ? turn : -turn);
    }

    /// <summary>The middle of a side's arc - or of the side, for one straight.</summary>
    public static Point2D Middle(Point2D a, Point2D b, double bulge)
    {
        var chord = a.DistanceTo(b);
        var middle = new Point2D((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        if (chord < 1e-9) return middle;
        var sagitta = bulge * chord / 2;
        return new Point2D(middle.X + (b.Y - a.Y) / chord * sagitta, middle.Y - (b.X - a.X) / chord * sagitta);
    }

    /// <summary>The bulge that bows a side out through a point: by how far the point stands off it, right plus.</summary>
    public static double Through(Point2D a, Point2D b, Point2D point)
    {
        var chord = a.DistanceTo(b);
        if (chord < 1e-9) return 0;
        var right = ((point.X - a.X) * (b.Y - a.Y) - (point.Y - a.Y) * (b.X - a.X)) / chord;
        return Math.Clamp(2 * right / chord, -MostBulge, MostBulge);
    }

    /// <summary>How far a side's middle stands off the straight, mm: its bulge times half its length.</summary>
    public static double Sagitta(Point2D a, Point2D b, double bulge) => bulge * a.DistanceTo(b) / 2;

    /// <summary>The bulge of a side whose middle stands off the straight this far, mm, right plus.</summary>
    public static double FromSagitta(Point2D a, Point2D b, double sagitta)
    {
        var chord = a.DistanceTo(b);
        return chord < 1e-9 ? 0 : Math.Clamp(2 * sagitta / chord, -MostBulge, MostBulge);
    }

    /// <summary>
    /// Why a set of holes cannot go through an outline - one crossing itself, running outside
    /// the outline or over its edge, or two running into each other - or null where they can.
    /// </summary>
    public static string? HoleProblem(IReadOnlyList<Point2D> outline, IReadOnlyList<IReadOnlyList<Point2D>> holes)
    {
        for (var i = 0; i < holes.Count; i++)
        {
            var hole = holes[i];
            if (hole.Count < 3 || Polygon2D.Area(hole) < 1e-6) return $"Hole {i + 1} wants three corners or more, and an area.";
            if (FamilyShapes.Crosses(hole, closed: true)) return $"Hole {i + 1} crosses itself.";
            if (Meet(hole, outline) || hole.Any(point => !Polygon2D.Contains(outline, point))) return $"Hole {i + 1} runs outside the outline: a hole must be inside it, clear of its edge.";
            for (var j = 0; j < i; j++)
                if (Meet(hole, holes[j]) || Polygon2D.Contains(holes[j], hole[0]) || Polygon2D.Contains(hole, holes[j][0]))
                    return $"Holes {j + 1} and {i + 1} run into each other: each must be clear of the others.";
        }

        return null;
    }

    /// <summary>Whether any side of one loop meets any side of another.</summary>
    private static bool Meet(IReadOnlyList<Point2D> a, IReadOnlyList<Point2D> b)
    {
        for (var i = 0; i < a.Count; i++)
        for (var j = 0; j < b.Count; j++)
            if (Segments.Touch(a[i], a[(i + 1) % a.Count], b[j], b[(j + 1) % b.Count])) return true;
        return false;
    }

    private static class Segments
    {
        private static double Turn(Point2D o, Point2D p, Point2D q) => (p.X - o.X) * (q.Y - o.Y) - (p.Y - o.Y) * (q.X - o.X);

        /// <summary>Whether two sides cross or touch - the end of one on the other counting.</summary>
        public static bool Touch(Point2D a, Point2D b, Point2D c, Point2D d)
        {
            var (d1, d2, d3, d4) = (Turn(c, d, a), Turn(c, d, b), Turn(a, b, c), Turn(a, b, d));
            if (((d1 > 1e-9 && d2 < -1e-9) || (d1 < -1e-9 && d2 > 1e-9)) && ((d3 > 1e-9 && d4 < -1e-9) || (d3 < -1e-9 && d4 > 1e-9))) return true;
            return (Math.Abs(d1) <= 1e-9 && On(c, d, a)) || (Math.Abs(d2) <= 1e-9 && On(c, d, b)) ||
                   (Math.Abs(d3) <= 1e-9 && On(a, b, c)) || (Math.Abs(d4) <= 1e-9 && On(a, b, d));
        }

        private static bool On(Point2D p, Point2D q, Point2D r) =>
            Math.Min(p.X, q.X) - 1e-9 <= r.X && r.X <= Math.Max(p.X, q.X) + 1e-9 && Math.Min(p.Y, q.Y) - 1e-9 <= r.Y && r.Y <= Math.Max(p.Y, q.Y) + 1e-9;
    }
}
