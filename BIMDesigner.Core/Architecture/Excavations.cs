using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// What is dug for one foundation and what goes back round it (round 252), mm³, mm² and mm: the volume
/// dug, net of the corners and laps it shares with others, from where its excavation starts down to its
/// underside - a ground beam's void under it too; the deepest it goes; how much of it is below the
/// groundwater; the backfill round what stands in it up to where it started; the faces of its trench or
/// pit, and how far apart they stand; the topsoil stripped off it outside the building, and how much of
/// that is spread back.
/// </summary>
public sealed record FoundationDig(Element Foundation, string Kind, double Volume, double Deepest, double BelowWater, double Backfill, double BackfillArea,
    double Faces, double Opposing, double Stripped, double Spread, bool FromReduced)
{
    /// <summary>How deep its backfill is, on average, mm.</summary>
    public double BackfillDepth => BackfillArea > 0 ? Backfill / BackfillArea : 0;
}

/// <summary>
/// What is dug under one of the building's floors on the ground (round 252): down to its underside - the
/// formation - from the ground, less its topsoil; a basement's floor dug out under the ground's storey.
/// And what is made up under a ground-bearing floor where the ground, stripped, is below its underside; and
/// a basement dug out past its walls to their footings' edges, the ground filled back against the walls.
/// mm³, mm² and mm.
/// </summary>
public sealed record BedDig(Floor Floor, bool Basement, double Area, double Volume, double Deepest, double BelowWater, double Faces, double Opposing,
    double Fill, double FillArea, double FillThickest, double Backfill = 0, double BackfillArea = 0)
{
    /// <summary>How deep the backfill against its walls is, on average, mm.</summary>
    public double BackfillDepth => BackfillArea > 0 ? Backfill / BackfillArea : 0;
}

/// <summary>What the ground about the building is cut down and made up by, where it is graded to its pads and levels (round 252), mm³, mm² and mm.</summary>
public sealed record OpenDig(Toposurface Surface, double Cut, double Deepest, double BelowWater, double Fill, double FillArea, double FillThickest, double Stripped, double Spread);

/// <summary>
/// The earthworks for the building (round 252): its topsoil stripped, its floors' formation dug or made
/// up, the ground about it graded, its foundations dug and backfilled - and where what is dug goes: back
/// into the foundations first, then into making up the ground about it, the rest taken off site; what is
/// still short brought in, as is all that is made up under its floors.
/// </summary>
public sealed record Earthworks(double TopsoilDepth, double GroundwaterDepth, bool GroundModelled, IReadOnlyList<BedDig> Beds, IReadOnlyList<OpenDig> Open,
    IReadOnlyList<FoundationDig> Foundations)
{
    /// <summary>Whether there is anything to measure.</summary>
    public bool Any => Excavated > 0 || TopsoilArea > 0 || FillUnder > 0 || FillAbout > 0;

    /// <summary>The topsoil stripped, mm²: under the floors, off the foundations outside them, and off the ground graded about them.</summary>
    public double TopsoilArea => Beds.Sum(bed => bed.Area) + Foundations.Sum(dig => dig.Stripped) + Open.Sum(dig => dig.Stripped);

    public double TopsoilVolume => TopsoilArea * TopsoilDepth;

    /// <summary>The topsoil spread back, mm²: where the ground stripped is not built over, nor paved - over a basement's backfill too.</summary>
    public double SpreadArea => Foundations.Sum(dig => dig.Spread) + Open.Sum(dig => dig.Spread) + (TopsoilDepth > 0 ? Beds.Sum(bed => bed.BackfillArea) : 0);

    /// <summary>All that is dug below the topsoil, mm³.</summary>
    public double Excavated => Beds.Sum(bed => bed.Volume) + Open.Sum(dig => dig.Cut) + Foundations.Sum(dig => dig.Volume);

    public double BelowWater => Beds.Sum(bed => bed.BelowWater) + Open.Sum(dig => dig.BelowWater) + Foundations.Sum(dig => dig.BelowWater);

    /// <summary>What is filled back round the foundations and against a basement's walls, mm³.</summary>
    public double Backfill => Foundations.Sum(dig => dig.Backfill) + Beds.Sum(bed => bed.Backfill);

    /// <summary>What is made up under the floors, brought in, mm³.</summary>
    public double FillUnder => Beds.Sum(bed => bed.Fill);

    /// <summary>What is made up about the building, mm³.</summary>
    public double FillAbout => Open.Sum(dig => dig.Fill);

    /// <summary>The foundations' backfill from what was dug: all of it, unless less was dug.</summary>
    public double BackfillFromDug => Math.Min(Excavated, Backfill);

    /// <summary>The ground about the building made up from what was dug, as far as what is left goes.</summary>
    public double AboutFromDug => Math.Min(Excavated - BackfillFromDug, FillAbout);

    /// <summary>What was dug and is not put back: taken off site, mm³.</summary>
    public double OffSite => Math.Max(0, Excavated - BackfillFromDug - AboutFromDug);

    /// <summary>The share of each dig that goes off site.</summary>
    public double OffSiteShare => Excavated > 0 ? OffSite / Excavated : 0;
}

