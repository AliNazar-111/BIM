using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>One void of a component cutting what the component is fixed to: the component, and the solid it cuts away, in the model's millimetres.</summary>
public sealed record HostCut(Component Component, TriangleSolid Solid);

/// <summary>
/// What a family's voids cut out of the wall, floor or ceiling a component of it is fixed to - a
/// cabinet's recess into the wall behind it, a duct's hole through it, a downlight's through the
/// ceiling - as a face-based family's voids cut its host in Revit.
///
/// Like a wall's openings, nothing of it is kept on the host: it is worked out from the components
/// fixed to it each time the host is drawn, so a cabinet moved along the wall takes its recess with
/// it, and one deleted leaves the wall whole. The host is built as ever, a block at a time, and each
/// block a void reaches has the void taken out of it as a solid; the plan and sections take out
/// where their plane cuts the void.
/// </summary>
public static class HostCuts
{
    /// <summary>The voids cutting a wall, floor or ceiling, in the model's millimetres; none for one nothing fixed to it cuts.</summary>
    public static IReadOnlyList<HostCut> Of(BimDocument document, Guid host)
    {
        if (host == Guid.Empty) return Array.Empty<HostCut>();
        if (ModelCache.Of(document) is { } cache)
            return cache.Keep("host cuts", document, null, null, () => ByHost(document, null)).TryGetValue(host, out var kept) ? kept : Array.Empty<HostCut>();

        return ByHost(document, host).TryGetValue(host, out var found) ? found : Array.Empty<HostCut>();
    }

    /// <summary>Whether a component's voids cut what it is fixed to - one fixed to something, of a family of your own with a void not kept to its own solids.</summary>
    public static bool Cuts(BimDocument document, Component component) =>
        component.HostId != Guid.Empty &&
        document.FindType<ComponentType>(component.TypeId) is { Form: ComponentForm.Custom } type &&
        type.Solids.Any(solid => solid.IsVoid && solid.Cuts != VoidCuts.OwnSolids);

    private static Dictionary<Guid, List<HostCut>> ByHost(BimDocument document, Guid? only)
    {
        var found = new Dictionary<Guid, List<HostCut>>();
        foreach (var component in document.All<Component>())
        {
            if (only is { } host && component.HostId != host) continue;
            if (!Cuts(document, component)) continue;
            // A wall or a floor or ceiling: a roof is built by faces and a curtain wall by its panels, neither cut so.
            if (document.Find<Element>(component.HostId) is not { } fixedTo || fixedTo is not (Wall or Slab) || fixedTo is Roof) continue;
            if (fixedTo is Wall wall && CurtainLayout.Of(document, wall) is not null) continue;

            var type = document.FindType<ComponentType>(component.TypeId)!;
            var shape = FamilyShapes.Of(type, component);
            if (shape.Voids.Count == 0) continue;

            var frame = ComponentModel.FrameOf(component, ComponentHosting.BaseElevation(document, component, type));
            if (!found.TryGetValue(component.HostId, out var cuts)) found[component.HostId] = cuts = new List<HostCut>();
            foreach (var solid in shape.Voids)
                cuts.Add(new HostCut(component, Placed(solid, frame)));
        }

        return found;
    }

    /// <summary>A void in the family's frame put where its component stands - wound the other way round for a mirrored one, so it still faces out.</summary>
    private static TriangleSolid Placed(TriangleSolid solid, ComponentModel.Frame frame)
    {
        var positions = solid.Positions.Select(p => Point3D.On(frame.Plan(p.X, p.Y), frame.Base + p.Z)).ToList();
        if (!frame.Mirrored) return new TriangleSolid(positions, solid.Triangles);

        var turned = new int[solid.Triangles.Count];
        for (var t = 0; t + 2 < turned.Length; t += 3)
            (turned[t], turned[t + 1], turned[t + 2]) = (solid.Triangles[t], solid.Triangles[t + 2], solid.Triangles[t + 1]);
        return new TriangleSolid(positions, turned);
    }

    // ---- the host's solid -----------------------------------------------------------

    [ThreadStatic] private static double _taken;
    [ThreadStatic] private static bool _counting;

