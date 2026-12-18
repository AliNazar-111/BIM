using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;

namespace BIMDesigner.Core.Mep;

/// <summary>
/// Cables of one kind in a carrier (round 245): how many, what each takes up of its section, mm², how far across it is, whether it is a single conductor with no sheath
/// of its own, and the size of its conductor, mm², where it is one.
/// </summary>
public sealed record CarriedCable(MepSystem? Circuit, string Name, int Count, double Area, double Across, bool Single, double Conductor = 0);

/// <summary>
/// How full a carrier is of its cables: what they take and what may be taken, by the rule named - and what is wrong where they do not go in it.
/// </summary>
public sealed record CableFill(IReadOnlyList<CarriedCable> Cables, double Used, double Allowed, string Said, string? Wrong)
{
    public double Share => Allowed > 0 ? Used / Allowed : Used > 0 ? double.PositiveInfinity : 0;
}

/// <summary>
/// What cables a conduit, trunking, wireway or cable tray holds, and how full they make it (round 245).
///
/// The cables are those of the circuits it carries, as each is designed: single-core cables a line, a neutral and a protective conductor - a ring's six, a three-phase
/// circuit's five; twin and earth and armoured cable one, a ring's two; in the US THWN-2 conductors with one grounding conductor for all of them, the largest circuit's
/// (NEC 250.122(C)), or NM-B.
///
/// In the UK, the On-Site Guide's Appendix E: each single-core cable has a factor, and each conduit one by its size, how long it is between boxes and its bends; the
/// cables' factors sum to no more than the conduit's. For a straight conduit up to 3 m its Tables E1 and E2; for a longer one or one with bends E3 and E4 - whose figures
/// are the closed forms below, rounded, as every one of them checked is; for trunking E5 and E6, whose factors are the cables' largest sections and 45% of the
/// trunking's inside. Where a cable is not in its tables, the cables take 35% of a conduit's bore at most, or 45% of trunking's inside. On a tray, ladder or basket the
/// cables lie side by side in one layer, as Table 4C1 rates them.
///
/// In the US, NEC Chapter 9: one conductor 53% of a conduit's bore, two 31%, more 40% (Table 1), in a nipple of 24 in or less 60% (Note 4); a flat cable taken as round
/// on its wider side (Note 9); a wireway 20% (376.22(A)); a cable tray of multiconductor cables 7 in² for each 6 in of a ladder's or ventilated trough's width and 5.5 of
/// a solid bottom's (Table 392.22(A), columns 1 and 3).
/// </summary>
public static class CableFills
{
    private const double SquareInch = Units.MillimetresPerInch * Units.MillimetresPerInch;

    // ---- the cables ------------------------------------------------------------------------------------

    // A single-core cable's overall section, mm²: the On-Site Guide's trunking factors (Table E5, stranded), which are it; 1.0 mm² by its makers.
    private static readonly (double Size, double Section)[] UkSingles =
        { (1.0, 6.6), (1.5, 8.6), (2.5, 12.6), (4, 16.6), (6, 21.2), (10, 35.3), (16, 47.8), (25, 73.9) };

    // Flat twin and earth (6242Y) overall, mm, the upper limits its makers give.
    private static readonly (double Size, double Width, double Height)[] TwinAndEarth =
        { (1.0, 8.6, 4.7), (1.5, 9.6, 5.4), (2.5, 11.5, 6.2), (4, 13.0, 7.2), (6, 15.0, 8.0), (10, 19.0, 9.6), (16, 22.5, 11.0) };

    // Steel wire armoured cable's overall diameter, mm (BS 5467, its makers' approximate figures).
    private static readonly (double Size, double Three, double Five)[] Armoured =
        { (1.5, 12.6, 14.3), (2.5, 14.1, 16.1), (4, 15.3, 17.8), (6, 16.6, 20.0), (10, 19.5, 22.9), (16, 21.6, 26.6), (25, 26.7, 31.5) };

    // THHN/THWN-2 conductors' sections (Chapter 9, Table 5), in².
    private static readonly Dictionary<string, double> Thwn = new()
        { ["14 AWG"] = 0.0097, ["12 AWG"] = 0.0133, ["10 AWG"] = 0.0211, ["8 AWG"] = 0.0366, ["6 AWG"] = 0.0507, ["4 AWG"] = 0.0824 };

