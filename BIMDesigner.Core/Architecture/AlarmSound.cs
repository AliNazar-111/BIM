using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// How loud a fire alarm is through a storey, worked out from its sounders (round 257): each one's sound output at 1 m, falling 6 dB each time the
/// distance doubles - as from a point in the open, 20 log of the distance - along the way from room to room, straight across each room and through
/// each door, which takes off about 20 dB(A) shut, and 30 dB(A) a fire door, as the guidance on BS 5839-1 has it - a door made to stop more sound, its
/// own acoustic rating; and the sounders heard at a point added as sound adds. Walls are taken to stop it; across a room separation line it goes on as
/// in the open. The sound a room's surfaces give back, which makes it louder, is left out: an estimate on the low side, as a designer's first sizing
/// is, for the commissioning engineer's meter to bear out.
/// </summary>
public static class AlarmSound
{
    /// <summary>How much louder a sounder is at 1 m than at 10 ft, dB, where a US horn is rated: 20 log of 3.048.</summary>
    public static readonly double TenFeet = 20 * Math.Log10(10 * Units.MillimetresPerFoot / 1000);

    /// <summary>What a door shut takes off the alarm, dB(A): a usual one, and a fire door.</summary>
    public const double ThroughDoor = 20, ThroughFireDoor = 30;

    /// <summary>More than this taken off by doors, a sounder is not followed further: it adds nothing worth counting, dB.</summary>
    private const double Lost = 60;

    private static T Kept<T>(BimDocument document, string what, object? of, Func<T> work) =>
        ModelCache.Of(document) is { } cache ? cache.Keep($"alarm sound: {what}", document, of, null, work) : work();

