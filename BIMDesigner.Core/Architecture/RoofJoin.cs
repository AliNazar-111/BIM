using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// Roofs meeting roofs (specification section 3.3; Revit's Join/Unjoin Roof and Dormer
/// Opening): how a dormer is built with walls.
///
/// The dormer's roof is joined to the roof it comes out of: one of its edges is carried back
/// until the dormer is buried in the main roof along it, and wherever it then runs into the
/// main roof it is trimmed - cut away where it is under the main roof's top, and stood on that
/// top where it is partly in it. The two meet in valleys, as built. Then the main roof is opened
/// for the dormer: cut away under the dormer's roof, between the walls that carry it, so the
/// room below runs on up into the dormer.
///
/// Everything is worked out from planes: each face of a roof is a plane, so where one roof is
/// above another is a half-plane in plan, and the cuts are exact.
/// </summary>
public static class RoofJoin
{
    /// <summary>Pieces smaller than this, mm², are slivers left by cutting, not roof.</summary>
    private const double MinimumArea = 100;

    /// <summary>The roof a roof is joined to, while it still exists.</summary>
    public static Roof? JoinedTarget(BimDocument document, Roof roof) =>
        roof.JoinedTo is { } id
            ? document.All<Roof>().FirstOrDefault(other => other.Id == id && !ReferenceEquals(other, roof))
            : null;

    /// <summary>Each face of a roof: its outline in plan, its top - the weathering surface - and its underside.</summary>
    private static List<(IReadOnlyList<Point2D> Outline, RoofPlane Top, RoofPlane Under)> Faces(BimDocument document, Roof roof)
    {
        var thickness = document.FindType<SlabType>(roof.TypeId)?.Thickness ?? 0;

        return roof.Surface(document).Facets
            .Select(facet => (facet.Outline, Lift(facet.Plane, thickness * facet.Plane.VerticalStretch), facet.Plane))
            .ToList();
    }

    private static RoofPlane Lift(RoofPlane plane, double by) => new(plane.A, plane.B, plane.C + by, plane.Eave + by);

    private static List<PolygonBoolean.Region> Region(IReadOnlyList<Point2D> outline) =>
        new() { new PolygonBoolean.Region(outline, Array.Empty<IReadOnlyList<Point2D>>()) };

    private static List<PolygonBoolean.Region> Intersect(List<PolygonBoolean.Region> regions, IReadOnlyList<Point2D> outline)
    {
        var inside = new List<PolygonBoolean.Region>();
        foreach (var region in regions)
            inside.AddRange(PolygonBoolean.Combine(region.Outer, outline, BooleanOperation.Intersection));

        return inside;
    }

    private static IEnumerable<IReadOnlyList<Point2D>> Outlines(IEnumerable<PolygonBoolean.Region> regions) =>
        regions.SelectMany(Simple).Where(outline => Polygon2D.Area(outline) > MinimumArea);

    /// <summary>
    /// A region as outlines without holes, which is what a piece of roof is built from: one with
    /// a hole in it - an opening in the middle of a face - is cut in two across the hole.
    /// </summary>
    private static IEnumerable<IReadOnlyList<Point2D>> Simple(PolygonBoolean.Region region) =>
        PolygonBoolean.WithoutHoles(region);

    /// <summary>Every point of two roofs, so a cut can be made big enough to cover both.</summary>
    private static IReadOnlyList<Point2D> Extent(Roof a, Roof b) => a.Boundary.Concat(b.Boundary).ToList();

    // ---- trimming a joined roof ---------------------------------------------------------

