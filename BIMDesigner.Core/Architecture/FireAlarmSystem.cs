using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A US building's fire alarm system: whether the International Building Code (2021, 907) asks one, and whether its parts are where it and NFPA 72
/// (2019) put them - in a building other than a house, and in an apartment building's common parts.
///
/// Its detectors reach every point of the ceiling of the room they are in (17.6.3.1.1, 17.7.3.2.3.1): under deep beams in each pocket, or closer
/// across them (17.7.3.2.4.2, 17.6.3.3.1), under a sloping ceiling with a row by its peak, a heat detector's reach less the higher the ceiling. A room
/// with a detector in it is taken as one its detectors cover - but for the control unit's own - and so is each room the IBC asks smoke detection in, or
/// every room where the project's detection is throughout (17.5.3.1). Its visible appliances cover each room of public or common use by their candela
/// (18.5.5.5.1), a corridor by its own rule (18.5.5.6) and a sleeping room's pillow (18.5.5.8); its pull stations are by each exit and no more than
/// 200 ft's walk away, unless it is sprinklered (IBC 907.4.2.1).
///
/// Rooms parted by nothing but room separation lines are one space: a detector or a strobe in one of them reaches into the next.
///
/// How loud its horns are, and carbon monoxide detection by the IBC (915), are worked out beside a UK building's system by BS 5839-1 (round 257).
///
/// Not worked out: a voice system's words, exits grouped over 40 ft wide, detectors by doors held open and in ducts, beams under a sloping ceiling,
/// moving air's effect on spacing, and an ambulatory care facility's or a high-rise's own systems.
/// </summary>
public static partial class FireAlarmSystem
{
    /// <summary>Less of a room than this left out of reach is not said, mm²: a rounding of its corners.</summary>
    private const double Slight = 0.5e6;

    private static bool Named(Room room, params string[] words) => words.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether a room is judged by these rules: in a US building other than a house, not in a dwelling unit - nor a home's where no units are named.</summary>
    public static bool Reaches(BimDocument document, Room room) =>
        IbcOccupancy.Reaches(document, room) || Apartments.Applies(document) && Dwellings.Of(room).Length == 0 && Dwellings.Named(document).Count > 0;

    private static T Kept<T>(BimDocument document, string what, object? of, Func<T> work) =>
        ModelCache.Of(document) is { } cache ? cache.Keep($"fire alarm: {what}", document, of, null, work) : work();

