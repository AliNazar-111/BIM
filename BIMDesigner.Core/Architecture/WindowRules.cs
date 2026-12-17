using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// What a window gives and what the rules ask of it - and of the rooms it lights.
///
/// Its clear opening: through the frame, 60 each side, and by how it opens - a casement or a
/// tilt-and-turn its sash's whole light, a slider or a sash window half of it, a top- or
/// bottom-hung light only a gap, a fixed light nothing. An escape window, Approved Document B
/// asks (2.10), opens 0.33 m² clear, 450 by 450 at least, its bottom 1100 or less above the floor:
/// one in every habitable room on a storey up to 4.5 m above the ground with no protected stair
/// (2.2). The IRC asks for one in every bedroom (R310): 5.7 sq ft (0.53 m²) clear - 5.0 on the
/// ground floor - 24 in high, 20 in wide, its sill 44 in or less. Approved Document F asks a room
/// to open a twentieth of its floor area to purge its air - a tenth through windows opening only
/// 15 to 30 degrees (Table 1.4); the IRC its glass to be 8% of its floor area and an opening 4%
/// (R303.1).
///
/// A window divided by mullions and a transom gives each of these light by light: its clear
/// opening is the best one light gives - a mullion stands in the way of climbing through two -
/// what it opens for air is every opening light's together, and its panes are each a pane.
///
/// Its glass: safety glass below 800 from the floor and within 300 of a door's edge below 1500
/// (Approved Document K, Diagram 5.1); the IRC's hazardous locations - within 24 in of a door's
/// edge below 60 in, a pane over 9 sq ft low and tall, within 60 in of a bath (R308.4). And its
/// U-value, 1.6 at most in a new dwelling (Approved Document L, Table 4.1).
/// </summary>
public static class WindowRules
{
    /// <summary>How wide a window's frame is all round, mm.</summary>
    public const double Frame = 60;

    /// <summary>
    /// The clear opening a window gives open - its width and height - and how far it opens: fully
    /// (a casement, a tilt-and-turn, a slider or sash), only part way (top- or bottom-hung, louvres),
    /// or not at all.
    /// </summary>
    public static (double Width, double Height, bool Fully, bool Opens) Opening(WindowType type)
    {
        // Divided: the best one light gives - wholly open before part way, then the bigger.
        if (WindowLights.Divided(type))
            return WindowLights.Of(type).Where(light => light.Opens)
                .Select(light => Opening(light.Operation, light.Width, light.Height))
                .OrderByDescending(open => open.Fully).ThenByDescending(open => open.Width * open.Height)
                .DefaultIfEmpty((0, 0, false, false))
                .First();

        var (width, height) = (Math.Max(0, type.Width - 2 * Frame), Math.Max(0, type.Height - 2 * Frame));
        return type.Operation switch
        {
            WindowOperation.Fixed => (0, 0, false, false),
            WindowOperation.Casement or WindowOperation.Bay when type.Width > 1300 => (width / 2 - 30, height, true, true),
            WindowOperation.Casement or WindowOperation.Bay or WindowOperation.TiltAndTurn => (width, height, true, true),
            WindowOperation.Sliding => (width / 2 - 30, height, true, true),
            WindowOperation.DoubleHung => (width, height / 2 - 30, true, true),
            _ => (width, height, false, true)
        };
    }

    /// <summary>The clear opening one light gives, by how it opens: a single sash, the light's whole width.</summary>
    private static (double Width, double Height, bool Fully, bool Opens) Opening(WindowOperation operation, double width, double height) => operation switch
    {
        WindowOperation.Fixed => (0, 0, false, false),
        WindowOperation.Casement or WindowOperation.TiltAndTurn or WindowOperation.Bay => (width, height, true, true),
        WindowOperation.Sliding => (width / 2 - 30, height, true, true),
        WindowOperation.DoubleHung => (width, height / 2 - 30, true, true),
        _ => (width, height, false, true)
    };

    /// <summary>What one light opens for air, mm²: a slider or sash half of it, a fixed one nothing, the rest the whole.</summary>
    private static double OpenArea(WindowLight light) => light.Operation switch
    {
        WindowOperation.Fixed => 0,
        WindowOperation.Sliding or WindowOperation.DoubleHung => light.Area / 2,
        _ => light.Area
    };

