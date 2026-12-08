using BIMDesigner.Core.Documents;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A healthcare building's circulation by Health Building Note 00-04, "Circulation and communication spaces" (Department of Health, 2013) -
/// which, where it asks more than Approved Document M or BS 8300, is meant to take their place in healthcare premises (2.2, Appendix 2), round
/// 201. For a hospital, hospice or infirmary, or a health centre, clinic or surgery, in England.
///
/// Its corridors (3.7, 3.9, Appendix 2): 1500 clear at their narrowest for general traffic; 2150 where beds and trolleys go - a corridor a ward,
/// a bedroom, a bay, a theatre, intensive, high dependency or coronary care or a recovery room opens off, or a lift for a trolley or a bed lands
/// on; a hospital street left to Firecode's 3000 (3.4). A door opening into a corridor recessed so that it does not stand into it, but a locked
/// switch cupboard's or service duct's - not a store's, nor an accessible toilet's (3.17, 3.18, Appendix 2).
///
/// Its doors: 450 beside a leading edge on the side it opens towards, 600 preferred, where Approved Document M asks 300 (8.7, Appendix 2); from
/// a corridor into a room beds go into, an effective clear width of 1550 with both leaves open, 1200 where the corridor is 2900 wide opposite it
/// (8.19), an automatic double sliding door's 1740 (8.48); a vision panel in each door across a corridor, or swinging both ways (8.56).
///
/// Its lobbies (4.5 to 4.9, Appendix 2): 1500 wide with single doors, 2020 with a pair of swing doors, 1500 with automatic sliding ones, 2150 on
/// a bed's way; doors in line 1570 apart clear of their swings, 4100 on a bed's way, unless both slide automatically - no length taken off for
/// space beside the leading edges, as Approved Document M allows.
///
/// Its stairs (5.13, 5.19, 7.5, 7.8, 7.11): goings 280 at least, 300 preferred; no spiral or helical stair; a round handrail 40 to 45 across, a
/// rectangular one 50 wide and 38 deep at most; 60 to 75 clear of the wall; in a children's healthcare building a second rail at 600.
///
/// Its lifts (6.9, 6.12, 6.16, 6.29, 6.30): a general traffic lift's car 1600 wide and 1400 deep, its doors 1100 clear and 2000 high; a lift for
/// trolleys - its car 1400 by 2400 or more - or beds, its doors 1370 clear and 2100 high.
///
/// Not done: passing spaces 10 to 20 m apart (3.6), 1800 by 2200 (Figure 6); 1800 to 2100 where traffic is heavy (3.8), 2960 where two beds pass
/// (3.10); bed turning spaces (3.11); handrails along corridors (3.29); a single door's 850 over Approved Document M's 800 (8.16) and leaf and a
/// half doors' larger leaves (8.19); stair landings as deep as the stair is wide (5.4) and 12 to 14 risers a flight (5.9, Appendix 2 - more than
/// Approved Document K's 12, left to it); hazard warning zones (5.7, 5.8); lifts' handrails, finishes and lighting (6.10, 6.22 to 6.28);
/// thresholds, door furniture, closers and kick plates (8.9 to 8.12, 8.22 to 8.33, 8.57); visual contrast throughout.
/// </summary>
public static class HealthCirculation
{
    /// <summary>A corridor's least clear width for general traffic (3.7) and for beds and trolleys (3.9), mm.</summary>
    public const double Corridor = 1500, BedCorridor = 2150;

    /// <summary>A door's space beside its leading edge on the side it opens towards (8.7), mm.</summary>
    public const double Latch = 450;

    /// <summary>
    /// A bed's door from a corridor, both leaves open: 1550 (8.19), 1200 where the corridor is 2900 wide opposite it, an automatic double sliding
    /// door's 1740 (8.48), mm.
    /// </summary>
    public const double BedDoor = 1550, NarrowBedDoor = 1200, WideCorridor = 2900, SlidingBedDoor = 1740;

    /// <summary>A lobby's least width with single doors (4.5), a pair of swing doors (4.6) and on a bed's way (4.8); its length clear of the doors' swings (4.9), mm.</summary>
    public const double LobbyWidth = 1500, LobbyPairWidth = 2020, LobbyBedWidth = 2150, LobbyLength = 1570, LobbyBedLength = 4100;

    /// <summary>A stair's least going (5.13), mm.</summary>
    public const double Going = 280;

    /// <summary>A general traffic lift's least car (6.9); a trolley lift's (6.12); their doors' clear width and height (6.29, 6.30), mm.</summary>
    public const double CarWidth = 1600, CarDepth = 1400, TrolleyWidth = 1400, TrolleyDepth = 2400, LiftDoor = 1100, LiftDoorHeight = 2000, BedLiftDoor = 1370, BedLiftDoorHeight = 2100;

