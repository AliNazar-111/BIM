namespace BIMDesigner.Core.Geometry;

/// <summary>
/// A closed solid of triangles, wound anticlockwise seen from outside: what is cut and what cuts.
/// </summary>
public sealed record TriangleSolid(IReadOnlyList<Point3D> Positions, IReadOnlyList<int> Triangles)
{
    public bool IsEmpty => Triangles.Count < 3;

    /// <summary>How much it holds, mm³: by the divergence theorem, each triangle's tetrahedron to the origin.</summary>
    public double Volume
    {
        get
        {
            var volume = 0.0;
            for (var t = 0; t + 2 < Triangles.Count; t += 3)
            {
                var (a, b, c) = (Positions[Triangles[t]], Positions[Triangles[t + 1]], Positions[Triangles[t + 2]]);
                volume += a.X * (b.Y * c.Z - b.Z * c.Y) - a.Y * (b.X * c.Z - b.Z * c.X) + a.Z * (b.X * c.Y - b.Y * c.X);
            }

            return volume / 6;
        }
    }

    /// <summary>The box it fills; none when it has no corners.</summary>
    public (Point3D Min, Point3D Max)? Bounds => Positions.Count == 0
        ? null
        : (new Point3D(Positions.Min(p => p.X), Positions.Min(p => p.Y), Positions.Min(p => p.Z)),
           new Point3D(Positions.Max(p => p.X), Positions.Max(p => p.Y), Positions.Max(p => p.Z)));

    /// <summary>Triangles given one by one, each its own three corners, as a mesh builds them: corners that are the same made one.</summary>
    public static TriangleSolid Of(IReadOnlyList<Point3D> positions, IReadOnlyList<int> triangles) => SolidBoolean.Welded(positions, triangles);
}

/// <summary>
/// One solid with others taken out of it: a family's void cutting a hole through a table top or
/// a notch out of a leg. By binary space partitioning - each solid's faces sorted into a tree by
/// the planes they lie in, each tree used to clip away what of the other is inside it - the way
/// Thibault and Naylor set out (1987) and Evan Wallace's csg.js made plain. The faces left are
/// then joined where one stops partway along another's side, so that every edge is shared by
/// exactly the two faces either side of it, and made triangles again.
/// </summary>
public static class SolidBoolean
{
    /// <summary>How near a plane a corner is to count as on it, mm.</summary>
    private const double OnPlane = 1e-4;

    /// <summary>How near two corners are to be one, mm.</summary>
    private const double Same = 1e-3;

    /// <summary>
    /// <paramref name="solid"/> with each of <paramref name="cutters"/> taken out of it. Cutters
    /// that do not reach it are passed by; one that takes it all leaves nothing.
    /// </summary>
    public static TriangleSolid Subtract(TriangleSolid solid, IEnumerable<TriangleSolid> cutters)
    {
        var polygons = PolygonsOf(solid);
        var cut = false;
        foreach (var cutter in cutters)
        {
            if (polygons.Count == 0) break;
            if (!Overlap(Bounds(polygons), cutter.Bounds)) continue;

            var against = PolygonsOf(cutter);
            if (against.Count == 0) continue;

            var a = new Node(polygons);
            var b = new Node(against);
            a.Invert();
            a.ClipTo(b);
            b.ClipTo(a);
            b.Invert();
            b.ClipTo(a);
            b.Invert();
            a.Build(b.All());
            a.Invert();
            polygons = a.All();
            cut = true;
        }

        return cut ? Triangulated(polygons) : solid;
    }

    // ---- the faces --------------------------------------------------------------

