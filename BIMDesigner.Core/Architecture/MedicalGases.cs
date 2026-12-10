using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>A medical gas a terminal unit gives, in Table 1's order.</summary>
public enum MedicalGas
{
    /// <summary>Oxygen, O2.</summary>
    Oxygen,

    /// <summary>Oxygen/nitrous oxide 50/50, O2/N2O.</summary>
    Mixture,

    /// <summary>Medical air at 400 kPa, MA4.</summary>
    MedicalAir,

    /// <summary>Surgical air at 700 kPa, SA7.</summary>
    SurgicalAir,

    /// <summary>Medical vacuum, VAC.</summary>
    Vacuum,

    /// <summary>Anaesthetic gas scavenging, AGSS.</summary>
    Scavenging
}

/// <summary>
/// A healthcare building's medical gas pipeline system by Health Technical Memorandum 02-01 Part A (August 2026): each room's terminal units as
/// Table 1 gives them - a ward's bed space an oxygen and a vacuum, a critical care bed space four oxygen, two medical air and four vacuum, an
/// acute operating theatre four oxygen, four medical air, two surgical air, four vacuum and two scavenging (3.1); mounted 900 to 1600 above
/// the floor (3.21), never on it (3.11), and in a bathroom 1400 to 1600 high and 600 from a bath or shower (3.6); critical care's on both
/// sides of the bed, from its A and B circuits (3.13). Area valve service units on each floor (3.65, 3.68), a set for each 30 ward beds and
/// two for each 6 critical care beds (Table 1), mounted between 1 m - 800 mm in critical care - and 1.8 m (3.58, 3.59), with a local alarm
/// (3.66). A main cylinder store at ground level (17.45), and it and a manifold room entered straight from outside (17.68, 17.89) by double
/// doors opening outwards (17.46, 17.83).
/// </summary>
public static class MedicalGases
{
    private const string Htm = "Health Technical Memorandum 02-01 Part A";

    /// <summary>A terminal unit's mounting height range above the finished floor, mm (3.21), and in a bathroom (3.6); its least distance there from a bath or shower.</summary>
    public const double Lowest = 900, Highest = 1600, BathroomLowest = 1400, FromBath = 600;

    /// <summary>An area valve service unit's mounting range, mm (3.58), its lowest in critical care (3.59).</summary>
    public const double ValveLowest = 1000, ValveLowestCritical = 800, ValveHighest = 1800;

    /// <summary>The ward beds one set of area valve service units serves, and the critical care beds two sets serve (Table 1).</summary>
    public const int WardBedsASet = 30, CriticalBedsTwoSets = 6;

    /// <summary>What a room's kind asks, by Table 1: its terminal units for each space - in <see cref="MedicalGas"/> order - and what a space is.</summary>
    public sealed record Provision(string Kind, string Space, int[] Units);

    private static readonly string[] GasNames = ["oxygen", "oxygen/nitrous oxide", "medical air", "surgical air", "vacuum", "anaesthetic gas scavenging"];

    public static bool Applies(BimDocument document) => HealthCirculation.Applies(document);

    private static bool Has(string name, params string[] some) => some.Any(word => name.Contains(word, StringComparison.OrdinalIgnoreCase));

    private static bool Named(Room room, params string[] some) => HealthNames.Named(room, some);

    private static bool Word(Room room, params string[] some)
    {
        var words = HealthNames.WordsOf(room.Name);
        return some.Any(words.Contains);
    }

    /// <summary>The gas a terminal unit gives, by its type's name; none for another piece.</summary>
    public static MedicalGas? GasOf(ComponentType type)
    {
        if (!Has(type.Name, "terminal unit")) return null;
        if (Has(type.Name, "nitrous", "50/50", "entonox")) return MedicalGas.Mixture;
        if (Has(type.Name, "oxygen")) return MedicalGas.Oxygen;
        if (Has(type.Name, "surgical air", "700 kpa")) return MedicalGas.SurgicalAir;
        if (Has(type.Name, "medical air", "400 kpa")) return MedicalGas.MedicalAir;
        if (Has(type.Name, "vacuum")) return MedicalGas.Vacuum;
        if (Has(type.Name, "agss", "scaveng")) return MedicalGas.Scavenging;
        return null;
    }

