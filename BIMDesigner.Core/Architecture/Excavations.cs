using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Views;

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

    /// <summary>What was there before and stays in the ground it is dug in - "existing pad foundation" - as NRM2 5.6 states them (round 259).</summary>
    public IReadOnlyList<string> Obstructions { get; init; } = Array.Empty<string>();

    /// <summary>A floor there before and kept that it is dug under - from the floor's underside, its opening cut in it (round 259) - and how much of it, mm².</summary>
    public Floor? Through { get; init; }

    public double ThroughArea { get; init; }

    /// <summary>How much of what is dug is rock, below where it was found, mm³ (round 260).</summary>
    public double InRock { get; init; }

    /// <summary>The services there before and kept in the ground it comes near (round 260).</summary>
    public IReadOnlyList<ServiceRisk> Services { get; init; } = Array.Empty<ServiceRisk>();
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

    /// <summary>What was there before and stays in the ground it is dug in (round 259).</summary>
    public IReadOnlyList<string> Obstructions { get; init; } = Array.Empty<string>();

    /// <summary>How much of what is dug is rock, mm³ (round 260).</summary>
    public double InRock { get; init; }

    /// <summary>The services kept in the ground it comes near (round 260): all of them run alongside, the whole floor's ground dug over them.</summary>
    public IReadOnlyList<ServiceRisk> Services { get; init; } = Array.Empty<ServiceRisk>();
}

/// <summary>What the ground about the building is cut down and made up by, where it is graded to its pads and levels (round 252), mm³, mm² and mm.</summary>
public sealed record OpenDig(Toposurface Surface, double Cut, double Deepest, double BelowWater, double Fill, double FillArea, double FillThickest, double Stripped, double Spread)
{
    /// <summary>How much of what is cut is rock, mm³ (round 260).</summary>
    public double InRock { get; init; }
}

/// <summary>
/// What is dug for a hard surface laid where no ground is modelled under it (round 261): from its level, its topsoil stripped, down to its
/// formation - the underside of its sub-base - or, where it is raised over the ground by more than it goes down, made up to it. mm³, mm² and mm.
/// Over ground that is modelled, it is dug with the ground about the building.
/// </summary>
public sealed record PavingDig(GroundRegion Region, double Stripped, double Cut, double Deepest, double BelowWater, double Fill, double FillArea, double FillThickest)
{
    /// <summary>How much of what is dug is rock, mm³.</summary>
    public double InRock { get; init; }
}

