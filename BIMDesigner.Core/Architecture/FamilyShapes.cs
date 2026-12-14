using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;
using PartBox = BIMDesigner.Core.Views.ComponentModel.Part;
using PartFinish = BIMDesigner.Core.Views.ComponentModel.PartFinish;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// One of a family's solids made triangles of its own, where a box, a cylinder and the rest will
/// not do: one drawn from a sketch, or one a void cuts. In the family's own frame, millimetres -
/// across, forward with the front +, up - with the edges a drawing shows and its lines seen from above.
/// </summary>
public sealed class FamilyPiece
{
    public FamilyPiece(int solid, PartFinish finish, IReadOnlyList<Point3D> positions, IReadOnlyList<int> triangles, IReadOnlyList<int> edges,
        IReadOnlyList<(Point2D From, Point2D To)> plan, double volume)
    {
        Solid = solid;
        Finish = finish;
        Positions = positions;
        Triangles = triangles;
        Edges = edges;
        Plan = plan;
        Volume = volume;
        Box = new PartBox(positions.Min(p => p.X), positions.Max(p => p.X), positions.Min(p => p.Y), positions.Max(p => p.Y),
            positions.Min(p => p.Z), positions.Max(p => p.Z), finish);
    }

    /// <summary>Which of the family's solids it is.</summary>
    public int Solid { get; }

    public PartFinish Finish { get; }

    public IReadOnlyList<Point3D> Positions { get; }

    /// <summary>Three corners to a triangle, by position.</summary>
    public IReadOnlyList<int> Triangles { get; }

    /// <summary>Two ends to an edge, by position: its creases.</summary>
    public IReadOnlyList<int> Edges { get; }

    /// <summary>Its lines seen from above - its creases and its outline - across and forward.</summary>
    public IReadOnlyList<(Point2D From, Point2D To)> Plan { get; }

    /// <summary>How much it holds, mm³.</summary>
    public double Volume { get; }

    /// <summary>The box it fills.</summary>
    public PartBox Box { get; }
}

/// <summary>What a family of your own is drawn with, at a size and with its parameters' values.</summary>
public sealed class FamilyShape
{
    public FamilyShape(IReadOnlyDictionary<string, double> values, IReadOnlyList<PartBox> parts, IReadOnlyList<FamilyPiece> pieces, IReadOnlyList<string> problems,
        IReadOnlyList<TriangleSolid>? voids = null)
    {
        Values = values;
        Parts = parts;
        Pieces = pieces;
        Problems = problems;
        Voids = voids ?? Array.Empty<TriangleSolid>();
    }

    /// <summary>Its parameters' values, Width, Depth and Height with them, by name.</summary>
    public IReadOnlyDictionary<string, double> Values { get; }

    /// <summary>Its solids that are simple shapes in their boxes, drawn as the program's own families' parts are.</summary>
    public IReadOnlyList<PartBox> Parts { get; }

    /// <summary>Its solids drawn from sketches, or cut by its voids: triangles of their own.</summary>
    public IReadOnlyList<FamilyPiece> Pieces { get; }

    /// <summary>What could not be worked out or drawn, and why.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>
    /// Its voids, each as the solid it cuts away, in the family's frame as its pieces are - across, forward with the front +, up -
    /// wound as they are: what it cuts out of the wall or floor it is fixed to, as well as out of its own solids.
    /// </summary>
    public IReadOnlyList<TriangleSolid> Voids { get; }

    /// <summary>The box of each thing drawn: what is checked for one piece standing in another's way.</summary>
    public IEnumerable<PartBox> Boxes => Parts.Concat(Pieces.Select(piece => piece.Box));
}

/// <summary>
/// A family's solids made what is drawn: each placed and sized by its formulas, left out where
/// its Shown formula comes to nought; extrusions drawn out from their outlines and sweeps along
/// their paths; and every solid a void runs into with the void taken out of it. A type's is kept
/// until anything it is made from changes.
/// </summary>
public static class FamilyShapes
{
    /// <summary>The sides a round solid is made with, as the 3D view's.</summary>
    private const int RoundSides = 32;