    /// <summary>
    /// What a window opens for air, m², wholly - side-hung, turning, sliding - and only part way,
    /// top- or bottom-hung or louvred: Approved Document F counts the first at a twentieth of the
    /// floor, the second at a tenth.
    /// </summary>
    public static (double Fully, double PartWay) OpenAreas(WindowType type)
    {
        if (!WindowLights.Divided(type))
            return Opening(type).Fully ? (OpenArea(type), 0) : (0, OpenArea(type));

        var (fully, partWay) = (0.0, 0.0);
        foreach (var light in WindowLights.Of(type).Where(light => light.Opens))
            if (Opening(light.Operation, light.Width, light.Height).Fully) fully += OpenArea(light) / 1e6;
            else partWay += OpenArea(light) / 1e6;
        return (fully, partWay);
    }

    /// <summary>
    /// The area a window opens, m², for a room's air: every sash of a casement or bay, half a slider
    /// or sash window, the whole of a top- or bottom-hung light or louvres.
    /// </summary>
    public static double OpenArea(WindowType type)
    {
        if (WindowLights.Divided(type)) return WindowLights.Of(type).Sum(OpenArea) / 1e6;
        var (width, height) = (Math.Max(0, type.Width - 2 * Frame), Math.Max(0, type.Height - 2 * Frame));
        return type.Operation switch
        {
            WindowOperation.Fixed => 0,
            WindowOperation.Sliding or WindowOperation.DoubleHung => width * height / 2 / 1e6,
            _ => width * height / 1e6
        };
    }

    /// <summary>Its glass's area, m²: the light inside its frame - each light's, the mullions and transom left out.</summary>
    public static double GlassArea(WindowType type) => WindowLights.Divided(type)
        ? WindowLights.Of(type).Sum(light => light.Area) / 1e6
        : Math.Max(0, type.Width - 2 * Frame) * Math.Max(0, type.Height - 2 * Frame) / 1e6;

    /// <summary>Whether a room is habitable as R310.1 counts a basement's: not a hall, a store, a utility, plant or laundry room, a closet.</summary>
    private static bool Habitable(Room room) =>
        !new[] { "hall", "corridor", "landing", "stair", "store", "storage", "closet", "utility", "laundry", "plant", "mechanical", "furnace", "boiler", "garage" }
            .Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether a basement has an emergency escape and rescue opening: an escape window - 5 sq ft clear, as at grade or below - or a door out, in any of its rooms (R310.1).</summary>
    private static bool BasementEscapes(BimDocument document, Guid levelId)
    {
        bool Work()
        {
            foreach (var room in document.All<Room>().Where(each => each.LevelId == levelId))
            {
                if (room.GetBoundary(document) is not { IsEnclosed: true } boundary) continue;
                var (windows, doors) = Of(document, room, boundary.Polygon);
                if (windows.Any(entry => Escapes(entry.Type, entry.Sill, true, true)) || doors.Any(entry => Architecture.Doors.External(document, entry.Door, entry.Type))) return true;
            }

            return false;
        }

        return ModelCache.Of(document) is { } cache ? cache.Keep("basement escapes", document, levelId, null, Work) : Work();
    }

    /// <summary>Whether a window opens far enough to escape through and gives the clear opening asked, its bottom low enough - through one light of a divided one.</summary>
    public static bool Escapes(WindowType type, double sill, bool us, bool ground)
    {
        if (WindowLights.Divided(type))
            return WindowLights.Of(type).Where(light => light.Opens).Any(light =>
            {
                var (clearWidth, clearHeight, wholly, _) = Opening(light.Operation, light.Width, light.Height);
                return wholly && Escapes(clearWidth, clearHeight, sill + light.Bottom, us, ground);
            });

        var (width, height, fully, _) = Opening(type);
        if (!fully) return false;
        return Escapes(width, height, sill + Frame, us, ground);
    }

    /// <summary>Whether a clear opening this big, its bottom this high, is an escape window's.</summary>
    private static bool Escapes(double width, double height, double bottom, bool us, bool ground) => us
        ? width * height >= (ground ? 464500 : 529500) && height >= 610 - 0.5 && width >= 508 - 0.5 && bottom <= 1118 + 0.5
        : width * height >= 330000 && width >= 450 - 0.5 && height >= 450 - 0.5 && bottom <= 1100 + 0.5;

    /// <summary>
    /// Whether a roof window gives an escape: top-hung, so it stays open on its own, its opening
    /// inside its frame as big as a window's must be, and its bottom as low over the floor.
    /// </summary>
    public static bool Escapes(RoofWindowFrame frame, double floor, bool us, bool ground)
    {
        if (frame.Type.Operation != RoofWindowOperation.TopHung) return false;
        var width = frame.Type.Width - 2 * frame.Type.FrameWidth;
        var height = frame.Type.Height - 2 * frame.Type.FrameWidth;
        var bottom = frame.Corners.Min(frame.Top) - floor;
        return us
            ? width * height >= (ground ? 464500 : 529500) && height >= 610 - 0.5 && width >= 508 - 0.5 && bottom <= 1118 + 0.5
            : width * height >= 330000 && width >= 450 - 0.5 && height >= 450 - 0.5 && bottom <= 1100 + 0.5;
    }