/// <summary>
/// A service there before the work and kept in the ground, that a dig comes near (round 260): what it is - "foul water drain" - its size, how deep its top
/// is below the ground at most where the dig comes near it, mm; how much of it the dig runs alongside, mm, and how many times the dig crosses it.
/// </summary>
public sealed record ServiceRisk(string Type, string Size, double Depth, double Alongside, int Across);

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

    /// <summary>What is dug for the hard surfaces laid where no ground is modelled (round 261).</summary>
    public IReadOnlyList<PavingDig> Pavings { get; init; } = Array.Empty<PavingDig>();

    /// <summary>The topsoil stripped, mm²: under the floors, off the foundations outside them, off the ground graded about them, and from under its pavings.</summary>
    public double TopsoilArea => Beds.Sum(bed => bed.Area) + Foundations.Sum(dig => dig.Stripped) + Open.Sum(dig => dig.Stripped) + Pavings.Sum(dig => dig.Stripped);

    public double TopsoilVolume => TopsoilArea * TopsoilDepth;

    /// <summary>The topsoil spread back, mm²: where the ground stripped is not built over, nor paved - over a basement's backfill too.</summary>
    public double SpreadArea => Foundations.Sum(dig => dig.Spread) + Open.Sum(dig => dig.Spread) + (TopsoilDepth > 0 ? Beds.Sum(bed => bed.BackfillArea) : 0);

    /// <summary>All that is dug below the topsoil, mm³.</summary>
    public double Excavated => Beds.Sum(bed => bed.Volume) + Open.Sum(dig => dig.Cut) + Foundations.Sum(dig => dig.Volume) + Pavings.Sum(dig => dig.Cut);

    public double BelowWater => Beds.Sum(bed => bed.BelowWater) + Open.Sum(dig => dig.BelowWater) + Foundations.Sum(dig => dig.BelowWater) + Pavings.Sum(dig => dig.BelowWater);

    /// <summary>How far below the ground as it was rock was found, mm - none at 0 (round 260).</summary>
    public double RockDepth { get; init; }

    /// <summary>All that is dug in rock, below where it was found, mm³.</summary>
    public double InRock => Beds.Sum(bed => bed.InRock) + Open.Sum(dig => dig.InRock) + Foundations.Sum(dig => dig.InRock) + Pavings.Sum(dig => dig.InRock);

    /// <summary>What is filled back round the foundations and against a basement's walls, mm³.</summary>
    public double Backfill => Foundations.Sum(dig => dig.Backfill) + Beds.Sum(bed => bed.Backfill);

    /// <summary>What is made up under the floors, brought in, mm³.</summary>
    public double FillUnder => Beds.Sum(bed => bed.Fill);

    /// <summary>What is made up about the building, mm³ - under its pavings too.</summary>
    public double FillAbout => Open.Sum(dig => dig.Fill) + Pavings.Sum(dig => dig.Fill);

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
///
/// Only what the work builds is dug for (round 259): a foundation or floor there before it, kept, is not dug again - where a new dig
/// meets one, or an existing manhole or inspection chamber, it is an obstruction in the ground, stated; one taken down goes with the
/// demolition, to its lowest level. A new foundation under a floor kept is dug from the floor's underside, no topsoil stripped there.
///
/// Hard surfaces (round 261): where the work lays paving, a path, a drive or gravel - a region or a pad - the ground is dug down to take its
/// make-up, to the underside of its sub-base, its topsoil stripped and not put back.
///
/// Rock found below the ground (round 260): what is dug below it is broken up. And the services there before and kept in the ground -
/// pipes and conduits under it, not in a basement - that a dig comes within half a metre of, their tops above its bottom: a foundation's
/// trench or pit crossing one where it meets it over a short way, running alongside it where it meets it over a long one; a floor's ground
/// dug out over one, alongside it all the way.
/// </summary>
public static class Excavations
{
    /// <summary>How deep an excavation is before its faces are measured as supported, mm (NRM2 5.8, note 1).</summary>
    public const double SupportedOver = 250;

    /// <summary>How far the ground is moved before it counts as regraded - and its topsoil stripped - mm.</summary>
    public const double Regraded = 25;

    /// <summary>Less than this between where the ground is and where it is taken to, mm, it is not dug or made up at all - what a paving's make-up as deep as the topsoil leaves.</summary>
    private const double Unworked = 0.5;

    /// <summary>How near a dig a service kept in the ground comes before it is at risk, mm (round 260).</summary>
    public const double ServiceReach = 500;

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

    /// <summary>A floor there before the work and kept: its outline anticlockwise, and its underside, mm.</summary>
    private sealed record KeptFloor(Floor Floor, IReadOnlyList<Point2D> Outline, BoundingBox2D Box, double Formation);

    /// <summary>Something there before the work and kept, in the ground: what it is, its outline in plan, its underside and its top, mm.</summary>
    private sealed record Obstacle(string Said, IReadOnlyList<Point2D> Outline, BoundingBox2D Box, double Bottom, double Top);

    /// <summary>A surface the work lays or grades - a hard region, a pad: its outline anticlockwise, its box, its make-up where it is hard, how far it is raised over the ground, and its level (round 261).</summary>
    private sealed record Laid(Element Element, IReadOnlyList<Point2D> Outline, BoundingBox2D Box, PavingBuild? Build, double Offset, Guid LevelId);

    /// <summary>A pipe or conduit there before the work and kept: what it is, its size, its centre line's ends, half its outside, and the ground storey's level - the ground where none is modelled.</summary>
    private sealed record Service(string Type, string Size, Point3D A, Point3D B, double Radius, double Level, BoundingBox2D Box);

