using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A hospital's fire safety by Health Technical Memorandum 05-02 (Firecode, 2015) - the Department of Health's guidance Approved Document B
/// Volume 2 (0.10) asks a health care building to follow (round 199). It is a building with in-patients - a hospital, a hospice, an infirmary -
/// purpose group 2(a), its patients dependent, so evacuated progressively, horizontally, before ever by stair (2.3, 2.6, 2.7).
///
/// Its rooms read by their names: patient-access areas (Appendix A) - wards, bays, bedrooms, consulting, treatment and examination rooms,
/// theatres, imaging, day rooms, waiting areas and the like; of them, the very high dependency ones (2.19, 2.24) - operating theatres, intensive,
/// high dependency and coronary care - and the in-patient accommodation (3.30a). Table 1's fire hazard departments - a main boilerhouse, a car
/// park, central staff change, shops and cafes, a flammable store, the laundry, a local medical gas store, the main switchgear, the main kitchens
/// and stores, medical records, pathology, pharmaceutical manufacturing, refuse, sterile services and works - and Table 6's fire hazard rooms -
/// chemical, clothes, linen and other stores, cleaners' and disposal rooms, hub rooms, lift motor rooms, staff changing and locker rooms,
/// relatives' overnight stay and staff on-call rooms, ward kitchens.
///
/// A storey's compartments are its rooms joined where no compartment wall stands between - one of 60 minutes or more, or typed separating, as
/// Table B1 has a compartment wall 60, or 30 on a single storey or with sprinklers (5.12), when it is to be typed separating to be told from a
/// sub-compartment wall; its sub-compartments, the rooms joined where no wall of 30 minutes or more stands between, nor a door of less than 30
/// in one (3.26), a room whose doors lead into one part alone - a ward off its corridor, a fire hazard room in its 30 minute enclosure (5.42) -
/// part of that one; each wall's rooms found all along it, not at its middle alone. Every storey with patient-access areas: up to 12 m up and under 1000 m², two compartments at
/// least and 30 patients at most, counted by the beds drawn (3.8); up to 12 m and 1000 m² or more, three (3.11); over 12 m, four, each 500 m² at
/// least, 350 with sprinklers (3.13, 3.14); no more than 20 beds in a compartment (3.9); none over 2000 m², 3000 on a single storey (5.11);
/// patient-access areas apart from Table 1's departments (2.62); a compartment over 750 m², 1000 an out-patient one, or with more than 30 beds,
/// divided into sub-compartments (3.25); each compartment with two exits at least, into two others or into one and to a stair or final exit
/// (3.16, 3.20, Figure 2); each sub-compartment two exits into adjoining compartments or sub-compartments, a stair or final exit
/// (3.27); no patient-access area below the ground, escape from it being up (2.13); the stairs Table 2 asks by the beds on an upper storey, two at
/// least (3.44, 3.45), each 1100 clear for a patient carried down on a mattress (3.53, Table 3). Walls and doors: a Table 1 department beside a
/// patient-access area 60 minutes, imperforate with automatic suppression where it says so, never beside a very high dependency one where it
/// says not; a Table 6 room enclosed in 30 minutes, its door too, unless the building has sprinklers (5.42, 5.43); a door in a compartment wall
/// as the wall (5.16, 5.17a), in a sub-compartment wall 30 (5.22). Elements of structure by Table 5. The walk on each storey (`HorizontalEscape`):
/// to the nearest exit into an adjoining sub-compartment or compartment, or a stair or final exit, 30 m (3.35), 15 m of it one way in in-patient
/// accommodation, 18 elsewhere (3.30); and to two adjoining compartments, or one and a stair or final exit, 60 m (3.34).
///
/// Round 200: a hospital street (2.15, 3.37) - a room named so - a compartment of its own holding no accommodation but sanitary (a, f), 3000
/// clear (b), in three sub-compartments at least, each 30 m long at most (c); at the ground two final exits at least, one at each of its ends,
/// 180 m apart at most along it, a compartment's exit 90 m at most from one (d), a stair's 60 m (3.39); above the ground two stairs at least, in
/// separate sub-compartments, 60 m apart at most, 15 m one way at most, a compartment's exit 30 m at most from one (e, 3.40); a department's
/// entrance not in the street sub-compartment of a stair's or lift's (3.38a); the stairs in the street (3.45). Escape lifts: a storey above the
/// ground with very high dependency or bariatric patients two at least, in separate sub-compartments, each car 1800 by 2700 (3.49, 3.50, Figure
/// 9). Protected lobbies into stairs and lifts but from a hospital street (5.34); into an intensive care department's compartment (3.65), which is
/// two sub-compartments at least (3.66). Linings by Firecode's Table 4 (in `Combustibility`). A health centre, clinic or surgery: a minor
/// procedure room off the ground with a place of relative safety - another sub-compartment, or a stair enclosed in 30 minutes (2.33 to 2.35).
///
/// Not done: a street's third sub-compartment holding the largest compartment's patients (3.40); escape lifts' lobbies (Figure 9); the stair
/// landings of Table 3 and Figure 10; plant rooms' travel (3.84); dampers (Table 7); a health centre's refuge size and alarm (2.35, 2.36);
/// in-patient mental health units' own rules (2.52 to 2.59); patients' dependency other than by their rooms' names; Table 1 departments over or
/// under a patient-access area (2.61); fire-fighting access to a hospital street (7.18 to 7.20).
/// </summary>
public static class Hospitals
{
    /// <summary>A compartment wall as it is taken, minutes; a sub-compartment's and a fire hazard room's (3.26, 5.42).</summary>
    public const int CompartmentMinutes = 60, SubMinutes = 30;

    /// <summary>The most patients on a storey under 1000 m² (3.8a), beds in a compartment (3.9), patients in one undivided (3.25b, c).</summary>
    public const int StoreyPatients = 30, CompartmentBeds = 20, Undivided = 30;

    /// <summary>The walk to the next sub-compartment, compartment, stair or final exit (3.35), and to two compartments (3.34), mm.</summary>
    public const double SubTravel = 30000, CompartmentTravel = 60000;

    /// <summary>A stair's least clear width for a patient carried down on a mattress (3.53, Table 3), mm.</summary>
    public const double MattressStair = 1100;

    /// <summary>
    /// A hospital street's least clear width (3.37b) and longest sub-compartment (c); at the ground, the most walk between final exits (d ii),
    /// from a compartment's exit to one (d iii), from a stair's (3.39); above it, between stairs (e i), one way (e ii), from a compartment's exit to
    /// a stair (e iii), mm.
    /// </summary>
    public const double StreetWidth = 3000, StreetPart = 30000, BetweenFinalExits = 180000, ToFinalExit = 90000, StairToFinalExit = 60000,
        BetweenStairs = 60000, StreetOneWay = 15000, ToStair = 30000;

    /// <summary>An escape lift's least car, to take a patient's bed, its equipment and attendants (3.50, Figure 9), mm.</summary>
    public const double EscapeCarWidth = 1800, EscapeCarDepth = 2700;

    private static bool Named(Room room, params string[] words) => HealthNames.Named(room, words);

    private static bool Word(Room room, params string[] words) => HealthNames.Word(room, words);

    /// <summary>Whether the building is a hospital Firecode is for: one with in-patients - a hospital, a hospice, an infirmary, a sanatorium.</summary>
    public static bool Is(BimDocument document) =>
        !document.ProjectInformation.ClearanceStandard.IsUs()
        && Toilets.WordsOf(document.ProjectInformation.BuildingType ?? string.Empty).Overlaps(new[] { "hospital", "hospitals", "hospice", "infirmary", "sanatorium" });

    /// <summary>Whether a hospital is held to Firecode here: a building other than a dwelling, in England.</summary>
    public static bool Applies(BimDocument document) => Is(document) && HorizontalEscape.Applies(document);

    // --- Its rooms -------------------------------------------------------------------------------

    /// <summary>How a Table 1 department may stand beside a patient-access area.</summary>
    public enum Separation
    {
        /// <summary>"60": beside it, 60 minutes between.</summary>
        Sixty,

        /// <summary>"60+ auto suppression": better apart; beside it, 60 minutes imperforate and automatic suppression in the department.</summary>
        Suppressed,

