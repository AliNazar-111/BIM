using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>The enclosing loop found around a point, and the quantities that follow from it.</summary>
public sealed class RoomBoundaryResult
{
    public required bool IsEnclosed { get; init; }

    /// <summary>
    /// The room's outline, on the inward faces of the bounding walls. Empty when the point
    /// is not enclosed.
    /// </summary>
    public required IReadOnlyList<Point2D> Polygon { get; init; }

    /// <summary>The walls that bound the room, in order around it - not the room separation lines that do.</summary>
    public required IReadOnlyList<Wall> BoundingWalls { get; init; }

    /// <summary>
    /// The wall along each side of the outline - side i running from corner i to the next - or
    /// none where a room separation line bounds it.
    /// </summary>
    public IReadOnlyList<Wall?> Sides { get; init; } = Array.Empty<Wall?>();

    /// <summary>The columns standing in the room that its area has been taken out for.</summary>
    public IReadOnlyList<Column> BoundingColumns { get; init; } = Array.Empty<Column>();

    /// <summary>Millimetres squared.</summary>
    public required double Area { get; init; }

    /// <summary>Millimetres.</summary>
    public required double Perimeter { get; init; }

    /// <summary>
    /// The area-weighted centre of the room, which is where its tag belongs. The average of
    /// the corners would drift toward whichever end has more of them, and land outside the
    /// room altogether on an L-shaped plan.
    /// </summary>
    public required Point2D Centroid { get; init; }

    public static RoomBoundaryResult NotEnclosed { get; } = new()
    {
        IsEnclosed = false,
        Polygon = Array.Empty<Point2D>(),
        BoundingWalls = Array.Empty<Wall>(),
        Area = 0,
        Perimeter = 0,
        Centroid = default
    };
}

/// <summary>
/// Finds the room enclosing a point (specification section 3.7, "rooms auto-detect bounding
/// elements").
///
/// A room is not drawn; it is discovered. The user clicks inside an enclosure and the walls
/// around it are traced, so moving a wall changes the room's area without anyone editing
/// the room. That is the whole difference between a room and a rectangle labelled "room".
///
/// The method is the standard planar face traversal: cut every wall centreline at its
/// crossings to get a graph, shoot a ray from the point to find one edge of the enclosing
/// face, then walk that face by always taking the sharpest available turn. Walking it with
/// the interior kept on the left means the walk closes exactly when the room closes. A room
/// separation line is in the graph as a wall is - one with no thickness, so the room runs to it.
/// </summary>
public static class RoomBoundary
{
    /// <summary>Points closer than this are the same node in the graph. Millimetres.</summary>
    private const double NodeTolerance = 0.5;

    /// <summary>Guards against a malformed graph looping forever.</summary>
    private const int MaxTraversalSteps = 4096;

    /// <summary>A straight piece of what bounds rooms: of a wall, or - with no wall - of a room separation line.</summary>
    private sealed record Segment(Wall? Wall, Point2D Start, Point2D End)
    {
        public Vector2D Direction => (End - Start).NormalisedOrDefault(Vector2D.UnitX);
        public double Length => Start.DistanceTo(End);
    }

    /// <summary>A directed use of a segment: the same wall walked one way or the other.</summary>
    private sealed record HalfEdge(Segment Segment, bool Forward)
    {
        public Point2D From => Forward ? Segment.Start : Segment.End;
        public Point2D To => Forward ? Segment.End : Segment.Start;
        public Vector2D Direction => (To - From).NormalisedOrDefault(Vector2D.UnitX);
    }

    /// <summary>Two traces landing this close describe the same space. Millimetres.</summary>
    private const double SameSpaceTolerance = 1.0;

