using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Mep;

/// <summary>How branches enter a foul system's stacks: swept down into them, or at 45° - as UK fittings are - or square on.</summary>
public enum StackEntries
{
    Swept,
    Square
}

/// <summary>
/// A length of discharge stack standing in one place: its upright pipes one over another, lowest first; the branches into them; and, where it is offset,
/// the length it goes on down as. Its wet part is what something drains into; over its highest branch it is dry, a vent.
/// </summary>
public sealed class StackRun
{
    public required IReadOnlyList<Pipe> Pipes { get; init; }

    public Point2D At => Pipes[0].Start;

    /// <summary>The level its centre line comes down to - the centre of the pipe it goes on in - and the level it goes up to.</summary>
    public double Foot { get; init; }

    public double Top { get; init; }

    /// <summary>The least bore of its wet part, mm - of all of it, where nothing drains to it - and of its dry part over that, 0 where it has none.</summary>
    public double Bore { get; init; }

    public double DryBore { get; init; }

    /// <summary>The level of its highest branch: where its dry part starts.</summary>
    public double WetTop { get; init; }

    /// <summary>What its lowest pipe carries: all that drains to it.</summary>
    public required PipeLoad Load { get; init; }

    /// <summary>The branches into it, each with where it meets the stack's centre line.</summary>
    public IReadOnlyList<(Pipe Pipe, Point3D At)> Branches { get; init; } = Array.Empty<(Pipe, Point3D)>();

    /// <summary>Where it is offset, the length it goes on down as, and the pipes across to it.</summary>
    public StackRun? Below { get; internal set; }

    public IReadOnlyList<Pipe> Offset { get; internal set; } = Array.Empty<Pipe>();

    /// <summary>Whether another length comes into its top by an offset: it is ventilated through that.</summary>
    public bool FedFromAbove { get; internal set; }

    /// <summary>The bore of the ventilating stack beside it, mm, joined to it under its lowest branch; 0 where it has none.</summary>
    public double VentBore { get; internal set; }

    /// <summary>The lowest length of the stack it is part of: itself, unless it is offset.</summary>
    public StackRun Lowest
    {
        get
        {
            var run = this;
            for (var steps = 0; run.Below is { } below && steps < 1000; steps++) run = below;
            return run;
        }
    }
}

/// <summary>
/// Discharge stacks and the branches into them (round 246).
///
/// What a stack carries: in a home, the most Approved Document H's Table 3 lets one of its size - 50 mm 1.2 l/s, 65 2.1, 75 3.4, 90 5.3, 100 7.2 - of the flow
/// its Table 5 gives the dwellings on it; in any other building, whose flow is K √ΣDU, the most BS EN 12056-2 does: its Table 11 with the stack vent alone, its
/// Table 12 with a ventilating stack beside it, more with swept entries than square ones. The tables are as Geberit's "BS EN 12056 drainage design without
/// compromise" and Wavin's technical manual print them.
///
/// What else is asked of one: at least as big as the largest branch into it and no smaller lower down (1.28); its dry part no smaller but in a house of one or
/// two storeys, and there 75 (1.32); its lowest branch 450 mm over the invert at its foot in a house of up to three storeys, 750 in a taller or other building
/// (1.11, A5), ground floor appliances on a stack of their own over five storeys and first floor ones too over twenty (A6); branches facing each other
/// offset, 110 mm on a 100 stack, 200 under one over 65 mm (1.10, Diagram 2); none within 750 mm of an offset in its wet part, and over three storeys a
/// ventilating stack joined above and below it (1.27); ventilated (1.29 to 1.33), unless it is a stub stack on a ventilated drain - a WC's floor within 1.3 m
/// of the drain's invert and other branches within 2 m (1.30). An air admittance valve passes eight times the flow of the stack it closes, twice a branch's.
///
/// Several appliances on one branch, unventilated, by Table 2: WCs, eight at most in 15 m of 100; urinals, 3 m of 50; washbasins, three in 1.7 m of 32 or 3 m
/// of 40, four in 4 m of 50. Wastes of different kinds sharing one have no row there: each is kept as near the stack as Diagram 3 keeps it on its own.
/// </summary>
public static partial class Drainage
{
    // BS EN 12056-2 Tables 11 and 12: the most a stack of each size carries, l/s, with square and with swept entries - ventilated by its stack vent alone, then with a
    // ventilating stack of at least so much beside it. Each size with the least bore it has (Table 1).
    private static readonly (int Dn, double Least, double Square, double Swept, int VentDn, double VentLeast, double VentedSquare, double VentedSwept)[] StackTable =
    {
        (60, 56, 0.5, 0.7, 50, 44, 0.7, 0.9), (70, 68, 1.5, 2.0, 50, 44, 2.0, 2.6), (80, 75, 2.0, 2.6, 50, 44, 2.6, 3.4), (90, 79, 2.7, 3.5, 50, 44, 3.5, 4.6),
        (100, 96, 4.0, 5.2, 50, 44, 5.6, 7.3), (125, 113, 5.8, 7.6, 70, 68, 7.6, 10.0), (150, 146, 9.5, 12.4, 80, 75, 12.4, 18.3), (200, 184, 16.0, 21.0, 100, 96, 21.0, 27.3)
    };

    // Approved Document H Table 3: the most a stack of each size carries, l/s.
    private static readonly (double Bore, double Takes)[] HomeStacks = { (50, 1.2), (65, 2.1), (75, 3.4), (90, 5.3), (100, 7.2) };

    /// <summary>How far an air admittance valve's airflow is over the flow of water it lets air in for: on a stack, and on a branch (Durgo, by BS EN 12056-2).</summary>
    public const double StackAir = 8, BranchAir = 2;