    // NM-B cable overall, in, its makers' figures: with two conductors and a ground, and with three - round from 8 AWG; 4 AWG taken a size over 6.
    private static readonly Dictionary<string, (double Width2, double Height2, double Width3, double Height3)> NmB = new()
    {
        ["14 AWG"] = (0.372, 0.176, 0.478, 0.176), ["12 AWG"] = (0.422, 0.190, 0.524, 0.190), ["10 AWG"] = (0.505, 0.218, 0.630, 0.220),
        ["8 AWG"] = (0.628, 0.278, 0.585, 0.585), ["6 AWG"] = (0.700, 0.314, 0.672, 0.672), ["4 AWG"] = (0.850, 0.400, 0.820, 0.820)
    };

    /// <summary>A fire alarm system's cable overall, mm: two-core 1.5 mm² fire-resisting cable (FP200); in the US 14/2 FPLR, near 0.2 in.</summary>
    private const double AlarmCable = 8.1, UsAlarmCable = 0.2 * Units.MillimetresPerInch;

    private static double Round(double diameter) => Math.PI * diameter * diameter / 4;

    /// <summary>The cables of the circuits a carrier carries: none for a circuit with nothing on it yet.</summary>
    public static IReadOnlyList<CarriedCable> CablesIn(BimDocument document, CableCarrier carrier)
    {
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var circuits = CableTrays.CircuitsOf(document, carrier);
        var closed = carrier.Encloses(document);
        var designs = circuits.Where(circuit => circuit.Kind == SystemKind.Power).Select(circuit => Circuits.Design(document, circuit)).OfType<CircuitDesign>().ToList();
        var singles = closed && designs.Count > 0 && designs.All(design => design.Cable.Single || us && design.Circuit.Method == CableMethod.InConduit);
        var cables = new List<CarriedCable>();
        (string Name, double CircularMils)? ground = null;

        foreach (var design in designs)
        {
            var (circuit, cable) = (design.Circuit, design.Cable);
            if (us)
            {
                // A range's circuit has both hots and a neutral; a 240 V one otherwise its two hots, a 120 V one a hot and a neutral.
                var three = design.Use == CircuitUse.Cooker;
                if (circuit.Method == CableMethod.InConduit)
                {
                    cables.Add(Conductor(circuit, cable.Name, three ? 3 : 2));
                    var own = Circuits.RacewayGround(document, circuit, design);
                    if (ground is null || own.CircularMils > ground.Value.CircularMils) ground = own;
                }
                else cables.Add(NonMetallic(circuit, cable.Name, three));
            }
            else if (cable.Single)
            {
                var legs = design.Use == CircuitUse.RingFinal ? 2 : 1;
                var live = design.ThreePhase ? 4 : 2;
                if (Math.Abs(cable.Cpc - cable.Line) < 1e-9) cables.Add(Core(circuit, cable.Line, (live + 1) * legs));
                else
                {
                    cables.Add(Core(circuit, cable.Line, live * legs));
                    cables.Add(Core(circuit, cable.Cpc, legs));
                }
            }
            else if (cable.Armoured)
            {
                var size = Armoured.MinBy(each => Math.Abs(each.Size - cable.Line));
                var across = cable.Cores >= 5 ? size.Five : size.Three;
                cables.Add(new CarriedCable(circuit, cable.Name, design.Use == CircuitUse.RingFinal ? 2 : 1, Round(across), across, false));
            }
            else cables.Add(Flat(circuit, cable.Line, design.Use == CircuitUse.RingFinal ? 2 : 1));
        }

        // What is not designed: a switching circuit's 1.5 mm² (14 AWG) cable, and a fire alarm system's.
        foreach (var circuit in circuits.Where(circuit => circuit.Kind != SystemKind.Power && MepSystems.MembersOf(document, circuit).Count > 0))
            if (circuit.Kind == SystemKind.FireAlarm && CableTrays.FromPanel(document, circuit))
                cables.Add(us
                    ? new CarriedCable(circuit, "14/2 FPLR", 1, Round(UsAlarmCable), UsAlarmCable, false)
                    : new CarriedCable(circuit, "2-core 1.5 mm² fire-resisting", 1, Round(AlarmCable), AlarmCable, false));
            else if (us) cables.Add(singles ? Conductor(circuit, "14 AWG", 2) : NonMetallic(circuit, "14 AWG", false));
            else cables.Add(singles ? Core(circuit, 1.5, 3) : Flat(circuit, 1.5, 1));

        if (ground is { } one) cables.Add(Conductor(null, one.Name, 1) with { Name = $"{one.Name} ground" });
        return cables;
    }

