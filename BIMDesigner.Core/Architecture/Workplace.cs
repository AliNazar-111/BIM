using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// The welfare of the people who work in a building, by the Workplace (Health, Safety and Welfare) Regulations 1992 and HSE's Approved Code of
/// Practice L24 (2013) - for every building other than a home: an office, a shop, a restaurant, a bank, a gym, a factory (round 170).
///
/// The people at work: the project's People at Work where it is given - a restaurant's, a shop's or a gym's staff, its customers not counted -
/// or else one for each desk. Toilets and washbasins at least as many as Table 1 asks for them: 1 for 1 to 5, 2 for 6 to 25, 3 for 26 to 50, 4
/// for 51 to 75, 5 for 76 to 100, and one more of each for every 25 or part of 25 over 100 (ACOP 197, 200) - a toilet a WC, a washbasin one 450
/// wide at least, big enough to wash face, hands and forearms in (193), a hand rinse basin not. A washbasin in the immediate vicinity of every
/// toilet: in its room, or in a room its door opens into (regulation 21(2)(a)). No room with a toilet opening straight into a room where food
/// is prepared or eaten - a kitchen, a restaurant, a canteen, a staff or rest room - so that its air cannot reach it (205). A drinking water
/// point - a sink - in the building, not in a toilet (regulation 22, 210). And in each workroom with desks in it, 11 m³ for each person - one a
/// desk, or the room's own occupant count where it is greater - its height counted to 3 m at most (regulation 10, ACOP 97); a meeting,
/// conference, lecture or training room is left out (98).
///
/// In a school the pupils are not at work (round 194): its desks are theirs, not counted, and its classrooms not workrooms; the staff's toilets
/// are those in rooms named for staff or visitors, the pupils' asked by the School Premises Regulations (Schools).
///
/// Not done: separate men's and women's toilets counted each for its own group, and Table 2's urinals for men alone - all the toilets are taken
/// together against Table 1 for everyone; more toilets where the public use the staff's (202); showers for dirty or strenuous work (193);
/// changing rooms, clothing, rest and eating facilities (regulations 23 to 25), which turn on how the work is done; the US's OSHA 1910.141.
/// </summary>
public static class Workplace
{
    /// <summary>Whether the rules reach the project: a building other than a home in Great Britain - not under the US's codes.</summary>
    public static bool Applies(BimDocument document) =>
        !document.ProjectInformation.ClearanceStandard.IsUs() && FireDesign.UseOf(document) is not (BuildingUse.House or BuildingUse.Flats);

    /// <summary>The people at work in the building: the project's People at Work where it is given, else one for each desk; 0 where neither is known.</summary>
    public static int PeopleAtWork(BimDocument document) =>
        document.ProjectInformation.PeopleAtWork > 0
            ? document.ProjectInformation.PeopleAtWork
            : Schools.Is(document) ? 0 : document.All<Component>().Count(piece => document.FindType<ComponentType>(piece.TypeId)?.Form == ComponentForm.Desk);

    /// <summary>Table 1 (ACOP 197, 200): the toilets - and as many washbasins - asked for so many people at work.</summary>
    public static int Needed(int people) => people switch
    {
        <= 0 => 0,
        <= 5 => 1,
        <= 25 => 2,
        <= 50 => 3,
        <= 75 => 4,
        <= 100 => 5,
        _ => 5 + (int)Math.Ceiling((people - 100) / 25.0)
    };

    /// <summary>A washbasin big enough to wash face, hands and forearms in (ACOP 193): a basin 450 wide at least - not a hand or finger rinse basin.</summary>
    private static bool Washbasin(ComponentType type) => type.Form == ComponentForm.Basin && type.Width >= 450 - 0.5;

    private static bool Toilet(ComponentType type) => Bathrooms.IsWc(type) || type.Form == ComponentForm.Urinal;

