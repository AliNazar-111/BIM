using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.Core.Energy;

/// <summary>
/// The homes of a building as SAP takes them, each on its own, and what they share: the solar arrays on the building, its gross internal area, m², and
/// how many storeys it has - what a block's arrays are shared out and checked by, 0 where there is no flat in it - with what was taken of them that the
/// model does not say.
/// </summary>
public sealed record SapBlock(IReadOnlyList<SapModel> Homes, IReadOnlyList<SapPhotovoltaic> Arrays, double TotalArea, int Storeys, IReadOnlyList<string> Notes);

/// <summary>What is beyond a wall, a floor or a ceiling of a home (SAP 10.3, 3.6 and 3.7).</summary>
internal enum SapBeyond
{
    /// <summary>The open air, the ground, or a space with no room in it: it loses heat.</summary>
    Open,

    /// <summary>Another heated room of the same home: nothing is lost.</summary>
    Own,

    /// <summary>Another home, or a part of the building heated as the home is: a party wall; nothing lost through a floor or a ceiling.</summary>
    Party,

    /// <summary>A room nobody heats - a common stair or corridor, a garage: it loses heat, less for the shelter the room gives.</summary>
    Sheltered
}

/// <summary>
/// What is beyond a surface: how many homes share it, where it is a party one; and what a space not heated is worth - its resistance, R_u, m²K/W, and what it
/// leaves of a junction's ψ.
/// </summary>
internal readonly record struct SapFacing(SapBeyond What, int Dwellings = 1, double Resistance = 0, double Shelter = 1);

/// <summary>
/// The building the homes are in, as each home's survey asks about it: whose a room is, whether it is heated, and what it is worth beside a home.
///
/// A common part - a stair, a corridor, a lobby of no home - is heated only where it has controlled heaters fixed in it (SAP conventions 5.03: the heat off
/// pipes passing through is disregarded): where its radiators are drawn, or a temperature is set for it. A shop or an office is heated.
/// </summary>
internal sealed class SapBuilding
{
    /// <summary>What a garage or another space not heated is worth: the least of Tables 3.1 and 3.2, with the factor that goes with it (SAP conventions, Figure 2.3).</summary>
    private const double GarageShelter = 0.94;

    private readonly Dictionary<Room, int> _homeOf = new();
    private readonly Dictionary<Room, bool> _warm = new();
    private readonly Dictionary<Room, RoomHeatLoss> _found;
    private readonly HashSet<Room> _stairs;
    private readonly bool _domestic;

    public BimDocument Document { get; }

    /// <summary>Every enclosed room with every surface round it.</summary>
    public IReadOnlyList<RoomHeatLoss> Rooms { get; }

    public IReadOnlyList<(string Name, IReadOnlyList<Room> Rooms)> Homes { get; }

    /// <summary>Whether its homes are told apart, by the names given in their rooms.</summary>
    public bool Named { get; }

    public IReadOnlyList<Datums.Level> Levels { get; }

    public IReadOnlyDictionary<Room, RoomBoundaryResult> Boundaries { get; }

    /// <summary>The room of a storey a point is in, but for one.</summary>
    public Func<Guid, Point2D, Room, Room?> RoomAt { get; }

    /// <summary>Whether a point of a storey is within a wall.</summary>
    public Func<Guid, Point2D, bool> InWall { get; }

    /// <summary>Each fitting with its type and the room it stands in.</summary>
    public IReadOnlyList<(Component Piece, ComponentType Type, Room? Room)> Pieces { get; }

