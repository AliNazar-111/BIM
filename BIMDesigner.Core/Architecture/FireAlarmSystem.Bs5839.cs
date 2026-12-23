using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A UK building other than a dwelling: where BS 5839-1 (2025) puts its fire detection and alarm system's parts (round 257), beside what Approved
/// Document B Volume 2 asks of it (Alarms).
///
/// Its detectors reach every point of the ceiling of a room they are in, or of a room asked to have one where the project's detection is
/// throughout - 7.5 m from a smoke detector, 5.3 m from a heat detector; along a corridor under 2 m wide, where their reaches need not overlap; each
/// part between beams deeper than a tenth of the ceiling's height, with less than 300 mm over them, its own as if they were walls (21.2.12) - under a
/// ceiling no higher than its Table 3 lets them go: 10.5 m for a smoke detector, 7.5 m for a heat detector (9.0 m for Class A1), and a tenth of a
/// room higher to 12.5 m and 10.5 m. Each is under its ceiling, its sensing element within 600 mm of it, a heat detector's 150 mm; 500 mm from a
/// wall, twice the depth of a beam up to 250 mm deep, and 1 m from an air inlet; and no heat detector where people sleep. Its call points are at
/// every storey exit and every final exit - taken as within 1.5 m of its doorway, either side - none more than 45 m's walk away (19.5), 1.4 m over
/// the floor, 200 mm higher or 300 mm lower at most (19.8), and none on a stair's landings above or below its final exit where evacuation is
/// phased (19.4). Its sounders give 65 dB(A) throughout, 60 dB(A) in a stair or a room under 60 m² that is no corridor, 75 dB(A) at the head of a
/// bed with the doors shut, and 5 dB(A) more than a room's background noise where it is given - worked out by AlarmSound.
///
/// In the US, how loud its horns are (NFPA 72, 2019): 75 dBA at the pillow where people sleep, or 15 dB over the average ambient sound where
/// that is more (18.4.6.1), and 15 dB over it in public mode where a room's is given (18.4.4.1). And carbon monoxide detection by the IBC (915):
/// in the sleeping units and Group E classrooms of a building with a fuel-burning appliance or an attached private garage.
///
/// Not worked out: BS 5839-1's categories by Table A1, closely spaced beams, an apex's own detector, voids and flue-like structures, its zones
/// and the panel's place, the background noise where none is given, and visual alarm devices; NFPA 72's annex values of ambient sound by
/// occupancy, and the maximum of 110 dBA; IBC 915's forced-air furnaces and the room served first by each main duct.
/// </summary>
public static partial class FireAlarmSystem
{
    /// <summary>How far a smoke detector and a heat detector reach, mm (BS 5839-1).</summary>
    public const double SmokeRadius = 7500, HeatRadius = 5300;

    /// <summary>A corridor narrower than this, mm, has its detectors' reaches not overlap (BS 5839-1).</summary>
    public const double NarrowCorridor = 2000;

    /// <summary>How far a detector is kept from a wall and from an air inlet, mm.</summary>
    public const double OffWall = 500, OffInlet = 1000;

    /// <summary>How far under the ceiling a smoke detector's and a heat detector's sensing element may be, mm.</summary>
    public const double SmokeUnder = 600, HeatUnder = 150;

    /// <summary>How high a call point is, and how much higher and lower it may be, mm (19.8).</summary>
    public const double CallPointHeight = 1400, CallPointHigher = 200, CallPointLower = 300;

    /// <summary>How far a call point may be walked to, mm (19.5), and how near an exit's doorway one by it is taken to be.</summary>
    public const double CallPointWalk = 45000, ByStoreyExit = 1500;

    /// <summary>Table 3: how high a ceiling a smoke detector and a heat detector - one of Class A1 - may be under, and a tenth of a room's at most, mm.</summary>
    public const double SmokeHighest = 10500, SmokeHighestPart = 12500, HeatHighest = 7500, HeatA1Highest = 9000, HeatHighestPart = 10500;

