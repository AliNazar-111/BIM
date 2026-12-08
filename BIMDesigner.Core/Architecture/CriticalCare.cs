using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A hospital's critical care unit by Health Building Note 04-02 (2013), for patients at levels 2 and 3: its bed spaces - 25.5 m² each (4.14),
/// a clinical wash-hand basin each (4.3), daylight (4.15), a 3 m ceiling (4.17) and, in a multi-bed area, a 2.5 m circulation space at each
/// bed's foot (6.10); its single-bed rooms rectangular and entered a door and a half wide (6.5); its isolation rooms entered through a gowning
/// lobby with a balanced supply and extract (6.4, 6.6), a fifth of its beds at least (6.9); an interview room (6.14), an ice-making machine bay
/// (7.1) and a clinical equipment decontamination room (7.6). Neonatal and paediatric critical care are other notes' and are left alone.
/// </summary>
public static class CriticalCare
{
    private const string Hbn = "Health Building Note 04-02";

    /// <summary>A bed space's least area, m² (4.14); the example isolation room is 26.0, 5450 by 4800 (Figure 5).</summary>
    public const double BedSpace = 25.5;

    /// <summary>A multi-bed area's bed space, mm: 5500 deep from the bed's head as Figure 6 draws it, and wide enough to make 25.5 m².</summary>
    public const double SpaceDepth = 5500, SpaceWidth = BedSpace * 1e6 / SpaceDepth;

    /// <summary>The unobstructed circulation space at the foot of each bed space in a multi-bed area, mm (6.10).</summary>
    public const double FootClear = 2500;

    /// <summary>The ceiling height recommended in bed areas, mm (4.17).</summary>
    public const double Ceiling = 3000;

    /// <summary>A single-bed room's entrance, a door and a half (6.5): 1500 wide, a 1000 leaf and its half.</summary>
    public const double Entrance = 1500;

    /// <summary>The least share of a unit's beds in isolation rooms (6.9).</summary>
    public const double Isolated = 0.2;

    public static bool Applies(BimDocument document) => Hospitals.Is(document) && Circulation.Applies(document);

