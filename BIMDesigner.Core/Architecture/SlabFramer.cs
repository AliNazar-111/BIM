using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// Lays out one floor's or roof's frame (round 251). Each face is worked in its own two directions - t along the level, s the way its
/// timbers run - and in this order: what bears on the walls round it, the rims, ridges, hips and valleys, the timbers along its sides, those
/// round its openings, then the rest at the spacing wherever one of these is not; and last what goes between or across them.
/// </summary>
internal sealed class SlabFramer
{
    /// <summary>The longest length timber is sold in, mm: 7.2 m in the UK, 24 ft in the US.</summary>
    internal const double UkStock = 7200, UsStock = 24 * 304.8;

    /// <summary>How far a joist or a plate goes into a masonry leaf, mm, and how far off a masonry wall the first joist beside it stands.</summary>
    private const double Bearing = 90, Clear = 50;

    /// <summary>Openings smaller than this, mm², are pipes: the timbers are shifted for them, not cut.</summary>
    private const double LeastOpening = 10000;

    /// <summary>Timbers shorter than this on plan, mm, are left out: packing, cut on site.</summary>
    private const double Shortest = 150;

    private readonly BimDocument _document;
    private readonly SlabFraming _framing;
    private readonly Slab _slab;
    private readonly double _start;
    private readonly JoistSection _section;
    private readonly double _b;
    private readonly double _spacing;
    private readonly bool _us;
    private readonly IReadOnlyList<SlabFramings.Carrier> _carriers;
    private readonly List<FrameMember> _members = new();

    public SlabFramer(BimDocument document, SlabFraming framing, Slab slab, double start)
    {
        _document = document;
        _framing = framing;
        _slab = slab;
        _start = start;
        _section = framing.SectionSize;
        _b = _section.Thickness;
        _spacing = Math.Max(framing.Spacing, 2 * _b);
        _us = document.ProjectInformation.ClearanceStandard.IsUs();
        _carriers = SlabFramings.CarriersOf(document, slab);
    }

    /// <summary>A face laid out in: its origin, its level direction and the way its timbers run, how much longer they are than their plan, and what of it is built.</summary>
    private sealed record Face(Point2D Origin, Vector2D U, Vector2D V, double Stretch, List<PolygonBoolean.Region> Whole)
    {
        public double T(Point2D point) => (point - Origin).Dot(U);

        public double S(Point2D point) => (point - Origin).Dot(V);

        public Point2D At(double t, double s) => Origin + U * t + V * s;

        public IReadOnlyList<Point2D> Box(double t0, double t1, double s0, double s1) => new[] { At(t0, s0), At(t1, s0), At(t1, s1), At(t0, s1) };

        public (double T0, double T1, double S0, double S1) Reach { get; init; }
    }

    /// <summary>An opening as it is framed: a rectangle square to the timbers, and whether cut ones are carried across below and above it.</summary>
    private sealed record Box(double T0, double T1, double S0, double S1, bool Below = false, bool Above = false);

    /// <summary>A timber running the whole way at a place: no other is laid over it.</summary>
    private readonly record struct Full(double T0, double T1, double S0, double S1);

    private enum LineKind { Ridge, Hip, Valley, Change }

    private sealed record Crease(LineKind Kind, Point2D From, Point2D To, double Slope);

    private double Stock => _us ? UsStock : UkStock;

    private int Plies => Math.Clamp(_framing.TrimmerPlies, 1, 4);

    public IReadOnlyList<FrameMember> Lay()
    {
        if (_slab is Roof roof) LayRoof(roof);
        else LayFloor();
        return Split();
    }

    // ---- polygons ----------------------------------------------------------------------------

    private static PolygonBoolean.Region Plain(IReadOnlyList<Point2D> outline) => new(outline, Array.Empty<IReadOnlyList<Point2D>>());

    private static List<PolygonBoolean.Region> Less(List<PolygonBoolean.Region> regions, IReadOnlyList<Point2D> outline) =>
        RoofShape.Subtract(regions, Plain(outline)).Where(region => region.Area > 100).ToList();

    private static List<PolygonBoolean.Region> With(List<PolygonBoolean.Region> regions, IReadOnlyList<Point2D> outline)
    {
        var kept = new List<PolygonBoolean.Region>();
        var pending = Plain(outline);
        foreach (var region in regions)
        {
            var together = PolygonBoolean.Combine(Shafts.Loops(region), Shafts.Loops(pending), BooleanOperation.Union);
            if (together.Count == 1) pending = together[0];
            else kept.Add(region);
        }

        kept.Add(pending);
        return kept;
    }

    /// <summary>What of an outline is in some regions, as outlines without holes.</summary>
    private static List<IReadOnlyList<Point2D>> Within(List<PolygonBoolean.Region> regions, IReadOnlyList<Point2D> outline)
    {
        var box = SlabFramings.BoxOf(outline);
        var found = new List<IReadOnlyList<Point2D>>();
        foreach (var region in regions)
        {
            var covers = SlabFramings.BoxOf(region.Outer);
            if (box.MinX > covers.MaxX || box.MaxX < covers.MinX || box.MinY > covers.MaxY || box.MaxY < covers.MinY) continue;
            foreach (var part in PolygonBoolean.Combine(Shafts.Loops(region), new[] { outline }, BooleanOperation.Intersection))
                if (part.Area > 100) found.AddRange(PolygonBoolean.WithoutHoles(part));
        }

        return found;
    }

    private static (double From, double To) Extent(IEnumerable<Point2D> outline, Func<Point2D, double> along)
    {
        var (from, to) = (double.MaxValue, double.MinValue);
        foreach (var point in outline)
        {
            var at = along(point);
            from = Math.Min(from, at);
            to = Math.Max(to, at);
        }

        return (from, to);
    }

    /// <summary>A band along a line, so far either side of it.</summary>
    private static IReadOnlyList<Point2D> Band(Point2D from, Point2D to, double right, double left, double past = 0)
    {
        var way = (to - from).NormalisedOrDefault(Vector2D.UnitX);
        var across = way.PerpendicularLeft();
        var (a, b) = (from - way * past, to + way * past);
        return new[] { a - across * right, b - across * right, b + across * left, a + across * left };
    }

    // ---- floors ------------------------------------------------------------------------------

    private void LayFloor()
    {
        // Less what cuts it back at its edges; its openings are framed round after.
        var regions = new List<PolygonBoolean.Region> { Plain(_slab.Boundary) };
        foreach (var cut in SlabEdges.CurtainWallsAt(_document, _slab).Select(entry => SlabEdges.Slot(entry.Wall, entry.Body, SlabEdges.SafingGap))
                     .Concat(SlabEdges.Lips(_document, _slab)).Concat(SlabEdges.Beyond(_document, _slab)))
            regions = Less(regions, cut);

        var openings = _slab.Holes.Concat(Shafts.Holes(_document, _slab)).Concat(Chimneys.Holes(_document, _slab)).Concat(Stairs.Holes(_document, _slab)).ToList();
        var way = Way(regions, _slab is Floor { SpanDirection: { } degrees } ? degrees : null);
        var (whole, masonry) = OntoWalls(regions, way);
        LayFlat(whole, way, openings, _framing.RimJoists ? masonry : null);
    }