    /// <summary>The earthworks for the whole building.</summary>
    public static Earthworks Of(BimDocument document)
    {
        var site = new Site(document);
        var foundations = document.Elements.Where(Footings.IsFoundation).Where(element => element is not Pile && Phasing.Built(element))
            .Select(foundation => Dig(site, foundation)).Where(dig => dig is not null).Select(dig => dig!).ToList();
        var pavings = site.Regions.Where(laid => laid.Build is not null && GroundRegions.Host(document, (GroundRegion)laid.Element) is null).Select(laid => Paving(site, laid)).ToList();
        return new Earthworks(site.Topsoil, site.Water, site.Surfaces.Count > 0, site.Beds.Select(bed => Under(site, bed)).ToList(),
            site.Surfaces.Select(surface => About(site, surface)).Where(dig => dig is not null).Select(dig => dig!).ToList(), foundations) { RockDepth = site.Rock, Pavings = pavings };
    }

    /// <summary>What is dug for one foundation; none for one that is not dug for - a pile, bored, or one there before the work.</summary>
    public static FoundationDig? For(BimDocument document, Element foundation) =>
        foundation is Pile || !Footings.IsFoundation(foundation) || !Phasing.Built(foundation) ? null : Dig(new Site(document), foundation);

    // ---- the ground, and what stands in it -----------------------------------------------------------

    private sealed class Site
    {
        public Site(BimDocument document)
        {
            Document = document;
            Topsoil = Math.Max(0, document.ProjectInformation.TopsoilDepth);
            Water = Math.Max(0, document.ProjectInformation.GroundwaterDepth);
            Rock = Math.Max(0, document.ProjectInformation.RockDepth);
            Surfaces = document.All<Toposurface>().Where(surface => surface.Points.Count >= 3).ToList();
            Beds = BedsOf(document, Surfaces);
            var pieces = new List<Piece>();
            var stems = new List<Shape>();
            var order = 0;
            foreach (var foundation in document.Elements.Where(Footings.IsFoundation).Where(element => element is not Pile && Phasing.Built(element)))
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
            Obstacles = ObstaclesOf(document);
            Services = ServicesOf(document);
            Floors = document.All<Floor>().Where(floor => floor.Boundary.Count >= 3 && Phasing.Kept(floor)).Select(floor =>
            {
                IReadOnlyList<Point2D> outline = Polygon2D.SignedArea(floor.Boundary) < 0 ? floor.Boundary.Reverse().ToList() : floor.Boundary.ToList();
                return new KeptFloor(floor, outline, BoundingBox2D.Around(outline), floor.GetBottomElevation(document));
            }).ToList();
            Regions = document.All<GroundRegion>().Where(region => region.Boundary.Count >= 3 && Phasing.Built(region))
                .Select(region => new Laid(region, region.Boundary, BoundingBox2D.Around(region.Boundary), Pavings.Build(region), region.Offset, region.LevelId)).ToList();
        }

        /// <summary>The regions the work lays (round 261): paving, paths, drives and gravel, with their make-up; lawns and planting beds, with none.</summary>
        public IReadOnlyList<Laid> Regions { get; }

        /// <summary>The floors there before the work and kept.</summary>
        public IReadOnlyList<KeptFloor> Floors { get; }

        /// <summary>The floor kept over a point - the lowest, where they lie one over another - or none.</summary>
        public KeptFloor? KeptAt(Point2D at)
        {
            KeptFloor? found = null;
            foreach (var floor in Floors)
                if (Within(floor.Box, at) && Polygon2D.Contains(floor.Outline, at) && (found is null || floor.Formation < found.Formation)) found = floor;
            return found;
        }

        public BimDocument Document { get; }
        public double Topsoil { get; }
        public double Water { get; }
        public double Rock { get; }
        public IReadOnlyList<Toposurface> Surfaces { get; }
        public IReadOnlyList<Bed> Beds { get; }
        public IReadOnlyList<Piece> Pieces { get; }
        public IReadOnlyList<Shape> Stems { get; }
        public IReadOnlyList<Obstacle> Obstacles { get; }
        public IReadOnlyList<Service> Services { get; }