    private static bool Named(Room room, params string[] some) => some.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase));

    private static bool Word(Room room, params string[] some)
    {
        var words = Toilets.WordsOf(room.Name);
        return some.Any(words.Contains);
    }

    /// <summary>A room of a critical care unit, by its name: critical, intensive or high dependency care, an ICU, ITU or HDU - not a neonatal or children's one.</summary>
    public static bool Unit(Room room) =>
        (Named(room, "critical care", "intensive care", "intensive therapy", "high dependency") || Word(room, "icu", "itu", "hdu"))
        && !Named(room, "neonatal", "paediatric", "pediatric", "children", "special care baby") && !Word(room, "nicu", "picu", "scbu");

    /// <summary>A critical care unit's bed area: a single-bed room or a multi-bed bay - not its lobbies, bases, stores, utilities or staff rooms.</summary>
    public static bool BedArea(Room room) =>
        Unit(room) && !Hospitals.HazardRoom(room) && Hospitals.Department(room) is null && !Hospitals.Lobby(room) && !InPatientRooms.Sanitary(room)
        && !Named(room, "office", "station", "base", "reception", "corridor", "utility", "interview", "seminar", "meeting", "waiting", "rest room", "staff", "relatives",
            "decontamination", "ice-making", "ice machine", "parking", "workshop", "servicing", "testing", "entrance", "admin", "kitchen", "store", "trolley");

    /// <summary>A bed's space in a multi-bed area (4.14, Figure 6): 4636 wide about its middle and 5500 deep from its head, 25.5 m².</summary>
    public static IReadOnlyList<Point2D> SpaceOf(Component bed, ComponentType type) =>
        ComponentModel.FrameOf(bed, 0).Outline(-SpaceWidth / 2, SpaceWidth / 2, -type.Depth / 2, -type.Depth / 2 + SpaceDepth);

    /// <summary>The circulation space at the foot of a bed's space (6.10): as wide as the space and 2500 deep beyond it.</summary>
    public static IReadOnlyList<Point2D> FootOf(Component bed, ComponentType type) =>
        ComponentModel.FrameOf(bed, 0).Outline(-SpaceWidth / 2, SpaceWidth / 2, -type.Depth / 2 + SpaceDepth, -type.Depth / 2 + SpaceDepth + FootClear);

    /// <summary>Whether an outline is a rectangle: its area within 2% of the box about it, squared to its longest side.</summary>
    public static bool Rectangular(IReadOnlyList<Point2D> outline)
    {
        var (from, to) = Enumerable.Range(0, outline.Count).Select(i => (outline[i], outline[(i + 1) % outline.Count])).MaxBy(side => side.Item1.DistanceTo(side.Item2));
        var length = from.DistanceTo(to);
        if (length < 1) return false;
        var (ux, uy) = ((to.X - from.X) / length, (to.Y - from.Y) / length);
        var along = outline.Select(p => p.X * ux + p.Y * uy).ToList();
        var across = outline.Select(p => -p.X * uy + p.Y * ux).ToList();
        return Polygon2D.Area(outline) >= 0.98 * (along.Max() - along.Min()) * (across.Max() - across.Min());
    }

    private static double AreaOf(IEnumerable<PolygonBoolean.Region> regions) => regions.Sum(region => region.Area);

    private static string Label(Room room) => $"{room.Name} {room.Number}".Trim();

    /// <summary>What a hospital's critical care unit falls short of, as Health Building Note 04-02 asks - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return [];
        var found = new List<(Room, string)>();
        var outlines = document.All<Room>().Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3).ToDictionary(entry => entry.Room, entry => (IReadOnlyList<Point2D>)entry.Boundary.Polygon);
        var areas = new List<(Room Room, int Beds, bool Isolation)>();

        foreach (var (room, outline) in outlines.Where(entry => BedArea(entry.Key)).OrderBy(entry => entry.Key.Number, NaturalOrder.Instance).ThenBy(entry => entry.Key.Name, StringComparer.Ordinal))
        {
            var beds = document.All<Component>().Select(piece => (Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId)))
                .Where(entry => entry.Type?.Form == ComponentForm.Bed && RoomsOf.Holds(document, room, outline, entry.Piece)).ToList();
            var single = InPatientRooms.IsSingle(room, beds.Count);
            var count = beds.Count > 0 ? beds.Count : single ? 1 : room.OccupantCount;
            var area = Polygon2D.Area(outline) / 1e6;
            var doors = (Circulation.DoorsOf(document, room) ?? []).Where(entry => entry.Other is not null && entry.Other != room).ToList();
            var entered = doors.Where(entry => !InPatientRooms.Sanitary(entry.Other!)).ToList();
            var lobbied = single && entered.Count > 0 && entered.All(entry => Hospitals.Lobby(entry.Other!));
            areas.Add((room, count, lobbied));

            if (single)
            {
                // 4.14: the room its bed space; 6.5: rectangular, entered a door and a half wide.
                if (area < BedSpace - 0.05)
                    found.Add((room, $"it is {area:0.0} m² - {Hbn} (4.14) asks a critical care bed space {BedSpace:0.0} m² at least, for staff all round the bed, five of them in an emergency, and two visitors; its example isolation room is 26.0 m², 5450 by 4800"));
                if (!Rectangular(outline))
                    found.Add((room, $"it is not a rectangle - {Hbn} (6.5) asks a critical care single-bed room rectangular, not L-shaped"));
                foreach (var (door, other) in entered)
                {
                    if (document.FindType<DoorType>(door.TypeId) is not { } type || door.WidthOf(type) >= Entrance - 0.5
                        || outlines.TryGetValue(other!, out var beyond) && Circulation.IsCorridor(other!, beyond)) continue;
                    found.Add((room, $"its entrance from {Label(other!)} is {door.WidthOf(type):0} wide - {Hbn} (6.5) asks a critical care single-bed room's entrance a door and a half wide at least, {Entrance:0}, for its bed and bulky equipment to pass easily"));
                }
            }
            else if (beds.Count > 0)
            {
                // 4.14, Figure 6: each bed's space inside the room and its own; 6.10: 2.5 m clear at its foot.
                var spaces = beds.Select(entry => SpaceOf(entry.Piece, entry.Type!)).ToList();
                var cut = spaces.Select(space => AreaOf(PolygonBoolean.Combine(space, outline, BooleanOperation.Difference)) / 1e6).ToList();
                if (cut.Count(each => each > 0.1) is var short_ and > 0)
                    found.Add((room, $"the space of {short_} of its {beds.Count} beds, {BedSpace:0.0} m² - {SpaceWidth:0} wide by {SpaceDepth:0} deep from the bed's head, as Figure 6 draws it - runs {cut.Sum():0.00} m² beyond its walls - {Hbn} (4.14) asks each critical care bed space {BedSpace:0.0} m² at least"));
                var shared = 0.0;
                for (var i = 0; i < spaces.Count; i++)
                    for (var j = i + 1; j < spaces.Count; j++) shared += AreaOf(PolygonBoolean.Combine(spaces[i], spaces[j], BooleanOperation.Intersection)) / 1e6;
                if (shared > 0.1)
                    found.Add((room, $"its beds' spaces, {SpaceWidth:0} by {SpaceDepth:0} mm, overlap by {shared:0.00} m² - {Hbn} (4.14) asks each critical care bed space {BedSpace:0.0} m² of its own: beds {SpaceWidth:0} apart, centre to centre"));

                var blocked = 0;
                var outside = 0.0;
                for (var i = 0; i < beds.Count; i++)
                {
                    var foot = FootOf(beds[i].Piece, beds[i].Type!);
                    var beyond = AreaOf(PolygonBoolean.Combine(foot, outline, BooleanOperation.Difference)) / 1e6;
                    var into = spaces.Where((_, j) => j != i).Sum(space => AreaOf(PolygonBoolean.Combine(foot, space, BooleanOperation.Intersection))) / 1e6;
                    if (beyond > 0.1 || into > 0.1)
                    {
                        blocked++;
                        outside += beyond + into;
                    }
                }

                if (blocked > 0)
                    found.Add((room, $"the {FootClear / 1000:0.0} m circulation space at the foot of {(beds.Count == 1 ? "its bed's space" : $"{blocked} of its {beds.Count} beds' spaces")} is cut by its walls or another bed's space, {outside:0.00} m² of it - {Hbn} (6.10) asks a {FootClear / 1000:0.0} m-wide unobstructed circulation space at the foot of each bed space, for infection control and equipment"));
            }
            else if (count > 0 && area < BedSpace * count - 0.05)
                found.Add((room, $"it is {area:0.0} m² for its {count} beds - {Hbn} (4.14) asks each critical care bed space {BedSpace:0.0} m² at least, {BedSpace * count:0.0} m², and a {FootClear / 1000:0.0} m circulation space at their feet (6.10); its example 4-bed bay is 143.0 m²"));

            // 4.3: a clinical wash-hand basin for each bed space.
            var basins = document.All<Component>().Count(piece => document.FindType<ComponentType>(piece.TypeId)?.Form == ComponentForm.Basin && RoomsOf.Holds(document, room, outline, piece));
            if (count > 0 && basins < count)
                found.Add((room, $"it has {basins} clinical wash-hand basin{(basins == 1 ? string.Empty : "s")} for its {count} bed space{(count == 1 ? string.Empty : "s")} - {Hbn} (4.3) asks one in each critical care bed space"));

            // 4.15: daylight.
            if (WindowRules.Of(document, room, outline).Windows.Count == 0)
                found.Add((room, $"it has no window - {Hbn} (4.15) asks all critical care bed spaces natural daylight, with outside views wherever possible"));

            // 4.17: a 3 m ceiling.
            if (RoomHeadroom.Measure(document, room) is { } space && space.Lowest < Ceiling - 0.5)
                found.Add((room, $"its ceiling is {space.Lowest:0} high at its lowest - {Hbn} (4.17) recommends {Ceiling / 1000:0} m in critical care bed areas, for ceiling pendants and hoists"));

            // 6.4, 6.6: an isolation room entered through its gowning lobby, supplied and extracted in balance.
            if (single && Named(room, "isolation"))
            {
                var through = entered.Where(entry => !Hospitals.Lobby(entry.Other!)).Select(entry => Label(entry.Other!)).Distinct().ToList();
                if (through.Count > 0)
                    found.Add((room, $"it is entered from {string.Join(", ", through)}, not through a lobby - {Hbn} (6.4) asks a critical care isolation room a lobby of its own, for source and protective isolation"));
                foreach (var lobby in entered.Select(entry => entry.Other!).Where(Hospitals.Lobby).Distinct().Where(outlines.ContainsKey))
                {
                    var (supply, extract, _, _) = HospitalVentilation.Air(document, lobby, outlines[lobby]);
                    if (supply <= 0 || extract <= 0 || !HospitalVentilation.Holds(AirPressure.Neutral, supply, extract))
                        found.Add((room, $"its lobby {Label(lobby)} is supplied {supply:0} l/s and extracted {extract:0} l/s - {Hbn} (6.6) asks an isolation room's gowning lobby a balanced supply and extract, at a relatively high rate, so it works as an airlock"));
                }
            }
        }

        foreach (var storey in areas.GroupBy(entry => entry.Room.LevelId))
        {
            var first = storey.First().Room;
            var rooms = document.All<Room>().Where(room => room.LevelId == storey.Key).ToList();

            // 6.9: a fifth of the unit's beds in isolation rooms with lobbies.
            var beds = storey.Sum(entry => entry.Beds);
            var isolated = storey.Count(entry => entry.Isolation);
            var needed = (int)Math.Ceiling(Isolated * beds - 1e-9);
            if (isolated < needed)
                found.Add((first, $"the unit holds {beds} bed{(beds == 1 ? string.Empty : "s")} and {isolated} isolation room{(isolated == 1 ? string.Empty : "s")} entered through a lobby - {Hbn} (6.9) asks a fifth of its beds at least in isolation rooms with lobbies: {needed}; up to half where it takes neutropenic patients"));

            // 6.14, 7.1, 7.6: the rooms the unit should have.
            foreach (var (words, said) in new (string[], string)[]
                     {
                         (new[] { "interview" }, $"there is no interview room on the unit's storey - {Hbn} (6.14) asks interview rooms near the bed spaces, in a quiet place, for staff to speak to visitors in private"),
                         (new[] { "ice-making", "ice making", "ice machine" }, $"there is no ice-making machine bay on the unit's storey - {Hbn} (7.1) asks an industrial ice-making machine in a bay of its own, for hypothermic interventions"),
                         (new[] { "decontamination" }, $"there is no clinical equipment decontamination room on the unit's storey - {Hbn} (7.6) asks one where equipment is cleaned after use, beside the clinical equipment store")
                     })
                if (!rooms.Any(room => Named(room, words)))
                    found.Add((first, said));
        }

        return found;
    }
}