    /// <summary>
    /// The way joists run: as told, or - along the longest side or square to it - the way their longest clear span is less, turned a
    /// quarter where that is asked for.
    /// </summary>
    private Vector2D Way(List<PolygonBoolean.Region> regions, double? told)
    {
        Vector2D way;
        if (told is { } degrees)
        {
            var radians = degrees * Math.PI / 180;
            way = new Vector2D(Math.Cos(radians), Math.Sin(radians));
        }
        else
        {
            var outline = _slab.Boundary;
            var longest = Enumerable.Range(0, outline.Count).Select(i => outline[(i + 1) % outline.Count] - outline[i]).OrderByDescending(edge => edge.Length).First();
            var along = longest.NormalisedOrDefault(Vector2D.UnitX);
            way = Clearest(regions, along) < Clearest(regions, along.PerpendicularLeft()) - 1 ? along : along.PerpendicularLeft();
        }

        return _framing.Turned ? way.PerpendicularLeft() : way;
    }

    /// <summary>The longest clear span of joists running a way, tried every so often across.</summary>
    private double Clearest(List<PolygonBoolean.Region> regions, Vector2D way)
    {
        var across = way.PerpendicularLeft();
        var origin = _slab.Boundary[0];
        var (low, high) = Extent(_slab.Boundary, point => (point - origin).Dot(across));
        var (first, last) = Extent(_slab.Boundary, point => (point - origin).Dot(way));
        var (underside, depth) = SlabFramings.Stands(_document, _slab, new FrameMember(FrameRole.Joist, _section, 0, origin, origin, Array.Empty<Point2D>()));
        var steps = Math.Max(4, (int)Math.Ceiling((high - low) / 600));
        var longest = 0.0;
        for (var i = 0; i < steps; i++)
        {
            var at = origin + across * (low + (high - low) * (i + 0.5) / steps);
            foreach (var region in regions)
            foreach (var (from, to) in Polygon2D.Clip(at + way * (first - 1), at + way * (last + 1), region.Outer, inside: true))
                longest = Math.Max(longest, SlabFramings.Spans(_carriers, new FrameMember(FrameRole.Joist, _section, 0, from, to, Array.Empty<Point2D>()) { FromHeld = true, ToHeld = true }, underside, depth).Longest);
        }

        return longest;
    }

    /// <summary>
    /// A stretch of a wall along a floor's edge: where it is on it, from and to, which side of it the floor is on, how far across it the
    /// joists' ends or sides come, and whether it is masonry.
    /// </summary>
    private sealed record EdgeWall(Func<double, double, Point2D> At, double Half, double From, double To, double Side, double Line, bool Stone)
    {
        /// <summary>The place at an end of it on its face to the floor.</summary>
        public Point2D End(bool start) => At(start ? From : To, Side * Half);

        /// <summary>Whether the floor goes on past an end of it: an inside corner, or a wall that stops short.</summary>
        public bool GoesOn(IReadOnlyList<Point2D> floor, bool start) => Polygon2D.Contains(floor, At(start ? From - 60 : To + 60, Side * (Half + 60)));
    }

    /// <summary>
    /// The floor as its joists cover it: run into a masonry wall round its edge as far as they bear on its inner leaf, and kept clear of one
    /// they run beside; out over a framed wall to the outside of its studs, round the corners where two meet. With where the masonry is.
    /// </summary>
    private (List<PolygonBoolean.Region> Whole, List<IReadOnlyList<Point2D>> Masonry) OntoWalls(List<PolygonBoolean.Region> regions, Vector2D way)
    {
        var boundary = _slab.Boundary;
        var edges = new List<EdgeWall>();
        foreach (var carrier in _carriers)
        {
            if (carrier.Element is not Wall { IsCurved: false } wall || _document.GetWallType(wall) is not { } type || SlabFramings.Core(_document, type) is not { } core) continue;
            var half = type.Structure.TotalWidth / 2;
            var along = (wall.PointAt(type.Structure, wall.Length, 0) - wall.PointAt(type.Structure, 0, 0)).NormalisedOrDefault(Vector2D.UnitX);
            Point2D At(double x, double across) => wall.PointAt(type.Structure, 0, across) + along * x;
            var beside = Math.Abs(along.Dot(way)) > 0.9;

            // Where the floor is on one side of it and not the other, along it and on past its ends to the corners.
            const double step = 50;
            var count = (int)Math.Ceiling((wall.Length + 4 * half) / step);
            foreach (var side in new[] { 1.0, -1.0 })
            {
                double? started = null;
                var last = 0.0;
                void Close()
                {
                    if (started is { } from && last - from >= 300) Run(from - step / 2, last + step / 2);
                    started = null;
                }

                void Run(double from, double to)
                {
                    var stone = side > 0 ? core.OuterMasonry : core.InnerMasonry;
                    var face = side > 0 ? core.Outer : core.Inner;
                    var line = !stone ? side > 0 ? core.Inner : core.Outer
                        : beside ? face + side * Clear
                        : face - side * Math.Min(Bearing, side > 0 ? core.OuterLeaf : core.InnerLeaf);
                    edges.Add(new EdgeWall(At, half, from, to, side, line, stone));
                }

                for (var k = 0; k <= count; k++)
                {
                    var x = -2 * half + k * step;
                    var edge = Polygon2D.Contains(boundary, At(x, side * (half + 60))) && !Polygon2D.Contains(boundary, At(x, -side * (half + 60)));
                    if (!edge)
                    {
                        Close();
                        continue;
                    }

                    started ??= x;
                    last = x;
                }

                Close();
            }
        }

        // Where two meet at an outside corner of the floor, each runs on past the other: the corner is as both of them make it. At an inside
        // corner what one cuts back starts at the other's line, and leaves the ends that go in there.
        var (adds, cuts, masonry) = (new List<IReadOnlyList<Point2D>>(), new List<IReadOnlyList<Point2D>>(), new List<IReadOnlyList<Point2D>>());
        foreach (var edge in edges)
        {
            var (from, to) = (edge.From, edge.To);

            double On(bool start)
            {
                if (edge.GoesOn(boundary, start)) return 0;
                var end = edge.End(start);
                var other = edges.FirstOrDefault(other => !ReferenceEquals(other, edge)
                    && new[] { true, false }.Any(theirs => !other.GoesOn(boundary, theirs) && other.End(theirs).DistanceTo(end) < edge.Half + other.Half + 150));
                return other is null ? 0 : 2 * other.Half + 300;
            }

            (from, to) = (from - On(true), to + On(false));

            EdgeWall? Inside(bool start) => !edge.GoesOn(boundary, start) ? null : edges.FirstOrDefault(other => !ReferenceEquals(other, edge)
                && new[] { true, false }.Any(theirs => other.GoesOn(boundary, theirs) && other.End(theirs).DistanceTo(edge.End(start)) < edge.Half + other.Half + 150));

            Point2D Corner(bool start, double line)
            {
                var own = edge.At(start ? from : to, line);
                if (Inside(start) is not { } other) return own;
                var (along, theirs) = (edge.At(1, 0) - edge.At(0, 0), other.At(1, 0) - other.At(0, 0));
                var cross = along.Cross(theirs);
                return Math.Abs(cross) < 0.2 ? own : own + along * ((other.At(0, other.Line) - own).Cross(theirs) / cross);
            }

            var past = -edge.Side * (edge.Half + 300);
            if (edge.Line * edge.Side < edge.Half + 1) adds.Add(new[] { edge.At(from, edge.Side * (edge.Half + 1)), edge.At(to, edge.Side * (edge.Half + 1)), edge.At(to, edge.Line), edge.At(from, edge.Line) });
            var cut = new[] { Corner(true, edge.Line), Corner(false, edge.Line), Corner(false, past), Corner(true, past) };
            cuts.Add(cut);
            if (edge.Stone) masonry.Add(cut);
        }

        foreach (var add in adds) regions = With(regions, Wound(add));
        foreach (var cut in cuts) regions = Less(regions, Wound(cut));

        // What a wall ran on past the other's outside is cut off from the floor, and not of it.
        return (regions.Where(region => PolygonBoolean.Combine(region.Outer, boundary, BooleanOperation.Intersection).Sum(part => part.Area) > 100).ToList(), masonry);
    }