    private readonly record struct Plane(double X, double Y, double Z, double W)
    {
        /// <summary>The plane of a flat polygon, facing the way it winds anticlockwise: by Newell's method, sound for any number of corners.</summary>
        public static Plane? Of(IReadOnlyList<Point3D> points)
        {
            double x = 0, y = 0, z = 0;
            for (var i = 0; i < points.Count; i++)
            {
                var (p, q) = (points[i], points[(i + 1) % points.Count]);
                x += (p.Y - q.Y) * (p.Z + q.Z);
                y += (p.Z - q.Z) * (p.X + q.X);
                z += (p.X - q.X) * (p.Y + q.Y);
            }

            var length = Math.Sqrt(x * x + y * y + z * z);
            if (length < 1e-12) return null;
            (x, y, z) = (x / length, y / length, z / length);
            var (cx, cy, cz) = (points.Average(p => p.X), points.Average(p => p.Y), points.Average(p => p.Z));
            return new Plane(x, y, z, x * cx + y * cy + z * cz);
        }

        public Plane Flipped => new(-X, -Y, -Z, -W);

        public double Distance(Point3D point) => X * point.X + Y * point.Y + Z * point.Z - W;

        public double Facing(Plane other) => X * other.X + Y * other.Y + Z * other.Z;
    }

    private sealed class Polygon
    {
        public Polygon(Point3D[] points, Plane plane)
        {
            Points = points;
            Plane = plane;
        }

        public Point3D[] Points { get; }

        public Plane Plane { get; }

        public Polygon Flipped() => new(Points.Reverse().ToArray(), Plane.Flipped);
    }

    private static List<Polygon> PolygonsOf(TriangleSolid solid)
    {
        var polygons = new List<Polygon>(solid.Triangles.Count / 3);
        for (var t = 0; t + 2 < solid.Triangles.Count; t += 3)
        {
            var points = new[] { solid.Positions[solid.Triangles[t]], solid.Positions[solid.Triangles[t + 1]], solid.Positions[solid.Triangles[t + 2]] };
            if (Plane.Of(points) is { } plane) polygons.Add(new Polygon(points, plane));
        }

        return polygons;
    }

    private static (Point3D Min, Point3D Max)? Bounds(List<Polygon> polygons)
    {
        if (polygons.Count == 0) return null;
        var all = polygons.SelectMany(polygon => polygon.Points).ToList();
        return (new Point3D(all.Min(p => p.X), all.Min(p => p.Y), all.Min(p => p.Z)), new Point3D(all.Max(p => p.X), all.Max(p => p.Y), all.Max(p => p.Z)));
    }

    private static bool Overlap((Point3D Min, Point3D Max)? a, (Point3D Min, Point3D Max)? b) =>
        a is { } p && b is { } q &&
        p.Min.X <= q.Max.X + OnPlane && q.Min.X <= p.Max.X + OnPlane &&
        p.Min.Y <= q.Max.Y + OnPlane && q.Min.Y <= p.Max.Y + OnPlane &&
        p.Min.Z <= q.Max.Z + OnPlane && q.Min.Z <= p.Max.Z + OnPlane;

    /// <summary>
    /// A polygon sorted by a plane: into the lists of those lying in it facing its way or the
    /// other, or wholly in front of it or behind it - or cut in two by it, a piece to each side.
    /// </summary>
    private static void Split(Plane plane, Polygon polygon, List<Polygon> coplanarFront, List<Polygon> coplanarBack, List<Polygon> front, List<Polygon> back)
    {
        const int Coplanar = 0, Front = 1, Back = 2, Spanning = 3;

        var points = polygon.Points;
        var kinds = new int[points.Length];
        var kind = Coplanar;
        for (var i = 0; i < points.Length; i++)
        {
            var distance = plane.Distance(points[i]);
            kinds[i] = distance < -OnPlane ? Back : distance > OnPlane ? Front : Coplanar;
            kind |= kinds[i];
        }

        switch (kind)
        {
            case Coplanar:
                (plane.Facing(polygon.Plane) > 0 ? coplanarFront : coplanarBack).Add(polygon);
                return;
            case Front:
                front.Add(polygon);
                return;
            case Back:
                back.Add(polygon);
                return;
        }

        var ahead = new List<Point3D>(points.Length + 1);
        var behind = new List<Point3D>(points.Length + 1);
        for (var i = 0; i < points.Length; i++)
        {
            var j = (i + 1) % points.Length;
            var (ki, kj) = (kinds[i], kinds[j]);
            var (pi, pj) = (points[i], points[j]);
            if (ki != Back) ahead.Add(pi);
            if (ki != Front) behind.Add(pi);
            if ((ki | kj) != Spanning) continue;

            var t = -plane.Distance(pi) / (plane.Distance(pj) - plane.Distance(pi));
            var cut = new Point3D(pi.X + (pj.X - pi.X) * t, pi.Y + (pj.Y - pi.Y) * t, pi.Z + (pj.Z - pi.Z) * t);
            ahead.Add(cut);
            behind.Add(cut);
        }

        if (ahead.Count >= 3) front.Add(new Polygon(ahead.ToArray(), polygon.Plane));
        if (behind.Count >= 3) back.Add(new Polygon(behind.ToArray(), polygon.Plane));
    }

