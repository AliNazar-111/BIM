using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A healthcare building's call systems by Health Technical Memorandum 08-03 (2013): the calls its chapter 15 matrix ticks for each bed, cot or
/// trolley space or room - a nurse call, a staff emergency call, a cardiac call, an intruder or attack alarm; a lamp outside and above the door
/// of a room calls are made from (10.11, 10.14, 10.19); an indicator at the staff communications base on the storey (10.11, 10.16, 10.21, 9.2);
/// and, in a patient's sanitary space, the call's reset unit near its entrance door for clinical staff to work as they come in (3.17).
/// </summary>
public static class CallSystems
{
    private const string Htm = "Health Technical Memorandum 08-03";

    /// <summary>How near a door an over-door lamp, or a patient's sanitary space's reset unit, is taken to be by it, mm (10.14, 3.17).</summary>
    public const double ByDoor = 1000;

    public static bool Applies(BimDocument document) => HealthCirculation.Applies(document);

    private static bool Has(string text, params string[] some) => some.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether a type is a call system's piece at all: an electrical fitting or device, not a toilet alarm kit.</summary>
    private static bool Device(ComponentType type) =>
        type.Form != ComponentForm.AssistanceAlarm && type.Category is BuiltInCategory.ElectricalFixtures or BuiltInCategory.ElectricalEquipment or BuiltInCategory.FireAlarmDevices;

    /// <summary>A patient's call, by its name: a bedhead unit, a patient call push or a handset (10.12, 10.47).</summary>
    public static bool Patient(ComponentType type) => Device(type) && Has(type.Name, "patient call", "bedhead unit", "handset", "nurse call unit");

    /// <summary>A staff emergency call, by its name (10.23) - a bedhead unit may carry one.</summary>
    public static bool Staff(ComponentType type) => Device(type) && Has(type.Name, "staff emergency", "emergency call switch", "staff assist");

    /// <summary>A cardiac alarm switch, by its name (9.1, 9.4).</summary>
    public static bool Cardiac(ComponentType type) => Device(type) && Has(type.Name, "cardiac");

    /// <summary>An intruder or personal-attack alarm, by its name (9.5, 9.8, 9.18).</summary>
    public static bool Attack(ComponentType type) => Device(type) && Has(type.Name, "attack", "intruder", "panic");

    /// <summary>A reset unit on its own, by its name - not a bedhead unit that resets its own call (10.13, 3.17).</summary>
    public static bool Reset(ComponentType type) => Device(type) && Has(type.Name, "reset") && !Patient(type);

    /// <summary>An over-door lamp, by its name (10.14).</summary>
    public static bool Overdoor(ComponentType type) => Device(type) && Has(type.Name, "overdoor", "over-door", "over door");

    /// <summary>The staff communications base's indicator, by its name (10.16).</summary>
    public static bool Panel(ComponentType type) => Device(type) && Has(type.Name, "indicator panel", "staff base", "communications base", "nurse call panel");

    /// <summary>A call that lights the lamps along the route to it: a patient's, staff emergency or cardiac call (10.11, 10.24, 9.3).</summary>
    private static bool Lit(ComponentType type) => Patient(type) || Staff(type) || Cardiac(type);

