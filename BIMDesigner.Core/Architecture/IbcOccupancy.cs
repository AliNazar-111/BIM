using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>The IBC's occupancy groups (Chapter 3) a building other than a house or apartments is put in by its building type.</summary>
public enum IbcGroup
{
    Assembly,
    Business,
    Educational,
    Factory,
    AssistedLiving,
    Nursing,
    Hospital,
    Detention,
    Mercantile,
    Transient,
    Dormitory,
    Storage,
    SelfStorage
}

/// <summary>
/// How many people a US building holds and which group it is in, by the International Building Code (2021), and whether that asks a fire alarm
/// system of it (907.2).
///
/// A building's group is told by the words of its building type - an office, a clinic, a bank or a college Group B, a school or a day care E, a
/// store M, a hotel R-1, a dormitory R-2, a nursing home or a hospital I-2 - and a type that says nothing more is taken as B. Its people are each
/// room's own number where it is given one, its fixed seats, or its floor area by Table 1004.5; where the group's own factor is a gross one, its
/// corridors, stairs, restrooms and closets count at it too, as gross area has them, the thickness of the walls between left out.
/// </summary>
public static class IbcOccupancy
{
    /// <summary>A building's occupants by Table 1004.5: storey by storey, in all, and above and below its lowest level of exit discharge.</summary>
    public sealed record Load(IReadOnlyList<(Level Level, int People)> Storeys, Level? Discharge)
    {
        public int Total => Storeys.Sum(storey => storey.People);

        public int Above => Discharge is null ? 0 : Storeys.Where(storey => storey.Level.Elevation > Discharge.Elevation + 1).Sum(storey => storey.People);

        public int Below => Discharge is null ? 0 : Storeys.Where(storey => storey.Level.Elevation < Discharge.Elevation - 1).Sum(storey => storey.People);
    }

    /// <summary>Whether the IBC's groups other than R-2 apartments and the IRC's houses are what a project's rooms are judged by.</summary>
    public static bool Applies(BimDocument document) =>
        document.ProjectInformation.ClearanceStandard.IsUs() && FireDesign.UseOf(document) is BuildingUse.Office or BuildingUse.Other;

    /// <summary>Whether a room is one the rules for such a building reach: not a dwelling's over a shop.</summary>
    public static bool Reaches(BimDocument document, Room room) => Applies(document) && Dwellings.Of(room).Length == 0;

    /// <summary>The building's group by its building type; Group B where the type says nothing more.</summary>
    public static IbcGroup Group(BimDocument document)
    {
        var words = Toilets.WordsOf(document.ProjectInformation.BuildingType);
        bool Any(params string[] names) => names.Any(words.Contains);
        if (Any("jail", "prison", "detention", "correctional", "custodial")) return IbcGroup.Detention;
        if (Any("hospital", "infirmary", "sanatorium")) return IbcGroup.Hospital;
        if (Any("nursing", "hospice", "detoxification")) return IbcGroup.Nursing;
        if (Any("assisted", "care", "group", "residential") && Any("living", "home", "homes", "facility") && !Any("day", "child")) return IbcGroup.AssistedLiving;
        if (Any("hotel", "motel", "hostel", "inn", "boarding", "guest", "guesthouse", "resort")) return IbcGroup.Transient;
        if (Any("dormitory", "dormitories", "dorm", "dorms", "fraternity", "sorority") || Any("residence", "student") && Any("hall", "halls", "housing", "accommodation")) return IbcGroup.Dormitory;

        // Educational past the 12th grade is Group B (304.1); a day care of children over 2½ years, Group E (305.2).
        if (Any("college", "university", "office", "offices", "bank", "clinic", "outpatient", "dental", "dentist", "doctor", "medical", "laboratory", "courthouse")) return IbcGroup.Business;
        if (Any("school", "schools", "elementary", "kindergarten", "preschool", "daycare", "nursery", "academy", "educational") || Any("day", "child") && Any("care", "center", "centre")) return IbcGroup.Educational;
        if (Any("store", "stores", "shop", "shops", "shopping", "retail", "mall", "supermarket", "market", "mercantile", "pharmacy", "showroom", "salon")) return IbcGroup.Mercantile;
        if (Any("storage") && Any("self", "mini", "public")) return IbcGroup.SelfStorage;
        if (Any("warehouse", "storage", "depot", "distribution", "parking", "garage")) return IbcGroup.Storage;
        if (Any("factory", "industrial", "manufacturing", "workshop", "mill", "plant", "works")) return IbcGroup.Factory;
        if (Any("restaurant", "bar", "tavern", "cafe", "café", "nightclub", "club", "casino", "banquet", "theater", "theatre", "cinema", "concert", "church", "chapel", "mosque", "temple",
                "synagogue", "worship", "library", "museum", "gallery", "gym", "gymnasium", "arena", "stadium", "auditorium", "assembly", "community", "conference", "convention",
                "exhibition", "recreation", "sports", "court"))
            return IbcGroup.Assembly;
        return IbcGroup.Business;
    }