    /// <summary>How loud the alarm is to be, dB(A): throughout, in a stair or a small room, at a bed's head, and over a background noise.</summary>
    public const double Heard = 65, HeardInStair = 60, HeardAsleep = 75, OverNoise = 5;

    /// <summary>A room under this, mm², other than a corridor, needs the alarm only as loud as a stair does.</summary>
    public const double SmallEnclosure = 60e6;

    /// <summary>How loud a US alarm is to be at the pillow, dBA, and how far over the ambient sound (NFPA 72 18.4.6.1, 18.4.4.1).</summary>
    public const double PillowLeast = 75, OverAmbient = 15;

    /// <summary>Whether a room is judged by BS 5839-1: in a UK building other than a dwelling.</summary>
    public static bool ByBs5839(BimDocument document, Room? room) =>
        room is not null && !document.ProjectInformation.ClearanceStandard.IsUs() && HorizontalEscape.Applies(document) && !Domestic.Rules(document, room);

    /// <summary>
    /// What a room of a UK building other than a dwelling lacks of where BS 5839-1 puts the system's parts: its detectors' reach and its ceiling's
    /// height, its call points, how loud its alarm is - each said once for a storey where it is the storey's.
    /// </summary>
    internal static IEnumerable<string> British(BimDocument document, Room room)
    {
        if (!ByBs5839(document, room) || ShapeOf(document, room) is not { } shape || Parts(document).Count == 0) yield break;
        foreach (var said in BritishDetection(document, shape)) yield return said;
        foreach (var (_, said) in CallPoints(document, room.LevelId).Where(entry => entry.Room == room)) yield return said;
        foreach (var said in Loudness(document, room, shape.Outline, us: false)) yield return said;
    }

    // --- Detectors -------------------------------------------------------------------------------------------------------------------

    /// <summary>Why a room is asked a detector beyond what Approved Document B asks: the project's detection is throughout, an L1 system's.</summary>
    private static string? BritishAsked(BimDocument document, Room room, IReadOnlyList<Point2D> outline) =>
        document.ProjectInformation.DetectionThroughout && !CareHomes.Sanitary(room) && Polygon2D.Area(outline) >= 1e6
            ? "the project's detection is throughout, BS 5839-1's category L1: a detector in every room but WCs, bathrooms and shower rooms and cupboards under 1 m²"
            : null;

    private static IEnumerable<string> BritishDetection(BimDocument document, Shape shape)
    {
        var asked = BritishAsked(document, shape.Room, shape.Outline);
        var own = DetectorsIn(document, shape);
        if (own.Count == 0 && asked is null) yield break;
        var detectors = DetectorsIn(document, shape, near: true);
        if (detectors.Count == 0)
        {
            if (asked is not null) yield return $"no automatic fire detector in it - {asked}";
            yield break;
        }

        var reached = Reach(document, shape, detectors);
        if (reached.Bare.Count * shape.Step * shape.Step >= Slight)
            yield return $"{Units.SquareMetres(reached.Bare.Count * shape.Step * shape.Step, "0.0")} of its ceiling is out of its {(detectors.Count == 1 ? "detector's" : $"{detectors.Count} detectors'")} reach - {reached.Rule}";
        if (own.Count > 0 && TooHigh(shape, own) is { } high) yield return high;
    }