    /// <summary>What a healthcare building's call systems fall short of, as Health Technical Memorandum 08-03 asks - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return [];
        var found = new List<(Room, string)>();
        var outlines = document.All<Room>().Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3).ToDictionary(entry => entry.Room, entry => (IReadOnlyList<Point2D>)entry.Boundary.Polygon);
        var ordered = outlines.Keys.OrderBy(room => document.FindLevel(room.LevelId)?.Elevation ?? 0).ThenBy(room => room.Number, NaturalOrder.Instance)
            .ThenBy(room => room.Name, StringComparer.Ordinal).ToList();
        var pieces = document.All<Component>().Select(piece => (Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId))).Where(entry => entry.Type is not null)
            .Select(entry => (entry.Piece, Type: entry.Type!)).ToList();
        bool In(Room room, Component piece, ComponentType type) =>
            RoomsOf.Holds(document, room, outlines[room], piece)
            || type.IsHosted && piece.LevelId == room.LevelId
            && new[] { new Vector2D(60, 0), new Vector2D(-60, 0), new Vector2D(0, 60), new Vector2D(0, -60) }.Any(nudge => Polygon2D.Contains(outlines[room], piece.Location + nudge));
        var held = ordered.ToDictionary(room => room, room => pieces.Where(entry => In(room, entry.Piece, entry.Type)).ToList());
        var lamps = pieces.Where(entry => Overdoor(entry.Type)).ToList();
        var panels = pieces.Where(entry => Panel(entry.Type)).Select(entry => entry.Piece.LevelId).ToHashSet();
        var told = new HashSet<string>();

        List<Point2D> DoorPoints(Room room) =>
            (Circulation.DoorsOf(document, room) ?? []).Select(entry => entry.Door).Distinct()
                .Select(door => document.Find<Wall>(door.HostWallId) is { } wall && document.GetWallType(wall) is { } wallType ? wall.PointAt(wallType.Structure, door.DistanceAlongWall, 0) : (Point2D?)null)
                .OfType<Point2D>().ToList();
        bool Passage(Room room) => FireSeparation.Circulation(room) || Circulation.IsCorridor(room, outlines[room]);

        foreach (var room in ordered)
        {
            var said = new List<string>();
            void Say(string text) { if (!said.Contains(text)) said.Add(text); }
            var here = held[room];
            var beds = here.Count(entry => entry.Type.Form is ComponentForm.Bed or ComponentForm.Cot);

            // Chapter 15: the calls the matrix ticks, for each space.
            if (BedheadServices.RowOf(room) is { } row)
            {
                var spaces = row.PerRoom ? 1 : Math.Min(Math.Max(beds, 1), row.Most);
                void Count(bool asked, Func<ComponentType, bool> kind, string what, string clause)
                {
                    if (!asked) return;
                    var have = here.Count(entry => kind(entry.Type));
                    if (have >= spaces) return;
                    var has = have == 0 && spaces == 1 ? $"it has no {what}" : $"it has {have} {what}{(have == 1 ? string.Empty : "s")} for {spaces} {row.Per}{(spaces == 1 ? string.Empty : "s")}";
                    Say($"{has} - {Htm} ({clause}) suggests one for {(row.PerRoom ? row.Name : $"each {row.Per} of {row.Name}")}, as its matrix of bedhead services has it");
                }

                Count(row.Nurse, Patient, "nurse call", "chapter 15, 10.10, 10.12");
                Count(row.Staff, Staff, "staff emergency call", "chapter 15, 10.23");
                Count(row.Cardiac, Cardiac, "cardiac call", "chapter 15, 9.1");
                Count(row.Attack, Attack, "intruder or attack alarm", "chapter 15, 9.5, 9.8");
            }

            // 10.11, 10.14, 10.19: a lamp outside and above the door of a room calls are made from - a toilet alarm kit brings its own; an inner
            // room, such as an en-suite, may share the lamp over the door of the room it opens off.
            var calls = here.Where(entry => Lit(entry.Type)).ToList();
            if (calls.Count > 0 && !here.Any(entry => entry.Type.Form == ComponentForm.AssistanceAlarm) && DoorPoints(room) is { Count: > 0 } doors)
            {
                var inner = (Circulation.DoorsOf(document, room) ?? []).All(entry => entry.Other is { } other && other != room && !Passage(other));
                var by = inner
                    ? doors.Concat((Circulation.DoorsOf(document, room) ?? []).Select(entry => entry.Other).OfType<Room>().Distinct().SelectMany(DoorPoints)).ToList()
                    : doors;
                if (!lamps.Any(lamp => lamp.Piece.LevelId == room.LevelId && by.Any(point => point.DistanceTo(lamp.Piece.Location) <= ByDoor + 0.5)))
                    Say($"its calls have no lamp over its door - {Htm} (10.11, 10.14) asks a lamp outside and above the door of a room calls are made from, lit steady for a call "
                        + "and flashing for an emergency, to lead staff to it");
            }

            // 10.11, 10.16, 10.21: an indicator, with its tone, at the staff communications base - one on the storey, so the lamps lead from it.
            var patientCord = BedheadServices.PatientSanitary(room) && here.Any(entry => entry.Type.Form == ComponentForm.AssistanceAlarm);
            if ((calls.Count > 0 || patientCord) && !panels.Contains(room.LevelId) && told.Add(room.LevelId.ToString()))
                Say($"its calls show at no staff communications base on its storey - {Htm} (10.11, 10.16, 10.21) asks a call to show, by lamp or display and a tone that is never "
                    + "switched off, at the staff base, the lamps along the route leading staff from there to the call");

            // 3.17: a patient's sanitary space's call reset near its entrance door, for clinical staff to work as they come in.
            if (BedheadServices.PatientSanitary(room) && (patientCord || here.Any(entry => Patient(entry.Type))) && DoorPoints(room) is { Count: > 0 } entrances)
            {
                var resets = here.Where(entry => Reset(entry.Type)).Select(entry => entrances.Min(point => point.DistanceTo(entry.Piece.Location))).ToList();
                if (resets.Count == 0)
                    Say($"its call has no reset unit by its door - {Htm} (3.17) asks a patient's sanitary space's call reset near its entrance door, for clinical staff to work "
                        + "as they come in, so the call is answered even if made by accident");
                else if (resets.Min() > ByDoor + 0.5)
                    Say($"its call reset unit is {resets.Min():0} mm from its door - {Htm} (3.17) asks a patient's sanitary space's call reset near its entrance door, for "
                        + "clinical staff to work as they come in, so the call is answered even if made by accident");
            }

            found.AddRange(said.Select(text => (room, text)));
        }

        return found;
    }
}
