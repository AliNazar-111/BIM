using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>How privately what is said in a room must be kept from the rooms round it, as Health Technical Memorandum 08-01 Table 3 rates it - its source side.</summary>
public enum SpeechPrivacy
{
    NotPrivate,
    Moderate,
    Private,
    Confidential
}

/// <summary>How much noise a room's use makes, as Health Technical Memorandum 08-01 Table 3 rates it - its source side.</summary>
public enum NoiseMade
{
    Low,
    Typical,
    High,
    VeryHigh
}

/// <summary>How much a room's use suffers noise from next door, as Health Technical Memorandum 08-01 Table 3 rates it - its receiving side.</summary>
public enum NoiseSensitivity
{
    NotSensitive,
    Medium,
    Sensitive
}

/// <summary>A healthcare room as Health Technical Memorandum 08-01 Table 3 sorts it: its privacy and its noise as a source room, its sensitivity as a receiving one; whether it is a storeroom, which needs no absorption (2.106).</summary>
public sealed record HospitalRoomKind(string Name, SpeechPrivacy Privacy, NoiseMade Noise, NoiseSensitivity Sensitivity, bool Store = false);

/// <summary>
/// Healthcare premises' acoustics (round 202), by Health Technical Memorandum 08-01, Acoustics (2013) - the Department of Health's guide for
/// the design of healthcare buildings in England, a hospital's or a health centre's, clinic's or surgery's.
///
/// Each room sorted by its name into Table 3's rows: a single-bed or multi-bed room - a children's or older people's where the building or the
/// room is called one - a consulting, examination, treatment, counselling or interview room, an operating theatre suite, a birthing room, a
/// laboratory, a sluice, a utility, a chapel, a corridor, an atrium, a dining room, a toilet, a waiting room (large over 20 people), a kitchen, a
/// store, a rest room, a changing room, a training or meeting room (large over 35 m²), a lecture theatre, a library, an office by how many it
/// holds, a boardroom. Their occupants their Occupant Count, else their floor at 1 m² a person waiting and 6 m² in an office, whole people.
///
/// Between two rooms, each way, the DnT,w Table 4 asks by the source room's privacy and noise and the receiving room's sensitivity - 3 dB more
/// where the receiving room lacks its absorption (2.63) - turned into the Rw the wall or floor needs by 2.61: Rw = DnT,w + 10 lg(S/V) + 14 of
/// a lightweight one, + 11 of masonry or concrete (a layer of it in its type), S the area they share, V the receiving room's volume - the source
/// room's where the receiving room is a store or a clean utility smaller than it, not normally occupied, making no noise and not sensitive
/// (9.3) - rounded as section 9's worked examples are. Against its type's Acoustic Rating, with the glass in it between the two rooms; where there
/// is a door in it, no more than 40, 10 dB over a door's Rw 30 (2.66), and each such door Rw 30 at least - solid-core, 21 kg/m², sealed (2.75). A
/// very high noise into a sensitive room is to be avoided by layout, or DnT,w 57 dB at least (Table 4's note). An interconnecting door between
/// two consulting rooms discouraged (2.83); doors to confidential or private rooms not directly opposite each other across a corridor (2.84).
///
/// Through a floor, the same each way by the area of one room over the other, and L'nT,w 65 dB at most over a noise-sensitive room - one of
/// medium sensitivity or sensitive (2.104). Absorption (2.106, 2.110, 10.2): every room but a store - corridors too - the equivalent of a Class C
/// absorber over 80% of its floor, 0.6 × 0.8 = 0.48 m² a m² of floor, from the surfaces given a class only, its ceiling, floor and wall
/// finishes or the ceilings drawn over it, on top of what its plaster, concrete and glass give.
///
/// Not done: external noise (Table 1) and mechanical services' noise (Table 2), none of them modelled; speech privacy by sound-masking (2.92);
/// audiology's test rooms (Health Building Note 12); vibration (2.123 on); long-term accommodation, which Approved Document E's rooms for
/// residential purposes cover (2.71).
/// </summary>
public static class HospitalAcoustics
{
    /// <summary>The DnT,w Table 4's note asks where a very high noise must be next to a sensitive room after all, dB.</summary>
    public const double Avoided = 57;

