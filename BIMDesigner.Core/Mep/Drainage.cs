using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Mep;

/// <summary>An access point to a drain as Approved Document H's Table 13 spaces them, with the start of a drain and a junction.</summary>
public enum AccessClass
{
    Start,
    RoddingEye,
    AccessFittingSmall,
    AccessFittingLarge,
    ShallowChamber,
    DeepChamber,
    Junction
}

/// <summary>
/// Foul water and rainwater drainage, as Approved Document H has it - each system traced back
/// from the outfall it drains to, so every pipe knows the fittings and WCs it carries, which way
/// it falls and what it runs on to.
///
/// Above ground (H1, section 1): an appliance's branch at least the size of its trap (1.15,
/// Table 1: a basin 32, a bath, shower, sink or machine 40, a WC 100); unventilated, a single
/// appliance's branch no longer than Diagram 3 allows - a sink's or bath's 3 m at 40 mm or 4 m at
/// 50, a basin's 1.7 m at 32 mm falling no more than 22 mm/m (1.1 m to 44, 0.7 m to 87) or 3 m at
/// 40, a WC's 6 m - and falling 18 to 90 mm/m (Table 2); a stack serving a WC at least 100 (1.28),
/// no branch into it lower than 450 mm above its foot (1.11), and ventilated - open above the roof,
/// finishing 900 mm over any opening into the building within 3 m (1.31), or closed inside with an
/// air admittance valve (1.33); a ground floor WC straight to a drain only where the drain is no
/// more than 1.3 m below the floor (1.9).
///
/// Below ground (section 2): a foul drain 75 at least, 100 where it carries a WC (2.33), laid no
/// flatter than Table 6 - 1:40 for a flow under 1 l/s, 1:80 over it with a WC, 1:150 for a 150
/// with five WCs - the flow 2.5 l/s from one dwelling, 3.5 from five, 4.1 from ten, on to 5.8 from
/// thirty (Table 5), each flat told by the Dwelling of the room its fittings stand in; a sewer -
/// a drain serving more than one dwelling - 100 at least, 150 serving more than ten (2.30); access at the head of each run, at
/// bends, changes of gradient and of size (2.49), and no further apart than Table 13. Rainwater
/// (H3): every downpipe to the ground taken by a drain to an outfall - a soakaway, a watercourse
/// or a sewer; drains 75 at least (3.14), 75 and 100 no flatter than 1:100, 150 than 1:150 (3.15);
/// a soakaway 5 m at least from a building (3.25).
///
/// In the US: each fixture's drainage fixture units (IRC Table P3004.1) and its trap (Table
/// P3201.7: a lavatory 1¼ in, a bathtub, kitchen sink or dishwasher 1½, a clothes washer's
/// standpipe 2, a shower by its flow), the trap's arm no longer than Table P3105.1 allows - 5 ft
/// for a 1¼ in trap, 6 for 1½, 8 for 2, 12 for 3, 16 for 4 - pipes 2½ in and less falling ¼ in a
/// foot, 3 to 6 in ⅛ in (P3005.3); each carrying no more fixture units than Table P3005.4.1 lets a
/// horizontal branch or a stack of its size, a building drain than Table P3005.4.2 at its fall, a
/// water closet's 3 in at the least, below the ground 1½ in, never smaller in the way it flows
/// (P3005.4); and cleanouts on the building drain no more than 100 ft apart, at each change of
/// direction over 45° - each covering the next 40 ft - and where it leaves for the sewer (P3005.2).
/// </summary>
public static partial class Drainage
{
    public static bool IsDrainage(SystemKind kind) => kind is SystemKind.Foul or SystemKind.Rainwater;

    /// <summary>The least trap an appliance has, mm (Approved Document H Table 1) - a WC's outlet over 80 mm.</summary>
    public static double TrapSize(ComponentForm form) => form switch
    {
        ComponentForm.Basin => 32,
        ComponentForm.Bath or ComponentForm.Shower or ComponentForm.Sink or ComponentForm.WashingMachine or ComponentForm.Dishwasher or ComponentForm.Urinal => 40,
        ComponentForm.Toilet or ComponentForm.WallHungToilet => 100,
        _ => 0
    };

    /// <summary>A fixture's drainage fixture units in a dwelling (IRC Table P3004.1): a lavatory 1, a bathtub, shower, kitchen sink, dishwasher or clothes washer 2, a 1.6 gpf WC 3.</summary>
    public static double FixtureUnits(ComponentForm form) => form switch
    {
        ComponentForm.Basin => 1,
        ComponentForm.Bath or ComponentForm.Shower or ComponentForm.Sink or ComponentForm.Dishwasher or ComponentForm.WashingMachine => 2,
        ComponentForm.Toilet or ComponentForm.WallHungToilet => 3,
        _ => 0
    };

    /// <summary>A pipe's bore, mm: what Approved Document H means by its size.</summary>
    public static double Bore(BimDocument document, Pipe pipe) =>
        document.FindType<PipeType>(pipe.TypeId) is { } type ? PipeSizes.Nearest(type.Material, pipe.Diameter).Inside : pipe.Diameter;

    /// <summary>How much a pipe falls toward where it drains, mm a metre along it - infinite where it drops upright; less than nothing where it rises.</summary>
    public static double Fall(PipeLoad load)
    {
        var plan = new Point2D(load.Far.X, load.Far.Y).DistanceTo(new Point2D(load.Near.X, load.Near.Y));
        return plan < 1 ? (load.Far.Z >= load.Near.Z ? double.PositiveInfinity : double.NegativeInfinity) : (load.Far.Z - load.Near.Z) / plan * 1000;
    }

    /// <summary>The level the building stands at: its ground floor's - the lowest storey that is not a basement.</summary>
    private static double GroundFloor(BimDocument document) => Escape.Ground(document);

    /// <summary>
    /// Whether a pipe is below the ground: both its ends more than 150 mm below the ground floor - the ground being at least that far below
    /// a floor's damp-proof course - and neither in a basement, over its floor: there it is drainage inside the building.
    /// </summary>
    public static bool BelowGround(BimDocument document, Pipe pipe)
    {
        var (start, end) = pipe.Ends(document);
        return Math.Max(start.Z, end.Z) < GroundFloor(document) - 150 && !InBasement(document, start) && !InBasement(document, end);
    }

    /// <summary>Whether a point is in a basement's room, over its floor: the storey under the ground floor with a room there, its floor at or under the point.</summary>
    internal static bool InBasement(BimDocument document, Point3D at)
    {
        var ground = GroundFloor(document);
        var storey = document.Levels.Where(level => level.Elevation < ground - 1 && level.Elevation <= at.Z + 150).OrderByDescending(level => level.Elevation).FirstOrDefault();
        return storey is not null && RoomsOf.Containing(document, storey.Id, new Point2D(at.X, at.Y)) is not null;
    }

    /// <summary>Water's kinematic viscosity at 15 °C, m²/s, as HR Wallingford's tables take it.</summary>
    private const double Viscosity = 1.141e-6;

    /// <summary>The roughness a drain is taken at, mm: a foul drain's 1.5 slimed, a surface water drain's 0.6, as HR Wallingford's tables have them for pipes in normal condition, as remembered.</summary>
    public static double Roughness(SystemKind kind) => kind == SystemKind.Foul ? 1.5 : 0.6;

    /// <summary>
    /// What a drain of a bore, mm, takes at a fall, mm a metre, l/s: running full by Colebrook-White, Q = -2 A √(2 g D S) log10(ks / 3.7 D + 2.51 ν / (D √(2 g D S))); a foul drain running three
    /// quarters full, as Approved Document H's foul drains are taken, 0.912 of that by the circle's geometry.
    /// </summary>
    public static double Capacity(SystemKind kind, double bore, double fall)
    {
        if (bore <= 0 || fall <= 0) return 0;
        var (d, s) = (bore / 1000, fall / 1000);
        var root = Math.Sqrt(2 * 9.81 * d * s);
        var full = -2 * Math.PI * d * d / 4 * root * Math.Log10(Roughness(kind) / 1000 / (3.7 * d) + 2.51 * Viscosity / (d * root)) * 1000;
        return kind == SystemKind.Foul ? full * 0.912 : full;
    }

    /// <summary>
    /// The rain a surface water drain carries, l/s a m² of roof's effective area: 50 mm an hour, 0.014 l/s, what Approved Document H (H3 3.8) lets
    /// surface water drains be designed for in normal situations - the gutters over them taken at 75 mm. Where a little flooding at the
    /// surface could flood buildings, BS EN 752-4's intensity (3.9).
    /// </summary>
    public const double Rainfall = 0.014;

    /// <summary>The least cover over a plastic drain, mm, by Approved Document H Table 10 (SN4 pipe, 100 to 300): 0.6 m in a garden or field, 0.9 m under a road or drive.</summary>
    public static double LeastCover(bool underRoad) => underRoad ? 900 : 600;

    /// <summary>The most cover over a plastic drain, mm, by Approved Document H Table 10: 7 m.</summary>
    public const double MostCover = 7000;

    /// <summary>The bedding under a drain in its trench, mm: the trench dug that far below its invert (Class S2, Diagram 10).</summary>
    public const double Bedding = 100;

    /// <summary>
    /// What a drain carries, l/s: a foul drain with a WC on it the flow Approved Document H Table 5 gives the dwellings it serves - 2.5 from one, 3.5 from
    /// five, 4.1 from ten, on to 5.8 from thirty - under 1 l/s without, taken at 1; a rainwater drain its roofs' effective area by the rainfall; none for one
    /// carrying nothing.
    ///
    /// A building other than a home's foul drain - whose fittings are no household group's, which Table 5 is (2.32) - carries what BS EN 12056-2 gives
    /// its fittings' discharge units, as Approved Document H (1.1, Appendix A) has such a building's drainage designed: Qww = K √ΣDU, K the frequency
    /// factor of the building's use (Table 3); no less than its largest appliance's own, and no less than Table 5's flow from the dwellings named in it
    /// that it serves - flats over a shop.
    /// </summary>
    public static double? Flow(SystemKind kind, PipeLoad load) => kind == SystemKind.Rainwater
        ? load.Load > 0 ? load.Load * Rainfall : null
        : load.Frequency > 0 && load.DischargeUnits > 0
            ? Math.Max(Math.Max(load.Frequency * Math.Sqrt(load.DischargeUnits), load.LargestUnit), load.Homes > 0 ? Dwellings.Flow(load.Homes) : 0)
        : load.Wcs > 0 ? Dwellings.Flow(Math.Max(1, load.Dwellings)) : load.Fittings > 0 ? 1.0 : null;