    /// <summary>
    /// The most a stack of a bore, mm, carries, l/s, and the table that says so: a home's by Approved Document H Table 3 - over its 100 mm, by BS EN 12056-2 where that is
    /// more; another building's by BS EN 12056-2 Table 11, or Table 12 with a ventilating stack beside it as big as that asks. Smaller than that table starts, by Table 3.
    /// </summary>
    public static (double Takes, string Table) StackCapacity(double bore, bool home, bool swept, double ventBore = 0)
    {
        var small = HomeStacks.Where(row => bore >= row.Bore - 1).Select(row => row.Takes).DefaultIfEmpty(0).Max();
        var row = StackTable.Where(each => bore >= each.Least - 0.5).OrderBy(each => each.Dn).LastOrDefault();
        if (row.Dn == 0 || home && row.Dn <= 100) return (small, "Approved Document H Table 3");
        var vented = ventBore >= row.VentLeast - 0.5;
        var takes = vented ? swept ? row.VentedSwept : row.VentedSquare : swept ? row.Swept : row.Square;
        return home && small > takes ? (small, "Approved Document H Table 3") : (takes, $"BS EN 12056-2 Table {(vented ? 12 : 11)}");
    }

    /// <summary>The air an air admittance valve lets in, l/s: its type's Airflow, or by its size where that says none - as Polypipe's valves pass, tested to BS EN 12380.</summary>
    public static double ValveAirflow(ComponentType type) => type.Airflow > 0 ? type.Airflow : type.Width switch { >= 100 => 43.2, >= 75 => 40.1, >= 50 => 9.5, >= 40 => 8.1, _ => 6.6 };

    /// <summary>
    /// A foul system's stacks, each length of one standing in one place: upright pipes draining down into one another, not all of them below the ground, that carry two
    /// appliances or more or stand 1.5 m high. One lower than that dropping on to more pipe above the ground is a branch's drop, not a stack.
    /// </summary>
    public static IReadOnlyList<StackRun> StacksOf(BimDocument document, PipeNetwork network) => Ventilated(document, network).Stacks;

    private static IReadOnlyList<StackRun> RunsOf(BimDocument document, PipeNetwork network)
    {
        if (network.System.Kind != SystemKind.Foul) return Array.Empty<StackRun>();
        var pumped = RisingMain(document, network);
        var into = network.Loads.Where(entry => entry.Value.Toward is not null).ToLookup(entry => entry.Value.Toward!, entry => entry.Key);
        bool Down(Pipe pipe) => pipe.Upright && !pumped.Contains(pipe) && double.IsPositiveInfinity(Fall(network.Loads[pipe]));
        bool Over(Pipe upper, Pipe lower) => Down(upper) && Down(lower) && upper.Start.DistanceTo(lower.Start) <= PipeNetworks.Touch;

        var runs = new List<StackRun>();
        var of = new Dictionary<Pipe, StackRun>();
        foreach (var lowest in network.Loads.Keys.Where(pipe => Down(pipe) && !(network.Loads[pipe].Toward is { } next && network.Loads.ContainsKey(next) && Over(pipe, next))))
        {
            var pipes = new List<Pipe> { lowest };
            while (into[pipes[^1]].FirstOrDefault(pipe => Over(pipe, pipes[^1])) is { } up) pipes.Add(up);
            var load = network.Loads[lowest];
            var (foot, top) = (load.Near.Z, network.Loads[pipes[^1]].Far.Z);
            if (load.Fittings < 2 && top - foot < 1500 || pipes.All(pipe => BelowGround(document, pipe))) continue;
            if (top - foot < 1500 && load.Toward is { } on && network.Loads.ContainsKey(on) && !BelowGround(document, on)) continue;

            var wet = pipes.Where(pipe => network.Loads[pipe].Fittings > 0).ToList();
            var held = pipes.ToHashSet();
            var run = new StackRun
            {
                Pipes = pipes, Foot = foot, Top = top, Load = load, Bore = (wet.Count > 0 ? wet : pipes).Min(pipe => Bore(document, pipe)),
                DryBore = wet.Count > 0 && wet.Count < pipes.Count ? pipes.Skip(wet.Count).Min(pipe => Bore(document, pipe)) : 0,
                WetTop = wet.Count > 0 ? network.Loads[wet[^1]].Far.Z : foot,
                Branches = pipes.SelectMany(pipe => into[pipe]).Where(pipe => !held.Contains(pipe) && !pipe.Upright).Select(pipe => (pipe, network.Loads[pipe].Near)).ToList()
            };
            runs.Add(run);
            foreach (var pipe in pipes) of[pipe] = run;
        }

        // Offset: on across from its foot, above the ground, into the top of another length. One coming in lower down is a stack joining another.
        foreach (var run in runs)
        {
            var across = new List<Pipe>();
            var at = run.Load.Near;
            for (var pipe = run.Load.Toward; pipe is not null && network.Loads.TryGetValue(pipe, out var load) && !BelowGround(document, pipe) && across.Count < 1000; pipe = load.Toward)
            {
                if (of.TryGetValue(pipe, out var next))
                {
                    if (across.Count > 0 && next.Top <= at.Z + PipeNetworks.Touch)
                    {
                        (run.Below, run.Offset) = (next, across);
                        next.FedFromAbove = true;
                    }

                    break;
                }

                across.Add(pipe);
                at = load.Near;
            }
        }

        return runs;
    }

    /// <summary>The pipes a system's stacks run on in, above the ground or below it: across an offset, along a collector under a floor, and out as the drain.</summary>
    private static HashSet<Pipe> Collectors(PipeNetwork network, IReadOnlyList<StackRun> runs)
    {
        var stacks = runs.SelectMany(run => run.Pipes).ToHashSet();
        var collectors = new HashSet<Pipe>();
        foreach (var run in runs)
            for (var pipe = run.Load.Toward; pipe is not null && network.Loads.TryGetValue(pipe, out var load); pipe = load.Toward)
                if (!stacks.Contains(pipe) && !collectors.Add(pipe)) break;
        return collectors;
    }

    /// <summary>How much a pipe carries, as its flow is worked out: "3.2 l/s - 0.5 √41.0 discharge units by BS EN 12056-2", "3.5 l/s - five dwellings' by Approved Document H Table 5".</summary>
    private static string FlowSaid(PipeLoad load)
    {
        var flow = Flow(SystemKind.Foul, load) ?? 0;
        if (load.Frequency <= 0 || load.DischargeUnits <= 0)
            return load.Wcs > 0 ? $"{flow:0.0} l/s - {(load.Dwellings <= 1 ? "a dwelling's" : $"{load.Dwellings} dwellings'")} by Approved Document H Table 5" : $"{flow:0.0} l/s at most, with no WC on it";
        var units = load.Frequency * Math.Sqrt(load.DischargeUnits);
        var said = $"{load.Frequency:0.0#} √{load.DischargeUnits:0.0} discharge units by BS EN 12056-2";
        return flow <= units + 1e-9 ? $"{flow:0.0} l/s - {said}" : flow <= load.LargestUnit + 1e-9 ? $"{flow:0.0} l/s - its largest appliance's own, over {said}" : $"{flow:0.0} l/s - its dwellings' by Approved Document H Table 5, over {said}";
    }