    private sealed record Kept(string Key, FamilyShape Shape);

    private static readonly ConditionalWeakTable<ComponentType, Kept> Known = new();

    /// <summary>Each component's that has values of its own, kept likewise.</summary>
    private static readonly ConditionalWeakTable<Component, Kept> KnownFor = new();

    /// <summary>What a type of a family of your own is drawn with now.</summary>
    public static FamilyShape Of(ComponentType type)
    {
        var key = KeyOf(type.Solids, type.Parameters, type.Width, type.Depth, type.Height, type.SizeFormulas, null);
        if (Known.TryGetValue(type, out var kept) && kept.Key == key) return kept.Shape;

        var shape = Of(type.Solids, type.Parameters, type.Width, type.Depth, type.Height, type.SizeFormulas);
        Known.AddOrUpdate(type, new Kept(key, shape));
        return shape;
    }

    /// <summary>
    /// What one component of a type is drawn with: with its own values of the family's instance
    /// parameters - a shelf at its own height. One with none of its own is drawn as its type is.
    /// </summary>
    public static FamilyShape Of(ComponentType type, Component? component)
    {
        if (component is null || component.FamilyValues.Count == 0 ||
            !type.Parameters.Any(parameter => parameter.Instance && component.FamilyValues.ContainsKey(parameter.Name.Trim())))
            return Of(type);

        var key = KeyOf(type.Solids, type.Parameters, type.Width, type.Depth, type.Height, type.SizeFormulas, component.FamilyValues);
        if (KnownFor.TryGetValue(component, out var kept) && kept.Key == key) return kept.Shape;

        var shape = Of(type.Solids, type.Parameters, type.Width, type.Depth, type.Height, type.SizeFormulas, component.FamilyValues);
        KnownFor.AddOrUpdate(component, new Kept(key, shape));
        return shape;
    }

    /// <summary>
    /// What solids and parameters are drawn as, in a family this size - its size worked out by its
    /// formulas where it has them, and its instance parameters from one component's own values.
    /// </summary>
    public static FamilyShape Of(IReadOnlyList<ComponentSolid> solids, IReadOnlyList<FamilyParameter> parameters, double width, double depth, double height,
        IReadOnlyDictionary<string, string>? sizeFormulas = null, IReadOnlyDictionary<string, double>? own = null)
    {
        var (values, worked) = FamilyParameters.Evaluate(parameters, width, depth, height, sizeFormulas, own);
        (width, depth, height) = (values["Width"], values["Depth"], values["Height"]);
        var problems = worked.ToList();
        var parts = new List<PartBox>();
        var pieces = new List<FamilyPiece>();

        var drawn = solids
            .Select((solid, index) => (Solid: solid, Index: index, Box: solid.Part(width, depth, height, values)))
            .Where(entry => entry.Solid.IsShown(values) && (entry.Solid.Shape == SolidShape.Sweep || Sized(entry.Box)))
            .ToList();

        // Each void made once: those cutting the family's own solids, and those cutting what a component of it is fixed to.
        var everyVoid = drawn.Where(entry => entry.Solid.IsVoid)
            .Select(entry => (entry.Solid.Cuts, Made: Made(entry.Solid, entry.Box, problems)))
            .Where(entry => entry.Made is { IsEmpty: false })
            .ToList();
        var voids = everyVoid.Where(entry => entry.Cuts != VoidCuts.FixedTo).Select(entry => entry.Made!).ToList();

        foreach (var (solid, index, part) in drawn.Where(entry => !entry.Solid.IsVoid))
        {
            (Point3D Min, Point3D Max)? box = solid.IsSketched ? null : InFrame(part);
            if (box is not null && !voids.Any(cutter => Overlap(box, cutter.Bounds)))
            {
                parts.Add(part);
                continue;
            }

            if (Made(solid, part, problems) is not { IsEmpty: false } made) continue;
            var cutters = voids.Where(cutter => Overlap(made.Bounds, cutter.Bounds)).ToList();
            var cut = cutters.Count == 0 ? made : SolidBoolean.Subtract(made, cutters);

            // A cut that comes out holding more than it did, or less than nothing, has gone wrong: the solid is drawn whole.
            if (cutters.Count > 0)
            {
                var (before, after) = (made.Volume, cut.Volume);
                if (after < -1 || after > before + Math.Max(1, before * 1e-3))
                {
                    problems.Add($"{solid.Name} could not be cut by its voids, and is drawn whole.");
                    cut = made;
                }
            }

            if (cut.IsEmpty || cut.Volume < 1e-3) continue;
            pieces.Add(Piece(index, solid.Finish, cut));
        }

        // Its voids cutting what it is fixed to, brought into the family's frame as its pieces are, forward being back turned round.
        var cutting = everyVoid.Where(entry => entry.Cuts != VoidCuts.OwnSolids)
            .Select(entry => new TriangleSolid(entry.Made!.Positions.Select(p => new Point3D(p.X, -p.Y, p.Z)).ToList(), entry.Made.Triangles)).ToList();
        return new FamilyShape(values, parts, pieces, problems, cutting);
    }

