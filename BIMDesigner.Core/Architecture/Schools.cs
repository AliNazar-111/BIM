using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>The ages a school takes, as its Building Type says: a nursery's under-fives, a primary's 4 to 11, a secondary's 11 to 18, an all-through's 4 to 18.</summary>
public enum SchoolPhase
{
    Nursery,
    Primary,
    Secondary,
    AllThrough
}

/// <summary>
/// A school's premises (round 194), by The School Premises (England) Regulations 2012 and the Department for Education's Advice on standards for
/// school premises (March 2015), and its classrooms by Building Bulletin 103, Area guidelines for mainstream schools (2014). A school, a nursery
/// or an academy - its Building Type says which and the ages it takes: a nursery's under-fives; an infant, junior or primary school's; a
/// secondary, high or upper school's; an all-through school's.
///
/// Toilet and washing facilities for the sole use of pupils (regulation 4(1)) - those in a room not named for staff or visitors, an accessible
/// one counted too, as 4(3) lets anyone use those - as many as the advice reckons adequate: a toilet and a washbasin for every 10 pupils under
/// 5, every 20 aged 5 to 11, and a toilet for every 20 over 11, fewer washbasins allowed where they are shared. The pupils: the project's Pupils
/// where it is given, else 30 a classroom - BB 103's class - and 26 a nursery playroom. A toilet a WC or a urinal. Separate toilets for boys and
/// girls aged 8 or over (4(2)): a pupils' room of more than one toilet named for boys or for girls, and both given; a room of one, to be secured
/// from the inside, for anyone. Changing accommodation and showers for pupils aged 11 or over who do physical education (4(4)): a changing room
/// with a shower in it or in a room its door opens into. Accommodation for the medical examination and treatment of pupils and the short-term
/// care of the sick and injured (5(1)): a room named for it - medical, first aid, sick bay - a washbasin in it, and a toilet in it, through its
/// door, or within 10 m of it on its storey - taken so for "near to a toilet facility".
///
/// A classroom for a class of 30 - its occupant count where it gives one, else taken so - 55 to 62 m² (BB 103's zone C), 50 to 55 only as a
/// semi-open classbase opening onto a shared teaching area (zone B), restrictive below that; a nursery playroom 2.3 m² for each place of 3 and
/// 4 year olds, as the Early Years Foundation Stage's statutory framework asks.
///
/// Staff are not pupils: the Workplace Regulations' toilets are counted in the rooms named for staff, and a classroom's desks are the pupils'.
/// Acoustics by BB 93 (regulation 7, Part E's E4) are SchoolAcoustics' (round 195), ventilation by BB 101 SchoolVentilation's (round 196).
/// Fire safety by Building Bulletin 100 (2007), as Approved Document B (0.14) asks (round 197): Approved Document B Volume 2's checks for purpose
/// group 5, its travel distances and exits the same as BB 100's Tables 1 and 3, with BB 100's own where it differs - its rooms' occupants by
/// Table 2 (FloorSpace), compartments of 800 m² without sprinklers by Table 9 (FireCompartments), laboratories, kitchens and stores of
/// chemicals or PE mats places of special fire hazard (3.1, Hazard), call points and a boiler room's heat detection (4.2.1.1, 3.1.8, Alarms).
/// Not done: BB 103's zones for groups other than 30 (its formulae not read); BB 100's property protection, sprinkler risk assessment and
/// arson measures; hot water at 43 °C at most at a primary school's washbasins (good practice); outdoor space (regulation 10).
/// </summary>
public static class Schools
{
    /// <summary>A pupil per so many, a classroom's class, a nursery playroom's places; the space a nursery place asks, m²; how near a toilet is near, mm.</summary>
    public const int Class = 30, NurseryPlaces = 26;

    public const double NurseryPlace = 2.3, Near = 10000;

