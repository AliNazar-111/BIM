using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;

namespace BIMDesigner.Core.Architecture;

/// <summary>The noise a room's activity makes, as Building Bulletin 93 Table 1 rates it for sound insulation - its source side.</summary>
public enum ActivityNoise
{
    Low,
    Average,
    High,
    VeryHigh
}

/// <summary>How much noise a room can tolerate from next door, as Building Bulletin 93 Table 1 rates it - its receiving side.</summary>
public enum NoiseTolerance
{
    High,
    Medium,
    Low
}

/// <summary>
/// A school room as Building Bulletin 93 sorts it: what Table 1 says of it - its activity noise, noise tolerance and upper limit of indoor
/// ambient noise in a new building, dB LAeq,30mins - and the most and least mid-frequency reverberation time Table 6 allows it new, s (none where
/// it sets none, or Table 7 or section 1.7 does); whether it is circulation, and whether Table 4a asks 45 dB of the wall between it and a corridor.
/// </summary>
public sealed record SchoolRoomKind(string Name, ActivityNoise Activity, NoiseTolerance Tolerance, double Noise, double? MostTmf, double? LeastTmf = null,
    bool Circulation = false, bool Loud = false);

/// <summary>
/// A school's acoustics (round 195), by Building Bulletin 93, Acoustic design of schools: performance standards (February 2015) - the normal way
/// of meeting requirement E4 of the Building Regulations, and the School Premises Regulations' regulation 7 - for a new building.
///
/// Each room sorted by its name into Table 1's rows - a classroom by the school's ages, a music room, a hall, a sports hall, a library, a
/// laboratory, a dining room, an office, a corridor, a toilet. Its reverberation time worked out by Sabine's formula, T = 0.161 V / A, its volume
/// as measured under what is over it, its absorption its ceiling's, floor's and walls' areas by their absorption: a ceiling drawn over it by its
/// lowest layer's material's class, or its ceiling, floor and wall finishes where they name a material with one - each class at the least αw it
/// spans (BS EN ISO 11654: A 0.90, B 0.80, C 0.60, D 0.30, E 0.15), a surface of no class taken at 0.05, a hard finish's - and its furniture left
/// out, so the time is if anything long; against Table 6's most for the room new - or least, for a hall or a music room given a range - a sports
/// hall's by Table 7 from its floor area.
///
/// Between two rooms either side of a wall, the airborne sound insulation Table 3a asks, each way, by the source room's activity noise and the
/// receiving room's tolerance, against what the wall gives: DnT,w = Rw + 10 lg(0.32 V / S) for the receiving room's volume V and the wall's area
/// between them S - from its type's Acoustic Rating, a laboratory figure, flanking not counted, so the time on site is if anything lower. Between
/// a corridor, stairwell or atrium and a room used by pupils, Table 4a instead: the wall and the glass in it together Rw 40 - 45 for a secondary
/// music room, a drama room, a hall or a control room for recording - and each door in it Rw 30, or 35. A corridor's, entrance hall's and
/// stairwell's absorption by Approved Document E's Method A, as section 1.7 asks (SoundInsulation).
///
/// Through a floor (round 198): between a room and the one over it, Table 3a each way by the floor's Rw and the area of the one over the other;
/// and Table 5's most impact sound into the room under it - L'nT,w 55 dB under a music room's, 60 under a teaching or activity room's, 65 under
/// any other - against the floor type's Impact Sound, its maker's or acoustician's figure as built, which BB 93 (1.4.3) lets a school's fixed
/// finishes count towards.
///
/// Not done: indoor ambient noise (Table 1's limits - its sources outside and its ventilation not modelled); open plan spaces' speech
/// transmission (1.8); refurbishment's figures (Tables 3b, 4b); rooms for pupils with special hearing or communication needs (their alternative
/// performance standards, 0.4).
/// </summary>
public static class SchoolAcoustics
{
    /// <summary>What a surface of no absorption class absorbs - plaster, plasterboard, concrete, a vinyl floor, glass - taken.</summary>
    public const double Hard = 0.05;

    /// <summary>The least αw of a class (BS EN ISO 11654).</summary>
    public static double Alpha(AbsorptionClass value) => value switch
    {
        AbsorptionClass.A => 0.90,
        AbsorptionClass.B => 0.80,
        AbsorptionClass.C => 0.60,
        AbsorptionClass.D => 0.30,
        _ => 0.15
    };