    private static CarriedCable Core(MepSystem circuit, double size, int count)
    {
        var section = UkSingles.MinBy(each => Math.Abs(each.Size - size)).Section;
        return new CarriedCable(circuit, $"{size:0.0#} mm²", count, section, Math.Sqrt(4 * section / Math.PI), true, size);
    }

    private static CarriedCable Flat(MepSystem circuit, double size, int count)
    {
        var (_, width, height) = TwinAndEarth.MinBy(each => Math.Abs(each.Size - size));
        return new CarriedCable(circuit, $"{size:0.0#} mm² twin and earth", count, width * height, width, false);
    }

    private static CarriedCable Conductor(MepSystem? circuit, string gauge, int count)
    {
        var section = Thwn.GetValueOrDefault(gauge, 0.0824) * SquareInch;
        return new CarriedCable(circuit, gauge, count, section, Math.Sqrt(4 * section / Math.PI), true);
    }

    private static CarriedCable NonMetallic(MepSystem circuit, string gauge, bool three)
    {
        var sizes = NmB.GetValueOrDefault(gauge, NmB["4 AWG"]);
        var (width, height) = three ? (sizes.Width3, sizes.Height3) : (sizes.Width2, sizes.Height2);
        var section = Math.Abs(width - height) < 1e-9 ? Round(width) : width * height;
        return new CarriedCable(circuit, $"{gauge[..gauge.IndexOf(' ')]}/{(three ? 3 : 2)} NM-B", 1, section * SquareInch, width * Units.MillimetresPerInch, false);
    }

    // ---- the On-Site Guide's factors ---------------------------------------------------------------------

    /// <summary>The longest straight conduit its short table is for, m; the longest its other table goes to; and the most of its length by its bends that table goes to.</summary>
    public const double Short = 3, Longest = 10, MostPull = 20;

    /// <summary>A single-core cable's factor in a conduit (Tables E1 and E3), by its size and whether the conduit is straight and no longer than 3 m.</summary>
    public static double CableFactor(double size, bool shortAndStraight) => shortAndStraight
        ? size switch { <= 1.0 => 22, <= 1.5 => 31, <= 2.5 => 43, <= 4 => 58, <= 6 => 88, <= 10 => 146, <= 16 => 202, _ => 385 }
        : size switch { <= 1.0 => 16, <= 1.5 => 22, <= 2.5 => 30, <= 4 => 43, <= 6 => 58, <= 10 => 105, <= 16 => 145, _ => 217 };

    /// <summary>How hard a conduit is to pull through, as Table E4's figures go: its length, m, halved where it is straight, doubled for each bend past the first.</summary>
    public static double Pull(double metres, int bends) => Math.Max(metres, 1) * (bends <= 0 ? 0.5 : Math.Pow(2, bends - 1));

    /// <summary>Whether a conduit between boxes is within Table E4: no longer than 10 m, nor than 5 with three bends or 2.5 with four.</summary>
    public static bool InTable(double metres, int bends) => metres <= Longest + 1e-9 && bends <= 4 && Pull(metres, bends) <= MostPull + 1e-9;