    /// <summary>
    /// How far a solid reaches, millimetres in the family's frame: its box, or - for one drawn from
    /// a sketch, whose outline need not fill it and whose section reaches out past its path - what it is drawn as.
    /// </summary>
    public static PartBox Reach(ComponentSolid solid, PartBox part)
    {
        if (!solid.IsSketched || Made(solid, part, null) is not { Bounds: { } bounds }) return part;
        return part with { From = bounds.Min.X, To = bounds.Max.X, Back = -bounds.Max.Y, Front = -bounds.Min.Y, Bottom = bounds.Min.Z, Top = bounds.Max.Z };
    }

    private static bool Sized(PartBox part) => part.To - part.From > 0.01 && part.Front - part.Back > 0.01 && part.Top - part.Bottom > 0.01;

    /// <summary>A box in the frame solids are made in: across, back (so it turns the right way), up.</summary>
    private static (Point3D Min, Point3D Max) InFrame(PartBox part) =>
        (new Point3D(part.From, -part.Front, part.Bottom), new Point3D(part.To, -part.Back, part.Top));

    private static bool Overlap((Point3D Min, Point3D Max)? a, (Point3D Min, Point3D Max)? b) =>
        a is { } p && b is { } q &&
        p.Min.X < q.Max.X && q.Min.X < p.Max.X && p.Min.Y < q.Max.Y && q.Min.Y < p.Max.Y && p.Min.Z < q.Max.Z && q.Min.Z < p.Max.Z;

    // ---- the solids ---------------------------------------------------------------

    /// <summary>
    /// A solid as closed triangles in a frame turning as the world does - across, back, up - so
    /// they wind anticlockwise from outside as the 3D view's do: a simple shape as the 3D view
    /// builds it, an extrusion or a sweep from its sketch. None, with why, where a sketch is not one.
    /// </summary>
    internal static TriangleSolid? Made(ComponentSolid solid, PartBox part, List<string>? problems)
    {
        switch (solid.Shape)
        {
            case SolidShape.Extrusion:
            {
                var (mesh, why) = Extruded(solid, part);
                if (mesh is null) problems?.Add(why ?? $"{solid.Name}'s outline is not one: it needs three corners or more, and not to cross itself.");
                return mesh;
            }

            case SolidShape.Sweep:
            {
                var swept = Swept(solid, part);
                if (swept is null) problems?.Add($"{solid.Name} cannot be swept: its section needs three corners or more and not to cross itself, and its path two corners or more.");
                return swept;
            }

            default:
            {
                var mesh = new Mesh3D(Guid.Empty, Guid.Empty, MeshKind.Wall, default, string.Empty);
                ModelMeshBuilder.AddPart(mesh, new ComponentModel.Frame(new Point2D(0, 0), new Vector2D(1, 0), 0), part);
                return TriangleSolid.Of(mesh.Positions, mesh.Indices);
            }
        }
    }

    private static double Lerp(double from, double to, double at) => from + (to - from) * at;