    /// <summary>
    /// The room already occupying the space around this point, or null when it is free.
    ///
    /// Two rooms in one space is always a mistake: their areas both count, so every schedule
    /// double-counts the floor. The test is whether the point traces to the same enclosure
    /// as an existing room, not whether it falls inside that room's outline - a point right
    /// on a boundary is ambiguous for the second question and never for the first.
    /// </summary>
    public static Room? FindRoomEnclosing(BimDocument document, Guid levelId, Point2D point)
    {
        var boundary = Trace(document, levelId, point);
        if (!boundary.IsEnclosed) return null;

        foreach (var room in document.All<Room>())
        {
            if (room.LevelId != levelId) continue;

            var existing = room.GetBoundary(document);
            if (!existing.IsEnclosed) continue;

            if (existing.Centroid.DistanceTo(boundary.Centroid) <= SameSpaceTolerance) return room;
        }

        return null;
    }

    public static RoomBoundaryResult Trace(BimDocument document, Guid levelId, Point2D seed) =>
        ModelCache.Of(document) is { } cache
            ? cache.Keep("room traced", document, levelId, seed, () => Traced(document, levelId, seed, cache))
            : Traced(document, levelId, seed, null);

    private static RoomBoundaryResult Traced(BimDocument document, Guid levelId, Point2D seed, ModelCache? cache)
    {
        // While the model is drawn, the storey's walls are split where they cross once, not once for every room traced on it.
        var segments = cache is null
            ? SplitAtCrossings(Collect(document, levelId))
            : cache.Keep("room-bounding lines", document, levelId, null, () => SplitAtCrossings(Collect(document, levelId)));
        if (segments.Count == 0) return RoomBoundaryResult.NotEnclosed;

        var start = FindEdgeFacing(segments, seed);
        if (start is null) return RoomBoundaryResult.NotEnclosed;

        var loop = WalkFace(segments, start);
        if (loop is null || loop.Count < 3) return RoomBoundaryResult.NotEnclosed;

        // The walk keeps the interior on the left, so an enclosing loop comes back
        // anticlockwise. A clockwise one means the point was outside the building and the
        // walk went round the outside instead.
        var centreline = loop.Select(edge => edge.From).ToList();
        if (Polygon2D.SignedArea(centreline) <= 0) return RoomBoundaryResult.NotEnclosed;

        var polygon = InsetToWallFaces(document, loop);
        if (polygon.Count < 3) return RoomBoundaryResult.NotEnclosed;

        // A room-bounding column standing in the room is floor the room has not got. Its area
        // comes out and its sides go on the perimeter, which is what a schedule should report.
        // The outline stays the outline of the walls: it is the boundary, and the column is a
        // hole in what that boundary encloses rather than a bend in it.
        var columns = ColumnsIn(document, levelId, polygon);

        return new RoomBoundaryResult
        {
            IsEnclosed = true,
            Polygon = polygon,
            BoundingWalls = loop.Select(edge => edge.Segment.Wall).OfType<Wall>().Distinct().ToList(),

            // Corner i is where edge i meets edge i + 1, so the side from it runs along edge i + 1.
            Sides = loop.Select((_, i) => loop[(i + 1) % loop.Count].Segment.Wall).ToList(),
            BoundingColumns = columns.Select(entry => entry.Column).ToList(),
            Area = Math.Max(0, Polygon2D.Area(polygon) - columns.Sum(entry => Math.Abs(Polygon2D.Area(entry.Outline)))),
            Perimeter = Polygon2D.Perimeter(polygon) + columns.Sum(entry => Polygon2D.Perimeter(entry.Outline)),
            Centroid = Polygon2D.Centroid(polygon, seed)
        };
    }

    /// <summary>
    /// The loop some of a storey's walls make round a point, on its faces toward the point - for
    /// measuring a storey to its outside walls rather than by its rooms: only the walls given,
    /// each side moved off its centreline as far as asked. Anticlockwise round an inside; clockwise,
    /// the point outside them all, round the outside of the building. Null where they make none.
    /// </summary>
    public static (IReadOnlyList<Point2D> Polygon, bool Outside, IReadOnlyList<Wall> Walls)? Loop(
        BimDocument document, Guid levelId, Point2D seed, Func<Wall, bool> bounding, Func<Wall, double> toFace) =>
        Loops(document, levelId, bounding)(seed, toFace);

