using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Documents;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// The steel in a concrete frame (round 181): a beam's top and bottom bars and its closed links, a column's bars round its section and
/// the links that tie them, a slab's bars at centres each way in each face - cut round its openings - or its fabric. Laid at the nominal
/// cover a frame inside a building is designed to, 30 mm (BS EN 1992-1-1 4.4.1: cmin,dur 15 for exposure XC1, at least the bar for bond,
/// with Δcdev 10; ACI 318-19 Table 20.5.1.3.1 3/4 in for slabs and 1-1/2 in for beams and columns not exposed), as the design takes it.
/// </summary>
public static partial class Reinforcement
{
    /// <summary>The nominal cover to a concrete frame's outermost steel inside a building, mm.</summary>
    public const double CoverInside = 30;

    /// <summary>Whether a beam is one of concrete, a rectangle - the beams whose bars are laid here.</summary>
    public static bool IsConcrete(BimDocument document, Beam beam) =>
        Beams.TypeOf(document, beam) is { Material: BeamMaterial.Concrete, Section: BeamSection.Rectangular };

    /// <summary>Whether a column is one of concrete, a rectangle or a circle.</summary>
    public static bool IsConcrete(BimDocument document, Column column) =>
        document.FindType<ColumnType>(column.TypeId) is { StructuralMaterial: BeamMaterial.Concrete, Shape: ColumnShape.Rectangular or ColumnShape.Round };

    /// <summary>Whether a floor is a concrete slab: a plate, as the analysis takes one.</summary>
    public static bool IsConcrete(BimDocument document, Floor floor) => AnalyticalModel.IsPlate(document, floor);

    /// <summary>A concrete beam's, column's or slab's bars, laid into its cage.</summary>
    private static void Frame(BimDocument document, Element element, Cage steel)
    {
        var cover = CoverInside;
        switch (element)
        {
            case Beam beam when IsConcrete(document, beam) && beam.Length > 2 * cover:
            {
                var type = Beams.TypeOf(document, beam);
                var (top, rise) = (Beams.Top(document, beam, 0), Beams.Top(document, beam, 1) - Beams.Top(document, beam, 0));
                if (Math.Abs(rise) > 1) break;
                var bottom = top - type.Depth;
                var across = (beam.End - beam.Start).NormalisedOrDefault(Vector2D.UnitX).PerpendicularLeft() * (type.Width / 2);
                var box = new[] { beam.Start - across, beam.End - across, beam.End + across, beam.Start + across };
                var links = BarSpec.Parse(beam.Links);
                var linkSize = links?.Diameter ?? 0;
                var inside = cover + linkSize;

                // Bent at their ends into a U, shape 21: the top bars down to the inside of the links under them, the bottom bars up to under
                // the top bars - and inside their legs where those are bent too.
                var topBent = 0.0;
                var topSize = BarSpec.Parse(beam.TopBars) is { Count: not null } given ? given.Diameter : 0;
                if (BarSpec.Parse(beam.TopBars) is { Count: not null } topBars)
                {
                    var z = top - inside - topBars.Diameter / 2;
                    if (beam.TopBarEnds == BarEnds.Bent && Bent(steel, box, topBars, z, inside, bottom + inside, "top bars")) topBent = topBars.Diameter;
                    else Grid(steel, box, topBars, z, inside);
                }

                if (BarSpec.Parse(beam.BottomBars) is { Count: not null } bottomBars)
                {
                    var z = bottom + inside + bottomBars.Diameter / 2;
                    if (beam.BottomBarEnds != BarEnds.Bent || !Bent(steel, box, bottomBars, z, inside, top - inside - topSize, "bottom bars", ends: inside + topBent))
                        Grid(steel, box, bottomBars, z, inside);
                }

                if (links is { Spacing: { } spacing }) Links(steel, box, links, spacing, bottom, top, cover);
                break;
            }

            case Column column when IsConcrete(document, column) && document.FindType<ColumnType>(column.TypeId) is { } type:
            {
                var (bottom, top) = (column.GetBaseElevation(document), column.GetTopElevation(document));
                if (top - bottom < 2 * cover) break;
                var links = BarSpec.Parse(column.Links);
                var linkSize = links?.Diameter ?? 0;
                var round = type.Shape == ColumnShape.Round;
                var turn = column.Rotation * Math.PI / 180;
                Point2D Place(double x, double y) => new(column.Location.X + x * Math.Cos(turn) - y * Math.Sin(turn), column.Location.Y + x * Math.Sin(turn) + y * Math.Cos(turn));

                if (BarSpec.Parse(column.Bars) is { Count: { } count } bars)
                    foreach (var (x, y) in ColumnBarPositions(type.Width, type.Depth, round, count, cover + linkSize + bars.Diameter / 2))
                        Post(steel, Place(x, y), bottom + cover, top - cover, bars);

                if (links is { Spacing: { } spacing })
                {
                    // Each link a closed loop round the bars, the cover in from the faces, at its centres up the column.
                    var inset = cover + links.Diameter / 2;
                    var ring = round
                        ? Enumerable.Range(0, 16).Select(i => 2 * Math.PI * i / 16).Select(a => Place((type.Width / 2 - inset) * Math.Cos(a), (type.Width / 2 - inset) * Math.Sin(a))).ToList()
                        : new List<Point2D> { Place(-type.Width / 2 + inset, -type.Depth / 2 + inset), Place(type.Width / 2 - inset, -type.Depth / 2 + inset), Place(type.Width / 2 - inset, type.Depth / 2 - inset), Place(-type.Width / 2 + inset, type.Depth / 2 - inset) };
                    for (var z = bottom + cover + links.Diameter / 2; z <= top - cover; z += spacing)
                    {
                        for (var i = 0; i < ring.Count; i++) Rod(steel, ring[i], ring[(i + 1) % ring.Count], z, links, alone: false);
                        steel.Paths.Add(new BarPath(ring.Select(point => new Point3D(point.X, point.Y, z)).ToList(), links.Diameter, links.Size, Link: true));
                    }
                }

                break;
            }

            case Floor floor when IsConcrete(document, floor) && floor.Boundary.Count >= 3:
            {
                var (top, bottom) = (floor.GetTopElevation(document), floor.GetBottomElevation(document));
                var rings = new List<IReadOnlyList<Point2D>> { SlabEdgeRuns.Inset(floor.Boundary, closed: true, cover) };
                foreach (var hole in floor.Holes.Where(hole => hole.Count >= 3)) rings.Add(SlabEdgeRuns.Inset(hole, closed: true, -cover));
                var under = 0.0;
                if (BarSpec.Parse(floor.BottomBars) is { Spacing: { } bottomPitch } bottomFace)
                {
                    Mesh(steel, rings, bottomFace, bottomPitch, bottom + cover + bottomFace.Diameter / 2);
                    under = 2 * bottomFace.Diameter;
                }
                else if (BarSpec.Parse(floor.BottomBars) is { IsFabric: true } fabric && fabric.FabricArea is not null)
                    under = 2 * (Fabrics.TryGetValue(fabric.Fabric!, out var wires) ? wires.Wire : 0);

                // The top bars bent down at the slab's edges - not at its openings - to over the bottom bars: an L where one end is at an
                // edge, shape 11, a U where both are, 21.
                if (BarSpec.Parse(floor.TopBars) is { Spacing: { } topPitch } topFace)
                    Mesh(steel, rings, topFace, topPitch, top - cover - topFace.Diameter * 1.5, floor.TopBarEnds == BarEnds.Bent ? bottom + cover + under : null);
                break;
            }
        }
    }

