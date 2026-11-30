using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A house's entrance and the storey visitors use, as Approved Document M Volume 1 has them (round 148): the principal private entrance - the
/// door a visitor not familiar with the house would approach, its front door (Appendix A) - taken as the outside door an approach path comes
/// to, or with none drawn, the outside door into a hall; the entrance storey, its level; and the principal storey, where the main living space
/// is, where the entrance storey has no habitable room.
///
/// A visitable dwelling, M4(1): a room with a WC - a cloakroom or a bathroom - on the entrance storey, or on the principal storey where the
/// entrance storey has no habitable room (1.17a), its door opening outwards (1.17d); 775 clear through the principal private entrance (1.14a);
/// 750 at least through the doors to the habitable rooms and the room with the WC on that storey (1.15a, Table 1.1). An accessible and
/// adaptable one, M4(2): a room on the entrance storey with a WC and a basin (2.27a), its door opening outwards (2.27d).
///
/// Round 157: the hall in front of each such door wide enough for it by Table 1.1 - approached head on, 900; from the side, 1200 for a 750
/// door, 1050 for a 775, 900 for an 800 - and M4(2)'s every door off a hall or landing by Table 2.1, the same, a hall 900 at a door at least
/// (2.22a, c), what stands in it taken off (1.15b, 2.22b); a step up into the principal private entrance 150 at most (1.14c).
///
/// Round 158: a hall's or landing's narrowest width between its doors and stairs - the widest one can pass from each to every other - its
/// walls, guards and steps alone 900 at least under M4(2) (2.22a), and what stands in it, a radiator or a fitting, leaving 750 under M4(1) on
/// the entrance storey and M4(2) on every storey (1.15b, 2.22b).
///
/// Round 159: M4(3)'s halls 1050, 900 past a localised obstruction (3.24a, c, Diagram 3.4); and in all three, an obstruction no longer than
/// 2 m, not opposite or close to a doorway - over the 1500 of hall centred on it, Diagrams 2.3 and 3.4 shading it (1.15b, 2.22b, 3.24c).
///
/// Round 162: nor at a change of direction - within 300 of an inside corner where the hall turns, as Diagram 2.3 shades it.
///
/// Round 164: a block of flats - each flat a home of its own, entered by its principal private entrance off the common parts (Entrances), its
/// entrance storey that door's level and its principal storey its own: its WC there (1.17a, 2.27a), its doors (1.15a, Table 1.1), its WC's
/// door opening out (1.17d, 2.27d), its halls there under M4(1) (1.15b), a wheelchair user's storage on it (3.25a). The block's common
/// corridors, lobbies and landings as the communal parts of the approach route: 900 wide under M4(1) (1.6c); 1200 under M4(2), 1050 past a
/// localised obstruction (2.9c); 1200 under M4(3) (3.9b), with a level space 1500 across to pass or turn within 5 m of every part of them - so
/// one at each end and every 10 m (3.9d) - taken as a 1500 circle, to the nearest 50, in any common hall on the storey; and what stands in
/// them as in a home's hall (2.9d, 3.9c).
///
/// Round 167: each home's bathroom on its principal bedroom's storey - the room its widest double bed stands in: under M4(2) one with a WC, a
/// basin and a bath (2.29a); under M4(3), up to four bedspaces, one with a WC, a basin and an installed level access shower - a shower no
/// more than 20 high, a wet room's former (3.41a, b); five or more, a bath and a level access shower as well, in one bathroom or more on that
/// storey (3.43c) - the project not saying whether a home is wheelchair adaptable or accessible, the stricter is asked, as an adaptable one's
/// drawings show it can become (3.42b). Under M4(3), a power socket within 1 m of the foot or the head of each of a home's stairs, for a
/// stair-lift (3.30d); and a door entry phone in the main living space and the principal bedroom (3.44i).
///
/// Round 168: the project says whether a wheelchair user dwelling is wheelchair accessible, M4(3)(2)(b), or adaptable, (a) - Wheelchair
/// Accessible in the project's Properties, off for adaptable. Five bedspaces or more: an adaptable home a WC, a basin and a bath on the
/// principal bedroom's storey (3.42a), an accessible one the level access shower as well (3.43c). And each home's living space: under M4(2)
/// a living area - a living room, a dining room or a kitchen-diner - on the entrance storey (2.24a); under M4(3) the principal living area
/// there (3.31a), the living, dining and kitchen rooms together as big as Table 3.2 asks for its bedspaces, 25 m² for two and 2 more for
/// each more (3.31b), the kitchen - the room with the sink and the cooker - on the entrance storey, a dining room apart from it on the
/// same storey with a door between (3.32a), and its worktop, the kitchen's floor-standing units and appliances end to end, as long as Table
/// 3.3 asks of an adaptable home - 4330 for two bedspaces to 6730 for six to eight - or Table 3.4 of an accessible one, 6130 to 8530 (3.33a,
/// 3.34a); a corner unit's length taken as it is drawn, not along the worktop's mid-line.
///
/// Round 169: a wheelchair user's WC. On the entrance storey a wet room - a WC/cloakroom or a bathroom - with a WC, a basin and an installed
/// level access shower (3.37a), its door opening outwards (3.37c); with four bedspaces or more, two WCs at least in rooms of their own
/// (3.36b, Table 3.5); and where the home is wheelchair accessible, each WC's seat 400 up at least (3.36g) and each basin wall hung - put on a
/// wall - its rim 770 to 850 above the floor (3.36h).
///
/// Not done: two or more houses drawn in one model, which are taken together; the threshold itself (1.14b), not drawn. An extension is left
/// out, as Volume 1 is (0.2). 2.29c's potential level access shower; 3.34b to i's height adjustable section, sink, taps, oven space and
/// pull out shelf; 3.44k's telephone point beside the main socket, there being no such
/// fitting; bedhead controls (3.44j).
/// </summary>
public static class Visitable
{
    /// <summary>Whether these rules reach the project: a house in England, checked to M4(1) or M4(2), not an extension.</summary>
    public static bool Applies(BimDocument document)
    {
        var standard = document.ProjectInformation.ClearanceStandard;
        if (standard is not (ClearanceStandard.ApprovedDocumentM1 or ClearanceStandard.ApprovedDocumentM)) return false;
        if (FireDesign.UseOf(document) != BuildingUse.House || !Domestic.Rules(document)) return false;
        return !document.ProjectInformation.BuildingType.Contains("extension", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The principal private entrance: of the outside doors - not a garage's - the one an approach path comes to, or with none, one into a
    /// hall; then the lowest, the widest, the first drawn. Null with no outside door.
    /// </summary>
    public static Door? Entrance(BimDocument document) => Kept<Door?>(document, "entrance", () =>
    {
        var outside = document.All<Door>()
            .Select((door, order) => (Door: door, Order: order, Type: document.FindType<DoorType>(door.TypeId)))
            .Where(entry => entry.Type is { CurtainPanel: false } type && type.Operation != DoorOperation.Overhead && Doors.External(document, entry.Door, type)
                            && document.Find<Wall>(entry.Door.HostWallId) is not null
                            && !IntoGarage(document, entry.Door))
            .ToList();
        if (outside.Count == 0) return null;

        bool IntoHall(Door door) => Doors.RoomsBeside(document, door) is var (swing, other)
                                    && new[] { swing, other }.Any(room => room is not null && room.GetBoundary(document) is { IsEnclosed: true } boundary
                                                                          && Lighting.KindOf(document, room, boundary.Polygon) == LitRoom.Hall);

        return outside
            .OrderByDescending(entry => Approaches.IsApproachedEntrance(document, entry.Door))
            .ThenByDescending(entry => IntoHall(entry.Door))
            .ThenBy(entry => document.FindLevel(document.Find<Wall>(entry.Door.HostWallId)!.LevelId)?.Elevation ?? 0)
            .ThenByDescending(entry => Math.Round(Doors.ClearWidth(entry.Type!)))
            .ThenBy(entry => entry.Order)
            .Select(entry => entry.Door)
            .First();
    });

    /// <summary>The entrance storey: the level the principal private entrance is on (Appendix A).</summary>
    public static Guid? EntranceStorey(BimDocument document) =>
        Entrance(document) is { } door ? document.Find<Wall>(door.HostWallId)?.LevelId : null;

    /// <summary>
    /// The storeys Section 1B reaches (1.13): the entrance storey - and, where it has no habitable room, the principal storey, the level with
    /// the main living space, the biggest living room, or failing one the biggest habitable room.
    /// </summary>
    public static IReadOnlyList<Guid> Storeys(BimDocument document) => Kept<IReadOnlyList<Guid>>(document, "storeys", () =>
    {
        if (EntranceStorey(document) is not { } entrance) return Array.Empty<Guid>();
        var rooms = document.All<Room>()
            .Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3)
            .Select(entry => (entry.Room, entry.Boundary.Area, Kind: Lighting.KindOf(document, entry.Room, entry.Boundary.Polygon)))
            .Where(entry => Habitable(entry.Kind))
            .ToList();
        if (rooms.Count == 0 || rooms.Any(entry => entry.Room.LevelId == entrance)) return new[] { entrance };

        var principal = rooms
            .OrderByDescending(entry => entry.Kind is LitRoom.Living or LitRoom.Family)
            .ThenByDescending(entry => entry.Area)
            .First().Room.LevelId;
        return new[] { entrance, principal };
    });

    /// <summary>
    /// The storey visitors use, where Section 1B's WC and doors are asked for: the entrance storey, or the principal storey where the entrance
    /// storey has no habitable room. Null with no outside door.
    /// </summary>
    public static Guid? Storey(BimDocument document) => Storeys(document) is { Count: > 0 } storeys ? storeys[^1] : null;

    /// <summary>A dwelling Sections 1B and 2B reach: a house, all its rooms; or a flat of a block - its name, its principal private entrance, its rooms.</summary>
    public sealed record Home(string Name, Door Entrance, IReadOnlyList<Room> Rooms);

    /// <summary>
    /// The dwellings these rules reach: in a block of flats each flat with a principal private entrance (round 164); otherwise a house in
    /// England, not an extension, with an outside door - all its rooms.
    /// </summary>
    public static IReadOnlyList<Home> Homes(BimDocument document) => Kept<IReadOnlyList<Home>>(document, "homes", () =>
    {
        if (document.ProjectInformation.ClearanceStandard.IsUs()) return Array.Empty<Home>();
        if (Entrances.Block(document))
        {
            var rooms = document.All<Room>().Where(room => Dwellings.Of(room).Length > 0).GroupBy(Dwellings.Of, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => (IReadOnlyList<Room>)group.ToList(), StringComparer.OrdinalIgnoreCase);
            return Entrances.Principals(document).Where(entry => rooms.ContainsKey(entry.Key)).OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase)
                .Select(entry => new Home(entry.Key, entry.Value, rooms[entry.Key])).ToList();
        }

        if (FireDesign.UseOf(document) != BuildingUse.House || !Domestic.Rules(document) || document.ProjectInformation.BuildingType.Contains("extension", StringComparison.OrdinalIgnoreCase))
            return Array.Empty<Home>();
        return Entrance(document) is { } door ? new[] { new Home(string.Empty, door, document.All<Room>().ToList()) } : Array.Empty<Home>();
    });

