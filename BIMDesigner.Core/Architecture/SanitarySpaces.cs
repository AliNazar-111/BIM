using System.Text.RegularExpressions;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// Healthcare premises' sanitary spaces by Health Building Note 00-02 (2016), beyond Approved Documents M and T: an independent wheelchair WC
/// 2300 long (5.60), its toilet 1400 clear to the open side of its centreline (2.53, 4.77, 5.65); an assisted WC, shower room or bathroom's
/// toilet peninsular, 1150 at least from its centreline to the nearest obstruction on one side - the bath's or basin's - for a mobile hoist, as the room layouts have it (2.22, 4.13, 5.15, Figures 8, 38, 79),
/// with a wheelchair wash-hand basin, not a hand-rinse basin (2.18, 4.9, 5.12); an assisted bath of variable height (2.18, 2.19) in the
/// middle of the room, 1100 along one side for a hoist and 800 along the other for staff (2.20, Figure 9); a semi-ambulant WC 900 wide
/// (5.52); nappy changing apart from the WCs (3.38), a nappy changing room with its table and basin (3.36); a level wet-floor shower, no
/// tray, in patient areas (4.3, 4.87), and a patients' shower room with a WC (4.64); staff changing separate for men and women (3.3), with an
/// individual changing room (3.11) and 1.1 m² a full-height locker up to 30, 0.75 above (3.14).
/// </summary>
public static partial class SanitarySpaces
{
    private const string Hbn = "Health Building Note 00-02";

    /// <summary>An independent wheelchair WC's least length (5.60) and the clear space to the open side of its toilet's centreline (5.65), mm.</summary>
    public const double WheelchairLength = 2300, OpenSide = 1400;

    /// <summary>An assisted toilet's least clear space from its centreline to the nearest obstruction on one side, for a mobile hoist (2.22, 4.45, 5.15; Figures 8, 38, 79), mm.</summary>
    public const double Hoist = 1150;

    /// <summary>An assisted bath's clear space along its sides: one for a hoist transfer, the other for staff to assist bathing (Figure 9), mm.</summary>
    public const double BathHoist = 1100, BathAssist = 800;

    /// <summary>A semi-ambulant WC's least clear width (5.52), mm.</summary>
    public const double SemiAmbulantWidth = 900;

    /// <summary>A staff changing area's floor a full-height locker, m², where its changing is in the open space between them: up to 30 lockers, and more (3.14a).</summary>
    public const double Locker = 1.1, LockerMany = 0.75;

    /// <summary>The largest an individual changing room is taken to be, m².</summary>
    private const double Individual = 6;

    public static bool Applies(BimDocument document) => HealthCirculation.Applies(document);

    private static bool Has(string name, params string[] some) => some.Any(word => name.Contains(word, StringComparison.OrdinalIgnoreCase));

    private static bool Named(Room room, params string[] some) => HealthNames.Named(room, some);

    /// <summary>An assisted WC, shower room or bathroom, by its name: one where staff help a patient, with a mobile hoist.</summary>
    public static bool Assisted(Room room) => Named(room, "assisted");

    /// <summary>A shower standing on a tray, not a level wet-floor shower: a tray of its own, not named level access, wet room or electric (a unit on the wall).</summary>
    public static bool Tray(ComponentType type) =>
        type.Form == ComponentForm.Shower && ComponentModel.ShowerTray(type) > 20 && !Has(type.Name, "level", "wet room", "wet floor", "electric");

    /// <summary>A nappy or baby changing table or unit, by its name.</summary>
    public static bool ChangingTable(ComponentType type) => Has(type.Name, "nappy", "baby chang", "changing unit", "changing table");

    /// <summary>A variable- or adjustable-height bath, by its name, as an assisted bathroom asks (2.18, 2.19).</summary>
    public static bool Adjustable(ComponentType type) => type.Form == ComponentForm.Bath && Has(type.Name, "variable", "adjustable", "assisted");

