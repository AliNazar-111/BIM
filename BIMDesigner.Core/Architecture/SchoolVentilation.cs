using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Energy;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A school's ventilation (round 196), by Building Bulletin 101, Guidelines on ventilation, thermal comfort and indoor air quality in schools
/// (2018) - the way Approved Document F's section 1 is met for a school.
///
/// Each teaching and learning space - its room placed by its name as Building Bulletin 93's rows place it (SchoolAcoustics): a classroom, a
/// nursery room, a music room, a laboratory, a workshop, an ICT or art room, a library, a study or lecture room, a drama studio:
///
/// Openable windows sized for summertime, their effective area 3% of its floor at least, as 7.6 has it in the absence of detailed thermal
/// modelling - mechanical ventilation never the sole means of it. Each window's opening lights' equivalent area read off Approved Document O's
/// Appendix D tables (Overheating) and made an effective area by the sharp-edged orifice's discharge coefficient, 0.61, as Annex D defines the
/// one by the other.
///
/// Where it is ventilated mechanically - supply terminals with a rated airflow in it, or a ventilation system's supply to it - outdoor air for a
/// daily average of CO2 under 1000 ppm (2.4): Annex A puts that at 8 to 9 l/s a person for a classroom of 30 pupils and 2 staff, so 8 l/s for
/// each of its occupants - its occupant count, or the 32. A naturally ventilated room's 1500 ppm turns on the weather and its openings' use,
/// and is not worked out here.
///
/// A practical space's extract for normal experimental conditions (5.4, Table 52): a laboratory or preparation room 7.5 l/s a square metre under
/// 37 m², 4 over 70, 11.42 less 0.106 times its area between - 278 l/s in all; an art room and a workshop 2.5 l/s a square metre - by fans and
/// extract terminals in it, and its ventilation system's extract.
///
/// Not done: adaptive thermal comfort and overheating (7.6, 7.7: dynamic thermal modelling to CIBSE's weather files); cold draughts (7.3);
/// local exhaust ventilation and fume cupboards; the chemistry store's 2 air changes; roof windows' share of the opening area.
/// </summary>
public static class SchoolVentilation
{
    /// <summary>Summertime openings as a share of the floor; outdoor air a person mechanically, l/s; a classroom's occupants; the sharp-edged orifice's discharge coefficient.</summary>
    public const double OpeningShare = 0.03, PerPerson = 8, Discharge = 0.61;

    public const int ClassOccupants = 32;

    private static readonly HashSet<string> Taught = new(StringComparer.Ordinal)
    {
        "primary classroom", "secondary classroom", "nursery school room", "open plan teaching area", "open plan resource or breakout area", "primary music room",
        "secondary music classroom", "practice room", "ensemble room", "lecture room", "library", "library quiet study area", "study room", "science laboratory",
        "design and technology workshop", "design and technology, ICT or art room", "drama studio", "SEN calming room"
    };

    /// <summary>Whether a room of a school is a teaching and learning space, as BB 101's 2.4 means it.</summary>
    public static bool Teaching(BimDocument document, Room room) => SchoolAcoustics.KindOf(document, room) is { } kind && Taught.Contains(kind.Name);

    /// <summary>Table 52: a practical space's least extract, l/s a square metre, by its kind and floor, m²; none for any other room.</summary>
    public static double? Exhaust(string kind, string name, double area) =>
        kind == "science laboratory" || name.Contains("prep", StringComparison.OrdinalIgnoreCase) && name.Contains("lab", StringComparison.OrdinalIgnoreCase)
            ? area > 70 ? 4 : area >= 37 ? 11.42 - 0.106 * area : 7.5
            : kind == "design and technology workshop" || name.Contains("art", StringComparison.OrdinalIgnoreCase) && kind == "design and technology, ICT or art room" ? 2.5
            : null;

    /// <summary>A window's effective area open, m²: its opening lights' equivalent area by Approved Document O's Appendix D, times 0.61.</summary>
    public static double Effective(BimDocument document, Window window) =>
        Discharge * Overheating.Lights(document, window).Sum(light => Overheating.EquivalentArea(light.Hinge, light.Across, light.Angle));