    /// <summary>
    /// Where a column's bars stand in its section, about its centre: round a circle evenly; in a rectangle one at each corner and the rest
    /// spread along its longer faces two by two (BS EN 1992-1-1 9.5.2(4); ACI 318-19 10.7.3.1).
    /// </summary>
    public static IReadOnlyList<(double X, double Y)> ColumnBarPositions(double width, double depth, bool round, int count, double inset)
    {
        if (round)
        {
            var radius = width / 2 - inset;
            return Enumerable.Range(0, count).Select(i => 2 * Math.PI * i / count).Select(a => (radius * Math.Cos(a), radius * Math.Sin(a))).ToList();
        }

        var (x, y) = (width / 2 - inset, depth / 2 - inset);
        var bars = new List<(double, double)> { (-x, -y), (x, -y), (x, y), (-x, y) };
        var extra = Math.Max(0, count - 4) / 2;
        for (var i = 1; i <= extra; i++)
        {
            // Along the longer faces, evenly between the corners.
            var share = (double)i / (extra + 1);
            if (width >= depth) bars.AddRange(new[] { (-x + 2 * x * share, -y), (-x + 2 * x * share, y) });
            else bars.AddRange(new[] { (-x, -y + 2 * y * share), (x, -y + 2 * y * share) });
        }

        return bars;
    }