    /// <summary>A conduit's factor (Tables E2 and E4) by its size, mm, its length between boxes, m, and its bends: past the table's end, its last.</summary>
    public static double ConduitFactor(double size, double metres, int bends)
    {
        if (bends <= 0 && metres <= Short + 1e-9)
            return size switch { <= 16 => 290, <= 20 => 460, <= 25 => 800, <= 32 => 1400, <= 38 => 1900, <= 50 => 3500, _ => 5600 };
        var u = Math.Min(Pull(metres, bends), MostPull);
        var thirtyTwo = Math.Round(18000 / (18 + u), MidpointRounding.AwayFromZero);
        return Math.Round(size switch
        {
            <= 16 => 3000 / (15 + u),
            <= 20 => 10000 / (31 + 2 * u),
            <= 25 => 19000 / (33 + 2 * u),
            <= 32 => thirtyTwo,
            <= 38 => thirtyTwo * 1.4,
            <= 50 => thirtyTwo * 2.6,
            _ => thirtyTwo * 4.2
        }, MidpointRounding.AwayFromZero);
    }

    // Table E6 as it is printed, by the trunking's wider and its narrower side: a few a unit under the 45% they come from.
    private static readonly Dictionary<(double Wide, double Deep), double> PrintedTrunking = new()
    {
        [(50, 50)] = 1037, [(75, 50)] = 1555, [(75, 75)] = 2371, [(100, 50)] = 2091, [(100, 75)] = 3189, [(100, 100)] = 4252, [(150, 50)] = 3091, [(150, 75)] = 4743,
        [(150, 100)] = 6394, [(150, 150)] = 9697, [(225, 150)] = 14652, [(300, 75)] = 9590, [(300, 150)] = 19607
    };

    /// <summary>Trunking's factor (Table E6); a size not in it 45% of its inside, its sheet 1.0 mm to 50 wide, 1.2 to 100 x 75, 1.4 at 100 x 100 and 1.6 larger.</summary>
    public static double TrunkingFactor(double width, double height)
    {
        var (wide, deep) = (Math.Max(width, height), Math.Min(width, height));
        if (PrintedTrunking.TryGetValue((wide, deep), out var printed)) return printed;
        var sheet = wide <= 50 ? 1.0 : wide > 100 ? 1.6 : deep >= 100 ? 1.4 : 1.2;
        return Math.Round(0.45 * (width - 2 * sheet) * (height - 2 * sheet), MidpointRounding.AwayFromZero);
    }

    // ---- the fill ------------------------------------------------------------------------------------------

    private static string Counted(IEnumerable<CarriedCable> cables) =>
        string.Join(", ", cables.GroupBy(cable => cable.Name).Select(each => $"{each.Sum(cable => cable.Count)} x {each.Key}"));

    /// <summary>How full a carrier is as it is; null with no cables in it.</summary>
    public static CableFill? Of(BimDocument document, CableCarrier carrier) => carrier switch
    {
        Conduit conduit => Of(document, conduit, conduit.Size(document)),
        CableTray tray => Of(document, tray, tray.Size(document)),
        _ => null
    };

    /// <summary>How full a conduit is, at a size of its type's.</summary>
    public static CableFill? Of(BimDocument document, Conduit conduit, ConduitSize size) =>
        CablesIn(document, conduit) is { Count: > 0 } cables ? InConduit(document, size, cables, ConduitRuns.Of(document, conduit)) : null;

