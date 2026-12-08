using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>The age group a room of early years provision is for, by its name.</summary>
public enum EarlyAge
{
    /// <summary>Children under two: a baby room.</summary>
    UnderTwo,

    /// <summary>Two-year-olds: a toddler room, a twos room.</summary>
    Two,

    /// <summary>Children aged three to five: a pre-school room, a playroom.</summary>
    ThreeToFive
}

/// <summary>
/// A nursery's premises by the Statutory framework for the early years foundation stage for group and school-based providers (from September
/// 2026): each room's floor space for its children - 3.5 m² a child under two, 2.5 m² a two-year-old, 2.3 m² a child of three to five (3.83),
/// the usable area of the rooms they use; a separate baby room where under-twos are cared for (3.87); sleeping children within sight and
/// hearing of staff (3.86) - a sleep room seen into through a vision panel or a window from the room beside it - and babies' rooms kept at 16
/// to 20 °C; separate toilets for adults and hygienic nappy changing (3.88); somewhere to talk to parents in confidence and for staff to take
/// their breaks away from the children (3.89). Its children's toilets and basins are the School Premises Regulations' (Schools, round 194).
/// </summary>
public static class EarlyYears
{
    private const string Eyfs = "the early years foundation stage's statutory framework";

    /// <summary>The floor space a child asks, m² (3.83).</summary>
    public static double PerChild(EarlyAge age) => age switch
    {
        EarlyAge.UnderTwo => 3.5,
        EarlyAge.Two => 2.5,
        _ => 2.3
    };

    /// <summary>The temperature recommended for babies' sleep, °C (3.86).</summary>
    public const double Coolest = 16, Warmest = 20;