    private static IReadOnlyList<Point2D> Wound(IReadOnlyList<Point2D> outline) => Polygon2D.SignedArea(outline) >= 0 ? outline : outline.Reverse().ToList();

    /// <summary>A level face laid out: a floor's joists, or a flat roof's. With rims, along the edges no masonry is at.</summary>
    private void LayFlat(List<PolygonBoolean.Region> whole, Vector2D way, IReadOnlyList<IReadOnlyList<Point2D>> openings, IReadOnlyList<IReadOnlyList<Point2D>>? rimsClearOf)
    {
        if (whole.Count == 0) return;
        var across = -way.PerpendicularLeft();
        var face = Faced(_slab.Boundary[0], across, way, 1, whole);

        if (rimsClearOf is not null)
        {
            foreach (var region in whole.ToList())
            {
                var loop = Wound(region.Outer);
                for (var i = 0; i < loop.Count; i++)
                {
                    var (a, b) = (loop[i], loop[(i + 1) % loop.Count]);
                    if (a.DistanceTo(b) < Math.Max(300, 3 * _b)) continue;
                    var along = (b - a).NormalisedOrDefault(Vector2D.UnitX);
                    if (Math.Abs(along.Dot(way)) > 0.999) continue;
                    var outside = a.MidpointTo(b) - along.PerpendicularLeft() * 5;
                    if (rimsClearOf.Any(masonry => Polygon2D.Contains(masonry, outside))) continue;

                    var band = Band(a, b, 0, _b);
                    foreach (var rim in Within(whole, band))
                    {
                        var (from, to) = Extent(rim, point => (point - a).Dot(along));
                        if (to - from < Shortest) continue;
                        var middle = a + along.PerpendicularLeft() * (_b / 2);
                        _members.Add(new FrameMember(FrameRole.RimJoist, _section, to - from, middle + along * from, middle + along * to, rim));
                    }

                    face = face with { Whole = Less(face.Whole, band) };
                }
            }

            face = Faced(face.Origin, face.U, face.V, 1, face.Whole);
        }

        if (face.Whole.Count == 0) return;
        LayFace(face, face.Reach.T0 + _b / 2, openings, FrameRole.Joist, null);
        if (_framing.Strutting) Strut(face);
    }

    private static Face Faced(Point2D origin, Vector2D u, Vector2D v, double stretch, List<PolygonBoolean.Region> whole)
    {
        var points = whole.SelectMany(region => region.Outer).ToList();
        var (t0, t1) = points.Count == 0 ? (0, 0) : Extent(points, point => (point - origin).Dot(u));
        var (s0, s1) = points.Count == 0 ? (0, 0) : Extent(points, point => (point - origin).Dot(v));
        return new Face(origin, u, v, stretch, whole) { Reach = (t0, t1, s0, s1) };
    }

    /// <summary>
    /// A face's timbers: along each side of it that runs their way, round its openings, and at the spacing from a place. A slope's foot -
    /// where its rafters bear - from its low end.
    /// </summary>
    private void LayFace(Face face, double station, IReadOnlyList<IReadOnlyList<Point2D>> openings, FrameRole common, Func<Point2D, Point2D, FrameMember, FrameMember>? finish)
    {
        var across = _b / face.Stretch;
        var boxes = Boxes(face, station, openings, across);
        var free = face.Whole;
        foreach (var box in boxes)
            free = Less(free, face.Box(box.T0, box.T1, box.S0 - (box.Below ? Plies * across : 60), box.S1 + (box.Above ? Plies * across : 60)));

        var full = new List<Full>();
        void Add(FrameRole role, IReadOnlyList<Point2D> outline, double centre)
        {
            var (s0, s1) = Extent(outline, face.S);
            var (from, to) = (face.At(centre, s0), face.At(centre, s1));
            bool At(double s) => boxes.Any(box => centre > box.T0 - 1 && centre < box.T1 + 1 && (box.Below && Math.Abs(s - (box.S0 - Plies * across)) < 2 || box.Above && Math.Abs(s - (box.S1 + Plies * across)) < 2));
            var member = new FrameMember(role, _section, (s1 - s0) * face.Stretch, from, to, outline) { Stretch = face.Stretch, FromHeld = At(s0), ToHeld = At(s1) };
            _members.Add(finish?.Invoke(from, to, member) ?? member);
        }

        // One along each side that runs the timbers' way, flush with it.
        foreach (var region in face.Whole)
        {
            var loop = Wound(region.Outer);
            for (var i = 0; i < loop.Count; i++)
            {
                var (a, b) = (loop[i], loop[(i + 1) % loop.Count]);
                var along = (b - a).NormalisedOrDefault(Vector2D.UnitX);
                if (a.DistanceTo(b) < 300 || Math.Abs(along.Dot(face.U)) > 2e-3) continue;

                var inward = along.PerpendicularLeft().Dot(face.U) > 0;
                var t = face.T(a.MidpointTo(b));
                var (t0, t1) = inward ? (t, t + _b) : (t - _b, t);
                var (from, to) = (Math.Min(face.S(a), face.S(b)), Math.Max(face.S(a), face.S(b)));

                // As far as there is something to stand in that way, past the side's own ends: on into the walls across them.
                foreach (var outline in Within(free, face.Box(t0, t1, face.Reach.S0 - 1, face.Reach.S1 + 1)))
                {
                    var (s0, s1) = Extent(outline, face.S);
                    if (s1 - s0 < Shortest || Math.Min(s1, to) - Math.Max(s0, from) < 100 || Taken(full, t0, t1, s0, s1)) continue;
                    full.Add(new Full(t0, t1, s0, s1));
                    Add(common, outline, (t0 + t1) / 2);
                }
            }
        }

        // Each opening: its trimmers beside it, running on as far as a timber there would; across its ends, between them, what carries the cut ones.
        foreach (var box in boxes)
        {
            var (left, right) = (box.T0, box.T1);
            foreach (var side in new[] { -1, 1 })
            for (var ply = 0; ply < Plies; ply++)
            {
                var (t0, t1) = side < 0 ? (box.T0 - (ply + 1) * _b, box.T0 - ply * _b) : (box.T1 + ply * _b, box.T1 + (ply + 1) * _b);
                if (full.Where(other => other.T0 < t1 - 0.5 && other.T1 > t0 + 0.5 && other.S0 < box.S1 && other.S1 > box.S0).ToList() is { Count: > 0 } there)
                {
                    // One is there already: the pieces across reach to it.
                    if (ply == 0 && side < 0) left = Math.Min(left, there.Max(other => other.T1));
                    if (ply == 0 && side > 0) right = Math.Max(right, there.Min(other => other.T0));
                    continue;
                }

                foreach (var outline in Within(free, face.Box(t0, t1, face.Reach.S0 - 1, face.Reach.S1 + 1)))
                {
                    var (s0, s1) = Extent(outline, face.S);
                    if (s1 - s0 < Shortest || s0 > box.S1 || s1 < box.S0) continue;
                    full.Add(new Full(t0, t1, s0, s1));
                    Add(FrameRole.Trimmer, outline, (t0 + t1) / 2);
                }
            }

            foreach (var above in new[] { false, true })
            {
                if (above ? !box.Above : !box.Below) continue;
                for (var ply = 0; ply < Plies; ply++)
                {
                    var (s0, s1) = above ? (box.S1 + ply * across, box.S1 + (ply + 1) * across) : (box.S0 - (ply + 1) * across, box.S0 - ply * across);
                    foreach (var outline in Within(face.Whole, face.Box(left, right, s0, s1)))
                    {
                        var (t0, t1) = Extent(outline, face.T);
                        if (t1 - t0 < _b) continue;
                        _members.Add(new FrameMember(FrameRole.Header, _section, t1 - t0, face.At(t0, (s0 + s1) / 2), face.At(t1, (s0 + s1) / 2), outline)
                            { Stretch = face.Stretch, FromHeld = true, ToHeld = true });
                    }
                }
            }
        }

        // The rest, at the spacing.
        for (var t = station + Math.Ceiling((face.Reach.T0 + _b / 2 - station) / _spacing - 1e-6) * _spacing; t <= face.Reach.T1 - _b / 2 + 1e-6; t += _spacing)
        {
            foreach (var outline in Within(free, face.Box(t - _b / 2, t + _b / 2, face.Reach.S0 - 1, face.Reach.S1 + 1)))
            {
                var (s0, s1) = Extent(outline, face.S);
                if (s1 - s0 < Shortest || Taken(full, t - _b / 2, t + _b / 2, s0, s1)) continue;
                Add(common, outline, t);
            }
        }
    }