    private static bool Named(Room room, params string[] words) => words.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>The row of Tables 1 and 6 a room of a school is in, by its name; none for one its name does not place.</summary>
    public static SchoolRoomKind? KindOf(BimDocument document, Room room)
    {
        var words = Toilets.WordsOf(room.Name);
        bool Word(params string[] some) => some.Any(words.Contains);
        var phase = Schools.PhaseOf(document);
        if (Named(room, "toilet", "wc", "w.c", "washroom", "lavator", "shower")) return new("toilet", ActivityNoise.Average, NoiseTolerance.High, 50, 1.5);
        if (Named(room, "changing")) return new("changing area", ActivityNoise.High, NoiseTolerance.High, 50, 1.5);
        if (Named(room, "locker", "coats", "cloak")) return new("coats and locker area", ActivityNoise.Average, NoiseTolerance.High, 45, 1.5, Circulation: true);
        if (Named(room, "kitchen")) return new("kitchen", ActivityNoise.High, NoiseTolerance.High, 50, 1.5);
        if (Named(room, "dining", "canteen")) return new("dining room", ActivityNoise.High, NoiseTolerance.High, 45, 1.0);
        if (Named(room, "swimming", "pool")) return new("swimming pool", ActivityNoise.High, NoiseTolerance.High, 50, null);
        if (Named(room, "sports hall", "sport hall")) return new("sports hall", ActivityNoise.High, NoiseTolerance.Medium, 40, null);
        if (Named(room, "gym", "activity studio")) return new("gymnasium or activity studio", ActivityNoise.High, NoiseTolerance.Medium, 40, 1.5);
        if (Named(room, "dance")) return new("dance studio", ActivityNoise.High, NoiseTolerance.Medium, 40, 1.2);
        if (Named(room, "entrance", "foyer", "atrium", "reception")) return new("atrium, foyer or entrance hall", ActivityNoise.Average, NoiseTolerance.Medium, 45, 1.5, Circulation: true);
        if (Named(room, "corridor", "stair", "landing", "lobby", "circulation")) return new("corridor or stairwell", ActivityNoise.Average, NoiseTolerance.High, 45, null, Circulation: true);
        if (Named(room, "drama")) return new("drama studio", ActivityNoise.High, NoiseTolerance.Low, 35, 1.0, Loud: true);
        if (Named(room, "assembly", "multi-purpose", "multipurpose", "hall")) return new("assembly or multi-purpose hall", ActivityNoise.High, NoiseTolerance.Low, 35, 1.2, 0.8, Loud: true);
        if (Named(room, "control room")) return new("control room", ActivityNoise.High, NoiseTolerance.Low, 35, 0.5, Loud: true);
        if (Named(room, "recital", "performance")) return new("performance or recital room", ActivityNoise.VeryHigh, NoiseTolerance.Low, 30, 1.5, 1.0, Loud: true);
        if (Named(room, "ensemble")) return new("ensemble room", ActivityNoise.VeryHigh, NoiseTolerance.Low, 30, 1.2, 0.6, Loud: true);
        if (Named(room, "practice")) return new("practice room", ActivityNoise.VeryHigh, NoiseTolerance.Low, 35, null, Loud: true);
        if (Named(room, "music"))
            return phase == SchoolPhase.Primary ? new("primary music room", ActivityNoise.High, NoiseTolerance.Medium, 35, 1.0)
                : new("secondary music classroom", ActivityNoise.VeryHigh, NoiseTolerance.Low, 35, 1.0, Loud: true);
        if (Named(room, "lecture")) return new("lecture room", ActivityNoise.Average, NoiseTolerance.Medium, 35, room.OccupantCount > 50 ? 1.0 : 0.8);
        if (Named(room, "quiet study")) return new("library quiet study area", ActivityNoise.Low, NoiseTolerance.Medium, 40, 1.0);
        if (Named(room, "library")) return new("library", ActivityNoise.Average, NoiseTolerance.Medium, 40, 1.0);
        if (Named(room, "calming", "sensory")) return new("SEN calming room", ActivityNoise.High, NoiseTolerance.Low, 35, 0.6);
        if (Named(room, "study", "withdrawal", "preparation")) return new("study room", ActivityNoise.Low, NoiseTolerance.Medium, 40, 0.8);
        if (Named(room, "science", "laboratory") || Word("lab", "labs")) return new("science laboratory", ActivityNoise.Average, NoiseTolerance.Medium, 40, 0.8);
        if (Named(room, "workshop", "resistant materials", "cadcam") || Word("cad")) return new("design and technology workshop", ActivityNoise.High, NoiseTolerance.High, 40, 0.8);
        if (Named(room, "textiles", "food", "graphics", "technology", "computer", "art room") || Word("ict", "art", "dt"))
            return new("design and technology, ICT or art room", ActivityNoise.Average, NoiseTolerance.Medium, 40, 0.8);
        if (Named(room, "meeting", "interview", "counselling", "conference")) return new("meeting room", ActivityNoise.Low, NoiseTolerance.Medium, 40, 0.8);
        if (Named(room, "office", "medical", "first aid", "staff", "head")) return new("office, medical room or staff room", ActivityNoise.Low, NoiseTolerance.Medium, 40, 1.0);
        if (Named(room, "breakout", "resource area")) return new("open plan resource or breakout area", ActivityNoise.Average, NoiseTolerance.Medium, 40, 1.2);
        if (Named(room, "open plan")) return new("open plan teaching area", ActivityNoise.Average, NoiseTolerance.Medium, 40, 0.5);
        if (Named(room, "playroom", "nursery")) return new("nursery school room", ActivityNoise.Average, NoiseTolerance.Medium, 35, 0.6);
        if (Named(room, "classroom", "class base", "classbase", "teaching", "group room", "seminar", "tutorial", "language"))
            return phase is SchoolPhase.Secondary
                ? new("secondary classroom", ActivityNoise.Average, NoiseTolerance.Medium, 35, 0.8)
                : new(phase == SchoolPhase.Nursery ? "nursery school room" : "primary classroom", ActivityNoise.Average, NoiseTolerance.Medium, 35, 0.6);
        return null;
    }