    /// <summary>Which squares of a room's ceiling its detectors do not reach, by BS 5839-1.</summary>
    private static Reached BritishReach(BimDocument document, Shape shape, IReadOnlyList<(Component Piece, ComponentType Type)> detectors)
    {
        var height = shape.Highest;

        // Beams deeper than a tenth of the ceiling's height, with less than 300 mm over them, are walls: each part between them its own (21.2.12).
        var deep = Peak(shape) is null ? BeamsUnder(document, shape).Where(beam => beam.Depth > 0.1 * height + 0.5 && beam.Gap < 300 - 0.5).ToList() : new List<Hung>();
        var walls = PocketsOf(shape, deep);
        var width = WidthOf(shape.Outline);
        var narrow = Circulation.IsCorridor(shape.Room, shape.Outline) && width < NarrowCorridor - 0.5;

        var reach = detectors.Select(entry =>
        {
            var place = shape.Of(entry.Piece.Location);
            if (place is var (p, q) && shape.Cells[p, q]!.At.DistanceTo(entry.Piece.Location) > 2 * shape.Step) place = null;
            var radius = entry.Type.Form == ComponentForm.HeatDetector ? HeatRadius : SmokeRadius;
            return (entry.Piece.Location, Radius: radius, Place: place, Pocket: place is var (a, b) ? walls?.Of[a, b] ?? 0 : 0,
                Field: narrow && place is { } at ? Field(shape, at) : null);
        }).ToList();

        bool Covers(int k, int i, int j, Point2D at)
        {
            var detector = reach[k];
            if (walls is not null && walls.Of[i, j] != detector.Pocket) return false;

            // Along a narrow corridor, walked: so far along it from one, whatever way across - its reaches need not overlap.
            return detector.Field is { } field
                ? field[i, j] <= Math.Sqrt(detector.Radius * detector.Radius + width * width / 4) + shape.Step / 2
                : detector.Location.DistanceTo(at) <= detector.Radius + 1;
        }

        var bare = shape.All().Where(entry => !Enumerable.Range(0, reach.Count).Any(k => Covers(k, entry.I, entry.J, entry.Cell.At))).Select(entry => (entry.I, entry.J)).ToList();
        var (smoke, heat) = (detectors.Any(entry => entry.Type.Form == ComponentForm.SmokeDetector), detectors.Any(entry => entry.Type.Form == ComponentForm.HeatDetector));
        var within = smoke && heat ? "7.5 m of a smoke detector or 5.3 m of a heat detector" : heat ? "5.3 m of a heat detector" : "7.5 m of a smoke detector";
        var rule = $"BS 5839-1 (2025) asks every point of a ceiling within {within}"
                   + (narrow ? ", along a corridor under 2 m wide, where their reaches need not overlap" : string.Empty)
                   + (walls is not null ? $", each part between beams {Length(walls.Deepest)} deep - more than a tenth of the ceiling's {Length(height)} with less than 300 mm over them - its own, as if they were walls (21.2.12)" : string.Empty);
        return new Reached(bare, rule);
    }

    /// <summary>Whether a room's ceiling is higher than Table 3 lets its detectors go: all of it over a tenth of it, or any of it over the most.</summary>
    private static string? TooHigh(Shape shape, IReadOnlyList<(Component Piece, ComponentType Type)> detectors)
    {
        var cells = shape.All().Select(entry => entry.Cell.Height).ToList();
        if (cells.Count == 0) return null;
        double Over(double limit) => cells.Count(height => height > limit + 0.5) / (double)cells.Count;
        string Metres(double mm) => $"{mm / 1000:0.0#} m";

        foreach (var heat in new[] { true, false })
        {
            if (!detectors.Any(entry => entry.Type.Form == (heat ? ComponentForm.HeatDetector : ComponentForm.SmokeDetector))) continue;
            var (what, most, part) = heat ? ("heat", HeatHighest, HeatHighestPart) : ("smoke", SmokeHighest, SmokeHighestPart);
            var a1 = heat ? $", {Metres(HeatA1Highest)} for one of Class A1" : string.Empty;
            if (shape.Highest > part + 0.5)
                return $"its ceiling is {Metres(shape.Highest)} high at its highest - BS 5839-1 (2025, Table 3) lets {what} detectors go no higher than {Metres(part)} over a tenth of a room, and {Metres(most)} over the rest{a1}";
            if (Over(heat ? HeatA1Highest : most) > 0.1)
                return $"{Over(heat ? HeatA1Highest : most):0%} of its ceiling is over {Metres(heat ? HeatA1Highest : most)} high - BS 5839-1 (2025, Table 3) lets {what} detectors go to {Metres(most)}{a1}, higher only over a tenth of a room";
            if (heat && Over(most) > 0.1)
                return $"{Over(most):0%} of its ceiling is over {Metres(most)} high - BS 5839-1 (2025, Table 3) lets heat detectors go to {Metres(most)} - {Metres(HeatA1Highest)} where they are of Class A1 - higher only over a tenth of a room";
        }

        return null;
    }