    /// <summary>
    /// An appliance's discharge units, l/s: BS EN 12056-2 Table 2 for System III - the single discharge stack system the UK builds - as CPDA's
    /// drainage design guide sets it out: a washbasin or bidet 0.3, a shower without a plug 0.4, a single urinal with a cistern 0.4, a bath or a
    /// kitchen sink 1.3, a household dishwasher 0.2, a washing machine up to 12 kg 1.2 (up to 6 kg 0.6 - a machine is taken as the larger, the size
    /// not being known), a WC by its cistern - 6 l 1.2 to 1.7, 7.5 l 1.4 to 1.8, 9 l 1.6 to 2.0 by its type, the higher taken; one of less than
    /// 6 l as a 6 l one, System III having no row for less. None for anything else.
    /// </summary>
    public static double DischargeUnits(ComponentType type) => type.Form switch
    {
        ComponentForm.Basin => 0.3,
        ComponentForm.Shower or ComponentForm.Urinal => 0.4,
        ComponentForm.Bath or ComponentForm.Sink => 1.3,
        ComponentForm.Dishwasher => 0.2,
        ComponentForm.WashingMachine => 1.2,
        ComponentForm.Toilet or ComponentForm.WallHungToilet => type.FlushVolume <= 6 + 1e-9 ? 1.7 : type.FlushVolume <= 7.5 + 1e-9 ? 1.8 : 2.0,
        _ => 0
    };

    /// <summary>
    /// The frequency factor K a building's appliances are used with, and the use it is said for (BS EN 12056-2 Table 3): 0.5 for intermittent use - a
    /// dwelling, guesthouse or office, a shop, a factory or a store; 0.7 for frequent use - a hospital, school, restaurant or hotel, a care home, a
    /// pub; 1.0 for congested use - toilets and showers open to the public, a gym's, a pool's, a stadium's; 1.2 for special use - a laboratory.
    /// </summary>
    public static (double K, string Use) FrequencyFactor(BimDocument document)
    {
        var words = Architecture.Toilets.WordsOf(document.ProjectInformation.BuildingType);
        bool Any(params string[] names) => names.Any(words.Contains);
        if (Any("laboratory", "laboratories", "lab", "labs")) return (1.2, "special use, a laboratory");
        if (Any("public") && Any("toilet", "toilets", "convenience", "conveniences")
            || Any("gym", "gymnasium", "swimming", "pool", "leisure", "sports", "sport", "stadium", "arena", "changing"))
            return (1.0, "congested use, toilets and showers open to the public");
        if (Any("hospital", "hospice", "school", "schools", "college", "university", "academy", "nursery", "restaurant", "restaurants", "cafe", "café", "canteen",
                "takeaway", "pub", "bar", "hotel", "motel", "hostel", "prison") || Any("care", "nursing") && Any("home", "homes"))
            return (0.7, "frequent use - a hospital, school, restaurant or hotel");
        return (0.5, "intermittent use - a dwelling, guesthouse or office");
    }

    /// <summary>How flat a drain may be laid, as a fall in mm a metre: Approved Document H Table 6 for foul water, 3.15 for rainwater.</summary>
    public static (double Fall, string Said) Flattest(SystemKind kind, double bore, int wcs) => kind == SystemKind.Rainwater
        ? bore <= 100 + 1 ? (10, "1:100 (Approved Document H, 3.15)") : bore <= 150 + 1 ? (1000.0 / 150, "1:150 (Approved Document H, 3.15)") : (1000.0 / 225, "1:225 (Approved Document H, 3.15)")
        : wcs == 0 ? (25, "1:40 for a flow under 1 l/s (Approved Document H, Table 6)")
        : bore >= 150 - 1 && wcs >= 5 ? (1000.0 / 150, "1:150 with 5 WCs or more (Approved Document H, Table 6)")
        : (12.5, "1:80 for a flow over 1 l/s with a WC (Approved Document H, Table 6)");

    /// <summary>How far a trap's arm may run to its vent, mm: IRC Table P3105.1 by the trap's size.</summary>
    public static double TrapArm(double trap) => trap switch
    {
        <= 32 => 1524,
        <= 40 => 1829,
        <= 50 => 2438,
        <= 75 => 3658,
        _ => 4877
    };

    /// <summary>The least fall of a drainage pipe in the US, mm a metre: ¼ in a foot for 2½ in and less, ⅛ in for 3 to 6 in (IRC P3005.3).</summary>
    public static double UsFall(double bore) => bore <= 65 ? 1000.0 / 48 : 1000.0 / 96;

    /// <summary>
    /// The least trap a fixture has in the US, inches (IRC Table P3201.7): a lavatory 1¼, a bathtub,
    /// kitchen sink or dishwasher 1½, a clothes washer's standpipe 2, a shower 1½ to 5.7 gpm, 2 to
    /// 12.3, 3 over; a water closet's is its own, its drain 3 in at the least (Table P3005.4.1, note b).
    /// </summary>
    public static double UsTrap(ComponentType type) => type.Form switch
    {
        ComponentForm.Basin => 1.25,
        ComponentForm.Bath or ComponentForm.Sink or ComponentForm.Dishwasher => 1.5,
        ComponentForm.WashingMachine => 2,
        ComponentForm.Shower => type.FlowRate > 12.3 * Units.LitresPerGallon + 1e-9 ? 3 : type.FlowRate > 5.7 * Units.LitresPerGallon + 1e-9 ? 2 : 1.5,
        ComponentForm.Toilet or ComponentForm.WallHungToilet => 3,
        _ => 0
    };

    /// <summary>How far a trap's arm may run to its vent in the US, mm: IRC Table P3105.1 by the trap's inches.</summary>
    public static double UsTrapArm(double inches) => (inches switch { <= 1.25 => 5, <= 1.5 => 6, <= 2 => 8, <= 3 => 12, _ => 16 }) * Units.MillimetresPerFoot;

    // Schedule 40's nominal sizes and their bores, mm: what the IRC's tables size drains by.
    private static readonly (double Inches, double Bore)[] UsBores =
        { (1.25, 35.1), (1.5, 40.9), (2, 52.5), (2.5, 62.7), (3, 77.9), (4, 102.3), (5, 128.2), (6, 154.1) };

    /// <summary>A drain's nominal size in inches, from its bore: the largest whose bore it has, near enough - a metric pipe taken at the size it does the work of.</summary>
    public static double UsNominal(double bore) => UsBores.Where(size => bore >= size.Bore - 3.5).Select(size => size.Inches).DefaultIfEmpty(1).Max();

    /// <summary>The Schedule 40 PVC DWV size a US fixture's waste starts in: its trap's - or, for another fitting, the least that takes its outlet's bore.</summary>
    public static PipeSize UsDrainSize(ComponentType? type, double bore)
    {
        var sizes = PipeSizes.Of(PipeMaterial.PvcDwv);
        return type is not null && UsTrap(type) is > 0 and var trap && sizes.FirstOrDefault(size => size.Name == IrcWaterSizing.Name(trap)) is { } trapped
            ? trapped
            : sizes.FirstOrDefault(size => size.Inside >= bore - 1) ?? sizes[^1];
    }

    // IRC Table P3005.4.1: the most drainage fixture units a horizontal fixture branch, and a stack or vertical drain, of each size carries.
    private static readonly (double Inches, double Branch, double Stack)[] UsBranches =
        { (1.5, 3, 4), (2, 6, 10), (2.5, 12, 20), (3, 20, 48), (4, 160, 240) };

    // IRC Table P3005.4.2: the most a building drain of each size carries falling ⅛, ¼ and ½ in a foot - 0 where it may not be laid so flat.
    private static readonly (double Inches, double Eighth, double Quarter, double Half)[] UsDrains =
        { (2, 0, 21, 27), (2.5, 0, 24, 31), (3, 36, 42, 50), (4, 180, 216, 250) };

    /// <summary>
    /// The most drainage fixture units a US drain of this nominal size carries: as a horizontal
    /// branch or a stack (Table P3005.4.1), or below the ground as a building drain at its fall,
    /// mm a metre (Table P3005.4.2). Null over 4 in, where the tables go no further for a house.
    /// </summary>
    public static double? UsCarries(double inches, bool upright, bool belowGround, double fall)
    {
        if (inches > 4 + 0.01) return null;
        if (belowGround)
        {
            var row = UsDrains.FirstOrDefault(each => Math.Abs(each.Inches - inches) < 0.01);
            if (row.Inches == 0) return inches < 2 - 0.01 ? null : 0;
            var inchesAFoot = fall * 0.012;
            return inchesAFoot >= 0.5 - 1e-6 ? row.Half : inchesAFoot >= 0.25 - 1e-6 ? row.Quarter : row.Eighth;
        }

        var line = UsBranches.FirstOrDefault(each => Math.Abs(each.Inches - inches) < 0.01);
        return line.Inches == 0 ? 0 : upright ? line.Stack : line.Branch;
    }

    /// <summary>The access point an element of the drainage is, and how deep it is to the drain's invert.</summary>
    public static AccessClass? ClassOf(BimDocument document, Component access, double depth)
    {
        if (document.FindType<ComponentType>(access.TypeId) is not { Form: ComponentForm.DrainAccess } type) return null;
        return type.Access switch
        {
            DrainAccessKind.RoddingEye => AccessClass.RoddingEye,
            DrainAccessKind.AccessFitting => type.Width >= 225 ? AccessClass.AccessFittingLarge : AccessClass.AccessFittingSmall,
            DrainAccessKind.InspectionChamber => depth <= 1200 ? AccessClass.ShallowChamber : AccessClass.DeepChamber,
            _ => AccessClass.DeepChamber
        };
    }

    /// <summary>
    /// Approved Document H Table 13: the most a drain may run between access points, m, from one to
    /// the next - null where the table sets nothing.
    /// </summary>
    public static double? Spacing(AccessClass from, AccessClass to)
    {
        var column = to switch
        {
            AccessClass.AccessFittingSmall => 0,
            AccessClass.AccessFittingLarge => 1,
            AccessClass.Junction => 2,
            AccessClass.ShallowChamber => 3,
            AccessClass.DeepChamber => 4,
            _ => -1
        };
        if (column < 0) return null;
        double?[] Row(params double?[] values) => values;
        var row = from switch
        {
            AccessClass.Start => Row(12, 12, null, 22, 45),
            AccessClass.RoddingEye => Row(22, 22, 22, 45, 45),
            AccessClass.AccessFittingSmall => Row(null, null, 12, 22, 22),
            AccessClass.AccessFittingLarge => Row(null, null, 22, 45, 45),
            AccessClass.ShallowChamber => Row(22, 45, 22, 45, 45),
            AccessClass.DeepChamber => Row(null, null, null, 45, 90),
            _ => Row(null, null, null, null, null)
        };
        return row[column];
    }