    /// <summary>Whether the project is a school in England: its Building Type a school, academy, nursery or pupil referral unit - not under the US's codes.</summary>
    public static bool Is(BimDocument document)
    {
        if (document.ProjectInformation.ClearanceStandard.IsUs()) return false;
        var words = Toilets.WordsOf(document.ProjectInformation.BuildingType);
        return words.Overlaps(new[] { "school", "schools", "academy", "nursery", "preschool", "creche", "kindergarten" }) || words.Contains("pupil") && words.Contains("referral");
    }

    /// <summary>The ages it takes, by its Building Type's words; a primary's where they say none.</summary>
    public static SchoolPhase PhaseOf(BimDocument document)
    {
        var words = Toilets.WordsOf(document.ProjectInformation.BuildingType);
        bool Any(params string[] names) => names.Any(words.Contains);
        if (Any("all") && Any("through")) return SchoolPhase.AllThrough;
        if (Any("secondary", "high", "upper", "grammar", "comprehensive", "sixth")) return SchoolPhase.Secondary;
        if (Any("primary", "infant", "infants", "junior", "juniors", "first", "middle")) return SchoolPhase.Primary;
        if (Any("nursery", "preschool", "creche", "kindergarten")) return SchoolPhase.Nursery;
        return SchoolPhase.Primary;
    }

    private static bool Named(Room room, params string[] words) => words.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether a room is a classroom: a classroom or class base by name - not its store.</summary>
    public static bool Classroom(Room room) => Named(room, "classroom", "class base", "classbase") && !Named(room, "store", "cupboard");

    /// <summary>Whether a room is a nursery's playroom.</summary>
    public static bool Playroom(Room room) => Named(room, "playroom", "play room", "nursery room") && !Named(room, "store", "cupboard");

    /// <summary>Whether a room is where pupils are taught: a classroom, playroom, laboratory, studio, workshop or teaching room - its desks the pupils'.</summary>
    public static bool Teaching(Room room) =>
        Classroom(room) || Playroom(room) || Named(room, "teaching", "laboratory", "science", "studio", "workshop", "art room", "music", "drama", "seminar", "group room", "library", "hall")
        || Toilets.WordsOf(room.Name).Overlaps(new[] { "lab", "labs", "ict" });

    /// <summary>
    /// Whether a room is a place of special fire hazard Building Bulletin 100 adds for a school (3.1): a laboratory, a kitchen or a food technology
    /// room - its heat - or a store of fuel, chemicals, flammable substances or PE mats.
    /// </summary>
    public static bool Hazard(Room room) =>
        Named(room, "laboratory", "science", "kitchen", "food technology", "food room", "chemical", "flammable", "mat store", "pe store", "p.e. store")
        || Toilets.WordsOf(room.Name).Overlaps(new[] { "lab", "labs" });

    /// <summary>
    /// Building Bulletin 100's Table 2: a school room's floor space factor, m² a person, or its design capacity as a factor of its own - a
    /// classroom, lecture or study room its occupant count, or a class of 30 and its teacher - and what it is taken as; none for a room it does not list.
    /// </summary>
    public static (double Factor, string Said)? FloorSpace(BimDocument document, Room room)
    {
        if (Classroom(room) || Named(room, "lecture", "study", "seminar", "teaching", "group room"))
        {
            var people = room.OccupantCount > 0 ? room.OccupantCount : Class + 1;
            return (Math.Max(0.01, room.GetBoundary(document).Area / 1e6 / people), room.OccupantCount > 0 ? "a classroom at its design capacity" : $"a classroom at its design capacity, {Class} pupils and a teacher");
        }

        if (Named(room, "dining", "canteen")) return (0.9, "a school's dining room (Building Bulletin 100, Table 2)");
        if (Named(room, "sports hall")) return (5.0, "a sports hall not used for assembly or examinations (Building Bulletin 100, Table 2)");
        if (Named(room, "assembly", "multi-purpose", "multipurpose", "dual purpose", "hall")) return (0.45, "a school's assembly hall or dual purpose area (Building Bulletin 100, Table 2)");
        if (Named(room, "staff room", "staffroom", "common room")) return (1.0, "a staff common room (Building Bulletin 100, Table 2)");
        if (Named(room, "store")) return (30, "a store room (Building Bulletin 100, Table 2)");
        if (Named(room, "office")) return (6, "an office (Building Bulletin 100, Table 2)");
        return null;
    }