    /// <summary>The roof windows over a room: their middles over it, in the roof over its storey.</summary>
    public static IReadOnlyList<RoofWindowFrame> RoofWindowsOver(BimDocument document, Room room, IReadOnlyList<Point2D> outline)
    {
        var floor = document.FindLevel(room.LevelId)?.Elevation ?? 0;
        var next = NextStoreyAbove(document, floor);
        return document.All<RoofWindow>()
            .Select(window => RoofWindows.Frame(document, window))
            .OfType<RoofWindowFrame>()
            .Where(frame => Polygon2D.Contains(outline, frame.Centre) && frame.Corners.Min(frame.Top) is var low && low > floor + 1 && low < next)
            .ToList();
    }

    /// <summary>
    /// The floor of the next storey up from a floor, project elevation: the next level with rooms or a floor on it - not a datum such as the
    /// roof level the New Project steps draw, which a pitched roof's windows rise past (round 151); none, no limit.
    /// </summary>
    public static double NextStoreyAbove(BimDocument document, double floor) =>
        document.Levels.Where(level => level.Elevation > floor + 1
                && (document.All<Room>().Any(other => other.LevelId == level.Id) || document.All<Floor>().Any(slab => slab.LevelId == level.Id)))
            .Select(level => level.Elevation).DefaultIfEmpty(double.MaxValue).Min();

    /// <summary>The windows of a room - in its walls - with their types and sills, and the room's external doors.</summary>
    public static (List<(Window Window, WindowType Type, double Sill)> Windows, List<(Door Door, DoorType Type)> Doors) Of(BimDocument document, Room room, IReadOnlyList<Point2D> outline)
    {
        var windows = new List<(Window, WindowType, double)>();
        var doors = new List<(Door, DoorType)>();
        foreach (var opening in document.All<Opening>())
        {
            if (document.Find<Wall>(opening.HostWallId) is not { } wall || wall.LevelId != room.LevelId) continue;
            if (document.GetWallType(wall) is not { } wallType) continue;

            var reach = wallType.Structure.TotalWidth / 2 + 150;
            if (!new[] { reach, -reach }.Any(side => Polygon2D.Contains(outline, wall.PointAt(wallType.Structure, opening.DistanceAlongWall, side)))) continue;

            if (opening is Window window && document.FindType<WindowType>(window.TypeId) is { } type)
                windows.Add((window, type, Architecture.Opening.OverFloor(document, wall, window.Placed(document, type, wall).Sill)));
            else if (opening is Door door && document.FindType<DoorType>(door.TypeId) is { } doorType && Architecture.Doors.External(document, door, doorType))
                doors.Add((door, doorType));
        }

        return (windows, doors);
    }