    private const string Hbn = "Health Building Note 00-04";

    /// <summary>Whether the building is healthcare premises the note is for: a hospital, or a health centre, clinic or surgery, in England.</summary>
    public static bool Applies(BimDocument document) => (Hospitals.Is(document) || Hospitals.HealthCentre(document)) && Circulation.Applies(document);

    private static bool Named(Room room, params string[] words) => words.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>A room as it is called: its name and its number.</summary>
    private static string Label(Room room) => room.Number.Length > 0 ? $"{room.Name} {room.Number}" : room.Name;

    /// <summary>A room beds go into: in-patient accommodation, a very high dependency area, a recovery room.</summary>
    public static bool TakesBeds(Room room) =>
        Hospitals.InPatient(room) || Hospitals.VeryHighDependency(room) || !Hospitals.HazardRoom(room) && Hospitals.Department(room) is null && Named(room, "recovery");

    /// <summary>A lift for trolleys or beds: its car 1400 wide and 2400 deep at least (6.12, 6.16).</summary>
    public static bool BedLift(Lifts.Placed lift) => !lift.Platform && lift.Type.Width >= TrolleyWidth - 0.5 && lift.Type.Depth >= TrolleyDepth - 0.5;

    /// <summary>A children's healthcare building, which asks a second, lower handrail (7.11).</summary>
    internal static bool Children(BimDocument document) =>
        Toilets.WordsOf(document.ProjectInformation.BuildingType ?? string.Empty).Overlaps(new[] { "children", "children's", "childrens", "child", "paediatric", "pediatric", "paediatrics" });

    /// <summary>A corridor's doors that beds go through: into a room beds go into, or a bed lift's landing door - each with what it leads to; none, no beds.</summary>
    private static string? Beds(BimDocument document, IEnumerable<(Door Door, Room? Other)> doors)
    {
        foreach (var (door, other) in doors)
        {
            if (other is not null && TakesBeds(other)) return $"the {Label(other)} opening off it";
            if (Lifts.Of(document).FirstOrDefault(lift => BedLift(lift) && lift.Landings.Any(landing => landing.Door == door)) is { } bedLift)
                return $"a lift {bedLift.Type.Width:0} by {bedLift.Type.Depth:0} for beds and trolleys landing on it";
        }

        return null;
    }

    /// <summary>Whether a room is on a bed's way: one beds go into, a corridor they go along, a bed lift's landing.</summary>
    public static bool BedWay(BimDocument document, Room room) =>
        TakesBeds(room) || Circulation.DoorsOf(document, room) is { } doors && Beds(document, doors) is not null;

    // --- Corridors (3.4, 3.7, 3.9) ---------------------------------------------------------------

    /// <summary>What a corridor of healthcare premises falls short of: 1500 clear, 2150 where beds go; a hospital street is Firecode's.</summary>
    internal static IEnumerable<string> CorridorWanting(BimDocument document, Room room, Circulation.Measured measured, IEnumerable<(Door Door, Room? Other)> doors)
    {
        if (!Applies(document) || Hospitals.Street(room)) yield break;
        if (Beds(document, doors) is { } beds)
        {
            if (measured.Width < BedCorridor - 0.5)
                yield return $"{measured.Width:0} clear at its narrowest, with {beds} - {Hbn} (3.9) recommends {BedCorridor:0} clear for beds and trolleys, with passing spaces; 2960 where two beds pass regularly (3.10)";
        }
        else if (measured.Width < Corridor - 0.5)
            yield return $"{measured.Width:0} clear at its narrowest - {Hbn} (3.7, Appendix 2) recommends {Corridor:0} unobstructed in healthcare premises, for their many wheelchair and semi-ambulant users, with passing spaces; 1800 to 2100 where traffic is heavier (3.8)";
    }

    // --- Doors (8.7, 8.19, 8.48, 8.56) -----------------------------------------------------------