    // --- Call points -----------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// What a storey's call points fall short of, each said on a room: one by each storey exit and final exit - taken as within 1.5 m of its doorway,
    /// either side - and none more than 45 m's walk away (19.5).
    /// </summary>
    private static IReadOnlyList<(Room Room, string Said)> CallPoints(BimDocument document, Guid level) => Kept<IReadOnlyList<(Room, string)>>(document, "call points", level, () =>
    {
        var found = new List<(Room, string)>();
        var storey = Walked(document, level);
        var points = Parts(document).Where(entry => entry.Type.Form == ComponentForm.FireAlarmCallPoint && entry.Piece.LevelId == level).Select(entry => entry.Piece.Location).ToList();
        foreach (var exit in storey.Exits.Where(exit => exit.Door is not null && ByBs5839(document, exit.Room)))
        {
            if (document.Find<Wall>(exit.Door!.HostWallId) is not { } wall || document.FindType<DoorType>(exit.Door.TypeId) is not { } type) continue;
            var (from, to) = exit.Door.GetSpan(type);
            var (a, b) = (wall.LocationCurve.PointAt(from), wall.LocationCurve.PointAt(to));
            var nearest = points.Select(point => Line2D.DistanceFromSegment(point, a, b)).DefaultIfEmpty(double.PositiveInfinity).Min();
            if (nearest <= ByStoreyExit + (document.GetWallType(wall)?.Structure.TotalWidth ?? 0) / 2 + 0.5) continue;
            var final = exit.What.StartsWith("a final exit", StringComparison.Ordinal);
            found.Add((exit.Room, $"no manual call point by {(final ? "its final exit, the door to the outside" : exit.What)}{(double.IsPositiveInfinity(nearest) ? string.Empty : $", the nearest {Length(nearest)} from it")} - " +
                                  "BS 5839-1 (2025) puts one at every storey exit and every final exit, taken as within 1.5 m of its doorway, on the storey's side or the stair's"));
        }

        if (points.Count == 0) return found;
        var sources = points.Select(point => Enumerable.Range(0, storey.Points.Count).Where(node => storey.Points[node].At.DistanceTo(point) <= 1500)
            .Select(node => (int?)node).MinBy(node => storey.Points[node!.Value].At.DistanceTo(point))).OfType<int>().ToList();
        if (sources.Count == 0) return found;
        var walked = HorizontalEscape.Field(storey, sources);
        var farthest = Enumerable.Range(0, walked.Length).Where(node => !double.IsPositiveInfinity(walked[node]) && ByBs5839(document, storey.Points[node].Room)).Select(node => (int?)node).MaxBy(node => walked[node!.Value]);
        if (farthest is { } far && walked[far] > CallPointWalk + 0.5)
            found.Add((storey.Points[far].Room, $"part of it is {Length(walked[far])} from the nearest manual call point, walked - BS 5839-1 (2025, 19.5) asks no more than 45 m along the way a person would go to one"));
        return found;
    });

    /// <summary>Whether a stair has a door to the outside on a storey: its final exit's level.</summary>
    private static bool FinalExitFrom(BimDocument document, Room stair, Guid level) =>
        document.All<Door>().Any(door => document.Find<Wall>(door.HostWallId)?.LevelId == level && Doors.RoomsBeside(document, door) is var (swing, other)
                                         && (swing == stair && other is null || other == stair && swing is null));

