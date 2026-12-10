using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A healthcare building's sanitary assemblies by Health Building Note 00-10 Part C (2013). No one height suits both a wheelchair user and a
/// standing one (2.53), so a basin's rim is 780 to 800 mm high for ambulant and semi-ambulant users, or 680 to 700 mm for wheelchair and seated
/// users (2.54); an assisted space has a wheelchair basin or an adjustable-height one (2.55). An ambulant basin projects 250 mm at least beyond
/// any fitting above it, up to 1800 mm, for tall users bending over it (2.56, 2.59), and its fittings lie within a 750 mm zone centred on it
/// (2.57). A WC is a hospital pattern one, back-to-wall or wall-hung with its cistern concealed, flushing 6 litres at most and a smaller flush
/// two-thirds of that at most (2.65); its pan 520 to 550 mm long, or 700 mm for wheelchair and assisted use (2.63); its seat 475 to 480 mm high
/// for adults (2.64). A bath for unassisted use is 700 to 800 mm wide and 1700 mm long (2.72, 2.73); every shower has a concealed thermostatic
/// mixing valve, so no electric shower (2.80). An accessible WC's basin, pan and seat are left to Approved Document M, whose 720 to 740 mm rim
/// is set for both (2.51, 2.52), and an adjustable-height basin is set for each patient (2.61, 2.62).
/// </summary>
public static class SanitaryAssemblies
{
    private const string Hbn = "Health Building Note 00-10 Part C";

    /// <summary>An ambulant basin's rim, and a wheelchair basin's, mm (2.54).</summary>
    public const double AmbulantLow = 780, AmbulantHigh = 800, WheelchairLow = 680, WheelchairHigh = 700;

    /// <summary>How far an ambulant basin projects beyond a fitting above it, at the least, and how high that zone goes, mm (2.56, 2.59).</summary>
    public const double Projects = 250, TallUser = 1800;

    /// <summary>The zone, centred on an ambulant basin, its fittings lie in, mm (2.57).</summary>
    public const double ReachZone = 750;

    /// <summary>A WC's pan for ambulant and semi-ambulant use, and for wheelchair and assisted use; its seat for adults, mm (2.63, 2.64).</summary>
    public const double PanShort = 520, PanLong = 550, PanAssisted = 700, SeatLow = 475, SeatHigh = 480;

    /// <summary>A WC's full flush at most, litres (2.65).</summary>
    public const double MostFlush = 6;

    /// <summary>A bath for unassisted use: its width and length at the least, mm (2.72, 2.73).</summary>
    public const double BathWidth = 700, BathLength = 1700;

    public static bool Applies(BimDocument document) => HealthCirculation.Applies(document);

    private static bool Has(string text, params string[] some) => some.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>An adjustable-height (two-height) basin, by its name (2.60, 2.61).</summary>
    public static bool Adjustable(ComponentType type) => Has(type.Name, "adjustable", "variable", "two-height", "two height", "rise and fall", "rise & fall");

    /// <summary>A rim at an ambulant basin's height (2.54).</summary>
    public static bool Ambulant(double rim) => rim >= AmbulantLow - 0.5 && rim <= AmbulantHigh + 0.5;

    /// <summary>A rim at a wheelchair basin's height (2.54).</summary>
    public static bool Wheelchair(double rim) => rim >= WheelchairLow - 0.5 && rim <= WheelchairHigh + 0.5;

    /// <summary>A basin's rim height above its storey's floor, mm: its underside's, and the basin's own height.</summary>
    public static double Rim(BimDocument document, Component piece, ComponentType type) => Toilets.Above(document, piece, type) + type.Height;

    /// <summary>A WC whose cistern and services are concealed, as a hospital pattern one is: wall-hung, or a back-to-wall pan (2.65).</summary>
    public static bool HospitalPattern(ComponentType type) =>
        type.Form == ComponentForm.WallHungToilet || Has(type.Name, "back to wall", "back-to-wall", "btw", "hospital pattern", "concealed");

    /// <summary>A dispenser a basin's user reaches for: soap, paper towels, hand rub (2.57, Figure 9).</summary>
    public static bool Dispenser(ComponentType type) => Has(type.Name, "dispenser", "soap", "hand rub", "handrub");

    /// <summary>A room for children, whose WCs are not an adult's height (2.64).</summary>
    private static bool Children(Room room) => HealthNames.Has(room.Name, "child", "paediatric", "pediatric", "nursery", "school", "infant");