    /// <summary>The system's parts in the building.</summary>
    private static IReadOnlyList<(Component Piece, ComponentType Type)> Parts(BimDocument document) => Kept(document, "parts", null, () =>
        document.All<Component>().Select(piece => (Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId)))
            .Where(entry => entry.Type is not null && Alarms.SystemPart(entry.Type)).Select(entry => (entry.Piece, entry.Type!)).ToList());

    // --- A room's ceiling ------------------------------------------------------------------------------------------------------------

    /// <summary>A square of a room's floor: its middle, how high the ceiling over it is, and what that is.</summary>
    private sealed record Cell(Point2D At, double Height, Slab? By);

    /// <summary>A room laid out in squares under its ceiling: null where a square is outside it.</summary>
    private sealed record Shape(Room Room, IReadOnlyList<Point2D> Outline, double Floor, double Step, Cell?[,] Cells, IReadOnlyList<Slab> Covers)
    {
        public double Highest { get; } = Cells.Cast<Cell?>().Where(cell => cell is not null).Select(cell => cell!.Height).DefaultIfEmpty(0).Max();

        public IEnumerable<(int I, int J, Cell Cell)> All()
        {
            for (var i = 0; i < Cells.GetLength(0); i++)
                for (var j = 0; j < Cells.GetLength(1); j++)
                    if (Cells[i, j] is { } cell) yield return (i, j, cell);
        }

        public Cell? At(int i, int j) => i < 0 || j < 0 || i >= Cells.GetLength(0) || j >= Cells.GetLength(1) ? null : Cells[i, j];

        /// <summary>The square a point is in, or the nearest one to it.</summary>
        public (int I, int J)? Of(Point2D at)
        {
            (int, int)? best = null;
            var nearest = double.PositiveInfinity;
            foreach (var (i, j, cell) in All())
                if (cell.At.DistanceTo(at) is var far && far < nearest) (best, nearest) = ((i, j), far);
            return best;
        }
    }

    private static Shape? ShapeOf(BimDocument document, Room room) => Kept(document, "shape", room, () =>
    {
        var boundary = room.GetBoundary(document);
        if (!boundary.IsEnclosed || boundary.Polygon.Count < 3) return null;
        var outline = boundary.Polygon;
        var (left, right, bottom, top) = (outline.Min(p => p.X), outline.Max(p => p.X), outline.Min(p => p.Y), outline.Max(p => p.Y));
        var step = Math.Max(200, Math.Sqrt((right - left) * (top - bottom) / 12000));
        var (columns, rows) = (Math.Max(1, (int)Math.Ceiling((right - left) / step)), Math.Max(1, (int)Math.Ceiling((top - bottom) / step)));
        var floor = RoomHeadroom.Floor(document, room);
        var covers = RoomHeadroom.Covers(document, room, outline);
        var cells = new Cell?[columns, rows];
        for (var i = 0; i < columns; i++)
            for (var j = 0; j < rows; j++)
            {
                var at = new Point2D(left + (i + 0.5) * step, bottom + (j + 0.5) * step);
                if (!Polygon2D.Contains(outline, at)) continue;
                var over = RoomHeadroom.Over(document, floor, at, covers);
                cells[i, j] = new Cell(at, over?.Headroom ?? room.Height, over?.By);
            }

        return new Shape(room, outline, floor, step, cells, covers);
    });

    /// <summary>
    /// How far a piece hangs under what is over it, mm - the ceiling, or a beam it is fixed to the bottom of: nothing where it is up against it, less than
    /// nothing above it, null where nothing is over it.
    /// </summary>
    internal static double? Drop(BimDocument document, Component piece, ComponentType type)
    {
        var top = ComponentHosting.BaseElevation(document, piece, type) + type.Height;
        var room = RoomsOf.Containing(document, piece.LevelId, piece.Location);
        double? ceiling = null;
        if (room?.GetBoundary(document) is { IsEnclosed: true, Polygon.Count: >= 3 } boundary)
        {
            var floor = RoomHeadroom.Floor(document, room);
            if (RoomHeadroom.Over(document, floor, piece.Location, RoomHeadroom.Covers(document, room, boundary.Polygon)) is { } over) ceiling = floor + over.Headroom;
        }

        ceiling ??= Services.CeilingOver(document, piece.LevelId, piece.Location);
        if (ceiling is null) return null;
        var beams = document.All<Beam>().Where(beam => beam.Length >= 1 && beam.Usage != BeamUsage.Brace && Polygon2D.Contains(Beams.Footprint(document, beam), piece.Location))
            .Select(beam => Beams.UndersideAt(document, beam, piece.Location)).Where(under => under >= top - 50 && under < ceiling).ToList();
        return (beams.Count > 0 ? beams.Min() : ceiling.Value) - top;
    }

    /// <summary>How steep a ceiling is over a square, its rise a unit of run, by the squares beside it under the same piece of it.</summary>
    private static double Slope(Shape shape, int i, int j)
    {
        var here = shape.At(i, j)!;
        double Along(int di, int dj) => shape.At(i + di, j + dj) is { } next && ReferenceEquals(next.By, here.By) ? Math.Abs(next.Height - here.Height) / shape.Step : 0;
        var (x, y) = (Math.Max(Along(1, 0), Along(-1, 0)), Math.Max(Along(0, 1), Along(0, -1)));
        return Math.Sqrt(x * x + y * y);
    }

    /// <summary>
    /// The highest line of a room's ceiling where it slopes, more than half of it steeper than 1 in 8 - its peak, or a shed's high side - as points in plan,
    /// and how steep it is; none where it is level.
    /// </summary>
    private static (IReadOnlyList<Point2D> Line, double Slope)? Peak(Shape shape)
    {
        var slopes = shape.All().Where(entry => entry.Cell.By is Roof).Select(entry => Slope(shape, entry.I, entry.J)).ToList();
        var steep = slopes.Where(slope => slope > Nfpa72.Level + 1e-4).ToList();
        if (steep.Count == 0 || steep.Count * 2 < shape.All().Count()) return null;
        var slope = steep.OrderBy(each => each).ElementAt(steep.Count / 2);
        return (shape.All().Where(entry => entry.Cell.Height >= shape.Highest - slope * shape.Step / 2 - 1).Select(entry => entry.Cell.At).ToList(), slope);
    }

    /// <summary>Whether a ceiling slopes over a point of a room, and how far the point is in plan from its highest line, mm: null where it is level there.</summary>
    internal static double? FromPeak(BimDocument document, Room room, Point2D at) =>
        ShapeOf(document, room) is { } shape && Peak(shape) is var (line, _) ? line.Min(point => point.DistanceTo(at)) : null;

    // --- Beams -----------------------------------------------------------------------------------------------------------------------

    /// <summary>A beam across a room under its ceiling: its line, how deep it hangs, and how far under the ceiling its top is, mm.</summary>
    private sealed record Hung(Point2D Start, Point2D End, double Depth, double Gap)
    {
        public Vector2D Way => (End - Start).NormalisedOrDefault(Vector2D.UnitX);
    }

    private static IReadOnlyList<Hung> BeamsUnder(BimDocument document, Shape shape) => Kept<IReadOnlyList<Hung>>(document, "beams", shape.Room, () =>
    {
        var found = new List<Hung>();
        foreach (var beam in document.All<Beam>().Where(beam => beam.Length >= 1 && beam.Usage != BeamUsage.Brace))
        {
            var inside = Enumerable.Range(0, 21).Select(i => i / 20.0).Where(t => Polygon2D.Contains(shape.Outline, beam.Start + (beam.End - beam.Start) * t)).ToList();
            if (inside.Count == 0) continue;
            var middle = inside[inside.Count / 2];
            var at = beam.Start + (beam.End - beam.Start) * middle;
            var ceiling = RoomHeadroom.Over(document, shape.Floor, at, shape.Covers)?.Headroom ?? shape.Room.Height;
            var (under, top) = (Beams.Bottom(document, beam, middle) - shape.Floor, Beams.Top(document, beam, middle) - shape.Floor);
            if (under <= 1200 || under >= ceiling - 1) continue;
            found.Add(new Hung(beam.Start, beam.End, Math.Min(ceiling, top) - under, Math.Max(0, ceiling - top)));
        }

        return found;
    });

    /// <summary>
    /// The pockets a room's deep beams part its ceiling into: which each square is in, how wide each is - from beam to beam, its narrower way where they
    /// cross - and which way the beams run, and whether they cross.
    /// </summary>
    private sealed record Pockets(int[,] Of, IReadOnlyDictionary<int, double> Width, Vector2D Along, bool Crossing, double Deepest);

    private static Pockets? PocketsOf(Shape shape, IReadOnlyList<Hung> deep)
    {
        if (deep.Count == 0) return null;

        // The way most of their length runs, and whether any crosses it.
        var along = deep.OrderByDescending(one => deep.Where(other => Math.Abs(one.Way.Cross(other.Way)) < 0.3).Sum(other => other.Start.DistanceTo(other.End))).First().Way;
        var crossing = deep.Any(beam => Math.Abs(beam.Way.Cross(along)) > 0.7);
        var across = along.PerpendicularLeft();

        // Whether a step from square to square goes under a beam's middle line, its ends taken on to the walls.
        bool Crosses(Point2D a, Point2D b) => deep.Any(beam =>
        {
            var (sideA, sideB) = (beam.Way.Cross(a - beam.Start), beam.Way.Cross(b - beam.Start));
            if (sideA >= 0 == sideB >= 0) return false;
            var at = beam.Way.Dot(a - beam.Start) + (beam.Way.Dot(b - beam.Start) - beam.Way.Dot(a - beam.Start)) * (sideA / (sideA - sideB));
            return at >= -300 && at <= beam.Start.DistanceTo(beam.End) + 300;
        });

        var pocket = new int[shape.Cells.GetLength(0), shape.Cells.GetLength(1)];
        var widths = new Dictionary<int, double>();
        var count = 0;
        foreach (var (i, j, _) in shape.All())
        {
            if (pocket[i, j] > 0) continue;
            pocket[i, j] = ++count;
            var queue = new Queue<(int, int)>(new[] { (i, j) });
            var (a0, a1, l0, l1) = (double.MaxValue, double.MinValue, double.MaxValue, double.MinValue);
            while (queue.TryDequeue(out var here))
            {
                var at = shape.Cells[here.Item1, here.Item2]!.At;
                var (a, l) = (across.X * at.X + across.Y * at.Y, along.X * at.X + along.Y * at.Y);
                (a0, a1, l0, l1) = (Math.Min(a0, a), Math.Max(a1, a), Math.Min(l0, l), Math.Max(l1, l));
                foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    if (shape.At(here.Item1 + di, here.Item2 + dj) is { } next && pocket[here.Item1 + di, here.Item2 + dj] == 0 && !Crosses(at, next.At))
                    {
                        pocket[here.Item1 + di, here.Item2 + dj] = count;
                        queue.Enqueue((here.Item1 + di, here.Item2 + dj));
                    }
            }

            widths[count] = (crossing ? Math.Min(a1 - a0, l1 - l0) : a1 - a0) + shape.Step;
        }

        return new Pockets(pocket, widths, along, crossing, deep.Max(beam => beam.Depth));
    }

    // --- Detectors -------------------------------------------------------------------------------------------------------------------

    /// <summary>How a room's detectors leave it: the squares of its ceiling none reaches, and the rule that asks for them, said.</summary>
    private sealed record Reached(IReadOnlyList<(int I, int J)> Bare, string Rule);

    /// <summary>A room and those open to it, across a room separation line and no wall, and the walls round them all.</summary>
    private sealed record Space(IReadOnlyList<IReadOnlyList<Point2D>> Outlines, IReadOnlyList<(Point2D A, Point2D B)> Walls);

    private static Space SpaceOf(BimDocument document, Room room) => Kept(document, "space", room, () =>
    {
        var outlines = RoomWays.On(document, room.LevelId).Space(room).Select(other => other.GetBoundary(document)).Where(boundary => boundary.IsEnclosed && boundary.Polygon.Count >= 3)
            .Select(boundary => boundary.Polygon).ToList();
        var lines = document.All<RoomSeparator>().Where(line => line.LevelId == room.LevelId).ToList();
        var walls = outlines.SelectMany(outline => Enumerable.Range(0, outline.Count).Select(i => (A: outline[i], B: outline[(i + 1) % outline.Count])))
            .Where(side => !lines.Any(line => new[] { side.A.MidpointTo(side.B), side.A + (side.B - side.A) * 0.1, side.A + (side.B - side.A) * 0.9 }.All(at => Line2D.DistanceFromSegment(at, line.Start, line.End) < 50))).ToList();
        return new Space(outlines, walls);
    });

    /// <summary>The detectors over a room, or over the space it is part of, under their ceiling: not one up in the void over it.</summary>
    private static IReadOnlyList<(Component Piece, ComponentType Type)> DetectorsIn(BimDocument document, Shape shape, bool near = false)
    {
        var over = near ? SpaceOf(document, shape.Room).Outlines : new[] { shape.Outline };
        return Parts(document).Where(entry => Alarms.Detector(entry.Type) && entry.Piece.LevelId == shape.Room.LevelId && over.Any(outline => Polygon2D.Contains(outline, entry.Piece.Location))
                                              && !(Drop(document, entry.Piece, entry.Type) < -50)).ToList();
    }

    private static string Length(double mm) => Units.FormatLength(mm);

    /// <summary>Which squares of a room's ceiling its detectors do not reach.</summary>
    private static Reached Reach(BimDocument document, Shape shape, IReadOnlyList<(Component Piece, ComponentType Type)> detectors)
    {
        if (!document.ProjectInformation.ClearanceStandard.IsUs()) return BritishReach(document, shape, detectors);
        var height = shape.Highest;
        var level = Peak(shape) is null;
        var beams = level ? BeamsUnder(document, shape) : Array.Empty<Hung>();

        // Under smoke detectors, beams a tenth of the ceiling's height deep or more count, unless the gap over them is more than 15 % of it; none do in a
        // room of 900 sq ft or less, or in a corridor 15 ft wide or less they run across.
        var smooth = Polygon2D.Area(shape.Outline) <= Nfpa72.SmoothRoom || Circulation.IsCorridor(shape.Room, shape.Outline) && WidthOf(shape.Outline) <= Nfpa72.SmoothCorridor + 0.5;
        var forSmoke = smooth ? null : PocketsOf(shape, beams.Where(beam => beam.Depth >= 0.1 * height - 0.5 && beam.Gap <= 0.15 * height).ToList());

        // Under heat detectors, beams over 4 in deep; each bay its own between beams over 18 in deep and over 8 ft apart.
        var heatBeams = beams.Where(beam => beam.Depth > 4 * Units.MillimetresPerInch + 0.5 && beam.Gap <= 0.15 * height).ToList();
        var forHeat = detectors.Any(entry => entry.Type.Form == ComponentForm.HeatDetector) ? PocketsOf(shape, heatBeams) : null;

        var reach = detectors.Select(entry =>
        {
            var heat = entry.Type.Form == ComponentForm.HeatDetector;
            var place = shape.Of(entry.Piece.Location);

            // One in the next open space is in no pocket here, unless it is just over the line.
            if (place is var (p, q) && shape.Cells[p, q]!.At.DistanceTo(entry.Piece.Location) > 2 * shape.Step) place = null;
            var over = place is var (i, j) ? shape.Cells[i, j]!.Height : height;
            var spacing = heat ? Nfpa72.HeatSpacing(ListedSpacing(entry.Type), over) : Nfpa72.SmokeSpacing;
            return (entry.Piece.Location, Heat: heat, Far: Nfpa72.Reach(spacing) + 1, Pocket: place is var (a, b) ? (heat ? forHeat : forSmoke)?.Of[a, b] ?? 0 : 0);
        }).ToList();

        bool Covers((Point2D Location, bool Heat, double Far, int Pocket) detector, int i, int j, Point2D at)
        {
            var pockets = detector.Heat ? forHeat : forSmoke;
            if (pockets is null) return detector.Location.DistanceTo(at) <= detector.Far;
            var own = pockets.Of[i, j];
            var width = pockets.Width[own];
            var alone = detector.Heat ? pockets.Deepest > 18 * Units.MillimetresPerInch + 0.5 && width > 8 * Units.MillimetresPerFoot + 0.5 : width >= 0.4 * height - 0.5;
            if (alone) return detector.Pocket == own && detector.Location.DistanceTo(at) <= detector.Far;

            // Half the spacing across the beams - for heat detectors two thirds - and both ways where they cross.
            var closer = detector.Heat ? 1.5 : 2;
            var way = at - detector.Location;
            var (along, across) = (way.Dot(pockets.Along) * (pockets.Crossing ? closer : 1), way.Cross(pockets.Along) * closer);
            return Math.Sqrt(along * along + across * across) <= detector.Far;
        }

        var bare = shape.All().Where(entry => !reach.Any(detector => Covers(detector, entry.I, entry.J, entry.Cell.At))).Select(entry => (entry.I, entry.J)).ToList();
        return new Reached(bare, Asks());

        string Asks()
        {
            var smoke = detectors.Any(entry => entry.Type.Form == ComponentForm.SmokeDetector);
            if (smoke || detectors.Count == 0)
            {
                if (forSmoke is null) return $"NFPA 72 (17.7.3.2.3.1) asks every point of a ceiling within {Length(21 * Units.MillimetresPerFoot)} of a smoke detector, 0.7 of their {Length(Nfpa72.SmokeSpacing)} spacing";
                var wide = bare.Any(square => forSmoke.Width[forSmoke.Of[square.I, square.J]] >= 0.4 * height - 0.5);
                return wide
                    ? $"NFPA 72 (17.7.3.2.4.2) asks a smoke detector in each pocket between beams {Length(forSmoke.Deepest)} deep, a tenth of the ceiling's {Length(height)} or more, where they are 0.4 of it apart or more"
                    : $"NFPA 72 (17.7.3.2.4.2) asks smoke detectors half their {Length(Nfpa72.SmokeSpacing)} spacing apart across beams {Length(forSmoke.Deepest)} deep, a tenth of the ceiling's {Length(height)} or more";
            }

            var listed = detectors.Min(entry => ListedSpacing(entry.Type));
            var spacing = Nfpa72.HeatSpacing(listed, height);
            var high = spacing < listed - 0.5 ? $", {Length(spacing)} under a ceiling {Length(height)} high (Table 17.6.3.5.1)" : string.Empty;
            return forHeat is null
                ? $"NFPA 72 (17.6.3.1.1) asks every point of a ceiling within 0.7 of a heat detector's spacing of one, the {Length(listed)} it is listed for{high}"
                : $"NFPA 72 (17.6.3.3.1) asks heat detectors no more than two thirds of their {Length(listed)} spacing apart across beams over 4 in deep{high}, each bay its own between beams over 18 in deep and over 8 ft apart";
        }
    }

    /// <summary>A heat detector's listed spacing, mm: its type's, or the usual 50 ft.</summary>
    public static double ListedSpacing(ComponentType type) => type.ListedSpacing > 0 ? type.ListedSpacing : Nfpa72.UsualHeatSpacing;

    /// <summary>How wide a corridor is, mm, whatever way it turns: the width a band of its area and perimeter has.</summary>
    private static double WidthOf(IReadOnlyList<Point2D> outline)
    {
        var (area, half) = (Polygon2D.Area(outline), Polygon2D.Perimeter(outline) / 2);
        return (half - Math.Sqrt(Math.Max(0, half * half - 4 * area))) / 2;
    }

    /// <summary>
    /// Why a room is asked automatic detection: the project's is throughout (NFPA 72 17.5.3.1), or the IBC asks smoke detection there - a hotel's
    /// corridors (907.2.8.2), a college dormitory's corridors and common spaces (907.2.9.3), an assisted living building's (907.2.6.1), a nursing home's
    /// corridors (907.2.6.2), a detention building's housing (907.2.6.3.3) - or null where none is.
    /// </summary>
    private static string? DetectionAsked(BimDocument document, Room room, IReadOnlyList<Point2D> outline)
    {
        if (document.ProjectInformation.DetectionThroughout) return "the project's detection is throughout, and NFPA 72 (17.5.3.1) asks a detector in every room of total coverage";
        if (!IbcOccupancy.Applies(document) || Named(room, "stair", "elevator", "shaft")) return null;
        var corridor = Circulation.IsCorridor(room, outline);
        switch (IbcOccupancy.Group(document))
        {
            case IbcGroup.Transient when corridor:
                return "the IBC (907.2.8.2) asks an automatic smoke detection system throughout a hotel's interior corridors serving its sleeping units";
            case IbcGroup.Dormitory when corridor || Named(room, "lobby", "lounge", "common", "laundry", "mechanical", "storage"):
                return "the IBC (907.2.9.3) asks smoke detection in a college dormitory's corridors, common spaces, laundry, mechanical and storage rooms";
            case IbcGroup.AssistedLiving when corridor || Named(room, "waiting") || !document.ProjectInformation.Sprinklered && !IbcOccupancy.Sleeps(document, room)
                                                       && Named(room, "living", "dining", "lounge", "day room", "activity", "recreation"):
                return "the IBC (907.2.6.1) asks an automatic smoke detection system in an assisted living building's corridors, the waiting areas open to them and, unless it is sprinklered, its living spaces";
            case IbcGroup.Nursing when corridor:
                return "the IBC (907.2.6.2) asks an automatic smoke detection system in a nursing home's corridors";
            case IbcGroup.Detention when Named(room, "cell", "day room", "dayroom", "housing"):
                return "the IBC (907.2.6.3.3) asks an automatic smoke detection system throughout a detention building's housing";
            default: return null;
        }
    }

    private static IEnumerable<string> Detection(BimDocument document, Shape shape)
    {
        var asked = DetectionAsked(document, shape.Room, shape.Outline);
        var own = DetectorsIn(document, shape);
        if (own.Count == 0 && asked is null) yield break;
        var detectors = DetectorsIn(document, shape, near: true);
        if (detectors.Count == 0)
        {
            if (asked is not null) yield return $"no automatic fire detector in it - {asked}";
            yield break;
        }

        // The control unit's own detector covers the unit, not its room (907.4.1).
        if (asked is null && detectors.All(entry => Parts(document).Any(part => part.Type.Form == ComponentForm.FireAlarmPanel && part.Piece.LevelId == shape.Room.LevelId
                && Polygon2D.Contains(shape.Outline, part.Piece.Location) && part.Piece.Location.DistanceTo(entry.Piece.Location) <= Nfpa72.Reach(Nfpa72.SmokeSpacing)))) yield break;

        var reached = Reach(document, shape, detectors);
        if (reached.Bare.Count * shape.Step * shape.Step >= Slight)
            yield return $"{Units.SquareMetres(reached.Bare.Count * shape.Step * shape.Step, "0.0")} of its ceiling is out of its {(detectors.Count == 1 ? "detector's" : $"{detectors.Count} detectors'")} reach - {reached.Rule}";

        if (own.Count > 0 && Peak(shape) is var (line, slope))
        {
            var near = own.Min(entry => line.Min(point => point.DistanceTo(entry.Piece.Location)));
            if (near > Nfpa72.PeakBand + shape.Step / 2)
                yield return $"its ceiling rises {slope * 12:0.#} in 12 and its nearest detector is {Length(near)} from the highest line of it, in plan - NFPA 72 ({(detectors.All(entry => entry.Type.Form == ComponentForm.HeatDetector) ? "17.6.3.4.2.1" : "17.7.3.3")}) asks the first row within {Length(Nfpa72.PeakBand)} of the peak, or of a shed's high side";
        }
    }

    // --- Visible appliances ---------------------------------------------------------------------------------------------------------

    /// <summary>A visible appliance in a room: where it is on its wall or ceiling, which way it faces, its candela, its lens' foot over the floor, and the side of the square it covers, mm.</summary>
    private sealed record Strobe(Component Piece, Point2D At, Vector2D Facing, bool OnWall, double Candela, double Lens, double Square);

    /// <summary>Whether a piece is fixed on a wall - or on the ceiling: by what hosts it, or its type's way of being placed.</summary>
    private static bool OnWall(BimDocument document, Component piece, ComponentType type) => ComponentHosting.KindOf(document, piece) switch
    {
        ComponentHostKind.WallFace => true,
        ComponentHostKind.SlabFace => false,
        _ => type.Placement == ComponentPlacement.FaceBased
    };

    private static IReadOnlyList<Strobe> StrobesIn(BimDocument document, Shape shape, bool near = false)
    {
        var over = near ? SpaceOf(document, shape.Room).Outlines : new[] { shape.Outline };
        return Parts(document).Where(entry => (entry.Type.Candela > 0 || entry.Type.Form == ComponentForm.VisualAlarm) && entry.Piece.LevelId == shape.Room.LevelId && over.Any(outline => Polygon2D.Contains(outline, entry.Piece.Location)))
            .Select(entry =>
            {
                var (piece, type) = entry;
                var wall = OnWall(document, piece, type);
                var lens = ComponentHosting.BaseElevation(document, piece, type) - shape.Floor;

                // On a wall under a ceiling too low for 80 in, the room it covers is less by twice what it is short of it (18.5.5.3).
                var square = wall ? Math.Max(0, Nfpa72.WallSquare(type.Candela) - 2 * Math.Max(0, Nfpa72.LensLeast - lens)) : Nfpa72.CeilingSquare(type.Candela, lens);
                return new Strobe(piece, wall ? piece.Location - piece.Facing * (type.Depth / 2) : piece.Location, piece.Facing, wall, type.Candela, lens, square);
            }).ToList();
    }

    /// <summary>Whether a straight line between two points of a space stays in it, no corner of its walls in the way.</summary>
    private static bool Sees(IReadOnlyList<(Point2D A, Point2D B)> walls, Point2D a, Point2D b)
    {
        static double Cross(Point2D o, Point2D p, Point2D q) => (p.X - o.X) * (q.Y - o.Y) - (p.Y - o.Y) * (q.X - o.X);
        foreach (var (c, d) in walls)
        {
            var (d1, d2, d3, d4) = (Cross(c, d, a), Cross(c, d, b), Cross(a, b, c), Cross(a, b, d));
            if ((d1 > 1e-6 && d2 < -1e-6 || d1 < -1e-6 && d2 > 1e-6) && (d3 > 1e-6 && d4 < -1e-6 || d3 < -1e-6 && d4 > 1e-6)) return false;
        }

        return true;
    }

    /// <summary>How far a point is to the side of an appliance and in front of it: on a ceiling, the two ways across the room.</summary>
    private static (double Aside, double Ahead) From(Strobe strobe, Point2D at, Vector2D along)
    {
        var way = at - strobe.At;
        return strobe.OnWall ? (Math.Abs(way.Cross(strobe.Facing)), way.Dot(strobe.Facing)) : (Math.Abs(way.Cross(along)), Math.Abs(way.Dot(along)));
    }

    private static Vector2D LongWay(IReadOnlyList<Point2D> outline)
    {
        var longest = Enumerable.Range(0, outline.Count).MaxBy(i => outline[i].DistanceTo(outline[(i + 1) % outline.Count]));
        return (outline[(longest + 1) % outline.Count] - outline[longest]).NormalisedOrDefault(Vector2D.UnitX);
    }

    /// <summary>The squares of a room no visible appliance covers by the tables of 18.5.5.5: as wide each way of one on a wall and as deep as its candela has it, or round one on the ceiling.</summary>
    private static IReadOnlyList<(int I, int J)> Dark(BimDocument document, Shape shape, IReadOnlyList<Strobe> strobes)
    {
        var along = LongWay(shape.Outline);
        var around = SpaceOf(document, shape.Room).Walls;

        // Four, one on each wall: each needs less (the table's second column).
        var walls = strobes.Where(strobe => strobe.OnWall).ToList();
        var sides = new[] { along, -along, along.PerpendicularLeft(), -along.PerpendicularLeft() };
        if (sides.All(side => walls.Any(strobe => strobe.Facing.Dot(side) > 0.9)) && Toilets.Size(shape.Outline).Long <= Nfpa72.FourSquare(walls.Min(strobe => strobe.Candela)) + 1)
            return Array.Empty<(int, int)>();

        bool Lit(Strobe strobe, Point2D at)
        {
            var (aside, ahead) = From(strobe, at, along);
            var within = strobe.OnWall ? aside <= strobe.Square / 2 + 1 && ahead >= -1 && ahead <= strobe.Square + 1 : aside <= strobe.Square / 2 + 1 && ahead <= strobe.Square / 2 + 1;
            return within && Sees(around, strobe.OnWall ? strobe.At + strobe.Facing * 20 : strobe.At, at);
        }

        return shape.All().Where(entry => !strobes.Any(strobe => Lit(strobe, entry.Cell.At))).Select(entry => (entry.I, entry.J)).ToList();
    }

    /// <summary>How far each square of a room is from one of them, walked from square to square, mm.</summary>
    private static double[,] Field(Shape shape, (int I, int J) from)
    {
        var (columns, rows) = (shape.Cells.GetLength(0), shape.Cells.GetLength(1));
        var distance = new double[columns, rows];
        for (var i = 0; i < columns; i++)
            for (var j = 0; j < rows; j++) distance[i, j] = double.PositiveInfinity;
        var steps = (from i in Enumerable.Range(-2, 5) from j in Enumerable.Range(-2, 5) where Math.Abs(i) + Math.Abs(j) is 1 or 3 || Math.Abs(i) == 1 && Math.Abs(j) == 1 select (I: i, J: j, Far: Math.Sqrt(i * i + j * j) * shape.Step)).ToList();
        var queue = new PriorityQueue<(int I, int J), double>();
        distance[from.I, from.J] = 0;
        queue.Enqueue(from, 0);
        while (queue.TryDequeue(out var here, out var at))
        {
            if (at > distance[here.I, here.J] + 1e-6) continue;
            foreach (var (di, dj, far) in steps)
            {
                var (i, j) = (here.I + di, here.J + dj);
                if (shape.At(i, j) is not { } next || at + far >= distance[i, j] - 1e-6) continue;
                if (Math.Abs(di) + Math.Abs(dj) == 3 && !Polygon2D.Contains(shape.Outline, shape.Cells[here.I, here.J]!.At.MidpointTo(next.At))) continue;
                distance[i, j] = at + far;
                queue.Enqueue((i, j), at + far);
            }
        }

        return distance;
    }

    /// <summary>
    /// What a corridor's visible appliances fall short of by its own rule (18.5.5.6): 15 cd at least, within 15 ft of each end and 100 ft apart, along it;
    /// null where they meet it, or the corridor is wider than 20 ft, which a room's tables are for.
    /// </summary>
    private static (string? Said, bool Met) Corridor(Shape shape, IReadOnlyList<Strobe> strobes)
    {
        var width = WidthOf(shape.Outline);
        if (width > Nfpa72.CorridorWidth + 0.5) return (null, false);
        var bright = strobes.Where(strobe => strobe.Candela >= Nfpa72.CorridorCandela - 0.05).ToList();
        if (bright.Count == 0) return ("no visible alarm of 15 cd or more in it", false);
        var places = bright.Select(strobe => shape.Of(strobe.At)).OfType<(int I, int J)>().ToList();
        var fields = places.Select(place => Field(shape, place)).ToList();
        var end = Math.Sqrt(Nfpa72.CorridorEnd * Nfpa72.CorridorEnd + width * width) + shape.Step;
        var worst = 0.0;
        foreach (var (i, j, _) in shape.All())
        {
            var nearest = fields.Min(field => field[i, j]);
            if (nearest <= end) continue;

            // Between two of them no more than 100 ft apart: on the way from one to the other.
            var between = false;
            for (var a = 0; a < fields.Count && !between; a++)
                for (var b = a + 1; b < fields.Count && !between; b++)
                    between = fields[a][places[b].I, places[b].J] is var apart && apart <= Nfpa72.CorridorApart + width && fields[a][i, j] + fields[b][i, j] <= apart + 2 * width + 2 * shape.Step;
            if (!between) worst = Math.Max(worst, nearest);
        }

        return worst > 0 ? ($"part of it is {Length(worst)} along it from its nearest visible alarm, not between two within 100 ft of each other", false) : (null, true);
    }

    /// <summary>
    /// Whether a room is of public or common use, where visible alarms are asked (907.5.2.3.1): a corridor, a lobby, a restroom, a meeting or break room, a
    /// classroom, a sales floor, a place of assembly - not an employee's work area, an exit stair or an elevator.
    /// </summary>
    public static bool PublicOrCommon(Room room, IReadOnlyList<Point2D> outline) =>
        !Named(room, "stair", "elevator", "shaft", "closet", "storage", "mechanical", "electrical", "janitor", "kitchen")
        && (Circulation.IsCorridor(room, outline) || Named(room, "lobby", "foyer", "vestibule", "reception", "waiting", "restroom", "rest room", "toilet", "washroom", "locker", "conference", "meeting",
            "boardroom", "board room", "break room", "breakroom", "lunch", "cafeteria", "dining", "restaurant", "lounge", "classroom", "class room", "auditorium", "theater", "theatre", "assembly", "library",
            "gym", "fitness", "exercise", "sales", "retail", "showroom", "exhibit", "gallery", "museum", "banquet", "ballroom", "chapel", "sanctuary", "worship", "multipurpose", "multi-purpose", "lecture",
            "training", "courtroom", "laundry", "common"));

    private static IEnumerable<string> Visible(BimDocument document, Shape shape)
    {
        var strobes = StrobesIn(document, shape);
        var common = PublicOrCommon(shape.Room, shape.Outline);
        if (strobes.Count == 0 && common) strobes = StrobesIn(document, shape, near: true);
        if (strobes.Count == 0)
        {
            if (common) yield return "no visible alarm in it - the IBC (907.5.2.3.1) asks visible alarm notification appliances in public use and common use areas";
            yield break;
        }

        if (strobes.Any(strobe => strobe.Candela <= 0))
        {
            yield return "its visible alarm's candela is not given on its type - NFPA 72 (18.5.5.5.1) asks a room's visible appliances for the candela its size needs";
            yield break;
        }

        // A sleeping room's, for the pillow (18.5.5.8).
        var beds = document.All<Component>().Where(piece => piece.LevelId == shape.Room.LevelId && Polygon2D.Contains(shape.Outline, piece.Location))
            .Select(piece => (Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId))).Where(entry => entry.Type?.Form is ComponentForm.Bed or ComponentForm.BunkBed).ToList();
        if (beds.Count > 0)
        {
            foreach (var (bed, type) in beds)
            {
                var pillow = bed.Location - bed.Facing * (type!.Depth / 2);
                bool Wakes(Strobe strobe) => strobe.At.DistanceTo(pillow) <= Nfpa72.PillowReach + 0.5
                    && strobe.Candela >= (Under(strobe) >= Nfpa72.PillowDrop - 0.5 ? Nfpa72.PillowCandela : Nfpa72.PillowCandelaHigh) - 0.05;
                if (strobes.Any(Wakes)) continue;
                var best = strobes.OrderBy(strobe => strobe.At.DistanceTo(pillow)).First();
                yield return $"its visible alarm is {best.Candela:0} cd, {Length(Under(best))} under the ceiling and {Length(best.At.DistanceTo(pillow))} from the pillow - NFPA 72 (18.5.5.8, Table 18.5.5.8.3) asks 110 cd {Length(Nfpa72.PillowDrop)} or more under the ceiling, 177 nearer it, within {Length(Nfpa72.PillowReach)} of the pillow";
                yield break;
            }

            yield break;
        }

        double Under(Strobe strobe) => Math.Max(0, (Drop(document, strobe.Piece, document.FindType<ComponentType>(strobe.Piece.TypeId)!) ?? shape.Highest - strobe.Lens));

        var lighting = StrobesIn(document, shape, near: true).Where(strobe => strobe.Candela > 0).ToList();
        var dark = Dark(document, shape, lighting);
        if (dark.Count * shape.Step * shape.Step < Slight) yield break;
        if (Circulation.IsCorridor(shape.Room, shape.Outline) && Corridor(shape, strobes) is var (short_, met) && (met || short_ is not null))
        {
            if (!met) yield return $"{short_} - NFPA 72 (18.5.5.6.5) asks a corridor's within {Length(Nfpa72.CorridorEnd)} of each end and {Length(Nfpa72.CorridorApart)} apart at most";
            yield break;
        }

        var area = Units.SquareMetres(dark.Count * shape.Step * shape.Step, "0.0");
        var said = lighting.Count == 1
            ? $"{area} of it is beyond its {(strobes[0].OnWall ? "wall" : "ceiling")} strobe's {strobes[0].Candela:0} cd, good for a square {Length(strobes[0].Square)} a side{Instead(shape, strobes[0])}"
            : $"{area} of it is beyond its {lighting.Count} strobes, each good for its own square by its candela";
        yield return $"{said} - NFPA 72 (18.5.5.5.1, Table 18.5.5.5.1({(lighting.All(strobe => !strobe.OnWall) ? "b" : "a")})) asks the room covered, as wide each way of one as it is to the farther side";
    }

    /// <summary>What candela one appliance where it is would need for its whole room: twice as wide as the farther side is from it, and as deep.</summary>
    private static string Instead(Shape shape, Strobe strobe)
    {
        var along = LongWay(shape.Outline);
        var ways = shape.All().Select(entry => From(strobe, entry.Cell.At, along)).ToList();
        var side = strobe.OnWall ? Math.Max(2 * (ways.Max(way => way.Aside) + shape.Step / 2), ways.Max(way => way.Ahead) + shape.Step / 2)
            : 2 * (Math.Max(ways.Max(way => way.Aside), ways.Max(way => way.Ahead)) + shape.Step / 2);

        // The squares' edges are the room's to within one of them.
        side -= shape.Step / 2;
        var needed = strobe.OnWall ? Nfpa72.WallCandela(side) : Nfpa72.CeilingCandela(side, strobe.Lens);
        return needed is { } candela && candela > strobe.Candela ? $" - one where it is would need {candela:0} cd" : needed is null ? " - more than one is needed" : string.Empty;
    }

    // --- Pull stations and the building ---------------------------------------------------------------------------------------------

    private static bool Stair(BimDocument document, Room room) => Dwellings.Of(room).Length == 0 && (Named(room, "stair") || Doors.StairRooms(document).Contains(room));

    private static HorizontalEscape.Storey Walked(BimDocument document, Guid level) => Kept(document, "walked", level, () => HorizontalEscape.WalkLevel(document, level, room => Stair(document, room)));

    /// <summary>Whether manual pull stations are looked for at each exit: a system asked or drawn, and the building not sprinklered (907.4.2.1).</summary>
    private static bool PullsAsked(BimDocument document) =>
        !document.ProjectInformation.Sprinklered && Parts(document).Count > 0
        && (Parts(document).Any(entry => entry.Type.Form == ComponentForm.FireAlarmCallPoint) || IbcOccupancy.AlarmAsked(document) is not null);

    /// <summary>What a storey's pull stations fall short of (907.4.2.1), each said on a room: one within 5 ft of each exit's doorway, and none more than 200 ft's walk away.</summary>
    private static IReadOnlyList<(Room Room, string Said)> Pulls(BimDocument document, Guid level) => Kept<IReadOnlyList<(Room, string)>>(document, "pulls", level, () =>
    {
        var found = new List<(Room, string)>();
        var storey = Walked(document, level);
        var pulls = Parts(document).Where(entry => entry.Type.Form == ComponentForm.FireAlarmCallPoint && entry.Piece.LevelId == level).Select(entry => entry.Piece.Location).ToList();
        foreach (var exits in storey.Exits.Where(exit => exit.Door is not null && Reaches(document, exit.Room)).GroupBy(exit => exit.Room))
        {
            var outline = exits.Key.GetBoundary(document).Polygon;
            foreach (var exit in exits)
            {
                if (document.Find<Wall>(exit.Door!.HostWallId) is not { } wall || document.FindType<DoorType>(exit.Door.TypeId) is not { } type) continue;
                var (from, to) = exit.Door.GetSpan(type);
                var (a, b) = (wall.LocationCurve.PointAt(from), wall.LocationCurve.PointAt(to));
                var nearest = pulls.Where(point => Polygon2D.Contains(outline, point)).Select(point => Line2D.DistanceFromSegment(point, a, b)).DefaultIfEmpty(double.PositiveInfinity).Min();

                // Measured to the doorway from the wall's face, half the wall's thickness off its middle line.
                if (nearest <= Nfpa72.ByExit + (document.GetWallType(wall)?.Structure.TotalWidth ?? 0) / 2 + 0.5) continue;
                found.Add((exits.Key, $"no manual pull station within {Length(Nfpa72.ByExit)} of {(exit.What.StartsWith("a final exit") ? "its door to the outside" : exit.What)}{(double.IsPositiveInfinity(nearest) ? string.Empty : $", the nearest {Length(nearest)} from it")} - the IBC (907.4.2.1) asks one by the entrance to each exit of a building not sprinklered"));
            }
        }

        if (pulls.Count == 0) return found;
        var sources = pulls.Select(point => Enumerable.Range(0, storey.Points.Count).Where(node => storey.Points[node].At.DistanceTo(point) <= 1500)
            .Select(node => (int?)node).MinBy(node => storey.Points[node!.Value].At.DistanceTo(point))).OfType<int>().ToList();
        if (sources.Count == 0) return found;
        var walked = HorizontalEscape.Field(storey, sources);
        var farthest = Enumerable.Range(0, walked.Length).Where(node => !double.IsPositiveInfinity(walked[node]) && Reaches(document, storey.Points[node].Room)).Select(node => (int?)node).MaxBy(node => walked[node!.Value]);
        if (farthest is { } far && walked[far] > Nfpa72.WalkMost + 0.5)
            found.Add((storey.Points[far].Room, $"part of it is {Length(walked[far])} from the nearest manual pull station, walked - the IBC (907.4.2.1) asks no more than {Length(Nfpa72.WalkMost)} in a building not sprinklered"));
        return found;
    });

    /// <summary>The largest enclosed room of the lowest storey these rules reach: where the building's own wants are said.</summary>
    private static Room? Largest(BimDocument document) => Kept(document, "largest", null, () =>
    {
        var rooms = document.All<Room>().Where(room => Reaches(document, room)).Select(room => (Room: room, Boundary: room.GetBoundary(document), Level: document.FindLevel(room.LevelId)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3 && entry.Level is not null).ToList();
        if (rooms.Count == 0) return null;
        var lowest = rooms.Min(entry => entry.Level!.Elevation);
        return rooms.Where(entry => entry.Level!.Elevation <= lowest + 1).MaxBy(entry => entry.Boundary.Area).Room;
    });

    private static IEnumerable<string> Building(BimDocument document)
    {
        var parts = Parts(document);
        bool Has(ComponentForm form) => parts.Any(entry => entry.Type.Form == form);
        var sprinklered = document.ProjectInformation.Sprinklered;
        if (IbcOccupancy.AlarmAsked(document) is { } why)
        {
            var lacking = new List<string>();
            if (!Has(ComponentForm.FireAlarmPanel)) lacking.Add("control unit");
            if (!Has(ComponentForm.FireAlarmCallPoint)) lacking.Add("manual pull station");
            if (!Has(ComponentForm.FireAlarmSounder)) lacking.Add("horns");
            if (lacking.Count > 0)
                yield return $"no fire alarm {string.Join(", ", lacking.Take(lacking.Count - 1)) + (lacking.Count > 1 ? " or " : string.Empty) + lacking[^1]} in the building - {why}, where the IBC (907.2) asks a manual fire alarm system sounding the occupant notification of 907.5"
                             + (sprinklered && !Has(ComponentForm.FireAlarmCallPoint) ? ", one pull station at least even where sprinklers' water flow sounds it" : string.Empty);
        }
        else if (IbcOccupancy.Applies(document) && !Has(ComponentForm.FireAlarmCallPoint) && parts.Any(entry => Alarms.Detector(entry.Type)))
            yield return "no manual pull station in the building - the IBC (907.2) asks one at least for a fire alarm system with automatic detectors";

        // How many of a hotel's or an assisted living building's sleeping units have a visible alarm.
        if (parts.Count > 0 && IbcOccupancy.Applies(document) && IbcOccupancy.Group(document) is IbcGroup.Transient or IbcGroup.AssistedLiving)
        {
            var units = document.All<Room>().Where(room => IbcOccupancy.Reaches(document, room) && IbcOccupancy.Sleeps(document, room)).ToList();
            var asked = Nfpa72.VisibleUnits(units.Count);
            var seen = asked == 0 ? 0 : units.Count(room => ShapeOf(document, room) is { } shape && StrobesIn(document, shape).Any(strobe => strobe.Candela > 0));
            if (seen < asked)
                yield return $"{seen} of its {units.Count} sleeping units have a visible alarm - the IBC (907.5.2.3.2, Table 907.5.2.3.2) asks {asked}";
        }
    }

    /// <summary>
    /// What a room of such a building lacks of its fire alarm system - "Alarms: ..." - or null where it lacks nothing. The building's own wants are said on
    /// the largest room of its lowest storey; a sleeping room's smoke alarm is the IBC's (907.2.11).
    /// </summary>
    public static string? Verdict(BimDocument document, Room room)
    {
        if (!Reaches(document, room) || ShapeOf(document, room) is not { } shape) return null;
        var wanting = new List<string>();
        var parts = Parts(document);
        if (Largest(document) == room) wanting.AddRange(Building(document));
        if (CarbonMonoxide(document, room, shape.Outline) is { } carbon) wanting.Add(carbon);

        // A hotel's, a dormitory's or an assisted living building's sleeping room: a smoke alarm in it, or a detector of the system's (907.2.11.7).
        if (IbcOccupancy.Applies(document) && IbcOccupancy.Group(document) is IbcGroup.Transient or IbcGroup.Dormitory or IbcGroup.AssistedLiving && IbcOccupancy.Sleeps(document, room)
            && !document.All<Component>().Any(piece => piece.LevelId == room.LevelId && Polygon2D.Contains(shape.Outline, piece.Location)
                                                       && document.FindType<ComponentType>(piece.TypeId)?.Form is ComponentForm.SmokeAlarm or ComponentForm.SmokeDetector))
            wanting.Add($"no smoke alarm in this sleeping room - the IBC ({(IbcOccupancy.Group(document) == IbcGroup.Transient ? "907.2.11.1" : "907.2.11.2")}) asks one in each");

        if (parts.Count > 0)
        {
            if (!Stair(document, room))
            {
                wanting.AddRange(Detection(document, shape));
                wanting.AddRange(Visible(document, shape));
            }
            else if (document.ProjectInformation.DetectionThroughout) wanting.AddRange(Detection(document, shape));

            if (PullsAsked(document)) wanting.AddRange(Pulls(document, room.LevelId).Where(entry => entry.Room == room).Select(entry => entry.Said));
            wanting.AddRange(Loudness(document, room, shape.Outline, us: true));
        }

        return wanting.Count == 0 ? null : $"Alarms: {string.Join("; ", wanting)}";
    }

    /// <summary>Where a storey's detectors and visible appliances do not reach, drawn over its plan: strips of each room's ceiling and floor, as long as they run.</summary>
    public static IReadOnlyList<IReadOnlyList<Point2D>> Gaps(BimDocument document, Guid levelId) => Kept<IReadOnlyList<IReadOnlyList<Point2D>>>(document, "gaps", levelId, () =>
    {
        var strips = new List<IReadOnlyList<Point2D>>();
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        if (Parts(document).Count == 0) return strips;
        foreach (var room in document.All<Room>().Where(room => room.LevelId == levelId && (us ? Reaches(document, room) : ByBs5839(document, room))))
        {
            // A UK building's: where its detectors do not reach, by BS 5839-1 (round 257).
            if (ShapeOf(document, room) is not { } shape || (us ? Verdict(document, room) : string.Join("; ", BritishDetection(document, shape))) is not { Length: > 0 } said) continue;
            var bare = new HashSet<(int I, int J)>();
            if (said.Contains("of its ceiling is out of", StringComparison.Ordinal)) bare.UnionWith(Reach(document, shape, DetectorsIn(document, shape, near: true)).Bare);
            if (said.Contains("of it is beyond its", StringComparison.Ordinal)) bare.UnionWith(Dark(document, shape, StrobesIn(document, shape, near: true).Where(strobe => strobe.Candela > 0).ToList()));
            foreach (var row in bare.GroupBy(square => square.J))
            {
                var columns = row.Select(square => square.I).OrderBy(i => i).ToList();
                for (var start = 0; start < columns.Count;)
                {
                    var end = start;
                    while (end + 1 < columns.Count && columns[end + 1] == columns[end] + 1) end++;
                    var (a, b, half) = (shape.Cells[columns[start], row.Key]!.At, shape.Cells[columns[end], row.Key]!.At, shape.Step / 2);
                    strips.Add(new[] { new Point2D(a.X - half, a.Y - half), new Point2D(b.X + half, a.Y - half), new Point2D(b.X + half, a.Y + half), new Point2D(a.X - half, a.Y + half) });
                    start = end + 1;
                }
            }
        }

        return strips;
    });

    // --- Where each part is ---------------------------------------------------------------------------------------------------------

    /// <summary>What is wrong with where one part of the system is: too far under the ceiling, by a diffuser, out of reach, too high to be seen.</summary>
    public static IEnumerable<PlacementProblem> Problems(BimDocument document, Component piece, ComponentType type, IReadOnlyList<Point2D> footprint)
    {
        if (!Alarms.SystemPart(type)) yield break;
        if (!document.ProjectInformation.ClearanceStandard.IsUs())
        {
            foreach (var problem in BritishProblems(document, piece, type, footprint)) yield return problem;
            yield break;
        }

        var room = RoomsOf.Containing(document, piece.LevelId, piece.Location);
        var floor = room is not null ? RoomHeadroom.Floor(document, room) : document.FindLevel(piece.LevelId)?.Elevation ?? 0;
        var foot = ComponentHosting.BaseElevation(document, piece, type) - floor;
        var top = foot + type.Height;
        var drop = Drop(document, piece, type);
        PlacementProblem Wrong(string said, string rule) => new(piece, said, rule, footprint);

        switch (type.Form)
        {
            case ComponentForm.SmokeDetector or ComponentForm.HeatDetector:
            {
                var heat = type.Form == ComponentForm.HeatDetector;
                if (drop < -50)
                    yield return Wrong($"it is {Units.Bare(-drop.Value)} up over the ceiling, in the void: it does not detect in the room.", $"NFPA 72 ({(heat ? "17.6.3.1.3.1" : "17.7.3.2.1")}) puts a room's detector on its ceiling, or on a wall within {Units.Bare(Nfpa72.WallBand)} of it.");
                else if (drop > Nfpa72.WallBand + 0.5)
                    yield return Wrong($"it is {Units.Bare(drop.Value)} under the ceiling.", $"NFPA 72 ({(heat ? "17.6.3.1.3.1" : "17.7.3.2.1")}) puts a {(heat ? "heat" : "smoke")} detector on the ceiling, or on a wall within {Units.Bare(Nfpa72.WallBand)} of it.");

                // A heat detector is kept out of the corner of the wall and the ceiling.
                if (heat && drop is { } under && under >= -50 && under < Nfpa72.Corner - 0.5)
                {
                    var wall = document.Walls.Where(other => other.LevelId == piece.LevelId && document.GetWallType(other) is { Structure.TotalWidth: > 0 })
                        .Select(other => Line2D.DistanceFromSegment(piece.Location, other.Start, other.End) - document.GetWallType(other)!.Structure.TotalWidth / 2 - type.Width / 2).DefaultIfEmpty(double.MaxValue).Min();
                    if (wall < Nfpa72.Corner - 0.5)
                        yield return Wrong($"it is {Units.Bare(Math.Max(0, wall))} from the wall, in the corner of the ceiling.", $"NFPA 72 (17.6.3.1.3.1) puts a heat detector on the ceiling {Units.Bare(Nfpa72.Corner)} from the wall at least, or on the wall {Units.Bare(Nfpa72.Corner)} to {Units.Bare(Nfpa72.WallBand)} under the ceiling.");
                }

                if (AirNear(document, piece, type, footprint) is var (name, apart))
                    yield return Wrong($"it is {Units.Bare(apart)} from {name}.", $"NFPA 72's annex (A.17.7.4.1) keeps a detector {Units.Bare(Nfpa72.AirClear)} from a supply diffuser or a return opening, whose moving air thins the smoke or blows it past.");
                break;
            }

            case ComponentForm.FireAlarmCallPoint:
            {
                var handle = foot + type.Height / 2;
                if (handle < Nfpa72.HandleLeast - 0.5 || handle > Nfpa72.HandleMost + 0.5)
                    yield return Wrong($"its handle is {Units.Bare(handle)} over the floor.", $"The IBC (907.4.2.2) puts a manual pull station's handle {Units.Bare(Nfpa72.HandleLeast)} to {Units.Bare(Nfpa72.HandleMost)} over the floor.");
                break;
            }

            case ComponentForm.FireAlarmPanel:
            {
                if (top > Nfpa72.PanelMost + 0.5 || foot < Nfpa72.PanelLeast - 0.5)
                    yield return Wrong($"it is {Units.Bare(foot)} to {Units.Bare(top)} over the floor.", $"NFPA 72 (10.4) puts a control unit's displays and switches {Units.Bare(Nfpa72.PanelLeast)} over the floor at the lowest and {Units.Bare(Nfpa72.PanelMost)} at the highest.");

                // A heat detector does only where a smoke detector could not stand the air (its exception): a mechanical room, a garage, a kitchen.
                var harsh = room is not null && Named(room, "mechanical", "boiler", "garage", "kitchen", "laundry", "loading");
                if (!(room is not null && Named(room, "security", "command", "control room", "guard", "monitoring"))
                    && !Parts(document).Any(entry => (entry.Type.Form == ComponentForm.SmokeDetector || harsh && entry.Type.Form == ComponentForm.HeatDetector) && entry.Piece.LevelId == piece.LevelId && RoomsOf.Containing(document, piece.LevelId, entry.Piece.Location) == room
                                                     && entry.Piece.Location.DistanceTo(piece.Location) <= Nfpa72.Reach(Nfpa72.SmokeSpacing) + 1))
                    yield return Wrong("no smoke detector is by it.", $"The IBC (907.4.1) puts a smoke detector at each fire alarm control unit in an area not continuously occupied - taken as in its room, within {Units.Bare(21 * Units.MillimetresPerFoot)} of it.");
                break;
            }

            case ComponentForm.FireAlarmSounder or ComponentForm.VisualAlarm when OnWall(document, piece, type):
            {
                if (type.Candela > 0 || type.Form == ComponentForm.VisualAlarm)
                {
                    // Under a ceiling too low for it, within 6 in of it instead.
                    if (drop is { } low && top + low < Nfpa72.LensLeast + type.Height + Nfpa72.UnderLowCeiling)
                    {
                        if (low > Nfpa72.UnderLowCeiling + 0.5 && foot < Nfpa72.LensLeast - 0.5)
                            yield return Wrong($"its lens is {Units.Bare(foot)} over the floor and {Units.Bare(low)} under a low ceiling.", $"NFPA 72 (18.5.5.1, 18.5.5.2) puts a wall-mounted visible appliance's lens {Units.Bare(Nfpa72.LensLeast)} to {Units.Bare(Nfpa72.LensMost)} over the floor, or within {Units.Bare(Nfpa72.UnderLowCeiling)} of a ceiling too low for it.");
                    }
                    else if (foot < Nfpa72.LensLeast - 0.5 || top > Nfpa72.LensMost + 0.5)
                        yield return Wrong($"its lens is {Units.Bare(foot)} to {Units.Bare(top)} over the floor.", $"NFPA 72 (18.5.5.1) puts the whole lens of a wall-mounted visible appliance {Units.Bare(Nfpa72.LensLeast)} to {Units.Bare(Nfpa72.LensMost)} over the floor, a horn's with it.");
                }
                else if (drop is { } under && top + under >= Nfpa72.HornTop + Nfpa72.HornUnder && (top < Nfpa72.HornTop - 0.5 || under < Nfpa72.HornUnder - 0.5))
                    yield return Wrong($"its top is {Units.Bare(top)} over the floor and {Units.Bare(under)} under the ceiling.", $"NFPA 72 (18.4.9.1) puts the top of a wall-mounted horn {Units.Bare(Nfpa72.HornTop)} over the floor at least, and {Units.Bare(Nfpa72.HornUnder)} under the ceiling.");
                break;
            }

            case ComponentForm.FireAlarmSounder or ComponentForm.VisualAlarm when type.Candela > 0 && foot > Nfpa72.CeilingLensMost + 0.5:
                yield return Wrong($"its lens is {Units.Bare(foot)} over the floor.", $"NFPA 72 (Table 18.5.5.5.1(b)) gives ceiling-mounted visible appliances no more than {Units.Bare(Nfpa72.CeilingLensMost)} up: hang it lower, or put strobes on the walls.");
                break;
        }
    }

    /// <summary>The nearest air terminal in a detector's room closer to it than 36 in - a supply diffuser, a return grille, an extract - and how far it is, edge to edge.</summary>
    internal static (string Name, double Apart)? AirNear(BimDocument document, Component piece, ComponentType type, IReadOnlyList<Point2D> footprint, bool supplyOnly = false, double clear = Nfpa72.AirClear)
    {
        var room = RoomsOf.Containing(document, piece.LevelId, piece.Location);
        var near = document.All<Component>().Where(other => other.LevelId == piece.LevelId && other != piece)
            .Select(other => (Piece: other, Type: document.FindType<ComponentType>(other.TypeId)))
            .Where(entry => entry.Type?.Form == ComponentForm.SupplyTerminal || !supplyOnly && entry.Type?.Form is ComponentForm.ReturnTerminal or ComponentForm.ExtractTerminal)
            .Where(entry => entry.Piece.Location.DistanceTo(piece.Location) < clear + 1500 && RoomsOf.Containing(document, piece.LevelId, entry.Piece.Location) == room)
            .Select(entry => (entry.Type!.Name, Apart: Kitchens.Apart(ComponentModel.Footprint(entry.Type, ComponentModel.FrameOf(entry.Piece, 0)), footprint)))
            .OrderBy(entry => entry.Apart).FirstOrDefault();
        return near.Name is not null && near.Apart < clear - 0.5 ? near : null;
    }
}
