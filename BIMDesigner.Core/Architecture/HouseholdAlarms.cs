using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// Where a US home's smoke and heat alarms go by NFPA 72 Chapter 29 (2019), which the IRC (R314.1.1) and the IBC (907.2.11) have them installed by,
/// besides the codes' own places for them.
///
/// <b>How many.</b> Outside each sleeping area, one within 21 ft of each bedroom's door along the way to it (29.8.1.1(2)); where a door parts the hall
/// by the bedrooms from the living areas, one on each side of it (29.8.1.2); on a level of more than 1,000 sq ft, its garage left out, one within
/// 30 ft of every point, or one to each 500 sq ft (29.8.1.3).
///
/// <b>Where.</b> 10 ft from a cooker along the way its smoke comes, not through walls or doorways; 6 ft where the room it opens into has no place 10 ft
/// off (29.11.3.4(4), (5)); 36 in from a supply register's air (8); not in a garage or an unfinished attic (2); on the ceiling, or on a wall within 12 in
/// of it; within 36 in of the peak of a sloping one; a heat alarm on the ceiling 4 in from the wall (29.11.4.4).
///
/// Ways are straight across a room from opening to opening. Not told: whether an alarm's listing allows it nearer a cooker or a bathroom, a paddle
/// fan's blades (9), and a stair's or a basement's own places (10), (11).
/// </summary>
public static class HouseholdAlarms
{
    private static bool Named(Room room, params string[] words) => words.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase));

    private static string Length(double mm) => Units.FormatLength(mm);

    /// <summary>A home's rooms on a storey: the building's, or, where its rooms are named into dwellings, those of the same one.</summary>
    private static bool SameHome(Room one, Room other) => string.Equals(Dwellings.Of(one), Dwellings.Of(other), StringComparison.OrdinalIgnoreCase);

    /// <summary>A storey's smoke alarms in the home a room is of - one in no room at all counted as any's - with the room each is in.</summary>
    private static List<(Component Piece, Room? In)> Smoke(BimDocument document, Room home) =>
        document.All<Component>().Where(piece => piece.LevelId == home.LevelId && document.FindType<ComponentType>(piece.TypeId)?.Form is ComponentForm.SmokeAlarm or ComponentForm.SmokeDetector)
            .Select(piece => (Piece: piece, In: RoomsOf.Containing(document, home.LevelId, piece.Location))).Where(entry => entry.In is null || SameHome(entry.In, home)).ToList();

    /// <summary>A bathroom or a WC: an alarm in one is not one outside the bedrooms, its steam keeping it 3 ft off even the door (R314.3).</summary>
    public static bool Bath(BimDocument document, Room room, IReadOnlyList<Point2D> outline) =>
        Mep.Ventilation.UseOf(document, room, outline) is Mep.RoomUse.Bathroom or Mep.RoomUse.Wc;

    /// <summary>A living area, which 29.8.1.2 has an alarm on its own side of the hall's door: a living or family room, a kitchen, a dining room, a den.</summary>
    private static bool Living(Room room) => (Named(room, "living", "family", "great room", "lounge", "sitting", "dining", "kitchen", "breakfast") || Toilets.WordsOf(room.Name).Contains("den")) && !SleptByName(room);

    private static bool SleptByName(Room room) => Named(room, "bedroom", "bed room", "guest", "sleeping", "nursery");

    /// <summary>Whether a room is slept in: a bed in it, or named a bedroom.</summary>
    public static bool Bedroom(BimDocument document, Room room, IReadOnlyList<Point2D> outline) =>
        room.Name.Contains("bed", StringComparison.OrdinalIgnoreCase) || Bedrooms.Of(document, room, outline) is not null;

    /// <summary>
    /// What a bedroom is short of outside it: a smoke alarm within 21 ft of its door along the way there - not one in another bedroom - or, where the
    /// hall outside is parted from the living areas by a door, one in that hall. One in a bathroom does not count. Null where it has one, or has no door
    /// to measure from.
    /// </summary>
    public static string? Outside(BimDocument document, Room room, string code)
    {
        if (room.GetBoundary(document) is not { IsEnclosed: true, Polygon.Count: >= 3 } boundary) return null;
        var ways = RoomWays.On(document, room.LevelId);
        bool Slept(Room other) => other.GetBoundary(document) is { IsEnclosed: true } around && Bedroom(document, other, around.Polygon);
        bool Washed(Room other) => other.GetBoundary(document) is { IsEnclosed: true } around && Bath(document, other, around.Polygon);
        var alarms = Smoke(document, room).Where(entry => entry.In is null || entry.In != room && !Slept(entry.In) && !Washed(entry.In)).ToList();

        // Its doors out of it, not into its own bathroom or closet.
        var doors = ways.DoorsOf(room).Where(door => door.Other is null || !Named(door.Other, "closet", "wardrobe", "bath", "wc", "en-suite", "ensuite", "restroom", "toilet", "balcony", "terrace")
            && !Washed(door.Other)).ToList();
        if (doors.Any(door => door.Other is not null)) doors.RemoveAll(door => door.Other is null);
        if (doors.Count == 0) return null;
        var indoors = alarms.Where(entry => entry.In is not null).Select(entry => (entry.In!, entry.Piece.Location)).ToList();
        var walked = ways.From(indoors);
        double From((Room? Other, Point2D At) door) => Math.Min(door.Other is { } hall ? walked(hall, door.At) : indoors.Select(entry => entry.Location.DistanceTo(door.At)).DefaultIfEmpty(double.PositiveInfinity).Min(),
            alarms.Where(entry => entry.In is null).Select(entry => entry.Piece.Location.DistanceTo(door.At)).DefaultIfEmpty(double.PositiveInfinity).Min());
        var nearest = doors.Min(From);
        if (nearest > Nfpa72.BedroomDoor + 0.5)
            return double.IsPositiveInfinity(nearest)
                ? $"no smoke alarm by its door outside it - {code} asks for one outside every sleeping area, by the bedrooms, within {Length(Nfpa72.BedroomDoor)} of the door along the way there (NFPA 72 29.8.1.1)"
                : $"no smoke alarm by its door outside it, the nearest {Length(nearest)} along the way - {code} asks for one outside every sleeping area, by the bedrooms, and NFPA 72 (29.8.1.1) within {Length(Nfpa72.BedroomDoor)} of the door";
        return null;
    }

    /// <summary>
    /// What a storey's living side and its floor area ask of its smoke alarms, said of one room: a hall by the bedrooms with a door between it and the
    /// living areas, an alarm on each side (29.8.1.2); and on a level of more than 1,000 sq ft, a place too far from any (29.8.1.3).
    /// </summary>
    public static IEnumerable<string> Storey(BimDocument document, Room room, IReadOnlyList<Point2D> outline)
    {
        var alarms = Smoke(document, room);
        if (alarms.Count == 0) yield break;
        var ways = RoomWays.On(document, room.LevelId);
        var home = document.All<Room>().Where(other => other.LevelId == room.LevelId && Domestic.Home(document, other) && SameHome(other, room))
            .Select(other => (Room: other, Boundary: other.GetBoundary(document))).Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3)
            .Select(entry => (entry.Room, Outline: entry.Boundary.Polygon, entry.Boundary.Area)).ToList();
        bool Slept(Room other) => home.FirstOrDefault(entry => entry.Room == other) is { Room: not null } found && Bedroom(document, other, found.Outline);

        // The hall outside bedrooms, a door from it to a living area: one in the hall, and one beyond the door.
        if (!Slept(room) && !Living(room) && FireSeparation.Circulation(room) && !home.Any(entry => Living(entry.Room) && ways.Together(entry.Room, room))
            && ways.DoorsOf(room).Any(door => door.Other is not null && Slept(door.Other)) && ways.DoorsOf(room).Any(door => door.Other is not null && Living(door.Other)))
        {
            if (!alarms.Any(entry => entry.In is not null && ways.Together(entry.In, room)))
                yield return "no smoke alarm in it, between the bedrooms and the door to the living areas - NFPA 72 (29.8.1.2) asks one there where a door parts them";
            else if (!alarms.Any(entry => entry.In is null || !ways.Together(entry.In, room) && !Slept(entry.In)))
                yield return "no smoke alarm on the living areas' side of its door - NFPA 72 (29.8.1.2) asks one on each side where a door parts the hall by the bedrooms from the living areas";
        }

        // A level of more than 1,000 sq ft.
        var area = home.Where(entry => !Doors.Garage(document, entry.Room)).Sum(entry => entry.Area);
        if (area <= Nfpa72.LargeLevel + 1 || Doors.Garage(document, room) || alarms.Count >= area / Nfpa72.EachAlarm - 1e-6) yield break;
        if (alarms.Any(entry => entry.In is null)) yield break;
        var walked = ways.From(alarms.Select(entry => (entry.In!, entry.Piece.Location)).ToList());
        var far = outline.Select(corner => walked(room, corner)).Where(distance => !double.IsPositiveInfinity(distance)).DefaultIfEmpty(0).Max();
        if (far > Nfpa72.HomeReach + 0.5)
            yield return $"part of it is {Length(far)} from the nearest smoke alarm, along the way there, on a level of {Units.SquareMetres(area, "0")} - NFPA 72 (29.8.1.3) asks every point within {Length(Nfpa72.HomeReach)} of one on a level over {Units.SquareMetres(Nfpa72.LargeLevel, "0")}, or one for each {Units.SquareMetres(Nfpa72.EachAlarm, "0")}, {Math.Ceiling(area / Nfpa72.EachAlarm - 1e-6):0} here";
    }

    /// <summary>What is wrong with where one of a US building's smoke or heat alarms is; a room other than a home's judged by the IBC's own words for the same.</summary>
    public static IEnumerable<PlacementProblem> Problems(BimDocument document, Component piece, ComponentType type, IReadOnlyList<Point2D> footprint)
    {
        if (type.Form is not (ComponentForm.SmokeAlarm or ComponentForm.HeatAlarm)) yield break;
        var smoke = type.Form == ComponentForm.SmokeAlarm;
        var room = RoomsOf.Containing(document, piece.LevelId, piece.Location);
        var ibc = Apartments.Applies(document) || room is not null && !Domestic.Home(document, room);
        PlacementProblem Wrong(string said, string rule) => new(piece, said, rule, footprint);

        if (smoke)
        {
            var ways = RoomWays.On(document, piece.LevelId);
            (double Flow, double Straight, bool Open, double Clear)? nearest = null;
            foreach (var (cooker, cookerType) in document.All<Component>().Where(other => other.LevelId == piece.LevelId)
                         .Select(other => (other, Type: document.FindType<ComponentType>(other.TypeId))).Where(entry => entry.Type?.Form == ComponentForm.Cooker))
            {
                var straight = Kitchens.Apart(ComponentModel.Footprint(cookerType!, ComponentModel.FrameOf(cooker, 0)), footprint);
                var by = RoomsOf.Containing(document, piece.LevelId, cooker.Location);
                var found = (Flow: straight, straight, Open: by is null || by == room, Clear: 0.0);

                // Between two rooms, along the way: as much farther than straight as the way from middle to middle is.
                if (room is not null && by is not null)
                {
                    var walked = ways.From(new[] { (by, cooker.Location) });
                    var way = walked(room, piece.Location);
                    if (double.IsPositiveInfinity(way)) continue;
                    found = (straight + way - cooker.Location.DistanceTo(piece.Location), straight, ways.Together(by, room),
                        room.GetBoundary(document) is { IsEnclosed: true } around ? around.Polygon.Max(corner => walked(room, corner)) - cookerType!.Depth / 2 : 0);
                }

                if (nearest is null || found.Flow < nearest.Value.Flow) nearest = found;
            }

            if (nearest is { } cooking && cooking.Flow < Nfpa72.CookingLeast - 0.5)
                yield return Wrong($"it is {Units.Bare(cooking.Flow)} from the cooker{(cooking.Flow > cooking.Straight + 100 ? " along the way its smoke comes" : string.Empty)}.",
                    $"{(ibc ? "The IBC (907.2.11.3)" : "IRC R314.3.1")} keeps a smoke alarm 6 ft{Units.MetricAside("1828")} from a cooking appliance - a photoelectric one; an ionization one 20 ft.");
            else if (nearest is { Open: true } near && near.Flow < Nfpa72.Cooking - 0.5 && near.Clear > Nfpa72.Cooking + type.Width)
                yield return Wrong($"it is {Units.Bare(near.Flow)} from the cooker, in a room with places farther off.",
                    $"NFPA 72 (29.11.3.4(4), (5)) keeps a smoke alarm 10 ft{Units.MetricAside("3048")} from a cooking appliance in the same open space, a photoelectric one nearer, 6 ft, only where none can be put that far off.");

            var bathroomDoor = document.All<Room>().Where(other => other.LevelId == piece.LevelId).Select(other => (Room: other, Boundary: other.GetBoundary(document)))
                .Where(other => other.Boundary.IsEnclosed && document.All<Component>().Any(fitting => fitting.LevelId == piece.LevelId
                    && document.FindType<ComponentType>(fitting.TypeId)?.Form is ComponentForm.Bath or ComponentForm.Shower && Polygon2D.Contains(other.Boundary.Polygon, fitting.Location)))
                .SelectMany(other => Alarms.Doors(document, other.Room, other.Boundary.Polygon)).Select(door => door.DistanceTo(piece.Location)).DefaultIfEmpty(double.MaxValue).Min();
            if (bathroomDoor < 914 - 0.5)
                yield return Wrong($"it is {Units.Bare(bathroomDoor)} from a bathroom's door.",
                    $"{(ibc ? "The IBC (907.2.11.4)" : "IRC R314.3")} keeps a smoke alarm 3 ft{Units.MetricAside("914")} from the door of a bathroom with a tub or shower, out of its steam.");

            if (FireAlarmSystem.AirNear(document, piece, type, footprint, supplyOnly: true) is var (name, apart))
                yield return Wrong($"it is {Units.Bare(apart)} from {name}.", $"NFPA 72 (29.11.3.4(8)) keeps a smoke alarm {Units.Bare(Nfpa72.AirClear)} from a supply register, out of its air.");

            if (room is not null && Doors.Garage(document, room))
                yield return Wrong("it is in a garage.", "NFPA 72 (29.11.3.4(2)) keeps smoke alarms out of garages, where cold, heat and exhaust set them off or stop them - a heat alarm goes there.");
            else if (room is not null && Named(room, "attic") && !SleptByName(room) && (Named(room, "unfinished") || !Named(room, "finished", "room", "office", "playroom", "den")))
                yield return Wrong("it is in an attic.", "NFPA 72 (29.11.3.4(2)) keeps smoke alarms out of unfinished attics, too hot and too cold for them.");
        }

        // Against the ceiling, or on a wall near it.
        var drop = FireAlarmSystem.Drop(document, piece, type);
        if (drop > Nfpa72.WallBand + 0.5)
            yield return Wrong($"it is {Units.Bare(drop.Value)} under the ceiling.", $"NFPA 72 ({(smoke ? "29.11.3" : "29.11.4.4")}) puts {(smoke ? "a smoke" : "a heat")} alarm on the ceiling, or on a wall within {Units.Bare(Nfpa72.WallBand)} of it.");
        if (room is not null && FireAlarmSystem.FromPeak(document, room, piece.Location) is { } peak && peak > Nfpa72.PeakBand + 100
            && !document.All<Component>().Any(other => other != piece && other.LevelId == piece.LevelId && document.FindType<ComponentType>(other.TypeId)?.Form == type.Form
                                                       && RoomsOf.Containing(document, piece.LevelId, other.Location) == room && FireAlarmSystem.FromPeak(document, room, other.Location) <= Nfpa72.PeakBand + 100))
            yield return Wrong($"it is {Units.Bare(peak)} from the highest line of a sloping ceiling, in plan.", $"NFPA 72 ({(smoke ? "29.11.3" : "29.11.4.2")}) puts {(smoke ? "a smoke" : "a heat")} alarm within {Units.Bare(Nfpa72.PeakBand)} of the peak of a ceiling steeper than 1 in 8.");

        if (!smoke && drop is >= -50 and < Nfpa72.Corner - 0.5)
        {
            var wall = document.Walls.Where(other => other.LevelId == piece.LevelId && document.GetWallType(other) is { Structure.TotalWidth: > 0 })
                .Select(other => Line2D.DistanceFromSegment(piece.Location, other.Start, other.End) - document.GetWallType(other)!.Structure.TotalWidth / 2 - type.Width / 2).DefaultIfEmpty(double.MaxValue).Min();
            if (wall < Nfpa72.Corner - 0.5)
                yield return Wrong($"it is {Units.Bare(Math.Max(0, wall))} from the wall, in the corner of the ceiling.", $"NFPA 72 (29.11.4.4) puts a heat alarm on the ceiling {Units.Bare(Nfpa72.Corner)} from the wall at least, or on the wall {Units.Bare(Nfpa72.Corner)} to {Units.Bare(Nfpa72.WallBand)} under the ceiling.");
        }
    }
}