    /// <summary>
    /// A tree of a solid's faces by their planes: each node's plane, the faces lying in it, and
    /// a branch for what is in front of it and one for what is behind. Walked with stacks of
    /// its own rather than by recursion, so a solid of many faces cannot run the stack out.
    /// </summary>
    private sealed class Node
    {
        private Plane? _plane;
        private Node? _front;
        private Node? _back;
        private List<Polygon> _polygons = new();

        public Node()
        {
        }

        public Node(List<Polygon> polygons) => Build(polygons);

        private IEnumerable<Node> Nodes()
        {
            var stack = new Stack<Node>();
            stack.Push(this);
            while (stack.Count > 0)
            {
                var node = stack.Pop();
                yield return node;
                if (node._front is { } front) stack.Push(front);
                if (node._back is { } back) stack.Push(back);
            }
        }

        /// <summary>Inside out: every face turned to face the other way, and front and behind swapped.</summary>
        public void Invert()
        {
            foreach (var node in Nodes().ToList())
            {
                node._polygons = node._polygons.Select(polygon => polygon.Flipped()).ToList();
                node._plane = node._plane?.Flipped;
                (node._front, node._back) = (node._back, node._front);
            }
        }

        /// <summary>What of these faces is outside this solid: the rest, inside it, clipped away.</summary>
        public List<Polygon> Clip(List<Polygon> polygons)
        {
            var kept = new List<Polygon>();
            var stack = new Stack<(Node Node, List<Polygon> Polygons)>();
            stack.Push((this, polygons));
            while (stack.Count > 0)
            {
                var (node, list) = stack.Pop();
                if (node._plane is not { } plane)
                {
                    kept.AddRange(list);
                    continue;
                }

                var front = new List<Polygon>();
                var back = new List<Polygon>();
                foreach (var polygon in list) Split(plane, polygon, front, back, front, back);

                if (node._front is { } ahead) stack.Push((ahead, front));
                else kept.AddRange(front);

                // Behind the last plane on a branch is inside the solid: gone.
                if (node._back is { } behind) stack.Push((behind, back));
            }

            return kept;
        }

        /// <summary>This tree's faces with what of them is inside another solid clipped away.</summary>
        public void ClipTo(Node other)
        {
            foreach (var node in Nodes().ToList()) node._polygons = other.Clip(node._polygons);
        }

        public List<Polygon> All() => Nodes().SelectMany(node => node._polygons).ToList();

        /// <summary>Faces sorted into the tree: the first one's plane a node's, the rest in front of it, behind it, or in it.</summary>
        public void Build(List<Polygon> polygons)
        {
            var stack = new Stack<(Node Node, List<Polygon> Polygons)>();
            stack.Push((this, polygons));
            while (stack.Count > 0)
            {
                var (node, list) = stack.Pop();
                if (list.Count == 0) continue;

                node._plane ??= list[0].Plane;
                var plane = node._plane.Value;
                var front = new List<Polygon>();
                var back = new List<Polygon>();
                foreach (var polygon in list) Split(plane, polygon, node._polygons, node._polygons, front, back);

                if (front.Count > 0) stack.Push((node._front ??= new Node(), front));
                if (back.Count > 0) stack.Push((node._back ??= new Node(), back));
            }
        }
    }

