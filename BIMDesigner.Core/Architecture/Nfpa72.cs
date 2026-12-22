namespace BIMDesigner.Core.Architecture;

/// <summary>
/// The figures of NFPA 72, the National Fire Alarm and Signaling Code - 2019, the edition the 2021 IBC and IRC take - that place a fire alarm
/// system's detectors and visible notification appliances, in millimetres.
///
/// Spot-type smoke detectors are 30 ft apart on a smooth ceiling, half that from the walls, or every point of the ceiling within 0.7 of 30 ft of one
/// (17.7.3.2.3.1); heat detectors at the spacing they are listed for (17.6.3.1.1), closer under a ceiling over 10 ft high by Table 17.6.3.5.1, though
/// never asked closer than 0.4 of its height (17.6.3.5.3). A visible appliance covers a square room by its candela, in Tables 18.5.5.5.1(a) on a wall
/// and (b) on a ceiling.
/// </summary>
public static class Nfpa72
{
    private const double Foot = Units.MillimetresPerFoot, Inch = Units.MillimetresPerInch;

    /// <summary>The nominal spacing of spot-type smoke detectors: 30 ft (17.7.3.2.3.1).</summary>
    public const double SmokeSpacing = 30 * Foot;

    /// <summary>The listed spacing a heat detector is taken at where its type gives none: 50 ft, the usual spot type's.</summary>
    public const double UsualHeatSpacing = 50 * Foot;

    /// <summary>How far down a wall from the ceiling a detector may be: 12 in (17.7.3.2.1, 17.6.3.1.3.1); how near the corner of wall and ceiling a heat detector: 4 in.</summary>
    public const double WallBand = 12 * Inch, Corner = 4 * Inch;

    /// <summary>How near a supply diffuser, a return grille, a supply register or a bathroom's door: 36 in (A.17.7.4.1, 29.11.3.4).</summary>
    public const double AirClear = 36 * Inch;

    /// <summary>How near the peak or the high side of a sloping ceiling its first row of detectors is, measured horizontally: 36 in (17.6.3.4.2.1, 17.7.3.3).</summary>
    public const double PeakBand = 36 * Inch;

    /// <summary>The steepest a ceiling is level: a rise of 1 in 8 (3.3.38).</summary>
    public const double Level = 1.0 / 8;

    /// <summary>The largest room whose beams leave smoke detectors at a smooth ceiling's spacing: 900 sq ft (17.7.3.2.4.2); and the widest corridor: 15 ft.</summary>
    public const double SmoothRoom = 900 * Units.SquareMillimetresPerSquareFoot, SmoothCorridor = 15 * Foot;

    /// <summary>A manual pull station's handle over the floor: 42 to 48 in (IBC 907.4.2.2); how near an exit's entrance it is: 5 ft; the farthest walk to one: 200 ft (907.4.2.1).</summary>
    public const double HandleLeast = 42 * Inch, HandleMost = 48 * Inch, ByExit = 5 * Foot, WalkMost = 200 * Foot;

    /// <summary>A control unit's lowest display or switch over the floor, 15 in, and its highest, 6 ft.</summary>
    public const double PanelLeast = 15 * Inch, PanelMost = 6 * Foot;

    /// <summary>A wall-mounted visible appliance's lens over the floor: 80 to 96 in; within 6 in of a lower ceiling (18.5.5.1).</summary>
    public const double LensLeast = 80 * Inch, LensMost = 96 * Inch, UnderLowCeiling = 6 * Inch;

    /// <summary>A wall-mounted horn's top over the floor, 90 in at least, and under the ceiling, 6 in at least (18.4.9.1).</summary>
    public const double HornTop = 90 * Inch, HornUnder = 6 * Inch;

    /// <summary>The highest a ceiling-mounted visible appliance is: 30 ft, Table 18.5.5.5.1(b)'s last.</summary>
    public const double CeilingLensMost = 30 * Foot;

    /// <summary>A corridor by its own rule: 20 ft wide at most (18.5.5.6), 15 cd, 15 ft from each end and 100 ft apart (18.5.5.6.3, 18.5.5.6.5).</summary>
    public const double CorridorWidth = 20 * Foot, CorridorEnd = 15 * Foot, CorridorApart = 100 * Foot, CorridorCandela = 15;

    /// <summary>A sleeping room's: 16 ft from the pillow; 110 cd 24 in or more under the ceiling, 177 cd nearer it (Table 18.5.5.8.3).</summary>
    public const double PillowReach = 16 * Foot, PillowDrop = 24 * Inch, PillowCandela = 110, PillowCandelaHigh = 177;

    /// <summary>A home's: a smoke alarm within 21 ft of each bedroom's door, walked (29.8.1.1); on a level over 1,000 sq ft within 30 ft of every point, or one to each 500 sq ft (29.8.1.3); 10 ft from a cooker, 6 ft at the least (29.11.3.4).</summary>
    public const double BedroomDoor = 21 * Foot, HomeReach = 30 * Foot, Cooking = 10 * Foot, CookingLeast = 6 * Foot,
        LargeLevel = 1000 * Units.SquareMillimetresPerSquareFoot, EachAlarm = 500 * Units.SquareMillimetresPerSquareFoot;