    private static bool Taken(List<Full> full, double t0, double t1, double s0, double s1) =>
        full.Any(other => other.T0 < t1 - 0.5 && other.T1 > t0 + 0.5 && other.S0 < s1 - 1 && other.S1 > s0 + 1);

    /// <summary>The openings in a face that cut a timber at the spacing, as rectangles square to them - run together where they are too near to frame apart.</summary>
    private List<Box> Boxes(Face face, double station, IReadOnlyList<IReadOnlyList<Point2D>> openings, double across)
    {
        var boxes = new List<Box>();
        foreach (var opening in openings)
        foreach (var part in Within(face.Whole, opening))
        {
            if (Polygon2D.Area(part) < LeastOpening) continue;
            var (t0, t1) = Extent(part, face.T);
            var (s0, s1) = Extent(part, face.S);
            boxes.Add(new Box(t0, t1, s0, s1));
        }

        for (var i = 0; i < boxes.Count; i++)
        for (var j = boxes.Count - 1; j > i; j--)
        {
            var (a, b) = (boxes[i], boxes[j]);
            if (a.T0 > b.T1 + 2 * Plies * _b || b.T0 > a.T1 + 2 * Plies * _b || a.S0 > b.S1 + 2 * Plies * across || b.S0 > a.S1 + 2 * Plies * across) continue;
            boxes[i] = new Box(Math.Min(a.T0, b.T0), Math.Max(a.T1, b.T1), Math.Min(a.S0, b.S0), Math.Max(a.S1, b.S1));
            boxes.RemoveAt(j);
            j = boxes.Count;
        }

        bool Cuts(Box box)
        {
            var next = station + Math.Ceiling((box.T0 - _b / 2 + 0.5 - station) / _spacing) * _spacing;
            return next < box.T1 + _b / 2 - 0.5;
        }

        // Whether there is anything beyond an end of it for a cut timber to run on over.
        bool Beyond(Box box, bool above)
        {
            var from = above ? box.S1 + Plies * across : box.S0 - Plies * across;
            return Within(face.Whole, above ? face.Box(box.T0, box.T1, from, face.Reach.S1 + 1) : face.Box(box.T0, box.T1, face.Reach.S0 - 1, from))
                .Any(outline => Extent(outline, face.S) is var (s0, s1) && s1 - s0 > Shortest && (above ? s0 < from + 2 : s1 > from - 2));
        }

        return boxes.Where(Cuts).Select(box => box with { Below = Beyond(box, false), Above = Beyond(box, true) }).ToList();
    }

    /// <summary>
    /// The strutting between joists: solid pieces at least three quarters as deep, a row halfway along each clear span over 2.5 m, two rows
    /// in one over 4.5 m.
    /// </summary>
    private void Strut(Face face)
    {
        var size = _section.AtLeast(0.75 * _section.Depth);
        var joists = _members.Where(member => member.Role is FrameRole.Joist or FrameRole.Trimmer && Math.Abs((member.To - member.From).NormalisedOrDefault(face.V).Dot(face.V)) > 0.999)
            .Select(member => (T: Extent(member.Outline, face.T), S: Extent(member.Outline, face.S))).OrderBy(joist => joist.T.From).ToList();
        var (underside, depth) = SlabFramings.Stands(_document, _slab, new FrameMember(FrameRole.Joist, _section, 0, face.Origin, face.Origin, Array.Empty<Point2D>()));
        for (var i = 0; i < joists.Count; i++)
        {
            var one = joists[i];
            foreach (var other in joists.Skip(i + 1))
            {
                var gap = other.T.From - one.T.To;
                if (gap > _spacing) break;
                var (s0, s1) = (Math.Max(one.S.From, other.S.From), Math.Min(one.S.To, other.S.To));
                if (gap < 1 || s1 - s0 < 2500) continue;

                // Between these two, with none between them there.
                bool Between(double s) => joists.Any(joist => joist.T.From >= one.T.To - 0.5 && joist.T.To <= other.T.From + 0.5 && joist.S.From < s && joist.S.To > s);
                var middle = (one.T.To + other.T.From) / 2;
                var held = SlabFramings.Held(_carriers, face.At(middle, s0), face.At(middle, s1), underside, depth);
                held.Insert(0, (0, 0));
                held.Add((s1 - s0, s1 - s0));
                var reached = held[0].To;
                foreach (var (from, to) in held.Skip(1))
                {
                    var span = from - reached;
                    var rows = span > 4500 ? 2 : span > 2500 ? 1 : 0;
                    for (var row = 1; row <= rows; row++)
                    {
                        var s = s0 + reached + span * row / (rows + 1);
                        if (Between(s)) continue;
                        _members.Add(new FrameMember(FrameRole.Strutting, size, gap, face.At(one.T.To, s), face.At(other.T.From, s), face.Box(one.T.To, other.T.From, s - size.Thickness / 2, s + size.Thickness / 2))
                            { FromHeld = true, ToHeld = true });
                    }

                    reached = Math.Max(reached, to);
                }
            }
        }
    }

    // ---- roofs -------------------------------------------------------------------------------