        /// <summary>
        /// The services kept in the ground a dig comes near: point by point along each, a tenth of a metre apart, where it is in the ground - not in a
        /// basement - within <see cref="ServiceReach"/> of the dig in plan and its top above the dig's bottom. Each stretch it comes near over is a crossing
        /// where it is no longer than <paramref name="crossing"/>, run alongside where longer.
        /// </summary>
        public IReadOnlyList<ServiceRisk> Risks(IReadOnlyList<(IReadOnlyList<Point2D> Outline, BoundingBox2D Box, double Bottom)> digs, double crossing)
        {
            if (Services.Count == 0 || digs.Count == 0) return Array.Empty<ServiceRisk>();
            var reach = digs.Select(dig => dig.Box).Aggregate((a, b) => a.Include(b)).Expand(ServiceReach);
            var found = new List<ServiceRisk>();
            foreach (var service in Services.Where(service => Overlap(service.Box, reach)))
            {
                var (a, b) = (new Point2D(service.A.X, service.A.Y), new Point2D(service.B.X, service.B.Y));
                var count = Math.Max(1, (int)Math.Ceiling(a.DistanceTo(b) / Step));
                var each = Math.Sqrt(Math.Pow(a.DistanceTo(b), 2) + Math.Pow(service.B.Z - service.A.Z, 2)) / count;
                double stretch = 0, alongside = 0, deepest = 0;
                var across = 0;
                void Close()
                {
                    if (stretch <= 0) return;
                    if (stretch > crossing) alongside += stretch;
                    else across++;
                    stretch = 0;
                }

                for (var k = 0; k < count; k++)
                {
                    var t = (k + 0.5) / count;
                    var at = a + (b - a) * t;
                    var top = service.A.Z + (service.B.Z - service.A.Z) * t + service.Radius;
                    var ground = Original(at, service.Level);
                    var near = top < ground - 1 && !Drainage.InBasement(Document, Point3D.On(at, top - service.Radius))
                        && digs.Any(dig => top > dig.Bottom + 1 && Within(dig.Box.Expand(ServiceReach), at) && Reaches(dig.Outline, at));
                    if (!near)
                    {
                        Close();
                        continue;
                    }

                    stretch += each;
                    deepest = Math.Max(deepest, ground - top);
                }

                Close();
                if (alongside > 0 || across > 0) found.Add(new ServiceRisk(service.Type, service.Size, deepest, alongside, across));
            }

            return found;
        }

        /// <summary>Whether a point is in an outline or within <see cref="ServiceReach"/> of it.</summary>
        private static bool Reaches(IReadOnlyList<Point2D> outline, Point2D at)
        {
            if (Polygon2D.Contains(outline, at)) return true;
            for (var i = 0; i < outline.Count; i++)
                if (Line2D.DistanceFromSegment(at, outline[i], outline[(i + 1) % outline.Count]) <= ServiceReach) return true;
            return false;
        }

        /// <summary>What is kept in the ground a dig meets: in its outline, below where it starts and above its bottom - in order, each once.</summary>
        public IReadOnlyList<string> In(IEnumerable<(IReadOnlyList<Point2D> Outline, BoundingBox2D Box, double Bottom, double Start)> digs) =>
            digs.SelectMany(dig => Obstacles.Where(obstacle => obstacle.Top > dig.Bottom + 1 && obstacle.Bottom < dig.Start - 1 && Overlap(obstacle.Box, dig.Box)
                    && Meet(dig.Outline, obstacle.Outline)).Select(obstacle => obstacle.Said))
                .Distinct().OrderBy(said => said, StringComparer.Ordinal).ToList();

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
            if (KeptAt(at) is { } kept) return Math.Min(Original(at, level), kept.Formation);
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
    /// What was there before the work and stays in the ground: foundations - each piece of them - and piles, and the manholes and inspection
    /// chambers of drains, from their invert up to their cover.
    /// </summary>
    private static IReadOnlyList<Obstacle> ObstaclesOf(BimDocument document)
    {
        var found = new List<Obstacle>();
        void Add(string said, IReadOnlyList<Point2D> outline, double bottom, double top)
        {
            if (outline.Count >= 3 && top > bottom) found.Add(new Obstacle(said, outline, BoundingBox2D.Around(outline), bottom, top));
        }

        foreach (var foundation in document.Elements.Where(Footings.IsFoundation).Where(Phasing.Kept))
        {
            if (foundation is Pile pile)
            {
                var head = Piles.Head(document, pile);
                Add("existing pile", Piles.Circle(Piles.Position(document, pile), pile.Diameter / 2), head - pile.Length, head);
                continue;
            }

            foreach (var (outline, bottom, top, _) in PiecesOf(document, foundation)) Add($"existing {ThingOf(foundation)}", outline, bottom, top);
        }

        foreach (var access in document.All<Component>().Where(Phasing.Kept))
        {
            if (document.FindType<ComponentType>(access.TypeId) is not { Form: ComponentForm.DrainAccess, Access: DrainAccessKind.Manhole or DrainAccessKind.InspectionChamber } type) continue;
            var (cos, sin) = (Math.Cos(access.Rotation * Math.PI / 180), Math.Sin(access.Rotation * Math.PI / 180));
            var outline = new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }.Select(corner =>
            {
                var (x, y) = (corner.Item1 * type.Width / 2, corner.Item2 * type.Depth / 2);
                return new Point2D(access.Location.X + x * cos - y * sin, access.Location.Y + x * sin + y * cos);
            }).ToList();
            var (cover, invert) = Drainage.Levels(document, access) is { } levels
                ? levels
                : ((document.FindLevel(access.LevelId)?.Elevation ?? 0) + access.Elevation, (document.FindLevel(access.LevelId)?.Elevation ?? 0) + access.Elevation - Math.Max(type.Height, 600));
            Add(type.Access == DrainAccessKind.Manhole ? "existing manhole" : "existing inspection chamber", outline, invert, cover);
        }