    /// <summary>
    /// Loop, round many points among the same walls: the walls joined up once, then walked round from each point asked. Joining them -
    /// each split where another crosses it - is the slow part: a site of 120 buildings standing apart, its 480 walls joined up again for
    /// each building's every trace, took 12 s to measure (round 257).
    /// </summary>
    public static Func<Point2D, Func<Wall, double>, (IReadOnlyList<Point2D> Polygon, bool Outside, IReadOnlyList<Wall> Walls)?> Loops(
        BimDocument document, Guid levelId, Func<Wall, bool> bounding)
    {
        // A wall left hanging - a garden wall off a corner, a nib - closes nothing round and is not walked round.
        var segments = Pruned(SplitAtCrossings(document.Walls
            .Where(wall => wall.LevelId == levelId && wall.Length > NodeTolerance && bounding(wall))
            .SelectMany(Pieces).ToList()));
        var leaving = BuildAdjacency(segments);
        return (seed, toFace) =>
        {
            if (segments.Count == 0) return null;

            var start = FindEdgeFacing(segments, seed);
            if (start is null) return null;

            var loop = WalkFace(leaving, start);
            if (loop is null || loop.Count < 3) return null;

            var outside = Polygon2D.SignedArea(loop.Select(edge => edge.From).ToList()) <= 0;
            var polygon = InsetToWallFaces(document, loop, toFace);
            return polygon.Count < 3 ? null : (polygon, outside, loop.Select(edge => edge.Segment.Wall).OfType<Wall>().Distinct().ToList());
        };
    }

    /// <summary>
    /// The space plain lines close round a point - area boundaries and the outline they split, say -
    /// anticlockwise; null where they close round nothing, or the point is outside them all.
    /// </summary>
    public static IReadOnlyList<Point2D>? Face(IEnumerable<(Point2D From, Point2D To)> lines, Point2D seed)
    {
        var segments = Pruned(SplitAtCrossings(lines
            .Where(line => line.From.DistanceTo(line.To) > NodeTolerance)
            .Select(line => new Segment(null, line.From, line.To)).ToList()));
        if (segments.Count == 0 || FindEdgeFacing(segments, seed) is not { } start) return null;
        if (WalkFace(segments, start) is not { Count: >= 3 } loop) return null;

        var polygon = loop.Select(edge => edge.From).ToList();
        return Polygon2D.SignedArea(polygon) > 0 ? polygon : null;
    }

    /// <summary>The segments with every one left hanging taken away, and those it then leaves hanging, until each end meets another.</summary>
    private static List<Segment> Pruned(List<Segment> segments)
    {
        for (var removed = true; removed;)
        {
            var ends = segments.SelectMany(segment => new[] { Key(segment.Start), Key(segment.End) })
                .GroupBy(key => key).ToDictionary(group => group.Key, group => group.Count());
            var kept = segments.Where(segment => ends[Key(segment.Start)] > 1 && ends[Key(segment.End)] > 1).ToList();
            removed = kept.Count < segments.Count;
            segments = kept;
        }

        return segments;
    }

    /// <summary>
    /// The room-bounding columns standing wholly inside a room's outline. One straddling the
    /// outline is in a wall, and that wall has already shaped the room; counting it as well
    /// would take the same floor away twice.
    /// </summary>
    private static List<(Column Column, IReadOnlyList<Point2D> Outline)> ColumnsIn(
        BimDocument document, Guid levelId, IReadOnlyList<Point2D> polygon)
    {
        var inside = new List<(Column, IReadOnlyList<Point2D>)>();

        foreach (var column in document.All<Column>())
        {
            if (!column.RoomBounding || column.LevelId != levelId) continue;
            if (document.FindType<ColumnType>(column.TypeId) is not { } type) continue;

            var outline = column.Outline(type);
            if (outline.All(corner => Polygon2D.Contains(polygon, corner))) inside.Add((column, outline));
        }

        return inside;
    }

    // ---- building the graph ----------------------------------------------------