    /// <summary>
    /// A joined roof's pieces, trimmed against the roof it is joined to: whole where they are
    /// clear above its top, stood on its top where they are partly in it, gone where they are
    /// under it. Pieces not over it at all are untouched.
    /// </summary>
    public static IReadOnlyList<RoofPiece> Trim(BimDocument document, Roof roof, IReadOnlyList<RoofPiece> pieces)
    {
        if (JoinedTarget(document, roof) is not { } target) return pieces;

        var faces = Faces(document, target);
        var extent = Extent(roof, target);
        var trimmed = new List<RoofPiece>();

        foreach (var piece in pieces)
        {
            var remaining = Region(piece.Outline);

            foreach (var (outline, top, _) in faces)
            {
                var over = Intersect(remaining, outline);
                if (over.Count == 0) continue;

                remaining = RoofShape.Subtract(remaining, new PolygonBoolean.Region(outline, Array.Empty<IReadOnlyList<Point2D>>()));

                // Clear of the roof below: whole.
                foreach (var part in Outlines(RoofShape.Clip(over, top, piece.Bottom, extent)))
                    trimmed.Add(piece with { Outline = part });

                // Partly in it: standing on its top.
                var standing = RoofShape.Clip(RoofShape.Clip(over, top, piece.Top, extent), piece.Bottom, top, extent);
                foreach (var part in Outlines(standing))
                    trimmed.Add(piece with { Outline = part, Bottom = top });
            }

            foreach (var part in Outlines(remaining))
                trimmed.Add(piece with { Outline = part });
        }

        return trimmed;
    }

    /// <summary>
    /// What of a joined roof shows from above, in plan: its faces where they are above the roof
    /// it is joined to, and wherever they are not over it. The edge of it is the valley where
    /// the two meet. A roof joined to nothing shows all of itself.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<Point2D>> Visible(BimDocument document, Roof roof)
    {
        if (JoinedTarget(document, roof) is not { } target) return new[] { roof.Boundary };

        var faces = Faces(document, target);
        var extent = Extent(roof, target);
        var shown = new List<PolygonBoolean.Region>();

        foreach (var (outline, top, _) in Faces(document, roof))
        {
            var remaining = Region(outline);

            foreach (var (other, otherTop, _) in faces)
            {
                var over = Intersect(remaining, other);
                if (over.Count == 0) continue;

                remaining = RoofShape.Subtract(remaining, new PolygonBoolean.Region(other, Array.Empty<IReadOnlyList<Point2D>>()));
                shown.AddRange(RoofShape.Clip(over, otherTop, top, extent));
            }

            shown.AddRange(remaining);
        }

        return Union(Outlines(shown)).ToList();
    }

    /// <summary>Overlapping and touching outlines joined into as few as they make.</summary>
    private static IEnumerable<IReadOnlyList<Point2D>> Union(IEnumerable<IReadOnlyList<Point2D>> outlines)
    {
        var merged = new List<IReadOnlyList<Point2D>>();

        foreach (var outline in outlines)
        {
            var pending = outline;
            var kept = new List<IReadOnlyList<Point2D>>();

            foreach (var region in merged)
            {
                var union = PolygonBoolean.Combine(region, pending, BooleanOperation.Union);
                if (union.Count == 1)
                {
                    pending = union[0].Outer;
                    continue;
                }

                kept.Add(region);
            }

            kept.Add(pending);
            merged = kept;
        }

        return merged;
    }

    // ---- dormer openings ------------------------------------------------------------------

    /// <summary>
    /// The holes cut in a roof for its dormers: under each dormer's roof, where its underside is
    /// above this roof's top, and between the inside faces of the walls whose tops carry it.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<Point2D>> Openings(BimDocument document, Roof roof, RoofWindow? exceptWindow = null) =>
        Openings(document, roof, exceptWindow, trimmed: false);

    /// <summary>
    /// Its holes, as <see cref="Openings(BimDocument, Roof, RoofWindow?)"/> - and, trimmed, what is
    /// cut off it besides as it is built: back from the curtain walls in front of it, its lips past
    /// the walls rising over it, what is beyond the walls dividing it. Those are no holes in it, to
    /// be drawn or measured as holes, but they are not built.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<Point2D>> Openings(BimDocument document, Roof roof, RoofWindow? exceptWindow, bool trimmed)
    {
        // The holes drawn in its sketch, those its roof windows and the shafts through it cut,
        // then those cut for its dormers.
        var openings = roof.Openings.Select(opening => opening.Points).ToList();
        openings.AddRange(RoofWindows.Holes(document, roof, exceptWindow));
        openings.AddRange(Shafts.Holes(document, roof));
        openings.AddRange(Chimneys.Holes(document, roof));
        openings.AddRange(Stairs.Holes(document, roof));

        if (trimmed) openings.AddRange(Trimmings(document, roof));

        foreach (var id in roof.DormerOpenings)
        {
            if (document.All<Roof>().FirstOrDefault(other => other.Id == id && !ReferenceEquals(other, roof)) is not { } dormer)
                continue;

            openings.AddRange(OpeningFor(document, roof, dormer));
        }

        return openings;
    }