    // --- How loud ----------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// How loud a room's alarm falls short of what is asked, worked out from the sounders (AlarmSound): BS 5839-1's 65 dB(A) - 60 dB(A) in a stair or a
    /// room under 60 m² other than a corridor - and 75 dB(A) at the head of a bed, 5 dB(A) over a background noise given; NFPA 72's 75 dBA at the
    /// pillow, 15 dB over the ambient sound given (18.4.6.1), and 15 dB over it in public mode (18.4.4.1). A room under 1 m² is no place to hear it in.
    /// </summary>
    private static IEnumerable<string> Loudness(BimDocument document, Room room, IReadOnlyList<Point2D> outline, bool us)
    {
        if (!AlarmSound.Known(document) || Polygon2D.Area(outline) < 1e6) yield break;
        var noise = room.BackgroundNoise;
        var asleep = IbcOccupancy.Sleeps(document, room);
        var beds = asleep ? AlarmSound.Bedheads(document, room, outline) : Array.Empty<Point2D>();
        string Db(double level) => $"{level:0} {(us ? "dBA" : "dB(A)")}";
        string Over(double given, double by) => $"{by:0} dB over the {Db(given)} of background noise given for it";

        if (asleep)
        {
            var need = Math.Max(us ? PillowLeast : HeardAsleep, (noise ?? 0) + (us ? OverAmbient : OverNoise));
            if (AlarmSound.Quietest(document, room, beds.Count > 0 ? beds : AlarmSound.Points(outline)) is var (_, level) && level < need - 0.5)
            {
                var where = beds.Count == 0 ? "at its quietest" : beds.Count == 1 ? $"at the {(us ? "pillow" : "head")} of its bed" : $"at the {(us ? "pillow" : "head")} of one of its beds";
                yield return us
                    ? $"the alarm is about {Db(level)} {where}, worked out from the horns with the doors shut - NFPA 72 (18.4.6.1) asks {Db(need)} at the pillow where people sleep: 75 dBA, or {OverAmbient:0} dB over the average ambient sound where that is more"
                    : $"the alarm is about {Db(level)} {where}, worked out from the sounders with the doors shut - BS 5839-1 (2025) asks {Db(need)} at the bedhead with the doors closed" +
                      (need > HeardAsleep + 0.5 ? $", {Over(noise!.Value, OverNoise)}" : string.Empty) + ": a sounder in the room, most likely";
                yield break;
            }
        }

        if (us)
        {
            if (noise is not { } ambient) yield break;
            if (AlarmSound.Quietest(document, room, AlarmSound.Points(outline)) is var (_, level) && level < ambient + OverAmbient - 0.5)
                yield return $"the alarm is about {Db(level)} at its quietest, worked out from the horns with the doors shut - NFPA 72 (18.4.4.1) asks {Over(ambient, OverAmbient)} in public mode, {Db(ambient + OverAmbient)}";
            yield break;
        }

        var small = Stair(document, room) || Polygon2D.Area(outline) < SmallEnclosure && !Circulation.IsCorridor(room, outline);
        var least = small ? HeardInStair : Heard;
        var asked = Math.Max(least, (noise ?? 0) + OverNoise);
        if (AlarmSound.Quietest(document, room, AlarmSound.Points(outline)) is var (_, quiet) && quiet < asked - 0.5)
            yield return $"the alarm is about {Db(quiet)} at its quietest, worked out from the sounders with the doors shut - BS 5839-1 (2025) asks {Db(asked)}: " +
                         (asked > least + 0.5 ? Over(noise!.Value, OverNoise) : small ? "60 dB(A) in a stair or a room under 60 m² other than a corridor, 65 dB(A) elsewhere" : "65 dB(A) throughout, 60 dB(A) only in a stair or a room under 60 m² other than a corridor");
    }

    // --- Where each part is ------------------------------------------------------------------------------------------------------------