    /// <summary>
    /// How far over its level's floor a room is measured, mm: a wall whose base stands higher than this - a dormer's walls on the roof, a
    /// wall standing on a roof or a beam over the room - does not divide the floor under it (round 149).
    /// </summary>
    public const double ComputationHeight = 1200;

    /// <summary>Whether a wall on a level stands up from below the height its rooms are measured at, so that it divides the floor.</summary>
    private static bool Divides(BimDocument document, Wall wall, Guid levelId) =>
        wall.BaseAttachedTo is null && wall.BaseOffset <= ComputationHeight
        || wall.GetBaseElevation(document) - (document.FindLevel(levelId)?.Elevation ?? 0) <= ComputationHeight;

    private static List<Segment> Collect(BimDocument document, Guid levelId) =>
        document.Walls
            .Where(wall => wall.LevelId == levelId && wall.RoomBounding && wall.Length > NodeTolerance && Divides(document, wall, levelId))
            // And a wall from a level below standing up through this one - the wall between a split-level house's halves (round 143).
            .Concat(SplitLevels.StandingThrough(document, levelId).Where(wall => wall.RoomBounding && wall.Length > NodeTolerance))
            .SelectMany(Pieces)
            .Concat(document.All<RoomSeparator>()
                .Where(line => line.LevelId == levelId && line.Length > NodeTolerance)
                .Select(line => new Segment(null, line.Start, line.End)))
            .ToList();

    /// <summary>
    /// A wall as the walk sees it: one segment, or for a curved wall a chain of short ones
    /// following the arc. The points between them join only the wall's own pieces, so the walk
    /// passes straight through them and the room takes the shape of the curve.
    /// </summary>
    private static IEnumerable<Segment> Pieces(Wall wall)
    {
        if (!wall.IsCurved) return new[] { new Segment(wall, wall.Start, wall.End) };

        var points = wall.LocationCurve.Points();
        return points.Zip(points.Skip(1), (a, b) => new Segment(wall, a, b));
    }

    /// <summary>
    /// Cuts every segment where another crosses it, so that walls meeting part-way along
    /// each other become proper nodes. Without this a T-junction is invisible to the walk
    /// and the trace runs straight past the wall that should have turned it.
    /// </summary>
    private static List<Segment> SplitAtCrossings(List<Segment> segments)
    {
        var result = new List<Segment>();

        foreach (var segment in segments)
        {
            var cuts = new List<double> { 0, 1 };

            foreach (var other in segments)
            {
                if (ReferenceEquals(other, segment)) continue;
                AddCrossings(segment, other, cuts);
            }

            cuts.Sort();

            for (var i = 0; i < cuts.Count - 1; i++)
            {
                var from = Lerp(segment, cuts[i]);
                var to = Lerp(segment, cuts[i + 1]);
                if (from.DistanceTo(to) > NodeTolerance)
                    result.Add(new Segment(segment.Wall, from, to));
            }
        }

        return result;
    }

    /// <summary>
    /// Where along <paramref name="segment"/> the other one touches or crosses it, added to the
    /// cuts when it falls strictly inside: written into the list rather than handed back one by
    /// one, as this runs for every pair of segments on the level.
    /// </summary>
    private static void AddCrossings(Segment segment, Segment other, List<double> cuts)
    {
        var d1 = segment.End - segment.Start;
        var d2 = other.End - other.Start;
        var denominator = d1.Cross(d2);

        if (Math.Abs(denominator) > 1e-9)
        {
            var delta = other.Start - segment.Start;
            var t = delta.Cross(d2) / denominator;
            var u = delta.Cross(d1) / denominator;

            var slackT = NodeTolerance / Math.Max(segment.Length, NodeTolerance);
            var slackU = NodeTolerance / Math.Max(other.Length, NodeTolerance);

            if (t >= -slackT && t <= 1 + slackT && u >= -slackU && u <= 1 + slackU)
                AddCut(Math.Clamp(t, 0, 1), cuts);

            return;
        }

        // Parallel: an overlapping run still contributes its endpoints as nodes.
        AddEnd(segment, other.Start, cuts);
        AddEnd(segment, other.End, cuts);
    }