        return found;
    }

    /// <summary>
    /// The pipes and conduits there before the work and kept, that run along - not up - as services in the ground may: which are in it is seen point
    /// by point, against the ground surveyed or, where none is modelled, the ground storey's level - not their own storey's, which a pipe hung in a
    /// ceiling void is under.
    /// </summary>
    private static IReadOnlyList<Service> ServicesOf(BimDocument document)
    {
        var found = new List<Service>();
        var ground = Escape.Ground(document);
        void Add(string type, string size, (Point3D Start, Point3D End) ends, double outside)
        {
            var (a, b) = (new Point2D(ends.Start.X, ends.Start.Y), new Point2D(ends.End.X, ends.End.Y));
            if (a.DistanceTo(b) < 1) return;
            found.Add(new Service(type, size, ends.Start, ends.End, outside / 2, ground, BoundingBox2D.Around(new[] { a, b })));
        }

        foreach (var pipe in document.All<Pipe>().Where(Phasing.Kept))
        {
            var kind = pipe.Kind.Title().ToLowerInvariant();
            Add(Drainage.IsDrainage(pipe.Kind) ? $"{kind} drain" : $"{kind} pipe", SizeSaid(pipe.SizeName(document.FindType<PipeType>(pipe.TypeId))), pipe.Ends(document), pipe.Diameter + 2 * Math.Max(0, pipe.Insulation));
        }

        foreach (var conduit in document.All<Conduit>().Where(Phasing.Kept))
        {
            var size = conduit.Size(document);
            Add("cable duct", SizeSaid(size.Name), conduit.Ends(document), size.Outside);
        }

        return found;
    }

    /// <summary>A size's name as a description states it: "110mm" for "110 x 3.2", a trade size as it is.</summary>
    private static string SizeSaid(string name)
    {
        var size = name.IndexOf(" x ", StringComparison.Ordinal) is var at and > 0 ? name[..at] : name;
        return double.TryParse(size, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _) ? $"{size}mm" : size;
    }

    /// <summary>Whether two outlines in plan share more than a sliver - 0.01 m².</summary>
    private static bool Meet(IReadOnlyList<Point2D> a, IReadOnlyList<Point2D> b)
    {
        const double sliver = 1e4;
        if (Convex(b)) return Area(PlacedLoads.ClipToConvex(a, b)) > sliver;
        if (Convex(a)) return Area(PlacedLoads.ClipToConvex(b, a)) > sliver;
        return a.Any(point => Polygon2D.Contains(b, point)) || b.Any(point => Polygon2D.Contains(a, point));
    }