    /// <summary>Table 3a: the least DnT,w for a new building from a source room's activity noise into a receiving room's tolerance, dB; none where it asks none.</summary>
    public static double? Asked(ActivityNoise activity, NoiseTolerance tolerance) => (tolerance, activity) switch
    {
        (NoiseTolerance.High, ActivityNoise.Low) => null,
        (NoiseTolerance.High, ActivityNoise.Average) => 35,
        (NoiseTolerance.High, ActivityNoise.High) => 45,
        (NoiseTolerance.High, _) => 50,
        (NoiseTolerance.Medium, ActivityNoise.Low) => 40,
        (NoiseTolerance.Medium, ActivityNoise.Average) => 45,
        (NoiseTolerance.Medium, ActivityNoise.High) => 50,
        (NoiseTolerance.Medium, _) => 55,
        (_, ActivityNoise.Low) => 45,
        (_, ActivityNoise.Average) => 50,
        _ => 55
    };

    /// <summary>Table 5: the most impact sound a floor may let into a room under it in a new building, L'nT,w dB - 55 a music room, 60 a teaching or activity room, 65 any other.</summary>
    public static double ImpactLimit(SchoolRoomKind kind) => kind.Name switch
    {
        "secondary music classroom" or "practice room" or "ensemble room" or "performance or recital room" or "control room" => 55,
        "atrium, foyer or entrance hall" or "swimming pool" or "dining room" or "kitchen" or "office, medical room or staff room" or "corridor or stairwell"
            or "coats and locker area" or "changing area" or "toilet" => 65,
        _ => 60
    };

    /// <summary>Table 7: a sports hall's most Tmf, s, by its floor area, m²: 1.5 under 280, 2.0 over 530, and between, 2.0 less the area short of 530 over 500.</summary>
    public static double SportsHall(double area) => area < 280 ? 1.5 : area > 530 ? 2.0 : 2.0 - (530 - area) / 500;

    /// <summary>A material's least αw by the class the project gives it; none where it has none.</summary>
    private static double? AlphaOf(BimDocument document, string name) =>
        name.Trim().Length > 0 && document.Materials.FirstOrDefault(material => string.Equals(material.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)) is { } material
        && SoundAbsorption.Of(material) is { } value ? Alpha(value) : null;