    /// <summary>
    /// A corner of a sketch, a fraction of its box across the sketch's plane, in millimetres in that
    /// plane as it is seen: across and up from the front, back and up from the side, across and
    /// back from above.
    /// </summary>
    private static Point2D InPlane(SketchPlane plane, PartBox part, Point2D p) => plane switch
    {
        SketchPlane.Front => new Point2D(Lerp(part.From, part.To, p.X), Lerp(part.Bottom, part.Top, p.Y)),
        SketchPlane.Side => new Point2D(Lerp(-part.Front, -part.Back, p.X), Lerp(part.Bottom, part.Top, p.Y)),
        _ => new Point2D(Lerp(part.From, part.To, p.X), Lerp(-part.Front, -part.Back, p.Y))
    };

    /// <summary>
    /// An outline drawn out through its box - from above, up through its height; from the front,
    /// back through its depth; from the side, across its width - its sides bowed where they are
    /// arcs, and its holes through it. None, with why, where it is not an outline.
    /// </summary>
    private static (TriangleSolid? Solid, string? Why) Extruded(ComponentSolid solid, PartBox part)
    {
        var outline = SketchArcs.Expand(solid.Profile.Select(p => InPlane(solid.Plane, part, p)).ToList(), solid.ProfileBulges, closed: true);
        if (outline.Count < 3 || Polygon2D.Area(outline) < 1e-9 || Crosses(outline, closed: true)) return (null, null);

        var holes = solid.Holes.Where(hole => hole.Points.Count >= 2)
            .Select(hole => (IReadOnlyList<Point2D>)SketchArcs.Expand(hole.Points.Select(p => InPlane(solid.Plane, part, p)).ToList(), hole.Bulges, closed: true))
            .ToList();
        if (SketchArcs.HoleProblem(outline, holes) is { } why) return (null, $"{solid.Name}: {why}");

        var mesh = new Mesh3D(Guid.Empty, Guid.Empty, MeshKind.Wall, default, string.Empty);
        switch (solid.Plane)
        {
            case SketchPlane.Front:
                // Across to the right and up, seen from the front; drawn out front to back, then stood up.
                mesh.AddExtrusion(outline, holes, part.Back, part.Front);
                mesh.Transform(p => new Point3D(p.X, -p.Z, p.Y));
                break;

            case SketchPlane.Side:
                // Back to the right and up, seen from the right; drawn out across, then turned.
                mesh.AddExtrusion(outline, holes, part.From, part.To);
                mesh.Transform(p => new Point3D(p.Z, p.X, p.Y));
                break;

            default:
                // Across to the right and back up the page, seen from above; drawn up.
                mesh.AddExtrusion(outline, holes, part.Bottom, part.Top);
                break;
        }

        return mesh.IsEmpty ? (null, null) : (TriangleSolid.Of(mesh.Positions, mesh.Indices), null);
    }