        /// <summary>"60+ ventilation": a local medical gas store.</summary>
        Ventilated,

        /// <summary>"Not allowed": not beside a very high dependency department.</summary>
        NotAllowed
    }

    /// <summary>Table 1's fire hazard departments: what each is, the words that name it, and how it may stand beside a patient-access area of normal and of very high dependency.</summary>
    private static readonly (string Row, string[] Words, Separation Normal, Separation High)[] Departments =
    {
        ("main boilerhouse", new[] { "boilerhouse", "boiler house", "energy centre", "energy center" }, Separation.Suppressed, Separation.NotAllowed),
        ("car park", new[] { "car park", "parking" }, Separation.Suppressed, Separation.NotAllowed),
        ("central staff change", new[] { "central staff chang", "central changing", "staff change" }, Separation.Sixty, Separation.Suppressed),
        ("commercial enterprise", new[] { "shop", "retail", "cafe", "café", "restaurant", "coffee" }, Separation.Suppressed, Separation.NotAllowed),
        ("flammable store", new[] { "flammable" }, Separation.Suppressed, Separation.NotAllowed),
        ("laundry", new[] { "laundry" }, Separation.Suppressed, Separation.NotAllowed),
        ("local medical gas store", new[] { "medical gas", "gas store", "cylinder store", "oxygen store" }, Separation.Ventilated, Separation.NotAllowed),
        ("main electrical switchgear room", new[] { "switchgear", "main switch", "hv switch", "lv switch", "substation", "transformer", "battery room" }, Separation.Suppressed, Separation.NotAllowed),
        ("main kitchen", new[] { "main kitchen", "central kitchen", "production kitchen" }, Separation.Suppressed, Separation.NotAllowed),
        ("main store", new[] { "main store", "central store", "stores department" }, Separation.Suppressed, Separation.NotAllowed),
        ("medical records department", new[] { "medical records", "health records" }, Separation.Sixty, Separation.Suppressed),
        ("pathology department", new[] { "pathology", "laborator" }, Separation.Sixty, Separation.Suppressed),
        ("pharmaceutical manufacturing unit", new[] { "pharmaceutical", "aseptic", "pharmacy manufactur" }, Separation.Sixty, Separation.Suppressed),
        ("refuse collection or incineration area", new[] { "refuse", "incinerat", "waste" }, Separation.Suppressed, Separation.NotAllowed),
        ("sterile services department", new[] { "sterile services", "hsdu", "decontamination" }, Separation.Sixty, Separation.Suppressed),
        ("works department", new[] { "works department", "estates workshop", "workshop", "works" }, Separation.Suppressed, Separation.NotAllowed),
    };

    /// <summary>The Table 1 fire hazard department a room is part of, by its name: its row, and how it may stand beside a patient-access area; null for none.</summary>
    public static (string Row, Separation Normal, Separation High)? Department(Room room) =>
        Departments.Where(row => Named(room, row.Words)).Select(row => ((string, Separation, Separation)?)(row.Row, row.Normal, row.High)).FirstOrDefault();

    /// <summary>
    /// Table 6's fire hazard rooms, by name: chemical, clothes, linen and other stores, cleaners' and disposal rooms, hub rooms, lift motor rooms,
    /// staff changing and locker rooms, relatives' overnight stay rooms, staff on-call rooms, ward kitchens - a Table 1 department not one.
    /// </summary>
    public static bool HazardRoom(Room room) =>
        Department(room) is null
        && (Named(room, "store", "cleaner", "disposal", "sluice", "hub room", "comms room", "lift motor", "motor room", "changing", "locker", "relatives", "overnight stay", "on-call", "on call", "kitchen", "pantry", "linen")
            || Word(room, "dsr"));

    /// <summary>A very high dependency area (2.19, 2.24): an operating theatre and its anaesthetic room, intensive, high dependency, coronary or critical care.</summary>
    public static bool VeryHighDependency(Room room) =>
        !HazardRoom(room) && Department(room) is null && !HealthNames.Support(room)
        && (Named(room, "theatre", "operating", "anaesthetic", "intensive care", "critical care", "high dependency", "coronary care", "neonatal intensive") || Word(room, "icu", "itu", "hdu", "ccu", "nicu", "picu"));

    /// <summary>In-patient accommodation (3.30a): a ward, a bay, a bedroom, a single or side room, an isolation room - and intensive care's beds.</summary>
    public static bool InPatient(Room room) =>
        !HazardRoom(room) && Department(room) is null && !HealthNames.Support(room) && !HealthNames.Recovery(room)
        && (HealthNames.Ward(room) || HealthNames.BedBay(room) || Named(room, "bedroom", "patient room", "single room", "side room", "isolation", "intensive care", "critical care", "high dependency")
            || Word(room, "icu", "itu", "hdu", "ccu"));

    /// <summary>
    /// A patient-access area (Appendix A): a room patients have reasonable access to - in-patient accommodation, a very high dependency area, a
    /// consulting, examination, treatment or procedure room, imaging, a day room, a waiting area, a clinic and the like.
    /// </summary>
    public static bool PatientAccess(Room room) =>
        InPatient(room) || VeryHighDependency(room)
        || !HazardRoom(room) && Department(room) is null && !HealthNames.Support(room)
           && (Named(room, "patient", "day room", "dayroom", "consult", "examination", "treatment", "procedure", "recovery", "x-ray", "xray", "imaging", "scan", "radiology", "ultrasound",
                   "outpatient", "out-patient", "clinic", "dialysis", "delivery", "labour", "birthing", "maternity", "waiting", "assessment", "resus", "emergency", "minor injur", "therapy",
                   "physio", "endoscopy", "chemotherapy", "infusion", "dental", "fracture", "plaster room", "triage")
               || Word(room, "mri", "ct", "a&e"));

    /// <summary>An out-patient department's room (3.25 note): a clinic, a consulting or examination room, an out-patient waiting area.</summary>
    public static bool Outpatient(Room room) => Named(room, "outpatient", "out-patient", "clinic", "consult", "examination");

    /// <summary>A hospital street (2.15): a compartment of its own joining final exits, stairs and departments.</summary>
    public static bool Street(Room room) => Named(room, "hospital street");

    /// <summary>The rooms the model's stairs rise through, kept while the model does not change.</summary>
    private static HashSet<Room> StairRooms(BimDocument document) =>
        ModelCache.Of(document) is { } cache ? cache.Keep("hospitals: stair rooms", document, null, null, () => Doors.StairRooms(document)) : Doors.StairRooms(document);

    private static bool Shaftlike(BimDocument document, Room room) => !Lobby(room) && (StairRooms(document).Contains(room) || Named(room, "stair", "lift", "shaft", "riser", "duct"));

    /// <summary>A stair or a lift - a protected shaft entered through a protected lobby (5.34) - not its lobby.</summary>
    private static bool Entered(BimDocument document, Room room) => !Lobby(room) && (StairRooms(document).Contains(room) || Named(room, "stair", "lift", "elevator"));

    private static bool StairLike(BimDocument document, Room room) => !Lobby(room) && (StairRooms(document).Contains(room) || Named(room, "stair"));

    /// <summary>A protected lobby, by its name (5.34, 3.65).</summary>
    public static bool Lobby(Room room) => Named(room, "lobby", "airlock");

    /// <summary>Sanitary accommodation, the only accommodation a hospital street holds (3.37f).</summary>
    private static bool Sanitary(Room room) => Named(room, "toilet", "lavatory", "washroom", "sanitary", "changing places") || Word(room, "wc", "wcs");

    /// <summary>A department providing intensive care (3.63): intensive or critical care, an ICU or ITU.</summary>
    public static bool IntensiveCare(Room room) =>
        !HazardRoom(room) && Department(room) is null && (Named(room, "intensive care", "critical care", "intensive therapy") || Word(room, "icu", "itu", "nicu", "picu"));

    /// <summary>A bariatric patients' area, which wants escape lifts on an upper storey like a very high dependency one (3.49).</summary>
    public static bool Bariatric(Room room) => !HazardRoom(room) && Department(room) is null && Named(room, "bariatric");