    /// <summary>What is cut off a roof round its edge: a flat one walked on as a floor back from the curtain walls in front of it, any one its lips past the walls rising above it.</summary>
    private static IEnumerable<IReadOnlyList<Point2D>> Trimmings(BimDocument document, Roof roof)
    {
        if (FloorSurfaces.IsStoodOn(document, roof))
            foreach (var (wall, body) in SlabEdges.CurtainWallsAt(document, roof)) yield return SlabEdges.Slot(wall, body, SlabEdges.SafingGap);
        foreach (var lip in SlabEdges.Lips(document, roof)) yield return lip;
        foreach (var beyond in SlabEdges.Beyond(document, roof)) yield return beyond;
    }

    private static IEnumerable<IReadOnlyList<Point2D>> OpeningFor(BimDocument document, Roof roof, Roof dormer)
    {
        var extent = Extent(roof, dormer);
        var faces = Faces(document, roof);
        var under = new List<PolygonBoolean.Region>();

        // Where the dormer's underside is clear above this roof's top: the space the dormer makes.
        foreach (var (outline, _, underside) in Faces(document, dormer))
        {
            foreach (var (other, top, _) in faces)
            {
                var over = Intersect(Region(outline), other);
                if (over.Count > 0) under.AddRange(RoofShape.Clip(over, top, underside, extent));
            }
        }

        var space = Union(Outlines(under)).ToList();
        if (space.Count == 0) yield break;

        var middle = Centroid(space.OrderByDescending(Polygon2D.Area).First());

        // Between the walls that carry the dormer: on the inside of each one's inner face.
        var region = space.Select(outline => new PolygonBoolean.Region(outline, Array.Empty<IReadOnlyList<Point2D>>())).ToList();
        foreach (var wall in document.Walls.Where(wall => wall.TopAttachedTo == dormer.Id && !wall.IsCurved))
        {
            if (document.GetWallType(wall) is not { } type) continue;

            var half = type.Structure.TotalWidth / 2;
            var centre = wall.PointAt(type.Structure, 0, 0);
            var toFace = wall.PointAt(type.Structure, 0, half) - centre;
            var inner = (middle - centre).Dot(toFace) >= 0 ? half : -half;

            var from = wall.PointAt(type.Structure, 0, inner);
            var to = wall.PointAt(type.Structure, wall.Length, inner);
            region = Intersect(region, HalfPlane(from, to, middle, extent));
        }

        foreach (var outline in Outlines(region)) yield return outline;
    }

    /// <summary>The side of the line through two points that a point is on, as a rectangle far bigger than both roofs.</summary>
    private static IReadOnlyList<Point2D> HalfPlane(Point2D from, Point2D to, Point2D inside, IReadOnlyList<Point2D> extent)
    {
        var along = (to - from).NormalisedOrDefault(Vector2D.UnitX);
        var across = along.PerpendicularLeft();
        if ((inside - from).Dot(across) < 0) across = -across;

        var reach = extent.Select(point => point.DistanceTo(from)).DefaultIfEmpty(0).Max() * 4 + 10000;
        return new[]
        {
            from - along * reach, from + along * reach,
            from + along * reach + across * reach, from - along * reach + across * reach
        };
    }

    private static Point2D Centroid(IReadOnlyList<Point2D> outline) =>
        new(outline.Average(point => point.X), outline.Average(point => point.Y));