    /// <summary>
    /// A room's reverberation time by Sabine, s, and what it was worked out from: its volume, m³, and the absorption of its ceiling, floor and
    /// walls, m² - none where it is not enclosed or not measured.
    /// </summary>
    public static (double Tmf, double Volume, double Ceiling, double Floor, double Walls)? Reverberation(BimDocument document, Room room)
    {
        if (room.GetBoundary(document) is not { IsEnclosed: true } boundary || boundary.Polygon.Count < 3 || RoomHeadroom.Measure(document, room) is not { Volume: > 0 } space) return null;
        var area = boundary.Area / 1e6;
        var volume = space.Volume / 1e9;
        var height = volume / Math.Max(area, 1e-9);
        var walls = boundary.Perimeter / 1000 * height;

        // The ceiling: its finish's class where it names one, else the ceilings drawn over it, point by point, each by its lowest layer's class.
        var ceiling = AlphaOf(document, room.CeilingFinish) is { } finish ? finish * area : CeilingAbsorption(document, room, boundary.Polygon, area, Hard);
        var floor = (AlphaOf(document, room.FloorFinish) ?? Hard) * area;
        var sides = (AlphaOf(document, room.WallFinish) ?? Hard) * walls;
        var total = ceiling + floor + sides;
        return (0.161 * volume / Math.Max(total, 1e-9), volume, ceiling, floor, sides);
    }

    /// <summary>
    /// What a room's absorbers give, m²: the surfaces of it given a class - its ceiling, its floor and its walls - by their class's least αw,
    /// nothing for the plaster, concrete, glass and vinyl no class is given to (Health Technical Memorandum 08-01 2.110, round 202); none where
    /// the room is not enclosed or not measured.
    /// </summary>
    internal static (double Absorbers, double Floor)? Absorbers(BimDocument document, Room room)
    {
        if (room.GetBoundary(document) is not { IsEnclosed: true } boundary || boundary.Polygon.Count < 3 || RoomHeadroom.Measure(document, room) is not { Volume: > 0 } space) return null;
        var area = boundary.Area / 1e6;
        var walls = boundary.Perimeter / 1000 * (space.Volume / 1e9 / Math.Max(area, 1e-9));
        var ceiling = AlphaOf(document, room.CeilingFinish) is { } finish ? finish * area : CeilingAbsorption(document, room, boundary.Polygon, area, 0);
        return (ceiling + (AlphaOf(document, room.FloorFinish) ?? 0) * area + (AlphaOf(document, room.WallFinish) ?? 0) * walls, area);
    }

    /// <summary>A room's ceiling's absorption, m²: its plan sampled on a grid, each point under the best absorber drawn over it - at <paramref name="none"/> where there is none.</summary>
    private static double CeilingAbsorption(BimDocument document, Room room, IReadOnlyList<Point2D> outline, double area, double none)
    {
        var ceilings = document.All<Ceiling>().Where(ceiling => ceiling.LevelId == room.LevelId && ceiling.Boundary.Count >= 3)
            .Select(ceiling => (Ceiling: ceiling, Alpha: document.FindType<CeilingType>(ceiling.TypeId) is { } kind && kind.Structure.Layers.LastOrDefault(layer => layer.Thickness > 0) is { } lowest
                && document.FindMaterial(lowest.MaterialId) is { } material && SoundAbsorption.Of(material) is { } value ? Alpha(value) : none))
            .ToList();
        if (ceilings.Count == 0) return none * area;
        var (minX, maxX, minY, maxY) = (outline.Min(p => p.X), outline.Max(p => p.X), outline.Min(p => p.Y), outline.Max(p => p.Y));
        var step = Math.Clamp(Math.Sqrt(area * 1e6) / 60, 50, 250);
        var (inside, sum) = (0, 0.0);
        for (var x = minX + step / 2; x < maxX; x += step)
        for (var y = minY + step / 2; y < maxY; y += step)
        {
            var point = new Point2D(x, y);
            if (!Polygon2D.Contains(outline, point)) continue;
            inside++;
            sum += ceilings.Where(entry => entry.Ceiling.Contains(point)).Select(entry => entry.Alpha).DefaultIfEmpty(none).Max();
        }

        return inside == 0 ? none * area : area * sum / inside;
    }

    /// <summary>Each pair of rooms either side of a wall, and how much of its length they share, mm - a corridor's wall past two classrooms twice.</summary>
    private static IReadOnlyList<(Room One, Room Other, double Length)> Between(BimDocument document, Wall wall, WallType type) => WallRules.Pairs(document, wall, type);