    public SapBuilding(BimDocument document)
    {
        Document = document;
        Rooms = HeatLoss.EverySurface(document)?.Rooms ?? Array.Empty<RoomHeatLoss>();
        _found = Rooms.ToDictionary(room => room.Room);
        Boundaries = Rooms.ToDictionary(room => room.Room, room => room.Room.GetBoundary(document));
        Levels = document.Levels.OrderBy(level => level.Elevation).ToList();
        RoomAt = HeatLoss.RoomsBy(Boundaries.Select(entry => (entry.Key, entry.Value.Polygon)));
        InWall = HeatLoss.InWalls(document);
        Homes = Domestic.HasHomes(document) ? Dwellings.Homes(document) : Array.Empty<(string, IReadOnlyList<Room>)>();
        Named = Homes.Any(home => home.Name.Length > 0);
        for (var i = 0; i < Homes.Count; i++)
            foreach (var room in Homes[i].Rooms) _homeOf[room] = i;
        _domestic = FireDesign.UseOf(document) is BuildingUse.House or BuildingUse.Flats;
        _stairs = Named ? Doors.StairRooms(document) : new HashSet<Room>();
        Pieces = document.All<Component>().Select(piece => (piece, Type: document.FindType<ComponentType>(piece.TypeId)!, Room: RoomsOf.Of(document, piece))).Where(entry => entry.Type is not null).ToList();
    }

    public RoomHeatLoss? Of(Room room) => _found.GetValueOrDefault(room);

    /// <summary>The home a room is in, by its place among them; -1 for one of the common parts, or a shop's.</summary>
    public int HomeOf(Room room) => _homeOf.GetValueOrDefault(room, -1);