    /// <summary>
    /// A section drawn along a path: square to the path at each corner of it, mitred where it
    /// turns so the sides run on straight, closed at both ends - or joined round, for a path
    /// that comes back to its start.
    /// </summary>
    private static TriangleSolid? Swept(ComponentSolid solid, PartBox part)
    {
        var section = SketchArcs.Expand(solid.Profile, solid.ProfileBulges, closed: true);
        if (section.Count < 3 || Polygon2D.Area(section) < 1e-9 || Crosses(section, closed: true)) return null;
        if (Polygon2D.SignedArea(section) < 0) section = Enumerable.Reverse(section).ToList();

        // The path in the plane of its sketch, at the middle of the box through it - its stretches
        // bowed where they are arcs - and the way out of the plane, toward whoever drew it.
        Point3D Lift(Point2D q) => solid.Plane switch
        {
            SketchPlane.Front => new Point3D(q.X, -(part.Back + part.Front) / 2, q.Y),
            SketchPlane.Side => new Point3D((part.From + part.To) / 2, q.X, q.Y),
            _ => new Point3D(q.X, q.Y, (part.Bottom + part.Top) / 2)
        };
        var drawn = SketchArcs.Expand(solid.Path.Select(p => InPlane(solid.Plane, part, p)).ToList(), solid.PathBulges, solid.ClosedPath);
        var normal = solid.Plane switch
        {
            SketchPlane.Front => new Point3D(0, -1, 0),
            SketchPlane.Side => new Point3D(1, 0, 0),
            _ => new Point3D(0, 0, 1)
        };

        var path = new List<Point3D>();
        foreach (var point in drawn.Select(Lift))
            if (path.Count == 0 || Distance(path[^1], point) > 0.01) path.Add(point);
        var closed = solid.ClosedPath && path.Count >= 3;
        if (closed && Distance(path[0], path[^1]) <= 0.01) path.RemoveAt(path.Count - 1);
        if (path.Count < 2 || (closed && path.Count < 3)) return null;

        // Along each stretch of the path, and square to it in the plane.
        var stretches = closed ? path.Count : path.Count - 1;
        var along = new Point3D[stretches];
        var side = new Point3D[stretches];
        for (var i = 0; i < stretches; i++)
        {
            along[i] = Unit(Minus(path[(i + 1) % path.Count], path[i]));
            side[i] = Unit(Cross(along[i], normal));
        }

        // A ring of the section at each corner: across the mitre - halfway between the stretches either side - and stretched to keep its width.
        var positions = new List<Point3D>();
        var rings = new List<int>();
        for (var k = 0; k < path.Count; k++)
        {
            var (before, after) = closed
                ? (side[(k - 1 + stretches) % stretches], side[k % stretches])
                : (side[Math.Max(0, k - 1)], side[Math.Min(stretches - 1, k)]);
            var mitre = Plus(before, after);
            var direction = Length(mitre) < 1e-6 ? after : Unit(mitre);
            var stretch = 1 / Math.Max(0.25, Dot(direction, after));

            rings.Add(positions.Count);
            foreach (var corner in section)
                positions.Add(Plus(path[k], Plus(Times(direction, corner.X * stretch), Times(normal, corner.Y))));
        }

        var n = section.Count;
        var triangles = new List<int>();
        var segments = closed ? path.Count : path.Count - 1;
        for (var k = 0; k < segments; k++)
        {
            var (a, b) = (rings[k], rings[(k + 1) % path.Count]);
            for (var j = 0; j < n; j++)
            {
                var next = (j + 1) % n;
                triangles.AddRange(new[] { a + j, b + j, b + next });
                triangles.AddRange(new[] { a + j, b + next, a + next });
            }
        }

        if (!closed)
        {
            // The section anticlockwise faces back along the path: the start's end as it is, the far end turned round.
            foreach (var (i, j, k) in Polygon2D.Triangulate(section))
            {
                triangles.AddRange(new[] { rings[0] + i, rings[0] + j, rings[0] + k });
                triangles.AddRange(new[] { rings[^1] + i, rings[^1] + k, rings[^1] + j });
            }
        }

        var swept = TriangleSolid.Of(positions, triangles);
        if (swept.Volume >= 0) return swept;

        // Wound inside out: turned the right way.
        var turned = new List<int>(swept.Triangles.Count);
        for (var t = 0; t + 2 < swept.Triangles.Count; t += 3)
            turned.AddRange(new[] { swept.Triangles[t], swept.Triangles[t + 2], swept.Triangles[t + 1] });
        return new TriangleSolid(swept.Positions, turned);
    }

    /// <summary>Whether a line of corners crosses itself: any two of its sides meeting that are not one after the other.</summary>
    public static bool Crosses(IReadOnlyList<Point2D> points, bool closed)
    {
        var sides = closed ? points.Count : points.Count - 1;
        for (var i = 0; i < sides; i++)
        for (var j = i + 1; j < sides; j++)
        {
            if (j == i + 1 || (closed && i == 0 && j == sides - 1)) continue;
            if (Meet(points[i], points[(i + 1) % points.Count], points[j], points[(j + 1) % points.Count])) return true;
        }

        return false;

        static bool Meet(Point2D a, Point2D b, Point2D c, Point2D d)
        {
            static double Turn(Point2D o, Point2D p, Point2D q) => (p.X - o.X) * (q.Y - o.Y) - (p.Y - o.Y) * (q.X - o.X);
            var (d1, d2, d3, d4) = (Turn(c, d, a), Turn(c, d, b), Turn(a, b, c), Turn(a, b, d));
            return ((d1 > 1e-12 && d2 < -1e-12) || (d1 < -1e-12 && d2 > 1e-12)) && ((d3 > 1e-12 && d4 < -1e-12) || (d3 < -1e-12 && d4 > 1e-12));
        }
    }