    /// <summary>Whether a room's toilets are for staff or visitors rather than pupils.</summary>
    public static bool Staff(Room room) => Named(room, "staff", "visitor", "adult", "teacher");

    /// <summary>The pupils the school takes: the project's Pupils where given, else 30 a classroom and 26 a nursery playroom - and how that was found.</summary>
    public static (int Pupils, string Said) PupilsOf(BimDocument document)
    {
        if (document.ProjectInformation.Pupils > 0) return (document.ProjectInformation.Pupils, $"{document.ProjectInformation.Pupils} pupils");
        var rooms = document.All<Room>().ToList();
        var classes = rooms.Count(Classroom);
        var playrooms = rooms.Count(Playroom);
        var pupils = classes * Class + playrooms * NurseryPlaces;
        return (pupils, $"{pupils} pupils - {Class} a classroom{(playrooms > 0 ? $", {NurseryPlaces} a nursery playroom" : string.Empty)}, the project's Pupils not being set");
    }

    /// <summary>The toilets and the washbasins the advice reckons adequate for so many pupils of a school's ages; no washbasins counted over 11.</summary>
    public static (int Toilets, int Washbasins) Needed(SchoolPhase phase, int pupils) => phase switch
    {
        _ when pupils <= 0 => (0, 0),
        SchoolPhase.Nursery => ((int)Math.Ceiling(pupils / 10.0), (int)Math.Ceiling(pupils / 10.0)),
        SchoolPhase.Secondary => ((int)Math.Ceiling(pupils / 20.0), 0),
        _ => ((int)Math.Ceiling(pupils / 20.0), (int)Math.Ceiling(pupils / 20.0))
    };

    private static bool Toilet(ComponentType type) => Bathrooms.IsWc(type) || type.Form == ComponentForm.Urinal;

