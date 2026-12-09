using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A healthcare building's wash-hand basins' heights by Health Building Note 00-10 Part C (2013). No one height suits both a wheelchair user
/// and a standing one (2.53), so a basin's rim is 780 to 800 mm high for ambulant and semi-ambulant users, or 680 to 700 mm for wheelchair and
/// seated users (2.54); an assisted space has a wheelchair basin or an adjustable-height one (2.55). An accessible WC's basin is left to Approved
/// Document M, whose 720 to 740 mm rim is set for both (2.51, 2.52), and an adjustable-height basin is set for each patient (2.61, 2.62).
/// </summary>
public static class SanitaryAssemblies
{
    private const string Hbn = "Health Building Note 00-10 Part C";

    /// <summary>An ambulant basin's rim, and a wheelchair basin's, mm (2.54).</summary>
    public const double AmbulantLow = 780, AmbulantHigh = 800, WheelchairLow = 680, WheelchairHigh = 700;

    public static bool Applies(BimDocument document) => HealthCirculation.Applies(document);

    private static bool Has(string text, params string[] some) => some.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>An adjustable-height (two-height) basin, by its name (2.60, 2.61).</summary>
    public static bool Adjustable(ComponentType type) => Has(type.Name, "adjustable", "variable", "two-height", "two height", "rise and fall", "rise & fall");

    /// <summary>A rim at an ambulant basin's height (2.54).</summary>
    public static bool Ambulant(double rim) => rim >= AmbulantLow - 0.5 && rim <= AmbulantHigh + 0.5;

    /// <summary>A rim at a wheelchair basin's height (2.54).</summary>
    public static bool Wheelchair(double rim) => rim >= WheelchairLow - 0.5 && rim <= WheelchairHigh + 0.5;

    /// <summary>A basin's rim height above its storey's floor, mm: its underside's, and the basin's own height.</summary>
    public static double Rim(BimDocument document, Component piece, ComponentType type) => Toilets.Above(document, piece, type) + type.Height;

    /// <summary>What a healthcare building's wash-hand basins' heights fall short of, as Health Building Note 00-10 Part C asks - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return [];
        var found = new List<(Room, string)>();
        var plan = Toilets.Plan(document);
        var outlines = document.All<Room>().Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3).ToDictionary(entry => entry.Room, entry => (IReadOnlyList<Point2D>)entry.Boundary.Polygon);
        var ordered = outlines.Keys.OrderBy(room => document.FindLevel(room.LevelId)?.Elevation ?? 0).ThenBy(room => room.Number, NaturalOrder.Instance)
            .ThenBy(room => room.Name, StringComparer.Ordinal).ToList();
        var basins = document.All<Component>().Select(piece => (Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId)))
            .Where(entry => entry.Type is { Form: ComponentForm.Basin }).Select(entry => (entry.Piece, Type: entry.Type!)).ToList();
        bool In(Room room, Component piece, ComponentType type) =>
            RoomsOf.Holds(document, room, outlines[room], piece)
            || type.IsHosted && piece.LevelId == room.LevelId
            && new[] { new Vector2D(60, 0), new Vector2D(-60, 0), new Vector2D(0, 60), new Vector2D(0, -60) }.Any(nudge => Polygon2D.Contains(outlines[room], piece.Location + nudge));

        foreach (var room in ordered)
        {
            // An accessible WC, or an accessible bedroom's en-suite: Approved Document M's basin, its rim 720 to 740 mm (2.51, 2.52).
            if (plan.TryGetValue(room, out var fitted)
                && (fitted.Accessible || Toilets.EnSuite(plan, fitted) && fitted.Doors.Any(door => door.Other is { } owner && plan.TryGetValue(owner, out var bedroom) && bedroom.Accessible)))
                continue;

            var assisted = SanitarySpaces.Assisted(room);
            var said = new HashSet<string>();
            foreach (var (piece, type) in basins.Where(entry => In(room, entry.Piece, entry.Type)))
            {
                if (Adjustable(type)) continue;
                var rim = Math.Round(Rim(document, piece, type));
                if (!said.Add($"{type.Name}|{rim}")) continue;
                if (assisted && !Wheelchair(rim))
                    found.Add((room, $"its basin, {type.Name}, has its rim {rim:0} mm high and is not adjustable - {Hbn} (2.55) asks an assisted space a wheelchair "
                                     + $"basin, its rim {WheelchairLow:0} to {WheelchairHigh:0} mm high (2.54), or an adjustable-height one"));
                else if (!assisted && !Ambulant(rim) && !Wheelchair(rim))
                    found.Add((room, $"its basin, {type.Name}, has its rim {rim:0} mm high - {Hbn} (2.54) asks {AmbulantLow:0} to {AmbulantHigh:0} mm for ambulant and "
                                     + $"semi-ambulant users, or {WheelchairLow:0} to {WheelchairHigh:0} mm for wheelchair and seated users"));
            }
        }

        return found;
    }
}