    private static CableFill InConduit(BimDocument document, ConduitSize size, IReadOnlyList<CarriedCable> cables, ConduitTrace trace)
    {
        var contents = Counted(cables);
        var widest = cables.MaxBy(cable => cable.Across)!;
        var tooWide = widest.Across > size.Inside ? $"its {widest.Name}, {Units.Millimetres(widest.Across, "0.0")} across, does not go in its {Units.Millimetres(size.Inside, "0.0")} bore" : null;
        if (document.ProjectInformation.ClearanceStandard.IsUs())
        {
            // A flat cable as round on its wider side (Note 9).
            var used = cables.Sum(cable => cable.Count * Math.Max(cable.Area, cable.Single ? 0 : Round(cable.Across))) / SquareInch;
            var bore = size.Bore / SquareInch;
            var count = cables.Sum(cable => cable.Count);
            var nipple = trace.Length <= 24 * Units.MillimetresPerInch + 1;
            var most = nipple ? 0.60 : count switch { 1 => 0.53, 2 => 0.31, _ => 0.40 };
            var rule = nipple ? "NEC Chapter 9, Note 4, a nipple" : $"NEC Chapter 9, Table 1, {count switch { 1 => "one conductor", 2 => "two conductors", _ => "over two conductors" }}";
            return new CableFill(cables, used, most * bore, $"{contents}: {used:0.000} in² of its {bore:0.000}, {used / bore:P0} of the {most:P0} allowed ({rule})",
                used > most * bore + 1e-9 ? $"its cables fill {used / bore:P0} of its bore - {most:P0} at most ({rule})" : tooWide);
        }

        if (cables.All(cable => cable.Single))
        {
            var (metres, bends) = (trace.Length / 1000, trace.Bends);
            var brief = bends == 0 && metres <= Short + 1e-9;
            var used = cables.Sum(cable => cable.Count * CableFactor(cable.Conductor, brief));
            var allowed = ConduitFactor(size.Nominal, metres, bends);
            var table = brief ? "Table E2" : "Table E4";
            var run = $"{metres:0.0#} m {(bends == 0 ? "straight" : $"with {bends} bend{(bends == 1 ? string.Empty : "s")}")}";
            return new CableFill(cables, used, allowed, $"{contents}: cable factors {used:0} of {allowed:0}, {used / allowed:P0} (On-Site Guide {table}, {run})",
                used > allowed + 1e-9 ? $"its cables' factors come to {used:0} - the On-Site Guide ({table}) gives a {size.Name} mm conduit {allowed:0}, {run}" : tooWide);
        }

        var taken = cables.Sum(cable => cable.Count * cable.Area);
        return new CableFill(cables, taken, 0.35 * size.Bore, $"{contents}: {taken / size.Bore:P0} of its bore, of 35%",
            taken > 0.35 * size.Bore + 1e-9 ? $"its cables fill {taken / size.Bore:P0} of its bore - cables not in the On-Site Guide's tables are kept to a space factor of 35% in conduit" : tooWide);
    }

    /// <summary>How full a cable tray, ladder, basket, trunking or wireway is, at a size of its type's.</summary>
    public static CableFill? Of(BimDocument document, CableTray tray, CarrierSize size)
    {
        if (CablesIn(document, tray) is not { Count: > 0 } cables) return null;
        var kind = document.FindType<CableTrayType>(tray.TypeId)?.Kind ?? CarrierKind.Perforated;
        var contents = Counted(cables);
        var taken = cables.Sum(cable => cable.Count * cable.Area);
        if (document.ProjectInformation.ClearanceStandard.IsUs())
        {
            var used = taken / SquareInch;
            if (kind == CarrierKind.Trunking)
            {
                var inside = size.Area / SquareInch;
                return new CableFill(cables, used, 0.20 * inside, $"{contents}: {used:0.00} in² of its {inside:0.0}, {used / inside:P0} of the 20% allowed (NEC 376.22(A))",
                    used > 0.20 * inside + 1e-9 ? $"its conductors fill {used / inside:P0} of it - NEC 376.22(A) allows a wireway 20%" : null);
            }

            // Table 392.22(A) as it goes: 7 in² for each 6 in of width, or 5.5 on a solid bottom.
            var allowed = size.Width / Units.MillimetresPerInch * (kind == CarrierKind.SolidBottom ? 5.5 : 7) / 6;
            return new CableFill(cables, used, allowed, $"{contents}: {used:0.00} in² of the {allowed:0.0} allowed for its width (NEC Table 392.22(A))",
                used > allowed + 1e-9 ? $"its cables come to {used:0.0} in² - NEC Table 392.22(A) allows a {(kind == CarrierKind.SolidBottom ? "solid bottom" : "ladder or ventilated")} tray this wide {allowed:0.0}" : null);
        }

        if (kind == CarrierKind.Trunking)
        {
            var allowed = TrunkingFactor(size.Width, size.Height);
            return cables.All(cable => cable.Single)
                ? new CableFill(cables, taken, allowed, $"{contents}: cable factors {taken:0} of {allowed:0}, {taken / allowed:P0} (On-Site Guide Table E6)",
                    taken > allowed + 1e-9 ? $"its cables' factors come to {taken:0} - the On-Site Guide (Table E6) gives {size.Name} trunking {allowed:0}" : null)
                : new CableFill(cables, taken, allowed, $"{contents}: {taken:0} mm² of {allowed:0}, 45% of its inside",
                    taken > allowed + 1e-9 ? $"its cables take {taken:0} mm² - cables not in the On-Site Guide's tables are kept to a space factor of 45% in trunking, {allowed:0} mm² here" : null);
        }

        var across = cables.Sum(cable => cable.Count * cable.Across);
        return new CableFill(cables, across, size.Width, $"{contents}: {across:0} mm of its {size.Width:0} side by side in one layer, {across / size.Width:P0}",
            across > size.Width + 1e-9 ? $"its cables are {across:0} mm wide side by side, more than its {size.Width:0} - they would lie on each other, and BS 7671 Table 4C1 rates them in one layer" : null);
    }