    /// <summary>A roof's pieces with its openings - drawn, cut for dormers, square to its face - cut out of them.</summary>
    public static IReadOnlyList<RoofPiece> Open(BimDocument document, Roof roof, IReadOnlyList<RoofPiece> pieces)
    {
        // Those cut square to the face go through the build-up their own way; the rest straight down.
        var square = roof.Openings.Where(opening => opening.Square).Select(opening => opening.Points).ToList();
        var openings = Openings(document, roof, null, trimmed: true)
            .Where(opening => !square.Any(hole => ReferenceEquals(hole, opening))).ToList();
        if (openings.Count == 0 && square.Count == 0) return pieces;

        var holes = square.Select(outline => SquareHole.Of(document, roof, outline)).ToList();
        var cut = new List<RoofPiece>();
        foreach (var piece in pieces)
        {
            var remaining = Region(piece.Outline);
            foreach (var opening in openings)
                remaining = RoofShape.Subtract(remaining, new PolygonBoolean.Region(opening, Array.Empty<IReadOnlyList<Point2D>>()));

            var wedges = new List<RoofPiece>();
            foreach (var hole in holes) remaining = hole.Cut(piece, remaining, wedges);

            foreach (var part in Outlines(remaining)) cut.Add(piece with { Outline = part });
            cut.AddRange(wedges);
        }

        return cut;
    }

    /// <summary>
    /// An opening cut square to a roof's face. Its outline is where it is on the top; going down
    /// through the build-up, square to the slope, it moves up the slope - by the depth times the
    /// sine and cosine of the pitch, measured down in plan. A rectangle with its sides up and
    /// across the slope is cut exactly: its sides straight down, its head and sill square to the
    /// slope, left as wedges of each layer they pass through. Any other shape is cut layer by
    /// layer, each where the opening is at the middle of the layer.
    /// </summary>
    private sealed record SquareHole(
        IReadOnlyList<Point2D> Outline, RoofPlane Top, Point2D Middle, Vector2D Up, double Rise,
        (double Sill, double Head, double Left, double Right)? Box)
    {
        public static SquareHole Of(BimDocument document, Roof roof, IReadOnlyList<Point2D> outline)
        {
            var middle = Centroid(outline);
            var surface = roof.Surface(document);
            var under = surface.FaceAt(middle)?.Plane ?? new RoofPlane(0, 0, surface.HeightAt(middle), double.MinValue);
            var top = Lift(under, roof.Thickness(document) * under.VerticalStretch);
            if (under.Rise < 1e-6) return new SquareHole(outline, top, middle, Vector2D.UnitX, 0, null);

            // Measured up the slope and across it from its middle; a rectangle square to the slope if every corner is a corner of that box.
            var up = new Vector2D(under.A / under.Rise, under.B / under.Rise);
            var across = up.PerpendicularLeft();
            var along = outline.Select(point => (point - middle).Dot(up)).ToList();
            var aside = outline.Select(point => (point - middle).Dot(across)).ToList();
            var box = (Sill: along.Min(), Head: along.Max(), Left: aside.Min(), Right: aside.Max());
            var rectangle = outline.Count == 4 && Enumerable.Range(0, 4).All(i =>
                Math.Min(Math.Abs(along[i] - box.Sill), Math.Abs(along[i] - box.Head)) < 1 &&
                Math.Min(Math.Abs(aside[i] - box.Left), Math.Abs(aside[i] - box.Right)) < 1);

            return new SquareHole(outline, top, middle, up, under.Rise, rectangle ? box : null);
        }

        /// <summary>A piece with the hole cut from it, and the wedges of it left under the sill and over the head.</summary>
        public List<PolygonBoolean.Region> Cut(RoofPiece piece, List<PolygonBoolean.Region> remaining, List<RoofPiece> wedges)
        {
            if (Rise == 0) return RoofShape.Subtract(remaining, Hole(Outline));

            // How far up the slope it has moved at the top of the layer, and at its bottom.
            var shift = Rise / (1 + Rise * Rise);
            var atTop = (Top.HeightAt(Middle) - piece.Top.HeightAt(Middle)) * shift;
            var atBottom = (Top.HeightAt(Middle) - piece.Bottom.HeightAt(Middle)) * shift;

            var parallel = Parallel(piece.Top) && Parallel(piece.Bottom);
            if (Box is not { } box || !parallel || box.Sill + atBottom > box.Head + atTop)
                return RoofShape.Subtract(remaining, Hole(Outline.Select(point => point + Up * ((atTop + atBottom) / 2)).ToList()));

            // Under the sill's slope, between where it leaves the top of the layer and reaches its
            // bottom; over the head's; and straight through between them.
            var sill = Intersect(remaining, Rectangle(box.Sill + atTop, box.Sill + atBottom, box.Left, box.Right));
            var head = Intersect(remaining, Rectangle(box.Head + atTop, box.Head + atBottom, box.Left, box.Right));
            wedges.AddRange(Outlines(sill).Select(outline => piece with { Outline = outline, Top = SquareAt(box.Sill) }));
            wedges.AddRange(Outlines(head).Select(outline => piece with { Outline = outline, Bottom = SquareAt(box.Head) }));
            return RoofShape.Subtract(remaining, Hole(Rectangle(box.Sill + atTop, box.Head + atBottom, box.Left, box.Right)));
        }

        private bool Parallel(RoofPlane plane) => Math.Abs(plane.A - Top.A) < 1e-9 && Math.Abs(plane.B - Top.B) < 1e-9;

        /// <summary>The plane square to the face through the line across it where the top is this far up the slope.</summary>
        private RoofPlane SquareAt(double up)
        {
            // Falling 1 in the pitch's tangent going up the slope from that line.
            var height = Top.HeightAt(Middle) + Rise * up;
            var a = -Up.X / Rise;
            var b = -Up.Y / Rise;
            var at = Middle + Up * up;
            return new RoofPlane(a, b, height - a * at.X - b * at.Y, double.MinValue);
        }

        private IReadOnlyList<Point2D> Rectangle(double from, double to, double left, double right)
        {
            var across = Up.PerpendicularLeft();
            return new[]
            {
                Middle + Up * from + across * left, Middle + Up * to + across * left,
                Middle + Up * to + across * right, Middle + Up * from + across * right
            };
        }

        private static PolygonBoolean.Region Hole(IReadOnlyList<Point2D> outline) => new(outline, Array.Empty<IReadOnlyList<Point2D>>());
    }