    // ---- back to triangles ----------------------------------------------------------

    /// <summary>
    /// Triangles given one by one made a mesh whose corners are shared: corners nearer than a
    /// thousandth of a millimetre made one, and triangles left with no area dropped.
    /// </summary>
    internal static TriangleSolid Welded(IReadOnlyList<Point3D> positions, IReadOnlyList<int> triangles)
    {
        var (points, index) = (new List<Point3D>(), new Dictionary<(long, long, long), int>());
        int Corner(Point3D p)
        {
            var key = ((long)Math.Round(p.X / Same), (long)Math.Round(p.Y / Same), (long)Math.Round(p.Z / Same));
            if (index.TryGetValue(key, out var at)) return at;
            index[key] = points.Count;
            points.Add(p);
            return points.Count - 1;
        }

        var kept = new List<int>(triangles.Count);
        for (var t = 0; t + 2 < triangles.Count; t += 3)
        {
            var (a, b, c) = (Corner(positions[triangles[t]]), Corner(positions[triangles[t + 1]]), Corner(positions[triangles[t + 2]]));
            if (a == b || b == c || a == c) continue;
            kept.Add(a);
            kept.Add(b);
            kept.Add(c);
        }

        return new TriangleSolid(points, kept);
    }

    /// <summary>
    /// The faces left made triangles: their corners shared, each face given the corners of its
    /// neighbours that lie along its sides - where a cut stopped partway along a side, the face
    /// beside it was cut there and it was not - then cut into triangles with no slivers of nothing.
    /// </summary>
    private static TriangleSolid Triangulated(List<Polygon> polygons)
    {
        var (points, index) = (new List<Point3D>(), new Dictionary<(long, long, long), int>());
        int Corner(Point3D p)
        {
            var key = ((long)Math.Round(p.X / Same), (long)Math.Round(p.Y / Same), (long)Math.Round(p.Z / Same));
            if (index.TryGetValue(key, out var at)) return at;
            index[key] = points.Count;
            points.Add(p);
            return points.Count - 1;
        }

        var faces = new List<(List<int> Ring, Plane Plane)>();
        foreach (var polygon in polygons)
        {
            var ring = new List<int>(polygon.Points.Length);
            foreach (var point in polygon.Points)
            {
                var corner = Corner(point);
                if (ring.Count == 0 || ring[^1] != corner) ring.Add(corner);
            }

            if (ring.Count > 1 && ring[0] == ring[^1]) ring.RemoveAt(ring.Count - 1);
            if (ring.Count >= 3) faces.Add((ring, polygon.Plane));
        }

        // Each side given the corners lying along it, in order.
        var triangles = new List<int>();
        foreach (var (ring, plane) in faces)
        {
            var full = new List<int>(ring.Count * 2);
            for (var i = 0; i < ring.Count; i++)
            {
                var (from, to) = (points[ring[i]], points[ring[(i + 1) % ring.Count]]);
                full.Add(ring[i]);

                var (dx, dy, dz) = (to.X - from.X, to.Y - from.Y, to.Z - from.Z);
                var squared = dx * dx + dy * dy + dz * dz;
                if (squared < Same * Same) continue;
                var (minX, maxX) = (Math.Min(from.X, to.X) - Same, Math.Max(from.X, to.X) + Same);
                var (minY, maxY) = (Math.Min(from.Y, to.Y) - Same, Math.Max(from.Y, to.Y) + Same);
                var (minZ, maxZ) = (Math.Min(from.Z, to.Z) - Same, Math.Max(from.Z, to.Z) + Same);

                List<(double Along, int Corner)>? between = null;
                for (var k = 0; k < points.Count; k++)
                {
                    var p = points[k];
                    if (p.X < minX || p.X > maxX || p.Y < minY || p.Y > maxY || p.Z < minZ || p.Z > maxZ) continue;
                    if (k == ring[i] || k == ring[(i + 1) % ring.Count]) continue;

                    var along = ((p.X - from.X) * dx + (p.Y - from.Y) * dy + (p.Z - from.Z) * dz) / squared;
                    if (along <= 1e-9 || along >= 1 - 1e-9) continue;
                    var (ox, oy, oz) = (from.X + dx * along - p.X, from.Y + dy * along - p.Y, from.Z + dz * along - p.Z);
                    if (ox * ox + oy * oy + oz * oz > Same * Same) continue;
                    (between ??= new List<(double, int)>()).Add((along, k));
                }

                if (between is not null) full.AddRange(between.OrderBy(entry => entry.Along).Select(entry => entry.Corner));
            }

            AddFace(points, full, plane, triangles);
        }

        return new TriangleSolid(points, triangles);
    }