    /// <summary>
    /// Each room over another on the storey under it: the area of the one over the other, m², and the floor between - the floor of the upper
    /// room's storey drawn over the middle of where they overlap.
    /// </summary>
    internal static IEnumerable<(Room Upper, Room Lower, double Area, Floor Floor)> Stacked(BimDocument document, IReadOnlyList<Room> rooms)
    {
        var levels = rooms.Select(room => document.FindLevel(room.LevelId)).OfType<Datums.Level>().Distinct().OrderBy(level => level.Elevation).ToList();
        for (var i = 1; i < levels.Count; i++)
        {
            var below = rooms.Where(room => room.LevelId == levels[i - 1].Id).ToList();
            foreach (var upper in rooms.Where(room => room.LevelId == levels[i].Id))
            {
                var outline = upper.GetBoundary(document).Polygon;
                foreach (var lower in below)
                {
                    var overlap = PolygonBoolean.Combine(outline, lower.GetBoundary(document).Polygon, BooleanOperation.Intersection);
                    var area = overlap.Sum(region => region.Area) / 1e6;
                    if (area < 1) continue;
                    var biggest = overlap.MaxBy(region => region.Area).Outer;
                    var middle = new Point2D(biggest.Average(point => point.X), biggest.Average(point => point.Y));
                    if (document.All<Floor>().FirstOrDefault(floor => floor.LevelId == upper.LevelId && floor.Contains(middle)) is { } floor)
                        yield return (upper, lower, area, floor);
                }
            }
        }
    }

    /// <summary>What a floor between a room and the one under it falls short of: Table 3a each way, and Table 5's impact sound into the one under it.</summary>
    private static IEnumerable<(Element Element, string Said)> Through(BimDocument document, Floor floor, double area, (Room Room, SchoolRoomKind Kind) upper, (Room Room, SchoolRoomKind Kind) lower)
    {
        if (document.FindType<FloorType>(floor.TypeId) is not { } type) yield break;

        // Table 5: footsteps and furniture into the room under it.
        var most = ImpactLimit(lower.Kind);
        if (type.ImpactRating <= 0)
            yield return (floor, $"it is the {upper.Room.Name}'s floor over the {lower.Room.Name}, its impact sound not given - Building Bulletin 93 (Table 5) asks L'nT,w {most:0} dB at most into a {lower.Kind.Name} in a new building: set its type's Impact Sound (L'nT,w), the figure for the floor as built, its fixed finish counted (1.4.3)");
        else if (type.ImpactRating > most + 0.05)
            yield return (floor, $"it lets L'nT,w {type.ImpactRating:0} dB of impact sound into the {lower.Room.Name} under the {upper.Room.Name} - Building Bulletin 93 (Table 5) asks {most:0} dB at most into a {lower.Kind.Name} in a new building: a resilient finish or a floating floor over it");

        // Table 3a: airborne each way, by the receiving room's volume and the area of the one over the other.
        var each = new[] { (From: upper, Into: lower), (From: lower, Into: upper) }
            .Select(way => (way.From, way.Into, Asked: Asked(way.From.Kind.Activity, way.Into.Kind.Tolerance))).Where(way => way.Asked is not null).ToList();
        if (each.Count == 0) yield break;
        if (type.AcousticRating <= 0)
        {
            yield return (floor, $"it divides the {upper.Room.Name} from the {lower.Room.Name} under it, its sound reduction not given - Building Bulletin 93 (Table 3a) asks DnT,w {each.Max(way => way.Asked!.Value):0} dB between them in a new building: set its type's Acoustic Rating (Rw)");
            yield break;
        }

        foreach (var (from, into, asked) in each)
        {
            if (RoomHeadroom.Measure(document, into.Room) is not { Volume: > 0 } space) continue;
            var dnt = type.AcousticRating + 10 * Math.Log10(0.32 * space.Volume / 1e9 / area);
            if (dnt < asked!.Value - 0.05)
            {
                yield return (floor, $"from the {from.Room.Name} into the {into.Room.Name} {(from.Room == upper.Room ? "under" : "over")} it, it gives DnT,w about {dnt:0} dB - Rw {type.AcousticRating:0} with 10 lg(0.32 V / S) for {space.Volume / 1e9:0} m³ beyond {area:0.0} m² of floor, flanking not counted - and Building Bulletin 93 (Table 3a) asks {asked:0} dB of a {from.Kind.Name}'s noise into a {into.Kind.Name} in a new building");
                yield break;
            }
        }
    }