    /// <summary>
    /// Bars at centres each way over an outline and its openings, at a height, cut to it - the openings' rings in with the outline's; bent
    /// down at the outline's edges to a height where one is given, each leg out to out from the face of its run to its end. Left straight,
    /// and why said, where a leg would be shorter than its size may be bent to.
    /// </summary>
    private static void Mesh(Cage cage, IReadOnlyList<IReadOnlyList<Point2D>> rings, BarSpec bars, double pitch, double z, double? legsTo = null)
    {
        var outline = rings[0];
        if (outline.Count < 3) return;
        var size = bars.Diameter;
        if (legsTo is { } low && z + size / 2 - low < BarShapes.EndProjection(size, cage.Us))
        {
            cage.Notes.Add($"Its top bars are left straight at its edges: {BarShapes.ShortLegSaid(z + size / 2 - low, size, bars.Size, cage.Us)}.");
            legsTo = null;
        }

        var radius = BarShapes.Radius(size, cage.Us) + size / 2;
        void Lay(Point2D from, Point2D to, bool fromEdge, bool toEdge, double at)
        {
            if (legsTo is not { } end || !(fromEdge || toEdge) || from.DistanceTo(to) < 2 * radius + size)
            {
                Rod(cage, from, to, at, bars);
                return;
            }

            // The legs' outer faces on the cover line, their centres half a bar in; the leg from the run's top face down to its end.
            var way = (to - from) / from.DistanceTo(to);
            var (near, far) = (fromEdge ? from + way * (size / 2) : from, toEdge ? to - way * (size / 2) : to);
            var corners = new List<Point3D>();
            if (fromEdge) corners.Add(new Point3D(near.X, near.Y, end));
            corners.Add(new Point3D(near.X, near.Y, at));
            corners.Add(new Point3D(far.X, far.Y, at));
            if (toEdge) corners.Add(new Point3D(far.X, far.Y, end));
            var (leg, run) = (at + size / 2 - end, from.DistanceTo(to));
            Shaped(cage, corners, bars, radius, fromEdge && toEdge ? "21" : "11", fromEdge && toEdge ? new BarDims(leg, run, leg) : new BarDims(run, leg));
        }

        var (minX, maxX) = (outline.Min(point => point.X), outline.Max(point => point.X));
        var (minY, maxY) = (outline.Min(point => point.Y), outline.Max(point => point.Y));
        for (var y = minY + pitch / 2; y < maxY; y += pitch)
            foreach (var (from, to, fromEdge, toEdge) in Spans(rings, new Point2D(minX - 1, y), Vector2D.UnitX))
                Lay(from, to, fromEdge, toEdge, z);
        for (var x = minX + pitch / 2; x < maxX; x += pitch)
            foreach (var (from, to, fromEdge, toEdge) in Spans(rings, new Point2D(x, minY - 1), Vector2D.UnitY))
                Lay(from, to, fromEdge, toEdge, z + size);
    }

    /// <summary>
    /// Where a line lies inside an outline and out of its openings: the stretches between its crossings of every ring, by turns in and out,
    /// and whether each end is on the outline - an edge of the slab - rather than an opening's.
    /// </summary>
    private static IEnumerable<(Point2D From, Point2D To, bool FromEdge, bool ToEdge)> Spans(IReadOnlyList<IReadOnlyList<Point2D>> rings, Point2D origin, Vector2D direction)
    {
        var crossings = new List<(double At, bool Edge)>();
        for (var k = 0; k < rings.Count; k++)
        {
            var ring = rings[k];
            for (var i = 0; i < ring.Count; i++)
            {
                var (p, q) = (ring[i], ring[(i + 1) % ring.Count]);
                var edge = q - p;
                var denominator = direction.X * edge.Y - direction.Y * edge.X;
                if (Math.Abs(denominator) < 1e-12) continue;
                var offset = p - origin;
                var s = (offset.X * direction.Y - offset.Y * direction.X) / denominator;
                if (s < 0 || s >= 1) continue;
                crossings.Add(((offset.X * edge.Y - offset.Y * edge.X) / denominator, k == 0));
            }
        }

        crossings.Sort((one, two) => one.At.CompareTo(two.At));
        for (var i = 0; i + 1 < crossings.Count; i += 2)
            if (crossings[i + 1].At - crossings[i].At > 1)
                yield return (origin + direction * crossings[i].At, origin + direction * crossings[i + 1].At, crossings[i].Edge, crossings[i + 1].Edge);
    }

    /// <summary>A frame member as a bar schedule names it: "Beam B3", "Column 2", "Slab 1".</summary>
    public static string MemberLabel(BimDocument document, Element element)
    {
        var kind = element switch { Beam => "Beam", Column => "Column", Floor => "Slab", _ => element.Category.ToString() };
        return string.IsNullOrWhiteSpace(element.Mark)
            ? $"{kind} {document.Elements.Where(each => each.GetType() == element.GetType()).ToList().IndexOf(element) + 1}"
            : $"{kind} {element.Mark}";
    }

    /// <summary>A frame member's bar lines, from the bars as laid.</summary>
    private static IEnumerable<BarLine> FrameLines(BimDocument document, Element element, Func<string> mark) =>
        PathLines(MemberLabel(document, element), Lay(document, element).Paths, mark, document.ProjectInformation.ClearanceStandard.IsUs());