    private bool Stair(Room room) => _stairs.Contains(room) || room.Name.Contains("stair", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a room of no home is one the homes are reached by: a stair, a corridor, a hall or a lobby.</summary>
    public bool Common(Room room) => HomeOf(room) < 0
        && (Stair(room) || Circulation.IsLobby(room) || FireSeparation.Circulation(room) || Boundaries.TryGetValue(room, out var boundary) && Circulation.IsCorridor(room, boundary.Polygon));

    /// <summary>Whether a room is heated as a home is.</summary>
    public bool Warm(Room room)
    {
        if (_warm.TryGetValue(room, out var known)) return known;
        return _warm[room] = Of(room) is { Heated: true }
            && (HomeOf(room) >= 0 || room.DesignTemperature is not null || !_domestic && !Common(room)
                || Pieces.Any(entry => entry.Room == room && entry.Type.Form is ComponentForm.Radiator or ComponentForm.TowelRail or ComponentForm.UnderfloorHeating));
    }

    /// <summary>What a room beyond a surface of a home is to it. What a stair or a corridor not heated is worth goes by whether the wall across it faces outside.</summary>
    public SapFacing Facing(int home, Room next, Func<bool>? across = null)
    {
        var theirs = HomeOf(next);
        if (Warm(next)) return theirs == home ? new SapFacing(SapBeyond.Own) : new SapFacing(SapBeyond.Party, theirs >= 0 ? 2 : 1);
        if (!Common(next)) return new SapFacing(SapBeyond.Sheltered, 1, SapSurvey.UnheatedResistance, GarageShelter);
        var exposed = across?.Invoke() ?? true;
        if (Stair(next)) return exposed ? new SapFacing(SapBeyond.Sheltered, 1, 2.1, 0.74) : new SapFacing(SapBeyond.Sheltered, 1, 2.5, 0.71);

        // Table 3.3's corridors, with others above and below, or not both.
        var both = Neighbour(next, true) is { } over && Common(over) && Neighbour(next, false) is { } under && Common(under);
        return (exposed, both) switch
        {
            (true, true) => new SapFacing(SapBeyond.Sheltered, 1, 0.6, 0.82),
            (true, false) => new SapFacing(SapBeyond.Sheltered, 1, 0.5, 0.85),
            (false, true) => new SapFacing(SapBeyond.Sheltered, 1, 0.9, 0.72),
            _ => new SapFacing(SapBeyond.Sheltered, 1, 0.7, 0.78)
        };
    }

    /// <summary>The storey over a level, or under it; none past the last.</summary>
    public Datums.Level? Next(Guid levelId, bool above)
    {
        if (Levels.FirstOrDefault(level => level.Id == levelId) is not { } level) return null;
        return above ? Levels.FirstOrDefault(each => each.Elevation > level.Elevation + 1) : Levels.LastOrDefault(each => each.Elevation < level.Elevation - 1);
    }

    private Room? Neighbour(Room room, bool above) => Next(room.LevelId, above) is { } level && Boundaries.TryGetValue(room, out var boundary) ? RoomAt(level.Id, boundary.Centroid, room) : null;

    /// <summary>Whether the far wall of a stair or a corridor, straight across it from a wall of a home, faces outside.</summary>
    public bool AcrossIsOutside(Room corridor, Point2D inside, Vector2D outward)
    {
        if (!Boundaries.TryGetValue(corridor, out var boundary)) return true;
        var outline = boundary.Polygon;
        var (nearest, side) = (double.MaxValue, -1);
        for (var i = 0; i < outline.Count; i++)
        {
            var (a, b) = (outline[i], outline[(i + 1) % outline.Count]);
            var along = b - a;
            var cross = outward.X * along.Y - outward.Y * along.X;
            if (Math.Abs(cross) < 1e-9) continue;
            var to = a - inside;
            var (far, share) = ((to.X * along.Y - to.Y * along.X) / cross, (to.X * outward.Y - to.Y * outward.X) / cross);
            if (far > 1 && share is >= -1e-9 and <= 1 + 1e-9 && far < nearest) (nearest, side) = (far, i);
        }

        if (side < 0) return true;
        var width = side < boundary.Sides.Count && boundary.Sides[side] is { } wall ? Document.GetWallType(wall)?.Width ?? 0 : 0;
        return RoomAt(corridor.LevelId, inside + outward * (nearest + width + 150), corridor) is null;
    }

    /// <summary>
    /// How many storeys the block has where a home is: its own, and those directly over and under it, each reaching over the greater part of it (SAP conventions
    /// 2.08) - and whether any other part of the building lies over or under it, which makes it a flat.
    /// </summary>
    public (int Storeys, bool Divided) Stack(int home)
    {
        var mine = Rooms.Where(room => HomeOf(room.Room) == home).ToList();
        var own = mine.Select(room => room.Room.LevelId).ToHashSet();
        if (own.Count == 0) return (0, false);
        var (count, divided) = (own.Count, false);
        foreach (var above in new[] { true, false })
        {
            var storeys = Levels.Where(level => own.Contains(level.Id)).ToList();
            var from = above ? storeys[^1] : storeys[0];
            var points = mine.Where(room => room.Room.LevelId == from.Id).SelectMany(room => HeatLoss.Pieces(Boundaries[room.Room].Polygon).Select(at => (At: at, room.Room))).ToList();
            for (var level = Next(from.Id, above); level is not null; level = Next(level.Id, above))
            {
                if (!Rooms.Any(room => room.Room.LevelId == level.Id)) continue;
                var (over, all) = (0, 0);
                foreach (var (at, room) in points)
                {
                    var there = RoomAt(level.Id, at, room);
                    if (there is null && InWall(level.Id, at)) continue;
                    all++;
                    if (there is null) continue;
                    over++;
                }

                if (all == 0 || over < 0.02 * all) break;
                divided = true;
                if (over <= 0.5 * all) break;
                count++;
            }
        }

        return (count, divided);
    }

    /// <summary>The building's gross internal area, m², and its storeys - those with a room on them.</summary>
    public (double Area, int Storeys) Size()
    {
        var storeys = Rooms.Select(room => room.Room.LevelId).Distinct().ToList();
        var measured = storeys.Sum(level => Views.AreaPlans.Measure(Document, level, Views.AreaScheme.GrossInternal).Area) / 1e6;
        return (Math.Max(measured, Rooms.Sum(room => room.Area) + SapSurvey.Partitions(Document, Rooms.ToList())), Math.Max(1, storeys.Count));
    }
}