    private static bool Swept(MepSystem system) => system.Entries == StackEntries.Swept;

    private static string EntriesSaid(MepSystem system) => Swept(system) ? "swept entries" : "square entries";

    /// <summary>Whether a stack's dry part may be smaller than its wet: in a house of one or two storeys (Approved Document H 1.32).</summary>
    private static bool SmallHouse(BimDocument document, PipeNetwork network) => House(document, network) && StoreysOf(document) <= 2;

    private static bool House(BimDocument document, PipeNetwork network) =>
        FireDesign.UseOf(document) == BuildingUse.House && network.Loads.Values.Select(load => load.Dwellings).DefaultIfEmpty(0).Max() <= 1;

    private static int StoreysOf(BimDocument document) => Math.Max(1, FireDesign.HeightOf(document).Storeys);

    /// <summary>The smallest size of a pipe's type a stack needs: for its WCs, the branches into it and its flow; null where its type has none so big.</summary>
    private static PipeSize? StackSize(BimDocument document, MepSystem system, Pipe pipe, PipeLoad load, double least, double ventBore)
    {
        if (document.FindType<PipeType>(pipe.TypeId) is not { } type) return null;
        var flow = Flow(SystemKind.Foul, load) ?? 0;
        return PipeSizes.Of(type.Material).OrderBy(size => size.Inside)
            .FirstOrDefault(size => size.Inside >= Math.Max(least, load.Wcs > 0 ? 100 : 0) - 1 && StackCapacity(size.Inside, load.Frequency <= 0, Swept(system), ventBore).Takes >= flow - 1e-6);
    }

    /// <summary>Whether a point is outside the building: over or under none of its floors, where it has any.</summary>
    private static bool Outside(BimDocument document, Point2D at)
    {
        var floors = document.All<Floor>().Where(floor => floor.Boundary.Count >= 3).ToList();
        return floors.Count > 0 && !floors.Any(floor => floor.Contains(at));
    }

    /// <summary>The roof over a point, the level of its surface there; null where there is none.</summary>
    private static double? RoofOver(BimDocument document, Point2D at) =>
        document.All<Roof>().Where(roof => Polygon2D.Contains(roof.Boundary, at)).Select(roof => (double?)roof.Surface(document).HeightAt(at)).Max();

    /// <summary>The air admittance valve closing a pipe's end, if one does: within 200 mm of it in plan and 500 of its level.</summary>
    private static Component? ValveAt(BimDocument document, IReadOnlyList<Component> valves, Point2D at, double top) =>
        valves.FirstOrDefault(each => each.Location.DistanceTo(at) <= 200 && Math.Abs(ComponentHosting.BaseElevation(document, each, document.FindType<ComponentType>(each.TypeId)!) - top) <= 500);