    private static void AddEnd(Segment segment, Point2D point, List<double> cuts)
    {
        var t = ParameterOf(segment, point);
        if (t is >= 0 and <= 1 && Lerp(segment, t).DistanceTo(point) <= NodeTolerance)
            AddCut(t, cuts);
    }

    private static void AddCut(double t, List<double> cuts)
    {
        if (t > 0 && t < 1) cuts.Add(t);
    }

    private static double ParameterOf(Segment segment, Point2D point)
    {
        var d = segment.End - segment.Start;
        var lengthSquared = d.Dot(d);
        return lengthSquared <= 0 ? 0 : (point - segment.Start).Dot(d) / lengthSquared;
    }

    private static Point2D Lerp(Segment segment, double t) =>
        segment.Start + (segment.End - segment.Start) * t;

    // ---- finding a starting edge -----------------------------------------------

    /// <summary>
    /// Shoots a ray from the seed and returns the nearest edge it hits, oriented so that the
    /// seed lies to its left - which is the direction the face walk needs.
    ///
    /// The ray is deliberately not axis-aligned. A vertical or horizontal ray in a building
    /// full of vertical and horizontal walls hits corners and runs along walls constantly;
    /// a slightly skew one effectively never does.
    /// </summary>
    private static HalfEdge? FindEdgeFacing(List<Segment> segments, Point2D seed)
    {
        var ray = new Vector2D(0.0137, -1).NormalisedOrDefault(new Vector2D(0, -1));

        Segment? nearest = null;
        var nearestDistance = double.MaxValue;
        var hit = seed;

        foreach (var segment in segments)
        {
            var d = segment.End - segment.Start;
            var denominator = ray.Cross(d);
            if (Math.Abs(denominator) < 1e-12) continue;

            var delta = segment.Start - seed;
            var distance = delta.Cross(d) / denominator;     // along the ray
            var u = delta.Cross(ray) / denominator;          // along the segment

            if (distance <= NodeTolerance || u < 0 || u > 1) continue;
            if (distance >= nearestDistance) continue;

            nearest = segment;
            nearestDistance = distance;
            hit = seed + ray * distance;
        }

        if (nearest is null) return null;

        // Orient the edge so the seed is on its left.
        var forward = new HalfEdge(nearest, Forward: true);
        return forward.Direction.PerpendicularLeft().Dot(seed - hit) > 0
            ? forward
            : new HalfEdge(nearest, Forward: false);
    }

    // ---- walking the face ------------------------------------------------------

    /// <summary>
    /// Follows the face with the interior on the left. At each node it takes the sharpest
    /// clockwise turn available, which is what hugs the face rather than wandering off into
    /// the next one.
    /// </summary>
    private static List<HalfEdge>? WalkFace(List<Segment> segments, HalfEdge start) => WalkFace(BuildAdjacency(segments), start);

    private static List<HalfEdge>? WalkFace(Dictionary<(long, long), List<HalfEdge>> leaving, HalfEdge start)
    {
        var loop = new List<HalfEdge> { start };
        var current = start;

        for (var step = 0; step < MaxTraversalSteps; step++)
        {
            var next = NextEdge(leaving, current);
            if (next is null) return null;

            if (Same(next.From, start.From) && Same(next.To, start.To)) return loop;

            loop.Add(next);
            current = next;
        }

        return null;
    }

    private static Dictionary<(long, long), List<HalfEdge>> BuildAdjacency(List<Segment> segments)
    {
        var leaving = new Dictionary<(long, long), List<HalfEdge>>();

        foreach (var segment in segments)
        {
            foreach (var edge in new[]
                     {
                         new HalfEdge(segment, Forward: true),
                         new HalfEdge(segment, Forward: false)
                     })
            {
                var key = Key(edge.From);
                if (!leaving.TryGetValue(key, out var list))
                    leaving[key] = list = new List<HalfEdge>();

                list.Add(edge);
            }
        }

        return leaving;
    }