    /// <summary>What the school's premises fall short of, as the regulations, the advice and BB 103 ask - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Is(document)) return Array.Empty<(Room, string)>();
        var rooms = document.All<Room>().Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3)
            .Select(entry => (entry.Room, Outline: (IReadOnlyList<Point2D>)entry.Boundary.Polygon, entry.Boundary.Area,
                Fittings: document.All<Component>().Where(piece => piece.LevelId == entry.Room.LevelId && Polygon2D.Contains(entry.Boundary.Polygon, piece.Location))
                    .Select(piece => document.FindType<ComponentType>(piece.TypeId)).OfType<ComponentType>().ToList()))
            .ToList();
        if (rooms.Count == 0) return Array.Empty<(Room, string)>();
        var found = new List<(Room, string)>();
        var phase = PhaseOf(document);
        var ages = phase switch { SchoolPhase.Nursery => "under 5", SchoolPhase.Secondary => "over 11", SchoolPhase.AllThrough => "4 to 18", _ => "4 to 11" };
        var pupilsToilets = rooms.Where(entry => entry.Fittings.Any(Toilet) && !Staff(entry.Room)).ToList();
        var first = rooms.OrderBy(entry => entry.Room.Number, NaturalOrder.Instance).ThenBy(entry => entry.Room.Name, NaturalOrder.Instance).First().Room;

        // Regulation 4(1) and the advice's numbers: toilets and washbasins for the pupils' sole use.
        var (pupils, said) = PupilsOf(document);
        var (toiletsAsked, basinsAsked) = Needed(phase, pupils);
        var toilets = pupilsToilets.Sum(entry => entry.Fittings.Count(Toilet));
        var basins = rooms.Where(entry => !Staff(entry.Room) && (entry.Fittings.Any(Toilet) || Named(entry.Room, "toilet", "wc", "washroom", "lavator")))
            .Sum(entry => entry.Fittings.Count(type => type.Form == ComponentForm.Basin));
        if (toilets < toiletsAsked || basins < basinsAsked)
            found.Add((pupilsToilets.FirstOrDefault().Room ?? first,
                $"{said}, aged {ages}, and {toilets} toilet{(toilets == 1 ? string.Empty : "s")} and {basins} washbasin{(basins == 1 ? string.Empty : "s")} for them - The School Premises (England) Regulations 2012 (4(1)) ask suitable toilet and washing facilities for the sole use of pupils, and the Department for Education's advice reckons {toiletsAsked} toilet{(toiletsAsked == 1 ? string.Empty : "s")}{(basinsAsked > 0 ? $" and {basinsAsked} washbasins" : string.Empty)} adequate: one {(phase == SchoolPhase.Nursery ? "and a washbasin for every 10 pupils under 5" : phase == SchoolPhase.Secondary ? "for every 20 pupils over 11" : "and a washbasin for every 20 pupils")}"));

        // 4(2): separate toilets for boys and girls aged 8 or over - a room of one, secured from the inside, for anyone.
        if (phase != SchoolPhase.Nursery)
        {
            var shared = pupilsToilets.Where(entry => entry.Fittings.Count(Toilet) > 1).ToList();
            foreach (var (room, _, _, fittings) in shared.Where(entry => Toilets.SexOf(entry.Room) == Toilets.Sex.None))
                found.Add((room, $"{fittings.Count(Toilet)} toilets in a room named for neither boys nor girls - The School Premises (England) Regulations 2012 (4(2)) ask separate toilet facilities for boys and girls aged 8 or over, unless the toilet is in a room secured from the inside for one pupil at a time"));
            var sexes = shared.Select(entry => Toilets.SexOf(entry.Room)).Where(sex => sex != Toilets.Sex.None).Distinct().ToList();
            if (sexes.Count == 1)
                found.Add((shared.First(entry => Toilets.SexOf(entry.Room) == sexes[0]).Room,
                    $"the pupils' toilets are named for {(sexes[0] == Toilets.Sex.Male ? "boys" : "girls")} only - The School Premises (England) Regulations 2012 (4(2)) ask separate toilet facilities for boys and girls aged 8 or over: name a room for the {(sexes[0] == Toilets.Sex.Male ? "girls" : "boys")}, or give single rooms secured from the inside"));
        }

        // 4(4): changing accommodation and showers for pupils aged 11 or over who do physical education.
        if (phase is SchoolPhase.Secondary or SchoolPhase.AllThrough)
        {
            var changing = rooms.Where(entry => Named(entry.Room, "changing")).ToList();
            bool Showered((Room Room, IReadOnlyList<Point2D> Outline, double Area, List<ComponentType> Fittings) entry) =>
                entry.Fittings.Any(type => type.Form == ComponentForm.Shower)
                || Beside(document, entry.Room).Any(other => rooms.Any(each => each.Room == other && each.Fittings.Any(type => type.Form == ComponentForm.Shower)));
            if (!changing.Any(Showered))
                found.Add((changing.FirstOrDefault().Room ?? rooms.FirstOrDefault(entry => Named(entry.Room, "sports", "gym", "hall")).Room ?? first,
                    changing.Count == 0
                        ? "no changing room in the school - The School Premises (England) Regulations 2012 (4(4)) ask suitable changing accommodation and showers for pupils aged 11 or over who receive physical education"
                        : "no shower in the changing room or a room its door opens into - The School Premises (England) Regulations 2012 (4(4)) ask showers as well as changing accommodation for pupils aged 11 or over who receive physical education"));
        }

        // 5(1): medical accommodation - a washing facility in it, a toilet near.
        var medical = rooms.Where(entry => Named(entry.Room, "medical", "first aid", "first-aid", "sick", "nurse", "therapy")).ToList();
        if (medical.Count == 0)
            found.Add((first, "no medical room - The School Premises (England) Regulations 2012 (5(1)) ask suitable accommodation for the medical examination and treatment of pupils and the short-term care of the sick and injured: name a room medical, first aid or sick bay"));
        foreach (var (room, outline, _, fittings) in medical)
        {
            if (!fittings.Any(type => type.Form is ComponentForm.Basin or ComponentForm.Sink))
                found.Add((room, "no washbasin in it - The School Premises (England) Regulations 2012 (5(1)(b)) ask the accommodation for the short-term care of sick and injured pupils to include a washing facility"));
            var near = fittings.Any(Toilet) || Beside(document, room).Any(other => rooms.Any(entry => entry.Room == other && entry.Fittings.Any(Toilet)))
                       || rooms.Any(entry => entry.Room.LevelId == room.LevelId && entry.Fittings.Any(Toilet) && Apart(outline, entry.Outline) <= Near + 0.5);
            if (!near)
                found.Add((room, $"no toilet in it, through its door or within {Near / 1000:0} m of it on its storey - The School Premises (England) Regulations 2012 (5(1)(b)) ask the accommodation for sick and injured pupils to be near to a toilet facility"));
        }

        // BB 103: a classroom for a class of 30; the EYFS's 2.3 m² a nursery place.
        foreach (var (room, _, area, _) in rooms)
        {
            var m2 = area / 1e6;
            if (Classroom(room) && (room.OccupantCount <= 0 || room.OccupantCount == Class) && m2 < 55 - 0.05)
                found.Add((room, m2 < 50 - 0.05
                    ? $"{m2:0.0} m² for a class of {Class} - Building Bulletin 103 recommends 55 to 62 m² (zone C), 50 to 55 only as a semi-open classbase onto a shared teaching area (zone B): smaller is restrictive, not recommended for a new building"
                    : $"{m2:0.0} m² for a class of {Class} - Building Bulletin 103 recommends 55 to 62 m² for a classroom (zone C); 50 to 55 is a semi-open classbase's (zone B), restrictive unless it opens onto a shared teaching area"));
            if (Playroom(room) && EarlyYears.AgeOf(room) is not (EarlyAge.UnderTwo or EarlyAge.Two))
            {
                var places = room.OccupantCount > 0 ? room.OccupantCount : NurseryPlaces;
                if (m2 < NurseryPlace * places - 0.05)
                    found.Add((room, $"{m2:0.0} m² for {places} places - the Early Years Foundation Stage's statutory framework, as Building Bulletin 103 gives it, asks {NurseryPlace} m² a place for 3 and 4 year olds: {NurseryPlace * places:0.0} m²{(room.OccupantCount > 0 ? string.Empty : $" ({NurseryPlaces} places taken, its occupant count not set)")}"));
            }
        }

        return found;
    }

    /// <summary>How far apart two rooms' outlines are, mm: none where they touch or overlap.</summary>
    private static double Apart(IReadOnlyList<Point2D> one, IReadOnlyList<Point2D> other) =>
        one.Any(point => Polygon2D.Contains(other, point)) || other.Any(point => Polygon2D.Contains(one, point)) ? 0
            : Math.Min(one.Min(point => Edge(other, point)), other.Min(point => Edge(one, point)));

    private static double Edge(IReadOnlyList<Point2D> outline, Point2D point) =>
        Enumerable.Range(0, outline.Count).Min(i => Line2D.DistanceFromSegment(point, outline[i], outline[(i + 1) % outline.Count]));

    /// <summary>The rooms a room's doors open into.</summary>
    private static IEnumerable<Room> Beside(BimDocument document, Room room) =>
        document.All<Door>()
            .Select(door => Doors.RoomsBeside(document, door))
            .Where(pair => pair.Swing == room || pair.Other == room)
            .Select(pair => pair.Swing == room ? pair.Other : pair.Swing)
            .OfType<Room>()
            .Where(other => other != room);
}