    /// <summary>The building's sounders - horns, horns and strobes - where they are.</summary>
    public static IReadOnlyList<(Component Piece, ComponentType Type)> Sounders(BimDocument document) => Kept(document, "sounders", null, () =>
        document.All<Component>().Select(piece => (Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId)))
            .Where(entry => entry.Type?.Form == ComponentForm.FireAlarmSounder).Select(entry => (entry.Piece, entry.Type!)).ToList());

    /// <summary>Whether how loud the alarm is can be worked out: the building has sounders, and each one's type gives its sound output.</summary>
    public static bool Known(BimDocument document) => Sounders(document) is { Count: > 0 } all && all.All(entry => entry.Type.SoundOutput > 0);

    /// <summary>What a door takes off the alarm shut, dB(A): 30 for a fire door and 20 for another - its type's acoustic rating where that is more than a fire door's.</summary>
    public static double Loss(DoorType type) =>
        Math.Max(Doors.FireMinutes(type.FireRating) > 0 ? ThroughFireDoor : ThroughDoor, type.AcousticRating > ThroughFireDoor ? type.AcousticRating : 0);

    /// <summary>A door between two of a storey's spaces: where it is, the spaces either side - -1 outside - and what it takes off.</summary>
    private sealed record Way(Point2D At, int One, int Other, double Loss);

    /// <summary>A sounder heard on a storey: where it is, its space, its output at 1 m, and the doors it reaches - each by the shortest way for what it has lost.</summary>
    private sealed record Source(Point2D At, int Space, double Output, IReadOnlyList<(int Space, Point2D Door, double Far, double Loss)> Reached);

    /// <summary>A storey's spaces - rooms open to each other, one - its doors, and its sounders heard.</summary>
    private sealed record Storey(Func<Room, int> SpaceOf, IReadOnlyList<Source> Sources);

    /// <summary>The room a piece is in, or the nearest within 300 mm of it - a sounder on a wall's face may sit on the room's edge.</summary>
    private static Room? RoomAt(BimDocument document, Guid levelId, Point2D at) =>
        RoomsOf.Containing(document, levelId, at)
        ?? document.All<Room>().Where(room => room.LevelId == levelId).Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3)
            .Select(entry => (entry.Room, Far: Enumerable.Range(0, entry.Boundary.Polygon.Count)
                .Min(i => Line2D.DistanceFromSegment(at, entry.Boundary.Polygon[i], entry.Boundary.Polygon[(i + 1) % entry.Boundary.Polygon.Count]))))
            .Where(entry => entry.Far <= 300).OrderBy(entry => entry.Far).Select(entry => entry.Room).FirstOrDefault();

    private static Storey StoreyOf(BimDocument document, Guid levelId) => Kept(document, "storey", levelId, () =>
    {
        var ways = RoomWays.On(document, levelId);
        var rooms = document.All<Room>().Where(room => room.LevelId == levelId).ToList();
        var spaces = new Dictionary<Room, int>();
        foreach (var room in rooms.Where(room => !spaces.ContainsKey(room)))
        {
            var id = spaces.Count == 0 ? 0 : spaces.Values.Max() + 1;
            foreach (var together in ways.Space(room)) spaces[together] = id;
            spaces[room] = id;
        }

        int SpaceOf(Room? room) => room is not null && spaces.TryGetValue(room, out var id) ? id : -1;

        var doors = new List<Way>();
        foreach (var door in document.All<Door>())
        {
            if (document.Find<Wall>(door.HostWallId) is not { } wall || wall.LevelId != levelId || document.FindType<DoorType>(door.TypeId) is not { } type) continue;
            var (swing, other) = Doors.RoomsBeside(document, door);
            var (a, b) = (SpaceOf(swing), SpaceOf(other));
            if (a == b) continue;
            doors.Add(new Way(wall.LocationCurve.PointAt(door.DistanceAlongWall), a, b, Loss(type)));
        }

        // From each sounder, the shortest way to each door for what the doors on it have taken off - a way through more doors may be the shorter.
        var sources = new List<Source>();
        foreach (var (piece, type) in Sounders(document).Where(entry => entry.Piece.LevelId == levelId))
        {
            if (RoomAt(document, levelId, piece.Location) is not { } room) continue;
            var start = SpaceOf(room);
            var best = new Dictionary<(int Door, int Into, double Loss), double>();
            var queue = new PriorityQueue<(int Door, int Into, double Loss), double>();
            void Reach(int door, int into, double loss, double far)
            {
                if (loss > Lost + 0.5 || into < 0) return;
                var key = (door, into, Math.Round(loss, 1));
                if (best.TryGetValue(key, out var had) && had <= far + 1e-6) return;
                best[key] = far;
                queue.Enqueue(key, far);
            }

            for (var i = 0; i < doors.Count; i++)
                if (doors[i].One == start || doors[i].Other == start)
                    Reach(i, doors[i].One == start ? doors[i].Other : doors[i].One, doors[i].Loss, piece.Location.DistanceTo(doors[i].At));
            while (queue.TryDequeue(out var here, out var far))
            {
                if (far > best[here] + 1e-6) continue;
                for (var i = 0; i < doors.Count; i++)
                    if (i != here.Door && (doors[i].One == here.Into || doors[i].Other == here.Into))
                        Reach(i, doors[i].One == here.Into ? doors[i].Other : doors[i].One, here.Loss + doors[i].Loss, far + doors[here.Door].At.DistanceTo(doors[i].At));
            }

            sources.Add(new Source(piece.Location, start, type.SoundOutput, best.Select(entry => (entry.Key.Into, doors[entry.Key.Door].At, entry.Value, entry.Key.Loss)).ToList()));
        }

        return new Storey(SpaceOf, sources);
    });

    /// <summary>How loud the alarm is at a point of a room, dB(A), all its storey's sounders together; null where none is heard there.</summary>
    public static double? At(BimDocument document, Room room, Point2D at) => At(StoreyOf(document, room.LevelId), room, at);

    private static double? At(Storey storey, Room room, Point2D at)
    {
        var space = storey.SpaceOf(room);
        if (space < 0) return null;
        var power = 0.0;
        foreach (var source in storey.Sources)
        {
            // Straight to it in its own space; through the doors into another, the way that leaves it loudest.
            var loudest = source.Space == space ? Level(source.Output, source.At.DistanceTo(at), 0) : double.NegativeInfinity;
            foreach (var (into, door, far, loss) in source.Reached)
                if (into == space) loudest = Math.Max(loudest, Level(source.Output, far + door.DistanceTo(at), loss));
            if (!double.IsNegativeInfinity(loudest)) power += Math.Pow(10, loudest / 10);
        }

        return power > 0 ? 10 * Math.Log10(power) : null;
    }

    /// <summary>A sounder's level so far from it, the doors on the way having taken so much off: no louder than at 1 m.</summary>
    private static double Level(double output, double far, double loss) => output - 20 * Math.Log10(Math.Max(far, 1000) / 1000) - loss;

    /// <summary>The points of a room the alarm is to be heard at: half a metre in from its corners, and across it about a metre apart.</summary>
    public static IReadOnlyList<Point2D> Points(IReadOnlyList<Point2D> outline)
    {
        var points = new List<Point2D>();
        var middle = Polygon2D.Centroid(outline, outline[0]);
        foreach (var corner in outline)
        {
            var way = middle - corner;
            var inward = corner + way.NormalisedOrDefault(Vector2D.UnitX) * Math.Min(500 * Math.Sqrt(2), way.Length / 2);
            if (Polygon2D.Contains(outline, inward)) points.Add(inward);
        }

        var (left, right, bottom, top) = (outline.Min(p => p.X), outline.Max(p => p.X), outline.Min(p => p.Y), outline.Max(p => p.Y));
        var step = Math.Max(1000, Math.Sqrt((right - left) * (top - bottom) / 400));
        for (var x = left + step / 2; x < right; x += step)
            for (var y = bottom + step / 2; y < top; y += step)
                if (new Point2D(x, y) is var point && Polygon2D.Contains(outline, point)) points.Add(point);
        if (points.Count == 0 && Polygon2D.Contains(outline, middle)) points.Add(middle);
        return points;
    }

    /// <summary>Where the head of each bed in a room lies, mm: 300 in from its head end, across its middle.</summary>
    public static IReadOnlyList<Point2D> Bedheads(BimDocument document, Room room, IReadOnlyList<Point2D> outline) =>
        document.All<Component>().Where(piece => piece.LevelId == room.LevelId && Polygon2D.Contains(outline, piece.Location))
            .Select(piece => (Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId)))
            .Where(entry => entry.Type?.Form is ComponentForm.Bed or ComponentForm.BunkBed)
            .Select(entry => ComponentModel.FrameOf(entry.Piece, 0).Plan(0, -entry.Type!.Depth / 2 + Math.Min(300, entry.Type.Depth / 4))).ToList();

    /// <summary>The quietest of some points of a room, and how loud it is there, dB(A) - nothing heard taken as no sound at all; null for no points.</summary>
    public static (Point2D At, double Level)? Quietest(BimDocument document, Room room, IReadOnlyList<Point2D> points)
    {
        if (points.Count == 0) return null;
        var storey = StoreyOf(document, room.LevelId);
        return points.Select(point => (At: point, Level: At(storey, room, point) ?? 0)).MinBy(entry => entry.Level);
    }
}