    // ---- the piece ----------------------------------------------------------------

    /// <summary>
    /// A solid made a piece of the family: its creases found, its lines seen from above - its
    /// creases and where it turns from facing up to facing down - and brought into the family's
    /// frame, forward being back turned round.
    /// </summary>
    private static FamilyPiece Piece(int index, PartFinish finish, TriangleSolid solid)
    {
        var points = solid.Positions;
        var triangles = solid.Triangles;
        var edges = ComponentMeshes.Creases(points, triangles);

        var up = new bool[triangles.Count / 3];
        var sides = new Dictionary<(int, int), List<int>>();
        for (var t = 0; t < up.Length; t++)
        {
            var (a, b, c) = (points[triangles[3 * t]], points[triangles[3 * t + 1]], points[triangles[3 * t + 2]]);
            up[t] = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X) > -1e-9;
            for (var k = 0; k < 3; k++)
            {
                var (i, j) = (triangles[3 * t + k], triangles[3 * t + (k + 1) % 3]);
                var key = i < j ? (i, j) : (j, i);
                if (!sides.TryGetValue(key, out var list)) sides[key] = list = new List<int>(2);
                list.Add(t);
            }
        }

        Point2D Flat(int corner) => new(points[corner].X, -points[corner].Y);
        var plan = new List<(Point2D, Point2D)>();
        var drawn = new HashSet<(int, int)>();
        void Line(int i, int j)
        {
            if (!drawn.Add(i < j ? (i, j) : (j, i))) return;
            var (from, to) = (Flat(i), Flat(j));
            if (from.DistanceTo(to) >= 0.5) plan.Add((from, to));
        }

        for (var e = 0; e + 1 < edges.Count; e += 2) Line(edges[e], edges[e + 1]);
        foreach (var ((i, j), faces) in sides)
            if (faces.Count == 2 && up[faces[0]] != up[faces[1]]) Line(i, j);