/// <summary>
/// Excavation as NRM 2's work section 5 measures it (round 252): the net volume to the depths and sizes
/// drawn, no working space or overdig (its notes 1 and 3). A foundation's excavation starts where the
/// ground is by then - the topsoil stripped, the building's floors dug down to their formation, the ground
/// about it graded - and goes down to its underside; where foundations meet, what they share is dug once,
/// to the deeper. The ground is the ground as it was surveyed - a toposurface's existing ground, or its spot
/// levels - and with none modelled, each storey's level.
/// </summary>
public static class Excavations
{
    /// <summary>How deep an excavation is before its faces are measured as supported, mm (NRM2 5.8, note 1).</summary>
    public const double SupportedOver = 250;

    /// <summary>How far the ground is moved before it counts as regraded - and its topsoil stripped - mm.</summary>
    public const double Regraded = 25;

    private const double Cell = 250;
    private const int Sub = 10;
    private const double Step = 100;

    /// <summary>A piece of a foundation's dig: its outline in plan, anticlockwise; its underside; the top of what is cast in it; its storey's level, the ground where none is modelled.</summary>
    private sealed record Piece(Element Foundation, int Index, IReadOnlyList<Point2D> Outline, double Bottom, double Top, double Level, BoundingBox2D Box);

    /// <summary>
    /// A floor the building stands on: its outline anticlockwise - a basement's out to its walls' footings - its underside, whether it bears
    /// on the ground, and the ground where none is modelled; and a basement's walls' outer faces, where it is dug out past them.
    /// </summary>
    private sealed record Bed(Floor Floor, IReadOnlyList<Point2D> Outline, double Formation, bool Bearing, bool Basement, double Level, BoundingBox2D Box,
        IReadOnlyList<Point2D>? Built = null);

    private sealed record Shape(IReadOnlyList<Point2D> Outline, BoundingBox2D Box);

    /// <summary>The earthworks for the whole building.</summary>
    public static Earthworks Of(BimDocument document)
    {
        var site = new Site(document);
        var foundations = document.Elements.Where(Footings.IsFoundation).Where(element => element is not Pile)
            .Select(foundation => Dig(site, foundation)).Where(dig => dig is not null).Select(dig => dig!).ToList();
        return new Earthworks(site.Topsoil, site.Water, site.Surfaces.Count > 0, site.Beds.Select(bed => Under(site, bed)).ToList(),
            site.Surfaces.Select(surface => About(site, surface)).Where(dig => dig is not null).Select(dig => dig!).ToList(), foundations);
    }

    /// <summary>What is dug for one foundation; none for one that is not dug for, or a pile, bored.</summary>
    public static FoundationDig? For(BimDocument document, Element foundation) =>
        foundation is Pile || !Footings.IsFoundation(foundation) ? null : Dig(new Site(document), foundation);

    // ---- the ground, and what stands in it -----------------------------------------------------------

    private sealed class Site
    {
        public Site(BimDocument document)
        {
            Document = document;
            Topsoil = Math.Max(0, document.ProjectInformation.TopsoilDepth);
            Water = Math.Max(0, document.ProjectInformation.GroundwaterDepth);
            Surfaces = document.All<Toposurface>().Where(surface => surface.Points.Count >= 3).ToList();
            Beds = BedsOf(document, Surfaces);
            var pieces = new List<Piece>();
            var stems = new List<Shape>();
            var order = 0;
            foreach (var foundation in document.Elements.Where(Footings.IsFoundation).Where(element => element is not Pile))
            {
                foreach (var (outline, bottom, top, level) in PiecesOf(document, foundation))
                {
                    var wound = Polygon2D.SignedArea(outline) < 0 ? outline.Reverse().ToList() : outline.ToList();
                    pieces.Add(new Piece(foundation, order++, wound, bottom, top, level, BoundingBox2D.Around(wound)));
                }

                if (StemOf(document, foundation) is { Count: >= 3 } stem) stems.Add(new Shape(stem, BoundingBox2D.Around(stem)));
            }

            Pieces = pieces;
            Stems = stems;
        }