    /// <summary>
    /// The floors the building stands on: with ground modelled, those on its storey and below it - a
    /// basement's; with none, those on the lowest storey that has any.
    /// </summary>
    private static IReadOnlyList<Bed> BedsOf(BimDocument document, IReadOnlyList<Toposurface> surfaces)
    {
        double Elevation(Guid levelId) => document.FindLevel(levelId)?.Elevation ?? 0;
        var floors = document.All<Floor>().Where(floor => floor.Boundary.Count >= 3 && Phasing.Built(floor)).ToList();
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

    /// <summary>One foundation, as an obstruction names it: "pad foundation".</summary>
    private static string ThingOf(Element foundation) => foundation switch
    {
        WallFooting => "strip foundation",
        PadFooting => "pad foundation",
        GroundBeam => "ground beam",
        RaftFoundation => "raft foundation",
        Pile => "pile",
        _ => "foundation"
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

        double volume = 0, deepest = 0, wet = 0, backfill = 0, backfillArea = 0, stripped = 0, spread = 0, reduced = 0, dug = 0, through = 0, rock = 0;
        Floor? kept = null;

        void Take(Piece piece, Point2D at, double area, double stemArea, double start)
        {
            var bed = site.BedAt(at);
            var floor = bed is null ? site.KeptAt(at) : null;
            if (floor is not null)
            {
                kept ??= floor.Floor;
                through += area;
            }
            else if (bed is null && site.Topsoil > 0)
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
            if (site.Rock > 0) rock += area * Math.Max(0, Math.Min(start, site.Original(at, piece.Level) - site.Rock) - piece.Bottom);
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
                var key = (owner.Level, under?.Floor.Id ?? (under is null ? site.KeptAt(at)?.Floor.Id : null) ?? Guid.Empty);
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

        var obstructions = volume > 0
            ? site.In(own.Select(piece => (piece.Outline, piece.Box, piece.Bottom, site.Start(Polygon2D.Centroid(piece.Outline, piece.Box.Centre), piece.Level))))
            : Array.Empty<string>();
        var opposing = Opposing(site.Document, foundation);
        var services = volume > 0 ? site.Risks(own.Select(piece => (piece.Outline, piece.Box, piece.Bottom)).ToList(), 2 * (opposing + 2 * ServiceReach)) : Array.Empty<ServiceRisk>();
        return new FoundationDig(foundation, KindOf(foundation), volume, deepest, wet, backfill, backfillArea, faces, opposing, stripped, spread,
            dug > 0 && reduced > dug / 2) { Obstructions = obstructions, Through = kept, ThroughArea = through, InRock = rock, Services = services };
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
        double area = 0, volume = 0, deepest = 0, wet = 0, fill = 0, fillArea = 0, thickest = 0, backfill = 0, backfillArea = 0, rock = 0;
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
                if (site.Rock > 0) rock += piece * Math.Max(0, Math.Min(ground, original - site.Rock) - bed.Formation);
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

        var middle = Polygon2D.Centroid(bed.Outline, bed.Box.Centre);
        var obstructions = volume > 0
            ? site.In(new[] { (bed.Outline, bed.Box, bed.Formation, site.Original(middle, bed.Level) - site.Topsoil) })
            : Array.Empty<string>();
        var services = volume > 0 ? site.Risks(new[] { (bed.Outline, bed.Box, bed.Formation) }, 0) : Array.Empty<ServiceRisk>();
        return new BedDig(bed.Floor, bed.Basement, site.Topsoil > 0 ? area : 0, volume, deepest, wet, faces, Math.Min(bed.Box.Width, bed.Box.Height), fill, fillArea, thickest,
            backfill, backfillArea) { Obstructions = obstructions, InRock = rock, Services = services };
    }

    // ---- the ground about the building -------------------------------------------------------------------

    /// <summary>
    /// The ground about the building cut down and made up to its grading, over the ground's own grid: where
    /// it is moved more than <see cref="Regraded"/>, or the work lays a pad or a hard surface, its topsoil stripped
    /// first - and spread back again, unless it is paved over. Where it is paved, dug down to take the paving's
    /// make-up, to its sub-base's underside (round 261). Under the building's floors and its walls in the
    /// ground, measured with them.
    /// </summary>
    private static OpenDig? About(Site site, Toposurface surface)
    {
        if (Terrains.Grid(site.Document, surface) is not { } grid) return null;
        var pads = SitePads.On(site.Document, surface.LevelId).Where(pad => pad.Boundary.Count >= 3 && Phasing.Built(pad))
            .Select(pad => new Laid(pad, pad.Boundary, BoundingBox2D.Around(pad.Boundary), Pavings.Build(pad), 0, pad.LevelId)).ToList();
        var regions = site.Regions.Where(region => region.LevelId == surface.LevelId).ToList();
        var area = grid.Cell * grid.Cell;
        double cut = 0, deepest = 0, wet = 0, fill = 0, fillArea = 0, thickest = 0, stripped = 0, spread = 0, rock = 0;
        for (var i = 0; i < grid.Across; i++)
        for (var j = 0; j < grid.Up; j++)
        {
            if (grid.Under[i, j] != Terrains.GroundUnder.Open || grid.Before[i, j] is not { } before || grid.After[i, j] is not { } graded) continue;
            var at = grid.Centre(i, j);
            var region = regions.FirstOrDefault(each => Within(each.Box, at) && Polygon2D.Contains(each.Outline, at));

            // Where the grading leaves the ground as it was, it is as it was - but dug for a hard surface laid on it.
            if (!grid.Worked[i, j] && region?.Build is null) continue;
            var after = grid.Worked[i, j] ? graded : before;
            if (site.BedAt(at) is not null || site.KeptAt(at) is not null) continue;
            var pad = pads.FirstOrDefault(each => Within(each.Box, at) && Polygon2D.Contains(each.Outline, at));
            if (pad is null && region?.Build is null && Math.Abs(after - before) <= Regraded) continue;

            // Paved - a hard pad, or a hard region; a region laid over a pad as it is, a lawn or a bed in a patio left unpaved - its topsoil
            // is not put back: it is dug out from under it.
            var build = region is not null ? region.Build : pad?.Build;
            var paved = build is not null;
            var footed = site.Pieces.Any(piece => Within(piece.Box, at) && Polygon2D.Contains(piece.Outline, at));
            if (site.Topsoil > 0 && !footed)
            {
                stripped += area;
                if (!paved) spread += area;
            }

            var from = paved ? before - site.Topsoil : before;
            var formation = paved ? after + (region?.Offset ?? 0) - build!.Depth : after;
            // Where the make-up is as deep as the topsoil, the formation is the stripped ground: what the grid's two surfaces differ by there is no work.
            var change = formation - from;
            if (Math.Abs(change) < Unworked) continue;
            if (change < 0)
            {
                cut -= change * area;
                deepest = Math.Max(deepest, -change);
                if (site.Water > 0) wet += area * Math.Max(0, Math.Min(from, before - site.Water) - formation);
                if (site.Rock > 0) rock += area * Math.Max(0, Math.Min(from, before - site.Rock) - formation);
            }
            else if (change > 0)
            {
                fill += change * area;
                fillArea += area;
                thickest = Math.Max(thickest, change);
            }
        }

        return new OpenDig(surface, cut, deepest, wet, fill, fillArea, thickest, stripped, spread) { InRock = rock };
    }

    /// <summary>
    /// What is dug for a hard region where no ground is modelled under it (round 261): on its level - the ground as it was - its topsoil stripped,
    /// dug down to its formation, its make-up's depth under its surface; or made up to it, where it is raised more than that.
    /// </summary>
    private static PavingDig Paving(Site site, Laid laid)
    {
        var region = (GroundRegion)laid.Element;
        var area = Area(laid.Outline);
        var ground = site.Original(Polygon2D.Centroid(laid.Outline, laid.Box.Centre), site.Document.FindLevel(region.LevelId)?.Elevation ?? 0);
        var from = ground - site.Topsoil;
        var formation = ground + laid.Offset - laid.Build!.Depth;
        var change = formation - from;
        if (Math.Abs(change) < Unworked) change = 0;
        var wet = site.Water > 0 ? area * Math.Max(0, Math.Min(from, ground - site.Water) - formation) : 0;
        var rock = site.Rock > 0 ? area * Math.Max(0, Math.Min(from, ground - site.Rock) - formation) : 0;
        return new PavingDig(region, site.Topsoil > 0 ? area : 0, Math.Max(0, -change) * area, Math.Max(0, -change), wet,
            Math.Max(0, change) * area, change > 0 ? area : 0, Math.Max(0, change)) { InRock = rock };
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