    /// <summary>
    /// One block of a host's solid - a stretch of a wall's layer, a piece of a floor - built into its
    /// mesh with whatever of the voids reaches it taken out. One no void reaches is built as it
    /// always was; one the cut goes wrong for is built whole, as a family's own solid is.
    /// </summary>
    public static void Build(Mesh3D mesh, IReadOnlyList<HostCut> cuts, Action<Mesh3D> build)
    {
        if (cuts.Count == 0)
        {
            build(mesh);
            return;
        }

        var block = new Mesh3D(mesh.ElementId, mesh.LevelId, mesh.Kind, mesh.Colour, mesh.Description);
        build(block);
        if (block.Bounds() is not { } bounds) return;

        var cutters = cuts.Select(cut => cut.Solid).Where(solid => Overlap(bounds, solid.Bounds)).ToList();
        if (cutters.Count == 0)
        {
            mesh.Append(block);
            return;
        }

        var whole = TriangleSolid.Of(block.Positions, block.Indices);
        var cut = SolidBoolean.Subtract(whole, cutters);
        var (before, after) = (whole.Volume, cut.Volume);
        if (before <= 0 || after < -1 || after > before + Math.Max(1, before * 1e-3))
        {
            mesh.Append(block);
            return;
        }

        if (_counting) _taken += before - Math.Max(0, after);
        if (cut.IsEmpty || after < 1e-3) return;

        var points = cut.Positions;
        for (var t = 0; t + 2 < cut.Triangles.Count; t += 3)
            mesh.AddTriangle(points[cut.Triangles[t]], points[cut.Triangles[t + 1]], points[cut.Triangles[t + 2]]);

        var creases = ComponentMeshes.Creases(points, cut.Triangles);
        var lines = new List<(Point3D From, Point3D To)>();
        for (var e = 0; e + 1 < creases.Count; e += 2) lines.Add((points[creases[e]], points[creases[e + 1]]));
        foreach (var (from, to) in Joined(lines)) mesh.AddEdge(from, to);
    }

    /// <summary>
    /// How much the voids cut out of a wall, floor or ceiling, mm³: its solid built with them and
    /// without, block by block. Nought for one nothing cuts.
    /// </summary>
    public static double Taken(BimDocument document, Element host)
    {
        if (Of(document, host.Id).Count == 0) return 0;

        var (was, wasCounting) = (_taken, _counting);
        (_taken, _counting) = (0, true);
        try
        {
            switch (host)
            {
                case Wall wall:
                    ModelMeshBuilder.BuildWall(document, wall);
                    break;
                case Slab slab:
                    ModelMeshBuilder.BuildSlab(document, slab);
                    break;
            }

            return _taken;
        }
        finally
        {
            (_taken, _counting) = (was, wasCounting);
        }
    }

    /// <summary>
    /// How much of a floor's or ceiling's area the voids cut right through, mm²: where each that
    /// reaches from its top to its underside cuts its middle. Nought for one nothing cuts through.
    /// </summary>
    public static double ThroughArea(BimDocument document, Slab slab)
    {
        var cuts = Of(document, slab.Id);
        if (cuts.Count == 0) return 0;

        var (top, bottom) = (slab.GetTopElevation(document), slab.GetBottomElevation(document));
        var area = 0.0;
        foreach (var cut in cuts)
        {
            if (cut.Solid.Bounds is not { } bounds || bounds.Min.Z > bottom + 1e-3 || bounds.Max.Z < top - 1e-3) continue;

            // What it cuts of the floor's middle, kept to the floor's outline.
            foreach (var loop in At(cut.Solid, (top + bottom) / 2))
                area += Polygon2D.SignedArea(loop) * (loop.All(point => Polygon2D.Contains(slab.Boundary, point)) ? 1 : 0);
        }

        return Math.Max(0, area);
    }

    private static bool Overlap((Point3D Min, Point3D Max) a, (Point3D Min, Point3D Max)? b) =>
        b is { } q && a.Min.X < q.Max.X && q.Min.X < a.Max.X && a.Min.Y < q.Max.Y && q.Min.Y < a.Max.Y && a.Min.Z < q.Max.Z && q.Min.Z < a.Max.Z;