    /// <summary>What a school's rooms fall short of in ventilation, as BB 101 asks - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Schools.Is(document)) return Array.Empty<(Room, string)>();
        var found = new List<(Room, string)>();
        var air = Mep.Ventilation.Rooms(document);
        foreach (var room in document.All<Room>())
        {
            if (SchoolAcoustics.KindOf(document, room) is not { } kind || room.GetBoundary(document) is not { IsEnclosed: true } boundary || boundary.Polygon.Count < 3) continue;
            var floor = boundary.Area / 1e6;
            var pieces = document.All<Component>().Where(piece => RoomsOf.Holds(document, room, boundary.Polygon, piece))
                .Select(piece => document.FindType<ComponentType>(piece.TypeId)).OfType<ComponentType>().ToList();
            var system = air.FirstOrDefault(each => ReferenceEquals(each.Room, room));

            if (Taught.Contains(kind.Name))
            {
                // 7.6: openable windows for summertime, 3% of the floor in effective area.
                var (windows, _) = WindowRules.Of(document, room, boundary.Polygon);
                var effective = windows.Sum(entry => Effective(document, entry.Window));
                if (effective < OpeningShare * floor - 1e-6)
                    found.Add((room, $"its windows open {effective:0.00} m² in effective area - Building Bulletin 101 (7.6) asks a {kind.Name}'s openable windows or vents for summertime {OpeningShare:P0} of its {floor:0.0} m² floor at least, {OpeningShare * floor:0.00} m², where it is not modelled: its opening lights' equivalent area by Approved Document O's Appendix D, times 0.61 (Annex D)"));

                // 2.4 and Annex A: mechanically, 8 l/s a person for a daily average under 1000 ppm.
                var rated = pieces.Where(type => type is { Form: ComponentForm.SupplyTerminal, RatedAirflow: > 0 }).Sum(type => type.RatedAirflow);
                var supply = Math.Max(rated, system is null ? 0 : Math.Max(system.Supply, system.SupplyHigh));
                if (supply > 0)
                {
                    var people = room.OccupantCount > 0 ? room.OccupantCount : ClassOccupants;
                    if (supply < PerPerson * people - 0.05)
                        found.Add((room, $"its mechanical ventilation supplies {supply:0} l/s for {people} people{(room.OccupantCount > 0 ? string.Empty : $", {ClassOccupants} taken - 30 pupils and 2 staff")} - Building Bulletin 101 (2.4) asks a daily average of CO2 under 1000 ppm in a mechanically ventilated teaching space, which its Annex A puts at 8 to 9 l/s a person: {PerPerson * people:0} l/s at least"));
                }
            }

            // 5.4, Table 52: a practical space's extract.
            if (Exhaust(kind.Name, room.Name, floor) is { } rate)
            {
                var fans = pieces.Where(type => type.Form is ComponentForm.ExtractFan or ComponentForm.ExtractTerminal)
                    .Sum(type => Math.Max(Math.Max(type.ExtractRate, type.ContinuousRate), type.Form == ComponentForm.ExtractTerminal ? type.RatedAirflow : 0));
                var extract = fans + (system is null ? 0 : Math.Max(system.Extract, system.ExtractHigh));
                if (extract < rate * floor - 0.05)
                    found.Add((room, $"its extract is {extract:0} l/s - Building Bulletin 101 (5.4, Table 52) asks {(rate == 4 || rate == 7.5 || rate == 2.5 ? $"{rate:0.0#} l/s a square metre" : $"11.42 less 0.106 times its area, {rate:0.00} l/s a square metre,")} of a {(kind.Name == "science laboratory" ? "laboratory or preparation room" : kind.Name == "design and technology workshop" ? "workshop" : "art room")} for normal experimental conditions: {rate * floor:0} l/s for its {floor:0.0} m²"));
            }
        }

        return found;
    }
}