    /// <summary>An area valve service unit, by its name.</summary>
    public static bool Valve(ComponentType type) => Has(type.Name, "area valve service unit", "avsu");

    /// <summary>A medical gas area alarm panel, by its name.</summary>
    public static bool Alarm(ComponentType type) => Has(type.Name, "medical gas alarm", "area alarm");

    private static readonly string[] NotClinical =
        ["store", "office", "corridor", "lobby", "utility", "changing", "staff", "reception", "waiting", "control", "reporting", "plant", "kitchen", "cleaner", "disposal",
         "seminar", "meeting", "rest", "relatives", "parking", "workshop", "entrance", "toilet", "wc", "shower"];

    /// <summary>What Table 1 gives a room, by its name: its terminal units for each bed, cot or trolley space, station or room; none for a room it gives none.</summary>
    public static Provision? ProvisionOf(Room room)
    {
        if (CriticalCare.BedArea(room)) return new("a critical care bed space", "bed space", [4, 0, 2, 0, 4, 0]);
        if (Named(room, NotClinical)) return null;
        if (Named(room, "neonatal", "special care baby") || Word(room, "nicu", "scbu")) return new("a neonatal cot space", "cot space", [4, 0, 2, 0, 4, 0]);
        if (Named(room, "anaesthetic room", "induction room")) return new("an anaesthetic room", "room", [1, 0, 1, 0, 1, 1]);
        if (Named(room, "post-anaesthesia", "post anaesthesia", "theatre recovery", "first stage recovery", "stage 1 recovery") || Word(room, "pacu"))
            return new("a post-anaesthesia recovery bed space", "bed space", [2, 0, 2, 0, 2, 0]);
        if (Named(room, "recovery") && !Named(room, "seated", "discharge")) return new("a recovery bed space", "bed space", [1, 0, 0, 0, 1, 0]);
        if (Named(room, "operating theatre", "operating room") || Word(room, "theatre", "theatres") && !Named(room, "lecture"))
            return Named(room, "day case", "day-case", "minor", "ophthalmic")
                ? new("a day case or minor operations theatre", "room", [2, 0, 2, 2, 2, 2])
                : new("an acute operating theatre", "room", [4, 0, 4, 2, 4, 2]);
        if (Named(room, "resus")) return new("a resuscitation room's trolley space", "trolley space", [4, 0, 2, 0, 2, 0]);
        if (Named(room, "magnetic resonance", "computed tomography", "endoscopy", "x-ray", "radiography", "fluoroscopy", "radiotherapy", "interventional")
            || Word(room, "mri", "ct", "cat")) return new("a diagnostic or endoscopy room", "room", [1, 0, 0, 0, 1, 0]);
        if (Named(room, "dialysis")) return new("a dialysis station", "station", [1, 0, 0, 0, 1, 0]);
        if (Named(room, "treatment room", "treatment cubicle", "treatment bay", "plaster room")) return new("a treatment room", "room", [1, 0, 0, 0, 1, 0]);
        if (InPatientRooms.Bedroom(room)) return new("an in-patient bed space", "bed space", [1, 0, 0, 0, 1, 0]);
        return null;
    }

    /// <summary>Whether a piece is in a room: standing in it, or on its wall face just inside it.</summary>
    private static bool In(BimDocument document, Room room, IReadOnlyList<Point2D> outline, Component piece) =>
        piece.LevelId == room.LevelId && (RoomsOf.Holds(document, room, outline, piece)
                                          || new[] { new Vector2D(50, 0), new Vector2D(-50, 0), new Vector2D(0, 50), new Vector2D(0, -50) }.Any(nudge => Polygon2D.Contains(outline, piece.Location + nudge)));

    private static string Several(int count, string what) => $"{count} {what}{(count == 1 ? string.Empty : "s")}";