    /// <summary>How full a carrier is, as its Properties say it.</summary>
    public static string Describe(BimDocument document, CableCarrier carrier) =>
        Of(document, carrier) is { } fill ? fill.Said : carrier.Circuits.Count == 0 ? "No circuits given" : "Nothing on its circuits yet";

    /// <summary>The smallest size of its type a conduit's cables go in; null where none does, or there are none.</summary>
    public static ConduitSize? Smallest(BimDocument document, Conduit conduit) =>
        document.FindType<ConduitType>(conduit.TypeId) is { } type
            ? ConduitSizes.Of(type).OrderBy(size => size.Outside).FirstOrDefault(size => Of(document, conduit, size) is { Wrong: null })
            : null;

    /// <summary>
    /// The sizes Size Conduits gives: the smallest each conduit's cables go in, the conduits joined end to end between two boxes all the largest any of them needs - where
    /// that differs from what they are.
    /// </summary>
    public static IReadOnlyList<(Conduit Conduit, ConduitSize Size)> Sized(BimDocument document, IEnumerable<Conduit> conduits)
    {
        using var cache = ModelCache.Begin(document);
        var sized = new List<(Conduit, ConduitSize)>();
        var picked = conduits.Select(conduit => conduit.Id).ToHashSet();
        foreach (var trace in ConduitRuns.All(document).Where(trace => trace.Conduits.Any(conduit => picked.Contains(conduit.Id))))
        {
            if (trace.Conduits.Select(conduit => Smallest(document, conduit)).OfType<ConduitSize>().MaxBy(size => size.Outside) is not { } largest) continue;
            foreach (var conduit in trace.Conduits)
            {
                if (document.FindType<ConduitType>(conduit.TypeId) is not { } type) continue;
                var size = ConduitSizes.Nearest(type, largest.Outside);
                if (Math.Abs(size.Outside - conduit.Diameter) > 0.01) sized.Add((conduit, size));
            }
        }

        return sized;
    }
}

/// <summary>
/// What is asked of cable trays, trunking and conduits with the cables they carry (round 245): a fire alarm's kept from power circuits'; their fill; single-core cables
/// closed in (BS 7671 521.10.1; NEC 392.10(B)(1)); a circuit in conduit or trunking rated for it along that part of its way (BS 7671 523.8), and sized as grouped with the
/// rest there (Table 4C1; NEC 310.15(C)(1)); conduits no longer between boxes nor more bent than cables are drawn through - Table E4's range in the UK, 360° in the US
/// (358.26, 344.26, 352.26).
/// </summary>
public static class CarrierRules
{
    /// <summary>The length of conduit left out of what its circuits are rated for: no more than a wall's thickness, mm.</summary>
    private const double Sleeve = 350;

