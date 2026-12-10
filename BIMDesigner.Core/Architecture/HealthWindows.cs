using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A healthcare building's windows by Health Building Note 00-10 Part D (2013): an operating theatre's and a ventilated isolation room's windows
/// unopenable, their trickle vents sealed (Note under 3.15); a window that opens in a room patients use above the ground floor held by a restrictor
/// to 100 mm at most, overridden only by a removable key and on tamper-proof fixings, or behind a tamper-proof safety screen, against falls
/// (3.25 to 3.28); a pharmacy's, a medicines or controlled drugs store's and a cash office's windows to PAS 24 (3.24).
/// </summary>
public static class HealthWindows
{
    private const string Hbn = "Health Building Note 00-10 Part D";

    /// <summary>How far above the ground floor a storey stands to be one a patient could fall from, mm.</summary>
    public const double Above = 1000;

    public static bool Applies(BimDocument document) => HealthCirculation.Applies(document);

    private static bool Has(string text, params string[] some) => some.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    private static bool Named(Room room, params string[] some) => HealthNames.Named(room, some);

    /// <summary>An operating theatre, by its name - not its anaesthetic room, scrub, recovery or stores, and not a lecture theatre.</summary>
    public static bool Theatre(Room room) =>
        Named(room, "operating", "theatre")
        && !Named(room, "lecture", "anaesthetic", "scrub", "recovery", "store", "utility", "corridor", "office", "reception", "prep", "lay-up", "changing", "staff", "plant", "lobby");

    /// <summary>
    /// A special ventilated isolation room, by its name - one held at a pressure by its ventilation: named ventilated, a PPVL, at a negative or
    /// positive pressure, for airborne or infectious diseases, or protective - not its lobby or en-suite, nor an isolation room ventilated as
    /// any single room, whose windows open (3.15 Note).
    /// </summary>
    public static bool Isolation(Room room) =>
        Named(room, "isolation") && Named(room, "ventilated", "ppvl", "pressure", "negative", "positive", "airborne", "infectious", "protective", "category 2", "category 3")
        && !Named(room, "lobby", "en-suite", "ensuite", "en suite", "wc", "shower", "toilet");

    /// <summary>A room that holds medicines or controlled drugs, a pharmacy, or a cash office, by its name (3.24).</summary>
    public static bool Secure(Room room) =>
        Named(room, "pharmacy", "dispensary", "medicines", "controlled drug", "drug store", "drugs store", "drug room", "cashier", "cash office", "cash handling", "cash room")
        && !Named(room, "nuclear");

    /// <summary>A window's security rating to PAS 24 - or one above it, LPS 1175 or STS 202 or 204 - as written.</summary>
    public static bool Pas24(WindowType type) =>
        Has(type.Security.Replace(" ", string.Empty), "PAS24", "LPS1175", "STS202", "STS204");

    /// <summary>What a healthcare building's windows fall short of, as Health Building Note 00-10 Part D asks - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return [];
        var found = new List<(Room, string)>();
        var ground = Escape.Ground(document);
        var outlines = document.All<Room>().Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3).ToDictionary(entry => entry.Room, entry => (IReadOnlyList<Point2D>)entry.Boundary.Polygon);
        var ordered = outlines.Keys.OrderBy(room => document.FindLevel(room.LevelId)?.Elevation ?? 0).ThenBy(room => room.Number, NaturalOrder.Instance)
            .ThenBy(room => room.Name, StringComparer.Ordinal).ToList();

        foreach (var room in ordered)
        {
            var types = WindowRules.Of(document, room, outlines[room]).Windows.Select(each => each.Type).DistinctBy(type => type.Id).ToList();
            if (types.Count == 0) continue;
            var sealedRoom = Theatre(room) || Isolation(room);
            var what = Theatre(room) ? "an operating theatre" : "a ventilated isolation room";
            var upstairs = (document.FindLevel(room.LevelId)?.Elevation ?? 0) > ground + Above;
            var patients = Hospitals.PatientAccess(room);
            var secure = Secure(room);

            foreach (var type in types)
            {
                var opens = WindowLights.Opens(type);
                // The Note under 3.15: only unopenable windows, to keep the air-flow pattern under all external conditions and keep insects out.
                if (sealedRoom && opens)
                    found.Add((room, $"its window, {type.Name}, opens - {Hbn} (3.15 Note) asks only unopenable windows in {what}, to keep its air-flow pattern "
                                     + "whatever the weather outside and keep insects out"));
                if (sealedRoom && type.TrickleVent > 0)
                    found.Add((room, $"its window, {type.Name}, has a trickle vent - {Hbn} (3.15 Note) asks a trickle vent in {what} sealed"));
                // 3.25 to 3.28: falls from windows - a restrictor to 100 mm, or a tamper-proof safety screen.
                if (patients && upstairs && opens && !sealedRoom && !type.Restrictor)
                    found.Add((room, $"its window, {type.Name}, opens above the ground floor with no restrictor - {Hbn} (3.25 to 3.27) asks the risk of patients falling "
                                     + "from windows assessed and, where there is one, a restrictor holding each opening light to 100 mm at most, overridden only by a "
                                     + "removable key, on tamper-proof fixings - or a tamper-proof safety screen (3.28)"));
                // 3.24: medicines and controlled drugs, cash handling.
                if (secure && !Pas24(type))
                    found.Add((room, $"its window, {type.Name}, "
                                     + (string.IsNullOrWhiteSpace(type.Security) ? "has no security rating" : $"is rated {type.Security.Trim()}, not PAS 24")
                                     + $" - {Hbn} (3.24) asks the windows of a room holding medicines or controlled drugs, a pharmacy, or a cash office to PAS 24"));
            }
        }

        return found;
    }
}