    /// <summary>
    /// Lines that run on along one line made one: a block's edge the cut split where a void's plane
    /// ran through it, joined again, so it is seen as the same edge as its neighbour's and goes as a seam.
    /// </summary>
    private static IEnumerable<(Point3D From, Point3D To)> Joined(IReadOnlyList<(Point3D From, Point3D To)> lines)
    {
        const double near = 1e-3;
        var groups = new Dictionary<(long, long, long, long, long, long), (Point3D Origin, (double X, double Y, double Z) Along, List<(double From, double To)> Spans)>();
        foreach (var (from, to) in lines)
        {
            var (dx, dy, dz) = (to.X - from.X, to.Y - from.Y, to.Z - from.Z);
            var length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (length < near) continue;
            (dx, dy, dz) = (dx / length, dy / length, dz / length);
            if (dx < -1e-9 || (Math.Abs(dx) <= 1e-9 && (dy < -1e-9 || (Math.Abs(dy) <= 1e-9 && dz < 0)))) (dx, dy, dz) = (-dx, -dy, -dz);

            // The line's nearest point to the origin, and its way: the same for every piece of it.
            var s = from.X * dx + from.Y * dy + from.Z * dz;
            var foot = new Point3D(from.X - dx * s, from.Y - dy * s, from.Z - dz * s);
            var key = (Round(dx * 1e4), Round(dy * 1e4), Round(dz * 1e4), Round(foot.X / near / 10), Round(foot.Y / near / 10), Round(foot.Z / near / 10));
            if (!groups.TryGetValue(key, out var group)) groups[key] = group = (foot, (dx, dy, dz), new List<(double, double)>());

            double At(Point3D p) => (p.X - group.Origin.X) * group.Along.X + (p.Y - group.Origin.Y) * group.Along.Y + (p.Z - group.Origin.Z) * group.Along.Z;
            var (a, b) = (At(from), At(to));
            group.Spans.Add((Math.Min(a, b), Math.Max(a, b)));
        }

        foreach (var (origin, along, spans) in groups.Values)
        {
            Point3D On(double t) => new(origin.X + along.X * t, origin.Y + along.Y * t, origin.Z + along.Z * t);
            var ordered = spans.OrderBy(span => span.From).ToList();
            var (start, end) = ordered[0];
            foreach (var (from, to) in ordered.Skip(1))
            {
                if (from <= end + near)
                {
                    end = Math.Max(end, to);
                    continue;
                }

                yield return (On(start), On(end));
                (start, end) = (from, to);
            }

            yield return (On(start), On(end));
        }

        static long Round(double value) => (long)Math.Round(value);
    }

    // ---- where a plane cuts a void ----------------------------------------------------

    /// <summary>Where a void is cut by a plan this high, mm: its outlines across and up the page, each anticlockwise round what it cuts away.</summary>
    public static IReadOnlyList<IReadOnlyList<Point2D>> At(TriangleSolid solid, double elevation) =>
        Slice(solid, p => p.Z - elevation, p => new Point2D(p.X, p.Y));

    /// <summary>
    /// Where a section cuts a void: its outlines in the section's own terms - along the cut, and up
    /// as the true elevation - each anticlockwise round what it cuts away.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<Point2D>> Across(TriangleSolid solid, SectionMarker marker) =>
        Slice(solid, p => marker.DepthOf(new Point2D(p.X, p.Y)), p => new Point2D(marker.DistanceAlong(new Point2D(p.X, p.Y)), p.Z));