    /// <summary>
    /// The next edge around the face: of everything leaving this node, the one that turns
    /// most sharply clockwise from the way we came in. Turning back the way we came is the
    /// last resort, which is what lets the walk escape a dead-end spur.
    /// </summary>
    private static HalfEdge? NextEdge(Dictionary<(long, long), List<HalfEdge>> leaving, HalfEdge incoming)
    {
        if (!leaving.TryGetValue(Key(incoming.To), out var candidates)) return null;

        var back = -incoming.Direction;

        HalfEdge? best = null;
        var bestTurn = double.MaxValue;

        foreach (var candidate in candidates)
        {
            // Never take the identical edge straight back on itself unless nothing else
            // exists; that is handled by giving it a turn larger than any real one - two full
            // turns, not double.MaxValue - 1, which is double.MaxValue itself and so was never
            // taken: a nib's free end stopped the walk, and the room round it was not enclosed.
            var isReverse = Same(candidate.To, incoming.From) && Same(candidate.From, incoming.To);
            var turn = isReverse ? 4 * Math.PI : ClockwiseAngle(back, candidate.Direction);

            if (turn >= bestTurn) continue;

            best = candidate;
            bestTurn = turn;
        }

        return best;
    }

    /// <summary>Angle from <paramref name="from"/> to <paramref name="to"/>, measured clockwise, in [0, 2π).</summary>
    private static double ClockwiseAngle(Vector2D from, Vector2D to)
    {
        var angle = Math.Atan2(from.Cross(to), from.Dot(to));
        // Atan2 gives the anticlockwise angle in (-π, π]; flip and normalise.
        var clockwise = -angle;
        return clockwise < 0 ? clockwise + 2 * Math.PI : clockwise;
    }

    // ---- turning the loop into a room ------------------------------------------

    /// <summary>
    /// Moves each edge of the loop from the wall's centreline to the face that looks into
    /// the room, then meets the moved edges at their corners.
    ///
    /// A room measured to wall centrelines would count half of every wall as floor area,
    /// which is not what anyone builds, sells or heats.
    /// </summary>
    private static List<Point2D> InsetToWallFaces(BimDocument document, List<HalfEdge> loop, Func<Wall, double>? toFace = null)
    {
        var lines = new List<Line2D>(loop.Count);

        foreach (var edge in loop)
        {
            var half = edge.Segment.Wall is not { } wall ? 0
                : toFace is not null ? toFace(wall)
                : (document.GetWallType(wall)?.Width ?? 0) / 2;

            // The interior is on the left of the walk, so the inward face is the left one.
            var inward = edge.Direction.PerpendicularLeft() * half;
            lines.Add(new Line2D(edge.From + inward, edge.Direction));
        }

        var polygon = new List<Point2D>(lines.Count);

        for (var i = 0; i < lines.Count; i++)
        {
            var current = lines[i];
            var next = lines[(i + 1) % lines.Count];

            // Parallel neighbours - a side cut where a wall tees into it from beyond - have no
            // corner: the shared node, carried onto the face the side goes on along. Turning
            // back at a nib's free end, the node carried onto both faces: its end squared off.
            if (Line2D.TryIntersect(current, next, out var corner)) polygon.Add(corner);
            else
            {
                var node = loop[(i + 1) % loop.Count].From;
                var direction = next.Direction.NormalisedOrDefault(Vector2D.UnitX);
                if (current.Direction.Dot(next.Direction) < 0)
                {
                    var along = current.Direction.NormalisedOrDefault(Vector2D.UnitX);
                    polygon.Add(current.Origin + along * (node - current.Origin).Dot(along));
                }

                polygon.Add(next.Origin + direction * (node - next.Origin).Dot(direction));
            }
        }

        return polygon;
    }

    // ---- node identity ---------------------------------------------------------

    private static (long, long) Key(Point2D point) => (
        (long)Math.Round(point.X / NodeTolerance),
        (long)Math.Round(point.Y / NodeTolerance));

    private static bool Same(Point2D a, Point2D b) => a.DistanceTo(b) <= NodeTolerance;
}