    private void LayRoof(Roof roof)
    {
        var surface = roof.Surface(_document);
        var faces = RoofJoin.WholeFaces(_document, roof).Where(face => face.Regions.Count > 0).ToList();
        if (faces.Count == 0) return;

        // An opening cut square to the slope is further up it, down at the timbers: framed round where it is over their whole depth.
        var type = _document.FindType<SlabType>(roof.TypeId)!;
        var openings = RoofJoin.Openings(_document, roof).ToList();
        foreach (var opening in roof.Openings.Where(opening => opening.Square))
        {
            var plane = surface.FaceAt(Polygon2D.Centroid(opening.Points, opening.Points[0]))?.Plane;
            if (plane is not { Rise: > 1e-6 } slope) continue;
            var up = new Vector2D(slope.A / slope.Rise, slope.B / slope.Rise) * (slope.Rise / (1 + slope.Rise * slope.Rise) * slope.VerticalStretch);
            openings.RemoveAll(points => ReferenceEquals(points, opening.Points));
            openings.Add(Hull(opening.Points.Select(point => point + up * _start).Concat(opening.Points.Select(point => point + up * (_start + _section.Depth)))));
        }

        // The timbers along the lines where faces meet, and the faces back to their sides.
        var creases = surface.BreakLines.Select(line => Classed(surface, line)).Where(crease => crease is not null).Select(crease => crease!).ToList();
        var bands = new List<IReadOnlyList<Point2D>>();
        foreach (var crease in creases.OrderBy(crease => crease.Kind))
        {
            if (crease.Kind == LineKind.Ridge && !_framing.RidgeBoard) continue;
            var stretch = Math.Sqrt(1 + crease.Slope * crease.Slope);
            var steepest = surface.Facets.Where(facet => Along(facet.Outline, crease)).Select(facet => facet.Plane.VerticalStretch).DefaultIfEmpty(1).Max();
            var size = _section.AtLeast(_section.Depth * steepest / (crease.Kind == LineKind.Ridge ? 1 : stretch));
            var role = crease.Kind switch { LineKind.Ridge => FrameRole.RidgeBoard, LineKind.Hip => FrameRole.HipRafter, LineKind.Valley => FrameRole.ValleyRafter, _ => FrameRole.Purlin };
            var way = (crease.To - crease.From).NormalisedOrDefault(Vector2D.UnitX);
            var band = Band(crease.From, crease.To, _b / 2, _b / 2);

            // As much of its line as is built: on either face, less the openings.
            var runs = new List<(double From, double To)>();
            foreach (var face in faces)
            {
                var regions = face.Regions;
                foreach (var opening in openings) regions = Less(regions, opening);
                foreach (var part in Within(regions, band)) runs.Add(Extent(part, point => (point - crease.From).Dot(way)));
            }

            foreach (var (from, to) in Together(runs))
            {
                if (to - from < Shortest) continue;
                var (a, b) = (crease.From + way * from, crease.From + way * to);
                var low = surface.HeightAt(a) <= surface.HeightAt(b);
                _members.Add(new FrameMember(role, size, (to - from) * stretch, low ? a : b, low ? b : a, Band(a, b, _b / 2, _b / 2)) { Stretch = stretch, FromHeld = true, ToHeld = true });
            }

            bands.Add(Band(crease.From, crease.To, _b / 2, _b / 2, _b));
        }

        foreach (var (facet, regions) in faces)
        {
            var whole = regions;
            foreach (var band in bands) whole = Less(whole, band);
            if (whole.Count == 0) continue;

            if (facet.Plane.Rise < 0.02)
            {
                LayFlat(whole, Way(whole, null), openings, null);
                continue;
            }

            var up = new Vector2D(facet.Plane.A / facet.Plane.Rise, facet.Plane.B / facet.Plane.Rise);
            var origin = SetOut(roof, facet, up, creases);
            var face = Faced(origin, up.PerpendicularLeft() * -1, up, facet.Plane.VerticalStretch, whole);
            LayFace(face, 0, openings, FrameRole.Rafter, (from, to, member) =>
            {
                bool Meets(Point2D end) => creases.Any(crease => Line2D.DistanceFromSegment(end, crease.From, crease.To) < 2.5 * _b);
                return member with { FromHeld = member.FromHeld || Meets(from), ToHeld = member.ToHeld || Meets(to), Plate = PlateAlong(roof, facet.Plane, from, to) };
            });
        }

        if (_framing.Ties != RafterTies.None) Tie(roof, surface, creases);
        if (_framing.WallPlates) Plate(roof);
    }

    private static IReadOnlyList<Point2D> Hull(IEnumerable<Point2D> points)
    {
        var sorted = points.OrderBy(point => point.X).ThenBy(point => point.Y).ToList();
        List<Point2D> Half(IEnumerable<Point2D> run)
        {
            var hull = new List<Point2D>();
            foreach (var point in run)
            {
                while (hull.Count > 1 && (hull[^1] - hull[^2]).Cross(point - hull[^1]) <= 1e-9) hull.RemoveAt(hull.Count - 1);
                hull.Add(point);
            }

            hull.RemoveAt(hull.Count - 1);
            return hull;
        }

        return Half(sorted).Concat(Half(Enumerable.Reverse(sorted))).ToList();
    }

    private static List<(double From, double To)> Together(IEnumerable<(double From, double To)> runs)
    {
        var merged = new List<(double From, double To)>();
        foreach (var run in runs.OrderBy(run => run.From))
        {
            if (merged.Count > 0 && run.From <= merged[^1].To + 5) merged[^1] = (merged[^1].From, Math.Max(merged[^1].To, run.To));
            else merged.Add(run);
        }

        return merged;
    }

    /// <summary>Whether an outline has a line along one of its edges.</summary>
    private static bool Along(IReadOnlyList<Point2D> outline, Crease crease)
    {
        var middle = crease.From.MidpointTo(crease.To);
        return Enumerable.Range(0, outline.Count).Any(i => Line2D.DistanceFromSegment(middle, outline[i], outline[(i + 1) % outline.Count]) < 1);
    }

    /// <summary>What a line where two faces meet is, by the way the roof falls from it: to both sides from a ridge or a hip, up from a valley both ways.</summary>
    private static Crease? Classed(RoofSurface surface, (Point2D From, Point2D To) line)
    {
        var length = line.From.DistanceTo(line.To);
        if (length < 1) return null;
        var middle = line.From.MidpointTo(line.To);
        var across = (line.To - line.From).NormalisedOrDefault(Vector2D.UnitX).PerpendicularLeft();
        double Rise(Vector2D way) => surface.FaceAt(middle + way * 5)?.Plane is { } plane ? plane.A * way.X + plane.B * way.Y : 0;
        var (left, right) = (Rise(across), Rise(-across));
        var slope = Math.Abs(surface.HeightAt(line.To) - surface.HeightAt(line.From)) / length;
        var level = slope < 1e-4;
        const double flat = 1e-4;
        if (left <= flat && right <= flat && (left < -flat || right < -flat))
            return new Crease(left < -flat && right < -flat ? level ? LineKind.Ridge : LineKind.Hip : LineKind.Change, line.From, line.To, slope);
        if (left >= -flat && right >= -flat && (left > flat || right > flat))
            return new Crease(left > flat && right > flat ? LineKind.Valley : LineKind.Change, line.From, line.To, slope);
        return Math.Abs(left + right) < flat ? null : new Crease(LineKind.Change, line.From, line.To, slope);
    }

    /// <summary>
    /// What a side of a roof stands on: how far it runs out past the wall under it, how far in what bears there starts and stops - a masonry
    /// wall's plate on its inner leaf, a framed wall's studs - and the height the rafters' undersides come down to there. With no wall
    /// drawn under it, where the roof says it bears.
    /// </summary>
    internal sealed record Foot(double Past, double Outer, double Inner, double Level, SlabFramings.Carrier? Wall);

    private IReadOnlyList<Foot>? _feet;

