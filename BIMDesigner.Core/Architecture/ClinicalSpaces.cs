using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// Healthcare premises' generic clinical and clinical support spaces by Health Building Note 00-03 (2013): consulting rooms around 12 m², 8
/// at the least (3.1), combined consulting/examination rooms 16 m² and separate examination rooms 12 (Figure 4) - no door between two
/// examination rooms (3.4), a clinical wash-hand basin in a consulting/examination room (3.23, 3.60); a multi-bed room of four beds at most
/// (2.12); meeting rooms 2 m² a place (4.17); recovery/assessment rooms 9 m² a couch and 4 for clinical support (5.8); seated recovery areas
/// 1.5 m² a chair and daylit (5.29, 5.31); children's play areas 2 m² a child, 6 at least (7.5); baby feeding rooms with a hand-wash basin
/// (7.8); waiting areas by Table 1 - 1.5 m² an ambulant place, 3 a wheelchair place for a tenth of them, 2 m² a child for a tenth of them,
/// three at least - and daylit (7.26, 7.29, 7.30).
/// </summary>
public static class ClinicalSpaces
{
    private const string Hbn = "Health Building Note 00-03";

    /// <summary>A consulting room's areas, m² (3.1): around 12 for flexibility, 8 the absolute minimum; a combined consulting/examination room's 16 and a separate examination room's 12 (Figure 4).</summary>
    public const double Consulting = 12, ConsultingLeast = 8, Combined = 16, Examination = 12;

    /// <summary>The most beds a multi-bed room should hold (2.12).</summary>
    public const int MostBeds = 4;

    /// <summary>A meeting room's area a place, m² (4.17).</summary>
    public const double MeetingPlace = 2;

    /// <summary>A recovery/assessment room's area a couch or reclining chair, and for its clinical support, m² (5.8).</summary>
    public const double Couch = 9, Support = 4;

    /// <summary>A seated recovery area's area an easy chair, m² (5.31).</summary>
    public const double EasyChair = 1.5;

    /// <summary>A children's play area's area a child and its least, m² (7.5).</summary>
    public const double Child = 2, PlayLeast = 6;

    /// <summary>A waiting area's allowances (7.29, 7.30): m² an ambulant place and a wheelchair place - a tenth of the places - and a child, a tenth of them, three at least.</summary>
    public const double Ambulant = 1.5, Wheelchair = 3;

    public static bool Applies(BimDocument document) => HealthCirculation.Applies(document);

    private static bool Named(Room room, params string[] some) => some.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>A waiting area's allowance for so many places, m² (7.29, 7.30, Table 1): 22.5 for 10, 39 for 20, 55.5 for 30, 74 for 40.</summary>
    public static double Waiting(int places)
    {
        var wheelchairs = (int)Math.Ceiling(places / 10.0 - 1e-9);
        var children = Math.Max(3, (int)Math.Ceiling(places / 10.0 - 1e-9));
        return Ambulant * (places - wheelchairs) + Wheelchair * wheelchairs + Child * children;
    }

    /// <summary>What a room is, of the spaces this note sizes, by its name; none for another.</summary>
    public static string? KindOf(Room room)
    {
        if (Hospitals.HazardRoom(room) && !Named(room, "feeding") || Hospitals.Lobby(room) || Named(room, "office", "store", "corridor")) return null;
        var consulting = Named(room, "consulting", "consultation", "consult room");
        if (consulting && Named(room, "exam")) return "consulting/examination room";
        if (consulting) return "consulting room";
        if (Named(room, "examination") && !Named(room, "physical therapy", "physiotherapy")) return "examination room";
        if (Named(room, "baby feeding", "infant feeding", "breastfeeding", "breast feeding", "feeding room")) return "baby feeding room";
        if (Named(room, "play area", "play room", "playroom")) return "children's play area";
        if (Named(room, "seated recovery", "discharge lounge")) return "seated recovery area";
        if (Named(room, "recovery", "assessment room") && !Named(room, "sedation")) return "recovery/assessment room";
        if (Named(room, "waiting")) return "waiting area";
        if (Named(room, "meeting")) return "meeting room";
        return null;
    }

    private static string Label(Room room) => $"{room.Name} {room.Number}".Trim();

    private static string Places(int count, string what) => $"{count} {what}{(count == 1 ? string.Empty : what.EndsWith("ch", StringComparison.Ordinal) ? "es" : "s")}";

