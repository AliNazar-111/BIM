using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// The ways between a storey's rooms, for distances measured along them - a smoke alarm from a bedroom's door, the way smoke goes from a cooker: through
/// each door, and anywhere across a room separation line, which stands for no wall at all. Within a room a way is straight, from one opening to the next.
/// </summary>
internal sealed class RoomWays
{
    /// <summary>An opening between rooms: a door's middle, or a point along a separation line.</summary>
    private sealed record Opening(Point2D At, Room? One, Room? Other, bool Open);

    private readonly List<Opening> _openings;
    private readonly Dictionary<Room, List<int>> _of = new();
    private readonly Dictionary<Room, int> _space = new();

    private RoomWays(List<Opening> openings, IReadOnlyList<Room> rooms)
    {
        _openings = openings;
        for (var i = 0; i < openings.Count; i++)
            foreach (var room in new[] { openings[i].One, openings[i].Other }.OfType<Room>().Distinct())
            {
                if (!_of.TryGetValue(room, out var list)) _of[room] = list = new List<int>();
                list.Add(i);
            }

        // The rooms with no wall between them, one space.
        var spaces = 0;
        foreach (var room in rooms.Where(room => !_space.ContainsKey(room)))
        {
            var queue = new Queue<Room>(new[] { room });
            _space[room] = ++spaces;
            while (queue.TryDequeue(out var here))
                foreach (var next in _of.GetValueOrDefault(here)?.Select(i => _openings[i]).Where(opening => opening.Open).SelectMany(opening => new[] { opening.One, opening.Other }).OfType<Room>() ?? Enumerable.Empty<Room>())
                    if (_space.TryAdd(next, spaces)) queue.Enqueue(next);
        }
    }

    /// <summary>A storey's ways, kept while the model does not change.</summary>
    public static RoomWays On(BimDocument document, Guid levelId)
    {
        RoomWays Work()
        {
            var rooms = document.All<Room>().Where(room => room.LevelId == levelId).ToList();
            var openings = new List<Opening>();
            foreach (var door in document.All<Door>())
            {
                if (document.Find<Wall>(door.HostWallId) is not { } wall || wall.LevelId != levelId) continue;
                var (swing, other) = Doors.RoomsBeside(document, door);
                if (swing is null && other is null || swing == other) continue;
                openings.Add(new Opening(wall.LocationCurve.PointAt(door.DistanceAlongWall), swing, other, false));
            }

            foreach (var line in document.All<RoomSeparator>().Where(line => line.LevelId == levelId && line.Length > 1))
            {
                var way = (line.End - line.Start).NormalisedOrDefault(Vector2D.UnitX);
                var count = Math.Max(1, (int)Math.Round(line.Length / 300));
                for (var i = 0; i < count; i++)
                {
                    var at = line.Start + way * (line.Length * (i + 0.5) / count);
                    var (one, other) = (RoomsOf.Containing(document, levelId, at + way.PerpendicularLeft() * 50), RoomsOf.Containing(document, levelId, at - way.PerpendicularLeft() * 50));
                    if (one is not null && other is not null && one != other) openings.Add(new Opening(at, one, other, true));
                }
            }

            return new RoomWays(openings, rooms);
        }

        return ModelCache.Of(document) is { } cache ? cache.Keep("room ways", document, levelId, null, Work) : Work();
    }

    /// <summary>Whether two rooms are one open space: the same, or parted by nothing but separation lines.</summary>
    public bool Together(Room one, Room other) => one == other || _space.TryGetValue(one, out var a) && _space.TryGetValue(other, out var b) && a == b;

    /// <summary>A room and those with no wall between them and it.</summary>
    public IReadOnlyList<Room> Space(Room room) => _space.TryGetValue(room, out var own) ? _space.Where(entry => entry.Value == own).Select(entry => entry.Key).ToList() : new[] { room };

    /// <summary>The rooms a room has a door to, and where each door is.</summary>
    public IEnumerable<(Room? Other, Point2D At)> DoorsOf(Room room) =>
        (_of.GetValueOrDefault(room) ?? new List<int>()).Select(i => _openings[i]).Where(opening => !opening.Open).Select(opening => (opening.One == room ? opening.Other : opening.One, opening.At));

    /// <summary>How far the ways are from any of some places, each in its room, mm: to a point of a room - infinite where no way leads there.</summary>
    public Func<Room, Point2D, double> From(IReadOnlyCollection<(Room Room, Point2D At)> places)
    {
        var reached = Enumerable.Repeat(double.PositiveInfinity, _openings.Count).ToArray();
        var queue = new PriorityQueue<int, double>();
        void Reach(int opening, double distance)
        {
            if (distance >= reached[opening] - 1e-6) return;
            reached[opening] = distance;
            queue.Enqueue(opening, distance);
        }

        foreach (var (room, at) in places)
            foreach (var opening in _of.GetValueOrDefault(room) ?? new List<int>()) Reach(opening, at.DistanceTo(_openings[opening].At));
        while (queue.TryDequeue(out var here, out var distance))
        {
            if (distance > reached[here] + 1e-6) continue;
            foreach (var room in new[] { _openings[here].One, _openings[here].Other }.OfType<Room>())
                foreach (var next in _of[room]) Reach(next, distance + _openings[here].At.DistanceTo(_openings[next].At));
        }

        return (room, at) => Math.Min(
            places.Where(place => place.Room == room).Select(place => place.At.DistanceTo(at)).DefaultIfEmpty(double.PositiveInfinity).Min(),
            (_of.GetValueOrDefault(room) ?? new List<int>()).Select(opening => reached[opening] + _openings[opening].At.DistanceTo(at)).DefaultIfEmpty(double.PositiveInfinity).Min());
    }
}
