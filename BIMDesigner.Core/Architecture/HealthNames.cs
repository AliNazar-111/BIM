using System.Text.RegularExpressions;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// How the healthcare checks read a room's name: one reader, rather than a word list in each check matching anywhere in the name.
///
/// A word looked for matches where a word of the name begins: "plant" a Plant Room, not a Transplant Unit; "works" the Works Department,
/// not a Network Room; "shop" a Coffee Shop, not a Workshop. A word that only begins like the one looked for is not it: Stafford Ward is
/// no staff room, a Wardrobe or Warden's Office no ward, a Consultant's Office no consulting room, a storey no store. A&E is a word, written
/// A&E or A & E.
///
/// And the names whose words pull two ways are read once, here: a bay is a ward's bed bay unless it is a recovery, resuscitation, treatment,
/// equipment or loading bay; a theatre an operating theatre unless it is a lecture theatre, or the theatres' store or recovery; a delivery
/// room a birthing room, not goods delivery; a treatment room not water treatment. What a room is for comes before where it is - Theatre
/// Recovery and Endoscopy Recovery are recovery rooms, Theatre Store a store, Ward Manager an office, Ward Dining a dining room.
/// </summary>
public static partial class HealthNames
{
    // Words that begin like a word looked for, and are something else.
    private static readonly HashSet<string> LookAlikes = new(StringComparer.OrdinalIgnoreCase)
    {
        "stafford", "staffordshire", "wardrobe", "wardrobes", "warden", "wardens", "wardour", "consultant", "consultants", "consultancy",
        "storey", "storeys", "workstation", "workstations", "theatrical", "bedford", "bedfordshire", "planter", "planters", "scant",
        "officer", "officers", "stationery", "basement", "baseline", "lobbyist", "transplantation"
    };

    [GeneratedRegex(@"\b[a-z]\s*&\s*[a-z]\b|[a-z0-9]+", RegexOptions.IgnoreCase)]
    private static partial Regex Tokens();

    /// <summary>The words of a name, lower case - A&E and A & E one word, "a&e".</summary>
    public static HashSet<string> WordsOf(string name) =>
        Tokens().Matches(name).Select(match => match.Value.Replace(" ", string.Empty).ToLowerInvariant()).ToHashSet();

    /// <summary>Whether a name has any of these, each where a word of it begins and not as the start of a word that is something else.</summary>
    public static bool Has(string name, params string[] some) => some.Any(term => Holds(name, term));

    /// <summary>Whether a room's name has any of these, as <see cref="Has(string, string[])"/> reads them.</summary>
    public static bool Named(Room room, params string[] some) => Has(room.Name, some);

    /// <summary>Whether a name has any of these as a whole word.</summary>
    public static bool Word(string name, params string[] some) => WordsOf(name).Overlaps(some);

    /// <summary>Whether a room's name has any of these as a whole word.</summary>
    public static bool Word(Room room, params string[] some) => Word(room.Name, some);

    private static bool Holds(string name, string term)
    {
        if (term.Length == 0) return false;
        for (var at = name.IndexOf(term, StringComparison.OrdinalIgnoreCase); at >= 0; at = name.IndexOf(term, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            // Where a word begins: at the start, or after anything but a letter.
            if (at > 0 && char.IsLetter(name[at - 1]) && char.IsLetter(term[0])) continue;

            // Not the start of a word that is something else.
            var end = at;
            while (end < name.Length && char.IsLetter(name[end])) end++;
            var word = name[at..end];
            if (word.Length > term.Length && LookAlikes.Contains(word)) continue;
            return true;
        }

        return false;
    }

    // --- What a room is for ----------------------------------------------------------------------

    /// <summary>
    /// A room no patient is cared for in, whatever else its name says: a store, office, manager's, dining room, entrance, kitchen, lecture
    /// or meeting room, changing room, plant room, workshop, corridor, lobby, staff room or base, cleaners' or disposal room, linen, records,
    /// loading bay, goods delivery, equipment bay, water treatment and the like.
    /// </summary>
    public static bool Support(Room room) => Support(room.Name);

    /// <summary>Whether a name is a support room's, as <see cref="Support(Room)"/>.</summary>
    public static bool Support(string name) =>
        Has(name, "store", "storage", "office", "manager", "admin", "dining", "entrance", "reception", "kitchen", "pantry", "beverage", "lecture", "seminar", "meeting",
            "training", "teaching", "library", "changing", "locker", "plant", "workshop", "corridor", "lobby", "stair", "lift", "cleaner", "disposal", "linen", "records",
            "server", "comms", "loading", "goods", "equipment", "water treatment", "switch", "riser", "duct", "laundry", "staff", "station", "base", "relatives",
            "interview", "parking", "car park", "control room", "hub room", "on-call", "on call")
        || Word(name, "dsr");

    /// <summary>A recovery room - after a theatre, endoscopy or sedation - whatever it recovers from, and whether a room or a bay.</summary>
    public static bool Recovery(Room room) => !Support(room) && Named(room, "recovery");

    /// <summary>
    /// A ward's bed bay: a bay, but not one for recovery, resuscitation, assessment, treatment, majors or minors, dialysis, day cases,
    /// chemotherapy or infusion, triage - nor a support room's, an equipment or loading bay.
    /// </summary>
    public static bool BedBay(Room room) =>
        Word(room, "bay", "bays") && !Support(room)
        && !Named(room, "recovery", "resus", "assessment", "treatment", "majors", "minors", "dialysis", "day case", "day-case", "day surgery", "chemotherapy", "infusion",
            "triage", "ambulance", "trolley", "wheelchair", "cubicle", "observation");

    /// <summary>A ward - its beds - not a room of it named for the ward: its manager's office, dining room, entrance, kitchen or store.</summary>
    public static bool Ward(Room room) => Named(room, "ward", "wards") && !Support(room);

    /// <summary>An operating theatre: named operating, or a theatre that is not a lecture theatre, nor the theatres' store, recovery or anaesthetic room.</summary>
    public static bool OperatingTheatre(Room room) =>
        !Support(room) && !Recovery(room) && !Named(room, "anaesthetic", "anesthetic", "lay-up", "lay up", "layup", "scrub", "prep")
        && (Named(room, "operating") || Named(room, "theatre", "theatres"));

    /// <summary>A birthing room: labour, birthing, or a delivery room or suite - not goods delivery.</summary>
    public static bool Birthing(Room room) =>
        !Support(room) && (Named(room, "labour", "birthing", "ldrp") || Named(room, "delivery") && !Named(room, "goods", "post", "mail", "parcel", "loading"));

    /// <summary>A treatment room - not water treatment.</summary>
    public static bool Treatment(Room room) => !Support(room) && Named(room, "treatment");

    /// <summary>A consulting or consultation room - not a consultant's office.</summary>
    public static bool Consulting(Room room) => !Support(room) && Named(room, "consult");

    /// <summary>An emergency department's: A&E, accident and emergency, ED, majors, minors, resuscitation.</summary>
    public static bool Emergency(Room room) =>
        Word(room, "a&e", "ae", "ed") || Named(room, "emergency", "accident", "majors", "minors", "minor injur");

    /// <summary>Whether a building type names healthcare premises for people: not a veterinary surgery or practice, nor a research centre.</summary>
    public static bool ForPeople(string buildingType) => !Has(buildingType, "veterinary", "vet", "vets", "animal", "pet", "research", "laborator");
}