    /// <summary>
    /// A member's bar lines from its bars as laid: straight bars by size and length; bent ones by size, shape and dimensions - each to the
    /// nearest 5 mm, the length by its shape code's formula; links by size and the sides they close round.
    /// </summary>
    private static IEnumerable<BarLine> PathLines(string member, IReadOnlyList<BarPath> paths, Func<string> mark, bool us)
    {
        foreach (var group in paths.Where(path => !path.Link && path.Shape == "00").GroupBy(path => (path.Size, Length: Scheduled(PathLength(path.Points)))).OrderBy(group => group.Key.Size).ThenByDescending(group => group.Key.Length))
            yield return new BarLine(member, mark(), group.Key.Size, 1, group.Count(), group.Key.Length, "00", group.Key.Length);
        foreach (var group in paths.Where(path => !path.Link && path.Shape != "00").GroupBy(path => (path.Size, path.Shape, Dims: path.Dims.Rounded))
                     .OrderBy(group => group.Key.Size).ThenBy(group => group.Key.Shape).ThenByDescending(group => group.Key.Dims.B))
        {
            var dims = group.Key.Dims;
            var length = Scheduled(BarShapes.Length(group.Key.Shape, group.First().Diameter, dims, us));
            yield return new BarLine(member, mark(), group.Key.Size, 1, group.Count(), length, group.Key.Shape, dims.A, dims.B, dims.C, dims.D, dims.E);
        }

        foreach (var group in paths.Where(path => path.Link).GroupBy(path => (path.Size, Sides: LinkSides(path.Points, path.Diameter))))
        {
            var (a, b) = group.Key.Sides;
            var first = group.First();
            // A closed rectangular link, shape 51; a round one 99, a shape of its own (BS 8666), its diameter given and its ends lapped.
            yield return first.Points.Count == 4
                ? Link(member, mark(), new BarSpec(null, first.Size, first.Diameter, null, null), a, b, us) with { Each = group.Count() }
                : new BarLine(member, mark(), group.Key.Size, 1, group.Count(), Scheduled(Math.PI * a + 20 * first.Diameter), "99", BarShapes.Dimension(a));
        }
    }

    /// <summary>A closed link's shape as a schedule gives it, from its path: its dimensions and its length.</summary>
    public static (BarDims Dims, double Length) LinkShape(BarPath link, bool us)
    {
        var (a, b) = LinkSides(link.Points, link.Diameter);
        var line = Link(string.Empty, string.Empty, new BarSpec(null, link.Size, link.Diameter, null, null), a, b, us);
        return (new BarDims(line.A, line.B, line.C), line.Length);
    }

    /// <summary>
    /// A closed link, shape 51, its sides out to out: each side and its hooks to the nearest 5 mm - its hooks the least a link bent through
    /// 135° is given - and its length by the code's formula, 2(A + B + C) - 2.5r - 5d, up to the next 25.
    /// </summary>
    private static BarLine Link(string member, string mark, BarSpec spec, double a, double b, bool us)
    {
        var dims = new BarDims(Math.Max(a, b), Math.Min(a, b), BarShapes.LinkHook(spec.Diameter, us)).Rounded;
        return new BarLine(member, mark, spec.Size, 1, 1, Scheduled(BarShapes.Length("51", spec.Diameter, dims, us)), "51", dims.A, dims.B, dims.C);
    }

    private static double PathLength(IReadOnlyList<Point3D> points) =>
        points.Zip(points.Skip(1), (a, b) => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y) + (b.Z - a.Z) * (b.Z - a.Z))).Sum();

    /// <summary>A closed link's two sides out to out - its centreline's and a bar more - the longer first, as BS 8666 dimensions shape 51; a round one its diameter.</summary>
    private static (double A, double B) LinkSides(IReadOnlyList<Point3D> ring, double diameter)
    {
        var (a, b) = CentreSides(ring);
        return (a + diameter, b + diameter);
    }

    private static (double A, double B) CentreSides(IReadOnlyList<Point3D> ring)
    {
        if (ring.Count < 3) return (0, 0);
        double Side(int i) => Math.Round(Math.Sqrt(Math.Pow(ring[(i + 1) % ring.Count].X - ring[i].X, 2) + Math.Pow(ring[(i + 1) % ring.Count].Y - ring[i].Y, 2) + Math.Pow(ring[(i + 1) % ring.Count].Z - ring[i].Z, 2)));
        if (ring.Count != 4)
        {
            var across = Math.Round(ring.Max(p => Math.Sqrt(Math.Pow(p.X - ring[0].X, 2) + Math.Pow(p.Y - ring[0].Y, 2))));
            return (across, across);
        }

        var (one, two) = (Side(0), Side(1));
        return (Math.Max(one, two), Math.Min(one, two));
    }
}