    /// <summary>The house these rules reach, where the project is one: every room and door is its own.</summary>
    private static Home? House(BimDocument document) => Homes(document) is [{ Name.Length: 0 } house] ? house : null;

    /// <summary>The home a room is in - in a house, any room of it.</summary>
    public static Home? HomeOf(BimDocument document, Room? room) =>
        House(document) ?? (room is null ? null : Homes(document).FirstOrDefault(home => home.Rooms.Contains(room)));

    /// <summary>The home a door opens from or into - either side's.</summary>
    private static Home? HomeOf(BimDocument document, Door door) =>
        House(document) ?? (Doors.RoomsBeside(document, door) is var (swing, other) ? HomeOf(document, swing) ?? HomeOf(document, other) : null);

    /// <summary>The home a fitting stands in.</summary>
    public static Home? HomeAt(BimDocument document, Component piece) =>
        House(document) ?? HomeOf(document, RoomsOf.Containing(document, piece.LevelId, piece.Location));

    /// <summary>
    /// The storeys Section 1B reaches in a home (1.13): its entrance storey - its principal private entrance's level - and, where it has no
    /// habitable room there, its principal storey, the level of its main living space, the biggest living room, or failing one the biggest
    /// habitable room.
    /// </summary>
    public static IReadOnlyList<Guid> Storeys(BimDocument document, Home home) => Kept<IReadOnlyList<Guid>>(document, $"storeys {home.Name} {home.Entrance.Id}", () =>
    {
        if (document.Find<Wall>(home.Entrance.HostWallId)?.LevelId is not { } entrance) return Array.Empty<Guid>();
        var rooms = home.Rooms
            .Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3)
            .Select(entry => (entry.Room, entry.Boundary.Area, Kind: Lighting.KindOf(document, entry.Room, entry.Boundary.Polygon)))
            .Where(entry => Habitable(entry.Kind))
            .ToList();
        if (rooms.Count == 0 || rooms.Any(entry => entry.Room.LevelId == entrance)) return new[] { entrance };
        var principal = rooms.OrderByDescending(entry => entry.Kind is LitRoom.Living or LitRoom.Family).ThenByDescending(entry => entry.Area).First().Room.LevelId;
        return new[] { entrance, principal };
    });

    /// <summary>A habitable room, as Appendix A has one: a room for living in, a kitchen too - not a bathroom, a utility room, a hall, a stair or a garage.</summary>
    public static bool Habitable(LitRoom kind) => kind is LitRoom.Living or LitRoom.Family or LitRoom.Dining or LitRoom.Kitchen or LitRoom.Study or LitRoom.Bedroom;

    /// <summary>Whether a room is habitable, as Appendix A has it.</summary>
    public static bool Habitable(BimDocument document, Room room) =>
        room.GetBoundary(document) is { IsEnclosed: true } boundary && boundary.Polygon.Count >= 3 && Habitable(Lighting.KindOf(document, room, boundary.Polygon));

    /// <summary>The fittings standing in a room.</summary>
    private static IEnumerable<ComponentType> Fittings(BimDocument document, Room room) =>
        room.GetBoundary(document) is { IsEnclosed: true } boundary && boundary.Polygon.Count >= 3
            ? document.All<Component>()
                .Where(piece => piece.LevelId == room.LevelId && Polygon2D.Contains(boundary.Polygon, piece.Location))
                .Select(piece => document.FindType<ComponentType>(piece.TypeId))
                .OfType<ComponentType>()
            : Enumerable.Empty<ComponentType>();

    /// <summary>
    /// Whether a room is the one the standard asks for on the storey visitors use: one with a WC - under M4(2), with a WC and a basin; under
    /// M4(3), a wet room with a WC, a basin and an installed level access shower (3.37a, round 169).
    /// </summary>
    public static bool IsWcRoom(BimDocument document, Room room, ClearanceStandard standard)
    {
        var fittings = Fittings(document, room).ToList();
        return fittings.Any(Bathrooms.IsWc) && (standard == ClearanceStandard.ApprovedDocumentM1 || fittings.Any(type => type.Form == ComponentForm.Basin))
               && (standard != ClearanceStandard.ApprovedDocumentM3 || fittings.Any(LevelAccess));
    }

    /// <summary>The storeys a home's WC room may be on: under M4(1) the entrance storey or the principal storey (1.17a); under M4(2) the entrance storey (2.27a).</summary>
    private static IReadOnlyList<Guid> WcStoreys(BimDocument document, Home home, ClearanceStandard standard) =>
        standard == ClearanceStandard.ApprovedDocumentM1 ? Storeys(document, home)
        : document.Find<Wall>(home.Entrance.HostWallId)?.LevelId is { } entrance ? new[] { entrance } : Array.Empty<Guid>();

    /// <summary>A home's rooms with a WC - under M4(2), a WC and a basin - on the storeys it may be on.</summary>
    private static IReadOnlyList<Room> WcRooms(BimDocument document, Home home, ClearanceStandard standard) =>
        Kept<IReadOnlyList<Room>>(document, $"wc rooms {standard} {home.Name} {home.Entrance.Id}", () =>
        {
            var storeys = WcStoreys(document, home, standard);
            return home.Rooms.Where(room => storeys.Contains(room.LevelId) && IsWcRoom(document, room, standard)).ToList();
        });

    /// <summary>The doors into a room, and whether each opens into it.</summary>
    private static IEnumerable<(Door Door, bool Into)> DoorsOf(BimDocument document, Room room) =>
        document.All<Door>()
            .Where(door => document.Find<Wall>(door.HostWallId)?.LevelId == room.LevelId)
            .Select(door => (Door: door, Rooms: Doors.RoomsBeside(document, door)))
            .Where(entry => entry.Rooms.Swing == room || entry.Rooms.Other == room)
            .Select(entry => (entry.Door, entry.Rooms.Swing == room));

    /// <summary>Whether a door is into a garage, either side.</summary>
    private static bool IntoGarage(BimDocument document, Door door) =>
        Doors.RoomsBeside(document, door) is var (swing, other) && new[] { swing, other }.Any(room => room is not null && Doors.Garage(document, room));

    /// <summary>
    /// What the house as a whole falls short of: no room with a WC on the storey visitors use - under M4(2), with a WC and a basin on the
    /// entrance storey - said of the principal private entrance.
    /// </summary>
    public static IReadOnlyList<(Element Element, string Said)> Problems(BimDocument document)
    {
        // A wheelchair user dwelling: its storage and transfer space on the entrance storey (3.25a, round 160) - each flat's (round 164); its
        // bathroom, stair-lift sockets and entry phones (3.41, 3.43c, 3.30d, 3.44i, round 167).
        var standard = document.ProjectInformation.ClearanceStandard;
        if (standard == ClearanceStandard.ApprovedDocumentM3)
            return WheelchairStores(document)
                .Concat(Homes(document).SelectMany(home => BathroomProblems(document, home, standard).Concat(StairLiftSockets(document, home)).Concat(EntryPhones(document, home))
                    .Concat(LivingProblems(document, home, standard)).Concat(WcProblems(document, home))))
                .ToList();
        if (standard is not (ClearanceStandard.ApprovedDocumentM1 or ClearanceStandard.ApprovedDocumentM)) return Array.Empty<(Element, string)>();

        var found = new List<(Element, string)>();
        foreach (var home in Homes(document))
        {
            // An accessible and adaptable dwelling's bathroom on its principal bedroom's storey (2.29a, round 167); its living area (2.24a, round 168).
            if (standard == ClearanceStandard.ApprovedDocumentM) found.AddRange(BathroomProblems(document, home, standard).Concat(LivingProblems(document, home, standard)));

            var storeys = WcStoreys(document, home, standard);
            if (!home.Rooms.Any(room => storeys.Contains(room.LevelId)) || WcRooms(document, home, standard).Count > 0) continue;
            var names = string.Join(" or ", storeys.Select(id => document.FindLevel(id)?.Name ?? "the storey").Distinct());
            var who = home.Name.Length > 0 ? $"{home.Name}: " : string.Empty;
            found.Add((home.Entrance, standard == ClearanceStandard.ApprovedDocumentM1
                ? $"{who}no room on {names} has a WC: Approved Document M (M4(1) 1.17a) asks for a room with a WC - a cloakroom or a bathroom - on the entrance storey, or on the principal storey where the entrance storey has no habitable room."
                : $"{who}no room on {names} has a WC and a basin: Approved Document M (M4(2) 2.27a) asks for a room on the entrance storey with a WC and a basin - a cloakroom or a bathroom."));
        }

        return found;
    }

    /// <summary>
    /// What a door falls short of as the visitable dwelling's - the principal private entrance's width, a habitable room's or the WC room's
    /// door's width on the storey visitors use - and, under M4(1) or M4(2), whether the WC room's door opens outwards.
    /// </summary>
    public static IReadOnlyList<(string Said, string Rule)> DoorProblems(BimDocument document, Door door, DoorType type, ClearanceStandard standard)
    {
        if (standard is not (ClearanceStandard.ApprovedDocumentM1 or ClearanceStandard.ApprovedDocumentM or ClearanceStandard.ApprovedDocumentM3) || standard != document.ProjectInformation.ClearanceStandard)
            return Array.Empty<(string, string)>();
        if (document.Find<Wall>(door.HostWallId) is not { } wall || HomeOf(document, door) is not { } home) return Array.Empty<(string, string)>();
        var house = home.Name.Length == 0;
        var problems = new List<(string, string)>();
        var clear = Doors.ClearWidth(type);
        var external = Doors.External(document, door, type);
        var pair = type.Operation == DoorOperation.DoubleSwing || type.LeafCount >= 2;
        var (swing, other) = Doors.RoomsBeside(document, door);

        if (standard == ClearanceStandard.ApprovedDocumentM1)
        {
            // The front door: 775 clear (1.14a, Diagram 1.1) - a standard 826 leaf up to 44 thick is taken to give it.
            if (house && external && door == home.Entrance && clear < 775 - 0.5)
                problems.Add(($"it gives {clear:0} clear{(pair ? " through its main leaf" : string.Empty)}.",
                    "Approved Document M (M4(1) 1.14a, Diagram 1.1) asks for 775 clear through the principal private entrance - a standard 826 leaf up to 44 thick is taken to give it."));

            // The step up into it: 150 at most, at the threshold's outside face (1.14c, round 157).
            if (house && external && door == home.Entrance && StepUp(document, door) is { } rise && rise > 150 + 0.5)
                problems.Add(($"it is {rise:0} up from the ground outside it.",
                    "Approved Document M (M4(1) 1.14b, c) asks the principal private entrance for an accessible threshold - level, or 15 high at most - and, where a step into the dwelling cannot be avoided, a rise of 150 at most, at the threshold's outside face."));

            // A door to a habitable room or to the room with the WC, on the storey visitors use: 750 at least, and as Table 1.1 asks off the
            // hall it opens off - 900 wide approached head on; from the side 1200 for 750, 1050 for 775, 900 for 800 (1.15a, round 157).
            // A flat's door off the common parts is its entrance (1.14a, Entrances), not a door to a room.
            var reached = !external && door != home.Entrance && Storeys(document, home).Contains(wall.LevelId)
                && new[] { swing, other }.Any(room => room is not null && home.Rooms.Contains(room) && (Habitable(document, room) || IsWcRoom(document, room, standard)));
            const string table = "Approved Document M (M4(1) 1.15a, Table 1.1) asks a door to a habitable room or to the room with the WC on the entrance storey for 750 clear at least, off a hall 900 wide approached head on; approached from the side, 750 off a hall 1200 wide, 775 off 1050, 800 off 900 - a radiator or fitting not opposite it (1.15b).";
            if (reached && clear < 750 - 0.5)
                problems.Add(($"it gives {clear:0} clear.", table));
            else if (reached && HallProblem(document, door, type, table) is { } narrow)
                problems.Add(narrow);
        }

        // The WC room's door opens outwards (1.17d, 2.27d, 3.37c) - unless another room with a WC on the storeys it may be on has only doors opening out of it.
        if (!external && swing is not null && WcRooms(document, home, standard).Contains(swing)
            && !WcRooms(document, home, standard).Any(room => room != swing && DoorsOf(document, room).All(entry => !entry.Into) && DoorsOf(document, room).Any()))
            problems.Add(($"it opens into {swing.Name}, the room with the WC{standard switch { ClearanceStandard.ApprovedDocumentM => " and basin", ClearanceStandard.ApprovedDocumentM3 => ", basin and level access shower", _ => string.Empty }} on {document.FindLevel(swing.LevelId)?.Name ?? "the entrance storey"}.",
                standard switch
                {
                    ClearanceStandard.ApprovedDocumentM1 => "Approved Document M (M4(1) 1.17d) asks the door to the room with the WC to open outwards - Flip Facing in Properties.",
                    ClearanceStandard.ApprovedDocumentM => "Approved Document M (M4(2) 2.27d) asks the door to the entrance storey's room with the WC and basin to open outwards - Flip Facing in Properties.",
                    _ => "Approved Document M (M4(3) 3.37c) asks the door to the entrance storey's wet room, with its WC, basin and level access shower, to open outwards - Flip Facing in Properties."
                }));
        return problems;
    }

    // ---- the hall in front of a door (Table 1.1, Table 2.1, round 157) ---------------------------------------------------------------

    /// <summary>
    /// The hall a door is approached from - the room either side of it that is a hall, landing, corridor or passage - and how: head on, the
    /// hall running on ahead of the door further than it is wide; or from the side. Its clear width there, mm: across the hall a little way
    /// in front of a door approached head on; straight out from a door approached from the side, to the far wall or whatever stands in the
    /// way - a radiator, a fitting, a stair's steps (1.15b, 2.22b). None where neither side is a hall.
    /// </summary>
    public static (Room Hall, bool HeadOn, double Width)? HallAt(BimDocument document, Door door)
    {
        if (document.Find<Wall>(door.HostWallId) is not { } wall || document.GetWallType(wall) is not { } wallType) return null;
        var (swing, other) = Doors.RoomsBeside(document, door);
        var hall = new[] { swing, other }.FirstOrDefault(room => room is not null && FireSeparation.Circulation(room) && !room.Name.Contains("stair", StringComparison.OrdinalIgnoreCase));
        if (hall is null || hall.GetBoundary(document) is not { IsEnclosed: true } boundary || boundary.Polygon.Count < 3) return null;
        var outline = boundary.Polygon;

        var half = wallType.Structure.TotalWidth / 2;
        var middle = wall.PointAt(wallType.Structure, door.DistanceAlongWall, 0);
        var into = wall.PointAt(wallType.Structure, door.DistanceAlongWall, half + 150);
        var normal = (into - middle).NormalisedOrDefault(Vector2D.UnitX);
        if (!Polygon2D.Contains(outline, into))
        {
            normal = new Vector2D(-normal.X, -normal.Y);
            if (!Polygon2D.Contains(outline, middle + normal * (half + 150))) return null;
        }

        var along = new Vector2D(-normal.Y, normal.X);
        var face = middle + normal * half;

        // The hall's sides and what stands in it: fittings low enough to be in the way, columns, the steps of a stair on the storey.
        var edges = Enumerable.Range(0, outline.Count).Select(i => (outline[i], outline[(i + 1) % outline.Count])).ToList();
        void Add(IReadOnlyList<Point2D> shape) => edges.AddRange(Enumerable.Range(0, shape.Count).Select(i => (shape[i], shape[(i + 1) % shape.Count])));
        var floor = document.FindLevel(hall.LevelId)?.Elevation ?? 0;
        foreach (var piece in document.All<Component>().Where(piece => piece.LevelId == hall.LevelId && Polygon2D.Contains(outline, piece.Location)))
            if (document.FindType<ComponentType>(piece.TypeId) is { Depth: >= 50 } pieceType && ComponentHosting.BaseElevation(document, piece, pieceType) - floor < 2000)
                Add(ComponentModel.Footprint(pieceType, ComponentModel.FrameOf(piece, 0)));
        foreach (var column in document.All<Column>().Where(column => column.LevelId == hall.LevelId))
            if (document.FindType<ColumnType>(column.TypeId) is { } columnType && column.Outline(columnType) is { Count: >= 3 } shape && shape.Any(point => Polygon2D.Contains(outline, point)))
                Add(shape);
        foreach (var stair in document.All<Stair>())
        foreach (var flight in Stairs.Flights(document, stair).Where(flight => flight.LevelId == hall.LevelId))
        foreach (var step in flight.Layout.Steps.Where(step => step.Outline.Count >= 3 && step.Outline.Any(point => Polygon2D.Contains(outline, point))))
            Add(step.Outline);

        double Ray(Point2D from, Vector2D way)
        {
            var best = 20000.0;
            foreach (var (p, q) in edges)
            {
                var edge = q - p;
                var denominator = way.Cross(edge);
                if (Math.Abs(denominator) < 1e-9) continue;
                var t = (p - from).Cross(edge) / denominator;
                var u = (p - from).Cross(way) / denominator;
                if (t > 0.5 && u >= -1e-9 && u <= 1 + 1e-9) best = Math.Min(best, t);
            }

            return best;
        }

        var forward = Ray(face, normal);
        var probe = face + normal * Math.Min(600, forward / 2);
        var lateral = Ray(probe, along) + Ray(probe, new Vector2D(-along.X, -along.Y));
        return forward > lateral + 1 ? (hall, true, lateral) : (hall, false, forward);
    }

    // ---- a hall's narrowest width (1.15b, 2.22a, b, round 158) ------------------------------------------------------------------------

    /// <summary>Whether a room is a hall in a home's sense: a hall, landing, corridor, passage or lobby - not a stair, a porch, or a bathroom off one.</summary>
    public static bool IsHall(Room room) =>
        new[] { "hall", "landing", "corridor", "passage", "lobby" }.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase))
        && !new[] { "stair", "porch" }.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase)) && !Ventilation.WetByName(room.Name);

    /// <summary>
    /// The narrowest a hall is where one passes through it - the widest one can go from each of its doors, and the foot or head of each stair
    /// in it, to every other - mm: between its walls, guards and steps alone; and with what stands in it too, fittings under 2000 and columns.
    /// The floor's holes - a stairwell - are no way through. None where fewer than two ways lead into it.
    /// </summary>
    public static (double Walls, double Clear)? Narrowest(BimDocument document, Room hall) =>
        Kept(document, $"narrowest {hall.Id}", () => Measure(document, hall));

    private static (double Walls, double Clear)? Measure(BimDocument document, Room hall)
    {
        if (hall.GetBoundary(document) is not { IsEnclosed: true } boundary || boundary.Polygon.Count < 3) return null;
        var outline = boundary.Polygon;
        var floorAt = document.FindLevel(hall.LevelId)?.Elevation ?? 0;

        // What fixes its width: its sides, guards, and the steps of stairs on its floor; what stands in it as well.
        var fixedEdges = Enumerable.Range(0, outline.Count).Select(i => (outline[i], outline[(i + 1) % outline.Count])).ToList();
        var solids = new List<IReadOnlyList<Point2D>>();
        foreach (var railing in document.All<Railing>().Where(railing => railing.LevelId == hall.LevelId && railing.Path.Count >= 2))
            for (var i = 0; i + 1 < railing.Path.Count; i++) fixedEdges.Add((railing.Path[i], railing.Path[i + 1]));
        var targets = new List<Point2D>();
        foreach (var stair in document.All<Stair>())
        foreach (var flight in Stairs.Flights(document, stair))
        {
            var steps = flight.Layout.Steps.Where(step => step.Outline.Count >= 3).ToList();
            if (steps.Count == 0) continue;
            if (flight.LevelId == hall.LevelId)
            {
                foreach (var step in steps.Where(step => step.Outline.Any(point => Polygon2D.Contains(outline, point))))
                {
                    solids.Add(step.Outline);
                    fixedEdges.AddRange(Enumerable.Range(0, step.Outline.Count).Select(i => (step.Outline[i], step.Outline[(i + 1) % step.Outline.Count])));
                }

                // Its foot: in front of its first riser.
                var first = steps[0];
                var foot = first.RiserFrom.MidpointTo(first.RiserTo) - first.Up * 450;
                if (Polygon2D.Contains(outline, foot)) targets.Add(foot);
            }

            // Its head on this floor: beyond its top step.
            if (flight.TopLevelId == hall.LevelId)
            {
                var last = steps[^1];
                var far = last.Outline.OrderByDescending(point => (point - last.RiserFrom).Dot(last.Up)).Take(2).ToList();
                var head = far[0].MidpointTo(far[1]) + last.Up * 450;
                if (Polygon2D.Contains(outline, head)) targets.Add(head);
            }
        }

        var standing = new List<IReadOnlyList<Point2D>>();
        foreach (var piece in document.All<Component>().Where(piece => piece.LevelId == hall.LevelId && Polygon2D.Contains(outline, piece.Location)))
            if (document.FindType<ComponentType>(piece.TypeId) is { Depth: >= 50 } pieceType && ComponentHosting.BaseElevation(document, piece, pieceType) - floorAt < 2000)
                standing.Add(ComponentModel.Footprint(pieceType, ComponentModel.FrameOf(piece, 0)));
        foreach (var column in document.All<Column>().Where(column => column.LevelId == hall.LevelId))
            if (document.FindType<ColumnType>(column.TypeId) is { } columnType && column.Outline(columnType) is { Count: >= 3 } shape && shape.Any(point => Polygon2D.Contains(outline, point)))
                standing.Add(shape);
        var standingEdges = standing.SelectMany(shape => Enumerable.Range(0, shape.Count).Select(i => (shape[i], shape[(i + 1) % shape.Count]))).ToList();

        // Its doors: a point in front of each, as far in as half the hall there, up to 450.
        foreach (var door in document.All<Door>())
        {
            if (document.Find<Wall>(door.HostWallId) is not { } wall || wall.LevelId != hall.LevelId || document.GetWallType(wall) is not { } wallType) continue;
            var (swing, other) = Doors.RoomsBeside(document, door);
            if (swing != hall && other != hall) continue;
            var half = wallType.Structure.TotalWidth / 2;
            var middle = wall.PointAt(wallType.Structure, door.DistanceAlongWall, 0);
            var normal = (wall.PointAt(wallType.Structure, door.DistanceAlongWall, half + 150) - middle).NormalisedOrDefault(Vector2D.UnitX);
            if (!Polygon2D.Contains(outline, middle + normal * (half + 150))) normal = new Vector2D(-normal.X, -normal.Y);
            targets.Add(middle + normal * (half + 150));
        }

        if (targets.Count < 2) return null;

        // The floor under it, its holes no way through.
        var floors = document.All<Floor>().Where(floor => floor.LevelId == hall.LevelId && floor.Boundary.Count >= 3).ToList();
        bool Walkable(Point2D point) => Polygon2D.Contains(outline, point) && (floors.Count == 0 || floors.Any(floor => floor.Contains(point)))
                                        && !solids.Any(shape => Polygon2D.Contains(shape, point));

        const double cell = 25;
        var (x0, x1) = (outline.Min(point => point.X), outline.Max(point => point.X));
        var (y0, y1) = (outline.Min(point => point.Y), outline.Max(point => point.Y));
        var (nx, ny) = ((int)Math.Ceiling((x1 - x0) / cell), (int)Math.Ceiling((y1 - y0) / cell));
        if (nx < 1 || ny < 1 || (long)nx * ny > 400_000) return null;
        Point2D At(int i, int j) => new(x0 + (i + 0.5) * cell, y0 + (j + 0.5) * cell);
        static double Nearest(Point2D point, List<(Point2D, Point2D)> edges) =>
            edges.Count == 0 ? double.MaxValue : edges.Min(edge => Line2D.DistanceFromSegment(point, edge.Item1, edge.Item2));

        var walls = new double[nx, ny];
        var clear = new double[nx, ny];
        for (var i = 0; i < nx; i++)
        for (var j = 0; j < ny; j++)
        {
            var point = At(i, j);
            if (!Walkable(point)) { walls[i, j] = clear[i, j] = -1; continue; }
            walls[i, j] = Nearest(point, fixedEdges);
            clear[i, j] = standing.Any(shape => Polygon2D.Contains(shape, point)) ? -1 : Math.Min(walls[i, j], Nearest(point, standingEdges));
        }

        double Bottleneck(double[,] room)
        {
            // Each way in: the roomiest cell within 600 of it - and from there uphill to where the hall is roomiest, its middle, so that a hall
            // wider than 1500 is not read as narrow as the reach from its doors (round 164).
            var ends = new List<int>();
            foreach (var target in targets)
            {
                var (best, value) = (-1, 0.0);
                for (var i = 0; i < nx; i++)
                for (var j = 0; j < ny; j++)
                    if (room[i, j] > value && At(i, j).DistanceTo(target) <= 600) (best, value) = (i * ny + j, room[i, j]);
                if (best < 0) continue;
                var (ci, cj) = (best / ny, best % ny);
                while (true)
                {
                    var (ni, nj) = (ci, cj);
                    for (var di = -1; di <= 1; di++)
                    for (var dj = -1; dj <= 1; dj++)
                    {
                        var (a, b) = (ci + di, cj + dj);
                        if (a >= 0 && b >= 0 && a < nx && b < ny && room[a, b] > room[ni, nj] + 1e-9) (ni, nj) = (a, b);
                    }

                    if ((ni, nj) == (ci, cj)) break;
                    (ci, cj) = (ni, nj);
                }

                ends.Add(ci * ny + cj);
            }

            if (ends.Count < 2) return double.MaxValue;
            var parent = Enumerable.Range(0, nx * ny).ToArray();
            int Root(int k) { while (parent[k] != k) k = parent[k] = parent[parent[k]]; return k; }
            var on = new bool[nx * ny];
            foreach (var k in Enumerable.Range(0, nx * ny).Where(k => room[k / ny, k % ny] >= 0).OrderByDescending(k => room[k / ny, k % ny]))
            {
                on[k] = true;
                var (i, j) = (k / ny, k % ny);
                foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var (a, b) = (i + di, j + dj);
                    if (a < 0 || b < 0 || a >= nx || b >= ny || !on[a * ny + b]) continue;
                    parent[Root(a * ny + b)] = Root(k);
                }

                if (ends.All(end => on[end]) && ends.Select(Root).Distinct().Count() == 1) return 2 * room[i, j];
            }

            return 0;
        }

        // Widths to the nearest 10: a cell's middle lies within half a cell of the hall's middle line, so twice its clearance is short of the
        // width by a cell at most - given back, the width is read no narrower than it is, and no more than a cell wider.
        double Width(double measured) => measured >= double.MaxValue / 2 ? double.MaxValue : Math.Round((measured + cell) / 10) * 10;
        return (Width(Bottleneck(walls)), Width(Bottleneck(clear)));
    }

    /// <summary>
    /// What a home's hall comes to - "Hall: 1020 clear at its narrowest, 910 past what stands in it" - with what Approved Document M asks of it
    /// that it falls short of: under M4(2), 900 between its walls (2.22a) and 750 past a radiator or fitting (2.22b), on every storey; under
    /// M4(1), 750 past what stands in it on the entrance storey (1.15b). Null for any other room, or where the rules do not reach it.
    /// </summary>
    public static string? HallVerdict(BimDocument document, Room room)
    {
        var standard = document.ProjectInformation.ClearanceStandard;
        if (standard is not (ClearanceStandard.ApprovedDocumentM or ClearanceStandard.ApprovedDocumentM1 or ClearanceStandard.ApprovedDocumentM3) || !IsHall(room) || !Domestic.Rules(document, room)) return null;
        // A block's common corridors, lobbies and landings: the communal parts of the approach route (round 164).
        if (Entrances.Block(document) && Dwellings.Of(room).Length == 0) return Entrances.Common(document, room) ? ApproachVerdict(document, room, standard) : null;
        if (standard == ClearanceStandard.ApprovedDocumentM1 && (HomeOf(document, room) is not { } home || !Storeys(document, home).Contains(room.LevelId))) return null;
        if (Narrowest(document, room) is not var (walls, clear) || walls >= double.MaxValue / 2) return null;

        // Its widths, by the category: M4(1) asks no hall width but 750 past what stands in it; M4(2) 900 and 750; M4(3) 1050 and 900.
        var (paragraph, wide, past) = standard switch
        {
            ClearanceStandard.ApprovedDocumentM1 => ("M4(1) 1.15b", 0.0, 750.0),
            ClearanceStandard.ApprovedDocumentM => ("M4(2) 2.22", 900.0, 750.0),
            _ => ("M4(3) 3.24", 1050.0, 900.0)
        };
        var said = new List<string> { $"{walls:0} clear at its narrowest{(clear < walls - 5 ? $", {clear:0} past what stands in it" : string.Empty)}" };
        if (wide > 0 && walls < wide - 0.5)
            said.Add($"Approved Document M ({paragraph}a) asks every hall and landing {wide:0} clear - it is {walls:0} between its walls at its narrowest");
        if (clear < past - 0.5 && !(walls < past - 0.5))
            said.Add($"Approved Document M ({paragraph}{(standard == ClearanceStandard.ApprovedDocumentM1 ? string.Empty : standard == ClearanceStandard.ApprovedDocumentM ? "b" : "c, Diagram 3.4")}) asks a hall never narrower than {past:0} past a radiator or fitting in it - it is {clear:0} past what stands in it");

        // What stands in it: no longer than 2 m, and not opposite or close to a doorway - over the 1500 of hall centred on it (Diagrams 2.3, 3.4).
        var rule = standard == ClearanceStandard.ApprovedDocumentM1 ? "M4(1) 1.15b" : standard == ClearanceStandard.ApprovedDocumentM ? "M4(2) 2.22b, Diagram 2.3" : "M4(3) 3.24c, Diagram 3.4";
        foreach (var (name, footprint) in Obstructions(document, room))
        {
            var longest = Enumerable.Range(0, footprint.Count).Max(i => footprint[i].DistanceTo(footprint[(i + 1) % footprint.Count]));
            if (longest > 2000 + 0.5)
                said.Add($"Approved Document M ({rule}) asks a localised obstruction no longer than 2 m - {name} is {longest:0} long");
            if (DoorwayNear(document, room, footprint) is { } doorway)
                said.Add($"Approved Document M ({rule}) asks no localised obstruction opposite or close to a doorway - {name} stands in front of {doorway}");
            else if (AtTurn(document, room, footprint) is { } apart)
                said.Add($"Approved Document M ({rule}) asks no localised obstruction at a change of direction - {name} stands {apart:0} from the inside corner where the hall turns");
        }

        return $"Hall: {string.Join("; ", said)}";
    }

    /// <summary>
    /// What a block's common corridor, lobby or landing comes to as part of the approach route (round 164) - "Approach route: 1880 clear at its
    /// narrowest" - with what Approved Document M asks of it that it falls short of: under M4(1) 900 (1.6c); under M4(2) 1200, 1050 past a
    /// localised obstruction (2.9c), the obstruction not opposite or close to a doorway, at a change of direction or over 2 m long (2.9d); under
    /// M4(3) 1200 (3.9b), the obstructions as 3.9c, and a level space 1500 across to pass or turn within 5 m of every part of it (3.9d).
    /// </summary>
    private static string? ApproachVerdict(BimDocument document, Room room, ClearanceStandard standard)
    {
        if (Narrowest(document, room) is not var (walls, clear) || walls >= double.MaxValue / 2) return null;
        var said = new List<string> { $"{walls:0} clear at its narrowest{(clear < walls - 5 ? $", {clear:0} past what stands in it" : string.Empty)}" };
        switch (standard)
        {
            case ClearanceStandard.ApprovedDocumentM1:
                if (clear < 900 - 0.5)
                    said.Add($"Approved Document M (M4(1) 1.6c) asks the approach route to the dwellings 900 wide at least - it is {clear:0} clear at its narrowest");
                break;
            case ClearanceStandard.ApprovedDocumentM:
                if (walls < 1200 - 0.5)
                    said.Add($"Approved Document M (M4(2) 2.9c) asks the communal parts of the approach route 1200 clear - it is {walls:0} between its walls at its narrowest");
                else if (clear < 1050 - 0.5)
                    said.Add($"Approved Document M (M4(2) 2.9c) asks the communal parts of the approach route 1050 clear past a localised obstruction - it is {clear:0} past what stands in it");
                break;
            default:
                if (Math.Min(walls, clear) < 1200 - 0.5)
                    said.Add($"Approved Document M (M4(3) 3.9b) asks the approach route 1200 clear, private or communal - it is {Math.Min(walls, clear):0} at its narrowest{(clear < walls - 5 ? " past what stands in it" : string.Empty)}");
                if (Turning(document, room) is { } far)
                    said.Add($"Approved Document M (M4(3) 3.9d) asks a level space 1500 square to pass or turn at each end of the approach route and at most every 10 m - {(far >= double.MaxValue / 2 ? "there is no place 1500 across in it or the common parts beside it" : $"part of it is {far / 1000:0.0} m from one")}");
                break;
        }

        if (standard != ClearanceStandard.ApprovedDocumentM1)
        {
            var rule = standard == ClearanceStandard.ApprovedDocumentM ? "M4(2) 2.9d" : "M4(3) 3.9c";
            foreach (var (name, footprint) in Obstructions(document, room))
            {
                var longest = Enumerable.Range(0, footprint.Count).Max(i => footprint[i].DistanceTo(footprint[(i + 1) % footprint.Count]));
                if (longest > 2000 + 0.5)
                    said.Add($"Approved Document M ({rule}) asks a localised obstruction no longer than 2 m - {name} is {longest:0} long");
                if (DoorwayNear(document, room, footprint) is { } doorway)
                    said.Add($"Approved Document M ({rule}) asks no localised obstruction opposite or close to a doorway - {name} stands in front of {doorway}");
                else if (AtTurn(document, room, footprint) is { } apart)
                    said.Add($"Approved Document M ({rule}) asks no localised obstruction at a change of direction - {name} stands {apart:0} from the inside corner where the route turns");
            }
        }

        return $"Approach route: {string.Join("; ", said)}";
    }

    /// <summary>
    /// How far part of a block's common corridor, lobby or landing is from a level space 1500 across to pass or turn in - a place 750 clear of
    /// the sides of a common hall on its storey, to the nearest 50 - when more than 5 m, so that one at each end and every 10 m is wanting
    /// (M4(3) 3.9d); the largest number where there is none; null where every part of it is within 5 m of one.
    /// </summary>
    private static double? Turning(BimDocument document, Room room) => Kept<double?>(document, $"turning {room.Id}", () =>
    {
        if (room.GetBoundary(document) is not { IsEnclosed: true } boundary || boundary.Polygon.Count < 3) return null;
        var places = Kept<List<Point2D>>(document, $"turning places {room.LevelId}", () =>
        {
            var found = new List<Point2D>();
            foreach (var hall in document.All<Room>().Where(each => each.LevelId == room.LevelId && IsHall(each) && Dwellings.Of(each).Length == 0 && Entrances.Common(document, each)))
            {
                if (hall.GetBoundary(document) is not { IsEnclosed: true } shape || shape.Polygon.Count < 3) continue;
                var outline = shape.Polygon;
                var edges = Enumerable.Range(0, outline.Count).Select(i => (outline[i], outline[(i + 1) % outline.Count])).ToList();
                foreach (var point in Grid(outline, 50))
                    if (edges.Min(edge => Line2D.DistanceFromSegment(point, edge.Item1, edge.Item2)) >= 750 - 25 - 0.5) found.Add(point);
            }

            // Thinned to one in a 100 square, near enough for distances of metres.
            return found.GroupBy(point => (Math.Floor(point.X / 100), Math.Floor(point.Y / 100))).Select(group => group.First()).ToList();
        });

        var cells = Grid(boundary.Polygon, 200).ToList();
        if (cells.Count == 0) return null;
        if (places.Count == 0) return double.MaxValue;
        var far = cells.Max(cell => places.Min(place => place.DistanceTo(cell)));
        return far > 5000 + 0.5 ? far : null;
    });

    /// <summary>The middles of the squares so big on a grid that fall inside an outline.</summary>
    private static IEnumerable<Point2D> Grid(IReadOnlyList<Point2D> outline, double step)
    {
        var (x0, x1) = (outline.Min(point => point.X), outline.Max(point => point.X));
        var (y0, y1) = (outline.Min(point => point.Y), outline.Max(point => point.Y));
        if ((x1 - x0) * (y1 - y0) / (step * step) > 400_000) yield break;
        for (var x = x0 + step / 2; x < x1; x += step)
        for (var y = y0 + step / 2; y < y1; y += step)
            if (Polygon2D.Contains(outline, new Point2D(x, y)))
                yield return new Point2D(x, y);
    }

    /// <summary>
    /// What stands in a hall as a localised obstruction, a radiator's like: fittings under 2000 and 100 deep or more - not a socket's or a
    /// network box's few centimetres - by name and footprint.
    /// </summary>
    private static IEnumerable<(string Name, IReadOnlyList<Point2D> Footprint)> Obstructions(BimDocument document, Room hall)
    {
        if (hall.GetBoundary(document) is not { IsEnclosed: true } boundary || boundary.Polygon.Count < 3) yield break;
        var floorAt = document.FindLevel(hall.LevelId)?.Elevation ?? 0;
        foreach (var piece in document.All<Component>().Where(piece => piece.LevelId == hall.LevelId && Polygon2D.Contains(boundary.Polygon, piece.Location)))
            if (document.FindType<ComponentType>(piece.TypeId) is { Depth: >= 100 } type && ComponentHosting.BaseElevation(document, piece, type) - floorAt < 2000)
                yield return ($"the {type.Name.Split(" - ")[0].ToLowerInvariant()}", ComponentModel.Footprint(type, ComponentModel.FrameOf(piece, 0)));
    }

    /// <summary>
    /// How close something standing in a hall comes to an inside corner where the hall turns - a corner of its outline turning back into it,
    /// both its sides 300 long at least, not a jog where walls of two thicknesses meet - when within 300 of it, as Diagram 2.3 shades the
    /// corners of a change of direction (round 162); none where it stands clear of them.
    /// </summary>
    private static double? AtTurn(BimDocument document, Room hall, IReadOnlyList<Point2D> footprint)
    {
        if (hall.GetBoundary(document) is not { IsEnclosed: true } boundary || boundary.Polygon.Count < 4) return null;
        var outline = boundary.Polygon;
        var turning = Math.Sign(Polygon2D.SignedArea(outline));
        double? closest = null;
        for (var i = 0; i < outline.Count; i++)
        {
            var (before, at, after) = (outline[(i + outline.Count - 1) % outline.Count], outline[i], outline[(i + 1) % outline.Count]);
            if (before.DistanceTo(at) < 300 || at.DistanceTo(after) < 300) continue;
            var cross = (at - before).Cross(after - at);
            if (Math.Sign(cross) == turning || Math.Abs(cross) < 1e-6) continue;

            var apart = Polygon2D.Contains(footprint, at)
                ? 0
                : Enumerable.Range(0, footprint.Count).Min(j => Line2D.DistanceFromSegment(at, footprint[j], footprint[(j + 1) % footprint.Count]));
            if (apart <= 300 + 0.5 && (closest is null || apart < closest)) closest = apart;
        }

        return closest;
    }

    /// <summary>
    /// The door of a hall something stands in front of, as Diagrams 2.3 and 3.4 shade it: a door approached from the side, the 1500 of hall
    /// centred on it from its face across to the far wall - the wall opposite, and beside its jambs; a door approached head on, 300 beyond each
    /// jamb, 300 out from its wall - "the living room's door"; none where it stands clear of every door.
    /// </summary>
    private static string? DoorwayNear(BimDocument document, Room hall, IReadOnlyList<Point2D> footprint)
    {
        foreach (var door in document.All<Door>())
        {
            if (document.Find<Wall>(door.HostWallId) is not { } wall || wall.LevelId != hall.LevelId || document.GetWallType(wall) is not { } wallType) continue;
            var (swing, other) = Doors.RoomsBeside(document, door);
            if (swing != hall && other != hall) continue;
            if (HallAt(document, door) is not var (_, headOn, width)) continue;
            var half = wallType.Structure.TotalWidth / 2;
            var middle = wall.PointAt(wallType.Structure, door.DistanceAlongWall, 0);
            var normal = (wall.PointAt(wallType.Structure, door.DistanceAlongWall, half + 150) - middle).NormalisedOrDefault(Vector2D.UnitX);
            if (!(hall.GetBoundary(document).Polygon is { Count: >= 3 } outline && Polygon2D.Contains(outline, middle + normal * (half + 150)))) normal = new Vector2D(-normal.X, -normal.Y);
            var along = new Vector2D(-normal.Y, normal.X);
            var (side, reach) = headOn ? (door.WidthOf(document.FindType<DoorType>(door.TypeId)) / 2 + 300, 300.0) : (750.0, width + 1);
            var zone = new[] { middle + along * side + normal * half, middle - along * side + normal * half, middle - along * side + normal * (half + reach), middle + along * side + normal * (half + reach) };
            if (footprint.Any(point => Polygon2D.Contains(zone, point)) || zone.Any(point => Polygon2D.Contains(footprint, point)))
            {
                var beyond = swing == hall ? other : swing;
                return beyond is null ? "a doorway" : $"the {beyond.Name.ToLowerInvariant()}'s door";
            }
        }

        return null;
    }

    /// <summary>The clear width Table 1.1 and Table 2.1 ask of a door off a hall so wide, approached so; none where the hall is under 900.</summary>
    public static double? Asked(bool headOn, double hall) =>
        hall < 900 - 0.5 ? null : headOn ? 750 : hall >= 1200 - 0.5 ? 750 : hall >= 1050 - 0.5 ? 775 : 800;

    /// <summary>What a door off a hall falls short of by the table: the hall's width at it, or the door's for the hall - said, and why.</summary>
    public static (string Said, string Rule)? HallProblem(BimDocument document, Door door, DoorType type, string rule)
    {
        if (HallAt(document, door) is not var (hall, headOn, width)) return null;
        var clear = Doors.ClearWidth(type);
        var how = headOn ? "approached head on" : "approached from the side";
        if (Asked(headOn, width) is not { } asked)
            return ($"the {hall.Name.ToLowerInvariant()} in front of it is {width:0} clear, {how}.", rule);
        return clear < asked - 0.5 ? ($"it gives {clear:0} clear off a {hall.Name.ToLowerInvariant()} {width:0} wide, {how}.", rule) : null;
    }

    /// <summary>The step up from the ground outside a door to the floor inside it, mm; none where no ground is drawn there.</summary>
    public static double? StepUp(BimDocument document, Door door)
    {
        if (document.Find<Wall>(door.HostWallId) is not { } wall || document.GetWallType(wall) is not { } wallType) return null;
        var outward = SpaceSeparation.Outward(document, wall);
        var face = wall.PointAt(wallType.Structure, door.DistanceAlongWall, 0) + outward * (wallType.Structure.TotalWidth / 2 + 300);
        if (Terrains.GroundAt(document, face) is not { } ground) return null;
        var floor = (document.FindLevel(wall.LevelId)?.Elevation ?? 0) + door.SillHeight;
        return floor - ground;
    }

    /// <summary>
    /// Each wheelchair user dwelling with no storage and transfer space on its entrance storey - the storey its principal private entrance is
    /// on, in a flat among its own rooms - said of that entrance (Approved Document M 3.25a): a house in England checked to M4(3), not an
    /// extension, or each flat of a block (round 164).
    /// </summary>
    private static IReadOnlyList<(Element Element, string Said)> WheelchairStores(BimDocument document)
    {
        var found = new List<(Element, string)>();
        foreach (var home in Homes(document))
        {
            if (document.Find<Wall>(home.Entrance.HostWallId) is not { } wall) continue;
            var own = home.Name.Length == 0 ? null
                : home.Rooms.Where(room => room.LevelId == wall.LevelId).Select(room => room.GetBoundary(document))
                    .Where(boundary => boundary.IsEnclosed && boundary.Polygon.Count >= 3).Select(boundary => boundary.Polygon).ToList();
            if (document.All<Component>().Any(piece => piece.LevelId == wall.LevelId && document.FindType<ComponentType>(piece.TypeId)?.Form == ComponentForm.WheelchairStorage
                                                       && (own is null || own.Any(outline => Polygon2D.Contains(outline, piece.Location)))))
                continue;
            found.Add((home.Entrance, $"{(home.Name.Length > 0 ? $"{home.Name}: " : string.Empty)}no wheelchair storage and transfer space on {document.FindLevel(wall.LevelId)?.Name ?? "the entrance storey"}: Approved Document M (M4(3) 3.25a, Diagram 3.6) asks for one 1700 wide and 1100 deep on the entrance storey, preferably close to the principal private entrance - put down the Wheelchair Storage and Transfer Space component, a power socket in it."));
        }

        return found;
    }

    /// <summary>
    /// A home's principal bedroom: the room its widest double bed stands in - then the biggest such room - as Approved Document M's furniture
    /// schedule sizes the principal one; null with no double bed.
    /// </summary>
    public static Room? PrincipalBedroom(BimDocument document, Home home) => Kept<Room?>(document, $"principal bedroom {home.Name} {home.Entrance.Id}", () =>
        home.Rooms
            .Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3)
            .Select(entry => (entry.Room, entry.Boundary.Area,
                Widest: Fittings(document, entry.Room).Where(type => type.Form == ComponentForm.Bed && type.Width >= 1200).Select(type => type.Width).DefaultIfEmpty(0).Max()))
            .Where(entry => entry.Widest > 0)
            .OrderByDescending(entry => Math.Round(entry.Widest))
            .ThenByDescending(entry => entry.Area)
            .Select(entry => entry.Room)
            .FirstOrDefault());

    /// <summary>A home's bedspaces: two for a double bed or a bunk, one for a single.</summary>
    public static int Bedspaces(BimDocument document, Home home) =>
        home.Rooms.SelectMany(room => Fittings(document, room))
            .Where(type => type.Form is ComponentForm.Bed or ComponentForm.BunkBed)
            .Sum(type => type.Form == ComponentForm.BunkBed || type.Width >= 1200 ? 2 : 1);

    /// <summary>An installed level access shower: a shower laid flush with the floor, no more than 20 high - a wet room's former, not a tray.</summary>
    public static bool LevelAccess(ComponentType type) => type.Form == ComponentForm.Shower && type.Height <= 20;

    /// <summary>
    /// What a home's bathroom on its principal bedroom's storey falls short of: under M4(2) a WC, a basin and a bath in one room (2.29a); under
    /// M4(3), up to four bedspaces, a WC, a basin and an installed level access shower in one room (3.41a, b); five or more, a bath and a level
    /// access shower as well, in one bathroom or more on that storey (3.43c). None with no double bed to tell the principal bedroom by.
    /// </summary>
    private static IEnumerable<(Element Element, string Said)> BathroomProblems(BimDocument document, Home home, ClearanceStandard standard)
    {
        if (PrincipalBedroom(document, home) is not { } principal) yield break;
        var storey = document.FindLevel(principal.LevelId)?.Name ?? "its storey";
        var rooms = home.Rooms.Where(room => room.LevelId == principal.LevelId).Select(room => Fittings(document, room).ToList()).ToList();
        static bool WcAndBasin(List<ComponentType> fittings) => fittings.Any(Bathrooms.IsWc) && fittings.Any(type => type.Form == ComponentForm.Basin);
        var who = home.Name.Length > 0 ? $"{home.Name}: " : string.Empty;

        if (standard == ClearanceStandard.ApprovedDocumentM)
        {
            if (!rooms.Any(fittings => WcAndBasin(fittings) && fittings.Any(type => type.Form == ComponentForm.Bath)))
                yield return (home.Entrance, $"{who}no bathroom on {storey}, the principal bedroom's storey, has a WC, a basin and a bath: Approved Document M (M4(2) 2.29a) asks every dwelling for one on the same floor as the principal bedroom.");
        }
        else if (Bedspaces(document, home) <= 4)
        {
            if (!rooms.Any(fittings => WcAndBasin(fittings) && fittings.Any(LevelAccess)))
                yield return (home.Entrance, $"{who}no bathroom on {storey}, the principal bedroom's storey, has a WC, a basin and an installed level access shower: Approved Document M (M4(3) 3.41a, b) asks one of a wheelchair user dwelling of up to four bedspaces, with room for a bath to go over the shower - the Shower - Level Access 1200 x 1200.");
        }
        else if (!document.ProjectInformation.WheelchairAccessible)
        {
            // A wheelchair adaptable home of five bedspaces or more: a bath, most often over a usable level access shower (3.42a).
            if (!rooms.Any(fittings => WcAndBasin(fittings) && fittings.Any(type => type.Form == ComponentForm.Bath)))
                yield return (home.Entrance, $"{who}{Bedspaces(document, home)} bedspaces, and no bathroom on {storey}, the principal bedroom's storey, has a WC, a basin and a bath: Approved Document M (M4(3) 3.42a) asks a wheelchair adaptable dwelling's bathroom for a WC, a basin, a bath and a shower's space, a bath most often over a usable level access shower.");
        }
        else
        {
            var all = rooms.SelectMany(fittings => fittings).ToList();
            if (!rooms.Any(WcAndBasin) || !all.Any(type => type.Form == ComponentForm.Bath) || !all.Any(LevelAccess))
                yield return (home.Entrance, $"{who}{Bedspaces(document, home)} bedspaces, and {storey}, the principal bedroom's storey, has not a WC and basin, a bath and an installed level access shower: Approved Document M (M4(3) 3.43c) asks both a usable bath and a level access shower of a wheelchair user dwelling of five bedspaces or more, in one bathroom or more on that storey.");
        }
    }

    /// <summary>
    /// Each of a home's stairs - its foot or its head in one of the home's rooms - with no power socket within 1 m of the foot, before its first
    /// riser, or of the head, past its top step, for a stair-lift (M4(3) 3.30d).
    /// </summary>
    private static IEnumerable<(Element Element, string Said)> StairLiftSockets(BimDocument document, Home home)
    {
        var who = home.Name.Length > 0 ? $"{home.Name}: " : string.Empty;
        foreach (var stair in document.All<Stair>())
        {
            var flights = Stairs.Flights(document, stair).Where(flight => flight.Layout.Steps.Any(step => step.Outline.Count >= 3)).ToList();
            if (flights.Count == 0) continue;
            var first = flights[0].Layout.Steps.First(step => step.Outline.Count >= 3);
            var last = flights[^1].Layout.Steps.Last(step => step.Outline.Count >= 3);
            var foot = first.RiserFrom.MidpointTo(first.RiserTo) - first.Up * 450;
            var far = last.Outline.OrderByDescending(point => (point - last.RiserFrom).Dot(last.Up)).Take(2).ToList();
            var head = far[0].MidpointTo(far[1]) + last.Up * 450;
            var (bottom, top) = (flights[0].LevelId, flights[^1].TopLevelId ?? flights[0].LevelId);
            if (!(RoomsOf.Containing(document, bottom, foot) is { } footRoom && home.Rooms.Contains(footRoom))
                && !(RoomsOf.Containing(document, top, head) is { } headRoom && home.Rooms.Contains(headRoom)))
                continue;

            bool Socketed(Guid level, Point2D at) => document.All<Component>().Any(piece => piece.LevelId == level
                && document.FindType<ComponentType>(piece.TypeId)?.Form == ComponentForm.Socket && piece.Location.DistanceTo(at) <= 1000);
            if (Socketed(bottom, foot) || Socketed(top, head)) continue;
            yield return (stair, $"{who}no power socket within 1 m of the stair's foot or head: Approved Document M (M4(3) 3.30d) asks a power socket suitable for powering a stair-lift close to the foot or head of any stair one may be fitted to.");
        }
    }

    /// <summary>A home's main living space and principal bedroom with no door entry phone in them (M4(3) 3.44i).</summary>
    private static IEnumerable<(Element Element, string Said)> EntryPhones(BimDocument document, Home home)
    {
        var who = home.Name.Length > 0 ? $"{home.Name}: " : string.Empty;
        foreach (var room in new[] { MainLiving(document, home), PrincipalBedroom(document, home) }.OfType<Room>().Distinct())
            if (!Fittings(document, room).Any(type => type.Form == ComponentForm.DoorEntryHandset))
                yield return (room, $"{who}no door entry phone in the {room.Name.ToLowerInvariant()}: Approved Document M (M4(3) 3.44i) asks for a door entry phone with remote door release in the main living space and the principal bedroom - the Door Entry Handset - Video.");
    }

    /// <summary>
    /// What a wheelchair user dwelling's WCs fall short of (round 169): a wet room on the entrance storey with a WC, a basin and an installed
    /// level access shower (3.37a); two WCs in rooms of their own with four bedspaces or more (3.36b, Table 3.5); and, wheelchair accessible,
    /// each WC's seat 400 up at least (3.36g), each basin hung on a wall with its rim 770 to 850 above the floor (3.36h).
    /// </summary>
    private static IEnumerable<(Element Element, string Said)> WcProblems(BimDocument document, Home home)
    {
        var who = home.Name.Length > 0 ? $"{home.Name}: " : string.Empty;
        var standard = ClearanceStandard.ApprovedDocumentM3;
        var storeys = WcStoreys(document, home, standard);
        if (home.Rooms.Any(room => storeys.Contains(room.LevelId)) && WcRooms(document, home, standard).Count == 0)
        {
            var names = string.Join(" or ", storeys.Select(id => document.FindLevel(id)?.Name ?? "the storey").Distinct());
            yield return (home.Entrance, $"{who}no wet room on {names}, the entrance storey, has a WC, a basin and an installed level access shower: Approved Document M (M4(3) 3.37a) asks every wheelchair user dwelling for one there - a WC/cloakroom or a bathroom.");
        }

        var bedspaces = Bedspaces(document, home);
        var withWc = home.Rooms.Count(room => Fittings(document, room).Any(Bathrooms.IsWc));
        if (bedspaces >= 4 && withWc < 2)
            yield return (home.Entrance, $"{who}{bedspaces} bedspaces and {(withWc == 0 ? "no room" : "one room")} with a WC: Approved Document M (M4(3) 3.36b, Table 3.5) asks a dwelling of four bedspaces or more for two WCs at least, in separate bathrooms or WC/cloakrooms.");

        if (!document.ProjectInformation.WheelchairAccessible) yield break;
        foreach (var room in home.Rooms)
        {
            if (room.GetBoundary(document) is not { IsEnclosed: true } boundary || boundary.Polygon.Count < 3) continue;
            var floor = document.FindLevel(room.LevelId)?.Elevation ?? 0;
            foreach (var piece in document.All<Component>().Where(piece => piece.LevelId == room.LevelId && Polygon2D.Contains(boundary.Polygon, piece.Location)))
            {
                if (document.FindType<ComponentType>(piece.TypeId) is not { } type) continue;
                if (Bathrooms.IsWc(type) && ComponentModel.SeatOf(type) < 400 - 0.5)
                    yield return (piece, $"{who}its seat is {ComponentModel.SeatOf(type):0} up: Approved Document M (M4(3) 3.36g) asks a wheelchair accessible dwelling's WC pans 400 high at least.");
                if (type.Form != ComponentForm.Basin) continue;
                var rim = ComponentHosting.BaseElevation(document, piece, type) - floor + type.Height;
                if (type.Placement != ComponentPlacement.FaceBased)
                    yield return (piece, $"{who}the {type.Name.ToLowerInvariant()} in the {room.Name.ToLowerInvariant()} stands on the floor: Approved Document M (M4(3) 3.36h) asks a wheelchair accessible dwelling's basins wall hung, their rim 770 to 850 above the floor, the space under them clear for a wheelchair user to come up to - the Basin - Wall Hung.");
                else if (rim < 770 - 0.5 || rim > 850 + 0.5)
                    yield return (piece, $"{who}the {type.Name.ToLowerInvariant()}'s rim is {rim:0} above the floor: Approved Document M (M4(3) 3.36h) asks a wheelchair accessible dwelling's wall hung basins with their rim 770 to 850 up.");
            }
        }
    }

    /// <summary>A home's enclosed rooms with their areas, m², and what each is used for.</summary>
    private static IEnumerable<(Room Room, double Area, LitRoom Kind)> Kinds(BimDocument document, Home home) =>
        home.Rooms
            .Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3)
            .Select(entry => (entry.Room, entry.Boundary.Area / 1e6, Lighting.KindOf(document, entry.Room, entry.Boundary.Polygon)));

    /// <summary>
    /// A home's main living space, its principal living area: the biggest living room - or, with none, the biggest kitchen or dining room, a
    /// living room with its kitchen in it being read as a kitchen.
    /// </summary>
    public static Room? MainLiving(BimDocument document, Home home) =>
        Kinds(document, home)
            .Where(entry => entry.Kind is LitRoom.Living or LitRoom.Family or LitRoom.Dining or LitRoom.Kitchen)
            .OrderByDescending(entry => entry.Kind is LitRoom.Living or LitRoom.Family)
            .ThenByDescending(entry => entry.Area)
            .Select(entry => entry.Room)
            .FirstOrDefault();

    /// <summary>Table 3.2: the least the living, dining and kitchen rooms of a wheelchair user dwelling come to together, m², by its bedspaces - 25 for two, 2 more for each more.</summary>
    public static double LivingAsked(int bedspaces) => 25 + 2 * Math.Max(0, bedspaces - 2);

    /// <summary>Tables 3.3 and 3.4: the least length of a wheelchair user dwelling's kitchen worktop, its units and appliances, mm, by its bedspaces.</summary>
    public static double WorktopAsked(int bedspaces, bool accessible) => (bedspaces, accessible) switch
    {
        (<= 2, false) => 4330, (<= 4, false) => 4730, (5, false) => 5630, (_, false) => 6730,
        (<= 2, true) => 6130, (<= 4, true) => 6530, (5, true) => 7430, _ => 8530
    };

    /// <summary>A kitchen's floor-standing units and appliances, which make up its worktop's length: base and sink units, the cooker, the dishwasher, washing machine and dryer, fridges and tall units.</summary>
    private static bool Worktop(ComponentType type) =>
        type.Form is ComponentForm.Counter or ComponentForm.Sink or ComponentForm.Cooker or ComponentForm.Dishwasher or ComponentForm.WashingMachine
            or ComponentForm.TumbleDryer or ComponentForm.Fridge or ComponentForm.TallUnit or ComponentForm.OvenHousing;

    /// <summary>
    /// What a home's living space falls short of: under M4(2) a living area on the entrance storey (2.24a); under M4(3) the principal living
    /// area there (3.31a), the living, dining and kitchen rooms as big as Table 3.2 asks (3.31b), the kitchen on the entrance storey and a
    /// dining room apart from it beside it (3.32a), and the worktop as long as Table 3.3 or 3.4 asks (3.33a, 3.34a).
    /// </summary>
    private static IEnumerable<(Element Element, string Said)> LivingProblems(BimDocument document, Home home, ClearanceStandard standard)
    {
        if (Storeys(document, home) is not { Count: > 0 } storeys) yield break;
        var entrance = storeys[0];
        var storey = document.FindLevel(entrance)?.Name ?? "the entrance storey";
        var who = home.Name.Length > 0 ? $"{home.Name}: " : string.Empty;
        var rooms = Kinds(document, home).ToList();
        var living = rooms.Where(entry => entry.Kind is LitRoom.Living or LitRoom.Family or LitRoom.Dining or LitRoom.Kitchen).ToList();
        if (living.Count == 0) yield break;

        if (standard == ClearanceStandard.ApprovedDocumentM)
        {
            if (!living.Any(entry => entry.Room.LevelId == entrance))
                yield return (home.Entrance, $"{who}no living area on {storey}, the entrance storey: Approved Document M (M4(2) 2.24a) asks for one within the entrance storey - a living room, a dining room or a combined kitchen and dining room.");
            yield break;
        }

        // The principal living area on the entrance storey (3.31a).
        if (MainLiving(document, home) is { } main && main.LevelId != entrance)
            yield return (main, $"{who}the {main.Name.ToLowerInvariant()}, the principal living area, is on {document.FindLevel(main.LevelId)?.Name ?? "another storey"}, not {storey}: Approved Document M (M4(3) 3.31a) asks for it within the entrance storey.");

        // The living, dining and kitchen rooms together, by the bedspaces (3.31b, Table 3.2).
        var bedspaces = Bedspaces(document, home);
        var together = living.Sum(entry => entry.Area);
        var asked = LivingAsked(bedspaces);
        if (bedspaces > 0 && together < asked - 0.05)
            yield return (home.Entrance, $"{who}its living, dining and kitchen rooms come to {together:0.0} m², for {bedspaces} bedspaces: Approved Document M (M4(3) 3.31b, Table 3.2) asks for {asked:0} m² together.");

        // The kitchen - the room with the sink and the cooker, or read as one - on the entrance storey, a dining room apart from it beside it (3.32a).
        var kitchen = rooms.Where(entry => Fittings(document, entry.Room).Any(type => type.Form == ComponentForm.Sink) && Fittings(document, entry.Room).Any(type => type.Form == ComponentForm.Cooker))
            .Concat(rooms.Where(entry => entry.Kind == LitRoom.Kitchen)).Select(entry => entry.Room).FirstOrDefault();
        if (kitchen is not null && kitchen.LevelId != entrance)
            yield return (kitchen, $"{who}the {kitchen.Name.ToLowerInvariant()}, with the kitchen, is on {document.FindLevel(kitchen.LevelId)?.Name ?? "another storey"}, not {storey}: Approved Document M (M4(3) 3.32a) asks for the kitchen and principal eating area within the entrance storey, in one room or connected.");
        else if (kitchen is not null)
            foreach (var dining in rooms.Where(entry => entry.Kind == LitRoom.Dining && entry.Room != kitchen).Select(entry => entry.Room))
                if (dining.LevelId != kitchen.LevelId || !document.All<Door>().Any(door => Doors.RoomsBeside(document, door) is var (one, two) && (one == kitchen && two == dining || one == dining && two == kitchen)))
                    yield return (dining, $"{who}the {dining.Name.ToLowerInvariant()} has no door into the {kitchen.Name.ToLowerInvariant()}: Approved Document M (M4(3) 3.32a) asks for the kitchen and principal eating area in one room, or connected to each other, within the entrance storey.");

        // The worktop's length: the kitchen's units and appliances end to end (3.33a, Table 3.3; 3.34a, Table 3.4).
        if (kitchen is not null && bedspaces > 0)
        {
            var accessible = document.ProjectInformation.WheelchairAccessible;
            var length = Fittings(document, kitchen).Where(Worktop).Sum(type => type.Width);
            var wanted = WorktopAsked(bedspaces, accessible);
            if (length < wanted - 0.5)
                yield return (kitchen, $"{who}its kitchen's units and appliances come to {length:0} along the worktop, for {bedspaces} bedspaces: Approved Document M (M4(3) {(accessible ? "3.34a, Table 3.4" : "3.33a, Table 3.3")}) asks a wheelchair {(accessible ? "accessible" : "adaptable")} dwelling's kitchen worktop {wanted:0} long at least, its fittings and appliances counted.");
        }
    }

    /// <summary>A fact about the whole house, found once while the model is unchanged.</summary>
    private static T Kept<T>(BimDocument document, string what, Func<T> work) =>
        ModelCache.Of(document) is { } cache ? cache.Keep($"visitable: {what}", document, null, null, work) : work();
}