    /// <summary>The stacks' problems: their sizes and what they carry, the branches into them, their offsets and their ventilation.</summary>
    private static IEnumerable<MepProblem> Stacks(BimDocument document, MepSystem system, PipeNetwork network, IReadOnlyList<StackRun> runs, IReadOnlyList<VentStack> ventStacks, IReadOnlyList<Component> valves, bool us)
    {
        if (runs.Count == 0) yield break;

        // In the US: the vent through the roof, or closed.
        if (us)
        {
            foreach (var run in runs.Where(run => !run.FedFromAbove && ValveAt(document, valves, run.At, run.Top) is null))
                if (RoofOver(document, run.At) is { } cover && run.Top < cover + 150)
                    yield return new MepProblem(run.Pipes[0], "its vent stops under the roof - carry it up through the roof, or close it with an air admittance valve");
            yield break;
        }

        var storeys = StoreysOf(document);
        var house = House(document, network);
        var ground = GroundFloor(document);
        var into = network.Loads.Where(entry => entry.Value.Toward is not null).ToLookup(entry => entry.Value.Toward!, entry => entry.Key);
        var levels = BuildingStoreys.Storeys(document).Where(level => level.Elevation >= ground - 1).Select(level => level.Elevation).ToList();

        // The appliances on each, with the branch each comes in by.
        var of = runs.SelectMany(run => run.Pipes.Select(pipe => (pipe, run))).ToDictionary(entry => entry.pipe, entry => entry.run);
        var served = runs.ToDictionary(run => run, _ => new List<(Component Fitting, ComponentType Type, Pipe In)>());
        foreach (var (fitting, _) in network.FirstPipe)
        {
            if (document.FindType<ComponentType>(fitting.TypeId) is not { } type || TrapSize(type.Form) <= 0) continue;
            Pipe? before = null;
            StackRun? last = null;
            foreach (var pipe in PathOf(network, fitting))
            {
                if (of.TryGetValue(pipe, out var run) && run != last) served[last = run].Add((fitting, type, before ?? pipe));
                before = pipe;
            }
        }

        // Open to the air: over the roof or beside the building, and not closed with a valve. A ventilating stack may be what is.
        bool Covered(Point2D at, double top) => RoofOver(document, at) is { } cover && top < cover + 150;
        var closing = runs.Where(run => !run.FedFromAbove).ToDictionary(run => run, run => ValveAt(document, valves, run.At, run.Top));
        var open = closing.Where(entry => entry.Value is null && !Covered(entry.Key.At, entry.Key.Top)).Select(entry => entry.Key.Lowest).ToHashSet();
        foreach (var vent in ventStacks)
            if (new Point2D(vent.Top.X, vent.Top.Y) is var above && vent.Joints.Count > 0 && !runs.Any(run => run.At.DistanceTo(above) <= PipeNetworks.Reach) && ValveAt(document, valves, above, vent.Top.Z) is null && !Covered(above, vent.Top.Z))
                open.UnionWith(vent.Joints.Select(joint => joint.Run.Lowest));

        foreach (var run in runs)
        {
            var wet = run.Pipes.Where(pipe => network.Loads[pipe].Fittings > 0).ToList();

            // Big enough for what comes into it (1.28), and no smaller lower down.
            if (run.Load.Wcs > 0 && run.Bore < 100 - 1)
                yield return new MepProblem(run.Pipes[0], $"a stack of {run.Bore:0} serving a WC - Approved Document H (1.28) asks 100 at least");
            else if (run.Bore < 50 - 1 && served[run].Any(entry => entry.Type.Form == ComponentForm.Urinal))
                yield return new MepProblem(run.Pipes[0], $"a stack of {run.Bore:0} serving a urinal - Approved Document H (1.28) asks 50 at least");
            else if (wet.Select(pipe => (Pipe: pipe, Own: Bore(document, pipe), In: into[pipe].Select(each => Bore(document, each)).DefaultIfEmpty(0).Max())).FirstOrDefault(entry => entry.In > entry.Own + 1) is { Pipe: not null } short_)
                yield return new MepProblem(short_.Pipe, $"it is {short_.Own:0}, smaller than the {short_.In:0} coming into it - Approved Document H (1.28) makes a stack no smaller than the largest branch into it, nor smaller in the way it flows");

            // Its dry part over the highest branch (1.32) - its own, or a length of it carried across and up.
            var (dry, under) = wet.Count == 0 && run.Below is not null ? (run.Bore, run.Lowest.Bore) : (run.DryBore, run.Bore);
            if (dry > 0 && under > 0 && dry < under - 1)
            {
                if (!(house && storeys <= 2))
                    yield return new MepProblem(run.Pipes[^1], $"its vent part over the highest branch is {dry:0}, smaller than the {under:0} stack - Approved Document H (1.32) lets it be reduced only in a house of one or two storeys, to 75 at the least");
                else if (dry < 75 - 1)
                    yield return new MepProblem(run.Pipes[^1], $"its vent part over the highest branch is {dry:0} - Approved Document H (1.32) lets a house's be reduced to 75 at the least");
            }

            // What it carries against what it takes: the lowest of its pipes short of it.
            foreach (var pipe in wet)
            {
                var load = network.Loads[pipe];
                var home = load.Frequency <= 0;
                var (takes, table) = StackCapacity(Bore(document, pipe), home, Swept(system), run.VentBore);
                if (Flow(SystemKind.Foul, load) is not { } flow || flow <= takes + 1e-6) continue;
                var bigger = StackSize(document, system, pipe, load, run.Bore, run.VentBore);
                var beside = home ? default : StackTable.Where(row => Bore(document, pipe) >= row.Least - 0.5).OrderBy(row => row.Dn).LastOrDefault();
                var vented = Swept(system) ? beside.VentedSwept : beside.VentedSquare;
                var ways = new List<string>();
                if (bigger is not null) ways.Add($"{bigger.Name} carries it");
                if (run.VentBore < beside.VentLeast - 0.5 && vented >= flow) ways.Add($"a {beside.VentDn} ventilating stack beside it lets it take {vented:0.0} (Table 12)");
                if (ways.Count == 0) ways.Add("share its appliances between two stacks");
                yield return new MepProblem(pipe, $"the stack carries {FlowSaid(load)} - and a {Bore(document, pipe):0}{(home ? string.Empty : $" with {EntriesSaid(system)}{(run.VentBore > 0 ? $" and its {run.VentBore:0} ventilating stack" : string.Empty)}")} takes {takes:0.0} ({table}): {string.Join(", or ", ways)}");
                break;
            }

            // Swept, or at 45°, where a branch of 75 or more comes into a stack as big (1.17).
            if (!Swept(system) && run.Branches.FirstOrDefault(branch => Bore(document, branch.Pipe) is >= 75 - 1 and var size && Math.Abs(size - run.Bore) < 1 && Math.Abs(Fall(network.Loads[branch.Pipe])) < 1000) is { Pipe: not null } square)
                yield return new MepProblem(square.Pipe, $"its entry into the {run.Bore:0} stack is square - Approved Document H (1.17) sweeps a branch of 75 or more into a stack as big at 50 mm radius, or joins it at 45°: Branch Entries on {system.Name}");

            // Its lowest branch over the invert at its foot (1.11, A5) - not over an offset, which has its own rule.
            var invert = run.Foot - Bore(document, run.Pipes[0]) / 2;
            var (clear, rule) = house && storeys <= 3 || storeys <= 1 ? (450.0, "1.11") : (750.0, "A5");
            if (run.Below is null)
                foreach (var (pipe, at) in run.Branches)
                    if (at.Z - run.Foot > 1 && at.Z - invert < clear - 1)
                        yield return new MepProblem(pipe, $"it joins the stack {Units.Millimetres(at.Z - invert, "0")} above its foot - Approved Document H ({rule}) keeps branches {clear:0} mm above the invert of the bend at a stack's foot{(clear > 450 ? " in a building of several storeys" : string.Empty)}");

            // Over five storeys, the ground floor on a stack of its own; over twenty, the first floor too (A6).
            if (storeys > 5 && run.Below is null && levels.Count > 1)
            {
                var low = levels[storeys > 20 && levels.Count > 2 ? 1 : 0];
                double LevelOf(Component fitting) => document.FindLevel(fitting.LevelId)?.Elevation ?? ground;
                var lowest = served[run].Where(entry => LevelOf(entry.Fitting) <= low + 1).ToList();
                if (lowest.Count > 0 && lowest.Count < served[run].Count)
                    yield return new MepProblem(lowest[0].In, $"{(lowest.Count == 1 ? "a ground floor appliance discharges" : $"{lowest.Count} {(storeys > 20 ? "ground and first" : "ground")} floor appliances discharge")} into a stack serving the storeys over {(lowest.Count == 1 ? "it" : "them")} - in a building of {storeys} storeys Approved Document H (A6) takes {(storeys > 20 ? "ground and first" : "ground")} floor appliances to a stack of their own, a gully or the drain");
            }

            foreach (var problem in Crossflow(document, network, run)) yield return problem;

            // An offset in its wet part (1.27).
            if (run.Below is { } on && wet.Count > 0)
            {
                if (storeys > 3)
                {
                    if (!ventStacks.Any(vent => vent.Joints.Any(joint => joint.Run == run) && vent.Joints.Any(joint => joint.Run == on)))
                        yield return new MepProblem(run.Offset[0], $"the stack is offset here under its branches - in a building of {storeys} storeys Approved Document H (1.27) may want a ventilating stack joined to it above and below the offset");
                }
                else
                {
                    var near = run.Branches.Select(branch => (branch.Pipe, Away: branch.At.Z - run.Foot)).Concat(on.Branches.Select(branch => (branch.Pipe, Away: on.Top - branch.At.Z)))
                        .Concat(run.Offset.SelectMany(pipe => into[pipe]).Where(pipe => !of.ContainsKey(pipe) && !run.Offset.Contains(pipe)).Select(pipe => (Pipe: pipe, Away: 0.0)));
                    foreach (var (pipe, away) in near)
                        if (!run.Offset.Contains(pipe) && away < 750 - 1)
                            yield return new MepProblem(pipe, $"it joins the stack {(away < 1 ? "at" : $"{Units.Millimetres(away, "0")} from")} its offset - Approved Document H (1.27) keeps branches 750 mm from an offset in the wet part of a stack");
                }
            }

            if (storeys > 3 && wet.Count > 0 && Outside(document, run.At))
                yield return new MepProblem(run.Pipes[0], $"it is outside the building - Approved Document H (1.27) puts the discharge stacks of a building over 3 storeys, as this of {storeys}, inside it");

            // Ventilated (1.29 to 1.33): through the length over it, closed with a valve, open over the roof, or a stub stack.
            if (run.FedFromAbove) continue;
            if (closing[run] is { } valve)
            {
                foreach (var problem in ValveProblems(document, valve, Flow(SystemKind.Foul, run.Lowest.Load) ?? 0, StackAir, storeys)) yield return problem;
                continue;
            }

            if (Covered(run.At, run.Top))
            {
                var wanting = StubWanting(document, run, served[run], open.Any(each => each != run.Lowest));
                if (wanting is not null)
                    yield return new MepProblem(run.Pipes[0], $"it is not ventilated: carry it up through the roof, or close it inside with an air admittance valve (Approved Document H, 1.29 and 1.33){(run.Top - run.Foot < 3000 ? $" - a stub stack (1.30) needs neither, but {wanting}" : string.Empty)}");
                continue;
            }

            if (OpeningBelow(document, run.At, run.Top) is { } opening)
                yield return new MepProblem(run.Pipes[0],
                    $"its vent finishes {Units.Metres(run.Top - opening.Head, "0.00")} above the head of {opening.Name}, {Units.Metres(opening.Reach, "0.0")} away - Approved Document H (1.31) asks 900 mm above any opening within 3 m");
        }

        // Every stack closed with a valve: air comes in but never goes out.
        var homes = network.Loads.Values.Select(load => load.Dwellings).DefaultIfEmpty(0).Max();
        if (homes > 4 && open.Count == 0 && closing.Any(entry => entry.Value is not null))
            yield return new MepProblem(closing.First(entry => entry.Value is not null).Key.Pipes[0],
                $"no stack on {system.Name} is open to the air, and an air admittance valve lets air in but not out - Approved Document H (1.33) asks the drains' positive pressure to be relieved, and valve makers' certificates a stack open at the head of a drain serving five dwellings or more, as this serves {homes}");
    }