    /// <summary>What a healthcare building's generic clinical and clinical support spaces fall short of, as Health Building Note 00-03 asks - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return [];
        var found = new List<(Room, string)>();
        var outlines = document.All<Room>().Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3).ToDictionary(entry => entry.Room, entry => (IReadOnlyList<Point2D>)entry.Boundary.Polygon);
        int Count(Room room, Func<ComponentType, bool> which) =>
            document.All<Component>().Count(piece => document.FindType<ComponentType>(piece.TypeId) is { } type && which(type) && RoomsOf.Holds(document, room, outlines[room], piece));
        bool Daylit(Room room) => WindowRules.Of(document, room, outlines[room]).Windows.Count > 0;

        foreach (var (room, outline) in outlines.OrderBy(entry => entry.Key.Number, NaturalOrder.Instance).ThenBy(entry => entry.Key.Name, StringComparer.Ordinal))
        {
            var area = Polygon2D.Area(outline) / 1e6;

            // 2.12: a multi-bed room of four beds at most, in-patients' or critical care's.
            if (Hospitals.Is(document) && (InPatientRooms.Bedroom(room) || CriticalCare.BedArea(room)))
            {
                var beds = CareHomes.BedsIn(document, room) is > 0 and var drawn ? drawn : InPatientRooms.IsSingle(room, 0) ? 1 : room.OccupantCount;
                if (beds > MostBeds)
                    found.Add((room, $"it holds {beds} beds - {Hbn} (2.12) prefers {MostBeds} at most in a multi-bed room, for better separation of the sexes, privacy and dignity"));
                continue;
            }

            switch (KindOf(room))
            {
                case "consulting room" when area < Consulting - 0.05:
                    found.Add((room, area < ConsultingLeast - 0.05
                        ? $"it is {area:0.0} m² - {Hbn} (3.1) gives a consulting room {ConsultingLeast:0} m² at the absolute least, and around {Consulting:0} m² for future flexibility"
                        : $"it is {area:0.0} m² - {Hbn} (3.1) asks a standard consulting room around {Consulting:0} m², for future flexibility; {ConsultingLeast:0} m² is the absolute minimum"));
                    break;

                case "consulting/examination room":
                    if (area < Combined - 0.05)
                        found.Add((room, $"it is {area:0.0} m² - {Hbn} (3.3, Figure 4) gives a combined consulting/examination room {Combined:0} m², its couch reached from both sides"));
                    if (Count(room, type => type.Form == ComponentForm.Basin) == 0)
                        found.Add((room, $"it has no clinical wash-hand basin - {Hbn} (3.23, 3.60) asks one in a consulting/examination room, easily reached from both its consultation and its examination areas"));
                    break;

                case "examination room":
                    if (area < Examination - 0.05)
                        found.Add((room, $"it is {area:0.0} m² - {Hbn} (3.3, Figure 4) gives a separate examination room {Examination:0} m²"));
                    // Said once, on the first of the two by its name and number.
                    foreach (var other in (Circulation.DoorsOf(document, room) ?? []).Select(entry => entry.Other).OfType<Room>()
                                 .Where(other => other != room && KindOf(other) == "examination room" && string.CompareOrdinal(Label(room), Label(other)) < 0).Distinct())
                        found.Add((room, $"a door joins it to {Label(other)} - {Hbn} (3.4) asks no adjoining doors between examination rooms, for patients' privacy"));
                    break;

                case "meeting room" when room.OccupantCount > 0 && area < MeetingPlace * room.OccupantCount - 0.05:
                    found.Add((room, $"it is {area:0.0} m² for {Places(room.OccupantCount, "place")} - {Hbn} (4.17) sizes a meeting room at {MeetingPlace:0} m² a stacking chair, 4 a wheelchair place: {MeetingPlace * room.OccupantCount:0.0} m²"));
                    break;

                case "recovery/assessment room":
                {
                    var couches = Count(room, type => type.Form == ComponentForm.Bed || type.Name.Contains("couch", StringComparison.OrdinalIgnoreCase) || type.Name.Contains("trolley", StringComparison.OrdinalIgnoreCase));
                    var count = couches > 0 ? couches : room.OccupantCount;
                    if (count > 0 && area < Couch * count + Support - 0.05)
                        found.Add((room, $"it is {area:0.0} m² for {Places(count, "couch")} - {Hbn} (5.8) sizes a recovery/assessment room at {Couch:0} m² a couch or reclining chair and 4 to 6 m² for clinical support: {Couch * count + Support:0.0} m²"));
                    break;
                }

                case "seated recovery area":
                    if (room.OccupantCount > 0 && area < EasyChair * room.OccupantCount - 0.05)
                        found.Add((room, $"it is {area:0.0} m² for {Places(room.OccupantCount, "easy chair")} - {Hbn} (5.31) sizes a seated recovery area at {EasyChair:0.0} m² an easy chair, 3 a wheelchair space: {EasyChair * room.OccupantCount:0.0} m²"));
                    if (!Daylit(room))
                        found.Add((room, $"it has no window - {Hbn} (5.29) asks natural light in a seated recovery area"));
                    break;

                case "children's play area":
                {
                    var asked = Math.Max(PlayLeast, Child * room.OccupantCount);
                    if (area < asked - 0.05)
                        found.Add((room, $"it is {area:0.0} m²{(room.OccupantCount > 0 ? $" for {room.OccupantCount} {(room.OccupantCount == 1 ? "child" : "children")}" : string.Empty)} - {Hbn} (7.5) sizes a children's play area at {Child:0} m² a child, {PlayLeast:0} m² at least: {asked:0.0} m²"));
                    break;
                }

                case "baby feeding room" when Count(room, type => type.Form == ComponentForm.Basin) == 0:
                    found.Add((room, $"it has no hand-wash basin - {Hbn} (7.8) asks a baby feeding room comfortable seating and a hand-wash basin with non-touch taps"));
                    break;

                case "waiting area":
                    if (room.OccupantCount > 0 && area < Waiting(room.OccupantCount) - 0.05)
                        found.Add((room, $"it is {area:0.0} m² for {Places(room.OccupantCount, "place")} - {Hbn} (7.29, 7.30, Table 1) sizes a waiting area at {Ambulant:0.0} m² an ambulant place and {Wheelchair:0} a wheelchair place - a tenth of them - with a children's play area of {Child:0} m² a child for a tenth, three at least: {Waiting(room.OccupantCount):0.0} m²"));
                    if (!Daylit(room))
                        found.Add((room, $"it has no window - {Hbn} (7.26) asks natural light in a waiting area"));
                    break;
            }
        }

        return found;
    }
}