        return new FamilyPiece(index, finish, points.Select(p => new Point3D(p.X, -p.Y, p.Z)).ToList(), triangles, edges, Merged(plan), solid.Volume);
    }

    /// <summary>
    /// Lines seen from above made as few as they can be: those along the same line - a top's
    /// edge and its underside's under it, a side cut in two where a void's plane ran through it -
    /// joined where they touch or overlap.
    /// </summary>
    private static List<(Point2D From, Point2D To)> Merged(List<(Point2D From, Point2D To)> lines)
    {
        var groups = new Dictionary<(long, long), (Vector2D Along, Vector2D Across, double Offset, List<(double From, double To)> Spans)>();
        foreach (var (from, to) in lines)
        {
            var (dx, dy) = (to.X - from.X, to.Y - from.Y);
            var length = Math.Sqrt(dx * dx + dy * dy);
            if (length < 1e-9) continue;
            (dx, dy) = (dx / length, dy / length);
            if (dx < -1e-9 || (Math.Abs(dx) <= 1e-9 && dy < 0)) (dx, dy) = (-dx, -dy);

            var along = new Vector2D(dx, dy);
            var across = new Vector2D(-dy, dx);
            var offset = across.X * from.X + across.Y * from.Y;
            var key = ((long)Math.Round(Math.Atan2(dy, dx) * 1e5), (long)Math.Round(offset * 1e2));
            if (!groups.TryGetValue(key, out var group)) groups[key] = group = (along, across, offset, new List<(double, double)>());

            var (a, b) = (along.X * from.X + along.Y * from.Y, along.X * to.X + along.Y * to.Y);
            group.Spans.Add((Math.Min(a, b), Math.Max(a, b)));
        }

        var merged = new List<(Point2D, Point2D)>();
        foreach (var (along, across, offset, spans) in groups.Values)
        {
            Point2D At(double s) => new(along.X * s + across.X * offset, along.Y * s + across.Y * offset);
            var sorted = spans.OrderBy(span => span.From).ToList();
            var (start, end) = sorted[0];
            foreach (var (from, to) in sorted.Skip(1))
            {
                if (from <= end + 1e-3)
                {
                    end = Math.Max(end, to);
                    continue;
                }

                merged.Add((At(start), At(end)));
                (start, end) = (from, to);
            }

            merged.Add((At(start), At(end)));
        }

        return merged;
    }

    // ---- what it is made from -----------------------------------------------------------

    /// <summary>Everything a type's shape is made from, as text: the same text, the same shape.</summary>
    private static string KeyOf(IReadOnlyList<ComponentSolid> solids, IReadOnlyList<FamilyParameter> parameters, double width, double depth, double height,
        IReadOnlyDictionary<string, string> sizeFormulas, IReadOnlyDictionary<string, double>? own)
    {
        var text = new StringBuilder(64 + solids.Count * 96);
        void Number(double value) => text.Append(value.ToString("R", CultureInfo.InvariantCulture)).Append(',');

        Number(width);
        Number(depth);
        Number(height);
        foreach (var (name, formula) in sizeFormulas) text.Append("|=").Append(name).Append(':').Append(formula);
        foreach (var parameter in parameters)
        {
            text.Append('|').Append(parameter.Name).Append('=').Append((int)parameter.Kind).Append(parameter.Instance ? 'i' : 't').Append(':');
            Number(parameter.Value);
            text.Append(parameter.Formula);
            if (parameter.Instance && own is not null && own.TryGetValue(parameter.Name.Trim(), out var mine))
            {
                text.Append("|own:");
                Number(mine);
            }
        }

        foreach (var solid in solids)
        {
            text.Append("|S").Append((int)solid.Shape).Append(':').Append((int)solid.Finish).Append(':').Append(solid.IsVoid ? 'v' : 's').Append((int)solid.Cuts)
                .Append((int)solid.Plane).Append(solid.ClosedPath ? 'c' : 'o').Append(':');
            Number(solid.From);
            Number(solid.To);
            Number(solid.Back);
            Number(solid.Front);
            Number(solid.Bottom);
            Number(solid.Top);
            foreach (var point in solid.Profile)
            {
                Number(point.X);
                Number(point.Y);
            }

            text.Append('/');
            foreach (var point in solid.Path)
            {
                Number(point.X);
                Number(point.Y);
            }

            // Its arcs and holes.
            text.Append("|b:");
            foreach (var bulge in solid.ProfileBulges) Number(bulge);
            text.Append("|pb:");
            foreach (var bulge in solid.PathBulges) Number(bulge);
            foreach (var hole in solid.Holes)
            {
                text.Append("|h:");
                foreach (var point in hole.Points)
                {
                    Number(point.X);
                    Number(point.Y);
                }

                text.Append(':');
                foreach (var bulge in hole.Bulges) Number(bulge);
            }

            foreach (var (driven, formula) in solid.Formulas) text.Append('/').Append(driven).Append('=').Append(formula);
        }

        return text.ToString();
    }

    // ---- small vector sums ----------------------------------------------------------------

    private static Point3D Minus(Point3D a, Point3D b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    private static Point3D Plus(Point3D a, Point3D b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    private static Point3D Times(Point3D a, double k) => new(a.X * k, a.Y * k, a.Z * k);
    private static double Dot(Point3D a, Point3D b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    private static Point3D Cross(Point3D a, Point3D b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    private static double Length(Point3D a) => Math.Sqrt(Dot(a, a));
    private static double Distance(Point3D a, Point3D b) => Length(Minus(a, b));

    private static Point3D Unit(Point3D a)
    {
        var length = Length(a);
        return length < 1e-12 ? a : Times(a, 1 / length);
    }
}