    /// <summary>What keeps an air admittance valve from closing a stack or a branch: outside the building, too little air for the flow, or a building too tall for it.</summary>
    private static IEnumerable<MepProblem> ValveProblems(BimDocument document, Component valve, double flow, double times, int storeys)
    {
        if (document.FindType<ComponentType>(valve.TypeId) is not { } type) yield break;
        if (Outside(document, valve.Location))
            yield return new MepProblem(valve, "it is outside the building - Approved Document H (1.33) keeps air admittance valves inside: take the pipe up open to the air");
        var air = ValveAirflow(type);
        if (flow * times > air + 1e-6)
            yield return new MepProblem(valve, $"it lets in {air:0.0} l/s of air - BS EN 12056-2 asks {times:0} times the {flow:0.0} l/s the {(times > BranchAir ? "stack" : "branch")} carries, {flow * times:0.0}: a larger valve, or a vent open to the air");
        if (times > BranchAir && storeys > 5)
            yield return new MepProblem(valve, $"it closes a stack in a building of {storeys} storeys - makers' certificates take an air admittance valve on a stack up to five: carry the stack up through the roof");
    }

    /// <summary>
    /// What keeps a stack from being a stub stack, which needs no ventilation of its own (Approved Document H 1.30): another on the same drain open to the air, so the drain is
    /// ventilated; every WC's floor within 1.3 m of the drain's invert, and every other branch's centre line within 2 m. Null where it is one.
    /// </summary>
    private static string? StubWanting(BimDocument document, StackRun run, IReadOnlyList<(Component Fitting, ComponentType Type, Pipe In)> on, bool ventilated)
    {
        if (run.Below is not null) return "it is offset";
        if (!ventilated) return "the drain it joins has no other stack open to the air";
        var invert = run.Foot - Bore(document, run.Pipes[0]) / 2;
        var floor = on.Where(entry => entry.Type.Form is ComponentForm.Toilet or ComponentForm.WallHungToilet).Select(entry => document.FindLevel(entry.Fitting.LevelId)?.Elevation ?? 0).DefaultIfEmpty(double.MinValue).Max();
        if (floor - invert > 1300 + 1) return $"its WC's floor is {Units.Metres(floor - invert, "0.00")} above the drain's invert, over 1.3 m";
        var wc = on.Where(entry => entry.Type.Form is ComponentForm.Toilet or ComponentForm.WallHungToilet).Select(entry => entry.In).ToHashSet();
        var highest = run.Branches.Where(branch => !wc.Contains(branch.Pipe)).Select(branch => branch.At.Z).DefaultIfEmpty(double.MinValue).Max();
        return highest - invert > 2000 + 1 ? $"its highest branch is {Units.Metres(highest - invert, "0.00")} above the drain's invert, over 2 m" : null;
    }