    private static bool Named(Room room, params string[] some) => some.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase));

    private static bool Word(Room room, params string[] some)
    {
        var words = Toilets.WordsOf(room.Name);
        return some.Any(words.Contains);
    }

    /// <summary>Whether the project provides early years care: a nursery, pre-school, crèche or kindergarten - or a school, for its nursery rooms - or a childcare or early years centre.</summary>
    public static bool Applies(BimDocument document)
    {
        if (document.ProjectInformation.ClearanceStandard.IsUs()) return false;
        var words = Toilets.WordsOf(document.ProjectInformation.BuildingType);
        return Schools.Is(document) || words.Contains("childcare") || words.Contains("early") && words.Contains("years");
    }

    /// <summary>Whether the whole building is early years provision - a nursery or childcare - rather than a school with nursery rooms.</summary>
    public static bool Nursery(BimDocument document) =>
        Applies(document) && (!Schools.Is(document) || Schools.PhaseOf(document) == SchoolPhase.Nursery);

    /// <summary>The age group a room is for, by its name; none for a room that is not a children's room of early years provision.</summary>
    public static EarlyAge? AgeOf(Room room)
    {
        if (Named(room, "store", "cupboard", "toilet", "changing", "kitchen", "office", "staff", "corridor", "lobby", "cloak", "sleep", "cot room")) return null;
        if (Named(room, "baby", "babies", "under 2", "under-2", "under two", "0-2")) return EarlyAge.UnderTwo;
        if (Named(room, "toddler", "twos", "two-year", "two year", "2-3", "2 year") || Word(room, "2s")) return EarlyAge.Two;
        if (Named(room, "pre-school", "preschool", "pre school", "3-5", "kindergarten", "nursery class", "nursery room", "playroom", "play room")) return EarlyAge.ThreeToFive;
        return null;
    }

    /// <summary>A room children sleep in, by its name: a sleep room, a cot room, a nap room.</summary>
    public static bool SleepRoom(Room room) => Named(room, "sleep", "cot room", "nap room", "rest room") && !Named(room, "staff");

    private static string Ages(EarlyAge age) => age switch
    {
        EarlyAge.UnderTwo => "a child under two",
        EarlyAge.Two => "a two-year-old",
        _ => "a child of three to five"
    };

    /// <summary>What a nursery's premises fall short of, as the early years foundation stage's statutory framework asks - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return [];
        var found = new List<(Room, string)>();
        var outlines = document.All<Room>().Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3).ToDictionary(entry => entry.Room, entry => (IReadOnlyList<Point2D>)entry.Boundary.Polygon);
        var ordered = outlines.Keys.OrderBy(room => room.Number, NaturalOrder.Instance).ThenBy(room => room.Name, StringComparer.Ordinal).ToList();
        int Count(Room room, Func<ComponentType, bool> which) =>
            document.All<Component>().Count(piece => document.FindType<ComponentType>(piece.TypeId) is { } type && which(type) && RoomsOf.Holds(document, room, outlines[room], piece));
        bool Cot(ComponentType type) => type.Form == ComponentForm.Cot;

        // 3.83: each children's room its floor space; a three-to-five playroom's is the school premises' check already.
        var rooms = ordered.Where(room => AgeOf(room) is not null).ToList();
        foreach (var room in rooms)
        {
            var age = AgeOf(room)!.Value;
            if (room.OccupantCount <= 0 || age == EarlyAge.ThreeToFive && Schools.Playroom(room)) continue;
            var area = Polygon2D.Area(outlines[room]) / 1e6;
            var asked = PerChild(age) * room.OccupantCount;
            if (area < asked - 0.05)
                found.Add((room, $"it is {area:0.0} m² for {room.OccupantCount} {(room.OccupantCount == 1 ? "child" : "children")} - {Eyfs} (3.83) asks {PerChild(age):0.0} m² for {Ages(age)}, of the usable area of the rooms they use: {asked:0.0} m²"));
        }

        // 3.86: sleeping children within sight and hearing of staff - a sleep room seen into from the room beside it.
        foreach (var room in ordered.Where(SleepRoom))
        {
            var doors = Circulation.DoorsOf(document, room) ?? [];
            var seen = doors.Any(entry => document.FindType<DoorType>(entry.Door.TypeId) is { } type && EscapeRoutes.VisionPanel(type))
                       || WindowRules.Of(document, room, outlines[room]).Windows.Any(entry =>
                           document.Find<Wall>(entry.Window.HostWallId) is { } wall && document.GetWallType(wall) is { Function: not WallFunction.Exterior });
            if (!seen)
                found.Add((room, $"no vision panel or window lets staff see into it - {Eyfs} (3.86) asks sleeping children always within sight and hearing of staff, and frequently checked"));
        }

        // 3.86: babies' rooms kept between 16 and 20 °C, where a temperature is set.
        foreach (var room in ordered.Where(room => SleepRoom(room) || AgeOf(room) == EarlyAge.UnderTwo))
            if (room.DesignTemperature is { } heated && (heated < Coolest - 0.05 || heated > Warmest + 0.05))
                found.Add((room, $"it is heated to {heated:0} °C - {Eyfs} (3.86) recommends {Coolest:0} to {Warmest:0} °C for babies, so they are neither too hot nor too cold"));

        if (!Nursery(document) && rooms.Count == 0) return found;
        var first = rooms.FirstOrDefault() ?? ordered.FirstOrDefault();
        if (first is null) return found;

        // 3.87: a separate baby room where under-twos are cared for - cots set out in an older children's room show them.
        var babies = rooms.Any(room => AgeOf(room) == EarlyAge.UnderTwo);
        var cotted = ordered.Where(room => !SleepRoom(room) && AgeOf(room) is not EarlyAge.UnderTwo && Count(room, Cot) > 0).ToList();
        if (!babies)
            foreach (var room in cotted)
                found.Add((room, $"it has cots in it and the nursery has no baby room - {Eyfs} (3.87) asks a separate baby room for children under two, who are only to sleep in a cot at 12 months and under (3.86)"));

        // 3.88: separate toilets for adults; hygienic changing where children are in nappies.
        if (Nursery(document))
        {
            var adults = ordered.Any(room => Schools.Staff(room) && Count(room, type => Bathrooms.IsWc(type)) > 0);
            if (!adults)
                found.Add((first, $"there is no toilet for adults - {Eyfs} (3.88) asks an adequate number of toilets and hand basins, with separate toilets for adults as a rule: a WC in a room named for staff, adults or visitors"));

            var nappies = babies || rooms.Any(room => AgeOf(room) == EarlyAge.Two) || cotted.Count > 0;
            var changing = ordered.Any(room => Named(room, "nappy", "baby change", "baby changing", "changing area"))
                           || document.All<Component>().Any(piece => document.FindType<ComponentType>(piece.TypeId) is { } type && type.Name.Contains("changing unit", StringComparison.OrdinalIgnoreCase));
            if (nappies && !changing)
                found.Add((first, $"there is nowhere to change nappies - {Eyfs} (3.88) asks suitable, hygienic changing facilities for any children in nappies, their privacy considered: a nappy changing room or a changing unit"));

            // 3.89: somewhere to talk to parents in confidence; somewhere for staff's breaks away from the children.
            if (!ordered.Any(room => Named(room, "office", "parents", "meeting", "interview", "consult")))
                found.Add((first, $"there is no office or meeting room - {Eyfs} (3.89) asks an area where staff may talk to parents and carers confidentially"));
            if (!ordered.Any(room => Named(room, "staff room", "staffroom", "staff rest", "staff break", "break room", "staff kitchen")))
                found.Add((first, $"there is no staff room - {Eyfs} (3.89) asks an area for staff to take breaks away from the areas the children use"));
        }

        return found;
    }
}