    /// <summary>
    /// The area of a roof's covering, face by face, less what a join trims away and what its
    /// dormer openings take out.
    /// </summary>
    public static double SlopingArea(BimDocument document, Roof roof) =>
        CutFacets(document, roof).Sum(facet => facet.Area * facet.Plane.VerticalStretch);

    /// <summary>
    /// A roof's faces as built: trimmed to where it shows, when it is joined to another roof,
    /// and with its openings - drawn or cut for dormers - taken out. What is exported and
    /// quantified, rather than the faces its outline alone would give.
    /// </summary>
    public static IReadOnlyList<RoofFacet> CutFacets(BimDocument document, Roof roof)
    {
        var surface = roof.Surface(document);
        var openings = Openings(document, roof, null, trimmed: true);
        if (JoinedTarget(document, roof) is null && openings.Count == 0) return surface.Facets;

        return Cut(document, roof, openings).SelectMany(face => Outlines(face.Regions).Select(outline => face.Facet with { Outline = outline })).ToList();
    }

    /// <summary>
    /// A roof's faces to its edges as built - trimmed where it runs into another, its lips cut off - but with nothing taken out for what
    /// opens it: what its rafters are laid across, the openings framed round after (round 251).
    /// </summary>
    internal static IReadOnlyList<(RoofFacet Facet, List<PolygonBoolean.Region> Regions)> WholeFaces(BimDocument document, Roof roof) =>
        Cut(document, roof, Trimmings(document, roof).ToList());

    /// <summary>Each face trimmed to where it shows, and less some outlines.</summary>
    private static IReadOnlyList<(RoofFacet Facet, List<PolygonBoolean.Region> Regions)> Cut(BimDocument document, Roof roof, IReadOnlyList<IReadOnlyList<Point2D>> openings)
    {
        var shown = JoinedTarget(document, roof) is null ? null : Visible(document, roof);
        var cut = new List<(RoofFacet, List<PolygonBoolean.Region>)>();
        foreach (var facet in roof.Surface(document).Facets)
        {
            var remaining = Region(facet.Outline);
            if (shown is not null)
            {
                var visible = new List<PolygonBoolean.Region>();
                foreach (var outline in shown) visible.AddRange(Intersect(remaining, outline));
                remaining = visible;
            }

            foreach (var opening in openings)
                remaining = RoofShape.Subtract(remaining, new PolygonBoolean.Region(opening, Array.Empty<IReadOnlyList<Point2D>>()));

            cut.Add((facet, remaining));
        }

        return cut;
    }

    // ---- joining ----------------------------------------------------------------------------