    /// <summary>
    /// Branches into a stack facing each other closely enough for one to discharge into the other (Approved Document H 1.10, Diagram 2): two of 65 mm or less offset by 90 mm on a
    /// 75 stack, 110 on a 100, 210 on a 125 and 250 on a 150; two larger by 200; a small one within 200 under a larger. At a right angle or less to each other they may be at any level.
    /// </summary>
    private static IEnumerable<MepProblem> Crossflow(BimDocument document, PipeNetwork network, StackRun run)
    {
        var bore = run.Bore;
        double zone = bore < 100 - 1 ? 90 : bore < 125 - 1 ? 110 : bore < 150 - 1 ? 210 : 250;
        var branches = run.Branches.Select(branch => (branch.Pipe, branch.At.Z, Bore: Bore(document, branch.Pipe), Way: Way(network.Loads[branch.Pipe]))).Where(branch => branch.Way.Length > 1).OrderByDescending(branch => branch.Z).ToList();
        for (var i = 0; i < branches.Count; i++)
            for (var j = i + 1; j < branches.Count; j++)
            {
                var (upper, lower) = (branches[i], branches[j]);
                var cos = (upper.Way.X * lower.Way.X + upper.Way.Y * lower.Way.Y) / (upper.Way.Length * lower.Way.Length);
                if (cos > -0.02) continue;
                var apart = upper.Z - lower.Z;
                var (large, small) = (upper.Bore > 65 + 1 && lower.Bore > 65 + 1, upper.Bore <= 65 + 1 && lower.Bore <= 65 + 1);
                var need = large || upper.Bore > 65 + 1 && apart > 1 ? 200 : small ? zone : 0;
                if (apart < need - 1)
                    yield return new MepProblem(lower.Pipe, $"it comes into the stack facing the {upper.Bore:0} branch {(apart < 1 ? "level with it" : $"{Units.Millimetres(apart, "0")} over it")}, which can discharge into it - Approved Document H (1.10, Diagram 2) offsets {(small ? $"facing branches {need:0} mm on a {bore:0} stack" : "a branch 200 mm under one over 65 mm facing it")}: move it down{(large || small ? string.Empty : " or level with it")}, or bring it in at a right angle");
            }

        static Vector2D Way(PipeLoad load) => new(load.Far.X - load.Near.X, load.Far.Y - load.Near.Y);
    }

    /// <summary>The steepest a 32 mm washbasin branch may fall for its length, mm a metre (Approved Document H Table 2): its longest at a fall.</summary>
    private static double BasinReach(double bore, double steepest) => bore >= 50 - 1 ? 4000 : bore >= 40 - 1 ? 3000 : steepest <= 22 + 0.05 ? 1700 : steepest <= 44 + 0.05 ? 1100 : steepest <= 87 + 0.05 ? 700 : 0;