    /// <summary>
    /// Whether the building is a health centre, a clinic or a surgery - healthcare premises without in-patients, purpose group 5, which may
    /// carry out minor procedures under a local anaesthetic (2.33) - and not a hospital.
    /// </summary>
    public static bool HealthCentre(BimDocument document) =>
        !document.ProjectInformation.ClearanceStandard.IsUs() && !Is(document)
        && HealthNames.Has(document.ProjectInformation.BuildingType ?? string.Empty, "health centre", "health center", "clinic", "surgery", "medical centre", "medical center",
            "polyclinic", "walk-in centre", "treatment centre")
        && HealthNames.ForPeople(document.ProjectInformation.BuildingType ?? string.Empty);

    /// <summary>A room for minor invasive procedures under a local anaesthetic, or for recovery from them (2.33): a minor procedure, treatment or recovery room.</summary>
    public static bool MinorProcedure(Room room) => Named(room, "procedure", "treatment room", "minor op", "minor surgery", "recovery", "endoscopy");

    /// <summary>Whether a wall type is a compartment wall, as it is taken: 60 minutes or more, or typed separating.</summary>
    public static bool Compartment(WallType type) => type.Separating || Doors.FireMinutes(type.FireRating) >= CompartmentMinutes;

    /// <summary>Whether a wall type divides sub-compartments: 30 minutes or more, or typed separating (3.26).</summary>
    public static bool Sub(WallType type) => type.Separating || Doors.FireMinutes(type.FireRating) >= SubMinutes;

    /// <summary>
    /// A storey's rooms joined where no wall of the kind stands between them, through room separators too - and, for sub-compartments, through a
    /// door of less than 30 minutes, which leaves its wall no barrier; a part with no circulation space in it whose doors lead into one other part
    /// alone, not outside nor into a stair, is a room off that part, not a part of its own - kept while the model does not change.
    /// </summary>
    private static IReadOnlyList<List<Room>> Joined(BimDocument document, Guid level, Func<WallType, bool> divides, bool sub, string key)
    {
        IReadOnlyList<List<Room>> Work()
        {
            var rooms = document.All<Room>().Where(room => room.LevelId == level && !MixedUse.Home(document, room) && room.GetBoundary(document) is { IsEnclosed: true } boundary && boundary.Polygon.Count >= 3).ToList();
            var parent = rooms.ToDictionary(room => room, room => room);
            Room Find(Room room)
            {
                while (parent[room] != room) room = parent[room] = parent[parent[room]];
                return room;
            }

            void Join(Room? a, Room? b)
            {
                if (a is not null && b is not null && a != b && parent.ContainsKey(a) && parent.ContainsKey(b)) parent[Find(a)] = Find(b);
            }

            foreach (var wall in document.Walls.Where(wall => wall.LevelId == level))
                if (document.GetWallType(wall) is { } type && type.Function != WallFunction.Exterior && !document.IsCurtainWall(wall) && !divides(type))
                    foreach (var (one, other, _) in WallRules.Pairs(document, wall, type))
                        Join(one, other);

            foreach (var line in document.All<RoomSeparator>().Where(line => line.LevelId == level && line.Length > 1))
            {
                var middle = line.Start.MidpointTo(line.End);
                var across = (line.End - line.Start).NormalisedOrDefault(Vector2D.UnitX).PerpendicularLeft();
                Join(RoomsOf.Containing(document, level, middle + across * 150), RoomsOf.Containing(document, level, middle - across * 150));
            }

            var doors = document.All<Door>().Where(door => document.Find<Wall>(door.HostWallId)?.LevelId == level).Select(door => (Door: door, Sides: Doors.RoomsBeside(document, door))).ToList();
            if (sub)
            {
                foreach (var (door, (a, b)) in doors)
                    if (document.FindType<DoorType>(door.TypeId) is not { } type || Doors.FireMinutes(type.FireRating) < SubMinutes) Join(a, b);

                // A part with no circulation space in it, its doors into one other part alone: a room off it.
                for (var pass = 0; pass < 8; pass++)
                {
                    var merged = false;
                    foreach (var part in rooms.GroupBy(Find).Select(group => group.ToList()).ToList())
                    {
                        if (part.Any(room => FireSeparation.Circulation(room) || Street(room) || Shaftlike(document, room))) continue;
                        var root = Find(part[0]);
                        var others = new HashSet<Room>();
                        var outward = false;
                        foreach (var (door, (a, b)) in doors)
                        {
                            var (mine, theirs) = a is not null && parent.ContainsKey(a) && Find(a) == root ? (a, b) : b is not null && parent.ContainsKey(b) && Find(b) == root ? (b, a) : (null, null);
                            if (mine is null || theirs is not null && parent.ContainsKey(theirs) && Find(theirs) == root) continue;

                            // Through a compartment wall it is no room off the part beyond, but a part of its own compartment.
                            var across = document.Find<Wall>(door.HostWallId) is { } host && document.GetWallType(host) is { } hostType && Compartment(hostType);
                            if (theirs is null || !parent.ContainsKey(theirs) || Shaftlike(document, theirs) || across) outward = true;
                            else others.Add(Find(theirs));
                        }

                        if (outward || others.Count != 1) continue;
                        Join(part[0], others.First());
                        merged = true;
                    }

                    if (!merged) break;
                }
            }

            // An enclosure is no compartment of its own: a stair, a lift, a riser, a protected lobby, a fire hazard room or Table 1 department alone.
            return rooms.GroupBy(Find).Select(group => group.ToList())
                .Where(group => !group.All(room => Shaftlike(document, room) || Lobby(room) || HazardRoom(room) || Department(room) is not null && !Street(room))).ToList();
        }

        return ModelCache.Of(document) is { } cache ? cache.Keep(key, document, level, null, Work) : Work();
    }

    /// <summary>A storey's compartments: its rooms joined where no compartment wall stands between them, an enclosure alone not one.</summary>
    public static IReadOnlyList<List<Room>> Compartments(BimDocument document, Guid level) => Joined(document, level, Compartment, false, "hospitals: compartments");

    /// <summary>
    /// A storey's sub-compartments: its rooms joined where no wall of 30 minutes or more stands between them, or a door of less than 30 in it - a
    /// room off a part, by its one door, part of it - an enclosure alone not one.
    /// </summary>
    public static IReadOnlyList<List<Room>> SubCompartments(BimDocument document, Guid level) => Joined(document, level, Sub, true, "hospitals: sub-compartments");

    /// <summary>The beds in some rooms: those drawn in in-patient accommodation.</summary>
    public static int Beds(BimDocument document, IEnumerable<Room> rooms) => rooms.Where(InPatient).Sum(room => CareHomes.BedsIn(document, room));

    private static double AreaOf(BimDocument document, IEnumerable<Room> rooms) => rooms.Sum(room => room.GetBoundary(document).Area) / 1e6;

    private static Room First(IEnumerable<Room> rooms) => rooms.OrderBy(room => room.Number, NaturalOrder.Instance).ThenBy(room => room.Name, StringComparer.Ordinal).First();

    private static string Names(IReadOnlyCollection<Room> rooms)
    {
        var named = rooms.OrderBy(room => room.Number, NaturalOrder.Instance).ThenBy(room => room.Name, StringComparer.Ordinal).Select(room => $"{room.Name} {room.Number}".Trim()).ToList();
        return named.Count <= 3 ? string.Join(", ", named) : $"{string.Join(", ", named.Take(3))} and {named.Count - 3} more";
    }

    // --- The building -----------------------------------------------------------------------------

    /// <summary>
    /// Table 5's period for a hospital's elements of structure: a single storey 30; storeys up to 12 m up 60, 30 with sprinklers; over 12 m 90, 60
    /// with them; over 30 m not allowed without sprinklers - taken as 120 - and 90 with them.
    /// </summary>
    public static FirePeriod Period(int storeys, double topFloor, bool sprinklered)
    {
        const string table = "Health Technical Memorandum 05-02 Table 5";
        var height = $"{storeys} storey{(storeys == 1 ? "" : "s")}, its top floor {topFloor:0.0} m up";
        if (topFloor > 30 + 1e-9 && !sprinklered)
            return new FirePeriod(120, $"120 minutes: a healthcare building of {height} - over 30 m it is not allowed without sprinklers throughout, {table}");
        var minutes = storeys <= 1 ? 30 : topFloor <= 12 + 1e-9 ? sprinklered ? 30 : 60 : topFloor <= 30 + 1e-9 ? sprinklered ? 60 : 90 : 90;
        return new FirePeriod(minutes, $"{minutes} minutes: a healthcare building of {height}{(sprinklered ? ", with sprinklers" : string.Empty)}, {table}");
    }