    /// <summary>Whether a room is where food is prepared or eaten: a kitchen or dining room by its use, or named a restaurant, canteen, café, bar, servery, mess, staff or rest room, or tea point.</summary>
    public static bool FoodRoom(BimDocument document, Room room) =>
        room.GetBoundary(document) is { IsEnclosed: true } boundary && boundary.Polygon.Count >= 3 && Lighting.KindOf(document, room, boundary.Polygon) is LitRoom.Kitchen or LitRoom.Dining
        || new[] { "kitchen", "restaurant", "canteen", "cafe", "café", "bar", "servery", "mess", "staff room", "rest room", "tea point", "dining", "food" }
            .Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>A room left out of regulation 10's space per person: a meeting, conference, lecture, seminar, training or board room (ACOP 98).</summary>
    private static bool Meeting(Room room) =>
        new[] { "meeting", "conference", "lecture", "seminar", "training", "board" }.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>What the building and its rooms fall short of, as the Workplace Regulations and L24 ask - said of the room, or of the first toilet.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return Array.Empty<(Room, string)>();
        // Its workplaces' rooms: not a flat's in the same building (2026-12-04 audit: its WCs counted towards the staff's).
        var rooms = document.All<Room>().Where(room => Dwellings.Of(room).Length == 0)
            .Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3)
            .Select(entry => (entry.Room, Outline: (IReadOnlyList<Point2D>)entry.Boundary.Polygon, entry.Boundary.Area,
                Fittings: document.All<Component>().Where(piece => piece.LevelId == entry.Room.LevelId && Polygon2D.Contains(entry.Boundary.Polygon, piece.Location))
                    .Select(piece => document.FindType<ComponentType>(piece.TypeId)).OfType<ComponentType>().ToList()))
            .ToList();
        var found = new List<(Room, string)>();
        var toilets = rooms.Where(entry => entry.Fittings.Any(Toilet)).ToList();
        var school = Schools.Is(document);

        // Table 1: toilets and washbasins for the people at work.
        var people = PeopleAtWork(document);
        var needed = Needed(people);
        if (needed > 0)
        {
            // In a school, the staff's own: the pupils' toilets are theirs alone (School Premises Regulations 4(1)).
            var staffs = rooms.Where(entry => !school || Schools.Staff(entry.Room)).ToList();
            var wcs = staffs.Sum(entry => entry.Fittings.Count(Bathrooms.IsWc));
            var basins = staffs.Sum(entry => entry.Fittings.Count(Washbasin));
            var said = (document.ProjectInformation.PeopleAtWork > 0 ? $"{people} people at work" : $"{people} desks, a person at work at each") ;
            var at = toilets.Count > 0 ? toilets[0].Room : rooms.OrderBy(entry => entry.Room.Number, StringComparer.Ordinal).FirstOrDefault().Room;
            if (at is not null && (wcs < needed || basins < needed))
                found.Add((at, $"{said}, and {wcs} WC{(wcs == 1 ? string.Empty : "s")} and {basins} washbasin{(basins == 1 ? string.Empty : "s")} in the building - the Workplace Regulations (20, 21; L24 Table 1, 197, 200) ask {needed} of each, in rooms or cubicles of their own; set People at Work in the project's Properties for staff other than at desks"));
        }

        // A washbasin by every toilet: in its room, or in a room it opens into (21(2)(a)).
        foreach (var (room, _, _, fittings) in toilets)
        {
            if (fittings.Any(type => type.Form == ComponentForm.Basin)) continue;
            var beside = Beside(document, room).ToList();
            if (beside.Any(other => rooms.Any(entry => entry.Room == other && entry.Fittings.Any(type => type.Form == ComponentForm.Basin)))) continue;
            found.Add((room, "no washbasin in it or in a room its door opens into - the Workplace Regulations (21(2)(a)) ask washing facilities in the immediate vicinity of every sanitary convenience"));
        }

        // No toilet opening straight into a room where food is prepared or eaten (L24 205).
        foreach (var (room, _, _, _) in toilets)
            foreach (var food in Beside(document, room).Where(other => FoodRoom(document, other)).Distinct())
                found.Add((room, $"its door opens straight into the {food.Name.ToLowerInvariant()} - HSE's Approved Code of Practice (L24 205) asks that air from a room with a toilet cannot reach a room where food is prepared or eaten: a ventilated lobby between them"));

        // A drinking water point: a sink, not in a toilet (22, 210).
        if (toilets.Count > 0 && !rooms.Any(entry => entry.Fittings.Any(type => type.Form == ComponentForm.Sink) && !entry.Fittings.Any(Toilet)))
            found.Add((toilets[0].Room, "no sink anywhere in the building but the toilets for drinking water - the Workplace Regulations (22; L24 210) ask a supply of wholesome drinking water readily accessible, not in a toilet: a tea point or kitchen sink, or a drinking fountain"));

        // 11 m³ a person in each workroom with desks, its height counted to 3 m (10; L24 97, 98).
        foreach (var (room, _, area, fittings) in rooms)
        {
            if (Meeting(room) || FoodRoom(document, room) || school && Schools.Teaching(room)) continue;
            var desks = fittings.Count(type => type.Form == ComponentForm.Desk);
            if (desks == 0) continue;
            var workers = Math.Max(desks, room.OccupantCount);
            var height = Math.Min(room.Height > 0 ? room.Height : 2400, 3000) / 1000;
            var volume = area / 1e6 * height;
            if (volume < 11 * workers - 0.05)
                found.Add((room, $"{volume:0.0} m³ for {workers} people at work, {volume / workers:0.0} each - the Workplace Regulations (10; L24 97) ask 11 m³ for each person in a workroom at least, its height counted to 3 m: room for {(int)Math.Floor(volume / 11 + 1e-6)}"));
        }

        return found;
    }

    /// <summary>The rooms a room's doors open into.</summary>
    private static IEnumerable<Room> Beside(BimDocument document, Room room) =>
        document.All<Door>()
            .Select(door => Doors.RoomsBeside(document, door))
            .Where(pair => pair.Swing == room || pair.Other == room)
            .Select(pair => pair.Swing == room ? pair.Other : pair.Swing)
            .OfType<Room>()
            .Where(other => other != room);
}