    /// <summary>
    /// The outlines where the plane on which <paramref name="depth"/> is nought cuts a closed solid,
    /// laid flat by <paramref name="flat"/>: each triangle crossing the plane gives a piece of line,
    /// run the way that keeps what the solid holds on its left, and the pieces joined end to end.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<Point2D>> Slice(TriangleSolid solid, Func<Point3D, double> depth, Func<Point3D, Point2D> flat)
    {
        var points = solid.Positions;
        var w = points.Select(depth).ToArray();
        var uv = points.Select(flat).ToArray();
        var pieces = new List<(Point2D From, Point2D To)>();
        var turn = 0.0;

        for (var t = 0; t + 2 < solid.Triangles.Count; t += 3)
        {
            var (i, j, k) = (solid.Triangles[t], solid.Triangles[t + 1], solid.Triangles[t + 2]);

            // Which way round the plane's frame is, from the solid's volume in it: a frame turned over
            // winds the solid inside out, and the outlines are turned back at the end.
            var (a, b, c) = ((uv[i].X, uv[i].Y, w[i]), (uv[j].X, uv[j].Y, w[j]), (uv[k].X, uv[k].Y, w[k]));
            turn += a.Item1 * (b.Item2 * c.Item3 - b.Item3 * c.Item2) - a.Item2 * (b.Item1 * c.Item3 - b.Item3 * c.Item1) + a.Item3 * (b.Item1 * c.Item2 - b.Item2 * c.Item1);

            var crossings = new List<Point2D>(2);
            foreach (var (p, q) in new[] { (i, j), (j, k), (k, i) })
            {
                if (w[p] >= 0 == w[q] >= 0) continue;
                var s = w[p] / (w[p] - w[q]);
                crossings.Add(new Point2D(uv[p].X + (uv[q].X - uv[p].X) * s, uv[p].Y + (uv[q].Y - uv[p].Y) * s));
            }

            if (crossings.Count != 2 || crossings[0].DistanceTo(crossings[1]) < 1e-6) continue;

            // The triangle's normal in the plane's frame; the piece runs along the plane's normal crossed with it.
            var (ux, uy, uz) = (b.Item1 - a.Item1, b.Item2 - a.Item2, b.Item3 - a.Item3);
            var (vx, vy, vz) = (c.Item1 - a.Item1, c.Item2 - a.Item2, c.Item3 - a.Item3);
            var (nx, ny) = (uy * vz - uz * vy, uz * vx - ux * vz);
            var (tx, ty) = (-ny, nx);
            var (from, to) = (crossings[0], crossings[1]);
            if ((to.X - from.X) * tx + (to.Y - from.Y) * ty < 0) (from, to) = (to, from);
            pieces.Add((from, to));
        }

        var loops = Chained(pieces);
        if (turn < 0) loops = loops.Select(loop => (IReadOnlyList<Point2D>)loop.Reverse().ToList()).ToList();
        return loops;
    }

    /// <summary>Pieces of line joined end to end into closed outlines; any that do not close are let go.</summary>
    private static List<IReadOnlyList<Point2D>> Chained(List<(Point2D From, Point2D To)> pieces)
    {
        static (long, long) Key(Point2D p) => ((long)Math.Round(p.X * 1000), (long)Math.Round(p.Y * 1000));

        var starting = new Dictionary<(long, long), List<int>>();
        for (var i = 0; i < pieces.Count; i++)
        {
            var key = Key(pieces[i].From);
            if (!starting.TryGetValue(key, out var list)) starting[key] = list = new List<int>(1);
            list.Add(i);
        }

        var used = new bool[pieces.Count];
        var loops = new List<IReadOnlyList<Point2D>>();
        for (var first = 0; first < pieces.Count; first++)
        {
            if (used[first]) continue;
            used[first] = true;
            var loop = new List<Point2D> { pieces[first].From };
            var at = pieces[first].To;
            var closed = false;
            for (var guard = 0; guard < pieces.Count; guard++)
            {
                if (Key(at) == Key(loop[0]))
                {
                    closed = true;
                    break;
                }

                loop.Add(at);
                var following = -1;
                if (starting.TryGetValue(Key(at), out var next))
                    foreach (var candidate in next)
                        if (!used[candidate])
                        {
                            following = candidate;
                            break;
                        }

                if (following < 0) break;
                used[following] = true;
                at = pieces[following].To;
            }

            if (closed && loop.Count >= 3 && Math.Abs(Polygon2D.SignedArea(loop)) > 1e-3) loops.Add(loop);
        }

        return loops;
    }
}
