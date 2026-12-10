using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A healthcare building's infection prevention and control by Health Building Note 00-09 (2013): clinical wash-hand basins in clinical rooms
/// without a plug or an overflow (3.30 to 3.32); no carpet in clinical rooms, utilities and sanitary rooms (3.82, 3.92, 3.115); no hot-air hand
/// dryer in a clinical area or by where patients sleep (3.60, 3.99); a dirty utility's clinical basin, slop hopper and separate sink (3.72), a
/// treatment room's clinical basin (3.81), a cleaners' room's sink and slop hopper or janitorial unit and wash-hand basin (3.89), a ward
/// kitchen's own wash-hand basin (3.147); an emergency department's isolation room (3.21), an in-patient storey's waste hold (3.155), and a
/// store for beds, hoists and other large equipment (3.103).
/// </summary>
public static class InfectionControl
{
    private const string Hbn = "Health Building Note 00-09";

    public static bool Applies(BimDocument document) => HealthCirculation.Applies(document);

    private static bool Has(string name, params string[] some) => some.Any(word => name.Contains(word, StringComparison.OrdinalIgnoreCase));

    private static bool Named(Room room, params string[] some) => HealthNames.Named(room, some);

    /// <summary>What a room has none of, as said: no a; no a, and no b; no a, no b, and no c.</summary>
    private static string None(IReadOnlyList<string> missing) =>
        missing.Count == 1 ? $"no {missing[0]}" : $"{string.Join(", ", missing.Take(missing.Count - 1).Select(each => $"no {each}"))}, and no {missing[^1]}";

    /// <summary>A clinical wash-hand basin, by its name: clinical, or with no plug.</summary>
    public static bool ClinicalBasin(ComponentType type) => type.Form == ComponentForm.Basin && Has(type.Name, "clinical", "no plug");

    /// <summary>A disposal unit for body fluids, by its name: a slop hopper, macerator or bedpan disposal unit.</summary>
    public static bool Disposal(ComponentType type) => Has(type.Name, "slop hopper", "macerator", "disposal unit", "bedpan");

    /// <summary>A janitorial sink or unit, by its name: a cleaner's sink with its own slop hopper.</summary>
    public static bool Janitorial(ComponentType type) => Has(type.Name, "janitorial");

    /// <summary>A sink for washing equipment: a sink, not a slop hopper or a janitorial unit.</summary>
    private static bool Sink(ComponentType type) => (type.Form == ComponentForm.Sink || Has(type.Name, "sink")) && !Disposal(type) && !Janitorial(type);

    /// <summary>A hot-air hand dryer - not a paper towel dispenser.</summary>
    public static bool HotAir(ComponentType type) => type.Form == ComponentForm.HandDryer && !Has(type.Name, "paper", "towel");

    /// <summary>A dirty utility, by its name.</summary>
    public static bool DirtyUtility(Room room) => Named(room, "dirty utility", "sluice");

    /// <summary>A cleaners' room, by its name.</summary>
    public static bool Cleaners(Room room) => Named(room, "cleaner", "domestic services room", "dsr");

    /// <summary>A treatment room, by its name.</summary>
    public static bool Treatment(Room room) => Named(room, "treatment room", "treatment cubicle", "procedure room") && !Named(room, "water");

    /// <summary>A clinical room, where clinical care or procedures happen: a bed area, a theatre, a treatment, consulting or examination room, a utility.</summary>
    public static bool Clinical(Room room) =>
        MedicalGases.ProvisionOf(room) is not null || Treatment(room) || DirtyUtility(room) || Named(room, "clean utility", "clinical room")
        || ClinicalSpaces.KindOf(room) is "consulting room" or "consulting/examination room" or "examination room" or "recovery/assessment room";

    /// <summary>A ward kitchen or pantry, by its name - a staff kitchen too.</summary>
    private static bool Kitchen(Room room) => Named(room, "kitchen", "pantry", "beverage");

    private static bool Emergency(Room room) => Named(room, "emergency", "a&e", "a & e", "accident", "majors", "minors", "resus") && !Named(room, "exit", "escape", "lighting", "stair");

    /// <summary>What a healthcare building's rooms fall short of for infection prevention and control, as Health Building Note 00-09 asks - said of a room.</summary>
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
        List<ComponentType> In(Room room) => pieces.Where(entry => RoomsOf.Holds(document, room, outlines[room], entry.Piece)
                                                                   || entry.Type.IsHosted && entry.Piece.LevelId == room.LevelId
                                                                   && new[] { new Vector2D(60, 0), new Vector2D(-60, 0), new Vector2D(0, 60), new Vector2D(0, -60) }
                                                                       .Any(nudge => Polygon2D.Contains(outlines[room], entry.Piece.Location + nudge)))
            .Select(entry => entry.Type).ToList();
        bool Asleep(Room room) => InPatientRooms.Bedroom(room) || CriticalCare.BedArea(room);