        public BimDocument Document { get; }
        public double Topsoil { get; }
        public double Water { get; }
        public IReadOnlyList<Toposurface> Surfaces { get; }
        public IReadOnlyList<Bed> Beds { get; }
        public IReadOnlyList<Piece> Pieces { get; }
        public IReadOnlyList<Shape> Stems { get; }

        /// <summary>The ground as it was over a point: the existing ground surveyed, or the level given where there is none.</summary>
        public double Original(Point2D at, double level)
        {
            foreach (var surface in Surfaces)
                if (Terrains.ExistingAt(surface, at) is { } height) return height;
            return level;
        }

        /// <summary>The floor the building stands on over a point - the lowest-founded, where they lie one over another - or none.</summary>
        public Bed? BedAt(Point2D at)
        {
            Bed? found = null;
            foreach (var bed in Beds)
                if (Within(bed.Box, at) && Polygon2D.Contains(bed.Outline, at) && (found is null || bed.Formation < found.Formation)) found = bed;
            return found;
        }

        /// <summary>
        /// Where a foundation's excavation starts over a point: the ground, its topsoil stripped - and lower
        /// where the building's floor is dug down to its formation, or the ground about it graded down.
        /// </summary>
        public double Start(Point2D at, double level) => Start(at, level, BedAt(at));

        /// <summary>Where the excavation starts over a point, given the floor it is under, or none.</summary>
        public double Start(Point2D at, double level, Bed? bed)
        {
            var ground = Original(at, level) - Topsoil;
            if (bed is not null) return Math.Min(ground, bed.Formation);
            foreach (var surface in Surfaces)
                if (Terrains.HeightAt(Document, surface, at) is { } graded) return Math.Min(ground, graded);
            return ground;
        }

        /// <summary>The piece a point is dug for: the deepest of those over it, the first where they are as deep.</summary>
        public Piece? Owner(Point2D at, IReadOnlyList<Piece> among)
        {
            Piece? owner = null;
            foreach (var piece in among)
                if (Within(piece.Box, at) && Polygon2D.Contains(piece.Outline, at) && (owner is null || piece.Bottom < owner.Bottom - 0.01 || Math.Abs(piece.Bottom - owner.Bottom) <= 0.01 && piece.Index < owner.Index))
                    owner = piece;
            return owner;
        }

        public bool InStem(Point2D at, IReadOnlyList<Shape> among) => among.Any(stem => Within(stem.Box, at) && Polygon2D.Contains(stem.Outline, at));
    }

    /// <summary>
    /// The floors the building stands on: with ground modelled, those on its storey and below it - a
    /// basement's; with none, those on the lowest storey that has any.
    /// </summary>
    private static IReadOnlyList<Bed> BedsOf(BimDocument document, IReadOnlyList<Toposurface> surfaces)
    {
        double Elevation(Guid levelId) => document.FindLevel(levelId)?.Elevation ?? 0;
        var floors = document.All<Floor>().Where(floor => floor.Boundary.Count >= 3).ToList();
        var beds = new List<Bed>();
        if (surfaces.Count > 0)
        {
            var storeys = surfaces.Select(surface => surface.LevelId).ToHashSet();
            var top = surfaces.Max(surface => Elevation(surface.LevelId));
            foreach (var floor in floors)
            {
                var on = storeys.Contains(floor.LevelId);
                if (!on && Elevation(floor.LevelId) >= top - 1) continue;
                beds.Add(BedOf(document, floor, !on, on ? Elevation(floor.LevelId) : top));
            }
        }
        else if (floors.Count > 0)
        {
            var lowest = floors.Min(floor => Elevation(floor.LevelId));
            beds.AddRange(floors.Where(floor => Math.Abs(Elevation(floor.LevelId) - lowest) < 1).Select(floor => BedOf(document, floor, false, lowest)));
        }

        return beds;
    }