    /// <summary>
    /// How far a detector reaches from its middle at a spacing: half the diagonal of the square of it, 0.7 of the spacing as the code rounds it (17.6.3.1.1,
    /// 17.7.3.2.3.1) - its first way, the spacing apart and half of it from the walls, leaves the square's corner there.
    /// </summary>
    public static double Reach(double spacing) => spacing / Math.Sqrt(2);

    // Table 17.6.3.5.1: the listed spacing's part under a ceiling up to so many feet high.
    private static readonly (double Feet, double Part)[] HeatHeights =
    {
        (10, 1.00), (12, 0.91), (14, 0.84), (16, 0.77), (18, 0.71), (20, 0.64), (22, 0.58), (24, 0.52), (26, 0.46), (28, 0.40), (30, 0.34)
    };

    /// <summary>A heat detector's spacing under a ceiling: its listed spacing by Table 17.6.3.5.1's part, never asked closer than 0.4 of the ceiling's height (17.6.3.5.3); the last row's part above 30 ft.</summary>
    public static double HeatSpacing(double listed, double height)
    {
        var feet = height / Foot;
        var part = HeatHeights.Where(row => feet <= row.Feet + 1e-6).Select(row => row.Part).DefaultIfEmpty(HeatHeights[^1].Part).First();
        return Math.Min(listed, Math.Max(listed * part, 0.4 * height));
    }

    // Table 18.5.5.5.1(a): the side of a square room, ft, and the candela one appliance on a wall needs - and four, one on each wall.
    private static readonly (double Feet, double One, double Four)[] OnWalls =
    {
        (20, 15, double.NaN), (28, 30, double.NaN), (30, 34, double.NaN), (40, 60, 15), (45, 75, 19), (50, 94, 30), (54, 110, 30), (55, 115, 30), (60, 135, 30), (63, 150, 37),
        (68, 177, 43), (70, 184, 60), (80, 240, 60), (90, 304, 95), (100, 375, 95), (110, 455, 135), (120, 540, 135), (130, 635, 185)
    };

    // Table 18.5.5.5.1(b): the side of a square room, ft, and the candela one appliance on its ceiling needs, its lens up to so many feet high: a row does for a lower one too.
    private static readonly (double Lens, double Feet, double Candela)[] OnCeilings =
    {
        (10, 20, 15), (10, 30, 30), (10, 40, 60), (10, 44, 75),
        (20, 20, 30), (20, 30, 45), (20, 44, 75), (20, 46, 80),
        (30, 20, 55), (30, 30, 75), (30, 50, 95), (30, 53, 110), (30, 55, 115), (30, 59, 135), (30, 63, 150), (30, 68, 177), (30, 70, 185)
    };

    /// <summary>The side of the square room one appliance on a wall covers by its candela, mm: none under 15 cd.</summary>
    public static double WallSquare(double candela) =>
        OnWalls.Where(row => row.One <= candela + 1e-6).Select(row => row.Feet * Foot).DefaultIfEmpty(0).Max();

    /// <summary>The side of the square room four appliances cover, one on each wall, by the least of their candela, mm: none under 15 cd.</summary>
    public static double FourSquare(double candela) =>
        OnWalls.Where(row => row.Four <= candela + 1e-6).Select(row => row.Feet * Foot).DefaultIfEmpty(0).Max();

    /// <summary>The side of the square room one appliance on the ceiling covers by its candela and how high its lens is, mm: none over 30 ft up.</summary>
    public static double CeilingSquare(double candela, double lens) =>
        OnCeilings.Where(row => lens <= row.Lens * Foot + 1 && row.Candela <= candela + 1e-6).Select(row => row.Feet * Foot).DefaultIfEmpty(0).Max();

    /// <summary>The least candela that covers a square room of a side from one appliance on a wall; null for one larger than the table's.</summary>
    public static double? WallCandela(double side) => OnWalls.Where(row => row.Feet * Foot >= side - 1).Select(row => (double?)row.One).FirstOrDefault();

    /// <summary>The least candela that covers a square room of a side from one appliance on its ceiling, its lens so high; null where the table has none.</summary>
    public static double? CeilingCandela(double side, double lens) =>
        OnCeilings.Where(row => lens <= row.Lens * Foot + 1 && row.Feet * Foot >= side - 1).Min(row => (double?)row.Candela);

    /// <summary>IBC Table 907.5.2.3.2: how many of a hotel's or an assisted living building's sleeping units have visible alarms; none for five or fewer.</summary>
    public static int VisibleUnits(int units) => units switch
    {
        <= 5 => 0,
        <= 25 => 2,
        <= 50 => 4,
        <= 75 => 7,
        <= 100 => 9,
        <= 150 => 12,
        <= 200 => 14,
        <= 300 => 17,
        <= 400 => 20,
        <= 500 => 22,
        <= 1000 => (int)Math.Ceiling(units * 0.05 - 1e-9),
        _ => 50 + 3 * (int)Math.Ceiling((units - 1000) / 100.0)
    };
}