    /// <summary>What a healthcare building's sanitary assemblies fall short of, as Health Building Note 00-10 Part C asks - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return [];
        var found = new List<(Room, string)>();
        var plan = Toilets.Plan(document);
        var outlines = document.All<Room>().Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3).ToDictionary(entry => entry.Room, entry => (IReadOnlyList<Point2D>)entry.Boundary.Polygon);
        var ordered = outlines.Keys.OrderBy(room => document.FindLevel(room.LevelId)?.Elevation ?? 0).ThenBy(room => room.Number, NaturalOrder.Instance)
            .ThenBy(room => room.Name, StringComparer.Ordinal).ToList();
        var pieces = document.All<Component>().Select(piece => (Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId)))
            .Where(entry => entry.Type is not null).Select(entry => (entry.Piece, Type: entry.Type!)).ToList();
        bool In(Room room, Component piece, ComponentType type) =>
            RoomsOf.Holds(document, room, outlines[room], piece)
            || type.IsHosted && piece.LevelId == room.LevelId
            && new[] { new Vector2D(60, 0), new Vector2D(-60, 0), new Vector2D(0, 60), new Vector2D(0, -60) }.Any(nudge => Polygon2D.Contains(outlines[room], piece.Location + nudge));

        foreach (var room in ordered)
        {
            var said = new List<string>();
            void Say(string text) { if (!said.Contains(text)) said.Add(text); }
            var here = pieces.Where(entry => In(room, entry.Piece, entry.Type)).ToList();
            // An accessible WC, or an accessible bedroom's en-suite: Approved Document M's basin, pan and seat (2.51, 2.52).
            var accessible = plan.TryGetValue(room, out var fitted)
                && (fitted.Accessible || Toilets.EnSuite(plan, fitted) && fitted.Doors.Any(door => door.Other is { } owner && plan.TryGetValue(owner, out var bedroom) && bedroom.Accessible));
            var assisted = SanitarySpaces.Assisted(room);

            // WCs: hospital pattern, their flush, their pans' lengths and their seats' heights.
            foreach (var (piece, type) in here.Where(entry => entry.Type.Form is ComponentForm.Toilet or ComponentForm.WallHungToilet).DistinctBy(entry => (entry.Type, Math.Round(Toilets.Above(document, entry.Piece, entry.Type)))))
            {
                if (!HospitalPattern(type))
                    Say($"its WC, {type.Name}, is close-coupled, its cistern on show - {Hbn} (2.65) asks hospital pattern WCs, rimless wash-down pans back-to-wall or wall-hung, "
                        + "their cisterns and services concealed");
                if (type.FlushVolume > MostFlush + 1e-9)
                    Say($"its WC, {type.Name}, flushes {type.FlushVolume:0.#} litres - {Hbn} (2.65) asks no more than {MostFlush:0} litres full flush");
                if (type.FlushVolume > 0 && type.PartFlushVolume > type.FlushVolume * 2 / 3 + 1e-9)
                    Say($"its WC's smaller flush, {type.PartFlushVolume:0.#} litres, is more than two-thirds of its full {type.FlushVolume:0.#} - {Hbn} (2.65) asks a dual flush's smaller "
                        + "volume two-thirds of the full one at most");
                if (accessible) continue;
                if (HospitalPattern(type))
                {
                    var pan = type.Depth;
                    if (assisted && pan < PanAssisted - 0.5)
                        Say($"its WC, {type.Name}, has a pan {pan:0} mm long - {Hbn} (2.63) recommends {PanAssisted:0} mm for wheelchair and assisted use");
                    else if (!assisted && (pan < PanShort - 0.5 || pan > PanLong + 0.5))
                        Say($"its WC, {type.Name}, has a pan {pan:0} mm long - {Hbn} (2.63) recommends {PanShort:0} to {PanLong:0} mm for ambulant and semi-ambulant use, "
                            + $"{PanAssisted:0} mm for wheelchair and assisted use");
                }

                var seat = Math.Round(Toilets.Above(document, piece, type) + ComponentModel.SeatOf(type));
                if (!Children(room) && (seat < SeatLow - 0.5 || seat > SeatHigh + 0.5))
                    Say($"its WC, {type.Name}, has its seat {seat:0} mm high - {Hbn} (2.64) recommends a single toilet height of {SeatLow:0} to {SeatHigh:0} mm for adult users");
            }

            // Basins: their rims; an ambulant one's projection beyond fittings above it, and its dispensers within reach.
            var basins = here.Where(entry => entry.Type.Form == ComponentForm.Basin).ToList();
            foreach (var (piece, type) in basins)
            {
                if (accessible || Adjustable(type)) continue;
                var rim = Math.Round(Rim(document, piece, type));
                if (assisted && !Wheelchair(rim))
                    Say($"its basin, {type.Name}, has its rim {rim:0} mm high and is not adjustable - {Hbn} (2.55) asks an assisted space a wheelchair "
                        + $"basin, its rim {WheelchairLow:0} to {WheelchairHigh:0} mm high (2.54), or an adjustable-height one");
                else if (!assisted && !Ambulant(rim) && !Wheelchair(rim))
                    Say($"its basin, {type.Name}, has its rim {rim:0} mm high - {Hbn} (2.54) asks {AmbulantLow:0} to {AmbulantHigh:0} mm for ambulant and "
                        + $"semi-ambulant users, or {WheelchairLow:0} to {WheelchairHigh:0} mm for wheelchair and seated users");
                if (assisted || Wheelchair(rim)) continue;

                // The basin's own frame: across it, and forward from its back - the wall it is fixed to.
                var frame = ComponentModel.FrameOf(piece, 0);
                (double Across, double Forward) Local(Point2D point) => ((point - frame.Centre).Dot(frame.Across) * (frame.Mirrored ? -1 : 1), (point - frame.Centre).Dot(frame.Facing) + type.Depth / 2);
                foreach (var (other, otherType) in here.Where(entry => entry.Piece != piece && entry.Type.Form is not (ComponentForm.Basin or ComponentForm.Sink)))
                {
                    var otherFrame = ComponentModel.FrameOf(other, 0);
                    if (otherFrame.Facing.Dot(frame.Facing) < 0.9) continue;
                    var (across, forward) = Local(other.Location);
                    var back = forward - otherType.Depth / 2;
                    if (Math.Abs(back) > 150) continue;

                    // 2.56, 2.59: above the basin, up to 1800, it stands 250 short of the basin's front edge.
                    var under = Toilets.Above(document, other, otherType);
                    if (Math.Abs(across) < (type.Width + otherType.Width) / 2 && under >= rim - 50 && under < TallUser && type.Depth - otherType.Depth < Projects - 0.5)
                        Say($"its basin, {type.Name}, projects {type.Depth - otherType.Depth:0} mm beyond {otherType.Name} above it - {Hbn} (2.56) asks an ambulant basin to project "
                            + $"{Projects:0} mm at least beyond any fitting above it, up to {TallUser:0} mm, so tall users bending over it do not hit their heads");

                    // 2.57: its dispensers within a 750 zone centred on it - those nearer it than any other basin.
                    if (Dispenser(otherType) && Math.Abs(across) > ReachZone / 2 + 0.5 && Math.Abs(across) <= 1200
                        && basins.Where(entry => entry.Piece != piece).All(entry => entry.Piece.Location.DistanceTo(other.Location) > piece.Location.DistanceTo(other.Location)))
                        Say($"its {otherType.Name} is {Math.Abs(across):0} mm from the middle of its basin - {Hbn} (2.57) asks an ambulant basin's fittings within a {ReachZone:0} mm "
                            + "zone centred on it, for comfortable reach");
                }
            }

            // Baths for unassisted use, 700 to 800 mm wide and 1700 long.
            foreach (var (_, type) in here.Where(entry => entry.Type.Form == ComponentForm.Bath && !Has(entry.Type.Name, "assisted", "variable", "hoist")).DistinctBy(entry => entry.Type))
            {
                var (width, length) = (Math.Min(type.Width, type.Depth), Math.Max(type.Width, type.Depth));
                if (width < BathWidth - 0.5 || length < BathLength - 0.5)
                    Say($"its bath, {type.Name}, is {length:0} by {width:0} mm - {Hbn} (2.72, 2.73) finds a bath {BathWidth:0} to 800 mm wide and {BathLength:0} mm "
                        + "long suitable for all unassisted use, a narrower one restrictive for larger adults - its inside 600 mm wide at the least");
            }

            // 2.80: a concealed thermostatic mixing valve in every shower - so no electric one.
            foreach (var (_, type) in here.Where(entry => entry.Type.Form == ComponentForm.Shower && (entry.Type.Load > 0 || Has(entry.Type.Name, "electric"))).DistinctBy(entry => entry.Type))
                Say($"its shower, {type.Name}, is electric - {Hbn} (2.80) asks a concealed, wall-mounted TMV3-approved thermostatic mixing valve in all showers");

            found.AddRange(said.Select(text => (room, text)));
        }

        return found;
    }
}
