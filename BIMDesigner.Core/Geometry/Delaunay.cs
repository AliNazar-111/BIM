namespace BIMDesigner.Core.Geometry;

/// <summary>
/// A Delaunay triangulation of points in plan (Bowyer-Watson): triangles none of whose
/// circumcircles holds another point - the fattest triangles the points allow, as a ground
/// surface is drawn between its spot levels. Points closer than a millimetre count once.
/// Each triangle's circle is filed in a grid over the points, so a point added is tested
/// against the triangles about it, not every one there is; and where points stand on one
/// circle - a round bed's outline - and rounding takes in triangles the point cannot see
/// across, those are left standing, so no triangle is laid over another (round 263).
/// </summary>
public static class Delaunay
{
    /// <summary>A circle filed over more of the grid's cells than this is tested against every point.</summary>
    private const int MostCells = 400;

    public static IReadOnlyList<(int A, int B, int C)> Triangulate(IReadOnlyList<Point2D> points)
    {
        var count = points.Count;
        if (count < 3) return Array.Empty<(int, int, int)>();

        // A triangle round them all, far out, whose corners are taken away at the end.
        var (minX, minY) = (points.Min(point => point.X), points.Min(point => point.Y));
        var (maxX, maxY) = (points.Max(point => point.X), points.Max(point => point.Y));
        var size = Math.Max(maxX - minX, maxY - minY) * 20 + 1;
        var (midX, midY) = ((minX + maxX) / 2, (minY + maxY) / 2);
        var all = points.ToList();
        all.Add(new Point2D(midX - size, midY - size));
        all.Add(new Point2D(midX + size, midY - size));
        all.Add(new Point2D(midX, midY + size));

        // The grid: about four points to a cell.
        var (width, height) = (maxX - minX, maxY - minY);
        var cell = Math.Max(Math.Max(Math.Sqrt(Math.Max(width * height, 1) / count) * 2, Math.Max(width, height) / 1024), 1);
        var (across, up) = ((int)(width / cell) + 1, (int)(height / cell) + 1);
        var cells = new List<int>?[across * up];
        var everywhere = new List<int>();

        // Every triangle made, in the order it was made; whether it is still there.
        var made = new List<(int A, int B, int C)>();
        var standing = new List<bool>();

        void Add((int A, int B, int C) triangle)
        {
            var index = made.Count;
            made.Add(triangle);
            standing.Add(true);

            // Its circle, a little wider than it is - near enough for a point on it to be tested.
            var (a, b, c) = (all[triangle.A], all[triangle.B], all[triangle.C]);
            var (bx, by, cx, cy) = (b.X - a.X, b.Y - a.Y, c.X - a.X, c.Y - a.Y);
            var d = 2 * (bx * cy - by * cx);
            var (ux, uy) = ((cy * (bx * bx + by * by) - by * (cx * cx + cy * cy)) / d, (bx * (cx * cx + cy * cy) - cx * (bx * bx + by * by)) / d);
            var radius = Math.Sqrt(ux * ux + uy * uy);
            var reach = radius + 1 + radius * 1e-3;
            var (x, y) = (a.X + ux, a.Y + uy);
            if (!double.IsFinite(reach) || !double.IsFinite(x) || !double.IsFinite(y) || reach > size)
            {
                everywhere.Add(index);
                return;
            }

            var (fromX, toX) = (Math.Max(0, Column(x - reach)), Math.Min(across - 1, Column(x + reach)));
            var (fromY, toY) = (Math.Max(0, Row(y - reach)), Math.Min(up - 1, Row(y + reach)));
            if (fromX > toX || fromY > toY) return;
            if ((long)(toX - fromX + 1) * (toY - fromY + 1) > MostCells)
            {
                everywhere.Add(index);
                return;
            }

            for (var i = fromX; i <= toX; i++)
                for (var j = fromY; j <= toY; j++)
                    (cells[i + j * across] ??= new List<int>()).Add(index);
        }

        int Column(double x) => (int)Math.Clamp(Math.Floor((x - minX) / cell), -1, across);
        int Row(double y) => (int)Math.Clamp(Math.Floor((y - minY) / cell), -1, up);

        // The points kept, filed by the millimetre, so one within a millimetre of another is found at once.
        var kept = new Dictionary<(long, long), List<Point2D>>();
        bool Repeated(Point2D point)
        {
            var (x, y) = ((long)Math.Floor(point.X), (long)Math.Floor(point.Y));
            for (var i = x - 1; i <= x + 1; i++)
                for (var j = y - 1; j <= y + 1; j++)
                    if (kept.TryGetValue((i, j), out var near) && near.Any(other => other.DistanceTo(point) < 1))
                        return true;
            return false;
        }

        Add((count, count + 1, count + 2));
        var bad = new List<int>();
        for (var i = 0; i < count; i++)
        {
            var point = all[i];
            if (!double.IsFinite(point.X) || !double.IsFinite(point.Y) || Repeated(point)) continue;
            var key = ((long)Math.Floor(point.X), (long)Math.Floor(point.Y));
            if (!kept.TryGetValue(key, out var here)) kept[key] = here = new List<Point2D>();
            here.Add(point);

            // The triangles whose circumcircle holds the point, taken out, in the order they were made; the hole's edges joined to it.
            bad.Clear();
            var near = cells[Math.Clamp(Column(point.X), 0, across - 1) + Math.Clamp(Row(point.Y), 0, up - 1) * across];
            foreach (var list in near is null ? new[] { everywhere } : new[] { everywhere, near })
            {
                list.RemoveAll(index => !standing[index]);
                foreach (var index in list)
                {
                    var triangle = made[index];
                    if (InCircle(all[triangle.A], all[triangle.B], all[triangle.C], point)) bad.Add(index);
                }
            }

            bad.Sort();
            var edges = Hole(bad);
            if (!Seen(edges, point))
            {
                // Points on one circle, the test thrown either way by rounding: only the triangles the point can see into, from the one it is in.
                var holding = new HashSet<int>(bad.Concat(near ?? new List<int>()).Concat(everywhere).Where(index => standing[index] && Holds(made[index], point)));
                if (holding.Count == 0) continue;
                bad = bad.Union(holding).ToList();
                bad.Sort();
                edges = Hole(bad);
                while (!Seen(edges, point))
                {
                    var unseen = edges.First(edge => edge.Value.Times == 1 && !Sees(edge.Value.From, edge.Value.To, point)).Value.Triangle;
                    if (holding.Contains(unseen)) break;
                    bad.Remove(unseen);
                    edges = Hole(bad);
                }
            }

            foreach (var index in bad) standing[index] = false;
            foreach (var ((from, to), (times, _, _, _)) in edges)
            {
                if (times != 1) continue;
                Add(Anticlockwise(all, from, to, i));
            }
        }

        // The edges round the triangles taken out - those only one of them has - each the way round its triangle goes, so the hole is on its left.
        Dictionary<(int, int), (int Times, int From, int To, int Triangle)> Hole(List<int> taken)
        {
            var edges = new Dictionary<(int, int), (int Times, int From, int To, int Triangle)>();
            foreach (var index in taken)
            {
                var (a, b, c) = made[index];
                foreach (var (from, to) in new[] { (a, b), (b, c), (c, a) })
                {
                    var edge = from < to ? (from, to) : (to, from);
                    edges[edge] = edges.TryGetValue(edge, out var seen) ? (seen.Times + 1, seen.From, seen.To, seen.Triangle) : (1, from, to, index);
                }
            }

            return edges;
        }

        // Whether the point sees every edge round the hole from inside it: the triangles it makes with them lie side by side, none over another.
        bool Seen(Dictionary<(int, int), (int Times, int From, int To, int Triangle)> edges, Point2D point) =>
            edges.Values.All(edge => edge.Times != 1 || Sees(edge.From, edge.To, point));
        bool Sees(int from, int to, Point2D point) => Cross(all[from], all[to], point) >= -1e-6 * all[from].DistanceTo(all[to]);
        bool Holds((int A, int B, int C) triangle, Point2D point) =>
            Sees(triangle.A, triangle.B, point) && Sees(triangle.B, triangle.C, point) && Sees(triangle.C, triangle.A, point);

        return Enumerable.Range(0, made.Count).Where(index => standing[index]).Select(index => made[index])
            .Where(triangle => triangle.A < count && triangle.B < count && triangle.C < count
                               && Math.Abs(Cross(all[triangle.A], all[triangle.B], all[triangle.C])) > 1e-6).ToList();
    }

    private static (int, int, int) Anticlockwise(IReadOnlyList<Point2D> points, int a, int b, int c) =>
        Cross(points[a], points[b], points[c]) >= 0 ? (a, b, c) : (a, c, b);

    private static double Cross(Point2D a, Point2D b, Point2D c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    /// <summary>Whether a point is inside the circle through a triangle's corners.</summary>
    private static bool InCircle(Point2D a, Point2D b, Point2D c, Point2D p)
    {
        if (Cross(a, b, c) < 0) (b, c) = (c, b);
        var (ax, ay, bx, by, cx, cy) = (a.X - p.X, a.Y - p.Y, b.X - p.X, b.Y - p.Y, c.X - p.X, c.Y - p.Y);
        var determinant = (ax * ax + ay * ay) * (bx * cy - cx * by) - (bx * bx + by * by) * (ax * cy - cx * ay) + (cx * cx + cy * cy) * (ax * by - bx * ay);
        return determinant > 1e-9;
    }
}