    /// <summary>What is wrong with where one part of a UK system is, by BS 5839-1.</summary>
    private static IEnumerable<PlacementProblem> BritishProblems(BimDocument document, Component piece, ComponentType type, IReadOnlyList<Point2D> footprint)
    {
        var room = RoomsOf.Containing(document, piece.LevelId, piece.Location);
        var floor = room is not null ? RoomHeadroom.Floor(document, room) : document.FindLevel(piece.LevelId)?.Elevation ?? 0;
        var foot = ComponentHosting.BaseElevation(document, piece, type) - floor;
        PlacementProblem Wrong(string said, string rule) => new(piece, said, rule, footprint);

        switch (type.Form)
        {
            case ComponentForm.SmokeDetector or ComponentForm.HeatDetector:
            {
                var heat = type.Form == ComponentForm.HeatDetector;
                var drop = Drop(document, piece, type);
                var most = heat ? HeatUnder : SmokeUnder;
                if (drop < -50)
                    yield return Wrong($"it is {Units.Bare(-drop.Value)} up over the ceiling, in the void: it does not detect in the room.", "BS 5839-1 (2025) puts a room's detector under its ceiling - a void's own detector in the void.");
                else if (drop > most + 0.5)
                    yield return Wrong($"it is {Units.Bare(drop.Value)} under the ceiling.", $"BS 5839-1 (2025) puts a {(heat ? "heat" : "smoke")} detector's sensing element within {Units.Bare(most)} of the ceiling, where the hot gases gather.");

                // 500 mm from a wall - where the room is wide enough for it - or a beam taken as one; twice its depth from a shallower beam.
                if (room?.GetBoundary(document) is { IsEnclosed: true, Polygon.Count: >= 3 } boundary && WidthOf(boundary.Polygon) >= 2 * OffWall + 100)
                {
                    var wall = document.Walls.Where(other => other.LevelId == piece.LevelId && document.GetWallType(other) is { Structure.TotalWidth: > 0 })
                        .Select(other => Line2D.DistanceFromSegment(piece.Location, other.Start, other.End) - document.GetWallType(other)!.Structure.TotalWidth / 2).DefaultIfEmpty(double.MaxValue).Min();
                    if (wall < OffWall - 0.5)
                        yield return Wrong($"it is {Units.Bare(Math.Max(0, wall))} from the wall.", "BS 5839-1 (2025) keeps a detector 500 mm from a wall, or from a beam deep enough to be taken as one, where the smoke and heat do not reach.");
                }

                if (room is not null && ShapeOf(document, room) is { } shape)
                {
                    var height = shape.Highest;
                    foreach (var beam in BeamsUnder(document, shape))
                    {
                        var apart = Line2D.DistanceFromSegment(piece.Location, beam.Start, beam.End);
                        if (beam.Depth > 0.1 * height + 0.5 && beam.Gap < 300 - 0.5 && apart < OffWall - 0.5)
                        {
                            yield return Wrong($"it is {Units.Bare(apart)} from the middle of a beam {Units.Bare(beam.Depth)} deep, deep enough to be taken as a wall.",
                                "BS 5839-1 (2025, 21.2.12) takes a beam deeper than a tenth of the ceiling's height, with less than 300 mm over it, as a wall, and keeps a detector 500 mm from a wall.");
                            break;
                        }

                        if (beam.Depth <= 250 + 0.5 && beam.Gap <= 300 + 0.5 && apart < 2 * beam.Depth - 0.5)
                        {
                            yield return Wrong($"it is {Units.Bare(apart)} from the middle of a beam {Units.Bare(beam.Depth)} deep.",
                                "BS 5839-1 (2025) keeps a detector twice the depth of a beam, a duct or a light fitting up to 250 mm deep away from it - nothing in the way if there is more than 300 mm over it.");
                            break;
                        }
                    }
                }

                if (AirNear(document, piece, type, footprint, supplyOnly: true, clear: OffInlet) is var (name, gap))
                    yield return Wrong($"it is {Units.Bare(gap)} from {name}.", "BS 5839-1 (2025) keeps a detector 1 m from an air inlet, whose air keeps the smoke and heat off it.");

                if (heat && room is not null && IbcOccupancy.Sleeps(document, room))
                    yield return Wrong("it is a heat detector in a room where people sleep.", "BS 5839-1 (2025) no longer has heat detectors where people sleep: a smoke detector, or a multi-sensor, which would wake them sooner.");
                break;
            }

            case ComponentForm.FireAlarmCallPoint:
            {
                var middle = foot + type.Height / 2;
                if (middle < CallPointHeight - CallPointLower - 0.5 || middle > CallPointHeight + CallPointHigher + 0.5)
                    yield return Wrong($"it is {Units.Bare(middle)} over the floor, to its middle.", "BS 5839-1 (2025, 19.8) puts a manual call point 1.4 m over the floor, 200 mm higher or 300 mm lower at most.");

                if (room is not null && VerticalEscape.Phased(document) && Stair(document, room) && !FinalExitFrom(document, room, piece.LevelId))
                    yield return Wrong("it is on a stair's landing, a storey above or below its final exit, in a building designed for phased evacuation.",
                        "BS 5839-1 (2025, 19.4) puts no call points on a stair's landings where evacuation is phased: they go by the doors on the storey's side, whose zone they are in.");
                break;
            }
        }
    }