    /// <summary>
    /// What a door of healthcare premises falls short of: from a corridor into a room beds go into, its effective clear width with both leaves
    /// open (8.19, 8.48); across a corridor, or swinging both ways, a vision panel (8.56).
    /// </summary>
    public static IEnumerable<(string Said, string Rule)> Problems(BimDocument document, Door door, DoorType type)
    {
        if (!Applies(document) || Lifts.IsLanding(document, door)) yield break;
        var (swing, other) = Doors.RoomsBeside(document, door);
        bool Corridorish(Room? room) =>
            room is not null && (Hospitals.Street(room) || room.GetBoundary(document) is { IsEnclosed: true } boundary && boundary.Polygon.Count >= 3 && Circulation.IsCorridor(room, boundary.Polygon));

        // A bed's door: from a corridor into a room beds go into.
        foreach (var (room, corridor) in new[] { (swing, other), (other, swing) })
        {
            if (room is null || !TakesBeds(room) || !Corridorish(corridor)) continue;
            var clear = Doors.EscapeWidth(type);
            var sliding = type.Operation == DoorOperation.Sliding && type.Automatic && type.LeafCount >= 2;
            var across = Circulation.AcrossFrom(document, door, type, corridor!);
            var asked = sliding ? SlidingBedDoor : across >= WideCorridor - 0.5 ? NarrowBedDoor : BedDoor;
            if (clear < asked - 0.5)
                yield return ($"it gives {clear:0} clear{(type.LeafCount >= 2 || type.Operation == DoorOperation.DoubleSwing ? " with both leaves open" : string.Empty)}, into the {Label(room)} off the {Label(corridor!)}{(across is { } wide ? $", {wide:0} wide opposite it" : string.Empty)}.",
                    sliding
                        ? $"{Hbn} (8.48) recommends an automatic double sliding door {SlidingBedDoor:0} clear for beds and trolleys."
                        : $"{Hbn} (8.19) recommends {BedDoor:0} effective clear width, both leaves open, for a bed turning into a room from a corridor with four attendants - a 1700 or 1800 doorset; 1370, or 1200 with two attendants, where the door is recessed and the corridor 2900 wide opposite it.");
            break;
        }

        // A vision panel: across a corridor, or swinging both ways.
        if (type.Operation is not (DoorOperation.Swing or DoorOperation.DoubleSwing) || EscapeRoutes.VisionPanel(type)) yield break;
        bool Circulating(Room? room) => room is not null && (Corridorish(room) || Circulation.IsLobby(room) || FireSeparation.Circulation(room));
        if (Corridorish(swing) && Circulating(other) || Corridorish(other) && Circulating(swing))
            yield return ($"it divides the {Label(swing!)} from the {Label(other!)} with no vision panel.",
                $"{Hbn} (8.56) recommends a glazed portion in every door in a corridor on a circulation route, and any swinging both ways, to see others coming the other way.");
        else if (type.Operation == DoorOperation.DoubleSwing)
            yield return ("it swings both ways, with no vision panel.",
                $"{Hbn} (8.56) recommends a glazed portion in every door that swings both ways, to see others coming the other way.");
    }

    /// <summary>The rule a door's leading edge too near the wall falls short of in healthcare premises (8.7, Appendix 2).</summary>
    internal static string LatchRule(bool external) =>
        $"{Hbn} (8.7, Appendix 2) recommends {Latch:0} clear beside a door's leading edge on the side it opens towards, 600 preferred, in healthcare premises - Approved Document M Volume 2 ({(external ? "2.17b" : "3.10c")}, Diagram 9) asks 300 - unless it opens by power.";

    /// <summary>The rule a door standing into a corridor falls short of in healthcare premises (3.17, 3.18, Appendix 2).</summary>
    internal const string IntoCorridorRule =
        Hbn + " (3.17, 3.18, Appendix 2) recommends no door that opens into a corridor of healthcare premises standing into it when fully open - recessed, but a locked switch cupboard's or service duct's - where Approved Document M Volume 2 (3.14g, h) lets a small store's, or an accessible toilet's into a corridor 1800 wide.";

    /// <summary>A minor utility a door may open into a corridor from in healthcare premises: a locked switch cupboard or service duct (3.18).</summary>
    internal static bool Service(Room room) => Named(room, "cupboard", "duct", "riser", "meter", "switch");

    // --- Lobbies (4.5 to 4.10) -------------------------------------------------------------------

    /// <summary>
    /// What a lobby of healthcare premises falls short of: its width by its doors and whether beds go through it; with its doors in line, swinging,
    /// its length clear of their swings - 1570, 4100 on a bed's way.
    /// </summary>
    internal static IEnumerable<string> LobbyWanting(BimDocument document, Room room, IReadOnlyList<(DoorType Type, Room? Other, double Projects)> doors, double width, double? length)
    {
        if (!Applies(document)) yield break;
        var beds = doors.Any(each => each.Other is not null && BedWay(document, each.Other));
        var pairs = doors.Any(each => each.Type.LeafCount >= 2 || each.Type.Operation == DoorOperation.DoubleSwing);
        var sliding = doors.All(each => each.Type.Operation == DoorOperation.Sliding && each.Type.Automatic);
        var (asked, why) = beds ? (LobbyBedWidth, "on a bed's way (4.8)") : pairs && !sliding ? (LobbyPairWidth, "with a pair of swing doors - a 1900 doorset and a 60 nib each side (4.6)")
            : (LobbyWidth, sliding ? "with automatic sliding doors (4.7)" : "with single doors (4.5)");
        if (width < asked - 0.5) yield return $"{width:0} wide - {Hbn} recommends {asked:0} {why}";

        if (length is not { } between || sliding) yield break;
        var swings = doors.Sum(each => each.Projects);
        var clear = beds ? LobbyBedLength : LobbyLength;
        if (between < swings + clear - 0.5)
            yield return $"{between:0} long between its doors - {Hbn} (4.9, Appendix 2) recommends {clear:0} clear of the furthest any door swings into it{(beds ? " for beds and trolleys" : string.Empty)}, {swings + clear:0} here, no length taken off for space beside the leading edges";
    }