    /// <summary>A group as said: "Group B".</summary>
    public static string Said(IbcGroup group) => group switch
    {
        IbcGroup.Assembly => "Group A",
        IbcGroup.Educational => "Group E",
        IbcGroup.Factory => "Group F",
        IbcGroup.AssistedLiving => "Group I-1",
        IbcGroup.Nursing or IbcGroup.Hospital => "Group I-2",
        IbcGroup.Detention => "Group I-3",
        IbcGroup.Mercantile => "Group M",
        IbcGroup.Transient => "Group R-1",
        IbcGroup.Dormitory => "Group R-2",
        IbcGroup.Storage or IbcGroup.SelfStorage => "Group S",
        _ => "Group B"
    };

    private static bool Named(Room room, params string[] words) => words.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>A room that holds nobody of its own: a corridor, a stair, a restroom, a closet, an elevator.</summary>
    private static bool Secondary(Room room) =>
        Named(room, "corridor", "hallway", "passage", "stair", "elevator", "lift", "shaft", "restroom", "rest room", "toilet", "washroom", "bathroom", "shower", "wc", "closet", "vestibule", "janitor", "duct", "chase")
        || FireSeparation.Circulation(room) && !Named(room, "assembly", "dance", "banquet", "function", "dining", "lecture", "multipurpose", "multi-purpose", "lobby");

    /// <summary>A group's own factor in Table 1004.5, sq ft a person, and whether it is of the gross area.</summary>
    private static (double SquareFeet, bool Gross, string As) Own(IbcGroup group) => group switch
    {
        IbcGroup.Assembly => (15, false, "assembly, unconcentrated"),
        IbcGroup.Educational => (20, false, "a classroom area"),
        IbcGroup.Factory => (100, true, "an industrial area"),
        IbcGroup.AssistedLiving or IbcGroup.Detention => (120, true, "institutional sleeping areas"),
        IbcGroup.Nursing or IbcGroup.Hospital => (240, true, "inpatient treatment areas"),
        IbcGroup.Mercantile => (60, true, "mercantile"),
        IbcGroup.Transient => (200, true, "residential"),
        IbcGroup.Dormitory => (50, true, "a dormitory"),
        IbcGroup.Storage or IbcGroup.SelfStorage => (500, true, "a warehouse"),
        _ => (150, true, "a business area")
    };