    /// <summary>The rooms either side of a door or a window where it is in its wall.</summary>
    internal static (Room? One, Room? Other) Sides(BimDocument document, Opening opening)
    {
        if (document.Find<Wall>(opening.HostWallId) is not { } wall || document.GetWallType(wall) is not { } type) return (null, null);
        var reach = type.Structure.TotalWidth / 2 + 150;
        return (RoomsOf.Containing(document, wall.LevelId, wall.PointAt(type.Structure, opening.DistanceAlongWall, reach)),
            RoomsOf.Containing(document, wall.LevelId, wall.PointAt(type.Structure, opening.DistanceAlongWall, -reach)));
    }

    /// <summary>
    /// What a wall's stretch between two rooms falls short of: between a corridor and a room pupils use, the wall and its glass there and its doors
    /// into that room (Table 4a); between two rooms, the DnT,w Table 3a asks each way.
    /// </summary>
    private static IEnumerable<(Element Element, string Said)> Divides(BimDocument document, Wall wall, double rw, double length, (Room Room, SchoolRoomKind Kind) one, (Room Room, SchoolRoomKind Kind) other)
    {
        if (one.Kind.Circulation != other.Kind.Circulation)
        {
            var (hall, (room, kind)) = one.Kind.Circulation ? (one.Room, other) : (other.Room, one);
            if (kind.Name is "toilet" or "changing area" or "kitchen" or "office, medical room or staff room") yield break;
            var (wallAsked, doorAsked) = kind.Loud ? (45.0, 35.0) : (40.0, 30.0);
            bool Into(Opening opening) => opening.HostWallId == wall.Id && Sides(document, opening) is var (a, b) && (a == room || b == room);
            var height = Math.Max(1, wall.GetHeight(document));
            var glass = document.All<Window>().Where(Into)
                .Select(window => (Window: window, Type: document.FindType<WindowType>(window.TypeId))).Where(entry => entry.Type is not null)
                .Select(entry => (Area: (entry.Window.WidthOverride ?? entry.Type!.Width) * (entry.Window.HeightOverride ?? entry.Type!.Height), Rw: entry.Type!.AcousticRating)).ToList();
            if (rw <= 0)
                yield return (wall, $"it divides the {room.Name} from the {hall.Name}, its sound reduction not given - Building Bulletin 93 (Table 4a) asks the wall and its glass together Rw {wallAsked:0} dB at least in a new building: set its type's Acoustic Rating (Rw)");
            else
            {
                var solid = Math.Max(0, length * height - glass.Sum(entry => entry.Area));
                var parts = glass.Select(entry => (entry.Area, Rw: Math.Max(0, entry.Rw))).Append((Area: solid, Rw: rw)).Where(part => part.Area > 0).ToList();
                var composite = -10 * Math.Log10(parts.Sum(part => part.Area * Math.Pow(10, -part.Rw / 10)) / parts.Sum(part => part.Area));
                if (composite < wallAsked - 0.05)
                    yield return (wall, $"it divides the {room.Name} from the {hall.Name} at Rw {composite:0} dB{(glass.Count > 0 ? ", wall and glass together" : string.Empty)} - Building Bulletin 93 (Table 4a) asks {wallAsked:0} dB at least of the wall and its glass between a corridor and a {kind.Name} in a new building{(glass.Any(entry => entry.Rw <= 0) ? "; its glass's sound reduction is not given, taken as none" : string.Empty)}");
            }

            foreach (var door in document.All<Door>().Where(Into))
                if (document.FindType<DoorType>(door.TypeId) is { } doorType && doorType.AcousticRating < doorAsked - 0.05)
                    yield return (door, $"it opens from the {hall.Name} into the {room.Name}, {(doorType.AcousticRating > 0 ? $"Rw {doorType.AcousticRating:0} dB" : "its sound reduction not given")} - Building Bulletin 93 (Table 4a) asks a doorset of Rw {doorAsked:0} dB at least into a {kind.Name}");
            yield break;
        }

        if (one.Kind.Circulation) yield break;

        // Two rooms: Table 3a each way, by the receiving room's volume and the wall between them.
        var each = new[] { (From: one, Into: other), (From: other, Into: one) }
            .Select(way => (way.From, way.Into, Asked: Asked(way.From.Kind.Activity, way.Into.Kind.Tolerance))).Where(way => way.Asked is not null).ToList();
        if (each.Count == 0) yield break;
        if (rw <= 0)
        {
            yield return (wall, $"it divides the {one.Room.Name} from the {other.Room.Name}, its sound reduction not given - Building Bulletin 93 (Table 3a) asks DnT,w {each.Max(way => way.Asked!.Value):0} dB between them in a new building: set its type's Acoustic Rating (Rw)");
            yield break;
        }

        foreach (var (from, into, asked) in each)
        {
            if (RoomHeadroom.Measure(document, into.Room) is not { Volume: > 0 } space) continue;
            var shared = length * Math.Min(wall.GetHeight(document), space.Volume / Math.Max(space.Area, 1e-9)) / 1e6;
            var dnt = rw + 10 * Math.Log10(0.32 * space.Volume / 1e9 / Math.Max(shared, 1e-6));
            if (dnt < asked!.Value - 0.05)
            {
                yield return (wall, $"from the {from.Room.Name} into the {into.Room.Name} it gives DnT,w about {dnt:0} dB - Rw {rw:0} with 10 lg(0.32 V / S) for {space.Volume / 1e9:0} m³ beyond {shared:0.0} m² of wall, flanking not counted - and Building Bulletin 93 (Table 3a) asks {asked:0} dB of a {from.Kind.Name}'s noise into a {into.Kind.Name} in a new building");
                yield break;
            }
        }
    }

    /// <summary>What a school's rooms fall short of in acoustics, as BB 93 asks of a new building - said of a room, a wall or a door.</summary>
    public static IReadOnlyList<(Element Element, string Said)> Problems(BimDocument document)
    {
        if (!Schools.Is(document)) return Array.Empty<(Element, string)>();
        var found = new List<(Element, string)>();
        var kinds = new Dictionary<Room, SchoolRoomKind>();
        foreach (var room in document.All<Room>())
            if (KindOf(document, room) is { } kind && room.GetBoundary(document) is { IsEnclosed: true })
                kinds[room] = kind;

        // Table 6 (and 7): each room's reverberation time.
        foreach (var (room, kind) in kinds.Where(entry => !entry.Value.Circulation || entry.Value.MostTmf is not null))
        {
            if (Reverberation(document, room) is not { } worked) continue;
            var area = room.GetBoundary(document).Area / 1e6;
            var most = kind.Name == "sports hall" ? SportsHall(area) : kind.Name == "practice room" ? worked.Volume <= 30 ? 0.6 : 0.8 : kind.MostTmf;
            if (most is not { } limit) continue;
            var said = $"its reverberation time by Sabine is {worked.Tmf:0.00} s - {worked.Volume:0} m³ over {worked.Ceiling + worked.Floor + worked.Walls:0.0} m² of absorption, {worked.Ceiling:0.0} of it its ceiling's";
            if (worked.Tmf > limit + 0.005)
                found.Add((room, $"{said} - Building Bulletin 93 (Table {(kind.Name == "sports hall" ? "7" : "6")}) asks {limit:0.0#} s at most of a {kind.Name} in a new building: an acoustic ceiling, its lowest layer's material of Class A or B in the Materials window, or absorbent wall panels"));
            else if (kind.LeastTmf is { } least && worked.Tmf < least - 0.005)
                found.Add((room, $"{said} - Building Bulletin 93 (Table 6) asks {least:0.0} to {limit:0.0} s of a {kind.Name}: it is too dead for music and speech to carry"));
        }

        // Tables 3a and 4a: the walls between rooms - each pair of rooms either side of a wall by itself, a corridor's past two classrooms twice.
        foreach (var wall in document.Walls)
        {
            if (document.GetWallType(wall) is not { } type || document.FindType<CurtainWallType>(wall.TypeId) is not null || type.Function == WallFunction.Exterior) continue;
            foreach (var (one, other, length) in Between(document, wall, type))
                if (kinds.TryGetValue(one, out var first) && kinds.TryGetValue(other, out var second))
                    found.AddRange(Divides(document, wall, type.AcousticRating, length, (one, first), (other, second)));
        }

        // Tables 3a and 5 through the floors: each room over another, the floor between them.
        foreach (var (upper, lower, area, floor) in Stacked(document, kinds.Keys.ToList()))
            found.AddRange(Through(document, floor, area, (upper, kinds[upper]), (lower, kinds[lower])));

        return found;
    }
}