    /// <summary>
    /// Joins a roof to another - Revit's Join Roof: the edge given is carried straight back, its
    /// neighbours running on with it, until the roof is buried in the other along it; then the
    /// roof is trimmed where it runs in. One step to undo. Null, with the reason, when the roof
    /// could never meet the other - it is higher than the other roof anywhere it could reach.
    /// </summary>
    public static IUndoableCommand? Join(BimDocument document, Roof roof, int edge, Roof target, out string? problem)
    {
        problem = null;
        var boundary = roof.Boundary;
        var count = boundary.Count;

        if (ReferenceEquals(roof, target) || roof.IsExtrusion || count < 3 || edge < 0 || edge >= count)
        {
            problem = "Pick an edge of a roof drawn by footprint, then the roof it should run back into.";
            return null;
        }

        if (CarriedBack(document, roof, boundary, edge, target) is { } final)
            return new CompositeCommand("Join Roof", new IUndoableCommand[]
            {
                new SetRoofSketchCommand(roof, final, roof.Edges, roof.SlopeArrows, "Join Roof"),
                new SetRoofJoinCommand(roof, target.Id)
            });

        problem = "That roof never meets the other one going back from that edge: it stays above it. " +
                  "Pick the edge that faces the roof it should run into, or lower the roof.";
        return null;
    }

    /// <summary>
    /// Joins a roof by extrusion to another roof - a gabled or barrel roof running into the main
    /// roof: its end nearer a point - the end clicked - carried on across until its whole profile is
    /// buried under the other roof's top, a little further so the trim meets it rather than the
    /// end, and the two joined, so it is trimmed where it runs in and meets it in valleys. Null,
    /// with why, where it never meets it.
    /// </summary>
    public static IUndoableCommand? JoinExtrusion(BimDocument document, Roof roof, Point2D near, Roof target, out string? problem)
    {
        problem = null;
        if (ReferenceEquals(roof, target) || roof.Extrusion is not { } extrusion)
        {
            problem = "Pick a roof by extrusion, then the roof it should run into.";
            return null;
        }

        // The end nearer the click, carried on away from the other.
        var middle = (extrusion.Points.First().X + extrusion.Points.Last().X) / 2;
        var atEnd = extrusion.At(middle, extrusion.End).DistanceTo(near) <= extrusion.At(middle, extrusion.Start).DistanceTo(near);
        var thickness = document.FindType<SlabType>(roof.TypeId)?.Thickness ?? 0;
        var bottom = roof.BaseElevation(document);

        bool Buried(double across) => extrusion.Points.All(point =>
        {
            var at = extrusion.At(point.X, across);
            return target.Contains(at) && bottom + point.Y + thickness < target.TopAt(document, at) - 1;
        });

        for (var reach = 0.0; reach <= 40000; reach += 100)
        {
            var across = atEnd ? extrusion.End + reach : extrusion.Start - reach;
            if (!Buried(across)) continue;

            var carried = atEnd ? extrusion.With(end: across + 100) : extrusion.With(start: across - 100);
            var was = extrusion;
            return new CompositeCommand("Join Roof", new IUndoableCommand[]
            {
                new Views.DelegateCommand("Join Roof", () => roof.SetExtrusion(carried), () => roof.SetExtrusion(was)),
                new SetRoofJoinCommand(roof, target.Id)
            });
        }

        problem = "That roof never runs into the other going on from that end: it stays above it. Pick the end facing the roof it should run into, or lower it.";
        return null;
    }

    /// <summary>
    /// A roof's outline with one edge carried back, outward, until the roof along it is buried
    /// in another roof - and a little further, so the trim, not the edge, is what meets it. Null
    /// when it never is.
    /// </summary>
    internal static List<Point2D>? CarriedBack(BimDocument document, Roof roof, IReadOnlyList<Point2D> boundary, int edge, Roof target)
    {
        var count = boundary.Count;
        var thickness = document.FindType<SlabType>(roof.TypeId)?.Thickness ?? 0;
        var anticlockwise = Polygon2D.SignedArea(boundary) >= 0;
        var outward = (boundary[(edge + 1) % count] - boundary[edge]).NormalisedOrDefault(Vector2D.UnitX).PerpendicularLeft() * (anticlockwise ? -1 : 1);

        for (var reach = 0.0; reach <= 40000; reach += 100)
        {
            var moved = Moved(boundary, edge, outward * reach);
            var surface = RoofShape.Build(moved, roof.Edges, roof.BaseElevation(document), roof.CutoffElevation(document),
                roof.SlopeArrows, e => roof.BearingInset(document, e));

            if (Buried(document, surface, thickness, moved[edge], moved[(edge + 1) % count], target))
                return Moved(boundary, edge, outward * (reach + 100));
        }

        return null;
    }

