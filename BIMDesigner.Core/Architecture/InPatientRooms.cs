using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A hospital's adult in-patient accommodation by Health Building Note 04-01 (2009): its single-bed and multi-bed rooms - their size (3.1,
/// 3.2), each bed's clear space (4.24), daylight (4.23), clinical wash-hand basins (4.33, 4.34), en-suites (4.28, 5.6, 5.9) and their doors
/// (5.11), an isolation room's lobby (5.15) - and the ward's assisted bathroom (5.13), dirty utilities (4.69, 5.37) and treatment room (5.21).
/// Very high dependency areas - critical care - are another Health Building Note's and are left alone.
/// </summary>
public static class InPatientRooms
{
    private const string Hbn = "Health Building Note 04-01";

    /// <summary>A single-bed room's area, m², and its en-suite shower room's (3.1): 23.5 in all.</summary>
    public const double Single = 19.0, EnSuite = 4.5;

    /// <summary>A multi-bed room's area a bed, m² (3.2): 64.0 for four beds.</summary>
    public const double PerBed = 16.0;

    /// <summary>The clear bed space, mm (4.24): 3600 wide by 3700 deep, from the bed's head.</summary>
    public const double SpaceWidth = 3600, SpaceDepth = 3700;

    /// <summary>The most beds a dirty utility room serves (4.69, 5.37).</summary>
    public const int BedsPerUtility = 15;

    public static bool Applies(BimDocument document) => Hospitals.Is(document) && Circulation.Applies(document);

    private static bool Named(Room room, params string[] some) => HealthNames.Named(room, some);

    private static bool Word(Room room, params string[] some)
    {
        var words = HealthNames.WordsOf(room.Name);
        return some.Any(words.Contains);
    }

    /// <summary>A room of sanitary accommodation, by its name: an en-suite, a shower room, a bathroom, a WC.</summary>
    public static bool Sanitary(Room room) =>
        Named(room, "en-suite", "ensuite", "en suite", "shower", "bathroom", "toilet", "lavator", "washroom") || Word(room, "wc", "wcs", "bath");

    /// <summary>A bedroom of in-patient accommodation - single-bed or multi-bed - not critical care's, nor a ward's office, corridor, lobby or day room.</summary>
    public static bool Bedroom(Room room) =>
        Hospitals.InPatient(room) && !Hospitals.VeryHighDependency(room) && !Hospitals.Lobby(room) && !Sanitary(room)
        && !Named(room, "corridor", "day room", "dayroom", "sitting", "waiting", "parking", "trolley", "utility", "treatment", "interview", "pantry", "meeting");

    /// <summary>Its beds as drawn: the bed components in it.</summary>
    private static List<Component> BedsOf(BimDocument document, Room room, IReadOnlyList<Point2D> outline) =>
        document.All<Component>().Where(piece => document.FindType<ComponentType>(piece.TypeId)?.Form is ComponentForm.Bed or ComponentForm.Cot && RoomsOf.Holds(document, room, outline, piece)).ToList();

    /// <summary>Whether a bedroom is a single-bed room: one bed in it, or none and called one.</summary>
    public static bool IsSingle(Room room, int beds) =>
        beds == 1 || beds == 0 && (Named(room, "single", "side room", "bedroom", "patient room", "isolation") || !Named(room, "ward", "multi-bed", "multi bed", "bay") && room.OccupantCount <= 1);

    /// <summary>A bed's clear space (4.24): 3600 wide about its middle and 3700 deep from its head.</summary>
    public static IReadOnlyList<Point2D> SpaceOf(Component bed, ComponentType type) =>
        ComponentModel.FrameOf(bed, 0).Outline(-SpaceWidth / 2, SpaceWidth / 2, -type.Depth / 2, -type.Depth / 2 + SpaceDepth);

    private static double AreaOf(IEnumerable<PolygonBoolean.Region> regions) => regions.Sum(region => region.Area);

    /// <summary>The rooms off a room through its doors, each once.</summary>
    private static List<Room> Off(BimDocument document, Room room) =>
        (Circulation.DoorsOf(document, room) ?? []).Where(entry => entry.Other is not null && entry.Other != room).Select(entry => entry.Other!).Distinct().ToList();

    /// <summary>The pieces of a form in a room.</summary>
    private static int Count(BimDocument document, Room room, IReadOnlyList<Point2D> outline, Func<ComponentType, bool> which) =>
        document.All<Component>().Count(piece => document.FindType<ComponentType>(piece.TypeId) is { } type && which(type) && RoomsOf.Holds(document, room, outline, piece));