    private static Bed BedOf(BimDocument document, Floor floor, bool basement, double level)
    {
        IReadOnlyList<Point2D> outline = Polygon2D.SignedArea(floor.Boundary) < 0 ? floor.Boundary.Reverse().ToList() : floor.Boundary.ToList();
        IReadOnlyList<Point2D>? built = null;
        if (basement && Reach(document, floor, outline) is var (dig, face) && dig > 1)
        {
            if (dig > face + 1) built = face > 1 ? SlabEdgeRuns.Inset(outline, closed: true, -face) : outline;
            outline = SlabEdgeRuns.Inset(outline, closed: true, -dig);
        }

        return new Bed(floor, outline, floor.GetBottomElevation(document), Bearing(document, floor), basement, level, BoundingBox2D.Around(outline), built);
    }

    /// <summary>
    /// How far a basement is dug out past its floor's edge: to the outer face of the walls round it on its storey, or of their footings where
    /// they stand out further - the furthest of them, within 1.5 m - so the ground the walls stand in is dug in bulk with the rest, their
    /// footings dug from its formation. And how far out the walls' outer faces are, the ground between filled back against them.
    /// </summary>
    private static (double Dig, double Face) Reach(BimDocument document, Floor floor, IReadOnlyList<Point2D> outline)
    {
        double Off(Point2D at) => Enumerable.Range(0, outline.Count).Min(i => Line2D.DistanceFromSegment(at, outline[i], outline[(i + 1) % outline.Count]));
        var (reach, faces) = (0.0, 0.0);
        foreach (var wall in document.Walls.Where(wall => wall.LevelId == floor.LevelId && !wall.IsCurved && wall.Length > 1))
        {
            if (document.GetWallType(wall) is not { } type) continue;
            var half = type.Structure.TotalWidth / 2;
            var footing = Footings.Under(document, wall);
            var spread = footing is not null && document.FindType<FootingType>(footing.TypeId) is { } footingType ? footingType.Width / 2 : 0;
            foreach (var side in new[] { 1.0, -1.0 })
            {
                var outer = Math.Max(half, spread + side * (footing?.Eccentricity ?? 0));
                var edge = wall.PointAt(type.Structure, wall.Length / 2, side * outer);
                if (Polygon2D.Contains(outline, edge)) continue;
                var off = Off(edge);
                if (off >= 1500 || Off(wall.PointAt(type.Structure, wall.Length / 2, -side * half)) >= off) continue;
                reach = Math.Max(reach, off);
                var face = wall.PointAt(type.Structure, wall.Length / 2, side * half);
                if (!Polygon2D.Contains(outline, face)) faces = Math.Max(faces, Off(face));
            }
        }

        return (reach, faces);
    }