    /// <summary>What each side of a roof stands on, in the order of its edges.</summary>
    private IReadOnlyList<Foot> Feet(Roof roof)
    {
        if (_feet is not null) return _feet;
        var surface = roof.Surface(_document);
        var total = _document.FindType<SlabType>(roof.TypeId)!.Structure.TotalWidth;
        var feet = new List<Foot>();
        for (var i = 0; i < roof.Boundary.Count && i < roof.Edges.Count; i++)
        {
            var (edge, a, b) = (roof.Edges[i], roof.Boundary[i], roof.Boundary[(i + 1) % roof.Boundary.Count]);
            var along = (b - a).NormalisedOrDefault(Vector2D.UnitX);
            var inward = along.PerpendicularLeft();
            var (found, past, outer, inner) = ((SlabFramings.Carrier?)null, edge.BearingInset, edge.BearingInset, edge.BearingInset);
            var nearest = double.MaxValue;
            foreach (var carrier in _carriers)
            {
                if (carrier.Element is not Wall { IsCurved: false } wall || _document.GetWallType(wall) is not { } type || SlabFramings.Core(_document, type) is not { } core) continue;
                double In(double across) => (wall.PointAt(type.Structure, 0, across) - a).Dot(inward);
                var (one, other) = ((wall.PointAt(type.Structure, 0, 0) - a).Dot(along), (wall.PointAt(type.Structure, wall.Length, 0) - a).Dot(along));
                if (Math.Abs(Math.Abs(other - one) - wall.Length) > 0.001 * wall.Length || Math.Min(Math.Max(one, other), a.DistanceTo(b)) - Math.Max(Math.Min(one, other), 0) < 300) continue;

                // Its own wall where the side was drawn on one; else the first in from it.
                var half = type.Structure.TotalWidth / 2;
                var faces = (Near: Math.Min(In(half), In(-half)), Far: Math.Max(In(half), In(-half)));
                if (faces.Far < 0 || faces.Near > 1500) continue;
                var near = edge.WallId == wall.Id ? double.MinValue : faces.Near;
                if (near >= nearest) continue;

                nearest = near;
                var outwards = In(half) < In(-half);
                var stone = outwards ? core.InnerMasonry : core.OuterMasonry;
                found = carrier;
                past = edge.WallId is null ? Math.Max(0, faces.Near) : edge.BearingInset;
                inner = In(outwards ? core.Inner : core.Outer);
                outer = stone ? inner - Math.Min(PlateSection.Depth, outwards ? core.InnerLeaf : core.OuterLeaf) : In(outwards ? core.Outer : core.Inner);
            }

            var level = roof.BaseElevation(_document) + edge.PlateOffset;
            var under = a.MidpointTo(b) + inward * outer;
            if (edge.DefinesSlope && surface.FaceAt(a.MidpointTo(b) + inward * Math.Max(1, outer))?.Plane is { } plane) level = plane.HeightAt(under) + (total - _start - _section.Depth) * plane.VerticalStretch;
            feet.Add(new Foot(past, outer, inner, level, found));
        }

        return _feet = feet;
    }

    /// <summary>What is laid flat on a masonry wall for the rafters to stand on.</summary>
    private JoistSection PlateSection => _us ? JoistSection.Family(_section).First(size => size.Depth >= 140) : JoistSection.Family(_section with { Thickness = 47 })[0];

    /// <summary>How far short of the rafters over it - of the plate they stand on, on masonry - the wall under each sloping side of a roof stops; not one attached to the roof, which follows it.</summary>
    internal IEnumerable<double> Short(Roof roof) => Feet(roof).Where((foot, i) => roof.Edges[i].DefinesSlope && foot.Wall is { Follows: false })
        .Select(foot => foot.Level - (foot.Wall!.Masonry && _framing.WallPlates ? PlateSection.Thickness : 0) - foot.Wall.Head);

    /// <summary>How far a side of the roof at a place runs out past the wall under it.</summary>
    private double OverhangAt(Roof roof, Point2D at, Vector2D way)
    {
        var boundary = roof.Boundary;
        for (var i = 0; i < boundary.Count && i < roof.Edges.Count; i++)
        {
            var (a, b) = (boundary[i], boundary[(i + 1) % boundary.Count]);
            if (Math.Abs((b - a).NormalisedOrDefault(way).Dot(way)) > 0.999 && Line2D.DistanceFromSegment(at, a, b) < 2) return Feet(roof)[i].Past;
        }

        return 0;
    }

    /// <summary>
    /// Where a face's rafters are set out from: its ridge's end - in over the wall, at a gable - so those of the face over the ridge stand
    /// against them; the point of a hip end; or, up to a wall, its side.
    /// </summary>
    private Point2D SetOut(Roof roof, RoofFacet facet, Vector2D up, IReadOnlyList<Crease> creases)
    {
        var across = up.PerpendicularLeft();
        var ridge = creases.Where(crease => crease.Kind == LineKind.Ridge && Along(facet.Outline, crease)).OrderByDescending(crease => crease.From.DistanceTo(crease.To)).FirstOrDefault();
        if (ridge is not null)
        {
            var (end, other) = (Math.Round(ridge.From.X), ridge.From.Y).CompareTo((Math.Round(ridge.To.X), ridge.To.Y)) <= 0 ? (ridge.From, ridge.To) : (ridge.To, ridge.From);
            var gable = Enumerable.Range(0, roof.Boundary.Count).Any(i => Line2D.DistanceFromSegment(end, roof.Boundary[i], roof.Boundary[(i + 1) % roof.Boundary.Count]) < 1);
            return gable ? end + (other - end).NormalisedOrDefault(across) * (GableIn(end, (other - end).NormalisedOrDefault(across), up) ?? OverhangAt(roof, end, up) + _b / 2) : end;
        }

        var highest = facet.Outline.Max(facet.Plane.HeightAt);
        var top = facet.Outline.Where(point => facet.Plane.HeightAt(point) > highest - 1).ToList();
        if (top.Count == 1) return top[0];

        var side = facet.Outline.OrderBy(point => (point - facet.Outline[0]).Dot(across)).First();
        return side + across * (OverhangAt(roof, side, up) + _b / 2);
    }

    /// <summary>How far in from the end of a ridge the first rafter stands clear of a masonry gable: none where there is no such wall.</summary>
    private double? GableIn(Point2D end, Vector2D inward, Vector2D up)
    {
        foreach (var carrier in _carriers.Where(carrier => carrier.Masonry))
        {
            if (carrier.Element is not Wall { IsCurved: false } wall || Math.Abs(wall.Direction.Dot(up)) < 0.999) continue;
            var (near, far) = Extent(carrier.Footprint, point => (point - end).Dot(inward));
            var (low, high) = Extent(carrier.Footprint, point => (point - end).Dot(up));
            if (low < 0 && high > 0 && near > -100 && near < 1500) return far + Clear + _b / 2;
        }

        return null;
    }

    /// <summary>
    /// Where along a rafter from its foot it is clear of the wall it stands on - at its eave, or for one off a valley, out past the wall,
    /// where it comes in over it.
    /// </summary>
    private double? PlateAlong(Roof roof, RoofPlane plane, Point2D from, Point2D to)
    {
        var total = _document.FindType<SlabType>(roof.TypeId)!.Structure.TotalWidth;
        var way = (to - from).NormalisedOrDefault(Vector2D.UnitX);
        for (var i = 0; i < roof.Boundary.Count && i < roof.Edges.Count; i++)
        {
            var (a, b) = (roof.Boundary[i], roof.Boundary[(i + 1) % roof.Boundary.Count]);
            var along = (b - a).NormalisedOrDefault(Vector2D.UnitX);
            var inward = along.PerpendicularLeft();
            if (!roof.Edges[i].DefinesSlope || way.Dot(inward) < 0.9999) continue;

            // On the face up from that eave, and over the wall - or, with none drawn, over the eave.
            var foot = Feet(roof)[i];
            if (Math.Abs(plane.HeightAt(a.MidpointTo(b) + inward * foot.Outer) + (total - _start - _section.Depth) * plane.VerticalStretch - foot.Level) > 1) continue;
            var (first, last) = foot.Wall is { } wall ? Extent(wall.Footprint, point => (point - a).Dot(along)) : (0, a.DistanceTo(b));
            var at = (from - a).Dot(along);
            var s = foot.Inner - (from - a).Dot(inward);
            if (at > first - 1 && at < last + 1 && s >= 0 && s <= from.DistanceTo(to)) return s;
        }

        return null;
    }

    // ---- what ties the rafters, and what they stand on ------------------------------------------

    /// <summary>The roof's outline drawn in to the walls under it: each side by its overhang.</summary>
    private IReadOnlyList<Point2D> OverWalls(Roof roof)
    {
        IReadOnlyList<Point2D> outline = roof.Boundary;
        for (var i = 0; i < outline.Count && i < roof.Edges.Count; i++)
        {
            var inward = (outline[(i + 1) % outline.Count] - outline[i]).NormalisedOrDefault(Vector2D.UnitX).PerpendicularLeft();
            if (Feet(roof)[i].Past > 1) outline = RoofJoin.MovedEdge(outline, i, inward * Feet(roof)[i].Past);
        }

        return outline;
    }