    /// <summary>
    /// What a room is as Table 1004.5 has it - the floor area to a person, sq ft, and what it is taken as - or none for a room that holds nobody of its
    /// own in a building whose factor is a net one.
    /// </summary>
    public static (double SquareFeet, bool Gross, string As)? Factor(Room room, IbcGroup group)
    {
        var own = Own(group);
        if (Secondary(room)) return own.Gross ? own : null;
        if (Named(room, "auditorium", "theater", "theatre", "assembly", "chapel", "sanctuary", "worship", "lecture")) return (7, false, "assembly, concentrated");
        if (Named(room, "conference", "meeting", "board room", "boardroom", "break room", "breakroom", "lunch", "dining", "cafeteria", "restaurant", "lounge", "waiting", "banquet",
                "multipurpose", "multi-purpose", "training", "function", "community", "commons", "stage"))
            return (15, false, "assembly, unconcentrated");
        if (Named(room, "courtroom")) return (40, false, "a courtroom");
        if (Named(room, "day care", "daycare", "nursery")) return (35, false, "day care");
        if (Named(room, "classroom", "class room", "kindergarten")) return (20, false, "a classroom area");
        if (Named(room, "vocational")) return (50, false, "a vocational room");
        if (Named(room, "stacks", "stack area")) return (100, true, "a library's stack area");
        if (Named(room, "library", "reading")) return (50, false, "a reading room");
        if (Named(room, "exhibit", "gallery", "museum")) return (30, false, "an exhibit gallery");
        if (Named(room, "gym", "exercise", "fitness", "weight room", "locker", "pool")) return (50, true, "an exercise or locker room, a pool");
        if (Named(room, "kitchen")) return (200, true, "a commercial kitchen");
        if (Named(room, "mechanical", "electrical", "boiler", "equipment", "stock", "shipping", "storage", "store room", "storeroom", "server", "telecom", "utility")) return (300, true, "storage or a mechanical equipment room");
        if (Named(room, "warehouse")) return (500, true, "a warehouse");
        if (Named(room, "garage", "parking")) return (200, true, "a parking garage");
        if (Named(room, "exam", "treatment", "clinic")) return group == IbcGroup.Hospital ? (240, true, "inpatient treatment areas") : (100, true, "outpatient areas");
        if (Named(room, "sales", "retail", "showroom")) return (60, true, "mercantile");
        if (Named(room, "office", "reception", "lobby", "bank", "laboratory")) return (150, true, "a business area");
        return own;
    }

    /// <summary>
    /// A room's people and how they were found: its own number where it is given one, its fixed seats (1004.6), or its area by Table 1004.5; none for a
    /// room that holds nobody.
    /// </summary>
    public static (double People, string How)? People(BimDocument document, Room room, IReadOnlyList<Point2D> outline, IbcGroup group)
    {
        if (room.OccupantCount > 0) return (room.OccupantCount, "as the room is given");
        var seats = document.All<Component>().Count(piece => piece.LevelId == room.LevelId && Polygon2D.Contains(outline, piece.Location)
                                                             && document.FindType<ComponentType>(piece.TypeId)?.Form == ComponentForm.AudienceSeat);
        if (seats > 0) return (seats, $"{seats} fixed seats");
        if (Factor(room, group) is not var (each, gross, said)) return null;
        var area = Polygon2D.Area(outline) / Units.SquareMillimetresPerSquareFoot;
        return (area / each, $"{area:#,0} sq ft at {each:0} {(gross ? "gross" : "net")} a person, as {said}");
    }

    /// <summary>The building's occupants, storey by storey, lowest first: a storey's rooms added together and rounded up. Kept while the model does not change.</summary>
    public static Load Loads(BimDocument document)
    {
        Load Work()
        {
            var group = Group(document);
            var storeys = document.Levels.OrderBy(level => level.Elevation)
                .Select(level => (Level: level, Rooms: document.All<Room>().Where(room => room.LevelId == level.Id && Dwellings.Of(room).Length == 0)
                    .Select(room => (Room: room, Boundary: room.GetBoundary(document))).Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3).ToList()))
                .Where(storey => storey.Rooms.Count > 0)
                .Select(storey => (storey.Level, People: (int)Math.Ceiling(storey.Rooms.Sum(entry => People(document, entry.Room, entry.Boundary.Polygon, group)?.People ?? 0) - 1e-6)))
                .ToList();
            var grade = SplitLevels.GradePlane(document);
            var discharge = storeys.Select(storey => storey.Level).FirstOrDefault(level => level.Elevation >= grade - 1) ?? storeys.Select(storey => storey.Level).FirstOrDefault();
            return new Load(storeys, discharge);
        }