    /// <summary>A display window, or similar glazing - a shopfront - which Approved Document L Volume 2 sets no U-value for (Table 4.1, note 10): by its type's name.</summary>
    public static bool Display(WindowType type) =>
        new[] { "display", "shopfront", "shop front" }.Any(word => type.Name.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>What a window falls short of, as the project's standard asks: its glass, its U-value.</summary>
    public static IReadOnlyList<PlacementProblem> Problems(BimDocument document, Window window, ClearanceStandard standard)
    {
        if (document.FindType<WindowType>(window.TypeId) is not { } type) return Array.Empty<PlacementProblem>();
        if (document.Find<Wall>(window.HostWallId) is not { } wall || document.GetWallType(wall) is not { } wallType)
            return Array.Empty<PlacementProblem>();

        var us = standard.IsUs();
        var (from, to) = window.GetSpan(type);
        var (placed, height) = window.Placed(document, type, wall);
        // Over the floor, not over its wall's base: a dormer's window stands as high as its wall does on the roof (round 149).
        var sill = Architecture.Opening.OverFloor(document, wall, placed);
        var half = wallType.Structure.TotalWidth / 2;
        var outline = CurtainGeometry.Band(wall, wallType, from, to, half + 100, -half - 100);
        var problems = new List<PlacementProblem>();
        void Add(string said, string rule) => problems.Add(new PlacementProblem(window, said, rule, outline));

        // Its glass in a critical - a hazardous - location.
        if (!type.SafetyGlazing && GlassArea(type) > 0)
        {
            var glassBottom = sill + Frame;
            var nearDoor = document.All<Door>()
                .Where(door => door.HostWallId == wall.Id && document.FindType<DoorType>(door.TypeId) is not null)
                .Select(door => door.GetSpan(document.FindType<DoorType>(door.TypeId)!))
                .Select(span => Math.Max(0, Math.Max(span.From - to, from - span.To)))
                .DefaultIfEmpty(double.MaxValue)
                .Min();

            if (us)
            {
                var pane = GlassArea(type);

                // The pane low enough and big enough to be a hazard: each light of a divided window a pane of its own, as the IRC counts the individual pane.
                var (lowPane, lowBottom) = WindowLights.Divided(type)
                    ? WindowLights.Of(type).Where(light => light.Area > 836000 && sill + light.Bottom < 457 && sill + light.Top > 914)
                        .Select(light => (light.Area / 1e6, sill + light.Bottom)).FirstOrDefault()
                    : pane > 0.836 && glassBottom < 457 && sill + height - Frame > 914 ? (pane, glassBottom) : (0.0, 0.0);
                // A bath or shower the window's own room holds - not one beyond a wall from it (round 152); with no room drawn, any.
                var serving = new[] { half + 150, -half - 150 }
                    .Select(side => RoomsOf.Containing(document, wall.LevelId, wall.PointAt(wallType.Structure, window.DistanceAlongWall, side)))
                    .OfType<Room>().Select(room => room.GetBoundary(document)).Where(boundary => boundary.IsEnclosed).Select(boundary => boundary.Polygon).ToList();
                var wet = document.All<Component>()
                    .Where(piece => piece.LevelId == wall.LevelId && document.FindType<ComponentType>(piece.TypeId)?.Form is ComponentForm.Bath or ComponentForm.Shower)
                    .Where(piece => serving.Count == 0 || serving.Any(polygon => Polygon2D.Contains(polygon, piece.Location)))
                    .Select(piece => Kitchens.Apart(ComponentModel.Footprint(document.FindType<ComponentType>(piece.TypeId)!, ComponentModel.FrameOf(piece, 0)), outline))
                    .DefaultIfEmpty(double.MaxValue)
                    .Min();
                if (nearDoor <= 610 && glassBottom < 1524)
                    Add($"its glass is {Units.Bare(nearDoor)} from a door's edge, {Units.Bare(glassBottom)} off the floor.", $"IRC R308.4.2 makes glass within 24 in{Units.MetricAside("610")} of a door's edge and under 60 in{Units.MetricAside("1524")} up a hazardous location: safety glazing.");
                else if (lowPane > 0)
                    Add($"its pane of {Units.OfSquareMetres(lowPane, "0.0")} comes down to {Units.Bare(lowBottom)} off the floor.", $"IRC R308.4.3 makes an individual pane over 9 sq ft whose bottom is under 18 in{Units.MetricAside("457")} and top over 36 in a hazardous location: safety glazing.");
                else if (wet <= 1524 && glassBottom < 1524)
                    Add($"its glass is {Units.Bare(wet)} from a bath or shower, {Units.Bare(glassBottom)} off the floor.", $"IRC R308.4.5 makes glass within 60 in{Units.MetricAside("1524")} of a bath or shower and under 60 in up a hazardous location: safety glazing.");
            }
            else if (glassBottom < 800)
                Add($"its glass comes down to {glassBottom:0} off the floor.", "Approved Document K (Diagram 5.1) makes glass below 800 a critical location: safety glass to BS EN 12600, or small panes.");
            else if (nearDoor <= 300 && glassBottom < 1500)
                Add($"its glass is {nearDoor:0} from a door's edge, {glassBottom:0} off the floor.", "Approved Document K (Diagram 5.1) makes glass within 300 of a door's edge and below 1500 a critical location: safety glass to BS EN 12600.");
        }

        // Large uninterrupted glass marked so that it is seen, in a building other than a dwelling: each light a pane over the floor (Approved
        // Document K K5.2, 7.4, round 155).
        if (!us && !type.Manifestation && Manifestation.Transparent(type.GlazingType) && !Domestic.Rules(document, window)
            && Manifestation.Unmarked(WindowLights.Of(type).Select(light => (light.Width, sill + light.Bottom, sill + light.Top))) is { } unmarked)
            Add(Manifestation.Said(unmarked), Manifestation.Rule);

        // Approved Document L Volume 2 sets no limit for a display window (Table 4.1, note 10).
        var home = us || Domestic.Rules(document, window);
        // A conversion's window: retained, replaced over 3.3; new, 1.4 (Approved Document L 11.7, round 145).
        if (!us && Conversion.Applies(document) && type.HeatTransferCoefficient > 0 && document.GetWallType(wall) is { Function: WallFunction.Exterior }
            && Conversion.Energy(document, window, Conversion.Fabric.Window, type.HeatTransferCoefficient) is var (convertedSaid, convertedRule))
            Add(convertedSaid, convertedRule);
        else if (!us && !Conversion.Applies(document) && type.HeatTransferCoefficient > 1.6 + 0.005 && document.GetWallType(wall) is { Function: WallFunction.Exterior } && (home || !Display(type)))
            Add($"its U-value is {type.HeatTransferCoefficient:0.0#}.", home
                ? "Approved Document L (Table 4.1) limits a window in a new dwelling to a U-value of 1.6 W/m²K."
                : "Approved Document L Volume 2 (Table 4.1) limits a window of a new building other than a dwelling to a U-value of 1.6 W/m²K - a display window to none.");

        // Easily accessible, a secure window (Approved Document Q, round 97).
        foreach (var (said, rule) in Security.Problems(document, window, type)) Add(said, rule);

        // Glass in a fire resisting wall between rooms, where it does not insulate (Table B5, round 96).
        if (!us)
            foreach (var (said, rule) in FireGlazing.Problems(document, window, type)) Add(said, rule);

        return problems;
    }

    /// <summary>What a window comes to as its rules see it - what it opens, and what it falls short of.</summary>
    public static string Verdict(BimDocument document, Window window)
    {
        if (document.FindType<WindowType>(window.TypeId) is not { } type) return string.Empty;
        var problems = Problems(document, window, document.ProjectInformation.ClearanceStandard);
        var (width, height, fully, opens) = Opening(type);
        var lights = WindowLights.Divided(type) ? $"{WindowLights.Of(type).Count} lights, " : string.Empty;
        var opening = !opens ? $"{lights}Fixed" : fully ? $"{lights}Opens {Units.Bare(width)} x {Units.Bare(height)} clear{(lights.Length > 0 ? " through one" : string.Empty)} ({Units.OfSquareMetres(OpenArea(type), "0.00")})" : $"{lights}Opens part way ({Units.OfSquareMetres(OpenArea(type), "0.00")})";
        return problems.Count == 0 ? opening : $"{opening} - {string.Join(" ", problems.Select(problem => $"{char.ToUpperInvariant(problem.Said[0])}{problem.Said[1..]} {problem.Rule}"))}";
    }

    /// <summary>Every window's problems on a storey, as warnings among the clearances.</summary>
    public static IReadOnlyList<BlockedClearance> Blocked(BimDocument document, Guid levelId, ClearanceStandard standard) =>
        document.All<Window>()
            .Where(window => document.Find<Wall>(window.HostWallId)?.LevelId == levelId)
            .SelectMany(window => Problems(document, window, standard)
                .Select(problem => new BlockedClearance(new ClearanceZone(window, "its place", problem.Outline, problem.Rule), string.Empty,
                    $"{document.FindType<WindowType>(window.TypeId)?.Name ?? "A window"}{(string.IsNullOrWhiteSpace(window.Mark) ? string.Empty : $" ({window.Mark})")}", problem.Said)))
            .ToList();

    /// <summary>A space used mainly for circulation, or where many gather - a corridor, a lobby, a hall, a landing, a stair, a foyer: a common space (Approved Document F Volume 2, Appendix A).</summary>
    public static bool Common(Room room) =>
        FireSeparation.Circulation(room) || new[] { "passage", "foyer", "atrium", "mall", "concourse" }.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// A room's air in a building other than a dwelling, by Approved Document F Volume 2 (round 118). A common space - a corridor, a lift lobby, a
    /// foyer - ventilated naturally through openings to the outside air of a fiftieth of its floor, a window's opening lights, a door out, a
    /// background ventilator; or mechanically with 0.5 l/s of outdoor air a square metre (1.33 in an office, Table 1.1 in any building). In an
    /// office, each room people are in purged of its air directly outside - through a window or a door that opens, or by a fan (1.35); the volume
    /// gives no size for it. Round 174: an office's occupiable room supplied mechanically - supply terminals with a rated airflow in it - given
    /// outdoor air at 10 l/s a person or 1 l/s a square metre, whichever is more (1.32): its people its occupant count, or one a desk, or Table
    /// D1's office density; an office ventilated naturally is CIBSE AM10's, not judged. Everything Table 1.1 leaves to CIBSE's guides is not checked.
    /// </summary>
    private static IEnumerable<string> Volume2Air(BimDocument document, Room room, IReadOnlyList<Point2D> outline, double floor, double open)
    {
        if (!HorizontalEscape.Applies(document)) yield break;
        var group = HorizontalEscape.Purpose(document);
        var air = Mep.Ventilation.Rooms(document).FirstOrDefault(each => ReferenceEquals(each.Room, room));
        var pieces = document.All<Component>()
            .Where(piece => RoomsOf.Holds(document, room, outline, piece))
            .Select(piece => document.FindType<ComponentType>(piece.TypeId))
            .OfType<ComponentType>()
            .ToList();

        if (Common(room))
        {
            var openings = open + pieces.Where(type => type.Form == ComponentForm.BackgroundVentilator).Sum(type => type.VentArea) / 1e6;
            var supply = air is null ? 0 : Math.Max(air.Supply, air.SupplyHigh);
            if (openings < floor / 50 - 1e-6 && supply < 0.5 * floor - 0.05)
                yield return supply > 0
                    ? $"supply {supply:0.#} l/s - Approved Document F Volume 2 ({(group == PurposeGroup.Office ? "1.33" : "Table 1.1")}) asks a common space for 0.5 l/s of outdoor air a square metre, {0.5 * floor:0.#} l/s, or openings to the outside of a fiftieth of its floor, {Units.OfSquareMetres(floor / 50, "0.00")}"
                    : $"opens {Units.OfSquareMetres(openings, "0.00")} - Approved Document F Volume 2 ({(group == PurposeGroup.Office ? "1.33" : "Table 1.1")}) asks a common space for openings to the outside of a fiftieth of its floor, {Units.OfSquareMetres(floor / 50, "0.00")}, or 0.5 l/s of outdoor air a square metre supplied";
            yield break;
        }

        var occupied = HorizontalEscape.FloorSpace(document, room, group) is not null && !Alarms.Unvisited(room)
                       && !new[] { "utility", "cleaner" }.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase));
        var fan = pieces.Any(type => type.Form is ComponentForm.ExtractFan or ComponentForm.ExtractTerminal) || air is { Extracts.Count: > 0 };
        if (group == PurposeGroup.Office && occupied && open <= 1e-6 && !fan)
            yield return "nothing to purge its air with - Approved Document F Volume 2 (1.35) asks each office for a means of purge ventilation taken directly outside: a window or a door that opens, or a fan";