    /// <summary>The outline with one edge moved across by so much, its neighbours running on to meet it.</summary>
    internal static List<Point2D> MovedEdge(IReadOnlyList<Point2D> boundary, int edge, Vector2D by) => Moved(boundary, edge, by);

    /// <summary>The outline with one edge moved across, its neighbours running on to meet it where it now is.</summary>
    private static List<Point2D> Moved(IReadOnlyList<Point2D> boundary, int edge, Vector2D by)
    {
        var count = boundary.Count;
        var (a, b) = (boundary[edge] + by, boundary[(edge + 1) % count] + by);
        var moved = boundary.ToList();

        var before = (boundary[(edge - 1 + count) % count], boundary[edge]);
        var after = (boundary[(edge + 1) % count], boundary[(edge + 2) % count]);

        moved[edge] = Crossing(before.Item1, before.Item2, a, b) ?? a;
        moved[(edge + 1) % count] = Crossing(after.Item1, after.Item2, a, b) ?? b;
        return moved;
    }

    /// <summary>Whether a roof's top, all along an edge, is under the other roof's top - the edge buried in it.</summary>
    private static bool Buried(BimDocument document, RoofSurface surface, double thickness, Point2D from, Point2D to, Roof target)
    {
        var samples = Enumerable.Range(0, 21).Select(i => from + (to - from) * (i / 20.0)).ToList();

        // Where a ridge or valley crosses the edge, the roof's top has a corner - check there too.
        foreach (var (a, b) in surface.BreakLines)
            if (Crossing(from, to, a, b) is { } at && Line2D.DistanceFromSegment(at, from, to) < 1) samples.Add(at);

        foreach (var point in samples)
        {
            if (!target.Contains(point)) return false;

            var face = surface.FaceAt(point);
            var top = surface.HeightAt(point) + thickness * (face?.Plane.VerticalStretch ?? 1);
            if (top > target.TopAt(document, point) - 1) return false;
        }

        return true;
    }

    private static Point2D? Crossing(Point2D a0, Point2D a1, Point2D b0, Point2D b1)
    {
        var a = a1 - a0;
        var b = b1 - b0;
        var denominator = a.Cross(b);
        if (Math.Abs(denominator) <= a.Length * b.Length * 1e-9) return null;

        return a0 + a * ((b0 - a0).Cross(b) / denominator);
    }
}

/// <summary>Joins a roof to another, or unjoins it, as one undoable step.</summary>
public sealed class SetRoofJoinCommand : IUndoableCommand
{
    private readonly Roof _roof;
    private readonly Guid? _old;
    private readonly Guid? _new;

    public SetRoofJoinCommand(Roof roof, Guid? target)
    {
        _roof = roof;
        _old = roof.JoinedTo;
        _new = target;
    }

    public string Name => _new is null ? "Unjoin Roof" : "Join Roof";

    public void Redo() => _roof.JoinedTo = _new;

    public void Undo() => _roof.JoinedTo = _old;
}

/// <summary>Opens a roof for a dormer, or closes the opening again, as one undoable step.</summary>
public sealed class SetDormerOpeningCommand : IUndoableCommand
{
    private readonly Roof _roof;
    private readonly Guid _dormer;
    private readonly bool _open;

    public SetDormerOpeningCommand(Roof roof, Guid dormer, bool open)
    {
        _roof = roof;
        _dormer = dormer;
        _open = open;
    }

    public string Name => _open ? "Dormer Opening" : "Remove Dormer Opening";

    public void Redo() => Set(_open);

    public void Undo() => Set(!_open);

    private void Set(bool open)
    {
        _roof.DormerOpenings.Remove(_dormer);
        if (open) _roof.DormerOpenings.Add(_dormer);
    }
}