    private static string List(IReadOnlyList<string> parts) => parts.Count <= 1 ? string.Concat(parts) : $"{string.Join(", ", parts.Take(parts.Count - 1))} and {parts[^1]}";

    /// <summary>What a healthcare building's medical gas pipeline system falls short of, as Health Technical Memorandum 02-01 Part A asks - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return [];
        var found = new List<(Room, string)>();
        var outlines = document.All<Room>().Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3).ToDictionary(entry => entry.Room, entry => (IReadOnlyList<Point2D>)entry.Boundary.Polygon);
        var ordered = outlines.Keys.OrderBy(room => document.FindLevel(room.LevelId)?.Elevation ?? 0).ThenBy(room => room.Number, NaturalOrder.Instance)
            .ThenBy(room => room.Name, StringComparer.Ordinal).ToList();
        var pieces = document.All<Component>().Select(piece => (Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId)!)).Where(entry => entry.Type is not null).ToList();
        var units = pieces.Where(entry => GasOf(entry.Type) is not null).ToList();
        var valves = pieces.Where(entry => Valve(entry.Type)).ToList();
        var alarms = pieces.Where(entry => Alarm(entry.Type)).ToList();
        Room? RoomOf(Component piece) => ordered.FirstOrDefault(room => In(document, room, outlines[room], piece));
        List<(Component Piece, ComponentType Type)> Inside(Room room, Func<ComponentType, bool> which) =>
            pieces.Where(entry => which(entry.Type) && In(document, room, outlines[room], entry.Piece)).ToList();

        // 3.1, Table 1: each room's terminal units for its spaces - said once where none are drawn at all.
        var needing = ordered.Select(room => (Room: room, Provision: ProvisionOf(room))).Where(entry => entry.Provision is not null).ToList();
        var beds = new Dictionary<Room, int>();
        foreach (var (room, provision) in needing)
        {
            var spaces = provision!.Space switch
            {
                "bed space" or "trolley space" or "station" => Inside(room, type => type.Form is ComponentForm.Bed or ComponentForm.Cot || Has(type.Name, "trolley", "dialysis chair")).Count,
                "cot space" => Inside(room, type => type.Form == ComponentForm.Cot).Count,
                _ => 1
            };
            if (spaces == 0) spaces = provision.Space == "bed space" && InPatientRooms.IsSingle(room, 0) ? 1 : Math.Max(1, room.OccupantCount);
            beds[room] = spaces;
        }

        if (units.Count == 0)
        {
            if (needing.Count > 0)
                found.Add((needing[0].Room, $"no medical gas terminal units are drawn - {Htm} (3.1, Table 1) gives {needing[0].Provision!.Kind} {Gases(needing[0].Provision!.Units)}, and each room or space of a kind it lists its own"));
        }
        else
        {
            foreach (var (room, provision) in needing)
            {
                var have = Inside(room, type => GasOf(type) is not null).GroupBy(entry => GasOf(entry.Type)!.Value).ToDictionary(group => group.Key, group => group.Count());
                var n = beds[room];
                var short_ = Enum.GetValues<MedicalGas>().Where(gas => have.GetValueOrDefault(gas) < provision!.Units[(int)gas] * n)
                    .Select(gas => $"{have.GetValueOrDefault(gas)} {GasNames[(int)gas]} of {provision!.Units[(int)gas] * n}").ToList();
                if (short_.Count > 0)
                    found.Add((room, $"its terminal units come to {List(short_)} - {Htm} (3.1, Table 1) gives {provision!.Kind} {Gases(provision.Units)}{(n > 1 ? $", {n} {provision.Space}s here" : string.Empty)}"));
            }
        }

        // 3.21, 3.11, 3.6: each terminal unit 900 to 1600 high - in a bathroom 1400 to 1600 and 600 from a bath or shower.
        foreach (var (piece, type) in units)
        {
            if (RoomOf(piece) is not { } room) continue;
            var middle = Toilets.Above(document, piece, type) + type.Height / 2;
            var gas = GasNames[(int)GasOf(type)!.Value];
            var wet = Inside(room, each => each.Form is ComponentForm.Bath or ComponentForm.Shower);
            if (InPatientRooms.Sanitary(room) || wet.Count > 0)
            {
                var footprint = ComponentModel.Footprint(type, ComponentModel.FrameOf(piece, 0));
                var near = wet.Select(each => (each.Type, Apart: Kitchens.Apart(ComponentModel.Footprint(each.Type, ComponentModel.FrameOf(each.Piece, 0)), footprint))).OrderBy(each => each.Apart).FirstOrDefault();
                if (middle < BathroomLowest - 0.5 || middle > Highest + 0.5)
                    found.Add((room, $"its {gas} terminal unit is {middle:0} above the floor - {Htm} (3.6) mounts one in a bathroom {BathroomLowest:0} to {Highest:0} high, 600 at least from any bath or shower and not over a sink"));
                if (near.Type is not null && near.Apart < FromBath - 0.5)
                    found.Add((room, $"its {gas} terminal unit is {near.Apart:0} from the {(near.Type.Form == ComponentForm.Bath ? "bath" : "shower")} - {Htm} (3.6) keeps one in a bathroom {FromBath:0} at least from any bath or shower"));
            }
            else if (middle < Lowest - 0.5 || middle > Highest + 0.5)
                found.Add((room, $"its {gas} terminal unit is {middle:0} above the floor - {Htm} (3.21, Figure 2) mounts terminal units {Lowest:0} to {Highest:0} above the finished floor{(middle < 100 ? ", and floor-mounted ones are not permitted (3.11)" : string.Empty)}"));
        }

        // 3.13: critical care's terminal units on both sides of each bed, from its A and B circuits.
        foreach (var room in needing.Select(entry => entry.Room).Where(CriticalCare.BedArea))
        {
            var placed = Inside(room, type => type.Form is ComponentForm.Bed or ComponentForm.Cot);
            var mine = Inside(room, type => GasOf(type) is not null);
            if (placed.Count == 0 || mine.Count == 0) continue;
            var oneSided = placed.Count(bed =>
            {
                var frame = ComponentModel.FrameOf(bed.Piece, 0);
                var side = (frame.Plan(1, 0) - frame.Plan(0, 0)).NormalisedOrDefault(Vector2D.UnitX);
                var its = mine.Where(unit => placed.MinBy(other => other.Piece.Location.DistanceTo(unit.Piece.Location)).Piece == bed.Piece)
                    .Select(unit => side.Dot(unit.Piece.Location - bed.Piece.Location)).ToList();
                return its.Count > 0 && !(its.Any(across => across > 50) && its.Any(across => across < -50));
            });
            if (oneSided > 0)
                found.Add((room, $"the terminal units of {(placed.Count == 1 ? "its bed" : $"{oneSided} of its {placed.Count} beds")} are all on one side of {(oneSided == 1 ? "it" : "them")} - {Htm} (3.13) asks critical care's terminal units on both sides of the bed, from its A and B circuits"));
        }

        // 3.58, 3.59: each area valve service unit mounted between 1 m - 800 mm in critical care - and 1.8 m.
        foreach (var (piece, type) in valves)
        {
            if (RoomOf(piece) is not { } room) continue;
            var bottom = Toilets.Above(document, piece, type);
            var top = bottom + type.Height;
            var critical = CriticalCare.Unit(room);
            var lowest = critical ? ValveLowestCritical : ValveLowest;
            if (bottom < lowest - 0.5 || top > ValveHighest + 0.5)
                found.Add((room, $"its area valve service unit runs from {bottom:0} to {top:0} above the floor - {Htm} (3.58{(critical ? ", 3.59" : string.Empty)}) mounts AVSUs between {lowest:0} and {ValveHighest:0}, to be worked without stooping or overreaching"));
        }

        // 3.65, 3.68, Table 1: the area valve service units on each floor with terminal units - a set for each 30 ward beds, two for each 6 critical care
        // beds; 3.66: a local alarm with them.
        foreach (var storey in units.Select(entry => entry.Piece.LevelId).Distinct())
        {
            var first = ordered.FirstOrDefault(room => room.LevelId == storey && units.Any(unit => In(document, room, outlines[room], unit.Piece)));
            if (first is null) continue;
            var ward = needing.Where(entry => entry.Room.LevelId == storey && entry.Provision!.Kind == "an in-patient bed space").Sum(entry => beds[entry.Room]);
            var critical = needing.Where(entry => entry.Room.LevelId == storey && CriticalCare.BedArea(entry.Room)).Sum(entry => beds[entry.Room]);
            var asked = Math.Max(1, (ward + WardBedsASet - 1) / WardBedsASet + 2 * ((critical + CriticalBedsTwoSets - 1) / CriticalBedsTwoSets));
            var sets = valves.Count(entry => entry.Piece.LevelId == storey);
            if (sets < asked)
                found.Add((first, sets == 0
                    ? $"there is no area valve service unit on its storey - {Htm} (3.65, 3.68) asks the terminal units of each department and kind of room isolated by an AVSU, a set on each floor"
                    : $"there {(sets == 1 ? "is 1 area valve service unit" : $"are {sets} area valve service units")} on its storey for {Several(ward, "in-patient bed")} and {Several(critical, "critical care bed")} - {Htm} (Table 1) gives a set for each {WardBedsASet} ward beds and two for each {CriticalBedsTwoSets} critical care beds, on dual circuits: {asked}"));
            if (sets > 0 && !alarms.Any(entry => entry.Piece.LevelId == storey))
                found.Add((first, $"there is no medical gas alarm panel on its storey - {Htm} (3.66, Table 1) asks a local alarm for each area valve service unit"));
        }

        // 17.45, 17.46, 17.68, 17.83, 17.89: a main cylinder store at ground level; it and a manifold room entered straight from outside by double doors opening outwards.
        var ground = document.Levels.OrderBy(level => Math.Abs(level.Elevation)).FirstOrDefault()?.Id;
        foreach (var room in ordered)
        {
            var manifold = Named(room, "manifold");
            var store = Named(room, "cylinder store", "gas store") && !Named(room, "satellite", "parking", "bay") && (Named(room, "main") || room.LevelId == ground);
            if (!manifold && !store) continue;
            var what = manifold ? "manifold room" : "main cylinder store";
            if (store && room.LevelId != ground)
                found.Add((room, $"it is not on the ground floor - {Htm} (17.45) asks a main cylinder store at ground level, with level access for delivery vehicles"));
            var outside = document.All<Door>().Where(door => door.LevelId == room.LevelId && document.FindType<DoorType>(door.TypeId) is { } type && Doors.External(document, door, type)
                                                             && Doors.RoomsBeside(document, door) is var (a, b) && (a == room && b is null || b == room && a is null)).ToList();
            if (outside.Count == 0)
            {
                found.Add((room, $"it has no door straight to the outside - {Htm} ({(manifold ? "17.89" : "17.68")}) asks a {what} an entrance opening directly to the outside, not through corridors or other rooms"));
                continue;
            }

            bool Right(Door door) => document.FindType<DoorType>(door.TypeId) is { } type && (type.Operation == DoorOperation.DoubleSwing || type.LeafCount >= 2)
                                     && Doors.RoomsBeside(document, door).Swing != room;
            if (!outside.Any(Right))
                found.Add((room, $"its door to the outside is not a pair opening outwards - {Htm} ({(manifold ? "17.83" : "17.46")}) asks a {what} double doors that open outwards, kept clear outside"));
        }

        return found;
    }

    /// <summary>A provision's terminal units in words: "4 oxygen, 2 medical air and 4 vacuum terminal units".</summary>
    private static string Gases(int[] provision) =>
        $"{List(Enum.GetValues<MedicalGas>().Where(gas => provision[(int)gas] > 0).Select(gas => $"{provision[(int)gas]} {GasNames[(int)gas]}").ToList())} terminal unit{(provision.Sum() == 1 ? string.Empty : "s")}";
}