        return ModelCache.Of(document) is { } cache ? cache.Keep("ibc: occupants", document, null, null, Work) : Work();
    }

    /// <summary>
    /// Why the IBC asks a manual fire alarm system in the building (907.2.1 to 907.2.10) - "it holds 620 people in Group B, 500 or more (907.2.2)" - or
    /// null where its group and its people do not ask one. An ambulatory care facility's, a Group H's and a high-rise's own rules are not told from the
    /// building's type.
    /// </summary>
    public static string? AlarmAsked(BimDocument document)
    {
        if (!Applies(document)) return null;
        var load = Loads(document);
        if (load.Storeys.Count == 0) return null;
        var group = Group(document);
        var said = Said(group);
        string? Off(int most, string clause) =>
            load.Above > most ? $"{load.Above:#,0} of its people in {said} are above the lowest level of exit discharge, more than {most} ({clause})"
            : load.Below > most ? $"{load.Below:#,0} of its people in {said} are below the lowest level of exit discharge, more than {most} ({clause})" : null;
        string? Holds(int least, string clause) => load.Total >= least ? $"it holds {load.Total:#,0} people in {said}, {least} or more ({clause})" : null;
        switch (group)
        {
            case IbcGroup.Assembly: return Holds(300, "907.2.1") ?? Off(100, "907.2.1");
            case IbcGroup.Business: return Holds(500, "907.2.2") ?? Off(100, "907.2.2");
            case IbcGroup.Mercantile: return Holds(500, "907.2.7") ?? Off(100, "907.2.7");
            case IbcGroup.Educational: return load.Total > 50 ? $"it holds {load.Total:#,0} people in {said}, more than 50 (907.2.3)" : null;
            case IbcGroup.Factory: return load.Storeys.Count >= 2 ? Off(499, "907.2.4") : null;
            case IbcGroup.AssistedLiving or IbcGroup.Nursing or IbcGroup.Hospital or IbcGroup.Detention: return $"it is {said} (907.2.6)";
            case IbcGroup.SelfStorage: return load.Storeys.Count >= 3 ? $"it is self-storage of {load.Storeys.Count} stories, three or more (907.2.10)" : null;
            case IbcGroup.Transient:
                // Two stories at most, every sleeping unit out directly outside: none asked (exception 1), its 1-hour partitions not read here.
                return load.Storeys.Count <= 2 && !document.All<Room>().Any(room => room.GetBoundary(document) is { IsEnclosed: true } boundary && Circulation.IsCorridor(room, boundary.Polygon))
                    ? null : $"it is {said} (907.2.8.1)";
            case IbcGroup.Dormitory:
            {
                var sleeping = document.All<Room>().Where(room => Dwellings.Of(room).Length == 0 && Sleeps(document, room)).ToList();
                var highest = sleeping.Select(room => load.Storeys.Count(storey => load.Discharge is { } discharge && storey.Level.Elevation > discharge.Elevation + 1
                    && storey.Level.Elevation <= (document.FindLevel(room.LevelId)?.Elevation ?? 0) + 1)).DefaultIfEmpty(0).Max();
                return sleeping.Count > 16 ? $"it has {sleeping.Count} sleeping units in {said}, more than 16 (907.2.9.1)"
                    : highest >= 3 ? $"it has a sleeping unit in {said} {highest} stories above the lowest level of exit discharge (907.2.9.1)" : null;
            }
            default: return null;
        }
    }

    /// <summary>Whether a room is slept in: a bed in it, or named a bedroom, a guest room or a sleeping room.</summary>
    public static bool Sleeps(BimDocument document, Room room) =>
        Named(room, "bedroom", "guest room", "guestroom", "sleeping", "patient room")
        || room.GetBoundary(document) is { IsEnclosed: true } boundary && document.All<Component>().Any(piece => piece.LevelId == room.LevelId
            && document.FindType<ComponentType>(piece.TypeId)?.Form is ComponentForm.Bed or ComponentForm.BunkBed && Polygon2D.Contains(boundary.Polygon, piece.Location));
}