    /// <summary>The Rw a doorset from a corridor achieves solid-core and sealed, dB, at the least (2.75).</summary>
    public const double Door = 30;

    /// <summary>The most L'nT,w over a noise-sensitive room, dB (2.104).</summary>
    public const double Impact = 65;

    /// <summary>The absorption a room needs a m² of its floor: a Class C absorber's αw, 0.6, over 80% of it (2.110, 10.2).</summary>
    public const double Absorption = 0.6 * 0.8;

    /// <summary>Whether the building is healthcare premises the memorandum is for: a hospital, or a health centre, clinic or surgery, in England.</summary>
    public static bool Applies(BimDocument document) => HealthCirculation.Applies(document);

    /// <summary>How many people a room holds: its Occupant Count, else its floor at so many m² a person, whole people, one at least.</summary>
    private static int People(BimDocument document, Room room, double each) =>
        room.OccupantCount > 0 ? room.OccupantCount : Math.Max(1, (int)Math.Floor(room.GetBoundary(document).Area / 1e6 / each + 1e-9));

    /// <summary>The row of Table 3 a room of healthcare premises is in, by its name; none for one its name does not place.</summary>
    public static HospitalRoomKind? KindOf(BimDocument document, Room room)
    {
        var words = HealthNames.WordsOf(room.Name);
        bool Word(params string[] some) => some.Any(words.Contains);
        bool Named(params string[] some) => HealthNames.Has(room.Name, some);
        if (HealthCirculation.Service(room)) return null;
        var young = HealthCirculation.Children(document) || Named("paediatric", "pediatric", "children", "child", "older", "elderly", "geriatric");
        var area = room.GetBoundary(document).Area / 1e6;
        if (Named("toilet", "wc", "w.c", "washroom", "lavator", "shower", "bathroom", "en-suite", "ensuite")) return new("toilet", SpeechPrivacy.Moderate, NoiseMade.Typical, NoiseSensitivity.NotSensitive);
        if (Named("dirty utility", "sluice", "disposal")) return new("dirty utility or sluice", SpeechPrivacy.NotPrivate, NoiseMade.High, NoiseSensitivity.NotSensitive);
        if (Named("clean utility")) return new("clean utility", SpeechPrivacy.NotPrivate, NoiseMade.Low, NoiseSensitivity.NotSensitive);
        if (Named("library", "archive", "records")) return new("library or archive room", SpeechPrivacy.Moderate, NoiseMade.Low, NoiseSensitivity.Sensitive);
        if (Named("store", "linen", "cleaner")) return new("storeroom", SpeechPrivacy.NotPrivate, NoiseMade.Low, NoiseSensitivity.NotSensitive, Store: true);
        if (Named("ward kitchen", "pantry", "beverage", "kitchenette", "tea point")) return new("ward kitchen or pantry", SpeechPrivacy.NotPrivate, NoiseMade.Typical, NoiseSensitivity.NotSensitive);
        if (Named("kitchen")) return new("main kitchen", SpeechPrivacy.NotPrivate, NoiseMade.VeryHigh, NoiseSensitivity.NotSensitive);
        if (Named("lecture")) return new("lecture theatre", SpeechPrivacy.Private, NoiseMade.High, NoiseSensitivity.Sensitive);
        if (Named("theatre", "operating", "anaesthetic", "scrub")) return new("operating theatre suite", SpeechPrivacy.Private, NoiseMade.Typical, NoiseSensitivity.Sensitive);
        if (Named("speech", "language therapy")) return new("speech and language therapy room", SpeechPrivacy.Confidential, NoiseMade.High, NoiseSensitivity.Sensitive);
        if (Named("snoezelen", "sensory")) return new("Snoezelen or multi-sensory room", SpeechPrivacy.Confidential, NoiseMade.High, NoiseSensitivity.Sensitive);
        if (Named("chapel", "faith", "prayer", "sanctuary")) return new("multi-faith room or chapel", SpeechPrivacy.Private, NoiseMade.High, NoiseSensitivity.Sensitive);
        if (Named("counselling", "counseling", "bereavement", "relatives")) return new("counselling or bereavement room", SpeechPrivacy.Confidential, NoiseMade.High, NoiseSensitivity.Medium);
        if (Named("interview")) return new("interview room", SpeechPrivacy.Confidential, NoiseMade.Typical, NoiseSensitivity.Medium);
        if (Named("consulting", "consultation")) return new("consulting room", SpeechPrivacy.Confidential, NoiseMade.Typical, NoiseSensitivity.Medium);
        if (Named("examination") || Word("exam")) return new("examination room", SpeechPrivacy.Confidential, NoiseMade.Typical, NoiseSensitivity.Medium);
        if (HealthNames.Treatment(room) || Named("procedure")) return new("treatment room", SpeechPrivacy.Confidential, NoiseMade.Typical, NoiseSensitivity.Medium);
        if (Named("birthing", "labour", "delivery room", "delivery suite")) return new("birthing room", SpeechPrivacy.Private, NoiseMade.VeryHigh, NoiseSensitivity.Medium);
        if (Named("nursery")) return new("nursery", SpeechPrivacy.Moderate, NoiseMade.VeryHigh, NoiseSensitivity.Medium);
        if (Named("laboratory", "pathology") || Word("lab", "labs")) return new("laboratory", SpeechPrivacy.Moderate, NoiseMade.Typical, NoiseSensitivity.Medium);
        if (Named("boardroom", "board room")) return new("boardroom", SpeechPrivacy.Confidential, NoiseMade.High, NoiseSensitivity.Medium);
        if (Named("training", "seminar", "teaching", "tutorial"))
            return area > 35 ? new("large training or seminar room", SpeechPrivacy.Private, NoiseMade.High, NoiseSensitivity.Medium)
                : new("small training or seminar room", SpeechPrivacy.Private, NoiseMade.Typical, NoiseSensitivity.Medium);
        if (Named("meeting", "conference"))
            return area > 35 ? new("large meeting room", SpeechPrivacy.Private, NoiseMade.High, NoiseSensitivity.Medium)
                : new("small meeting room", SpeechPrivacy.Private, NoiseMade.Typical, NoiseSensitivity.Medium);
        if (Named("rest room", "staff room", "staff rest", "common room", "break room")) return new("rest room", SpeechPrivacy.Moderate, NoiseMade.High, NoiseSensitivity.Medium);
        if (Named("locker", "changing")) return new("locker or changing room", SpeechPrivacy.Moderate, NoiseMade.Typical, NoiseSensitivity.NotSensitive);
        if (Named("dining", "restaurant", "canteen", "cafe", "café")) return new("dining room", SpeechPrivacy.NotPrivate, NoiseMade.High, NoiseSensitivity.NotSensitive);
        if (Named("atrium", "concourse", "foyer", "entrance hall", "mall")) return new("atrium", SpeechPrivacy.NotPrivate, NoiseMade.High, NoiseSensitivity.NotSensitive);
        if (Named("waiting", "reception"))
            return People(document, room, 1) > 20 ? new("large waiting room", SpeechPrivacy.NotPrivate, NoiseMade.High, NoiseSensitivity.NotSensitive)
                : new("small waiting room", SpeechPrivacy.NotPrivate, NoiseMade.Typical, NoiseSensitivity.NotSensitive);
        if (Named("corridor", "passage", "hallway", "lobby", "street", "circulation")) return new("corridor", SpeechPrivacy.NotPrivate, NoiseMade.Typical, NoiseSensitivity.NotSensitive);
        if (Named("office"))
            return (Named("open plan", "open-plan") ? 5 : People(document, room, 6)) switch
            {
                1 => new("single-person office", SpeechPrivacy.Private, NoiseMade.Typical, NoiseSensitivity.Medium),
                <= 4 => new("multi-person office", SpeechPrivacy.Moderate, NoiseMade.Typical, NoiseSensitivity.Medium),
                _ => new("open-plan office", SpeechPrivacy.NotPrivate, NoiseMade.Typical, NoiseSensitivity.Medium)
            };
        if (Named("single", "side room", "bedroom", "isolation", "on-call", "on call", "patient room"))
            return young ? new("children's or older people's single-bed room", SpeechPrivacy.Private, NoiseMade.High, NoiseSensitivity.Medium)
                : new("single-bed room", SpeechPrivacy.Confidential, NoiseMade.Typical, NoiseSensitivity.Medium);
        if (HealthNames.Ward(room) || HealthNames.BedBay(room) || HealthNames.Recovery(room) || Named("multi-bed", "multi bed", "dormitory", "intensive care", "critical care", "high dependency")
            || Word("icu", "itu", "hdu", "ccu"))
            return young ? new("children's or older people's multi-bed room", SpeechPrivacy.Moderate, NoiseMade.High, NoiseSensitivity.Medium)
                : new("multi-bed room", SpeechPrivacy.Moderate, NoiseMade.Typical, NoiseSensitivity.Medium);
        return null;
    }