    /// <summary>Table 5's period for a hospital's basement storey by its depth, m: 60 to 10 m deep, sprinklered or not; deeper 90, 60 with sprinklers.</summary>
    public static int BasementPeriod(double depth, bool sprinklered) => depth > 10 ? sprinklered ? 60 : 90 : 60;

    /// <summary>The compartment walls' period 5.12 asks: 30 minutes on a single storey or with sprinklers, 60 otherwise.</summary>
    public static int CompartmentPeriod(BimDocument document) => document.ProjectInformation.Sprinklered || FireDesign.HeightOf(document).Storeys <= 1 ? 30 : 60;

    /// <summary>The stairs Table 2 asks by the beds on an upper storey: 2 to 100, 3 to 200, 4 to 300, 5 to 400 - and one more each 100 beyond, taken so.</summary>
    public static int StairsFor(int beds) => beds <= 100 ? 2 : 1 + (int)Math.Ceiling(beds / 100.0);

    // --- What it falls short of --------------------------------------------------------------------

    /// <summary>
    /// What a hospital's storeys fall short of, each said on a room: their compartments' number, size and beds (3.8 to 3.14, 5.11), patient-access
    /// areas apart from Table 1's departments (2.62), sub-compartments (3.25, 3.27), exits between compartments (3.20, Figure 2), patients below the
    /// ground (2.13), and the stairs (3.44, 3.45, 3.53).
    /// </summary>
    public static IEnumerable<EscapeProblem> Problems(BimDocument document)
    {
        foreach (var problem in HealthCentreProblems(document)) yield return problem;
        if (!Applies(document)) yield break;
        var ground = Escape.Ground(document);
        var sprinklered = document.ProjectInformation.Sprinklered;
        var single = FireDesign.HeightOf(document).Storeys <= 1;
        var stairs = VerticalEscape.Stairs(document);
        const string htm = "Health Technical Memorandum 05-02";
        var upperStoreys = 0;
        var withPatients = new HashSet<Guid>();
        var widest = 0;

        foreach (var level in document.Levels.OrderBy(level => level.Elevation))
        {
            var compartments = Compartments(document, level.Id);
            var up = level.Elevation - ground;
            foreach (var problem in StreetProblems(document, level, up, compartments)) yield return problem;
            var rooms = compartments.SelectMany(group => group).ToList();
            var patients = rooms.Where(PatientAccess).ToList();
            if (patients.Count == 0) continue;
            var name = level.Name;

            // No patient-access area on a storey whose escape is up a stair to a final exit (2.13).
            if (up < -100)
            {
                yield return new EscapeProblem(First(patients), $"the {name} is below the ground and patients have access to it - {Names(patients)} - {htm} (2.13), which Approved Document B (0.10) has a hospital follow, asks no patient-access area on a storey whose escape goes up a stair to a final exit");
                continue;
            }

            if (up > 100)
            {
                upperStoreys++;
                widest = Math.Max(widest, Beds(document, rooms));
                foreach (var problem in EscapeLifts(document, level, up, rooms)) yield return problem;
            }

            // The storey's compartments: those that can take patients in - with a patient-access area, a circulation space or a hospital street.
            var refuges = compartments.Where(group => group.Any(room => PatientAccess(room) || Street(room))
                                                       || group.Any(FireSeparation.Circulation) && !group.Any(room => Department(room) is not null)).ToList();
            if (patients.Count > 0) withPatients.Add(level.Id);
            var area = AreaOf(document, document.All<Room>().Where(room => room.LevelId == level.Id && !MixedUse.Home(document, room) && room.GetBoundary(document) is { IsEnclosed: true }));
            var beds = Beds(document, rooms);
            var subs = SubCompartments(document, level.Id);
            if (up <= 12000 + 0.5)
            {
                var wanted = area < 1000 ? 2 : 3;
                if (refuges.Count < wanted)
                    yield return new EscapeProblem(First(patients), $"the {name} is {area:0} m² with patient-access areas and {(refuges.Count == 1 ? "one compartment" : $"{refuges.Count} compartments")} - {htm} ({(wanted == 2 ? "3.8b" : "3.11")}, Figure 2) asks a storey up to 12 m up of {(wanted == 2 ? "less than 1000 m² two compartments at least" : "1000 m² or more three compartments at least, one of them may be a hospital street")}, for progressive horizontal evacuation: divide it by compartment walls of {CompartmentPeriod(document)} minutes - taken as those of 60 or more, or typed separating");
                if (area < 1000 && beds > StoreyPatients)
                    yield return new EscapeProblem(First(patients), $"the {name} is under 1000 m² and holds {beds} patients' beds - {htm} (3.8a) allows 30 patients at most on such a storey");
            }
            else
            {
                var least = sprinklered ? 350 : 500;
                if (refuges.Count < 4)
                    yield return new EscapeProblem(First(patients), $"the {name} is {up / 1000:0.0} m up with patient-access areas and {(refuges.Count == 1 ? "one compartment" : $"{refuges.Count} compartments")} - {htm} (3.13, Figure 2) asks a storey more than 12 m up four compartments at least, for progressive horizontal evacuation");
                foreach (var small in refuges.Where(group => !group.Any(Street) && AreaOf(document, group) < least - 0.5))
                    yield return new EscapeProblem(First(small), $"its compartment on the {name} - {Names(small)} - is {AreaOf(document, small):0} m² - {htm} ({(sprinklered ? "3.14" : "3.13")}) asks each compartment of a storey more than 12 m up {least} m² at least{(sprinklered ? ", with sprinklers" : string.Empty)}, a hospital street excepted, to take in the next one's patients");
            }

            var compartmentOf = new Dictionary<Room, int>();
            for (var i = 0; i < compartments.Count; i++)
                foreach (var room in compartments[i]) compartmentOf[room] = i;
            var doors = document.All<Door>().Where(door => document.Find<Wall>(door.HostWallId)?.LevelId == level.Id)
                .Select(door => (Door: door, Sides: Doors.RoomsBeside(document, door))).ToList();
            var largest = single ? 3000 : 2000;
            foreach (var compartment in compartments)
            {
                var size = AreaOf(document, compartment);
                if (size > largest + 0.5)
                    yield return new EscapeProblem(First(compartment), $"its compartment on the {name} - {Names(compartment)} - is {size:0} m² - {htm} (5.11) allows {largest} m² at most in {(single ? "a single storey" : "a multi-storey")} healthcare building");
                var inside = compartment.Where(PatientAccess).ToList();
                if (inside.Count == 0) continue;
                var sleeping = Beds(document, compartment);
                if (sleeping > CompartmentBeds)
                    yield return new EscapeProblem(First(compartment.Where(InPatient)), $"its compartment on the {name} - {Names(compartment.Where(InPatient).ToList())} - holds {sleeping} beds - {htm} (3.9) allows 20 at most in a compartment with sleeping accommodation");

                // Patient-access areas in compartments of their own, apart from Table 1's departments (2.62).
                if (compartment.FirstOrDefault(room => Department(room) is not null) is { } department)
                    yield return new EscapeProblem(department, $"it is a {Department(department)!.Value.Row}, a Table 1 fire hazard department, in one compartment with patient-access areas - {Names(inside)} - {htm} (2.61, 2.62, Table 1) asks patient-access areas always in compartments apart from departments patients do not use: put a compartment wall between");

                // Sub-compartments: wanted over 750 m², 1000 in out-patients, or for more than 30 patients (3.25).
                var mine = subs.Where(sub => sub.Any(compartment.Contains)).ToList();

                // Intensive care: two sub-compartments at least, its nursing area apart from its utility area (3.66).
                if (compartment.Any(IntensiveCare) && mine.Count < 2)
                    yield return new EscapeProblem(First(compartment.Where(IntensiveCare)), $"its intensive care department on the {name} - {Names(compartment)} - is one sub-compartment - {htm} (3.66) asks a department providing intensive care divided into two sub-compartments at least, its nursing area apart from its utility area");
                var limit = inside.All(Outpatient) ? 1000 : 750;
                if (mine.Count < 2 && (size > limit + 0.5 || sleeping > Undivided))
                    yield return new EscapeProblem(First(inside), $"its compartment on the {name} - {Names(compartment)} - is {size:0} m²{(sleeping > 0 ? $" with {sleeping} beds" : string.Empty)} and not divided - {htm} (3.24, 3.25) asks a compartment with patient-access areas over {limit} m²{(limit == 1000 ? ", an out-patient department's," : string.Empty)} or for more than 30 patients divided into sub-compartments by walls of 30 minutes, to the floor or roof over (3.26)");

                // Its exits (3.16, 3.20, Figure 2): two at least, into two other compartments, or into one and to a stair or final exit - a
                // hospital street's sub-compartments each a place of its own, so one beside a fire in the street leaves another (3.38b, Figure 8).
                var into = new HashSet<int>();
                var outward = false;
                var me = compartments.ToList().IndexOf(compartment);
                foreach (var (_, (a, b)) in doors)
                {
                    var (x, y) = (a is not null && compartmentOf.TryGetValue(a, out var ax) ? ax : -1, b is not null && compartmentOf.TryGetValue(b, out var bx) ? bx : -1);
                    if (x != me && y != me || x == y) continue;
                    var other = x == me ? b : a;
                    var theirs = x == me ? y : x;
                    if (theirs >= 0 && refuges.Contains(compartments[theirs])) into.Add(other is not null && Street(other) && IndexOf(subs, other) is var part and >= 0 ? -2 - part : theirs);
                    else if (other is null || Shaftlike(document, other) || Lobby(other)) outward = true;
                }

                var street = into.Count > 0 && into.All(key => key <= -2);
                if (refuges.Count >= 2 && (into.Count == 0 || into.Count + (outward ? 1 : 0) < 2))
                    yield return new EscapeProblem(First(inside), $"its compartment on the {name} - {Names(compartment)} - has {(into.Count == 0 ? "no exit into another compartment" : street ? "its exits into one sub-compartment of the hospital street alone" : "an exit into one other compartment and none to a stair or final exit")} - {htm} ({(street ? "3.16, 3.38b, Figure 8" : "3.16, 3.20, Figure 2")}) asks each compartment two exits at least, as far apart as they can be: into adjoining but separate compartments{(street ? " or separate sub-compartments of the hospital street" : string.Empty)}, or into one and by way of a circulation space to a stair or a final exit");

                // Each sub-compartment two exits into adjoining compartments or sub-compartments, or a stair or final exit (3.27).
                if (mine.Count < 2) continue;
                var subOf = new Dictionary<Room, int>();
                for (var i = 0; i < subs.Count; i++)
                    foreach (var room in subs[i]) subOf[room] = i;
                foreach (var sub in mine)
                {
                    var at = subs.ToList().IndexOf(sub);
                    var exits = doors.Count(entry =>
                    {
                        var (a, b) = entry.Sides;
                        var (x, y) = (a is not null && subOf.TryGetValue(a, out var ax) ? ax : -1, b is not null && subOf.TryGetValue(b, out var bx) ? bx : -1);
                        if (x != at && y != at || x == y) return false;
                        var other = x == at ? b : a;
                        return other is null || subOf.ContainsKey(other) || Shaftlike(document, other) || Lobby(other);
                    });
                    if (exits < 2)
                        yield return new EscapeProblem(First(sub), $"its sub-compartment on the {name} - {Names(sub)} - has {(exits == 0 ? "no exit" : "one exit")} - {htm} (3.27, Figure 4) asks each sub-compartment two exits at least, into adjoining but separate compartments or sub-compartments, so a fire in one does not block the way out of another");
                }
            }
        }

        // The stairs: two at least (3.45), more by the beds on an upper storey (3.44, Table 2); each 1100 clear for mattress evacuation (3.53, Table 3).
        if (upperStoreys == 0) yield break;
        var asked = StairsFor(widest);
        var foot = document.All<Room>().Where(PatientAccess).OrderBy(room => document.FindLevel(room.LevelId)?.Elevation ?? 0).ThenBy(room => room.Name, StringComparer.Ordinal).FirstOrDefault();
        var serving = stairs.Where(stair => stair.Upper.Any(withPatients.Contains)).ToList();
        if (serving.Count < asked && foot is not null)
            yield return new EscapeProblem(foot, $"the building has {(serving.Count == 0 ? "no stair" : serving.Count == 1 ? "one stair" : $"{serving.Count} stairs")} from its upper storeys{(widest > 0 ? $", {widest} beds on the fullest" : string.Empty)} - {htm} ({(widest > 100 ? "3.44, Table 2" : "3.45")}) asks {asked} at least{(widest > 100 ? $" for {widest} beds on one storey" : " of every healthcare building")}, remote from each other (3.48)");
        foreach (var stair in serving.Where(stair => stair.Width > 0 && stair.Width < MattressStair - 0.5))
            yield return new EscapeProblem(stair.Foot, $"its stair is {stair.Width:0} wide - {htm} (3.53, Table 3) asks a stair from areas with sleeping accommodation or dependent patients 1100 clear at least, its landings 2800 wide and 1950 deep, so a patient can be carried down on a mattress");
    }

    private static int IndexOf(IReadOnlyList<List<Room>> groups, Room room)
    {
        for (var i = 0; i < groups.Count; i++)
            if (groups[i].Contains(room)) return i;
        return -1;
    }

    private static string Metres(double mm) => $"{mm / 1000:0.0} m";

    /// <summary>
    /// What a storey's hospital street falls short of (3.37 to 3.40, 3.45), each said on a room: a compartment of its own holding no accommodation
    /// but sanitary, 3000 wide, three sub-compartments of 30 m at most; at the ground its final exits, above it its stairs, and the walks along it
    /// to them - measured on the storey's walk, through the street alone.
    /// </summary>
    private static IEnumerable<EscapeProblem> StreetProblems(BimDocument document, Level level, double up, IReadOnlyList<List<Room>> compartments)
    {
        var streets = compartments.SelectMany(group => group).Where(Street).ToList();
        if (streets.Count == 0 || up < -100) yield break;
        const string htm = "Health Technical Memorandum 05-02";
        var name = level.Name;
        var first = First(streets);
        var streetSet = streets.ToHashSet();

        // A compartment of its own, holding no accommodation but sanitary (3.37a, f).
        var mates = compartments.Where(group => group.Any(Street)).SelectMany(group => group)
            .Where(room => !Street(room) && !Sanitary(room) && !Shaftlike(document, room) && !Lobby(room)).ToList();
        if (mates.Count > 0)
            yield return new EscapeProblem(first, $"the hospital street on the {name} is one compartment with {Names(mates)} - {htm} (3.37a, f, Figures 7 and 8) asks a hospital street built as a compartment of its own, compartment walls of 60 minutes between it and the departments, holding no accommodation but sanitary");

        // 3000 clear (3.37b).
        foreach (var street in streets.OrderBy(room => room.Number, NaturalOrder.Instance))
            if (street.GetBoundary(document) is { IsEnclosed: true } boundary && Bedrooms.Narrowest(boundary.Polygon) is var width && width < StreetWidth - 0.5)
                yield return new EscapeProblem(street, $"it is a hospital street {width:0} wide - {htm} (3.37b, Figure 7) asks a hospital street 3000 clear at least");

        // Three sub-compartments at least (3.37c).
        var parts = SubCompartments(document, level.Id).Where(sub => sub.Any(Street)).ToList();
        if (parts.Count < 3)
            yield return new EscapeProblem(first, $"the hospital street on the {name} is {(parts.Count == 1 ? "one sub-compartment" : $"{parts.Count} sub-compartments")} - {htm} (3.37c, Figures 7 and 8) asks a hospital street divided into three sub-compartments at least, each 30 m long at most, by walls of 30 minutes across it with 30 minute fire doors");
        if (!HorizontalEscape.Storeys(document).TryGetValue(level.Id, out var storey) || storey.Points.Count == 0) yield break;
        var points = storey.Points;
        var partOf = new Dictionary<Room, int>();
        for (var i = 0; i < parts.Count; i++)
            foreach (var room in parts[i].Where(Street)) partOf[room] = i;
        bool Along(int node) => streetSet.Contains(points[node].Room);

        // Each sub-compartment 30 m long at most (3.37c): walked end to end, within it.
        foreach (var part in parts)
        {
            var mine = part.Where(Street).ToHashSet();
            bool Within(int node) => mine.Contains(points[node].Room);
            var inPart = Enumerable.Range(0, points.Count).Where(Within).ToList();
            if (inPart.Count == 0) continue;
            var from = HorizontalEscape.Field(storey, new[] { inPart[0] }, Within);
            var end = inPart.Where(node => !double.IsPositiveInfinity(from[node])).MaxBy(node => from[node]);
            var across = HorizontalEscape.Field(storey, new[] { end }, Within);
            var length = inPart.Select(node => across[node]).Where(distance => !double.IsPositiveInfinity(distance)).DefaultIfEmpty(0).Max();
            if (length > StreetPart + 0.5)
                yield return new EscapeProblem(First(mine), $"its sub-compartment of the hospital street on the {name} - {Names(mine)} - is {Metres(length)} long - {htm} (3.37c) asks each of a hospital street's sub-compartments 30 m long at most: divide it by a wall of 30 minutes across it");
        }

        // The doors out of the street, each by its point in it: final exits, into stairs, into lifts, and the departments' entrances.
        var compartmentOf = new Dictionary<Room, int>();
        for (var i = 0; i < compartments.Count; i++)
            foreach (var room in compartments[i]) compartmentOf[room] = i;
        var finals = new List<int>();
        var stairDoors = new List<(int Node, Room Stair)>();
        var liftDoors = new List<int>();
        var entrances = new List<(int Node, Room Into)>();
        foreach (var ((door, room), node) in storey.Sides)
        {
            if (!streetSet.Contains(room)) continue;
            var (a, b) = Doors.RoomsBeside(document, door);
            var other = a == room ? b : a;
            if (Lifts.IsLanding(document, door) || other is not null && Entered(document, other) && !StairLike(document, other)) liftDoors.Add(node);
            else if (other is null)
            {
                if (storey.Exits.Any(exit => exit.Node == node)) finals.Add(node);
            }
            else if (StairLike(document, other)) stairDoors.Add((node, other));
            else if (!Street(other) && !Sanitary(other) && !Shaftlike(document, other) && !Lobby(other)
                     && (!compartmentOf.TryGetValue(other, out var theirs) || !compartmentOf.TryGetValue(room, out var ours) || theirs != ours))
                entrances.Add((node, other));
        }

        // A department's entrance not in the street sub-compartment of a stair's or a lift's (3.38a).
        for (var i = 0; i < parts.Count; i++)
        {
            bool In(int node) => partOf.TryGetValue(points[node].Room, out var part) && part == i;
            var departments = entrances.Where(entrance => In(entrance.Node)).Select(entrance => entrance.Into).Distinct().ToList();
            if (departments.Count > 0 && (stairDoors.Any(door => In(door.Node)) || liftDoors.Any(In)))
                yield return new EscapeProblem(First(parts[i].Where(Street)), $"its sub-compartment of the hospital street on the {name} has the entrances of {Names(departments)} and of a {(stairDoors.Any(door => In(door.Node)) ? "stair" : "lift")} - {htm} (3.38a) asks a department's entrance from a hospital street in another of its sub-compartments than a stair's or a lift's, so smoke from a department does not reach the way down");
        }

        // A compartment's exit farthest from what the street leads to, and how far, mm.
        (Room? Into, double Distance) Farthest(IEnumerable<(int Node, Room Into)> doors, double[] field) =>
            doors.Where(door => !double.IsPositiveInfinity(field[door.Node])).Select(door => ((Room?)door.Into, field[door.Node])).DefaultIfEmpty(((Room?)null, 0.0)).MaxBy(door => door.Item2);

        if (Math.Abs(up) <= 100)
        {
            // At the ground: two final exits at least, one at each end, 180 m apart at most along it (3.37d i, ii).
            if (finals.Count < 2)
                yield return new EscapeProblem(first, $"the hospital street on the {name} has {(finals.Count == 0 ? "no final exit" : "one final exit")} - {htm} (3.37d, Figure 7) asks a hospital street at the ground two final exits at least, one at every extremity");
            else
            {
                // Its ends: each sub-compartment of it next to one other alone.
                var next = parts.Select(_ => new HashSet<int>()).ToList();
                foreach (var ((door, room), _) in storey.Sides)
                    if (partOf.TryGetValue(room, out var mine) && Doors.RoomsBeside(document, door) is var (a, b) && (a == room ? b : a) is { } other && partOf.TryGetValue(other, out var theirs) && theirs != mine)
                        next[mine].Add(theirs);
                for (var i = 0; i < parts.Count; i++)
                    if (parts.Count >= 2 && next[i].Count == 1 && !finals.Any(node => partOf.TryGetValue(points[node].Room, out var part) && part == i))
                        yield return new EscapeProblem(First(parts[i].Where(Street)), $"it is an end of the hospital street on the {name} with no final exit - {htm} (3.37d i, Figure 7) asks a hospital street at the ground a final exit at every extremity");

                var apart = finals.Max(final =>
                {
                    var field = HorizontalEscape.Field(storey, new[] { final }, Along);
                    return finals.Where(other => other != final).Min(other => field[other]);
                });
                if (apart > BetweenFinalExits + 0.5)
                    yield return new EscapeProblem(first, $"the hospital street on the {name} has final exits {(double.IsPositiveInfinity(apart) ? "not joined along it" : $"{Metres(apart)} apart along it")} - {htm} (3.37d ii, Figure 7) asks a hospital street's final exits 180 m apart at most, measured along it");
            }

            // A compartment's exit 90 m at most from a final exit (3.37d iii), a stair's 60 m (3.39).
            if (finals.Count > 0)
            {
                var toFinal = HorizontalEscape.Field(storey, finals, Along);
                if (Farthest(entrances, toFinal) is ({ } into, var far) && far > ToFinalExit + 0.5)
                    yield return new EscapeProblem(first, $"the {into.Name}'s entrance from the hospital street on the {name} is {Metres(far)} from a final exit along it - {htm} (3.37d iii, Figure 7) asks a compartment's exit into a hospital street 90 m at most from a final exit");
                if (Farthest(stairDoors.Select(door => (door.Node, door.Stair)), toFinal) is ({ } stair, var reach) && reach > StairToFinalExit + 0.5)
                    yield return new EscapeProblem(first, $"the {stair.Name}'s door into the hospital street on the {name} is {Metres(reach)} from a final exit along it - {htm} (3.39) asks a stair's exit into a hospital street 60 m at most from a final exit from the street");
            }
        }
        else
        {
            // Above the ground: two stairs at least, in separate sub-compartments (3.37e, 3.40), 60 m apart at most along it (e i).
            var reached = stairDoors.Select(door => door.Stair).Distinct().ToList();
            var holding = stairDoors.Select(door => partOf.TryGetValue(points[door.Node].Room, out var part) ? part : -1).Where(part => part >= 0).Distinct().Count();
            if (reached.Count < 2 || holding < 2)
                yield return new EscapeProblem(first, $"the hospital street on the {name} has {(reached.Count == 0 ? "no stair" : reached.Count == 1 ? "one stair" : $"{reached.Count} stairs, all in one of its sub-compartments")} - {htm} (3.37e, 3.40, Figure 8) asks a hospital street above the ground access to two stairways at least, each in a separate sub-compartment of it");
            else
            {
                var apart = stairDoors.Max(door =>
                {
                    var field = HorizontalEscape.Field(storey, new[] { door.Node }, Along);
                    return stairDoors.Where(other => other.Stair != door.Stair).Min(other => field[other.Node]);
                });
                if (apart > BetweenStairs + 0.5)
                    yield return new EscapeProblem(first, $"the hospital street on the {name} has its stairs {(double.IsPositiveInfinity(apart) ? "not joined along it" : $"{Metres(apart)} apart along it")} - {htm} (3.37e i, Figure 8) asks a hospital street's stairways 60 m apart at most");
            }

            // 15 m one way at most (e ii); a compartment's exit 30 m at most from a stair (e iii).
            var oneWay = streets.Where(storey.Rooms.ContainsKey).Select(street => storey.Rooms[street].OneWay).Where(distance => !double.IsPositiveInfinity(distance)).DefaultIfEmpty(0).Max();
            if (oneWay > StreetOneWay + 0.5)
                yield return new EscapeProblem(first, $"the hospital street on the {name} has {Metres(oneWay)} of escape one way - {htm} (3.37e ii, Figure 8) asks a hospital street above the ground 15 m at most in a single direction of escape");
            if (stairDoors.Count > 0 && Farthest(entrances, HorizontalEscape.Field(storey, stairDoors.Select(door => door.Node), Along)) is ({ } into, var far) && far > ToStair + 0.5)
                yield return new EscapeProblem(first, $"the {into.Name}'s entrance from the hospital street on the {name} is {Metres(far)} from a stair along it - {htm} (3.37e iii, Figure 8) asks a compartment's exit into a hospital street above the ground 30 m at most from a stairway");
        }

        // The stairs in the street (3.45).
        foreach (var stair in VerticalEscape.Stairs(document).SelectMany(stack => stack.Rooms).Where(room => room.LevelId == level.Id && !stairDoors.Any(door => door.Stair == room)))
            yield return new EscapeProblem(stair, $"it is a stair on the {name}, not entered from the hospital street - {htm} (3.45) asks a hospital's stairs, where it has hospital streets, in the hospital street");
    }

    /// <summary>
    /// A storey above the ground with very high dependency or bariatric patients: two escape lifts at least, remote from each other - in separate
    /// sub-compartments - each car 1800 wide and 2700 deep (3.49, 3.50, Figure 9).
    /// </summary>
    private static IEnumerable<EscapeProblem> EscapeLifts(BimDocument document, Level level, double up, IReadOnlyList<Room> rooms)
    {
        var critical = rooms.Where(room => VeryHighDependency(room) || Bariatric(room)).ToList();
        if (critical.Count == 0) yield break;
        const string htm = "Health Technical Memorandum 05-02";
        var lifts = Lifts.Of(document).Where(lift => !lift.Platform && lift.Landings.Any(landing => landing.Level.Id == level.Id)
                                                     && lift.Landings.Any(landing => landing.Level.Elevation < level.Elevation - 100)).ToList();
        var escape = lifts.Where(lift => lift.Type.Width >= EscapeCarWidth - 0.5 && lift.Type.Depth >= EscapeCarDepth - 0.5).ToList();
        var who = critical.All(Bariatric) ? "bariatric" : "very high dependency";
        if (escape.Count < 2)
        {
            var small = lifts.Except(escape).ToList();
            var others = small.Count == 0 ? string.Empty : $", {(small.Count == 1 ? "a lift" : $"{small.Count} lifts")} too small for a bed - {string.Join(", ", small.Select(lift => $"{lift.Type.Width:0} by {lift.Type.Depth:0}"))}";
            yield return new EscapeProblem(First(critical), $"the {level.Name} is {Metres(up)} up with {who} patients - {Names(critical)} - and {(escape.Count == 0 ? "no escape lift" : "one escape lift")} serving it{others} - {htm} (3.49, 3.50, Figure 9) asks two escape lifts at least, remote from each other, each car 1800 wide and 2700 deep to take a patient's bed with its equipment and attendants");
            yield break;
        }

        // Remote from each other: their landings on the storey in separate sub-compartments.
        var subs = SubCompartments(document, level.Id);
        var where = escape.Select(lift =>
        {
            var centre = new Point2D(lift.Car.Average(point => point.X), lift.Car.Average(point => point.Y));
            return lift.Landings.Where(landing => landing.Level.Id == level.Id)
                .SelectMany(landing => new[] { Doors.RoomsBeside(document, landing.Door).Item1, Doors.RoomsBeside(document, landing.Door).Item2 })
                .OfType<Room>().Where(room => room.GetBoundary(document) is { IsEnclosed: true } boundary && !Polygon2D.Contains(boundary.Polygon, centre))
                .Select(room => IndexOf(subs, room)).Where(index => index >= 0).ToHashSet();
        }).ToList();
        if (where.All(set => set.Count > 0) && where.SelectMany(set => set).Distinct().Count() < 2)
            yield return new EscapeProblem(First(critical), $"the {level.Name} has {who} patients - {Names(critical)} - and its {escape.Count} escape lifts open into one sub-compartment - {htm} (3.49) asks escape lifts remote from each other, so a fire leaves one always available: put their landings in separate sub-compartments");
    }

    /// <summary>Whether a room is enclosed all round by walls of 30 minutes or more, or outside walls.</summary>
    private static bool Enclosed(BimDocument document, Room room) =>
        room.GetBoundary(document) is { IsEnclosed: true } boundary && boundary.Sides.Count > 0
        && boundary.Sides.All(wall => wall is not null && document.GetWallType(wall) is { } type && (type.Function == WallFunction.Exterior || Sub(type)));

    /// <summary>
    /// A health centre, clinic or surgery (2.33 to 2.35): a room for minor procedures on a storey off the ground with a place of relative safety
    /// to go to first - another sub-compartment of 30 minutes reached from its own, or a stair enclosed in 30 minutes with a refuge in it; one at
    /// the ground has its way straight out.
    /// </summary>
    private static IEnumerable<EscapeProblem> HealthCentreProblems(BimDocument document)
    {
        if (!HealthCentre(document) || !HorizontalEscape.Applies(document)) yield break;
        var ground = Escape.Ground(document);
        var stairs = VerticalEscape.Stairs(document);
        foreach (var level in document.Levels.OrderBy(level => level.Elevation))
        {
            var up = level.Elevation - ground;
            if (Math.Abs(up) <= 100) continue;
            var rooms = document.All<Room>().Where(room => room.LevelId == level.Id && MinorProcedure(room) && room.GetBoundary(document) is { IsEnclosed: true }).ToList();
            if (rooms.Count == 0) continue;
            var subs = SubCompartments(document, level.Id);
            if (stairs.Any(stack => stack.Rooms.Any(room => room.LevelId == level.Id && Enclosed(document, room)))) continue;
            var doors = document.All<Door>().Where(door => document.Find<Wall>(door.HostWallId)?.LevelId == level.Id).Select(door => Doors.RoomsBeside(document, door)).ToList();
            foreach (var room in rooms.OrderBy(room => room.Number, NaturalOrder.Instance))
            {
                var own = IndexOf(subs, room);
                if (own >= 0 && doors.Any(sides => sides.Item1 is { } a && sides.Item2 is { } b && (IndexOf(subs, a), IndexOf(subs, b)) is var (x, y) && x != y && (x == own || y == own) && x >= 0 && y >= 0)) continue;
                yield return new EscapeProblem(room, $"it is a room for minor procedures on the {level.Name}, {Metres(Math.Abs(up))} {(up > 0 ? "up" : "down")}, its patients perhaps under a local anaesthetic and needing help to escape, with no other sub-compartment to go into from its own nor a stair enclosed in 30 minutes - Health Technical Memorandum 05-02 (2.34, 2.35) asks a health centre's minor procedure rooms an escape first to a place of relative safety - a separate sub-compartment of 30 minutes, or a refuge in a stair enclosed in 30 minutes, large enough for the patients having or recovering from procedures - or straight out at the ground");
            }
        }
    }

    /// <summary>
    /// What a wall of a hospital falls short of: beside a Table 1 department, by the department and the dependency of the area (2.61, Table 1);
    /// round a Table 6 fire hazard room, 30 minutes where there are no sprinklers (5.42, 5.43); a compartment wall, 5.12's period.
    /// </summary>
    public static IEnumerable<(string Said, string Rule)> Problems(BimDocument document, Wall wall, WallType type)
    {
        if (!Applies(document) || type.Function == WallFunction.Exterior || document.IsCurtainWall(wall)) yield break;
        var minutes = Doors.FireMinutes(type.FireRating);
        var rated = minutes > 0 ? $"rated {minutes} minutes" : "not fire-rated";
        const string htm = "Health Technical Memorandum 05-02";

        // A compartment wall typed so: 5.12's period.
        var period = CompartmentPeriod(document);
        if (type.Separating && minutes < period)
            yield return ($"it is typed separating, a compartment wall, {rated}.", $"{htm} (5.12) asks a compartment wall of a hospital 60 minutes, integrity and insulation - 30 on a single storey or with sprinklers.");

        // Each pair of rooms along it, the first that falls short said.
        foreach (var (one, other, _) in WallRules.Pairs(document, wall, type))
        {
            var said = Pair(document, wall, type, one, other, minutes, rated).FirstOrDefault();
            if (said.Said is null) continue;
            yield return said;
            yield break;
        }
    }

    /// <summary>What a wall falls short of between two rooms: a Table 1 department and a patient-access area; a fire hazard room's enclosure.</summary>
    private static IEnumerable<(string Said, string Rule)> Pair(BimDocument document, Wall wall, WallType type, Room one, Room other, int minutes, string rated)
    {
        const string htm = "Health Technical Memorandum 05-02";

        // A Table 1 department beside a patient-access area.
        var (department, patients) = Department(one) is not null && PatientAccess(other) ? (one, other) : Department(other) is not null && PatientAccess(one) ? (other, one) : (null, null);
        if (department is not null && patients is not null)
        {
            var (row, normal, high) = Department(department)!.Value;
            var vhd = VeryHighDependency(patients);
            var rule = vhd ? high : normal;
            var area = vhd ? "a very high dependency area" : "a patient-access area";
            var doors = document.All<Door>().Any(door => door.HostWallId == wall.Id);
            switch (rule)
            {
                case Separation.NotAllowed:
                    yield return ($"it divides the {department.Name}, a {row}, from the {patients.Name}, {area}.", $"{htm} (2.61a, Table 1) does not allow a {row} beside a very high dependency department: keep them apart.");
                    break;
                case Separation.Suppressed when minutes < 60 || doors || !document.ProjectInformation.Sprinklered:
                    var wanting = new[] { minutes < 60 ? rated : null, doors ? "a door in it" : null, !document.ProjectInformation.Sprinklered ? "no sprinklers in the building" : null }.OfType<string>();
                    yield return ($"it divides the {department.Name}, a {row}, from the {patients.Name}, {area} - {string.Join(", ", wanting)}.",
                        $"{htm} (2.61a, Table 1) asks a {row} kept apart from {area}, or where beside it, 60-minute imperforate construction - no door - with automatic suppression in the department: tick Sprinklered in the plan's Properties once it is.");
                    break;
                case Separation.Sixty or Separation.Ventilated when minutes < 60:
                    yield return ($"it divides the {department.Name}, a {row}, from the {patients.Name}, {area}, {rated}.",
                        $"{htm} (2.61, Table 1) asks 60-minute fire-resisting construction between a {row} and {area}{(rule == Separation.Ventilated ? ", the store ventilated" : string.Empty)}.");
                    break;
            }

            yield break;
        }

        // Round a Table 6 fire hazard room: 30 minutes, integrity and insulation, unless the building has sprinklers.
        var hazard = HazardRoom(one) && !HazardRoom(other) ? one : HazardRoom(other) && !HazardRoom(one) ? other : null;
        if (hazard is not null && !document.ProjectInformation.Sprinklered && minutes < SubMinutes && !Together(one, other))
            yield return ($"it encloses the {hazard.Name}, a fire hazard room, {rated}.",
                $"{htm} (5.40 to 5.42, Table 6) asks a hospital's fire hazard rooms - stores, cleaners' and disposal rooms, linen, changing, on-call and relatives' rooms, ward kitchens - enclosed in 30 minutes' fire-resisting construction in place of protected corridors.");

    }

    /// <summary>A door of a hospital: in a compartment wall as the wall (5.16, 5.17a); in a sub-compartment wall 30 (5.22); into a fire hazard room 30 where there are no sprinklers (5.42).</summary>
    public static IEnumerable<(string Said, string Rule)> Problems(BimDocument document, Door door, DoorType type)
    {
        if (!Applies(document) || document.Find<Wall>(door.HostWallId) is not { } wall || document.GetWallType(wall) is not { } wallType) yield break;
        var (a, b) = Doors.RoomsBeside(document, door);
        const string htm = "Health Technical Memorandum 05-02";

        // Into a stair or a lift through a protected lobby, but from a hospital street (5.34, Figure 15).
        var shaft = a is not null && Entered(document, a) ? a : b is not null && Entered(document, b) ? b : null;
        var from = shaft is not null ? (shaft == a ? b : a) : Lifts.IsLanding(document, door) ? a ?? b : null;
        if (from is not null && !Lobby(from) && !Street(from) && !Entered(document, from))
            yield return ($"it opens from the {from.Name} into the {(shaft is null ? "lift" : shaft.Name)} with no protected lobby between.",
                $"{htm} (5.34, 5.37, Figure 15) asks a hospital's stairs and lifts protected lobbies, of the shaft's own fire resistance with FD30S doors, but where they open off a hospital street.");

        if (a is null || b is null || a == b) yield break;
        var minutes = Doors.FireMinutes(type.FireRating);
        var rated = minutes > 0 ? $"rated {minutes} minutes" : "not fire-rated";

        // Into an intensive care department's compartment through a protected lobby, but from a hospital street (3.65).
        var compartments = Compartments(document, wall.LevelId);
        var (ca, cb) = (IndexOf(compartments, a), IndexOf(compartments, b));
        bool Icu(int index) => index >= 0 && compartments[index].Any(IntensiveCare);
        if (ca >= 0 && cb >= 0 && ca != cb && (Icu(ca) || Icu(cb)) && !Lobby(a) && !Lobby(b) && !Street(a) && !Street(b))
            yield return ($"it opens into the intensive care department's compartment from the {(Icu(ca) ? b : a).Name} with no protected lobby.",
                $"{htm} (3.65) asks every door in an intensive care department's compartment wall, but one from a hospital street, a protected lobby, each of its doors 30 minutes, to keep smoke out of the department.");

        if (Compartment(wallType))
        {
            // Into a stair's or a lift's protected shaft, or its lobby, 30 minutes (Table C1); any other, the wall's own.
            if (Entered(document, a) || Entered(document, b) || Lobby(a) || Lobby(b) || Lifts.IsLanding(document, door))
            {
                if (minutes < SubMinutes)
                    yield return ($"it is a door into a stair, a lift or its lobby, {rated}.", $"{htm} (Table C1) asks a door into a stair's or a lift's protected shaft, or into its lobby, 30 minutes: an FD30S, an FD30 from a lift car.");
                yield break;
            }

            var asked = Math.Max(CompartmentPeriod(document), Math.Min(CompartmentMinutes, Doors.FireMinutes(wallType.FireRating)));
            if (minutes < asked)
                yield return ($"it is in a compartment wall, {rated}.", $"{htm} (5.16, 5.17a, Table C1) asks a door in a compartment wall the wall's own fire resistance, {asked} minutes.");
            yield break;
        }

        // In a wall of 30 minutes: a fire hazard room's door, or one across circulation - a sub-compartment wall's, as it is taken; a ward's door
        // into its corridor is neither.
        if (Sub(wallType) && minutes < SubMinutes && !Together(a, b))
        {
            var hazard = HazardRoom(a) ? a : HazardRoom(b) ? b : null;
            if (hazard is not null && !document.ProjectInformation.Sprinklered)
                yield return ($"it is the door of the {hazard.Name}, a fire hazard room, {rated}.", $"{htm} (5.42, Table 6, Table 7) asks a fire hazard room's enclosure of 30 minutes, its door a 30 minute fire door.");
            else if (hazard is null && (FireSeparation.Circulation(a) || Street(a)) && (FireSeparation.Circulation(b) || Street(b)))
                yield return ($"it is in a sub-compartment wall across the {a.Name}, {rated}.", $"{htm} (5.22) asks every opening in a sub-compartment wall protected to 30 minutes at least: a 30 minute fire door.");
        }
    }

    /// <summary>Two rooms a door or wall between does not separate: a hazard room and the store or cupboard within it, both of one Table 1 department.</summary>
    private static bool Together(Room one, Room other) => Department(one) is { } a && Department(other) is { } b && a.Row == b.Row;

    /// <summary>The walk to the next exit a room of a hospital is allowed in one direction only: 15 m in in-patient accommodation, 18 m elsewhere (3.30), mm.</summary>
    public static double OneWay(Room room) => InPatient(room) ? 15000 : 18000;
}