    private static string Name(AccessClass access) => access switch
    {
        AccessClass.Start => "the start of the drain",
        AccessClass.RoddingEye => "a rodding eye",
        AccessClass.AccessFittingSmall => "a small access fitting",
        AccessClass.AccessFittingLarge => "a large access fitting",
        AccessClass.ShallowChamber => "an inspection chamber",
        AccessClass.DeepChamber => "a manhole",
        _ => "a junction"
    };

    /// <summary>The drain's invert under an access point - the bottom of the inside of the pipe there - and the access point's cover, its own base.</summary>
    public static (double Cover, double Invert)? Levels(BimDocument document, Component access)
    {
        if (document.FindType<ComponentType>(access.TypeId) is not { } type) return null;
        var drains = document.All<Pipe>().Where(pipe => IsDrainage(pipe.Kind) && BelowGround(document, pipe)).ToList();
        var under = drains.Select(pipe =>
        {
            var (start, end) = pipe.Ends(document);
            var along = Line2D.ClosestPointOnSegment(access.Location, pipe.Start, pipe.End);
            var length = pipe.Start.DistanceTo(pipe.End);
            var t = length < 1 ? 0 : pipe.Start.DistanceTo(along) / length;
            return (Distance: along.DistanceTo(access.Location), Invert: start.Z + (end.Z - start.Z) * t - Bore(document, pipe) / 2);
        }).Where(entry => entry.Distance <= PipeNetworks.Reach).OrderBy(entry => entry.Invert).ToList();
        if (under.Count == 0) return null;
        return (ComponentHosting.BaseElevation(document, access, type), under[0].Invert);
    }