    /// <summary>
    /// Table 4: the DnT,w to be achieved on site from a source room of the privacy and noise given into a receiving room of the sensitivity given,
    /// dB, and whether the two should not be next to each other at all - a very high noise into a sensitive room, 57 dB where they must; none where
    /// it asks none.
    /// </summary>
    public static (double? DnTw, bool Avoid) Asked(SpeechPrivacy privacy, NoiseMade noise, NoiseSensitivity into)
    {
        if (noise == NoiseMade.VeryHigh) return into switch { NoiseSensitivity.NotSensitive => (47, false), NoiseSensitivity.Medium => (52, false), _ => (Avoided, true) };
        double?[] row = (privacy, noise) switch
        {
            (SpeechPrivacy.Confidential, NoiseMade.High) => [47, 47, 52],
            (SpeechPrivacy.Confidential, NoiseMade.Typical) => [47, 47, 47],
            (SpeechPrivacy.Confidential, _) => [42, 42, 47],
            (SpeechPrivacy.Private, NoiseMade.High) => [42, 47, 52],
            (SpeechPrivacy.Private, NoiseMade.Typical) => [42, 42, 47],
            (SpeechPrivacy.Private, _) => [37, 42, 42],
            (SpeechPrivacy.Moderate, NoiseMade.High) => [37, 42, 47],
            (SpeechPrivacy.Moderate, NoiseMade.Typical) => [37, 37, 42],
            (SpeechPrivacy.Moderate, _) => [null, null, 37],
            (_, NoiseMade.High) => [null, 42, 47],
            (_, NoiseMade.Typical) => [null, null, 42],
            _ => [null, null, 37]
        };
        return (row[(int)into], false);
    }