    /// <summary>
    /// A flat face cut into triangles facing its way. The faces a cut leaves are convex, but with
    /// corners in a straight line along their sides - where a neighbour was cut and they were
    /// not - so each triangle is clipped off at a corner that turns, and never where the line it
    /// leaves across the rest would run through another corner: every side of the face is then a
    /// side of exactly one triangle, as its neighbour's matching side is of one of its own.
    /// </summary>
    private static void AddFace(List<Point3D> points, List<int> ring, Plane plane, List<int> triangles)
    {
        var left = ring.ToList();

        double Turn(int a, int b, int c)
        {
            var (p, q, r) = (points[a], points[b], points[c]);
            var (ux, uy, uz) = (q.X - p.X, q.Y - p.Y, q.Z - p.Z);
            var (vx, vy, vz) = (r.X - q.X, r.Y - q.Y, r.Z - q.Z);
            var turn = (uy * vz - uz * vy) * plane.X + (uz * vx - ux * vz) * plane.Y + (ux * vy - uy * vx) * plane.Z;
            var lengths = Math.Sqrt((ux * ux + uy * uy + uz * uz) * (vx * vx + vy * vy + vz * vz));
            return lengths < 1e-18 ? 0 : turn / lengths;
        }

        bool OnLine(int a, int b, int k)
        {
            var (p, q, r) = (points[a], points[b], points[k]);
            var (dx, dy, dz) = (q.X - p.X, q.Y - p.Y, q.Z - p.Z);
            var squared = dx * dx + dy * dy + dz * dz;
            if (squared < 1e-18) return false;
            var along = ((r.X - p.X) * dx + (r.Y - p.Y) * dy + (r.Z - p.Z) * dz) / squared;
            if (along <= 1e-9 || along >= 1 - 1e-9) return false;
            var (ox, oy, oz) = (p.X + dx * along - r.X, p.Y + dy * along - r.Y, p.Z + dz * along - r.Z);
            return ox * ox + oy * oy + oz * oz <= Same * Same;
        }

        while (left.Count > 3)
        {
            var clipped = false;
            for (var i = 0; i < left.Count && !clipped; i++)
            {
                var (a, b, c) = (left[(i + left.Count - 1) % left.Count], left[i], left[(i + 1) % left.Count]);
                if (Turn(a, b, c) <= 1e-7) continue;
                if (left.Any(k => k != a && k != b && k != c && OnLine(a, c, k))) continue;

                triangles.AddRange(new[] { a, b, c });
                left.RemoveAt(i);
                clipped = true;
            }

            // Nothing turns cleanly: what is left has no area to speak of, and is fanned as it is.
            if (!clipped) break;
        }

        for (var i = 1; i + 1 < left.Count; i++)
            if (Turn(left[0], left[i], left[i + 1]) is var turn && Math.Abs(turn) > 1e-12)
                triangles.AddRange(new[] { left[0], left[i], left[i + 1] });
    }
}