    /// <summary>Whether a floor bears on the ground - a concrete slab, not framed - and what is made up under it is made up to carry it.</summary>
    private static bool Bearing(BimDocument document, Floor floor) =>
        SlabFramings.Of(document, floor) is null && document.FindType<FloorType>(floor.TypeId) is { } type
        && type.Structure.Layers.Any(layer => layer.Function == LayerFunction.Structure && (document.FindMaterial(layer.MaterialId)?.Name ?? string.Empty).Contains("Concrete", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// What a foundation is dug for, piece by piece: each run of a strip footing and its key; a pad; a ground
    /// beam and the void under it; a raft's slab, and its thickened edge and thickenings deeper. Each with the
    /// top of what is cast in it and its storey's level.
    /// </summary>
    private static IEnumerable<(IReadOnlyList<Point2D> Outline, double Bottom, double Top, double Level)> PiecesOf(BimDocument document, Element foundation)
    {
        double Elevation(Guid levelId) => document.FindLevel(levelId)?.Elevation ?? 0;
        switch (foundation)
        {
            case WallFooting strip when document.FindType<FootingType>(strip.TypeId) is { } type && document.Find<Wall>(strip.WallId) is { } wall:
                var level = Elevation(wall.LevelId);
                foreach (var (run, runBottom) in Footings.RunOutlines(document, strip)) yield return (run, runBottom, runBottom + type.Thickness, level);
                if (type.Key > 0 && Footings.KeyOutline(document, strip) is { } key && Footings.Heights(document, strip) is var (keyUnder, keyTop))
                    yield return (key, keyUnder - type.Key, keyTop, level);
                break;
            case PadFooting pad when Footings.Outline(document, pad) is { } padOutline && Footings.Heights(document, pad) is var (padBottom, padTop):
                var padLevel = pad.ColumnId is { } id && document.FindElement(id) is Column column ? column.LevelId : pad.LevelId;
                yield return (padOutline, padBottom, padTop, Elevation(padLevel));
                break;
            case GroundBeam beam when Piles.Outline(document, beam) is { } beamOutline:
                var (beamBottom, beamTop) = Piles.Heights(document, beam);
                var beamLevel = document.Find<Wall>(beam.WallId) is { } carried ? Elevation(carried.LevelId) : 0;
                yield return (beamOutline, beamBottom - Math.Max(0, beam.Void), beamTop, beamLevel);
                break;
            case RaftFoundation raft when raft.Outline.Count >= 3:
                var raftTop = Rafts.Top(document, raft);
                var raftLevel = Elevation(raft.LevelId);
                yield return (raft.Outline, raftTop - raft.Thickness, raftTop, raftLevel);
                if (raft.EdgeDepth <= raft.Thickness + 1) break;
                var inner = SlabEdgeRuns.Inset(raft.Outline, closed: true, raft.EdgeWidth);
                for (var i = 0; i < raft.Outline.Count; i++)
                {
                    var j = (i + 1) % raft.Outline.Count;
                    yield return (new[] { raft.Outline[i], raft.Outline[j], inner[j], inner[i] }, raftTop - raft.EdgeDepth, raftTop, raftLevel);
                }

                foreach (var thickening in Rafts.Thickenings(document, raft)) yield return (thickening, raftTop - raft.EdgeDepth, raftTop, raftLevel);
                break;
        }
    }

    /// <summary>What stands on a foundation up out of its dig: a strip's wall or masonry, a ground beam's wall, a pad's pier.</summary>
    private static IReadOnlyList<Point2D>? StemOf(BimDocument document, Element foundation) => foundation switch
    {
        WallFooting strip => Footings.StemOutline(document, strip),
        GroundBeam beam when document.Find<Wall>(beam.WallId) is { } wall => Footings.StemOutline(document, wall),
        PadFooting pad => Footings.PierOutline(document, pad),
        _ => null
    };

    private static string KindOf(Element foundation) => foundation switch
    {
        WallFooting => "strip foundations",
        PadFooting => "pad foundations",
        GroundBeam => "ground beams",
        RaftFoundation => "raft foundations",
        _ => "foundations"
    };

    /// <summary>How far apart a foundation's trench or pit faces stand: across a strip or a beam, the lesser side of a pad, across a raft's thickened edge - its narrower way where it has none.</summary>
    private static double Opposing(BimDocument document, Element foundation) => foundation switch
    {
        WallFooting strip when document.FindType<FootingType>(strip.TypeId) is { } type => type.Width,
        PadFooting pad when document.FindType<FootingType>(pad.TypeId) is { } type => Math.Min(type.Width, type.Length),
        GroundBeam beam => beam.Width,
        RaftFoundation { EdgeDepth: var edge, Thickness: var thick, EdgeWidth: var width } when edge > thick + 1 => width,
        RaftFoundation raft when raft.Outline.Count >= 3 => Math.Min(BoundingBox2D.Around(raft.Outline).Width, BoundingBox2D.Around(raft.Outline).Height),
        _ => 0
    };

    // ---- a foundation's dig ----------------------------------------------------------------------------

    /// <summary>
    /// What is dug for a foundation: square by square over its pieces, each square's share of each piece
    /// exact where one piece and at most one stem cross it, and where more do, taken point by point a tenth
    /// of a square apart - each point dug for the deepest piece over it.
    /// </summary>
    private static FoundationDig? Dig(Site site, Element foundation)
    {
        var own = site.Pieces.Where(piece => ReferenceEquals(piece.Foundation, foundation)).ToList();
        if (own.Count == 0) return null;
        var box = own.Select(piece => piece.Box).Aggregate((a, b) => a.Include(b));
        var reach = box.Expand(10);
        var near = site.Pieces.Where(piece => Overlap(piece.Box, reach)).ToList();
        var stems = site.Stems.Where(stem => Overlap(stem.Box, reach)).ToList();

        double volume = 0, deepest = 0, wet = 0, backfill = 0, backfillArea = 0, stripped = 0, spread = 0, reduced = 0, dug = 0;

        void Take(Piece piece, Point2D at, double area, double stemArea, double start)
        {
            var bed = site.BedAt(at);
            if (bed is null && site.Topsoil > 0)
            {
                stripped += area;
                spread += Math.Max(0, area - stemArea);
            }

            var depth = start - piece.Bottom;
            if (depth <= 0) return;
            volume += area * depth;
            dug += area;
            deepest = Math.Max(deepest, depth);
            if (site.Water > 0) wet += area * Math.Max(0, Math.Min(start, site.Original(at, piece.Level) - site.Water) - piece.Bottom);
            var over = start - Math.Max(piece.Top, piece.Bottom);
            if (over > 0 && area - stemArea > 0)
            {
                backfill += (area - stemArea) * over;
                backfillArea += area - stemArea;
            }

            if (bed is not null && start < site.Original(at, piece.Level) - site.Topsoil - 1) reduced += area;
        }

        var (i0, i1) = ((int)Math.Floor(box.MinX / Cell), (int)Math.Floor(box.MaxX / Cell));
        var (j0, j1) = ((int)Math.Floor(box.MinY / Cell), (int)Math.Floor(box.MaxY / Cell));
        for (var i = i0; i <= i1; i++)
        for (var j = j0; j <= j1; j++)
        {
            var square = new BoundingBox2D(i * Cell, j * Cell, (i + 1) * Cell, (j + 1) * Cell);
            var here = near.Where(piece => Overlap(piece.Box, square)).ToList();
            if (!here.Any(piece => ReferenceEquals(piece.Foundation, foundation))) continue;
            var stemsHere = stems.Where(stem => Overlap(stem.Box, square)).ToList();
            var corners = new[] { new Point2D(square.MinX, square.MinY), new Point2D(square.MaxX, square.MinY), new Point2D(square.MaxX, square.MaxY), new Point2D(square.MinX, square.MaxY) };

            if (here.Count == 1 && stemsHere.Count <= 1)
            {
                var piece = here[0];
                var part = PlacedLoads.ClipToConvex(piece.Outline, corners);
                var area = part.Count >= 3 ? Polygon2D.Area(part) : 0;
                if (area < 1) continue;
                var at = Polygon2D.Centroid(part, square.Centre);
                var stemArea = stemsHere.Count == 1 && Convex(part) ? Area(PlacedLoads.ClipToConvex(stemsHere[0].Outline, part)) : 0;
                Take(piece, at, area, stemArea, site.Start(at, piece.Level));
                continue;
            }

            // Pieces meeting, or stems: point by point, each starting where the ground at the square's middle is, under the floor the point is under.
            var starts = new Dictionary<(double, Guid), double>();
            var small = Cell / Sub;
            for (var a = 0; a < Sub; a++)
            for (var b = 0; b < Sub; b++)
            {
                var at = new Point2D(square.MinX + (a + 0.5) * small, square.MinY + (b + 0.5) * small);
                if (site.Owner(at, here) is not { } owner || !ReferenceEquals(owner.Foundation, foundation)) continue;
                var under = site.BedAt(at);
                var key = (owner.Level, under?.Floor.Id ?? Guid.Empty);
                if (!starts.TryGetValue(key, out var start)) starts[key] = start = site.Start(square.Centre, owner.Level, under);
                Take(owner, at, small * small, site.InStem(at, stemsHere) ? small * small : 0, start);
            }
        }

        // Its faces: round each piece, where the ground just outside is not dug for another as deep, and the point just inside is dug for this piece.
        double faces = 0;
        if (deepest > SupportedOver)
            foreach (var piece in own)
                for (var e = 0; e < piece.Outline.Count; e++)
                {
                    var (a, b) = (piece.Outline[e], piece.Outline[(e + 1) % piece.Outline.Count]);
                    var length = a.DistanceTo(b);
                    if (length < 1) continue;
                    var outward = new Vector2D((b - a).Y, -(b - a).X) / length;
                    var count = Math.Max(1, (int)Math.Ceiling(length / Step));
                    for (var k = 0; k < count; k++)
                    {
                        var at = a + (b - a) * ((k + 0.5) / count);
                        if (!ReferenceEquals(site.Owner(at - outward * 2, near), piece)) continue;
                        var start = site.Start(at - outward * 2, piece.Level);
                        var beyond = site.Owner(at + outward * 2, near);
                        var height = beyond is null ? start - piece.Bottom : Math.Min(start, beyond.Bottom) - piece.Bottom;
                        if (height > 0) faces += height * length / count;
                    }
                }

        return new FoundationDig(foundation, KindOf(foundation), volume, deepest, wet, backfill, backfillArea, faces, Opposing(site.Document, foundation), stripped, spread,
            dug > 0 && reduced > dug / 2);
    }

    // ---- under the building's floors -------------------------------------------------------------------

    /// <summary>
    /// What is dug under a floor down to its formation, or made up under it to there - square by square, each
    /// square's share of the floor exact - and the faces round it where it is dug in; a basement's ground
    /// filled back against its walls, between their outer faces and where it is dug to.
    /// </summary>
    private static BedDig Under(Site site, Bed bed)
    {
        const double square = 500;
        double area = 0, volume = 0, deepest = 0, wet = 0, fill = 0, fillArea = 0, thickest = 0, backfill = 0, backfillArea = 0;
        var (i0, i1) = ((int)Math.Floor(bed.Box.MinX / square), (int)Math.Floor(bed.Box.MaxX / square));
        var (j0, j1) = ((int)Math.Floor(bed.Box.MinY / square), (int)Math.Floor(bed.Box.MaxY / square));
        for (var i = i0; i <= i1; i++)
        for (var j = j0; j <= j1; j++)
        {
            var corners = new[] { new Point2D(i * square, j * square), new Point2D((i + 1) * square, j * square), new Point2D((i + 1) * square, (j + 1) * square), new Point2D(i * square, (j + 1) * square) };
            var part = PlacedLoads.ClipToConvex(bed.Outline, corners);
            var piece = Area(part);
            if (piece < 1) continue;
            var at = Polygon2D.Centroid(part, new Point2D((i + 0.5) * square, (j + 0.5) * square));
            area += piece;
            var original = site.Original(at, bed.Level);
            var ground = original - site.Topsoil;
            var depth = ground - bed.Formation;
            if (depth > 0)
            {
                volume += piece * depth;
                deepest = Math.Max(deepest, depth);
                if (site.Water > 0) wet += piece * Math.Max(0, Math.Min(ground, original - site.Water) - bed.Formation);
                if (bed.Built is { } built && piece - Area(PlacedLoads.ClipToConvex(built, corners)) is var ring and > 1)
                {
                    backfill += ring * depth;
                    backfillArea += ring;
                }
            }
            else if (depth < 0 && bed.Bearing)
            {
                fill += piece * -depth;
                fillArea += piece;
                thickest = Math.Max(thickest, -depth);
            }
        }

        double faces = 0;
        if (deepest > SupportedOver)
            for (var e = 0; e < bed.Outline.Count; e++)
            {
                var (a, b) = (bed.Outline[e], bed.Outline[(e + 1) % bed.Outline.Count]);
                var length = a.DistanceTo(b);
                if (length < 1) continue;
                var outward = new Vector2D((b - a).Y, -(b - a).X) / length;
                var count = Math.Max(1, (int)Math.Ceiling(length / Step));
                for (var k = 0; k < count; k++)
                {
                    var at = a + (b - a) * ((k + 0.5) / count);
                    if (site.BedAt(at + outward * 2) is { } beyond && beyond.Formation <= bed.Formation + 1) continue;
                    var height = site.Original(at, bed.Level) - site.Topsoil - bed.Formation;
                    if (height > 0) faces += height * length / count;
                }
            }

        return new BedDig(bed.Floor, bed.Basement, site.Topsoil > 0 ? area : 0, volume, deepest, wet, faces, Math.Min(bed.Box.Width, bed.Box.Height), fill, fillArea, thickest,
            backfill, backfillArea);
    }

    // ---- the ground about the building -------------------------------------------------------------------

    /// <summary>
    /// The ground about the building cut down and made up to its grading, over the ground's own grid: where
    /// it is moved more than <see cref="Regraded"/>, or a pad is laid, its topsoil stripped first - and spread
    /// back again, unless a pad is paved over it. Under the building's floors and its walls in the ground,
    /// measured with them.
    /// </summary>
    private static OpenDig? About(Site site, Toposurface surface)
    {
        if (Terrains.Grid(site.Document, surface) is not { } grid) return null;
        var pads = SitePads.On(site.Document, surface.LevelId).Where(pad => pad.Boundary.Count >= 3).ToList();
        var area = grid.Cell * grid.Cell;
        double cut = 0, deepest = 0, wet = 0, fill = 0, fillArea = 0, thickest = 0, stripped = 0, spread = 0;
        for (var i = 0; i < grid.Across; i++)
        for (var j = 0; j < grid.Up; j++)
        {
            if (!grid.Worked[i, j] || grid.Under[i, j] != Terrains.GroundUnder.Open || grid.Before[i, j] is not { } before || grid.After[i, j] is not { } after) continue;
            var at = grid.Centre(i, j);
            if (site.BedAt(at) is not null) continue;
            var pad = pads.FirstOrDefault(each => Polygon2D.Contains(each.Boundary, at));
            if (pad is null && Math.Abs(after - before) <= Regraded) continue;

            // A paved pad's topsoil is not put back: it is dug out from under it.
            var paved = pad is { Surface: GroundSurface.Paving or GroundSurface.Path or GroundSurface.Driveway or GroundSurface.Gravel };
            var footed = site.Pieces.Any(piece => Within(piece.Box, at) && Polygon2D.Contains(piece.Outline, at));
            if (site.Topsoil > 0 && !footed)
            {
                stripped += area;
                if (!paved) spread += area;
            }

            var from = paved ? before - site.Topsoil : before;
            var change = after - from;
            if (change < 0)
            {
                cut -= change * area;
                deepest = Math.Max(deepest, -change);
                if (site.Water > 0) wet += area * Math.Max(0, Math.Min(from, before - site.Water) - after);
            }
            else if (change > 0)
            {
                fill += change * area;
                fillArea += area;
                thickest = Math.Max(thickest, change);
            }
        }

        return new OpenDig(surface, cut, deepest, wet, fill, fillArea, thickest, stripped, spread);
    }

    // ---- small things --------------------------------------------------------------------------------

    private static bool Within(BoundingBox2D box, Point2D at) => at.X >= box.MinX - 1e-6 && at.X <= box.MaxX + 1e-6 && at.Y >= box.MinY - 1e-6 && at.Y <= box.MaxY + 1e-6;

    private static bool Overlap(BoundingBox2D a, BoundingBox2D b) => a.MinX < b.MaxX && b.MinX < a.MaxX && a.MinY < b.MaxY && b.MinY < a.MaxY;

    private static double Area(IReadOnlyList<Point2D> polygon) => polygon.Count >= 3 ? Polygon2D.Area(polygon) : 0;

    private static bool Convex(IReadOnlyList<Point2D> polygon)
    {
        if (polygon.Count < 3) return false;
        var sign = 0;
        for (var i = 0; i < polygon.Count; i++)
        {
            var (a, b, c) = (polygon[i], polygon[(i + 1) % polygon.Count], polygon[(i + 2) % polygon.Count]);
            var turn = (b - a).Cross(c - b);
            if (Math.Abs(turn) < 1e-6) continue;
            if (sign == 0) sign = Math.Sign(turn);
            else if (Math.Sign(turn) != sign) return false;
        }

        return true;
    }

    /// <summary>NRM2 5.6's depth for an excavation as deep as this: not over 2 m, 2 to 4 m, and on in stages of 2 m - its rule's third figure and its words.</summary>
    public static (int Rule, string Said) DepthBand(double deepest)
    {
        if (deepest <= 2000) return (1, "not exceeding 2m deep");
        if (deepest <= 4000) return (2, "over 2m not exceeding 4m deep");
        var stage = (int)Math.Ceiling((deepest - 4000) / 2000);
        return (3, $"over {4 + 2 * (stage - 1)}m not exceeding {4 + 2 * stage}m deep");
    }

    /// <summary>NRM2 5.8's depth for supported faces: in stages of 1 m.</summary>
    public static string SupportBand(double deepest)
    {
        var stage = Math.Max(1, (int)Math.Ceiling(deepest / 1000 - 1e-9));
        return stage == 1 ? "maximum depth not exceeding 1m" : $"maximum depth over {stage - 1}m not exceeding {stage}m";
    }

    /// <summary>NRM2 5.8's third level for how far apart faces stand: its figure and its words.</summary>
    public static (int Rule, string Said) Apart(double distance) =>
        distance < 2000 ? (3, "distance between opposing faces less than 2m") : distance <= 4000 ? (4, "distance between opposing faces 2-4m") : (5, "distance between opposing faces over 4m");
}