    // --- Stairs (5.13, 5.19, 7.5, 7.8, 7.11) -----------------------------------------------------

    /// <summary>What a stair of healthcare premises falls short of, its goings measured as its rules measure them.</summary>
    internal static IEnumerable<string> StairWanting(BimDocument document, Stair stair, StairType type, StairLayout layout, IEnumerable<(double Going, string Where)> goings, bool onWall)
    {
        if (!Applies(document)) yield break;
        if (layout.Shape is StairShape.Spiral or StairShape.Curved)
            yield return $"It is {(layout.Shape == StairShape.Spiral ? "a spiral" : "a curved, helical")} stair: {Hbn} (5.19) recommends against helical and spiral stairs in healthcare premises, their treads often too narrow.";
        else
            foreach (var (going, where) in goings)
                if (going < Going - 0.5)
                {
                    yield return $"{(where == "" ? $"Each going is {going:0}" : $"Its going {where} is {going:0}")}: {Hbn} (5.13, Appendix 2) recommends {Going:0} at least in healthcare buildings, 300 preferred.";
                    break;
                }

        if (stair.Railings == StairRailings.None) yield break;
        if (type.HandrailProfile == HandrailProfile.Round && (type.HandrailWidth < 40 - 0.5 || type.HandrailWidth > 45 + 0.5))
            yield return $"Its handrail is {type.HandrailWidth:0} across: {Hbn} (7.5, Appendix 2) recommends 40 to 45 for a round one in healthcare premises.";
        else if (type.HandrailProfile != HandrailProfile.Round && (type.HandrailWidth > 50 + 0.5 || type.HandrailDepth > 38 + 0.5))
            yield return $"Its handrail is {type.HandrailWidth:0} by {type.HandrailDepth:0}: {Hbn} (7.5, 7.6, Appendix 2) recommends a round one, 40 to 45 across, or an oval one 50 wide and 38 deep - no large square or rectangular section.";
        if (onWall && (type.WallClearance < 60 - 0.5 || type.WallClearance > 75 + 0.5))
            yield return $"Its handrail is {type.WallClearance:0} off the wall: {Hbn} (7.8, Appendix 2) recommends 60 to 75 in healthcare premises, to rest a forearm on it.";
        if (Children(document) && !type.LowerRail)
            yield return $"It has no second handrail at 600: {Hbn} (7.11) recommends one on stairs and landings in children's healthcare facilities.";
    }

    // --- Lifts (6.9, 6.12, 6.16, 6.29, 6.30) -----------------------------------------------------

    /// <summary>What a lift of healthcare premises falls short of: a general traffic lift's car and doors, or a trolley or bed lift's doors.</summary>
    internal static IEnumerable<(string Said, string Rule)> LiftProblems(BimDocument document, Lifts.Placed lift)
    {
        if (!Applies(document) || lift.Platform) yield break;
        var beds = BedLift(lift);
        if (!beds && (lift.Type.Width < CarWidth - 0.5 || lift.Type.Depth < CarDepth - 0.5))
            yield return ($"its car is {lift.Type.Width:0} wide and {lift.Type.Depth:0} deep.",
                $"{Hbn} (6.9, Appendix 2) recommends a general traffic lift's car {CarWidth:0} wide and {CarDepth:0} deep at least in healthcare premises, for more than one attendant with a wheelchair user - 2000 by 1400 for any wheelchair (6.11); a trolley lift's 1400 by 2400 (6.12), a bed lift's 1800 by 2700 (6.16).");

        var (wide, high) = beds ? (BedLiftDoor, BedLiftDoorHeight) : (LiftDoor, LiftDoorHeight);
        foreach (var (door, level) in lift.Landings)
        {
            if (document.FindType<DoorType>(door.TypeId) is not { } doorType) continue;
            var (clear, clearHigh) = (Doors.ClearWidth(doorType), doorType.Height - Doors.Frame);
            if (clear < wide - 0.5 || clearHigh < high - 0.5)
                yield return ($"its landing door on the {level.Name} gives {clear:0} clear and {clearHigh:0} high.",
                    beds
                        ? $"{Hbn} (6.30) recommends a trolley or bed lift's doors {BedLiftDoor:0} clear and {BedLiftDoorHeight:0} high at least."
                        : $"{Hbn} (6.29) recommends a general traffic lift's doors {LiftDoor:0} clear and {LiftDoorHeight:0} high.");
        }
    }
}