    /// <summary>
    /// 2.61: the Rw a wall or floor needs for a DnT,w on site, dB - DnT,w + 10 lg(S/V) + 14 lightweight, + 11 masonry or concrete, S the area the
    /// rooms share, m², V the receiving room's volume, m³ - to the nearest dB, as section 9's worked examples give it.
    /// </summary>
    public static double Needed(double dntw, double area, double volume, bool masonry) =>
        Math.Round(dntw + 10 * Math.Log10(area / volume) + (masonry ? 11 : 14), MidpointRounding.AwayFromZero);

    /// <summary>A room as the checks take it: its row of Table 3, its volume, m³, its height, mm, and whether it has the absorption 2.110 asks.</summary>
    private sealed record Side(Room Room, HospitalRoomKind Kind, double Volume, double Height, bool Absorbent);

    /// <summary>
    /// One way between two rooms: the DnT,w Table 4 asks - 3 dB more where the receiving room lacks its absorption (2.63) - whether the two are
    /// to be kept apart, and the volume to work the Rw from: the receiving room's, the source room's where 9.3 lets a small store take it.
    /// </summary>
    private static (double DnTw, bool Avoid, bool Dead, double Volume, bool Borrowed)? Way(Side from, Side into)
    {
        if (Asked(from.Kind.Privacy, from.Kind.Noise, into.Kind.Sensitivity) is not ({ } dnt, var avoid)) return null;
        var borrowed = into.Kind is { Noise: NoiseMade.Low, Sensitivity: NoiseSensitivity.NotSensitive } && from.Volume > into.Volume;
        return (dnt + (into.Absorbent ? 0 : 3), avoid, !into.Absorbent, borrowed ? from.Volume : into.Volume, borrowed);
    }