        foreach (var room in ordered)
        {
            var fitted = In(room);
            var clinical = Clinical(room);
            var sanitary = InPatientRooms.Sanitary(room) || fitted.Any(type => Bathrooms.IsWc(type) || type.Form is ComponentForm.Bath or ComponentForm.Shower);

            // 3.30 to 3.32: a clinical room's basins clinical ones - no plug, no recess for one, no overflow.
            if (clinical && fitted.Where(type => type.Form == ComponentForm.Basin && !ClinicalBasin(type)).Select(type => type.Name).Distinct().ToList() is { Count: > 0 } plain)
                found.Add((room, $"its basin, {string.Join(", ", plain)}, is not a clinical wash-hand basin - {Hbn} (3.30 to 3.32) asks clinical wash-hand basins wall-mounted with concealed fixings, with no plug, no recess for one and no overflow"));

            // 3.82, 3.92, 3.115: no carpet where body fluids may be spilt or the floor is wet (3.114 is the floor's slip resistance).
            if ((clinical || sanitary || Cleaners(room)) && Has(room.FloorFinish, "carpet"))
                found.Add((room, $"its floor is {room.FloorFinish} - {Hbn} ({(sanitary ? "3.92, 3.115" : "3.82, 3.92, 3.115")}) asks no carpet where body fluids may be spilt or the floor is wet: a sealed, impervious floor, coved to the walls (3.110)"));

            // 3.60, 3.99: no hot-air hand dryer in a clinical area, nor by where patients sleep.
            if (fitted.Any(HotAir))
            {
                var beside = (Circulation.DoorsOf(document, room) ?? []).Select(entry => entry.Other).OfType<Room>().FirstOrDefault(Asleep);
                if (clinical)
                    found.Add((room, $"it has a hot-air hand dryer - {Hbn} (3.60) asks none in clinical areas, being noisy and disturbing the air: paper towels"));
                else if (beside is not null)
                    found.Add((room, $"it has a hot-air hand dryer and opens off the {beside.Name} - {Hbn} (3.99) asks none in or beside where patients may be sleeping: paper towels"));
            }

            // 3.72: a dirty utility's clinical basin, slop hopper and separate sink.
            if (DirtyUtility(room))
            {
                var missing = new List<string>();
                if (!fitted.Any(ClinicalBasin)) missing.Add("clinical wash-hand basin");
                if (!fitted.Any(Disposal)) missing.Add("slop hopper or macerator");
                if (!fitted.Any(Sink)) missing.Add("sink for washing equipment");
                if (missing.Count > 0)
                    found.Add((room, $"it has {None(missing)} - {Hbn} (3.72) asks a dirty utility a clinical wash-hand basin, a slop hopper for body fluids and a separate sink for decontaminating equipment"));
            }

            // 3.81: a treatment room's clinical basin.
            if (Treatment(room) && !fitted.Any(ClinicalBasin))
                found.Add((room, $"it has no clinical wash-hand basin - {Hbn} (3.81) asks a treatment room one"));

            // 3.89: a cleaners' room's sink and slop hopper or janitorial unit, and a wash-hand basin.
            if (Cleaners(room))
            {
                var missing = new List<string>();
                if (!fitted.Any(Janitorial) && !(fitted.Any(Sink) && fitted.Any(Disposal))) missing.Add("janitorial unit or sink with a slop hopper");
                if (!fitted.Any(type => type.Form == ComponentForm.Basin)) missing.Add("wash-hand basin");
                if (missing.Count > 0)
                    found.Add((room, $"it has {None(missing)} - {Hbn} (3.89) asks a cleaners' room a sink and a slop hopper or a janitorial unit, reached freely, as well as a wash-hand basin"));
            }

            // 3.147: a ward kitchen's own wash-hand basin for its staff.
            if (Kitchen(room) && fitted.Any(type => type.Form == ComponentForm.Sink) && !fitted.Any(type => type.Form == ComponentForm.Basin))
                found.Add((room, $"it has a sink and no wash-hand basin - {Hbn} (3.147) asks a ward kitchen a separate wash-hand basin for its staff, with non-touch taps, liquid soap and paper towels"));
        }

        // 3.21: an emergency department's room for patients with a known or suspected infectious disease.
        if (ordered.FirstOrDefault(Emergency) is { } emergency && !ordered.Any(room => Named(room, "isolation", "infectious")))
            found.Add((emergency, $"the emergency department has no isolation room - {Hbn} (3.21) asks a dedicated room for patients with a known or suspected infectious disease, under negative pressure with an en-suite where airborne isolation is needed"));

        // 3.155: each storey of in-patient beds its secure hold for waste; 3.103: a store for beds, hoists and other large equipment.
        foreach (var storey in ordered.Where(Asleep).GroupBy(room => room.LevelId))
            if (!ordered.Any(room => room.LevelId == storey.Key && Named(room, "disposal", "waste")))
                found.Add((storey.First(), $"there is no disposal hold on its storey - {Hbn} (3.155) asks secure storage for waste at the entrance to each ward, reached from the ward and the hospital corridor"));
        if (ordered.FirstOrDefault(Asleep) is { } ward && !ordered.Any(room => Named(room, "equipment store", "equipment library", "equipment bay", "bed store", "hoist store", "equipment storage", "bed and equipment")))
            found.Add((ward, $"there is no store for large equipment - {Hbn} (3.103) asks one for beds, mattresses, hoists, wheelchairs and trolleys not in use, kept out of the clinical areas"));

        return found;
    }
}