    public static IEnumerable<MepProblem> Problems(BimDocument document)
    {
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var floor = GroundFloor(document);
        var drained = new HashSet<Guid>();
        var accesses = document.All<Component>().Where(component => document.FindType<ComponentType>(component.TypeId)?.Form == ComponentForm.DrainAccess).ToList();
        var valves = document.All<Component>().Where(component => document.FindType<ComponentType>(component.TypeId)?.Form == ComponentForm.AirAdmittanceValve).ToList();

        foreach (var system in document.All<MepSystem>().Where(system => IsDrainage(system.Kind)))
        {
            var pipes = PipeNetworks.PipesOf(document, system);
            if (pipes.Count == 0) continue;
            var network = PipeNetworks.Trace(document, system);

            foreach (var downpipe in network.Downpipes) drained.Add(downpipe.Id);

            // Its stacks, and the ventilating pipes joined to them and to the branches (round 246).
            var (runs, vents, ventStacks) = Ventilated(document, network);
            var collectors = Collectors(network, runs);
            var stacked = runs.SelectMany(run => run.Pipes).ToHashSet();

            // Pumped: the chamber the drains run into holds a day's inflow (2.39); the rising main from a pump runs as it is pumped.
            var rising = system.Kind == SystemKind.Foul ? RisingMain(document, network) : new HashSet<Pipe>();
            if (!us && system.Kind == SystemKind.Foul && MepSystems.SourceOf(document, system) is { } source
                && document.FindType<ComponentType>(source.TypeId) is { Form: ComponentForm.PumpingStation } station
                && DailyInflow(document, network.FirstPipe.Keys) is { Heads: > 0 } inflow && station.Capacity < inflow.Litres - 0.5)
                yield return new MepProblem(source, $"its receiving chamber holds {station.Capacity:#,0} l - Approved Document H (2.39) holds 24 hours' inflow, 150 l a head a day: {inflow.Said}, {inflow.Litres:#,0} l");

            // A basement's appliances drained by gravity: pumped where the sewer's surcharge is a high risk, through an anti-flooding valve where low (2.9).
            var gravity = MepSystems.SourceOf(document, system) is not { } root || document.FindType<ComponentType>(root.TypeId)?.Form != ComponentForm.PumpingStation;
            if (!us && system.Kind == SystemKind.Foul && gravity)
                foreach (var fitting in network.FirstPipe.Keys.Where(fitting => document.FindType<ComponentType>(fitting.TypeId) is { } type && TrapSize(type.Form) > 0 && InBasement(document, fitting)))
                    if (!PathOf(network, fitting).Any(pipe => PipeValves.On(document, pipe).Any(valve => valve.Kind == ValveKind.AntiFlooding)))
                        yield return new MepProblem(fitting, "it drains from the basement by gravity - Approved Document H (2.9) pumps a basement's drainage where the sewerage undertaker judges the risk of the sewer surcharging high, and puts an anti-flooding valve on it where low (2.11: double valve type, with a manual closure)");

            // Every pipe: the right way, and - below the ground - big enough and steep enough.
            var shrunk = new HashSet<Pipe>();
            foreach (var (pipe, load) in network.Loads)
            {
                var fall = Fall(load);
                var bore = Bore(document, pipe);

                // A rising main is pumped: uphill as it must, its size the pump's, not a gravity drain's - laid as a drain is where it is under the ground.
                if (rising.Contains(pipe))
                {
                    if (!us && BelowGround(document, pipe))
                        foreach (var problem in Laid(document, pipe, bore, floor)) yield return problem;
                    continue;
                }

                if (fall < -0.5)
                {
                    yield return new MepProblem(pipe, $"it runs uphill, {Units.Fall(-fall, "0")}, to where it drains");
                    continue;
                }

                // In the US: big enough for what it carries, and never smaller than what runs into it.
                if (us && system.Kind == SystemKind.Foul)
                    foreach (var problem in UsSize(document, network, pipe, load, fall, bore, shrunk)) yield return problem;

                if (!BelowGround(document, pipe))
                {
                    if (us && !pipe.Upright && fall < UsFall(bore) - 0.05)
                        yield return new MepProblem(pipe, $"it falls {Units.Fall(fall, "0.#")} - IRC P3005.3 lays a {(bore <= 65 ? "2½ in pipe or less at ¼" : "3 to 6 in pipe at ⅛")} in a foot");

                    // Across from a stack above the ground - an offset, or a collector under a floor: what it carries against what it takes at its fall.
                    if (!us && !pipe.Upright && fall > 0.05 && collectors.Contains(pipe) && Flow(system.Kind, load) is { } runs_ && Capacity(system.Kind, bore, fall) is var most && runs_ > most + 1e-6)
                        yield return new MepProblem(pipe, $"it carries {FlowSaid(load)} - at 1:{1000 / fall:0} a {bore:0} pipe takes {most:0.0} l/s running three quarters full (Colebrook-White, ks {Roughness(system.Kind):0.0} mm)");
                    continue;
                }

                if (!us && system.Kind == SystemKind.Foul && bore < 75 - 1)
                    yield return new MepProblem(pipe, $"a foul drain of {bore:0} - Approved Document H (2.33) asks 75 at least");
                else if (!us && system.Kind == SystemKind.Foul && load.Dwellings > 10 && bore < 150 - 1)
                    yield return new MepProblem(pipe, $"a sewer serving {load.Dwellings} dwellings at {bore:0} - Approved Document H (2.30) asks one serving more than 10 dwellings 150 at least");
                else if (!us && system.Kind == SystemKind.Foul && load.Wcs > 0 && bore < 100 - 1)
                    yield return new MepProblem(pipe, $"it carries {(load.Wcs == 1 ? "a WC" : $"{load.Wcs} WCs")} at {bore:0} - Approved Document H (2.33) asks 100 at least");
                else if (!us && system.Kind == SystemKind.Foul && load.Dwellings > 1 && bore < 100 - 1)
                    yield return new MepProblem(pipe, $"a sewer serving {load.Dwellings} dwellings at {bore:0} - Approved Document H (2.30) asks 100 at least");
                else if (!us && system.Kind == SystemKind.Rainwater && bore < 75 - 1)
                    yield return new MepProblem(pipe, $"a rainwater drain of {bore:0} - Approved Document H (3.14) asks 75 at least");

                var (flattest, said) = us ? (UsFall(bore), $"{(bore <= 65 ? "¼" : "⅛")} in a foot (IRC P3005.3)") : Flattest(system.Kind, bore, load.Wcs);
                if (!pipe.Upright && fall < flattest - 0.05)
                    yield return new MepProblem(pipe, $"it falls 1:{(fall <= 0 ? 0 : 1000 / fall):0} - laid no flatter than {said}");

                // What it carries against what it takes at its fall.
                if (!us && !pipe.Upright && fall > 0.05 && Flow(system.Kind, load) is { } flow && Capacity(system.Kind, bore, fall) is var takes && flow > takes + 1e-6)
                    yield return new MepProblem(pipe, $"it carries {flow:0.0} l/s{(load.Frequency > 0 ? $" - {load.Frequency:0.0#} √{load.DischargeUnits:0.0} discharge units by BS EN 12056-2" : string.Empty)} - at 1:{1000 / fall:0} a {bore:0} drain takes {takes:0.0} l/s {(system.Kind == SystemKind.Foul ? "running three quarters full" : "running full")} (Colebrook-White, ks {Roughness(system.Kind):0.0} mm)");

                // Where it lies: its cover, the floor over it, the footings beside it.
                if (!us)
                    foreach (var problem in Laid(document, pipe, bore, floor)) yield return problem;
            }

            // Its branch ventilating pipes, and the branches each joins within 750 mm of their traps (Approved Document H 1.20, 1.22).
            if (us) vents = new List<VentRun>();
            var served = vents.ToDictionary(run => run, run => Served(network, run.Foot));
            var ventilated = served.Values.SelectMany(on => on).Where(entry => entry.From <= VentReach + 1).Select(entry => entry.Fitting).ToHashSet();

            // Each appliance's branch, from its trap to where it meets a stack, a drain or another branch.
            foreach (var (fitting, first) in network.FirstPipe)
            {
                if (document.FindType<ComponentType>(fitting.TypeId) is not { } type || TrapSize(type.Form) is var trap && trap == 0) continue;
                if (system.Kind != SystemKind.Foul) continue;
                var name = type.Name;
                if (!us && Bore(document, first) < trap - 1)
                    yield return new MepProblem(fitting, $"its waste pipe is {Bore(document, first):0} - Approved Document H (1.15, Table 1) asks its trap's {trap:0} at least");

                // The branch: on from the trap, down its tail, until it meets a stack or another branch, or reaches the drain.
                var branch = new List<Pipe>();
                for (Pipe? pipe = first; pipe is not null && network.Loads.TryGetValue(pipe, out var load) && load.Fittings == 1 && !BelowGround(document, pipe); pipe = load.Toward)
                {
                    branch.Add(pipe);
                    if (load.NearJoins > 2) break;
                }

                if (branch.Count == 0) continue;
                var length = branch.Where(pipe => !pipe.Upright).Sum(pipe => pipe.Length);
                var falls = branch.Select(pipe => Fall(network.Loads[pipe])).Where(double.IsFinite).ToList();
                var bore = branch.Min(pipe => Bore(document, pipe));
                var (least, most) = (falls.DefaultIfEmpty(0).Min(), falls.DefaultIfEmpty(0).Max());
                var wc = type.Form is ComponentForm.Toilet or ComponentForm.WallHungToilet;

                if (us)
                {
                    // Its trap as Table P3201.7 sizes it, its waste no smaller, and its arm to the vent as Table P3105.1 has it.
                    var usTrap = UsTrap(type);
                    var waste = UsNominal(Bore(document, first));
                    if (!wc && waste < usTrap - 0.01)
                        yield return new MepProblem(fitting, $"its waste pipe is {UsInches(waste)} - IRC Table P3201.7 gives it a {UsInches(usTrap)} trap, and the pipe from it no smaller");
                    if (!wc && length > UsTrapArm(usTrap) + 1)
                        yield return new MepProblem(fitting, $"its trap's arm runs {length / 304.8:0.#} ft to the vent - IRC Table P3105.1 keeps a {UsInches(usTrap)} trap within {UsTrapArm(usTrap) / 304.8:0} ft");
                    continue;
                }

                // On into a branch it shares with others: a WC's length is that branch's, from Table 2 - and with another WC on it, falling 9 a metre at the least.
                var shared = network.Loads[branch[^1]].Toward is { } on && network.Loads.TryGetValue(on, out var beyond) && beyond.Fittings > 1 && !BelowGround(document, on) && !stacked.Contains(on) ? beyond : null;
                double? longest = wc && shared is not null ? null : type.Form switch
                {
                    ComponentForm.Sink or ComponentForm.Bath => bore >= 50 - 1 ? 4000 : 3000,
                    ComponentForm.Basin => bore >= 50 - 1 ? 4000 : bore >= 40 - 1 ? 3000 : most <= 22 ? 1700 : most <= 44 ? 1100 : most <= 87 ? 700 : 0,
                    ComponentForm.Toilet or ComponentForm.WallHungToilet => 6000,
                    ComponentForm.Urinal => 3000,
                    _ => null
                };
                if (longest is { } limit && length > limit + 1 && !ventilated.Contains(fitting))
                    yield return new MepProblem(fitting, $"its branch runs {Units.Metres(length, "0.00")} - unventilated, Approved Document H (Diagram 3, Table 2) keeps it to {Units.Metres(limit, "0.0")} at {bore:0} falling up to {Units.Millimetres(most, "0")} a metre: vent it, or fit an air admittance valve (1.20)");

                var (flattestBranch, steepest) = type.Form == ComponentForm.Basin && bore < 40 - 1 ? (18.0, 87.0) : (wc && shared is { Wcs: > 1 } ? 9.0 : 18.0, wc ? double.PositiveInfinity : 90.0);
                if (falls.Count > 0 && least < flattestBranch - 0.05)
                    yield return new MepProblem(fitting, $"its branch falls {Units.Millimetres(least, "0.#")} a metre - Approved Document H (Table 2) lays it at {flattestBranch:0} at the least");
                else if (falls.Count > 0 && most > steepest + 0.05)
                    yield return new MepProblem(fitting, $"its branch falls {Units.Millimetres(most, "0")} a metre - Approved Document H (Table 2) lays it no steeper than {steepest:0}");

                // A ground floor WC straight to a drain: only where the drain is within 1.3 m of the floor.
                if (wc && network.Loads[branch[^1]].Toward is { } into && BelowGround(document, into) && Math.Abs((document.FindLevel(fitting.LevelId)?.Elevation ?? double.NaN) - floor) < 1)
                {
                    var depth = floor - (network.Loads[branch[^1]].Near.Z - Bore(document, into) / 2);
                    if (depth > 1300 + 1)
                        yield return new MepProblem(fitting, $"it goes straight to a drain {Units.Metres(depth, "0.00")} below the floor - Approved Document H (1.9) asks 1.3 m at most: take it to a stack");
                }
            }

            // Gullies: wastewater only, and on a surface water drain to a combined sewer every rainwater pipe through one.
            if (!us)
                foreach (var problem in Gullies(document, system, network)) yield return problem;

            if (system.Kind == SystemKind.Foul)
            {
                if (!us)
                {
                    foreach (var problem in VentProblems(document, network, vents, served, valves)) yield return problem;
                    foreach (var problem in VentStackProblems(document, network, ventStacks, valves)) yield return problem;
                    foreach (var problem in CommonBranches(document, network, runs, ventilated, rising)) yield return problem;
                }

                foreach (var problem in Stacks(document, system, network, runs, ventStacks, valves, us)) yield return problem;
                foreach (var problem in us ? UsCleanouts(document, network, accesses) : Access(document, network, accesses, rising)) yield return problem;
            }
            else if (!us)
                foreach (var problem in Access(document, network, accesses)) yield return problem;
        }

        // Rainwater from the roofs to an outfall, and soakaways away from the building.
        if (!us)
        {
            foreach (var downpipe in document.All<Downpipe>())
                if (!drained.Contains(downpipe.Id) && Downpipes.Path(document, downpipe) is { OntoRoof: false })
                    yield return new MepProblem(downpipe, "it discharges to the ground with no drain - Approved Document H (H3) carries rainwater to an outfall: a soakaway, a watercourse or a sewer");

            foreach (var soakaway in document.All<Component>().Where(component => document.FindType<ComponentType>(component.TypeId)?.Form == ComponentForm.Soakaway))
            {
                var nearest = document.Walls.Select(wall => Line2D.DistanceFromSegment(soakaway.Location, wall.Start, wall.End)).DefaultIfEmpty(double.MaxValue).Min();
                if (nearest < 5000)
                    yield return new MepProblem(soakaway, $"it is {Units.Metres(nearest, "0.0")} from the building - Approved Document H (3.25) keeps a soakaway 5 m from a building");
            }
        }
    }

    /// <summary>The gullies in the project.</summary>
    private static List<Component> GulliesIn(BimDocument document) =>
        document.All<Component>().Where(component => document.FindType<ComponentType>(component.TypeId)?.Form == ComponentForm.Gully).ToList();

    /// <summary>
    /// A system's gullies. On a foul system, no pipe carrying a WC discharges into one: a ground floor branch goes to a gully
    /// only if it carries wastewater alone (Approved Document H, H1 1.8). On a surface water system whose outfall is a combined
    /// sewer, every rainwater pipe discharges through a trap - a gully at its foot (H3 1.8 and 3.7).
    /// </summary>
    private static IEnumerable<MepProblem> Gullies(BimDocument document, MepSystem system, PipeNetwork network)
    {
        var gullies = GulliesIn(document);
        Component? At(Point2D point) => gullies.FirstOrDefault(gully => gully.Location.DistanceTo(point) <= PipeNetworks.Reach);

        if (system.Kind == SystemKind.Foul)
            foreach (var (pipe, load) in network.Loads)
                if (load.Wcs > 0 && At(new Point2D(load.Near.X, load.Near.Y)) is { } gully)
                    yield return new MepProblem(gully, $"{(load.Wcs == 1 ? "a WC discharges" : $"{load.Wcs} WCs discharge")} into it - Approved Document H (H1 1.8) takes a branch to a gully only if it carries wastewater alone: take the WC to the drain or a stack");

        if (system.Kind == SystemKind.Rainwater && MepSystems.SourceOf(document, system) is { } outfall
            && document.FindType<ComponentType>(outfall.TypeId) is { Form: ComponentForm.SurfaceWaterOutfall, CombinedSewer: true })
            foreach (var downpipe in network.Downpipes)
                if (Downpipes.Path(document, downpipe) is { } path && At(path.Foot) is null)
                    yield return new MepProblem(downpipe, "it drains to a combined sewer with no trap at its foot - Approved Document H (H3 1.8, 3.7) traps every inlet to surface water drains joining a combined sewer: put it into a trapped gully");
    }

    /// <summary>
    /// Where a drain below the ground lies, by Approved Document H section 2. Under the building, its crown 300 mm or more below
    /// the floor slab, or protected (2.23, 2.44). Outside it, Table 10's cover over a plastic drain - 0.6 m in a garden, 0.9 m
    /// under a drive or a parking bay, 7 m at most - or a concrete slab over it where it has less (2.44). And its trench, dug
    /// its bedding below its invert, no lower than a footing near it (2.25, Diagram 8): within 1 m of the footing, filled with
    /// concrete up to the footing's underside; further off, down to the distance less 150 mm below it. Each worst place once.
    /// </summary>
    private static IEnumerable<MepProblem> Laid(BimDocument document, Pipe pipe, double bore, double floor)
    {
        var (start, end) = pipe.Ends(document);
        var plan = pipe.Start.DistanceTo(pipe.End);
        var count = Math.Max(1, (int)Math.Ceiling(plan / 500));
        var samples = Enumerable.Range(0, count + 1).Select(k => (double)k / count)
            .Select(t => (At: pipe.Start + (pipe.End - pipe.Start) * t, Z: start.Z + (end.Z - start.Z) * t)).ToList();
        var lowest = document.Levels.OrderBy(level => level.Elevation).FirstOrDefault()?.Id;
        var floors = document.All<Floor>().Where(slab => slab.LevelId == lowest && slab.Boundary.Count >= 3).ToList();
        var surface = document.All<Toposurface>().FirstOrDefault(each => each.LevelId == lowest) ?? document.All<Toposurface>().FirstOrDefault();
        var radius = pipe.Diameter / 2;

        // Under the floor: the least gap between its crown and the slab's underside.
        double? gap = null;
        foreach (var (at, z) in samples)
            if (floors.FirstOrDefault(slab => slab.Contains(at)) is { } slab && slab.GetBottomElevation(document) - (z + radius) is var under && (gap is null || under < gap))
                gap = under;
        if (gap is { } least && least < 300 - 1 && pipe.Protection == DrainProtection.None)
            yield return new MepProblem(pipe, least < 0
                ? $"it runs up into the floor slab over it, {-least:0} mm - Approved Document H (2.23) keeps a drain under a building below its slab, protected within 300 mm of it"
                : $"under the building its crown is {least:0} mm below the floor slab - Approved Document H (2.23) asks special protection within 300 mm: a concrete slab over it (2.44)");

        // Outside: its cover, at the place it falls shortest of what it needs.
        (double Cover, double Need, bool Road)? shortest = null;
        var deepest = double.MinValue;
        foreach (var (at, z) in samples)
        {
            if (floors.Any(slab => slab.Contains(at))) continue;
            var ground = surface is not null && Terrains.HeightAt(document, surface, at) is { } height ? height : floor - 150;
            var cover = ground - (z + radius);
            var road = UnderRoad(document, lowest, at);
            var need = LeastCover(road);
            if (cover < need - 1 && (shortest is null || cover - need < shortest.Value.Cover - shortest.Value.Need)) shortest = (cover, need, road);
            deepest = Math.Max(deepest, cover);
        }

        if (shortest is var (have, needs, underRoad) && pipe.Protection != DrainProtection.CoverSlab)
            yield return new MepProblem(pipe, $"it has {Units.Metres(have, "0.00")} of cover{(underRoad ? " under the drive" : string.Empty)} - Approved Document H (Table 10) asks {Units.Metres(needs, "0.0")} over a plastic drain {(underRoad ? "under a road or drive" : "in a garden")}: lay it deeper, or put a concrete slab over it (2.44)");
        if (deepest > MostCover + 1)
            yield return new MepProblem(pipe, $"it is {Units.Metres(deepest, "0.0")} deep - more than Approved Document H's 7 m over a plastic drain (Table 10): a stronger pipe or bedding by BS EN 1295 (2.28)");

        // Its trench beside the footings: the worst place against each.
        if (pipe.Protection == DrainProtection.ConcreteFill) yield break;
        var footings = document.All<WallFooting>().SelectMany(strip => Footings.RunOutlines(document, strip).Select(run => ((Elements.Element)strip, run.Outline, run.Bottom)))
            .Concat(document.All<PadFooting>().Select(pad => (Element: (Elements.Element)pad, Outline: Footings.Outline(document, pad), Heights: Footings.Heights(document, pad)))
                .Where(pad => pad.Outline is not null && pad.Heights is not null).Select(pad => (pad.Element, pad.Outline!, pad.Heights!.Value.Bottom)))
            .ToList();
        (double Below, double Away, double Fill)? worst = null;
        foreach (var (at, z) in samples)
        {
            var trench = z - bore / 2 - Bedding;
            foreach (var (_, outline, bottom) in footings)
            {
                if (outline.Count < 3 || Polygon2D.Contains(outline, at) || trench >= bottom) continue;
                var away = Enumerable.Range(0, outline.Count).Min(i => Line2D.DistanceFromSegment(at, outline[i], outline[(i + 1) % outline.Count]));
                // Within 1 m, concrete up to the footing's underside; further off, up to the distance less 150 mm below it.
                var lowestUnfilled = away <= 1000 ? bottom : bottom - (away - 150);
                if (trench >= lowestUnfilled - 1) continue;
                var below = bottom - trench;
                if (worst is null || below > worst.Value.Below) worst = (below, away, away <= 1000 ? bottom - trench : lowestUnfilled - trench);
            }
        }

        if (worst is var (deeper, from, fill))
            yield return new MepProblem(pipe, from <= 1000
                ? $"its trench is dug {Units.Metres(deeper, "0.00")} below a footing {Units.Metres(from, "0.00")} from it - Approved Document H (2.25, Diagram 8) fills a trench within 1 m of a foundation with concrete up to its underside"
                : $"its trench is dug {Units.Metres(deeper, "0.00")} below a footing {Units.Metres(from, "0.00")} from it - Approved Document H (2.25, Diagram 8) fills it with concrete up to {Units.Metres(from - 150, "0.00")} below the footing, the distance less 150 mm: {Units.Metres(fill, "0.00")} of it");
    }

    /// <summary>Whether a point of the ground is under a drive: a region or a pad laid as one, or a parking bay.</summary>
    private static bool UnderRoad(BimDocument document, Guid? level, Point2D at) =>
        document.All<GroundRegion>().Any(region => region.Surface == GroundSurface.Driveway && region.Boundary.Count >= 3 && Polygon2D.Contains(region.Boundary, at))
        || document.All<SitePad>().Any(pad => pad.Surface == GroundSurface.Driveway && pad.Boundary.Count >= 3 && Polygon2D.Contains(pad.Boundary, at))
        || document.All<Component>().Any(component => document.FindType<ComponentType>(component.TypeId) is { Form: ComponentForm.ParkingBay or ComponentForm.AccessibleParkingBay } type
                                                      && Polygon2D.Contains(Views.ComponentModel.Footprint(type, Views.ComponentModel.FrameOf(component, 0)), at));

    /// <summary>A nominal size as the IRC writes it: "1¼ in", "2½ in", "3 in".</summary>
    private static string UsInches(double inches)
    {
        var whole = Math.Floor(inches + 1e-9);
        var part = inches - whole;
        var fraction = Math.Abs(part - 0.25) < 1e-6 ? "¼" : Math.Abs(part - 0.5) < 1e-6 ? "½" : Math.Abs(part - 0.75) < 1e-6 ? "¾" : string.Empty;
        return $"{(whole > 0 ? $"{whole:0}" : string.Empty)}{fraction} in";
    }

    /// <summary>
    /// A US drain against the IRC's sizes: a water closet's 3 in at the least, below the ground
    /// 1½ in - and 1½ in there for two fixtures at most - and no more fixture units than its size
    /// carries as a horizontal branch, a stack or a building drain at its fall (P3005.4); and the
    /// pipe it runs into no smaller, but for a water closet's 4 by 3 in closet bend.
    /// </summary>
    private static IEnumerable<MepProblem> UsSize(BimDocument document, PipeNetwork network, Pipe pipe, PipeLoad load, double fall, double bore, HashSet<Pipe> shrunk)
    {
        var inches = UsNominal(bore);
        var below = BelowGround(document, pipe);
        if (load.Wcs > 0 && inches < 3 - 0.01)
            yield return new MepProblem(pipe, $"it carries {(load.Wcs == 1 ? "a WC" : $"{load.Wcs} WCs")} at {UsInches(inches)} - the IRC takes a water closet's drain 3 in at the least (Tables P3005.4.1 and P3005.4.2, note b)");
        else if (below && inches < 1.5 - 0.01)
            yield return new MepProblem(pipe, $"a drain below the ground at {UsInches(inches)} - the IRC lays one 1½ in at the least (P3005.4.1)");
        else if (below && inches < 2 - 0.01 && load.Fittings > 2)
            yield return new MepProblem(pipe, $"it takes {load.Fittings} fixtures at 1½ in below the ground - the IRC's 1½ in building drain takes two at most (Table P3005.4.2, note a)");
        // A 1¼ in pipe drains one fixture only, which it may (Table P3005.4.1, note a).
        else if (load.FixtureUnits > 0 && !(inches < 1.5 - 0.01 && load.Fittings <= 1) && UsCarries(inches, pipe.Upright, below, fall) is { } most && load.FixtureUnits > most + 1e-6)
        {
            var as_ = below ? $"a building drain of that size falling {Units.Fall(fall, "0")}" : pipe.Upright ? "a stack of that size" : "a horizontal branch of that size";
            var bigger = UsBores.Select(size => size.Inches).Where(size => size > inches + 0.01)
                .FirstOrDefault(size => UsCarries(size, pipe.Upright, below, fall) is not { } more || more >= load.FixtureUnits - 1e-6);
            yield return new MepProblem(pipe, $"it carries {load.FixtureUnits:0.#} drainage fixture unit{(Math.Abs(load.FixtureUnits - 1) < 1e-9 ? string.Empty : "s")} at {UsInches(inches)} - IRC Table {(below ? "P3005.4.2" : "P3005.4.1")} takes {most:0} on {as_}{(bigger > 0 ? $"; {UsInches(bigger)} carries them" : string.Empty)}");
        }

        if (load.Toward is { } next && network.Loads.ContainsKey(next) && document.FindType<PipeType>(next.TypeId) is not null)
        {
            var onward = UsNominal(Bore(document, next));
            var closetBend = load.Wcs == 1 && load.Fittings == 1 && network.FirstPipe.Values.Contains(pipe) && Math.Abs(inches - 4) < 0.01 && Math.Abs(onward - 3) < 0.01;
            if (onward < inches - 0.01 && !closetBend && shrunk.Add(next))
                yield return new MepProblem(next, $"it is {UsInches(onward)}, smaller than the {UsInches(inches)} drain running into it - the IRC never makes a drain smaller in the way it flows (P3005.4)");
        }
    }

    /// <summary>
    /// Cleanouts on a US building drain, as IRC P3005.2 asks: along each run from its head to the
    /// sewer, no more than 100 ft apart (P3005.2.1); one at each change of direction over 45°, each
    /// covering the changes in the next 40 ft of it (P3005.2.4); and one where it leaves the building
    /// for the sewer, or within 10 ft upstream of there (P3005.2.3). A rodding eye, an access fitting
    /// or a chamber is one; so is a fixture's trap where a stack or a branch comes down to the head
    /// of a drain (P3005.2.10.1).
    /// </summary>
    private static IEnumerable<MepProblem> UsCleanouts(BimDocument document, PipeNetwork network, IReadOnlyList<Component> accesses)
    {
        var drains = network.Loads.Where(entry => BelowGround(document, entry.Key)).ToDictionary(entry => entry.Key, entry => entry.Value);
        if (drains.Count == 0) yield break;
        const double Apart = 100 * Units.MillimetresPerFoot, Covers = 40 * Units.MillimetresPerFoot, Junction = 10 * Units.MillimetresPerFoot;

        bool Cleanout(Point3D where) => accesses.Any(access => access.Location.DistanceTo(new Point2D(where.X, where.Y)) <= PipeNetworks.Reach);
        static bool Same(Point3D a, Point3D b) => Math.Abs(a.X - b.X) <= PipeNetworks.Touch && Math.Abs(a.Y - b.Y) <= PipeNetworks.Touch && Math.Abs(a.Z - b.Z) <= PipeNetworks.Touch;
        int Into(Point3D node) => drains.Values.Count(load => Same(load.Near, node));
        static (Point2D Up, Point2D Down) Plan(PipeLoad load) => (new Point2D(load.Far.X, load.Far.Y), new Point2D(load.Near.X, load.Near.Y));

        // Where a drain leaves the building: where it crosses an outside wall of the lowest storey, so far along it from its upstream end.
        var lowest = document.Levels.OrderBy(level => level.Elevation).Select(level => (Guid?)level.Id).FirstOrDefault();
        var outside = document.Walls.Where(wall => wall.LevelId == lowest && document.GetWallType(wall)?.Function == WallFunction.Exterior).ToList();
        double? Leaves(PipeLoad load)
        {
            var (up, down) = Plan(load);
            if (up.DistanceTo(down) < 1) return null;
            foreach (var wall in outside)
                if (Line2D.TryIntersect(Line2D.Through(up, down), Line2D.Through(wall.Start, wall.End), out var at)
                    && Line2D.DistanceFromSegment(at, up, down) < 1 && Line2D.DistanceFromSegment(at, wall.Start, wall.End) < 1)
                    return up.DistanceTo(at);
            return null;
        }

        var reported = new HashSet<Pipe>();
        foreach (var (head, start) in drains.Where(entry => Into(entry.Value.Far) == 0))
        {
            // Along the run from its head, in plan: where its cleanouts are, where it turns, where it leaves the building.
            var fromAbove = network.Loads.Any(entry => !BelowGround(document, entry.Key) && Same(entry.Value.Near, start.Far));
            var cleanouts = new List<double>();
            if (fromAbove || Cleanout(start.Far)) cleanouts.Add(0);
            var pieces = new List<(Pipe Pipe, double From, double To)>();
            var turns = new List<(Pipe Pipe, double At, double Turn)>();
            double? leaving = null;
            var along = 0.0;
            Pipe? previous = null;
            for (Pipe? pipe = head; pipe is not null && drains.TryGetValue(pipe, out var here) && pieces.Count < 10_000; previous = pipe, pipe = here.Toward)
            {
                if (previous is not null)
                {
                    if (Cleanout(here.Far)) cleanouts.Add(along);
                    if (Turn(drains[previous], here) is var turn and > 45) turns.Add((pipe, along, turn));
                }

                var (up, down) = Plan(here);
                if (leaving is null && Leaves(here) is { } crossing) leaving = along + crossing;
                pieces.Add((pipe, along, along + up.DistanceTo(down)));
                along += up.DistanceTo(down);
            }

            if (previous is not null && Cleanout(drains[previous].Near)) cleanouts.Add(along);
            Pipe? PieceAt(double at) => pieces.FirstOrDefault(piece => at >= piece.From - 1 && at <= piece.To + 1).Pipe;

            // No more than 100 ft between cleanouts, counting from the head.
            var marks = new[] { 0.0 }.Concat(cleanouts).Append(along).Distinct().OrderBy(mark => mark).ToList();
            for (var i = 0; i + 1 < marks.Count; i++)
                if (marks[i + 1] - marks[i] > Apart + 1 && PieceAt(marks[i] + Apart) is { } far && reported.Add(far))
                    yield return new MepProblem(far, $"{Units.Run(marks[i + 1] - marks[i], "0.0")} of building drain with no cleanout along it - IRC P3005.2.1 spaces them 100 ft{Units.MetricAside("30.5 m")} apart at most");

            // A cleanout at each turn over 45°, or one in the 40 ft before it.
            foreach (var (pipe, at, turn) in turns)
                if (!cleanouts.Any(mark => mark <= at + 1 && at - mark <= Covers + 1) && reported.Add(pipe))
                    yield return new MepProblem(pipe, $"it turns {turn:0}° with no cleanout there or in the 40 ft{Units.MetricAside("12.2 m")} before it - IRC P3005.2.4 asks one at a change of direction over 45°");

            // One where it leaves the building for the sewer, or within 10 ft upstream - or at the junction just outside.
            if (leaving is { } exit && !cleanouts.Any(mark => mark <= exit + 1000 && exit - mark <= Junction + 1) && PieceAt(exit) is { } wall && reported.Add(wall))
                yield return new MepProblem(wall, $"no cleanout where it leaves the building - IRC P3005.2.3 asks one at the junction of the building drain and the sewer, or within 10 ft{Units.MetricAside("3 m")} upstream of it");
        }
    }

    /// <summary>
    /// The first opening into the building - a window or door in an outside wall, not a door between rooms - within 3 m of a vent's
    /// top in plan whose head is less than 900 mm under it (Approved Document H 1.23, 1.31); null where there is none.
    /// </summary>
    private static (string Name, double Reach, double Head)? OpeningBelow(BimDocument document, Point2D at, double top)
    {
        foreach (var opening in document.Openings)
        {
            if (document.Find<Wall>(opening.HostWallId) is not { } wall || document.FindType<OpeningType>(opening.TypeId) is not { } type) continue;
            if (document.GetWallType(wall)?.Function != WallFunction.Exterior && document.FindType<CurtainWallType>(wall.TypeId) is null) continue;
            var reach = Math.Max(0, opening.GetCentre(wall).DistanceTo(at) - opening.WidthOf(type) / 2);
            var head = (document.FindLevel(opening.LevelId)?.Elevation ?? 0) + wall.BaseOffset + opening.SillHeight + opening.HeightOf(type);
            if (reach < 3000 && top < head + 900) return (string.IsNullOrEmpty(opening.Mark) ? type.Name : opening.Mark, reach, head);
        }

        return null;
    }

    // ---- pumped drainage and basements ----------------------------------------------------------------------------------------

    /// <summary>A day's foul discharge from a home, litres a head: Approved Document H 2.39.</summary>
    public const double DailyFlowPerHead = 150;

    /// <summary>
    /// The rising mains on a drainage system: from each pumping station on it - its rising main's connector - on toward the outfall while
    /// the pipes carry nothing but what it pumps.
    /// </summary>
    private static HashSet<Pipe> RisingMain(BimDocument document, PipeNetwork network)
    {
        var rising = new HashSet<Pipe>();
        foreach (var (pump, first) in network.FirstPipe.Where(entry => document.FindType<ComponentType>(entry.Key.TypeId)?.Form == ComponentForm.PumpingStation))
            for (Pipe? pipe = first; pipe is not null && network.Loads.TryGetValue(pipe, out var load) && load.Fittings == 1 && rising.Add(pipe); pipe = load.Toward)
            {
            }

        return rising;
    }

    /// <summary>The pipes from a fitting back to its system's source.</summary>
    public static IEnumerable<Pipe> PathOf(PipeNetwork network, Component fitting)
    {
        var steps = 0;
        for (Pipe? pipe = network.FirstPipe.GetValueOrDefault(fitting); pipe is not null && network.Loads.TryGetValue(pipe, out var load) && steps++ < 10_000; pipe = load.Toward)
            yield return pipe;
    }

    /// <summary>Whether a fitting is in a basement: on a storey a metre or more below the ground floor - the project's base - or in a room called a basement or cellar.</summary>
    public static bool InBasement(BimDocument document, Component fitting) =>
        (document.FindLevel(fitting.LevelId)?.Elevation ?? 0) <= -1000
        || RoomsOf.Of(document, fitting) is { } room && (room.Name.Contains("basement", StringComparison.OrdinalIgnoreCase) || room.Name.Contains("cellar", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The day's inflow to a pumping station from the appliances draining to it, litres (Approved Document H 2.39): 150 l a head a day for each
    /// home - its heads its bedspaces, by its beds - pro rata where only some of a home's appliances drain to it, by how many. The rooms named
    /// into dwellings are each a home; rooms of none, the house. Null where no appliance drains to it.
    /// </summary>
    public static (double Litres, int Heads, string Said)? DailyInflow(BimDocument document, IEnumerable<Component> pumped)
    {
        static bool Appliance(BimDocument document, Component piece) => document.FindType<ComponentType>(piece.TypeId) is { } type && TrapSize(type.Form) > 0;
        var draining = pumped.Where(piece => Appliance(document, piece)).ToList();
        if (draining.Count == 0) return null;

        using var outlines = new RoomsOf.Outlines();
        var homes = document.All<Component>().GroupBy(piece => Dwellings.Of(document, piece), StringComparer.OrdinalIgnoreCase).ToDictionary(group => group.Key, group => group.ToList(), StringComparer.OrdinalIgnoreCase);
        var litres = 0.0;
        var heads = 0;
        var said = new List<string>();
        foreach (var home in draining.GroupBy(piece => Dwellings.Of(document, piece), StringComparer.OrdinalIgnoreCase).OrderBy(group => group.Key, NaturalOrder.Instance))
        {
            var pieces = homes.GetValueOrDefault(home.Key) ?? new List<Component>();
            var bedspaces = Kitchens.Bedspaces(document, pieces);
            var all = pieces.Count(piece => Appliance(document, piece));
            var share = all == 0 ? 1 : Math.Min(1, home.Count() / (double)all);
            litres += bedspaces * DailyFlowPerHead * share;
            heads += bedspaces;
            var who = home.Key.Length > 0 ? $"{home.Key} " : string.Empty;
            said.Add(share < 1 - 1e-9
                ? $"{who}{bedspaces} bedspace{(bedspaces == 1 ? string.Empty : "s")}, {home.Count()} of its {all} appliances pumped"
                : $"{who}{bedspaces} bedspace{(bedspaces == 1 ? string.Empty : "s")}");
        }

        return (litres, heads, string.Join("; ", said));
    }

    // ---- branch ventilating pipes ---------------------------------------------------------------------------------------------

    /// <summary>How near its trap a branch ventilating pipe joins the discharge pipe, mm (Approved Document H 1.22).</summary>
    public const double VentReach = 750;

    /// <summary>A branch ventilating pipe: its pipes in order from where it leaves the discharge pipework - its foot - to where it ends.</summary>
    private sealed record VentRun(IReadOnlyList<Pipe> Pipes, Point3D Foot, Point3D Top);

    private static double Apart(Point3D a, Point3D b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));

    /// <summary>
    /// A ventilating stack: ventilating pipes joined to a discharge stack under its lowest branch - and perhaps at each storey, and to other stacks - rising to the stack again over
    /// its highest, or into the open air. Its bore the least from its foot to its top.
    /// </summary>
    private sealed record VentStack(IReadOnlyList<Pipe> Pipes, IReadOnlyList<(StackRun Run, Point3D At)> Joints, Point3D Foot, Point3D Top, double Bore);

    /// <summary>A foul system's stacks, its branch ventilating pipes and its ventilating stacks, each stack told the one beside it.</summary>
    private static (IReadOnlyList<StackRun> Stacks, List<VentRun> Branches, List<VentStack> VentStacks) Ventilated(BimDocument document, PipeNetwork network)
    {
        var stacks = RunsOf(document, network);
        var (branches, ventStacks) = VentRuns(document, network, stacks);
        foreach (var vent in ventStacks)
            foreach (var joined in vent.Joints.GroupBy(joint => joint.Run))
                if (joined.Min(joint => joint.At.Z) <= joined.Key.Branches.Select(branch => branch.At.Z).DefaultIfEmpty(joined.Key.Top).Min() + PipeNetworks.Touch)
                    joined.Key.VentBore = Math.Max(joined.Key.VentBore, vent.Bore);
        return (stacks, branches, ventStacks);
    }

    /// <summary>
    /// A system's ventilating pipes, those meeting end to end taken together: from each place they join a branch, a branch ventilating pipe's run up to the highest loose end; and,
    /// where they join a stack under that, a ventilating stack - joined to the stack itself, or to the crown of its lowest branch, of 75 or more, away from any trap (Approved
    /// Document H A9). Pipes joining no discharge pipe are left out.
    /// </summary>
    private static (List<VentRun> Branches, List<VentStack> Stacks) VentRuns(BimDocument document, PipeNetwork network, IReadOnlyList<StackRun> stacks)
    {
        var vents = PipeNetworks.PipesOf(document, network.System).Where(pipe => pipe.Vent).ToList();
        var runs = new List<VentRun>();
        var ventStacks = new List<VentStack>();
        if (vents.Count == 0) return (runs, ventStacks);
        var drained = network.Loads.Values.SelectMany(load => new[] { load.Near, load.Far }).ToList();
        bool OnDischarge(Point3D point) => drained.Any(node => Apart(node, point) <= PipeNetworks.Touch);
        var ends = vents.ToDictionary(pipe => pipe, pipe => pipe.Ends(document));
        bool Meet(Point3D a, Point3D b) => Apart(a, b) <= PipeNetworks.Touch;

        // The stack a point is on: an end of one of its pipes - or the crown of its lowest branch, of 75 or more and further from every trap than a branch's own vent joins.
        StackRun? StackAt(Point3D point) =>
            stacks.FirstOrDefault(run => run.Pipes.Any(pipe => network.Loads[pipe] is var load && (Meet(load.Near, point) || Meet(load.Far, point))))
            ?? stacks.FirstOrDefault(run => run.Branches.Count > 0 && run.Branches.MinBy(branch => branch.At.Z) is var lowest && Bore(document, lowest.Pipe) >= 75 - 1
                                            && Meet(network.Loads[lowest.Pipe].Far, point) && Served(network, point).All(entry => entry.From > VentReach + 1));

        var left = vents.ToHashSet();
        while (left.Count > 0)
        {
            // Those meeting end to end.
            var group = new List<Pipe> { left.First() };
            left.Remove(group[0]);
            for (var i = 0; i < group.Count; i++)
            {
                var (a, b) = ends[group[i]];
                foreach (var other in left.Where(other => Meet(ends[other].Start, a) || Meet(ends[other].Start, b) || Meet(ends[other].End, a) || Meet(ends[other].End, b)).ToList())
                {
                    group.Add(other);
                    left.Remove(other);
                }
            }

            // Its loose ends: met by no other of its pipes. Its top the highest, or the other where only one is on the discharge pipework; its feet the rest on that.
            var loose = group.SelectMany(pipe => new[] { ends[pipe].Start, ends[pipe].End })
                .Where(point => group.Count(pipe => Meet(ends[pipe].Start, point) || Meet(ends[pipe].End, point)) == 1).OrderBy(point => point.Z).ToList();
            var joints = loose.Where(OnDischarge).ToList();
            if (joints.Count == 0 || loose.Count < 2) continue;
            var top = joints.Count == 1 ? loose.Last(point => !Meet(point, joints[0])) : loose[^1];

            // The pipes from a place on it up to its top, in order.
            List<Pipe> Way(Point3D from)
            {
                var queue = new Queue<(Point3D At, List<Pipe> Pipes)>(new[] { (from, new List<Pipe>()) });
                var been = new HashSet<Pipe>();
                while (queue.Count > 0)
                {
                    var (at, way) = queue.Dequeue();
                    if (way.Count > 0 && Meet(at, top)) return way;
                    foreach (var next in group.Where(pipe => (Meet(ends[pipe].Start, at) || Meet(ends[pipe].End, at)) && been.Add(pipe)))
                        queue.Enqueue((Meet(ends[next].Start, at) ? ends[next].End : ends[next].Start, way.Append(next).ToList()));
                }

                return new List<Pipe>();
            }

            var onStacks = new List<(StackRun Run, Point3D At)>();
            foreach (var foot in joints.Where(joint => !Meet(joint, top)))
                if (StackAt(foot) is { } stack) onStacks.Add((stack, foot));
                else if (Way(foot) is { Count: > 0 } way) runs.Add(new VentRun(way, foot, top));

            if (onStacks.Count == 0) continue;
            var lowest = onStacks.MinBy(joint => joint.At.Z).At;
            if (Way(lowest) is not { Count: > 0 } up) continue;
            if (StackAt(top) is { } back) onStacks.Add((back, top));
            ventStacks.Add(new VentStack(up, onStacks, lowest, top, up.Min(pipe => Bore(document, pipe))));
        }

        return (runs, ventStacks);
    }

    /// <summary>The fittings a vent's foot is on the discharge pipework of, each with how far along it from its trap, mm.</summary>
    private static List<(Component Fitting, double From)> Served(PipeNetwork network, Point3D foot)
    {
        var on = new List<(Component, double)>();
        foreach (var (fitting, first) in network.FirstPipe)
        {
            if (!network.Loads.TryGetValue(first, out var at)) continue;
            if (Apart(at.Far, foot) <= PipeNetworks.Touch)
            {
                on.Add((fitting, 0));
                continue;
            }

            var from = 0.0;
            for (Pipe? pipe = first; pipe is not null && network.Loads.TryGetValue(pipe, out var load) && from < 1e7; pipe = load.Toward)
            {
                from += pipe.Length;
                if (Apart(load.Near, foot) > PipeNetworks.Touch) continue;
                on.Add((fitting, from));
                break;
            }
        }

        return on;
    }

    /// <summary>A fitting's branch, from its trap until it meets a stack, a drain or another branch - as the branch checks take it.</summary>
    private static List<Pipe> BranchOf(BimDocument document, PipeNetwork network, Component fitting)
    {
        var branch = new List<Pipe>();
        for (Pipe? pipe = network.FirstPipe.GetValueOrDefault(fitting); pipe is not null && network.Loads.TryGetValue(pipe, out var load) && load.Fittings == 1 && !BelowGround(document, pipe) && branch.Count < 10_000; pipe = load.Toward)
        {
            branch.Add(pipe);
            if (load.NearJoins > 2) break;
        }

        return branch;
    }

    /// <summary>
    /// Branch ventilating pipes as Approved Document H has them (1.20 to 1.24): joined to the discharge pipe within 750 mm of the trap;
    /// rising all the way; ending at the stack above the highest spillover level of the appliances it serves - taken as their tops - or in
    /// the open air 900 mm above any opening within 3 m, or closed inside with an air admittance valve; 25 mm at least, 32 where the branch
    /// is longer than 15 m or has more than five bends.
    /// </summary>
    private static IEnumerable<MepProblem> VentProblems(BimDocument document, PipeNetwork network, IReadOnlyList<VentRun> runs,
        IReadOnlyDictionary<VentRun, List<(Component Fitting, double From)>> served, IReadOnlyList<Component> valves)
    {
        var sloped = new HashSet<Pipe>();
        var ended = new List<Point3D>();
        foreach (var run in runs)
        {
            var vent = run.Pipes[0];
            var on = served[run];
            var near = on.Where(entry => entry.From <= VentReach + 1).Select(entry => entry.Fitting).ToList();
            if (on.Count > 0 && near.Count == 0)
            {
                var nearest = on.MinBy(entry => entry.From);
                yield return new MepProblem(vent, $"it joins the discharge pipe {Units.Metres(nearest.From, "0.00")} from the trap of {document.FindType<ComponentType>(nearest.Fitting.TypeId)?.Name ?? "its appliance"} - Approved Document H (1.22) joins a branch ventilating pipe within 750 mm of the trap");
            }

            // Rising all the way from the discharge pipe.
            if (Level(document, run.Pipes, run.Foot) is var (pipe, falls) && sloped.Add(pipe))
                yield return new MepProblem(pipe, $"it {(falls ? "falls" : "runs level")} along its {Units.Metres(pipe.Length, "0.00")} away from the discharge pipe - Approved Document H (1.22) lays a branch ventilating pipe on a continuous incline up from it");

            // Its size, by the branches it serves.
            var branches = near.Select(fitting => BranchOf(document, network, fitting)).ToList();
            var bends = branches.Select(branch => branch.Zip(branch.Skip(1), (a, b) => (a, b)).Count(pair => Turns(document, pair.a, pair.b))).DefaultIfEmpty(0).Max();
            var longest = branches.Select(branch => branch.Sum(pipe => pipe.Length)).DefaultIfEmpty(0).Max();
            var least = longest > 15000 || bends > 5 ? 32 : 25;
            var bore = run.Pipes.Min(pipe => Bore(document, pipe));
            if (bore < least - 1)
                yield return new MepProblem(vent, least == 32
                    ? $"a branch ventilating pipe of {bore:0} - Approved Document H (1.24) asks 32 at least where the branch is longer than 15 m or has more than five bends"
                    : $"a branch ventilating pipe of {bore:0} - Approved Document H (1.24) asks 25 at least");

            // Where it ends: at the stack above the appliances' spillover, closed with an air admittance valve, or open to the air outside.
            var spillover = near.Select(fitting => document.FindType<ComponentType>(fitting.TypeId) is { } type ? ComponentHosting.BaseElevation(document, fitting, type) + type.Height : double.MinValue).DefaultIfEmpty(double.MinValue).Max();
            if (StackUnder(document, network, run.Top) is not null)
            {
                if (run.Top.Z < spillover - 0.5)
                    yield return new MepProblem(vent, $"it joins the stack {Units.Metres(spillover - run.Top.Z, "0.00")} below the spillover level of the appliance it serves - Approved Document H (1.22) joins it above the highest");
                continue;
            }

            if (ended.Any(point => Apart(point, run.Top) <= PipeNetworks.Touch)) continue;
            ended.Add(run.Top);
            var sharing = runs.Where(other => Apart(other.Top, run.Top) <= PipeNetworks.Touch);
            var flow = sharing.Sum(other => network.Loads.Values.FirstOrDefault(load => Apart(load.Far, other.Foot) <= PipeNetworks.Touch) is { } load ? Flow(SystemKind.Foul, load) ?? 0 : 0);
            foreach (var problem in Ending(document, vent, run.Top, valves, flow, BranchAir, "a branch ventilating pipe", "to the stack above the spillover level")) yield return problem;
        }
    }

    /// <summary>The stack's upright pipe a ventilating pipe's top joins; null where it ends anywhere else.</summary>
    private static Pipe? StackUnder(BimDocument document, PipeNetwork network, Point3D top) =>
        network.Loads.Keys.FirstOrDefault(pipe => pipe.Upright && pipe.Start.DistanceTo(new Point2D(top.X, top.Y)) <= Bore(document, pipe) / 2 + 50
                                                  && top.Z >= Math.Min(pipe.Ends(document).Start.Z, pipe.Ends(document).End.Z) - PipeNetworks.Touch
                                                  && top.Z <= Math.Max(pipe.Ends(document).Start.Z, pipe.Ends(document).End.Z) + PipeNetworks.Touch);

    /// <summary>The first of a ventilating pipe's lengths that does not rise, going up from its foot, and whether it falls; null where each does.</summary>
    private static (Pipe Pipe, bool Falls)? Level(BimDocument document, IReadOnlyList<Pipe> way, Point3D foot)
    {
        var at = foot;
        foreach (var pipe in way)
        {
            var (start, end) = pipe.Ends(document);
            var (from, to) = Apart(start, at) <= PipeNetworks.Touch ? (start, end) : (end, start);
            if (!pipe.Upright && to.Z <= from.Z + 0.5) return (pipe, to.Z < from.Z - 0.5);
            at = to;
        }

        return null;
    }

    /// <summary>What is wanting where a ventilating pipe ends away from the stack: closed with a valve letting in too little, open inside the building, or too near an opening over it.</summary>
    private static IEnumerable<MepProblem> Ending(BimDocument document, Pipe vent, Point3D end, IReadOnlyList<Component> valves, double flow, double times, string what, string back)
    {
        var top = new Point2D(end.X, end.Y);
        if (ValveAt(document, valves, top, end.Z) is { } valve)
        {
            foreach (var problem in ValveProblems(document, valve, flow, times, StoreysOf(document))) yield return problem;
            yield break;
        }

        if (RoofOver(document, top) is { } under && end.Z < under + 150)
            yield return new MepProblem(vent, $"it ends inside the building, open - Approved Document H (1.20, 1.22) takes {what} {back}, out to the open air, or closes it with an air admittance valve");
        else if (OpeningBelow(document, top, end.Z) is { } opening)
            yield return new MepProblem(vent, $"it finishes {Units.Metres(end.Z - opening.Head, "0.00")} above the head of {opening.Name}, {Units.Metres(opening.Reach, "0.0")} away - Approved Document H (1.23) takes {what} open to the air 900 mm above any opening within 3 m");
    }

    /// <summary>
    /// Ventilating stacks as Approved Document H has them: joined to the discharge stack under its lowest branch and over the bend at its foot, or to the crown of that branch
    /// where it is 75 or more (A9); 32 mm at least where the building is homes of ten storeys or fewer, 50 in any other (A8, 1.29); rising to the stack over its highest
    /// branch, or to the open air.
    /// </summary>
    private static IEnumerable<MepProblem> VentStackProblems(BimDocument document, PipeNetwork network, IReadOnlyList<VentStack> vents, IReadOnlyList<Component> valves)
    {
        foreach (var vent in vents)
        {
            var foot = vent.Joints.MinBy(joint => joint.At.Z);
            var lowest = foot.Run.Branches.Select(branch => branch.At.Z).DefaultIfEmpty(double.MaxValue).Min();
            if (foot.At.Z > lowest + PipeNetworks.Touch)
                yield return new MepProblem(vent.Pipes[0], $"it joins the stack {Units.Metres(foot.At.Z - lowest, "0.00")} over its lowest branch - Approved Document H (A9) joins a ventilating stack's foot under the lowest branch and over the bend, or to the crown of that branch where it is 75 or more");

            if (Level(document, vent.Pipes, vent.Foot) is var (pipe, falls))
                yield return new MepProblem(pipe, $"it {(falls ? "falls" : "runs level")} along its {Units.Metres(pipe.Length, "0.00")} up from the foot of a ventilating stack - Approved Document H (1.22) lays a ventilating pipe on a continuous incline up from the discharge pipe");

            var storeys = StoreysOf(document);
            var least = storeys <= 10 && vent.Joints.All(joint => joint.Run.Load.Frequency <= 0) ? 32 : 50;
            if (vent.Bore < least - 1)
                yield return new MepProblem(vent.Pipes[0], $"a ventilating stack of {vent.Bore:0} - Approved Document H ({(least == 32 ? "A8) asks 32 at least in a building of homes up to 10 storeys" : "1.29) asks 50 at least")}");

            if (StackUnder(document, network, vent.Top) is not null)
            {
                var highest = vent.Joints.Where(joint => Apart(joint.At, vent.Top) <= PipeNetworks.Touch).Select(joint => joint.Run.WetTop).DefaultIfEmpty(double.MinValue).Max();
                if (vent.Top.Z < highest - PipeNetworks.Touch)
                    yield return new MepProblem(vent.Pipes[0], $"it joins the stack again {Units.Metres(highest - vent.Top.Z, "0.00")} under its highest branch - Approved Document H (1.22) joins a ventilating pipe over the highest appliance's spillover level, or takes it out to the open air");
                continue;
            }

            var flow = vent.Joints.Select(joint => Flow(SystemKind.Foul, joint.Run.Lowest.Load) ?? 0).DefaultIfEmpty(0).Max();
            foreach (var problem in Ending(document, vent.Pipes[0], vent.Top, valves, flow, StackAir, "a ventilating stack", "to the stack over its highest branch")) yield return problem;
        }
    }

    /// <summary>Whether one pipe turns from the last by more than 10° - a bend between them.</summary>
    private static bool Turns(BimDocument document, Pipe a, Pipe b)
    {
        var (a0, a1) = a.Ends(document);
        var (b0, b1) = b.Ends(document);
        var (ux, uy, uz) = (a1.X - a0.X, a1.Y - a0.Y, a1.Z - a0.Z);
        var (vx, vy, vz) = (b1.X - b0.X, b1.Y - b0.Y, b1.Z - b0.Z);
        var lengths = Math.Sqrt(ux * ux + uy * uy + uz * uz) * Math.Sqrt(vx * vx + vy * vy + vz * vz);
        if (lengths < 1e-9) return false;
        var cos = Math.Abs(ux * vx + uy * vy + uz * vz) / lengths;
        return cos < Math.Cos(10 * Math.PI / 180);
    }

    /// <summary>
    /// Access to the drains: along each run from its head to the outfall, an access point at its
    /// head, at each bend, change of gradient or of size (Approved Document H 2.49), and no further
    /// apart than Table 13.
    /// </summary>
    private static IEnumerable<MepProblem> Access(BimDocument document, PipeNetwork network, IReadOnlyList<Component> accesses, IReadOnlySet<Pipe>? rising = null)
    {
        // A rising main is no gravity drain to be rodded: where it discharges into one, that drain's head wants its chamber.
        var drains = network.Loads.Where(entry => BelowGround(document, entry.Key) && rising?.Contains(entry.Key) != true).ToDictionary(entry => entry.Key, entry => entry.Value);
        if (drains.Count == 0) yield break;

        AccessClass? At(Point3D where)
        {
            var plan = new Point2D(where.X, where.Y);
            var near = accesses.Where(access => access.Location.DistanceTo(plan) <= PipeNetworks.Reach).OrderBy(access => access.Location.DistanceTo(plan)).FirstOrDefault();
            if (near is null) return null;
            var depth = Levels(document, near) is { } levels ? levels.Cover - levels.Invert : 0;
            return ClassOf(document, near, depth);
        }

        static bool Same(Point3D a, Point3D b) => Math.Abs(a.X - b.X) <= PipeNetworks.Touch && Math.Abs(a.Y - b.Y) <= PipeNetworks.Touch && Math.Abs(a.Z - b.Z) <= PipeNetworks.Touch;

        // How many drains come into each node from upstream: two or more, a junction.
        int Into(Point3D node) => drains.Values.Count(load => Same(load.Near, node));

        // The heads: drains nothing below ground comes into. One a stack or branch comes down into is the start of the drain.
        var reported = new HashSet<Pipe>();
        foreach (var (head, load) in drains.Where(entry => Into(entry.Value.Far) == 0))
        {
            var fromAbove = network.Loads.Any(entry => !BelowGround(document, entry.Key) && Same(entry.Value.Near, load.Far));
            var last = At(load.Far) ?? (fromAbove ? AccessClass.Start : (AccessClass?)null);
            if (last is null && reported.Add(head))
                yield return new MepProblem(head, "no access at the head of the drain - Approved Document H (2.49) asks a rodding eye or a chamber there");

            var run = 0.0;
            Pipe? previous = null;
            PipeLoad? final = null;
            for (Pipe? pipe = head; pipe is not null && drains.TryGetValue(pipe, out var here); previous = pipe, pipe = here.Toward)
            {
                final = here;
                // At the pipe's upstream end: a bend, a change of gradient or of size wants access there.
                if (previous is not null)
                {
                    var before = drains[previous];
                    var access = At(here.Far);
                    var turn = Turn(before, here);
                    var change = Math.Abs(Fall(before) - Fall(here));
                    var resized = Math.Abs(Bore(document, previous) - Bore(document, pipe)) > 1;
                    if (access is null && (turn > 10 || (double.IsFinite(change) && change > 2) || resized) && reported.Add(pipe))
                        yield return new MepProblem(pipe, $"{(turn > 10 ? $"it turns {turn:0}°" : resized ? "it changes size" : "its gradient changes")} with no access point there - Approved Document H (2.49, 2.19) asks one at every bend, change of gradient and change of size");

                    var junction = Into(here.Far) >= 2;
                    var point = access ?? (junction ? AccessClass.Junction : (AccessClass?)null);
                    if (point is { } reached)
                    {
                        if (last is { } from && Spacing(from, reached) is { } most && run > most * 1000 + 1 && reported.Add(pipe))
                            yield return new MepProblem(pipe, $"{Units.Metres(run, "0.0")} of drain from {Name(from)} to {Name(reached)} - Approved Document H (Table 13) allows {most:0} m");
                        if (access is { } kept) { last = kept; run = 0; }
                    }
                }

                run += pipe.Length;
            }

            // The last length, to the chamber where the drain leaves - at the boundary, by the sewer.
            if (previous is not null && final is not null && At(final.Near) is { } leaving && last is { } fromLast
                && Spacing(fromLast, leaving) is { } furthest && run > furthest * 1000 + 1 && reported.Add(previous))
                yield return new MepProblem(previous, $"{Units.Metres(run, "0.0")} of drain from {Name(fromLast)} to {Name(leaving)} - Approved Document H (Table 13) allows {furthest:0} m");
        }
    }

    /// <summary>How far a drain turns in plan from one pipe to the next, degrees.</summary>
    private static double Turn(PipeLoad upstream, PipeLoad downstream)
    {
        var a = new Vector2D(upstream.Near.X - upstream.Far.X, upstream.Near.Y - upstream.Far.Y);
        var b = new Vector2D(downstream.Near.X - downstream.Far.X, downstream.Near.Y - downstream.Far.Y);
        if (a.Length < 1 || b.Length < 1) return 0;
        var cos = Math.Clamp((a.X * b.X + a.Y * b.Y) / (a.Length * b.Length), -1, 1);
        return Math.Acos(cos) * 180 / Math.PI;
    }
}