    /// <summary>The roof's outline drawn in to what its rafters stand on: a masonry wall's plate, a framed wall's studs.</summary>
    private IReadOnlyList<Point2D> OnPlates(Roof roof)
    {
        IReadOnlyList<Point2D> outline = roof.Boundary;
        for (var i = 0; i < outline.Count && i < roof.Edges.Count; i++)
        {
            var inward = (outline[(i + 1) % outline.Count] - outline[i]).NormalisedOrDefault(Vector2D.UnitX).PerpendicularLeft();
            if (Feet(roof)[i].Outer > 1) outline = RoofJoin.MovedEdge(outline, i, inward * Feet(roof)[i].Outer);
        }

        return outline;
    }

    /// <summary>The masonry walls under a pitched roof's eaves, each with the line of its inner leaf's inside face and which way is out.</summary>
    private IEnumerable<(Wall Wall, WallType Type, double Face, double Out, double Leaf)> MasonryUnderEaves(Roof roof)
    {
        var inside = OverWalls(roof);
        foreach (var carrier in _carriers.Where(carrier => carrier.Masonry))
        {
            if (carrier.Element is not Wall { IsCurved: false } wall || _document.GetWallType(wall) is not { } type || SlabFramings.Core(_document, type) is not { } core) continue;
            var half = type.Structure.TotalWidth / 2;
            var middle = wall.Length / 2;
            var (outer, inner) = (wall.PointAt(type.Structure, middle, half + 100), wall.PointAt(type.Structure, middle, -half - 100));
            var way = wall.PointAt(type.Structure, wall.Length, 0) - wall.PointAt(type.Structure, 0, 0);

            // Along an eave: the roof falling square to it there, out past it.
            var plane = roof.Surface(_document).FaceAt(wall.PointAt(type.Structure, middle, 0))?.Plane;
            if (plane is not { Rise: > 0.02 } slope || Math.Abs(new Vector2D(slope.A, slope.B).Dot(way.NormalisedOrDefault(Vector2D.UnitX))) > 0.01 * slope.Rise) continue;
            var (onOuter, onInner) = (Polygon2D.Contains(inside, outer), Polygon2D.Contains(inside, inner));
            if (onOuter == onInner) continue;
            yield return onInner ? (wall, type, core.Inner, 1, core.InnerLeaf) : (wall, type, core.Outer, -1, core.OuterLeaf);
        }
    }

    /// <summary>
    /// The plate each masonry wall's rafters stand on, on its inner leaf, flush with its inside, its top where they come down to it at its
    /// outer edge: they are not notched over it.
    /// </summary>
    private void Plate(Roof roof)
    {
        var plate = PlateSection;
        var surface = roof.Surface(_document);
        var total = _document.FindType<SlabType>(roof.TypeId)!.Structure.TotalWidth;
        foreach (var (wall, type, face, way, leaf) in MasonryUnderEaves(roof))
        {
            var width = Math.Min(plate.Depth, leaf);
            var (a, b) = (wall.PointAt(type.Structure, 0, face + way * width / 2), wall.PointAt(type.Structure, wall.Length, face + way * width / 2));
            var edge = wall.PointAt(type.Structure, wall.Length / 2, face + way * width);
            var level = surface.FaceAt(edge)?.Plane is { } plane ? plane.HeightAt(edge) + (total - _start - _section.Depth) * plane.VerticalStretch : wall.GetTopElevation(_document);
            _members.Add(new FrameMember(FrameRole.WallPlate, plate, a.DistanceTo(b), a, b, Band(a, b, width / 2, width / 2)) { Level = level, Flat = true });
        }
    }