    // --- Carbon monoxide by the IBC (915) ---------------------------------------------------------------------------------------------

    /// <summary>The building's appliances that burn a fuel, each on its storey and in its room: gas-fired, by its type or its gas connector, a cooker too, and a chimney's stove or open fire.</summary>
    private static IReadOnlyList<(string Name, Guid Level, Point2D At, Room? Room)> FuelBurning(BimDocument document) => Kept<IReadOnlyList<(string, Guid, Point2D, Room?)>>(document, "fuel burning", null, () =>
    {
        var found = new List<(string Name, Guid Level, Point2D At, Room? Room)>();
        foreach (var piece in document.All<Component>())
            if (document.FindType<ComponentType>(piece.TypeId) is { } type
                && (type.BurnsGas || MepSystems.ConnectorsOf(document, piece).Any(connector => connector.Kind == SystemKind.Gas && !connector.Feeds)))
                found.Add((type.Name, piece.LevelId, piece.Location, RoomsOf.Containing(document, piece.LevelId, piece.Location)));
        foreach (var level in document.Levels)
            foreach (var (name, at) in Alarms.Appliances(document, level.Id).Where(entry => entry.Name.StartsWith("the ", StringComparison.Ordinal)))
                found.Add((name, level.Id, at, RoomsOf.Containing(document, level.Id, at)));
        return found;
    });

    /// <summary>Whether a room has a door to another room - its openings communicate with the rest of the building.</summary>
    private static bool Communicates(BimDocument document, Room room) => RoomWays.On(document, room.LevelId).DoorsOf(room).Any(door => door.Other is not null);

    /// <summary>The storeys apart two levels are, counted among the building's levels with rooms.</summary>
    private static int StoreysApart(BimDocument document, Guid one, Guid other)
    {
        var levels = document.Levels.Where(level => document.All<Room>().Any(room => room.LevelId == level.Id)).OrderBy(level => level.Elevation).Select(level => level.Id).ToList();
        var (a, b) = (levels.IndexOf(one), levels.IndexOf(other));
        return a < 0 || b < 0 ? int.MaxValue : Math.Abs(a - b);
    }

    private static bool CarbonMonoxideIn(BimDocument document, Room room, IReadOnlyList<Point2D> outline) =>
        document.All<Component>().Any(piece => piece.LevelId == room.LevelId && Polygon2D.Contains(outline, piece.Location)
                                               && document.FindType<ComponentType>(piece.TypeId)?.Form == ComponentForm.CarbonMonoxideAlarm);