    public static IReadOnlyList<string> Problems(BimDocument document, CableCarrier carrier)
    {
        var problems = new List<string>(CableTrays.Problems(document, carrier));
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var closed = carrier.Encloses(document);
        var conduit = carrier as Conduit;
        if (CableFills.Of(document, carrier) is { Wrong: { } wrong }) problems.Add($"{Capital(wrong)}.");

        var trace = conduit is null ? null : ConduitRuns.Of(document, conduit);
        if (trace is not null && us && trace.Turn > 360 + 0.5)
            problems.Add($"It turns {trace.Turn:0}° between pull points - NEC {Article(document, conduit!)} allows four quarter bends, 360°: put a box along it.");
        if (trace is not null && !us && carrier.Circuits.Count > 0 && !CableFills.InTable(trace.Length / 1000, trace.Bends))
            problems.Add($"It runs {trace.Length / 1000:0.0#} m with {(trace.Bends == 0 ? "no bends" : $"{trace.Bends} bend{(trace.Bends == 1 ? string.Empty : "s")}")} between boxes, past the end of the On-Site Guide's Table E4: put a draw-in box along it.");

        var designs = CableTrays.CircuitsOf(document, carrier).Where(circuit => circuit.Kind == SystemKind.Power)
            .Select(circuit => Circuits.Design(document, circuit)).OfType<CircuitDesign>().ToList();

        // Single-core cables, with no sheath of their own, closed in.
        var bare = designs.Where(design => us ? design.Circuit.Method == CableMethod.InConduit : design.Cable.Single).ToList();
        if (!closed && bare.Count > 0)
            problems.Add(us
                ? $"It carries {Named(bare)} in THWN-2 conductors - NEC 392.10(B)(1) has single conductors in a cable tray 1/0 AWG or larger: run them in conduit or wireway, or in cable."
                : $"It carries {Named(bare)} in single-core cables without a sheath - BS 7671 521.10.1 has them enclosed in conduit, ducting or trunking.");

        if (trace is not null && trace.Length <= (us ? 24 * Units.MillimetresPerInch : Sleeve) + 1) return problems;

        // Rated for being closed in along this part of its way.
        if (!us && closed && designs.Where(design => design.Circuit.Method is CableMethod.ClippedDirect or CableMethod.InFreeAir).ToList() is { Count: > 0 } open)
            problems.Add($"{Named(open)} {(open.Count == 1 ? "is" : "are")} rated clipped direct or in free air, and run{(open.Count == 1 ? "s" : string.Empty)} in {(conduit is null ? "trunking" : "conduit")} here - BS 7671 523.8 rates each part of a run as it is installed: set the installation method to \"{CableMethod.InConduit.Title()}\".");

        // Sized as grouped with the others it runs with: in the US in conduit, in a wireway only past 30 current-carrying conductors (376.22(B)), and not in a tray (392.80(A)(1)).
        var together = designs.Count;
        var counts = !us || conduit is not null || closed && together * 2 > 30;
        if (counts && together > 1 && designs.Where(design => design.Circuit.Grouped < together).ToList() is { Count: > 0 } alone)
            problems.Add($"It carries {together} circuits together, and {Named(alone)} {(alone.Count == 1 ? "is" : "are")} sized as grouped with fewer - {(us ? "NEC 310.15(C)(1)" : "BS 7671 Table 4C1")} takes what they carry down: set Grouped With to {together}, and Size Circuits.");
        return problems;
    }

    private static string Named(IReadOnlyList<CircuitDesign> designs) => string.Join(", ", designs.Select(design => design.Circuit.Name));

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static string Article(BimDocument document, Conduit conduit) => document.FindType<ConduitType>(conduit.TypeId)?.Material switch
    {
        ConduitMaterial.Rmc => "344.26",
        ConduitMaterial.PvcSchedule40 => "352.26",
        _ => "358.26"
    };

    /// <summary>Every tray's and conduit's problems: what is wrong with conduits joined between two boxes said once for them all.</summary>
    public static IEnumerable<MepProblem> Problems(BimDocument document)
    {
        foreach (var tray in document.All<CableTray>())
            foreach (var problem in Problems(document, tray)) yield return new MepProblem(tray, Lower(problem));
        foreach (var trace in ConduitRuns.All(document))
        {
            var said = new HashSet<string>(StringComparer.Ordinal);
            foreach (var conduit in trace.Conduits)
                foreach (var problem in Problems(document, conduit))
                    if (said.Add(problem)) yield return new MepProblem(conduit, Lower(problem));
        }
    }

    /// <summary>A problem as the System Browser's list has it, after what it is of: "it runs", "its cables" - a circuit's name left as it is.</summary>
    private static string Lower(string text) => text.StartsWith("It", StringComparison.Ordinal) ? "it" + text[2..] : text;
}