    /// <summary>The full-height lockers a piece is, by its name: "Bank of 4" four, whatever its tiers; else one.</summary>
    public static int Lockers(ComponentType type) =>
        type.Form != ComponentForm.Locker ? 0 : BankOf().Match(type.Name) is { Success: true } match ? int.Parse(match.Groups[1].Value) : 1;

    [GeneratedRegex(@"bank of (\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex BankOf();

    /// <summary>What stands on the floor of a sanitary room as a hoist or wheelchair meets it: its fittings, and a shower's enclosure.</summary>
    private static bool Obstructs(ComponentType type) =>
        type.Form is ComponentForm.Basin or ComponentForm.Bath or ComponentForm.Sink or ComponentForm.Toilet or ComponentForm.WallHungToilet or ComponentForm.Urinal
        || type.Form == ComponentForm.Shower && type.Height > 100;

    /// <summary>How far from a point, one way, the room's wall or the nearest other fitting is, mm.</summary>
    private static double Clear(Toilets.Fitted room, Component self, Point2D from, Vector2D way) =>
        new[] { Toilets.Ray(room.Outline, from, way) }
            .Concat(room.Pieces.Where(each => each.Piece != self && Obstructs(each.Type)).Select(each => Toilets.Ray(ComponentModel.Footprint(each.Type, ComponentModel.FrameOf(each.Piece, 0)), from, way)))
            .OfType<double>().DefaultIfEmpty(double.MaxValue).Min();

    /// <summary>A piece's own sideways way in plan: its frame's x.</summary>
    private static Vector2D Sideways(Component piece)
    {
        var frame = ComponentModel.FrameOf(piece, 0);
        return (frame.Plan(1, 0) - frame.Plan(0, 0)).NormalisedOrDefault(Vector2D.UnitX);
    }

    /// <summary>What a healthcare building's sanitary spaces fall short of, as Health Building Note 00-02 asks - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return [];
        var found = new List<(Room, string)>();
        var plan = Toilets.Plan(document);
        var rooms = plan.Values.OrderBy(each => document.FindLevel(each.Room.LevelId)?.Elevation ?? 0).ThenBy(each => each.Room.Number, NaturalOrder.Instance)
            .ThenBy(each => each.Room.Name, StringComparer.Ordinal).ToList();

        foreach (var room in rooms)
        {
            var wc = room.Pieces.FirstOrDefault(each => Bathrooms.IsWc(each.Type));
            var assisted = Assisted(room.Room) && room.Wcs + room.Showers + room.Baths > 0;
            var kind = room.Baths > 0 ? "bathroom" : room.Showers > 0 ? "shower room" : "WC";
            var staff = Schools.Staff(room.Room) || Named(room.Room, "on-call", "on call");

            if (assisted)
            {
                // An assisted toilet: 1150 at least from its centreline to the nearest obstruction on one side - the bath's or the basin's - for a
                // mobile hoist, as the room layouts have it (2.22, 4.13, 5.15; Figures 8, 38, 79). The ergonomic drawings' 1400 either side
                // (Figures 10, 40, 80) is what is better than BS 8300, not the least asked.
                if (wc.Piece is { } pan)
                {
                    var side = Sideways(pan);
                    var (one, other) = (Clear(room, pan, pan.Location, side), Clear(room, pan, pan.Location, -side));
                    var wide = Math.Max(one, other);
                    if (wide < Hoist - 0.5)
                        found.Add((room.Room, $"its WC's centreline is {Math.Min(one, other):0} and {wide:0} from the nearest wall or fitting either side - {Hbn} ({(kind == "bathroom" ? "2.22, Figure 8" : kind == "shower room" ? "4.12, 4.13, Figure 38" : "5.14, 5.15, Figure 79")}) asks an assisted {kind}'s toilet {Hoist:0} clear at least on one side of its centreline - the {(kind == "bathroom" ? "bath" : "basin")} side - for a mobile hoist and staff assisting (its ergonomic drawing shows 1400 either side)"));
                }

                // A wheelchair wash-hand basin, not a hand-rinse basin by the toilet (5.12).
                var basins = room.Pieces.Where(each => each.Type.Form == ComponentForm.Basin).ToList();
                if (basins.All(each => Has(each.Type.Name, "rinse")))
                    found.Add((room.Room, $"it has {(basins.Count == 0 ? "no wash-hand basin" : "only a hand-rinse basin")} - {Hbn} ({(kind == "bathroom" ? "2.18" : kind == "shower room" ? "4.9" : "5.12")}) asks a wheelchair wash-hand basin in an assisted {kind}; a hand-rinse basin by the toilet would be in the way of those assisting (5.12)"));

                // An adjustable-height bath in the middle of the room: 1100 along one side for a hoist, 800 along the other for staff (2.18 to 2.20, Figure 9).
                foreach (var (bath, type) in room.Pieces.Where(each => each.Type.Form == ComponentForm.Bath))
                {
                    if (!Adjustable(type))
                        found.Add((room.Room, $"its bath is not one of adjustable height - {Hbn} (2.18, 2.19) asks an assisted bathroom a variable-height bath, 800 wide and 2400 long as laid out"));
                    var across = type.Width >= type.Depth ? Sideways(bath).PerpendicularLeft() : Sideways(bath);
                    var half = Math.Min(type.Width, type.Depth) / 2;
                    var sides = new[] { Clear(room, bath, bath.Location, across), Clear(room, bath, bath.Location, -across) }.Select(each => each - half).OrderByDescending(each => each).ToArray();
                    if (sides[0] < BathHoist - 0.5 || sides[1] < BathAssist - 0.5)
                        found.Add((room.Room, $"its bath has {sides[0]:0} and {sides[1]:0} clear along its sides - {Hbn} (2.20, Figure 9) asks an assisted bath in the middle of the room: {BathHoist:0} along one side for a hoist transfer, {BathAssist:0} along the other for staff to assist"));
                }
            }
            else if (room.Accessible && wc.Piece is { } pan && !Toilets.EnSuite(plan, room) && !Named(room.Room, "changing places"))
            {
                // An independent wheelchair WC 2300 long (5.60); its toilet 1400 clear to the open side of its centreline (2.53, 4.77, 5.65).
                var (_, length) = Toilets.Size(room.Outline);
                if (kind == "WC" && length < WheelchairLength - 0.5)
                    found.Add((room.Room, $"it is {length:0} long - {Hbn} (5.60) asks an independent wheelchair WC {WheelchairLength:0} long, for 1600 clear in front of a 700 pan - 100 more than Approved Document M's 2200"));
                var side = Sideways(pan);
                var open = new[] { Toilets.Ray(room.Outline, pan.Location, side), Toilets.Ray(room.Outline, pan.Location, -side) }.OfType<double>().DefaultIfEmpty(0).Max();
                if (open < OpenSide - 0.5)
                    found.Add((room.Room, $"its WC's centreline is {open:0} from the wall on its open side - {Hbn} ({(kind == "bathroom" ? "2.53" : kind == "shower room" ? "4.77" : "5.65")}) asks {OpenSide:0} clear there for independent wheelchair transfer, room for nine wheelchair users in ten - Approved Document M's 1000 serves six in ten"));
            }
            else if (kind == "WC" && room.Wcs == 1 && !room.Accessible && (Named(room.Room, "semi-ambulant", "semi ambulant") || Named(room.Room, "patient") && !Named(room.Room, "assisted")))
            {
                // A semi-ambulant WC - a patients' - 900 wide (5.52).
                var (width, _) = Toilets.Size(room.Outline);
                if (width < SemiAmbulantWidth - 0.5)
                    found.Add((room.Room, $"it is {width:0} wide - {Hbn} (5.52) asks a semi-ambulant WC {SemiAmbulantWidth:0} clear at least, 1000 preferred for walking aids"));
            }

            // Nappy changing apart from the WCs (3.38); a nappy changing room's table and basin (3.36).
            var nappy = Named(room.Room, "nappy", "baby change", "baby changing");
            if (room.Wcs > 0 && (nappy || room.Pieces.Any(each => ChangingTable(each.Type))))
                found.Add((room.Room, $"it has nappy changing in a WC - {Hbn} (3.38) asks nappy changing apart from the WCs in healthcare premises, not Approved Document M's fold-down table in a WC (5.14d): a nappy changing room of its own"));
            else if (nappy)
            {
                var missing = new List<string>();
                if (!room.Pieces.Any(each => ChangingTable(each.Type))) missing.Add("changing table");
                if (room.Basins == 0) missing.Add("wash-hand basin");
                if (missing.Count > 0)
                    found.Add((room.Room, $"it has no {string.Join(" or ", missing)} - {Hbn} (3.36) asks a nappy changing room a changing table, a seat, a wash-hand basin with sensor-operated taps and a bin for soiled nappies"));
            }

            // A level wet-floor shower in patient areas (4.3, 4.87); a patients' shower room with a WC (4.64).
            if (!staff && !room.Changing)
            {
                if (room.Pieces.Any(each => Tray(each.Type)))
                    found.Add((room.Room, $"its shower stands on a tray - {Hbn} (4.3, 4.87) asks a level wet-floor shower in patient areas, a tray being a tripping hazard; trays only in staff and visitors' ambulant shower rooms"));
                // An en-suite's is said of the bedroom it serves (Health Building Note 04-01, 5.6), not twice.
                if (room.Showers > 0 && room.Wcs == 0 && room.Baths == 0 && !Named(room.Room, "decontamination", "decon", "en-suite", "ensuite", "en suite"))
                    found.Add((room.Room, $"it has a shower and no WC - {Hbn} (4.64) asks a shower room a toilet as well, for patients' privacy and dignity; one without only in staff areas"));
            }
        }

        // Staff changing: 1.1 m² a full-height locker, 0.75 above 30 (3.14); separate for men and women (3.3); an individual changing room (3.11).
        bool Small(Toilets.Fitted room) => room.Changing && room.Pieces.All(each => each.Type.Form != ComponentForm.Locker)
                                           && (Named(room.Room, "individual", "cubicle", "single") || Polygon2D.Area(room.Outline) / 1e6 < Individual);
        var changing = rooms.Where(room => room.Changing && !Small(room) && room.Wcs == 0
                                           && (Schools.Staff(room.Room) || Named(room.Room, "locker") || room.Pieces.Any(each => each.Type.Form == ComponentForm.Locker))).ToList();
        foreach (var room in changing)
        {
            var lockers = room.Pieces.Sum(each => Lockers(each.Type));
            if (lockers == 0) continue;
            var rate = lockers <= 30 ? Locker : LockerMany;
            var area = Polygon2D.Area(room.Outline) / 1e6;
            if (area < rate * lockers - 0.05)
                found.Add((room.Room, $"it is {area:0.0} m² for {lockers} lockers - {Hbn} (3.14) asks {rate:0.00} m² a full-height locker {(lockers <= 30 ? "up to 30" : "above 30")}, changing in the space between them: {rate * lockers:0.0} m²"));
        }

        if (changing.Count > 0)
        {
            var first = changing[0].Room;
            var (men, women) = (changing.Any(room => room.Sex == Toilets.Sex.Male), changing.Any(room => room.Sex == Toilets.Sex.Female));
            if (!men || !women)
                found.Add((first, $"{(men || women ? $"there is staff changing for {(men ? "men" : "women")} and none for {(men ? "women" : "men")}" : "its staff changing is for men and women alike")} - {Hbn} (3.3) asks separate changing facilities for male and female staff"));
            if (!rooms.Any(Small))
                found.Add((first, $"there is no individual changing room - {Hbn} (3.11, 3.13) asks one at least, besides the open changing between the lockers"));
        }

        return found;
    }
}