    /// <summary>How near a sleeping unit's door detection outside it is taken to be in the immediate vicinity of it, mm: 10 ft.</summary>
    public const double ImmediateVicinity = 10 * Units.MillimetresPerFoot;

    /// <summary>
    /// What a room lacks of the carbon monoxide detection the IBC (915) asks: in Groups I-1, I-2, R-1 and R-2 and a Group E building's classrooms
    /// (915.1.1), where a fuel-burning appliance or fireplace is in the room (915.1.2) or in the building with openings to the rest of it - unless detection
    /// is on its room's ceiling (915.1.4) - or the building has an attached private garage with openings to it no more than a storey away (915.1.5): in the
    /// sleeping unit or the classroom (915.2.2, 915.2.3), or outside a sleeping unit in its immediate vicinity - taken as within 10 ft of its door -
    /// where nothing burns in it (915.2.2, exception).
    /// </summary>
    private static string? CarbonMonoxide(BimDocument document, Room room, IReadOnlyList<Point2D> outline)
    {
        if (!IbcOccupancy.Applies(document) || !IbcOccupancy.Reaches(document, room)) return null;
        var group = IbcOccupancy.Group(document);
        bool unit;
        if (group is IbcGroup.AssistedLiving or IbcGroup.Nursing or IbcGroup.Hospital or IbcGroup.Transient or IbcGroup.Dormitory) unit = IbcOccupancy.Sleeps(document, room);
        else if (group == IbcGroup.Educational) unit = false;
        else return null;
        var classroom = group == IbcGroup.Educational && Named(room, "classroom", "class room");
        if (!unit && !classroom) return null;

        var burning = FuelBurning(document);
        var inside = burning.FirstOrDefault(entry => entry.Room == room);
        string? why = null;
        if (inside.Name is not null) why = $"{inside.Name} burns fuel in it (915.1.2)";
        else
        {
            var open = burning.FirstOrDefault(entry => entry.Room is { } there && Communicates(document, there)
                                                      && !(there.GetBoundary(document) is { IsEnclosed: true } boundary && CarbonMonoxideIn(document, there, boundary.Polygon)));
            if (open.Name is not null) why = $"the building has {open.Name} burning fuel in the {open.Room!.Name}, open to the rest of it, with no detection on that room's ceiling (915.1.4)";
            else if (document.All<Room>().FirstOrDefault(garage => Named(garage, "garage") && !Named(garage, "parking") && Communicates(document, garage)
                                                                    && StoreysApart(document, garage.LevelId, room.LevelId) <= 1) is { } garage)
                why = $"the building has an attached private garage, the {garage.Name}, open to it and no more than a storey away (915.1.5)";
        }

        if (why is null || CarbonMonoxideIn(document, room, outline)) return null;
        if (unit && inside.Name is null)
        {
            // Outside it nearby will do: in a room its door opens onto, within 10 ft of that door.
            var ways = RoomWays.On(document, room.LevelId);
            var near = ways.DoorsOf(room).Where(door => door.Other is not null).Any(door =>
                door.Other!.GetBoundary(document) is { IsEnclosed: true } beyond && document.All<Component>().Any(piece => piece.LevelId == room.LevelId
                    && Polygon2D.Contains(beyond.Polygon, piece.Location) && piece.Location.DistanceTo(door.At) <= ImmediateVicinity + 0.5
                    && document.FindType<ComponentType>(piece.TypeId)?.Form == ComponentForm.CarbonMonoxideAlarm));
            if (near) return null;
            return $"no carbon monoxide detection in it or by its door - {why}, and the IBC (915.1.1, 915.2.2) asks it in a sleeping unit, or outside it in its immediate vicinity where nothing in it burns fuel - taken as within {Length(ImmediateVicinity)} of its door";
        }

        return $"no carbon monoxide detection in it - {why}, and the IBC (915.1.1, {(classroom ? "915.2.3" : "915.2.2")}) asks it in {(classroom ? "a Group E building's classrooms" : "the sleeping unit itself where fuel burns in it")}";
    }
}