    /// <summary>
    /// The ceiling joists, each beside a pair of rafters from wall to wall where the rafters come down on them, its ends down to where they
    /// come under the rafters' tops; and the collars, across every pair or every few - no more than 4 ft apart - a third of the way down from the ridge.
    /// </summary>
    private void Tie(Roof roof, RoofSurface surface, IReadOnlyList<Crease> creases)
    {
        var total = _document.FindType<SlabType>(roof.TypeId)!.Structure.TotalWidth;
        var size = _framing.TieSize;
        var covered = new List<IReadOnlyList<Point2D>>();
        var plates = OnPlates(roof);
        var inside = new List<PolygonBoolean.Region> { Plain(plates) };
        bool OnPlate(Point2D end) => Enumerable.Range(0, plates.Count).Any(k => Line2D.DistanceFromSegment(end, plates[k], plates[(k + 1) % plates.Count]) < 150);
        var masonry = MasonryUnderEaves(roof).ToList();
        foreach (var ridge in creases.Where(crease => crease.Kind == LineKind.Ridge).OrderByDescending(crease => crease.From.DistanceTo(crease.To)))
        {
            var sides = surface.Facets.Where(facet => facet.Plane.Rise > 0.02 && Along(facet.Outline, ridge)).Take(2).ToList();
            if (sides.Count < 2) continue;

            var one = sides[0].Plane;
            var up = new Vector2D(one.A / one.Rise, one.B / one.Rise);
            var origin = SetOut(roof, sides[0], up, creases);
            var face = Faced(origin, up.PerpendicularLeft() * -1, up, 1, new List<PolygonBoolean.Region> { Plain(sides[0].Outline), Plain(sides[1].Outline) });
            var rafters = _members.Where(member => member.Role is FrameRole.Rafter or FrameRole.Trimmer && Math.Abs((member.To - member.From).NormalisedOrDefault(up).Dot(up)) > 0.999).ToList();
            double Top(RoofPlane plane, double t, double s) => plane.HeightAt(face.At(t, s)) + (total - _start) * plane.VerticalStretch;

            // Beside every rafter place across the building between the two eaves, whichever faces it is under there.
            var (low, high) = (FootOf(roof, sides[0]), FootOf(roof, sides[1]));
            var (floor, last) = (Math.Max(low, high), double.NegativeInfinity);
            if (_framing.Ties is RafterTies.CeilingJoists or RafterTies.CeilingJoistsAndCollarTies && Math.Abs(low - high) < 100)
            {
                var region = inside;
                foreach (var done in covered) region = Less(region, done);
                var top = floor + size.Depth;
                for (var t = Math.Ceiling((face.Reach.T0 - 1) / _spacing) * _spacing; t <= face.Reach.T1 + 1; t += _spacing)
                {
                    var (t0, t1) = (t + _b / 2, t + _b / 2 + size.Thickness);
                    foreach (var outline in Within(region, face.Box(t0, t1, face.Reach.S0, face.Reach.S1)))
                    {
                        var (s0, s1) = Extent(outline, face.S);

                        // Onto the plate, not out over a masonry wall's cavity; and in to where the rafter's top has come up over it.
                        foreach (var (wall, type, inner, way, leaf) in masonry)
                        {
                            var (a, b) = (wall.PointAt(type.Structure, 0, inner + way * Math.Min(100, leaf)), wall.PointAt(type.Structure, wall.Length, inner + way * Math.Min(100, leaf)));
                            if (!Line2D.TryIntersect(new Line2D(face.At((t0 + t1) / 2, 0), face.V), Line2D.Through(a, b), out var at) || Line2D.DistanceFromSegment(at, a, b) > 300) continue;
                            var s = face.S(at);
                            if (Math.Abs(s - s0) < 600) s0 = Math.Max(s0, s);
                            if (Math.Abs(s - s1) < 600) s1 = Math.Min(s1, s);
                        }

                        double In(double s, int into)
                        {
                            for (var step = 0; step < 400 && Highest(surface, face.At((t0 + t1) / 2, s), total) < top; step++) s += into * 5;
                            return s;
                        }

                        (s0, s1) = (In(s0, 1), In(s1, -1));
                        if (s1 - s0 < 600) continue;

                        // An end short of what the rafters stand on comes back onto the last wall it crosses, to be carried there.
                        var middle = (t0 + t1) / 2;
                        var crossed = _carriers.Where(carrier => carrier.Element is Wall).SelectMany(carrier => Polygon2D.Clip(face.At(middle, s0), face.At(middle, s1), carrier.Footprint, inside: true))
                            .Select(piece => (From: Math.Min(face.S(piece.Item1), face.S(piece.Item2)), To: Math.Max(face.S(piece.Item1), face.S(piece.Item2)))).ToList();
                        if (!OnPlate(face.At(middle, s1)) && crossed.Where(piece => piece.To < s1 - 1 && piece.To > s0 + 600).Select(piece => piece.To).DefaultIfEmpty(double.NaN).Max() is var back && !double.IsNaN(back)) s1 = back;
                        if (!OnPlate(face.At(middle, s0)) && crossed.Where(piece => piece.From > s0 + 1 && piece.From < s1 - 600).Select(piece => piece.From).DefaultIfEmpty(double.NaN).Min() is var on && !double.IsNaN(on)) s0 = on;

                        // Under the rafters the whole way, not through a lower roof between; held where it comes onto what they stand on.
                        var (from, to) = (face.At(middle, s0), face.At(middle, s1));
                        var steps = (int)Math.Ceiling((s1 - s0) / 200);
                        if (Enumerable.Range(0, steps + 1).Any(k => Highest(surface, face.At((t0 + t1) / 2, s0 + (s1 - s0) * k / steps), total) < top - 1)) continue;
                        _members.Add(new FrameMember(FrameRole.CeilingJoist, size, s1 - s0, from, to, face.Box(t0, t1, s0, s1)) { Level = top, FromHeld = OnPlate(from), ToHeld = OnPlate(to) });
                    }
                }

                covered.Add(face.Box(face.Reach.T0 - 1, face.Reach.T1 + 1, face.Reach.S0, face.Reach.S1));
            }

            if (_framing.Ties is not (RafterTies.CollarTies or RafterTies.CeilingJoistsAndCollarTies)) continue;
            var every = Math.Max(1, (int)Math.Floor(1219.5 / _spacing));
            var under = surface.HeightAt(ridge.From.MidpointTo(ridge.To));
            var bottom = floor + (under - floor) * 2 / 3;
            var two = sides[1].Plane;
            foreach (var rafter in rafters.Where(rafter => Polygon2D.Contains(sides[0].Outline, rafter.From.MidpointTo(rafter.To))).OrderBy(rafter => face.T(rafter.From)))
            {
                var t = face.T(rafter.From);
                if (t < last + _spacing * every - 1) continue;

                // Its fellow over the ridge.
                if (!rafter.ToHeld || Line2D.DistanceFromSegment(rafter.To, ridge.From, ridge.To) > 2 * _b
                    || !rafters.Any(other => Polygon2D.Contains(sides[1].Outline, other.From.MidpointTo(other.To)) && Math.Abs(face.T(other.From) - t) < _b && Line2D.DistanceFromSegment(other.To, ridge.From, ridge.To) < 2 * _b)) continue;
                var (t0, t1) = (t - _b / 2 - size.Thickness, t - _b / 2);
                var centre = (t0 + t1) / 2;
                if (centre < face.Reach.T0 || centre > face.Reach.T1) continue;

                // Each end where the rafter's top comes down to the collar's.
                var top = bottom + size.Depth;
                var ridgeAt = face.S(ridge.From);
                var s0 = ridgeAt - (Top(one, centre, ridgeAt) - top) / one.Rise;
                var s1 = ridgeAt + (Top(two, centre, ridgeAt) - top) / two.Rise;
                if (s1 - s0 < 300) continue;
                _members.Add(new FrameMember(FrameRole.CollarTie, size, s1 - s0, face.At(centre, s0), face.At(centre, s1), face.Box(t0, t1, s0, s1)) { Level = top, FromHeld = true, ToHeld = true });
                last = t;
            }
        }
    }

    /// <summary>The top of the layer the rafters are in, over a point.</summary>
    private double Highest(RoofSurface surface, Point2D at, double total) =>
        surface.FaceAt(at)?.Plane is { } plane ? plane.HeightAt(at) + (total - _start) * plane.VerticalStretch : double.MinValue;

    /// <summary>The height a face's rafters come down to on the wall at its eave.</summary>
    private double FootOf(Roof roof, RoofFacet facet)
    {
        for (var i = 0; i < roof.Boundary.Count && i < roof.Edges.Count; i++)
        {
            var middle = roof.Boundary[i].MidpointTo(roof.Boundary[(i + 1) % roof.Boundary.Count]);
            if (roof.Edges[i].DefinesSlope && Enumerable.Range(0, facet.Outline.Count).Any(k => Line2D.DistanceFromSegment(middle, facet.Outline[k], facet.Outline[(k + 1) % facet.Outline.Count]) < 1))
                return Feet(roof)[i].Level;
        }

        return roof.BaseElevation(_document);
    }

    // ---- lengths ------------------------------------------------------------------------------

    /// <summary>
    /// The timbers cut to lengths they are sold in: a joist, a rafter or a ceiling joist too long for one over what holds it up, each piece
    /// as long as it can be; a ridge, a plate or a rim anywhere. One with nothing under it to be joined over is left whole.
    /// </summary>
    private IReadOnlyList<FrameMember> Split()
    {
        var cut = new List<FrameMember>();
        foreach (var member in _members)
        {
            if (member.Length <= Stock + 0.5)
            {
                cut.Add(member);
                continue;
            }

            var whole = member.PlanLength;
            var most = Stock / Math.Max(1, member.Length / whole);
            var places = new List<double>();
            if (member.Role is FrameRole.RimJoist or FrameRole.RidgeBoard or FrameRole.WallPlate or FrameRole.Purlin)
                for (var at = most; at < whole - 1; at += most) places.Add(at);
            else
            {
                var (underside, depth) = SlabFramings.Stands(_document, _slab, member);
                var middles = SlabFramings.Held(_carriers, member.From, member.To, underside, depth).Select(held => (held.From + held.To) / 2).ToList();
                var from = 0.0;
                while (whole - from > most + 0.5 && middles.Where(at => at > from + Shortest && at <= from + most).DefaultIfEmpty(-1).Max() is var next and > 0)
                {
                    places.Add(next);
                    from = next;
                }
            }

            if (places.Count == 0)
            {
                cut.Add(member);
                continue;
            }

            var way = (member.To - member.From).NormalisedOrDefault(Vector2D.UnitX);
            var ends = places.Prepend(0).Append(whole).ToList();
            for (var i = 0; i + 1 < ends.Count; i++)
            {
                var (from, to) = (ends[i], ends[i + 1]);
                var (a, b) = (member.From + way * from, member.From + way * to);
                var reach = member.Section.Depth + _b;
                var part = PolygonBoolean.Combine(member.Outline, Band(member.From + way * (i == 0 ? -reach : from), member.From + way * (i + 2 == ends.Count ? whole + reach : to), reach, reach), BooleanOperation.Intersection)
                    .OrderByDescending(region => region.Area).Select(region => region.Outer).FirstOrDefault();
                if (part is null) continue;
                cut.Add(member with
                {
                    Length = member.Length * (to - from) / whole, From = a, To = b, Outline = part,
                    FromHeld = i > 0 || member.FromHeld, ToHeld = i + 2 < ends.Count || member.ToHeld, Plate = i == 0 ? member.Plate : null
                });
            }
        }

        return cut;
    }
}