    /// <summary>What a hospital's adult in-patient accommodation falls short of, as Health Building Note 04-01 asks - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return [];
        var found = new List<(Room, string)>();
        var outlines = document.All<Room>().Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3).ToDictionary(entry => entry.Room, entry => (IReadOnlyList<Point2D>)entry.Boundary.Polygon);
        var bedrooms = new List<(Room Room, bool Single, int Beds)>();

        foreach (var (room, outline) in outlines.Where(entry => Bedroom(entry.Key)).OrderBy(entry => entry.Key.Number, NaturalOrder.Instance).ThenBy(entry => entry.Key.Name, StringComparer.Ordinal))
        {
            var beds = BedsOf(document, room, outline);
            var single = IsSingle(room, beds.Count);
            var count = beds.Count > 0 ? beds.Count : single ? 1 : room.OccupantCount;
            bedrooms.Add((room, single, count));
            var area = Polygon2D.Area(outline) / 1e6;

            // 3.1, 3.2: its size.
            if (single && area < Single - 0.05)
                found.Add((room, $"it is {area:0.0} m² - {Hbn} (3.1) gives a single-bed room {Single:0.0} m², with its en-suite shower room's {EnSuite:0.0} m² beside it, 23.5 m² in all"));
            else if (!single && count > 1 && area < PerBed * count - 0.05)
                found.Add((room, $"it is {area:0.0} m² for its {count} beds - {Hbn} (3.2) gives a multi-bed room 64.0 m² for four beds, {PerBed:0} m² a bed: {PerBed * count:0.0} m²"));

            // 4.24: each bed's clear space, 3600 by 3700, inside the room and its own.
            var spaces = beds.Select(bed => SpaceOf(bed, document.FindType<ComponentType>(bed.TypeId)!)).ToList();
            var cut = spaces.Select(space => AreaOf(PolygonBoolean.Combine(space, outline, BooleanOperation.Difference)) / 1e6).ToList();
            if (cut.Count(each => each > 0.1) is var short_ and > 0)
                found.Add((room, $"the clear space of {(beds.Count == 1 ? "its bed" : $"{short_} of its {beds.Count} beds")}, {SpaceWidth:0} mm wide by {SpaceDepth:0} mm deep from the bed's head, runs {cut.Sum():0.00} m² beyond its walls - {Hbn} (4.24) asks each bed that clear space for the activities at its bedside"));
            var shared = 0.0;
            for (var i = 0; i < spaces.Count; i++)
                for (var j = i + 1; j < spaces.Count; j++) shared += AreaOf(PolygonBoolean.Combine(spaces[i], spaces[j], BooleanOperation.Intersection)) / 1e6;
            if (shared > 0.1)
                found.Add((room, $"its beds' clear spaces, {SpaceWidth:0} by {SpaceDepth:0} mm, overlap by {shared:0.00} m² - {Hbn} (4.24) asks each bed a clear space of its own: beds {SpaceWidth:0} mm apart, centre to centre"));

            // 4.23: daylight.
            if (WindowRules.Of(document, room, outline).Windows.Count == 0)
                found.Add((room, $"it has no window - {Hbn} (4.23) asks all bed areas natural daylight"));

            // 4.33, 4.34: clinical wash-hand basins in the room itself.
            var basins = Count(document, room, outline, type => type.Form == ComponentForm.Basin);
            var wanted = single ? 1 : 2;
            if (basins < wanted)
                found.Add((room, single
                    ? $"it has no clinical wash-hand basin - {Hbn} (4.33) asks one in each single-bed room, where staff see it as they come and go"
                    : $"it has {basins} clinical wash-hand basin{(basins == 1 ? string.Empty : "s")} - {Hbn} (4.34) asks a multi-bed room two: one close to its entrance, the other for staff at its far end"));

            // 4.28, 5.6, 5.9: its en-suite, and what that holds.
            var suites = Off(document, room).Where(Sanitary).Where(outlines.ContainsKey).ToList();
            if (suites.Count == 0)
            {
                found.Add((room, single
                    ? $"no en-suite opens off it - {Hbn} (4.28, 5.6) asks each single-bed room an en-suite shower room, with a WC, a shower and a wash-hand basin"
                    : $"no en-suite opens off it - {Hbn} (4.28, 5.9) asks a multi-bed room en-suite sanitary facilities, which its patients reach without crossing circulation"));
            }
            else if (single)
            {
                var suite = suites.OrderByDescending(each => Polygon2D.Area(outlines[each])).First();
                var inside = outlines[suite];
                var missing = new List<string>();
                if (Count(document, suite, inside, Bathrooms.IsWc) == 0) missing.Add("WC");
                if (Count(document, suite, inside, type => type.Form == ComponentForm.Shower) == 0) missing.Add("shower");
                if (Count(document, suite, inside, type => type.Form == ComponentForm.Basin) == 0) missing.Add("wash-hand basin");
                var named = $"{suite.Name} {suite.Number}".Trim();
                if (missing.Count > 0)
                    found.Add((room, $"its en-suite {named} has no {(missing.Count == 1 ? missing[0] : $"{string.Join(", ", missing.SkipLast(1))} or {missing[^1]}")} - {Hbn} (5.6) asks a single-bed room's en-suite shower room a WC, a shower and a wash-hand basin"));
                if (Polygon2D.Area(inside) / 1e6 is var small and < EnSuite - 0.05)
                    found.Add((room, $"its en-suite {named} is {small:0.0} m² - {Hbn} (3.1) gives a single-bed room's en-suite shower room {EnSuite:0.0} m²"));
            }

            // 5.11: an en-suite's door not straight onto a bed's space.
            foreach (var (door, other) in Circulation.DoorsOf(document, room) ?? [])
            {
                if (other is null || !Sanitary(other) || OntoSpace(document, door, outline, spaces) is not true) continue;
                found.Add((room, $"the door to its en-suite {$"{other.Name} {other.Number}".Trim()} opens onto a bed's clear space - {Hbn} (5.11) asks en-suite doors not to open directly onto immediate bed areas, for privacy and dignity"));
            }

            // 5.15: an isolation room entered through its lobby.
            if (Named(room, "isolation"))
            {
                var through = Off(document, room).Where(other => !Sanitary(other) && !Hospitals.Lobby(other)).Select(other => $"{other.Name} {other.Number}".Trim()).ToList();
                if (through.Count > 0)
                    found.Add((room, $"it is entered from {string.Join(", ", through)}, not through a lobby - {Hbn} (5.15, 4.36) asks an isolation suite a single-bed room, its en-suite shower room and a ventilated entrance lobby"));
            }
        }

        if (bedrooms.Count == 0) return found;

        // 5.13: an assisted bathroom or shower room, which may be shared with other wards.
        if (!document.All<Room>().Any(room => Named(room, "assisted") && Named(room, "bath", "shower")))
            found.Add((bedrooms[0].Room, $"there is no assisted bathroom or shower room - {Hbn} (5.13) asks one besides the en-suites, though it may be shared with other wards"));

        foreach (var storey in bedrooms.GroupBy(entry => entry.Room.LevelId))
        {
            var rooms = document.All<Room>().Where(room => room.LevelId == storey.Key).ToList();

            // 4.69, 5.37: a dirty utility room for 15 beds at most.
            var beds = storey.Sum(entry => entry.Beds);
            var utilities = rooms.Count(room => Named(room, "dirty utility", "sluice"));
            var needed = (int)Math.Ceiling(beds / (double)BedsPerUtility);
            if (utilities < needed)
                found.Add((storey.First().Room, $"the storey's in-patient rooms hold {beds} bed{(beds == 1 ? string.Empty : "s")} and it has {utilities} dirty utility room{(utilities == 1 ? string.Empty : "s")} - {Hbn} (5.37, 4.69) asks one with bedpan processing for {BedsPerUtility} beds at most: {needed}"));

            // 5.21: a treatment room where a ward has multi-bed bays.
            if (storey.FirstOrDefault(entry => !entry.Single) is { Room: { } bay } && !rooms.Any(room => Named(room, "treatment")))
                found.Add((bay, $"it is a multi-bed room and the storey has no treatment room - {Hbn} (5.21) asks a ward with multi-bed bays a treatment room, where clinical procedures are carried out in private"));
        }

        return found;
    }

    /// <summary>Whether a door's opening, on the room's face of its wall, runs into any of the beds' clear spaces - by more than 50 mm.</summary>
    private static bool? OntoSpace(BimDocument document, Door door, IReadOnlyList<Point2D> outline, IReadOnlyList<IReadOnlyList<Point2D>> spaces)
    {
        if (spaces.Count == 0 || document.Find<Wall>(door.HostWallId) is not { } wall || document.GetWallType(wall) is not { } wallType
            || document.FindType<DoorType>(door.TypeId) is not { } type) return null;
        var face = wallType.Structure.TotalWidth / 2 + 5;
        var half = door.WidthOf(type) / 2;
        foreach (var side in new[] { face, -face })
        {
            var (from, to) = (wall.PointAt(wallType.Structure, door.DistanceAlongWall - half, side), wall.PointAt(wallType.Structure, door.DistanceAlongWall + half, side));
            if (!Polygon2D.Contains(outline, wall.PointAt(wallType.Structure, door.DistanceAlongWall, side))) continue;
            return spaces.Any(space => Polygon2D.Clip(from, to, Grown(space, 10), true).Sum(piece => piece.From.DistanceTo(piece.To)) > 50);
        }

        return null;
    }

    /// <summary>A space's outline grown outward a little, so a door at its very edge on the wall's face is caught.</summary>
    private static IReadOnlyList<Point2D> Grown(IReadOnlyList<Point2D> space, double by)
    {
        var middle = new Point2D(space.Average(p => p.X), space.Average(p => p.Y));
        return space.Select(p =>
        {
            var (dx, dy) = (p.X - middle.X, p.Y - middle.Y);
            var length = Math.Sqrt(dx * dx + dy * dy);
            return length < 1e-9 ? p : new Point2D(p.X + dx / length * by * Math.Sqrt(2), p.Y + dy / length * by * Math.Sqrt(2));
        }).ToList();
    }
}