        // Outdoor air to an office's occupiable room supplied mechanically: 10 l/s a person or 1 l/s a square metre, the more (1.32, round 174) -
        // of a recirculating air handling unit's supply, only its outdoor share (round 244).
        var rated = document.All<Component>()
            .Where(piece => RoomsOf.Holds(document, room, outline, piece))
            .Select(piece => (Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId)))
            .Where(entry => entry.Type is { Form: ComponentForm.SupplyTerminal, RatedAirflow: > 0 })
            .Sum(entry => entry.Type!.RatedAirflow * Mep.AirHandling.OutdoorShareOf(document, entry.Piece));
        if (rated > 0 && OfficeOutdoorAir(document, room, outline) is var (asked, people))
            if (rated < asked - 0.05)
                yield return $"its supply terminals give {rated:0} l/s of outdoor air for {people} {(people == 1 ? "person" : "people")} and {floor:0.0} m² - Approved Document F Volume 2 (1.32) asks outdoor air to an office's occupiable rooms at 10 l/s a person or 1 l/s a square metre, whichever is more: {asked:0} l/s";
    }

    /// <summary>
    /// The outdoor air Approved Document F Volume 2 (1.32) asks for an office's occupiable room, l/s - 10 l/s a person or 1 l/s a square metre,
    /// the more - and the people it is reckoned for: its occupant count, or one a desk, or Table D1's office density. Null for a room that is
    /// not an office's occupiable room: a common space, a utility room, a room nobody is in.
    /// </summary>
    public static (double Asked, int People)? OfficeOutdoorAir(BimDocument document, Room room, IReadOnlyList<Point2D> outline)
    {
        if (!HorizontalEscape.Applies(document) || HorizontalEscape.Purpose(document) is not PurposeGroup.Office || Common(room)) return null;
        var group = PurposeGroup.Office;
        if (HorizontalEscape.FloorSpace(document, room, group) is null || Alarms.Unvisited(room)
            || new[] { "utility", "cleaner" }.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase))) return null;
        var desks = document.All<Component>().Count(piece => RoomsOf.Holds(document, room, outline, piece) && document.FindType<ComponentType>(piece.TypeId)?.Form == ComponentForm.Desk);
        var people = room.OccupantCount > 0 ? room.OccupantCount : desks > 0 ? desks : HorizontalEscape.Occupants(document, room, outline, group)?.People ?? 0;
        return (Math.Max(10.0 * people, Polygon2D.Area(outline) / 1e6), people);
    }

    /// <summary>
    /// What a room's windows come to - an escape window where one is asked for, the air it can be
    /// purged with, in the US the light it has - or null where it asks nothing of them.
    /// </summary>
    public static string? Verdict(BimDocument document, Room room)
    {
        var boundary = room.GetBoundary(document);
        if (!boundary.IsEnclosed || boundary.Polygon.Count < 3) return null;

        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var pieces = document.All<Component>()
            .Where(piece => piece.LevelId == room.LevelId && Polygon2D.Contains(boundary.Polygon, piece.Location))
            .Select(piece => document.FindType<ComponentType>(piece.TypeId))
            .OfType<ComponentType>()
            .ToList();

        // Not a habitable room: a bathroom, a WC, a garage.
        if (pieces.Any(type => Bathrooms.IsWc(type) || type.Form is ComponentForm.Bath or ComponentForm.Shower) || Architecture.Doors.Garage(document, room)) return null;

        var (windows, doors) = Of(document, room, boundary.Polygon);
        var floor = boundary.Area / 1e6;
        var level = document.FindLevel(room.LevelId);
        var ground = Escape.Ground(document);
        var above = (level?.Elevation ?? 0) - ground;
        var bedroom = pieces.Any(type => type.Form is ComponentForm.Bed or ComponentForm.BunkBed);
        var said = new List<string>();

        // What kind of room it is: a hall, a landing, a stair, a bathroom or WC not yet fitted out, a utility room or a garage is not a
        // habitable room (Approved Document B Appendix A, Approved Document F, IRC R202) - no escape window, no purge air, and in the US no
        // light, asked of it (round 147).
        var kind = Mep.Lighting.KindOf(document, room, boundary.Polygon);
        // Living, sleeping, eating or cooking - not a closet, a store or a cupboard either, which IRC R202 and Approved Document F leave out
        // with halls and bathrooms (round 154).
        var habitable = Visitable.Habitable(kind);

        // A home's room - or, in a building other than a dwelling, one judged by Approved Document F Volume 2 (round 118): no escape window, which
        // Approved Document B Volume 2 does not ask, and no principal window or purge by Volume 1.
        var home = Domestic.Rules(document, room);

        // An escape window.
        var apartments = us && Apartments.Applies(document);
        // Approved Document B 2.2: each habitable room upstairs but a kitchen.
        if (home && (us ? bedroom && (!apartments || Apartments.SingleExit(document, room)) : habitable && kind != Mep.LitRoom.Kitchen && above > 1 && above <= 4500 + 0.5 && !Architecture.Doors.HasHighStorey(document)))
        {
            var escapes = windows.Any(entry => Escapes(entry.Type, entry.Sill, us, above <= 1))
                || RoofWindowsOver(document, room, boundary.Polygon).Any(frame => Escapes(frame, level?.Elevation ?? 0, us, above <= 1));
            said.Add(escapes
                ? "an escape window"
                : apartments
                    ? $"no escape window - the IBC (1031.2, Table 1006.3.4(1)) asks one in every sleeping room on a story with one exit: 5.7 sq ft{Units.MetricAside("0.53 m²")} clear, 24 in high, 20 in wide, its sill 44 in{Units.MetricAside("1118")} up at most (1031.3)"
                : us
                    ? $"no escape window - IRC R310.2 asks for one in every bedroom: 5.7 sq ft{Units.MetricAside("0.53 m²")} clear, 24 in high, 20 in wide, its sill 44 in{Units.MetricAside("1118")} up at most"
                    : "no escape window - Approved Document B (2.2, 2.10) asks for one in every habitable room up here: 0.33 m² clear, 450 by 450, its bottom 1100 up at most");
        }

        // In the US, a basement with a habitable room: one emergency escape and rescue opening in it at least - an escape window or a door out
        // anywhere in the basement - the sleeping rooms in it each their own, as above (IRC R310.1, round 143).
        if (home && us && !apartments && !bedroom && SplitLevels.IsBasement(document, room.LevelId) && Habitable(room) && !BasementEscapes(document, room.LevelId))
            said.Add($"no escape opening in the basement - IRC R310.1 asks a basement one emergency escape and rescue opening at least: a window 5 sq ft{Units.MetricAside("0.46 m²")} clear, 24 in high and 20 in wide, its sill 44 in{Units.MetricAside("1118")} up at most, or a door out");

        // The living room's principal window, low enough to see out of sitting down: its glass no
        // higher than 850 off the floor - or no higher than guarding to Part K makes it (Approved
        // Document M, M4(2) 2.24, and the same in a wheelchair user dwelling, M4(3)).
        var living = pieces.Any(type => type.Form is ComponentForm.Sofa or ComponentForm.CornerSofa) ||
                     new[] { "living", "lounge", "sitting", "family room", "reception" }.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase));
        if (!us && home && living && windows.Count > 0 && document.ProjectInformation.ClearanceStandard != ClearanceStandard.ApprovedDocumentM1)
        {
            var principal = windows.MaxBy(entry => GlassArea(entry.Type));
            var glass = principal.Sill + Frame;
            var guarded = OpeningGuarding.Drop(document, document.Walls.First(wall => wall.Id == principal.Window.HostWallId), principal.Window.DistanceAlongWall) > 600;
            var highest = guarded ? Math.Max(850, OpeningGuarding.WindowGuard + Frame) : 850;
            if (glass > highest + 0.5)
                said.Add($"its principal window's glass starts {glass:0} up - Approved Document M (M4(2) 2.24, and M4(3) the same) asks for it to start no higher than 850 above the floor, to be seen out of sitting down{(guarded ? ", or as low as guarding allows" : string.Empty)}");
        }

        // Its air - and, in the US, its light: a habitable room's, not a hall's, a landing's, a stair's or a utility room's (IRC R202, R303.1,
        // round 143; Approved Document F's purge, round 147). A building other than a dwelling's rooms are Volume 2's to judge.
        if (!habitable && (us || home))
            return said.Count == 0 ? null : $"Windows: {string.Join("; ", said)}";
        var open = windows.Sum(entry => OpenArea(entry.Type)) + doors.Sum(entry => entry.Type.Width * entry.Type.Height / 1e6);
        var wide = windows.Sum(entry => OpenAreas(entry.Type).Fully) + doors.Sum(entry => entry.Type.Width * entry.Type.Height / 1e6);

        // Roof windows over it are windows too (round 151): one hung at its top swung wide open, one turning on its middle taken as opening part
        // way - Approved Document F's Table 1.4 asks a twentieth through a window opening 30 degrees or more, a tenth through one opening less.
        var roofWindows = RoofWindowsOver(document, room, boundary.Polygon).Where(frame => frame.Type.Operation != RoofWindowOperation.Fixed).ToList();
        foreach (var frame in roofWindows)
        {
            var sash = Math.Max(0, frame.Type.Width - 2 * frame.Type.FrameWidth) * Math.Max(0, frame.Type.Height - 2 * frame.Type.FrameWidth) / 1e6;
            open += sash;
            if (frame.Type.Operation == RoofWindowOperation.TopHung) wide += sash;
        }
        if (us)
        {
            var glass = windows.Sum(entry => GlassArea(entry.Type)) + doors.Where(entry => Architecture.Doors.Glazed(entry.Type)).Sum(entry => Math.Max(0, entry.Type.Width - 200) * Math.Max(0, entry.Type.Height - 200) / 1e6 * 0.6)
                        + RoofWindowsOver(document, room, boundary.Polygon).Sum(frame => Math.Max(0, frame.Type.Width - 2 * frame.Type.FrameWidth) * Math.Max(0, frame.Type.Height - 2 * frame.Type.FrameWidth) / 1e6);
            if (glass < floor * 0.08 - 1e-6)
            {
                var (has, asks) = Apart(glass, floor * 0.08);
                said.Add($"glass {has} - IRC R303.1 asks for 8% of its floor, {asks}");
            }

            if (open < floor * 0.04 - 1e-6)
            {
                var (has, asks) = Apart(open, floor * 0.04);
                said.Add($"opens {has} - IRC R303.1 asks for 4% of its floor, {asks}");
            }
        }
        else if (!home)
            said.AddRange(Volume2Air(document, room, boundary.Polygon, floor, open));
        else if (wide < floor / 20 - 1e-6 && open < floor / 10 - 1e-6)
        {
            // What is tested is said: the area opening fully against a twentieth, all of it against a tenth.
            var (has, asks) = Apart(wide, floor / 20);
            said.Add(open - wide > 1e-6
                ? $"opens {has} fully and {Units.OfSquareMetres(open - wide, "0.00")} part way - Approved Document F (Table 1.4) asks for a twentieth of its floor, {asks}, opening fully, or a tenth, {Units.OfSquareMetres(floor / 10, "0.00")}, through windows opening only part way, to purge its air"
                : $"opens {has} - Approved Document F (Table 1.4) asks for a twentieth of its floor, {asks}, to purge its air (a tenth through windows opening only part way)");
        }

        return said.Count == 0 ? null : $"Windows: {string.Join("; ", said)}";
    }

    /// <summary>An area short of what is asked, and what is asked, m², said to two places - or three where two would say them the same.</summary>
    private static (string Has, string Asks) Apart(double has, double asks)
    {
        var (a, b) = (Units.OfSquareMetres(has, "0.00"), Units.OfSquareMetres(asks, "0.00"));
        return a != b ? (a, b) : (Units.OfSquareMetres(has, "0.000"), Units.OfSquareMetres(asks, "0.000"));
    }
}