    /// <summary>A noun with its article: an operating theatre suite, a ward.</summary>
    private static string A(string noun) => ("aeiou".Contains(char.ToLowerInvariant(noun[0])) ? "an " : "a ") + noun;

    /// <summary>What a room is called in a sentence: its name and number.</summary>
    private static string Label(Room room) => room.Number.Length > 0 ? $"{room.Name} {room.Number}" : room.Name;

    /// <summary>The Rw one way between two rooms needs, dB, and what it was worked from.</summary>
    private sealed record Need(double Rw, Side From, Side Into, double DnTw, bool Dead, double Volume, bool Borrowed);

    /// <summary>The Rw a wall or floor between two rooms needs, the way that asks most; none where Table 4 asks nothing either way.</summary>
    private static Need? Governing(Side one, Side other, double area, bool masonry)
    {
        Need? most = null;
        foreach (var (from, into) in new[] { (one, other), (other, one) })
            if (Way(from, into) is { } way && Needed(way.DnTw, area, way.Volume, masonry) is var rw && (most is null || rw > most.Rw))
                most = new Need(rw, from, into, way.DnTw, way.Dead, way.Volume, way.Borrowed);
        return most;
    }

    /// <summary>The way between two rooms Table 4 says to avoid by layout - a very high noise into a sensitive room; none where neither is.</summary>
    private static (Side From, Side Into)? Avoid(Side one, Side other) =>
        Way(one, other) is { Avoid: true } ? (one, other) : Way(other, one) is { Avoid: true } ? (other, one) : null;

    /// <summary>The sentence saying how the governing Rw was worked out.</summary>
    private static string Worked(Need way, double area, bool masonry, string element) =>
        $"Health Technical Memorandum 08-01 (Tables 3 and 4) asks DnT,w {way.DnTw - (way.Dead ? 3 : 0):0} dB of {A(way.From.Kind.Name)}'s noise into {A(way.Into.Kind.Name)}"
        + (way.Dead ? $" - {way.DnTw:0} as the {Label(way.Into.Room)} lacks the absorption 2.110 asks (2.63)" : string.Empty)
        + $", Rw {way.Rw:0} of a {(masonry ? "masonry" : "lightweight")} {element} of {area:0.0} m² into {way.Volume:0} m³ by 2.61"
        + (way.Borrowed ? $" - the {Label(way.Into.Room)} taken as big as the {Label(way.From.Room)}, a small room not normally occupied (9.3)" : string.Empty);