    /// <summary>Branches several appliances share, into a stack or straight to a drain, by Approved Document H's Table 2 - and, where they are of different kinds with no WC, Diagram 3's lengths.</summary>
    private static IEnumerable<MepProblem> CommonBranches(BimDocument document, PipeNetwork network, IReadOnlyList<StackRun> runs, IReadOnlySet<Component> ventilated, IReadOnlySet<Pipe> pumped)
    {
        var stacks = runs.SelectMany(run => run.Pipes).ToHashSet();
        var collectors = Collectors(network, runs);
        bool Ends(PipeLoad load) => load.Toward is { } next && (stacks.Contains(next) || collectors.Contains(next) || BelowGround(document, next));
        var shared = network.Loads.Where(entry => entry.Value.Fittings > 1 && !stacks.Contains(entry.Key) && !collectors.Contains(entry.Key) && !pumped.Contains(entry.Key) && !BelowGround(document, entry.Key) && Ends(entry.Value)).Select(entry => entry.Key).ToHashSet();
        if (shared.Count == 0) yield break;

        // The appliances on each, with the way each takes to its end.
        var on = shared.ToDictionary(last => last, _ => new List<(Component Fitting, ComponentForm Form, string Name, List<Pipe> Way)>());
        foreach (var (fitting, _) in network.FirstPipe)
        {
            if (document.FindType<ComponentType>(fitting.TypeId) is not { } type || TrapSize(type.Form) <= 0) continue;
            var way = new List<Pipe>();
            foreach (var pipe in PathOf(network, fitting))
            {
                way.Add(pipe);
                if (!shared.Contains(pipe)) continue;
                on[pipe].Add((fitting, type.Form, type.Name, way));
                break;
            }
        }

        static double Along(IEnumerable<Pipe> way) => way.Where(pipe => !pipe.Upright).Sum(pipe => pipe.Length);
        foreach (var (last, pieces) in on)
        {
            if (pieces.Count < 2) continue;
            var bore = Bore(document, last);
            var common = pieces.SelectMany(piece => piece.Way).Distinct().Where(pipe => network.Loads[pipe].Fittings > 1).ToList();
            var falls = common.Where(pipe => !pipe.Upright).Select(pipe => (Pipe: pipe, Fall: Fall(network.Loads[pipe]))).Where(entry => double.IsFinite(entry.Fall) && entry.Fall >= -0.5).ToList();
            var least = falls.Count == 0 ? (Pipe: last, Fall: double.NaN) : falls.MinBy(entry => entry.Fall);
            var steepest = falls.Count == 0 ? (Pipe: last, Fall: double.NaN) : falls.MaxBy(entry => entry.Fall);
            var vented = pieces.Any(piece => ventilated.Contains(piece.Fitting));
            const string Vent = ": vent it, fit an air admittance valve (1.20), or share them between two";

            var wcs = pieces.Where(piece => piece.Form is ComponentForm.Toilet or ComponentForm.WallHungToilet).ToList();
            if (wcs.Count > 0)
            {
                var soil = wcs.SelectMany(piece => piece.Way).Distinct().ToHashSet();
                if (common.Where(soil.Contains).MinBy(pipe => Bore(document, pipe)) is { } narrow && Bore(document, narrow) < 100 - 1)
                    yield return new MepProblem(narrow, $"a branch of {Bore(document, narrow):0} carrying {(wcs.Count == 1 ? "a WC" : $"{wcs.Count} WCs")} and shared - Approved Document H (Table 2) asks 100 at least");
                if (!vented && wcs.Count > 8)
                    yield return new MepProblem(last, $"it carries {wcs.Count} WCs, unventilated - Approved Document H (Table 2) puts 8 at most on one branch{Vent}");
                var furthest = wcs.Max(piece => Along(piece.Way));
                if (!vented && furthest > 15000 + 1)
                    yield return new MepProblem(last, $"it runs {Units.Metres(furthest, "0.0")} from its furthest WC, unventilated - Approved Document H (Table 2) keeps a branch of WCs to 15 m{Vent}");
                var flattest = wcs.Count > 1 ? 9.0 : 18.0;
                var soiled = falls.Where(entry => soil.Contains(entry.Pipe)).ToList();
                if (soiled.Count > 0 && soiled.MinBy(entry => entry.Fall) is var flat && flat.Fall < flattest - 0.05)
                    yield return new MepProblem(flat.Pipe, $"it falls {Units.Millimetres(flat.Fall, "0.#")} a metre - Approved Document H (Table 2) lays a branch of WCs at 18 at the least, or 9 with more than one on it where space is short");
                else if (soiled.Count > 0 && soiled.MaxBy(entry => entry.Fall) is var steep && steep.Fall > 90 + 0.05)
                    yield return new MepProblem(steep.Pipe, $"it falls {Units.Millimetres(steep.Fall, "0")} a metre - Approved Document H (Table 2) lays a branch of WCs no steeper than 90");
                continue;
            }

            if (pieces.All(piece => piece.Form == ComponentForm.Basin))
            {
                var most = bore >= 50 - 1 ? 4 : 3;
                var reach = BasinReach(bore, steepest.Fall);
                var furthest = pieces.Max(piece => Along(piece.Way));
                if (!vented && pieces.Count > most)
                    yield return new MepProblem(last, $"it carries {pieces.Count} washbasins, unventilated - Approved Document H (Table 2) puts {most} at most on {bore:0}{(most == 3 ? ", 4 on 50" : string.Empty)}{Vent}");
                else if (!vented && furthest > reach + 1)
                    yield return new MepProblem(last, $"it runs {Units.Metres(furthest, "0.00")} from its furthest washbasin, unventilated - Approved Document H (Table 2) keeps {bore:0} to {Units.Metres(reach, "0.0")}{(bore < 40 - 1 ? $" falling {Units.Millimetres(steepest.Fall, "0")} a metre" : string.Empty)}{Vent}");
            }
            else if (pieces.All(piece => piece.Form == ComponentForm.Urinal))
            {
                var furthest = pieces.Max(piece => Along(piece.Way));
                if (bore < 50 - 1)
                    yield return new MepProblem(last, $"a branch of {bore:0} shared by {pieces.Count} urinals - Approved Document H (Table 2) asks 50 at least");
                if (!vented && furthest > 3000 + 1)
                    yield return new MepProblem(last, $"it runs {Units.Metres(furthest, "0.00")} from its furthest urinal, unventilated - Approved Document H (Table 2) keeps a branch of urinals to 3 m, as short as can be{Vent}");
            }
            else if (!vented)
            {
                // Wastes of different kinds: each no further from the stack than it might be alone.
                var far = pieces.Select(piece => (piece.Name, Length: Along(piece.Way), Reach: piece.Form switch
                {
                    ComponentForm.Basin => BasinReach(bore, steepest.Fall),
                    ComponentForm.Sink or ComponentForm.Bath or ComponentForm.Shower => bore >= 50 - 1 ? 4000.0 : 3000.0,
                    ComponentForm.Urinal => 3000.0,
                    _ => double.PositiveInfinity
                })).Where(piece => piece.Length > piece.Reach + 1).OrderByDescending(piece => piece.Length - piece.Reach).ToList();
                if (far.Count > 0)
                    yield return new MepProblem(last, $"{far[0].Name} drains {Units.Metres(far[0].Length, "0.00")} to the stack along a branch {pieces.Count} appliances share, unventilated - Approved Document H (Diagram 3, Table 2) keeps it to {Units.Metres(far[0].Reach, "0.0")} at {bore:0}: vent it, or fit an air admittance valve (1.20)");
            }

            // How it falls: 18 at the least; a washbasin's no more than 44, or 87 at 32 mm, and others' than 90.
            var topFall = pieces.All(piece => piece.Form == ComponentForm.Basin) ? bore < 40 - 1 ? 87.0 : 44.0 : 90.0;
            if (least.Fall < 18 - 0.05)
                yield return new MepProblem(least.Pipe, $"it falls {Units.Millimetres(least.Fall, "0.#")} a metre, shared by {network.Loads[least.Pipe].Fittings} appliances - Approved Document H (Table 2) lays it at 18 at the least");
            else if (steepest.Fall > topFall + 0.05)
                yield return new MepProblem(steepest.Pipe, $"it falls {Units.Millimetres(steepest.Fall, "0")} a metre, shared by {network.Loads[steepest.Pipe].Fittings} appliances - Approved Document H (Table 2) lays it no steeper than {topFall:0}");
        }
    }

    /// <summary>A foul system's stacks, for its properties: each one's size, what it carries and what it takes.</summary>
    public static string Summary(BimDocument document, MepSystem system)
    {
        var network = PipeNetworks.Trace(document, system);
        var stacks = StacksOf(document, network).Where(run => run.Load.Fittings > 0).ToList();
        return stacks.Count == 0 ? "None" : string.Join("; ", stacks.Select(run =>
        {
            var (takes, table) = StackCapacity(run.Bore, run.Load.Frequency <= 0, Swept(system), run.VentBore);
            var flow = Flow(SystemKind.Foul, run.Load) ?? 0;
            return $"{run.Bore:0} with {run.Load.Fittings} appliance{(run.Load.Fittings == 1 ? string.Empty : "s")}, {flow:0.0} l/s {(flow > takes + 1e-6 ? "- more than" : "of")} the {takes:0.0} it takes ({table})";
        }));
    }

    /// <summary>What a drainage pipe carries and what it takes, for its properties.</summary>
    public static string Describe(BimDocument document, Pipe pipe, PipeNetwork network)
    {
        var load = network.Loads[pipe];
        var way = $"{Units.Metres(load.FromSource, "0.0")} from what it drains to";
        var bore = Bore(document, pipe);
        if (network.System.Kind == SystemKind.Rainwater)
            return Flow(SystemKind.Rainwater, load) is { } rain
                ? $"{Units.OfSquareMetres(load.Load, "0.0")} of roof, {rain:0.0} l/s at {Rainfall} l/s a m²{(pipe.Upright || Fall(load) <= 0.05 ? string.Empty : $" - at its fall it takes {Capacity(SystemKind.Rainwater, bore, Fall(load)):0.0}")}; {way}"
                : $"No roof drains to it; {way}";
        if (load.Fittings == 0) return $"Air only - nothing drains to it; {way}";
        var appliances = $"{load.Fittings} appliance{(load.Fittings == 1 ? string.Empty : "s")}{(load.Wcs == 0 ? string.Empty : load.Wcs == load.Fittings ? load.Wcs == 1 ? ", a WC" : ", all WCs" : $", {load.Wcs} of them {(load.Wcs == 1 ? "a WC" : "WCs")}")}";
        if (document.ProjectInformation.ClearanceStandard.IsUs())
            return $"{appliances}: {load.FixtureUnits:0.#} drainage fixture units"
                   + (UsCarries(UsNominal(bore), pipe.Upright, BelowGround(document, pipe), Fall(load)) is { } most ? $" - {UsInches(UsNominal(bore))} takes {most:0} (IRC P3005.4)" : string.Empty) + $"; {way}";

        var said = $"{appliances}: {FlowSaid(load)}";
        var runs = StacksOf(document, network);
        if (runs.FirstOrDefault(run => run.Pipes.Contains(pipe)) is { } stack)
        {
            var home = load.Frequency <= 0;
            var (takes, table) = StackCapacity(bore, home, Swept(network.System), stack.VentBore);
            said += $" - a {bore:0} stack{(home ? string.Empty : $" with {EntriesSaid(network.System)}{(stack.VentBore > 0 ? $" and a {stack.VentBore:0} ventilating stack" : string.Empty)}")} takes {takes:0.0} ({table})";
        }
        else if (!pipe.Upright && Fall(load) is > 0.05 and var fall && (BelowGround(document, pipe) || Collectors(network, runs).Contains(pipe)))
            said += $" - at 1:{1000 / fall:0} it takes {Capacity(SystemKind.Foul, bore, fall):0.0} three quarters full";
        return $"{said}; {way}";
    }

    /// <summary>
    /// A UK foul system's pipes that are too small, each made the size it needs: an appliance's waste its trap's, a branch carrying a WC 100, a stack what carries its flow, a
    /// drain what Approved Document H asks and its fall lets it - and none smaller than what runs into it. None is ever made smaller.
    /// </summary>
    public static IReadOnlyList<(Pipe Pipe, double Diameter)> Sized(BimDocument document, PipeNetwork network)
    {
        if (network.System.Kind != SystemKind.Foul || document.ProjectInformation.ClearanceStandard.IsUs()) return Array.Empty<(Pipe, double)>();
        var pumped = RisingMain(document, network);
        var runs = StacksOf(document, network);
        var stack = runs.SelectMany(run => run.Pipes.Select(pipe => (pipe, run))).ToDictionary(entry => entry.pipe, entry => entry.run);
        var collectors = Collectors(network, runs);
        var traps = new Dictionary<Pipe, double>();
        foreach (var (fitting, first) in network.FirstPipe)
            if (document.FindType<ComponentType>(fitting.TypeId) is { } type && TrapSize(type.Form) is > 0 and var trap)
                traps[first] = Math.Max(traps.GetValueOrDefault(first), trap);

        var bores = new Dictionary<Pipe, double>();
        var sized = new Dictionary<Pipe, double>();
        void Make(Pipe pipe, PipeSize? size)
        {
            if (size is null || size.Inside <= bores[pipe] + 0.5) return;
            bores[pipe] = size.Inside;
            sized[pipe] = size.Outside;
        }

        // From the appliances down, so each is at least what runs into it has become.
        var into = network.Loads.Where(entry => entry.Value.Toward is not null).ToLookup(entry => entry.Value.Toward!, entry => entry.Key);
        foreach (var (pipe, load) in network.Loads.OrderByDescending(entry => entry.Value.FromSource))
        {
            var own = bores[pipe] = Bore(document, pipe);
            if (pumped.Contains(pipe) || load.Fittings == 0 || document.FindType<PipeType>(pipe.TypeId) is not { } type) continue;
            var least = Math.Max(Math.Max(own, traps.GetValueOrDefault(pipe)), into[pipe].Where(each => !pumped.Contains(each) && network.Loads[each].Fittings > 0).Select(each => bores[each]).DefaultIfEmpty(0).Max());
            if (load.Wcs > 0) least = Math.Max(least, 100);
            if (stack.TryGetValue(pipe, out var run))
            {
                Make(pipe, StackSize(document, network.System, pipe, load, least, run.VentBore));
                continue;
            }

            var below = BelowGround(document, pipe);
            if (below) least = Math.Max(least, load.Dwellings > 10 ? 150 : load.Dwellings > 1 ? 100 : 75);
            var flow = (below || collectors.Contains(pipe)) && !pipe.Upright && Fall(load) > 0.05 ? Flow(SystemKind.Foul, load) ?? 0 : 0;
            Make(pipe, PipeSizes.Of(type.Material).OrderBy(size => size.Inside).FirstOrDefault(size => size.Inside >= least - 1 && (flow <= 0 || Capacity(SystemKind.Foul, size.Inside, Fall(load)) >= flow - 1e-6)));
        }

        // A stack's dry part up to its wet part's size - or, in a house of one or two storeys, 75.
        var small = SmallHouse(document, network);
        foreach (var run in runs)
        {
            var wet = run.Pipes.Concat(run.Lowest.Pipes).Where(pipe => network.Loads[pipe].Fittings > 0).Select(pipe => bores[pipe]).DefaultIfEmpty(0).Min();
            foreach (var pipe in run.Pipes.Where(pipe => network.Loads[pipe].Fittings == 0 && document.FindType<PipeType>(pipe.TypeId) is not null))
                Make(pipe, PipeSizes.Of(document.FindType<PipeType>(pipe.TypeId)!.Material).OrderBy(size => size.Inside).FirstOrDefault(size => size.Inside >= (small ? Math.Min(75, wet) : wet) - 1));
        }

        return sized.Select(entry => (entry.Key, entry.Value)).ToList();
    }
}