    /// <summary>
    /// What a wall's stretch between two rooms falls short of: the Rw Table 4 and 2.61 ask, with the glass between them and no more than 10 dB
    /// over a door in it (2.66); each door in it Rw 30 (2.75); two consulting rooms' door between them (2.83); a layout to avoid (Table 4).
    /// </summary>
    private static IEnumerable<(Element Element, string Said)> Divides(BimDocument document, Wall wall, WallType type, double length, Side one, Side other)
    {
        var height = Math.Min(wall.GetHeight(document), Math.Min(one.Height, other.Height));
        var area = length * height / 1e6;
        if (area < 0.5) yield break;
        var masonry = SoundInsulation.Masonry(document, type.Structure);
        if (Governing(one, other, area, masonry) is not { } way) yield break;
        var (a, b) = (Label(way.From.Room), Label(way.Into.Room));
        if (Avoid(one, other) is var (loud, quiet))
            yield return (wall, $"it divides the {Label(loud.Room)} from the {Label(quiet.Room)} - Health Technical Memorandum 08-01 (Table 4) asks that {A(loud.Kind.Name)}'s very high noise not be next to {A(quiet.Kind.Name)} at all: avoid it in the layout, and where that cannot be, DnT,w {Avoided:0} dB at least, which takes very wide partitions and flanking controlled throughout");

        bool Between(Opening opening) => opening.HostWallId == wall.Id && SchoolAcoustics.Sides(document, opening) is var (x, y) && (x == one.Room && y == other.Room || x == other.Room && y == one.Room);
        var doors = document.All<Door>().Where(Between).Select(door => (Door: door, Type: document.FindType<DoorType>(door.TypeId))).Where(entry => entry.Type is not null).ToList();
        var glass = document.All<Window>().Where(Between).Select(window => (Window: window, Type: document.FindType<WindowType>(window.TypeId))).Where(entry => entry.Type is not null)
            .Select(entry => (Area: entry.Window.WidthOf(entry.Type) * entry.Window.HeightOf(entry.Type) / 1e6, Rw: Math.Max(0, entry.Type!.AcousticRating))).ToList();
        // 2.66: a wall more than 10 dB over its door's Rw gains nothing - over 40 to 45 with a door of 30 to 35 in it; held to 40, the least.
        var target = doors.Count > 0 ? Math.Min(way.Rw, Door + 10) : way.Rw;
        var capped = target < way.Rw - 0.05 ? $" - {target:0} with a door in it, a wall more than 10 dB over its door's Rw {Door:0} to 35 gaining nothing (2.66)" : string.Empty;

        if (type.AcousticRating <= 0)
            yield return (wall, $"it divides the {a} from the {b}, its sound reduction not given - {Worked(way, area, masonry, "wall")}{capped}: set its type's Acoustic Rating (Rw)");
        else
        {
            var opened = doors.Sum(entry => entry.Door.WidthOf(entry.Type) * entry.Door.HeightOf(entry.Type)) / 1e6;
            var solid = Math.Max(0, length * wall.GetHeight(document) / 1e6 - glass.Sum(entry => entry.Area) - opened);
            var parts = glass.Append((Area: solid, Rw: type.AcousticRating)).Where(part => part.Area > 0).ToList();
            var composite = parts.Count == 0 ? type.AcousticRating : -10 * Math.Log10(parts.Sum(part => part.Area * Math.Pow(10, -part.Rw / 10)) / parts.Sum(part => part.Area));
            if (composite < target - 0.05)
                yield return (wall, $"it divides the {a} from the {b} at Rw {composite:0} dB{(glass.Count > 0 ? ", wall and glass together" : string.Empty)} - {Worked(way, area, masonry, "wall")}{capped}{(glass.Any(entry => entry.Rw <= 0) ? "; its glass's sound reduction is not given, taken as none" : string.Empty)}");
        }

        foreach (var (door, doorType) in doors)
        {
            if (one.Kind.Name == "consulting room" && other.Kind.Name == "consulting room")
                yield return (door, $"it opens between the {a} and the {b} - Health Technical Memorandum 08-01 (2.83) discourages interconnecting doors between consulting rooms: the sound insulation is degraded and speech privacy is not enough");
            if (!one.Kind.Store && !other.Kind.Store && doorType!.AcousticRating < Door - 0.05)
                yield return (door, $"it opens between the {a} and the {b}, {(doorType.AcousticRating > 0 ? $"Rw {doorType.AcousticRating:0} dB" : "its sound reduction not given")} - Health Technical Memorandum 08-01 (2.73, 2.75) asks a solid-core door, 21 kg/m² at least, sealed all round, its threshold too, Rw {Door:0} to 35 dB, where Table 4 asks DnT,w {way.DnTw:0} dB of the wall it is in");
        }
    }

    /// <summary>What a floor between a room and the one under it falls short of: the Rw Table 4 and 2.61 ask each way, and 65 dB of impact sound over a noise-sensitive room (2.104).</summary>
    private static IEnumerable<(Element Element, string Said)> Through(BimDocument document, Floor floor, double area, Side upper, Side lower)
    {
        if (document.FindType<FloorType>(floor.TypeId) is not { } type) yield break;
        var (above, below) = (Label(upper.Room), Label(lower.Room));
        if (lower.Kind.Sensitivity != NoiseSensitivity.NotSensitive)
        {
            if (type.ImpactRating <= 0)
                yield return (floor, $"it is the {above}'s floor over the {below}, its impact sound not given - Health Technical Memorandum 08-01 (2.104) asks L'nT,w {Impact:0} dB at most of a floor over a noise-sensitive room, {A(lower.Kind.Name)}: set its type's Impact Sound (L'nT,w)");
            else if (type.ImpactRating > Impact + 0.05)
                yield return (floor, $"it lets L'nT,w {type.ImpactRating:0} dB of impact sound into the {below} under the {above} - Health Technical Memorandum 08-01 (2.104) asks {Impact:0} dB at most over a noise-sensitive room, {A(lower.Kind.Name)}: a resilient finish or a floating floor over it");
        }

        var masonry = SoundInsulation.Masonry(document, type.Structure);
        if (Governing(upper, lower, area, masonry) is not { } way) yield break;
        if (Avoid(upper, lower) is var (loud, quiet))
            yield return (floor, $"it divides the {Label(loud.Room)} from the {Label(quiet.Room)} {(quiet == lower ? "under" : "over")} it - Health Technical Memorandum 08-01 (Table 4) asks that {A(loud.Kind.Name)}'s very high noise not be next to {A(quiet.Kind.Name)} at all: avoid it in the layout, and where that cannot be, DnT,w {Avoided:0} dB at least");
        if (type.AcousticRating <= 0)
            yield return (floor, $"it divides the {above} from the {below} under it, its sound reduction not given - {Worked(way, area, masonry, "floor")}: set its type's Acoustic Rating (Rw)");
        else if (type.AcousticRating < way.Rw - 0.05)
            yield return (floor, $"it divides the {above} from the {below} under it at Rw {type.AcousticRating:0} dB - {Worked(way, area, masonry, "floor")}");
    }

    /// <summary>
    /// Doors to confidential or private rooms straight across a corridor from each other (2.84): two in walls either side of it, parallel, their
    /// openings overlapping along it - said of the second.
    /// </summary>
    private static IEnumerable<(Element Element, string Said)> Opposite(BimDocument document, Room corridor, IReadOnlyDictionary<Room, Side> sides)
    {
        if (Circulation.DoorsOf(document, corridor) is not { } doors) yield break;
        var placed = doors.Where(entry => entry.Other is not null && sides.TryGetValue(entry.Other, out var side) && side.Kind.Privacy >= SpeechPrivacy.Private)
            .Select(entry => (entry.Door, Room: entry.Other!, Wall: document.Find<Wall>(entry.Door.HostWallId), Type: document.FindType<DoorType>(entry.Door.TypeId)))
            .Where(entry => entry.Wall is not null && entry.Type is not null).ToList();
        for (var i = 0; i < placed.Count; i++)
        for (var j = i + 1; j < placed.Count; j++)
        {
            var (first, second) = (placed[i], placed[j]);
            if (first.Room == second.Room || first.Wall == second.Wall) continue;
            var (along, across) = (first.Wall!.Direction, second.Wall!.Direction);
            if (Math.Abs(along.X * across.Y - along.Y * across.X) > 0.1) continue;
            var (p, q) = (first.Door.GetCentre(first.Wall), second.Door.GetCentre(second.Wall));
            var (dx, dy) = (q.X - p.X, q.Y - p.Y);
            var apart = Math.Abs(along.X * dy - along.Y * dx);
            var offset = Math.Abs(along.X * dx + along.Y * dy);
            if (apart < 300 || apart > 6000 || offset >= (first.Door.WidthOf(first.Type) + second.Door.WidthOf(second.Type)) / 2) continue;
            yield return (second.Door, $"it opens off the {Label(corridor)} into the {Label(second.Room)} straight across from the {Label(first.Room)}'s door - Health Technical Memorandum 08-01 (2.84) asks doors to confidential and private rooms to be as far apart as can be, and not directly opposite each other");
        }
    }

    /// <summary>What healthcare premises' rooms fall short of in acoustics, as Health Technical Memorandum 08-01 asks - said of a room, a wall, a floor or a door.</summary>
    public static IReadOnlyList<(Element Element, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return [];
        var found = new List<(Element, string)>();
        var sides = new Dictionary<Room, Side>();

        // 2.106, 2.110: each room's absorption - every room but a store, corridors too.
        foreach (var room in document.All<Room>())
        {
            if (KindOf(document, room) is not { } kind || room.GetBoundary(document) is not { IsEnclosed: true } || RoomHeadroom.Measure(document, room) is not { Volume: > 0 } space) continue;
            var absorbers = kind.Store ? null : SchoolAcoustics.Absorbers(document, room);
            var absorbent = absorbers is not { } measured || measured.Absorbers >= Absorption * measured.Floor - 0.05;
            sides[room] = new Side(room, kind, space.Volume / 1e9, space.Volume / Math.Max(space.Area, 1e-9), absorbent);
            if (!absorbent)
                found.Add((room, $"its absorbers - the surfaces of it given an absorption class - give {absorbers!.Value.Absorbers:0.0} m² of absorption - Health Technical Memorandum 08-01 (2.106, 2.110) asks of {A(kind.Name)} the equivalent of a Class C absorber over 80% of its floor, {Absorption * absorbers.Value.Floor:0.0} m², on top of what its plaster, concrete and glass give: an acoustic ceiling, its lowest layer's material of Class C or better in the Materials window, or a soft floor or wall panels where infection control allows - lacking it, Table 4 asks 3 dB more into it (2.63)"));
        }

        // Tables 3 and 4, 2.61, 2.66, 2.75, 2.83: the walls between rooms, each pair either side of a wall by itself.
        foreach (var wall in document.Walls)
        {
            if (document.GetWallType(wall) is not { } type || document.FindType<CurtainWallType>(wall.TypeId) is not null || type.Function == WallFunction.Exterior) continue;
            foreach (var (one, other, length) in WallRules.Pairs(document, wall, type))
                if (sides.TryGetValue(one, out var first) && sides.TryGetValue(other, out var second))
                    found.AddRange(Divides(document, wall, type, length, first, second));
        }

        // Through the floors: each room over another, the floor between them (Table 4, 2.61, 2.104).
        foreach (var (upper, lower, area, floor) in SchoolAcoustics.Stacked(document, sides.Keys.ToList()))
            found.AddRange(Through(document, floor, area, sides[upper], sides[lower]));

        // 2.84: confidential and private rooms' doors across a corridor.
        foreach (var side in sides.Values.Where(side => side.Kind.Name == "corridor"))
            found.AddRange(Opposite(document, side.Room, sides));

        return found;
    }
}
