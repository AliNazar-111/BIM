using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Mep;

/// <summary>What a busway's bars are made of (round 245).</summary>
public enum BusbarMaterial
{
    Aluminium,
    Copper
}

/// <summary>
/// A rating a busway comes in: the current it carries, A; its outside, mm; each phase bar's resistance, at the temperature it runs at, and reactance, mΩ/m;
/// what a metre weighs, kg; and the short-circuit current it stands for a second, kA, where its maker gives it.
/// </summary>
public sealed record BuswaySize(double Rating, double Width, double Height, double Resistance, double Reactance, double Mass, double ShortTime = 0)
{
    public string Name => $"{Rating:0} A";
}

/// <summary>
/// The ratings busways come in. In the UK busbar trunking to BS EN 61439-6 with aluminium bars, three phases and a full neutral, 100 to 1000 A, its figures as
/// Schneider's Canalis KS lists them. In the US copper plug-in busway to UL 857, 225 to 1600 A, as Square D's I-Line: its resistances and reactances worked back
/// from the voltage drops its catalogue gives.
/// </summary>
public static class BuswaySizes
{
    private static readonly IReadOnlyList<BuswaySize> Metric = new[]
    {
        new BuswaySize(100, 54, 146, 1.59, 0.15, 8, 2.6), new BuswaySize(160, 54, 146, 0.77, 0.15, 8, 4.45), new BuswaySize(250, 54, 146, 0.39, 0.16, 8, 10),
        new BuswaySize(400, 54, 146, 0.21, 0.14, 9.5, 18.8), new BuswaySize(500, 113, 146, 0.15, 0.07, 17.4, 26.2), new BuswaySize(630, 113, 146, 0.13, 0.07, 17.4, 32.1),
        new BuswaySize(800, 113, 146, 0.09, 0.06, 23.6, 37.4), new BuswaySize(1000, 113, 146, 0.06, 0.06, 23.6, 37.4)
    };

    private static readonly IReadOnlyList<BuswaySize> American = new[]
    {
        new BuswaySize(225, 57, 152, 0.1332, 0.1230, 10), new BuswaySize(400, 86, 152, 0.0701, 0.0751, 21), new BuswaySize(800, 98, 149, 0.0611, 0.0361, 25),
        new BuswaySize(1000, 110, 149, 0.0631, 0.0348, 28), new BuswaySize(1200, 136, 149, 0.0500, 0.0302, 34), new BuswaySize(1600, 171, 149, 0.0341, 0.0226, 44)
    };

    public static IReadOnlyList<BuswaySize> Of(BuswayType type) => type.American ? American : Metric;

    public static BuswaySize Nearest(BuswayType type, double rating) => Of(type).OrderBy(size => Math.Abs(size.Rating - rating)).First();
}

/// <summary>A busway type: its bars, the voltage between its phases, how it is enclosed and how far apart it may be held; its cost is by the metre.</summary>
public sealed class BuswayType : ElementType
{
    public BuswayType(string name, bool american) : base(name)
    {
        American = american;
        Voltage = american ? 208 : 400;
        Protection = american ? "Indoor, totally enclosed" : "IP55";

        // As its makers hold it: 3 m; in the US 10 ft as marked, where NEC 368.30 has 5 ft without.
        SupportSpacing = american ? 3048 : 3000;
    }

    public override BuiltInCategory Category => BuiltInCategory.Busways;

    /// <summary>Whether it comes in the US's ratings, with copper bars; in the UK's, aluminium.</summary>
    public bool American { get; }

    public BusbarMaterial Material => American ? BusbarMaterial.Copper : BusbarMaterial.Aluminium;

    /// <summary>The voltage between its phases, V.</summary>
    public double Voltage { get; set; }

    /// <summary>How it is enclosed: its IP code, or as UL 857 has it.</summary>
    public string Protection { get; set; }

    /// <summary>The furthest apart its supports may be, mm.</summary>
    public double SupportSpacing { get; set; }

    public static IReadOnlyList<BuswayType> Library() => new[]
    {
        new BuswayType("Busbar Trunking - Aluminium", false) { TypeMark = "BW1", AssemblyCode = "D5010", Cost = 160m },
        new BuswayType("Busway - Copper, Plug-in (in)", true) { TypeMark = "BW2", AssemblyCode = "D5010", Cost = 420m }
    };

    public BuswayType Duplicate(string name) =>
        WithCommonOf(new BuswayType(name, American) { Voltage = Voltage, Protection = Protection, SupportSpacing = SupportSpacing });

    public override IEnumerable<ParameterValue> GetTypeParameters(BimDocument? document = null)
    {
        yield return ParameterValue.ReadOnly(BuswayParameters.Material, () => Material.ToString());
        yield return ParameterValue.BindValidated(BuswayParameters.Voltage, () => Voltage, v => { if (v is < 100 or > 1000) return false; Voltage = v; return true; });
        yield return ParameterValue.Bind(BuswayParameters.Protection, () => Protection, v => Protection = v?.Trim() ?? string.Empty);
        yield return ParameterValue.BindValidated(BuswayParameters.SupportSpacing, () => SupportSpacing, v => { if (v is < 300 or > 10000) return false; SupportSpacing = v; return true; });
        yield return ParameterValue.ReadOnly(BuswayParameters.Ratings, () => string.Join(", ", BuswaySizes.Of(this).Select(size => size.Name)));
        foreach (var parameter in GetCommonTypeParameters()) yield return parameter;
    }
}

/// <summary>
/// A length of busway - in the UK busbar trunking - on a storey (round 245): straight from one end to the other, its underside so high above the storey's level at
/// each, its rating, what feeds the busway it is part of, and the boards tapped off it.
/// </summary>
public sealed class Busway : ElectricalRun
{
    public override BuiltInCategory Category => BuiltInCategory.Busways;

    /// <summary>The current it is rated for, A.</summary>
    public double Rating { get; set; } = 160;

    /// <summary>The power factor of what it feeds.</summary>
    public double PowerFactor { get; set; } = 0.9;

    /// <summary>How much of its boards' demands, added up, is drawn at once.</summary>
    public double DiversityFactor { get; set; } = 1;

    /// <summary>The board that feeds it, and so the busway it is joined in.</summary>
    public Guid? SourceId { get; set; }

    /// <summary>The boards fed from it by tap-off units, each at the point along it nearest the board.</summary>
    public List<Guid> Boards { get; } = new();

    /// <summary>Its size, as its type has it.</summary>
    public BuswaySize Size(BimDocument document) =>
        document.FindType<BuswayType>(TypeId) is { } type ? BuswaySizes.Nearest(type, Rating) : new BuswaySize(Rating, 54, 146, 0.39, 0.16, 8);

    public override (double Width, double Height, bool Round) Section(BimDocument document) => Size(document) is var size ? (size.Width, size.Height, false) : default;

    public override string SizeSaid(BimDocument document) => Size(document).Name;

    public override IEnumerable<ParameterValue> GetInstanceParameters(BimDocument document)
    {
        var type = document.FindType<BuswayType>(TypeId);
        yield return ParameterValue.BindChoice(BuswayParameters.Rating, () => Size(document).Name,
            v => { if (type is not null && BuswaySizes.Of(type).FirstOrDefault(size => size.Name == v) is { } size) Rating = size.Rating; },
            type is null ? Array.Empty<string>() : BuswaySizes.Of(type).Select(size => size.Name).ToArray());
        yield return ParameterValue.BindChoice(PipeParameters.Level, () => document.FindLevel(LevelId)?.Name ?? "<none>",
            v => { if (document.Levels.FirstOrDefault(level => level.Name == v) is { } level) LevelId = level.Id; },
            document.Levels.Select(level => level.Name).ToArray());
        yield return ParameterValue.BindValidated(CableTrayParameters.StartOffset, () => StartOffset, v => { if (Math.Abs(v) > 20000) return false; StartOffset = v; return true; });
        yield return ParameterValue.BindValidated(CableTrayParameters.EndOffset, () => EndOffset, v => { if (Math.Abs(v) > 20000) return false; EndOffset = v; return true; });
        yield return ParameterValue.ReadOnly(PipeParameters.Length, () => Length);
        var boards = Busways.BoardsOf(document);
        yield return ParameterValue.BindChoice(BuswayParameters.Source, () => Busways.NameOf(document, document.Find<Component>(SourceId)) ?? "<none>",
            v => SourceId = boards.FirstOrDefault(board => Busways.NameOf(document, board) == v)?.Id,
            boards.Select(board => Busways.NameOf(document, board)!).Prepend("<none>").Distinct().ToArray());
        yield return ParameterValue.BindValidated(BuswayParameters.Boards, () => Busways.BoardNames(document, this), v => Busways.SetBoards(document, this, v));
        yield return ParameterValue.BindValidated(BuswayParameters.PowerFactor, () => PowerFactor, v => { if (v is < 0.1 or > 1) return false; PowerFactor = v; return true; });
        yield return ParameterValue.BindValidated(BuswayParameters.Diversity, () => DiversityFactor, v => { if (v is <= 0 or > 1) return false; DiversityFactor = v; return true; });
        yield return ParameterValue.ReadOnly(BuswayParameters.Load, () => Busways.LoadSaid(document, this));
        yield return ParameterValue.ReadOnly(BuswayParameters.Drop, () => Busways.DropSaid(document, this));
        yield return ParameterValue.ReadOnly(FittingParameters.Fittings, () => CarrierFittings.Describe(document, this));
        yield return ParameterValue.ReadOnly(PipeParameters.Supports, () => Supports.Describe(document, this));
        yield return ParameterValue.Bind(CarrierParameters.FireStopped, () => FireStopped, v => FireStopped = v);
        yield return ParameterValue.ReadOnly(CarrierParameters.Wanting, () => Busways.Problems(document, this) is { Count: > 0 } problems ? string.Join(" ", problems) : "None");
        foreach (var parameter in GetCommonParameters(document)) yield return parameter;
    }
}

/// <summary>
/// A board tapped off a busway: where, how far along the length it is on from that one's start, the current it draws on each phase, A; the voltage dropped to it
/// along the busway, and as a share of the phase's; its circuit whose own drop leaves least to spare, and what the two come to of what is allowed; and its tap-off
/// unit's rating, A.
/// </summary>
public sealed record BuswayTap(Component Board, Busway Run, double Along, Point3D At, IReadOnlyList<double> Amps, double Drop, double Share, CircuitDesign? Circuit, double Total, double Limit, double Rating);

/// <summary>A stretch of a busway between one tap and the next: from and to so far along its length from its start, and the current in each phase, A.</summary>
public sealed record BuswayPiece(Busway Run, double From, double To, IReadOnlyList<double> Amps)
{
    public double Most => Amps.Max();
}

/// <summary>Busways joined end to end, the end they are fed at, the boards off them and the current in each stretch.</summary>
public sealed record BuswayNetwork(IReadOnlyList<Busway> Runs, Component? Source, RunEnd Fed, IReadOnlyList<BuswayTap> Taps, IReadOnlyList<BuswayPiece> Pieces);

/// <summary>
/// Busways worked out with what they feed (round 245). Those whose ends meet are one, fed from its open end nearest the board that feeds it - or the first one's
/// start where none is given - and every board is tapped off at the point of its length nearest it.
///
/// A board's current: in the UK its demand after the On-Site Guide's diversity, phase by phase; a single-phase board's goes on the phase with least on it, the
/// largest first. In the US its circuits' load shared evenly by the three phases. The current in each stretch is that of every board beyond it, times the diversity
/// factor set. The voltage it drops is I (R cos φ + X sin φ), in the phase and in the neutral bar, as large: for three even phases nothing in the neutral, for one
/// alone as much again.
///
/// Checked: no stretch carries more than it is rated for (BS 7671 433.1.1; NEC 368.17(A)); and the drop along the busway and the worst of each board's circuits
/// together come within BS 7671 Appendix 4's 3% for lighting and 5% for other uses, or the 5% of the NEC's 215.2(A)(2) Informational Note.
/// </summary>
public static class Busways
{
    /// <summary>How far from the end of a length a tap-off unit is kept, so as to be clear of an elbow, mm.</summary>
    private const double Clear = 350;

    private static readonly double[] UkTaps = { 32, 63, 100, 160, 250, 400, 630, 800, 1000 };
    private static readonly double[] UsTaps = { 30, 60, 100, 200, 225, 400, 600, 800, 1000, 1200, 1600 };

    /// <summary>The project's boards: what feeds a busway, and what one feeds.</summary>
    public static IReadOnlyList<Component> BoardsOf(BimDocument document) =>
        document.All<Component>().Where(component => document.FindType<ComponentType>(component.TypeId)?.Form == ComponentForm.ConsumerUnit).ToList();

    /// <summary>A board's name: its mark, else its type and where it is.</summary>
    public static string? NameOf(BimDocument document, Component? board) =>
        board is null ? null : board.Mark.Trim() is { Length: > 0 } mark ? mark : MepSystems.Describe(document, board);

    public static string BoardNames(BimDocument document, Busway busway) =>
        string.Join("; ", busway.Boards.Select(id => NameOf(document, document.Find<Component>(id))).OfType<string>());

    /// <summary>The boards tapped off a busway set from their names, ";" between; false where one is not a board of the project's.</summary>
    public static bool SetBoards(BimDocument document, Busway busway, string? names)
    {
        var all = BoardsOf(document);
        var found = new List<Guid>();
        foreach (var name in (names ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            // Two boards of one name: the next not taken yet.
            if (all.FirstOrDefault(board => !found.Contains(board.Id) && string.Equals(NameOf(document, board), name, StringComparison.OrdinalIgnoreCase)) is not { } board) return false;
            found.Add(board.Id);
        }

        busway.Boards.Clear();
        busway.Boards.AddRange(found);
        return true;
    }

    /// <summary>Where a board is fed, at the middle of its top.</summary>
    public static Point3D TopOf(BimDocument document, Component board) =>
        document.FindType<ComponentType>(board.TypeId) is { } type
            ? Point3D.On(board.Location, ComponentHosting.BaseElevation(document, board, type) + type.Height)
            : Point3D.On(board.Location, document.FindLevel(board.LevelId)?.Elevation ?? 0);

    /// <summary>Every busway of the project, those joined together as one, worked out once a drawing.</summary>
    public static IReadOnlyList<BuswayNetwork> Of(BimDocument document) =>
        ModelCache.Of(document) is { } cache ? cache.Keep("busway networks", document, null, null, () => Work(document)) : Work(document);

    public static BuswayNetwork? Of(BimDocument document, Busway busway) =>
        Of(document).FirstOrDefault(network => network.Runs.Any(run => run.Id == busway.Id));

    private static IReadOnlyList<BuswayNetwork> Work(BimDocument document)
    {
        using var cache = ModelCache.Begin(document);
        return Groups(document).Select(group => Solve(document, group.Runs, group.Nodes, null)).ToList();
    }

    private static IEnumerable<(IReadOnlyList<Busway> Runs, IReadOnlyList<IReadOnlyList<RunEnd>> Nodes)> Groups(BimDocument document)
    {
        var runs = document.All<Busway>().Where(run => run.Length >= 1).ToList();
        var nodes = CarrierRuns.Meets<Busway>(document);
        var group = runs.ToDictionary(run => run.Id, run => run.Id);
        Guid Root(Guid id)
        {
            while (group[id] != id) id = group[id] = group[group[id]];
            return id;
        }

        foreach (var node in nodes)
            foreach (var end in node.Skip(1)) group[Root(end.Run.Id)] = Root(node[0].Run.Id);
        foreach (var each in runs.GroupBy(run => Root(run.Id)))
            yield return (each.ToList(), nodes.Where(node => Root(node[0].Run.Id) == each.Key).ToList());
    }

    /// <summary>What a board draws on each phase, A: its three phases' demands, or its one phase's alone.</summary>
    private static (IReadOnlyList<double> Amps, bool Single) Draws(BimDocument document, Component board, double voltage)
    {
        if (document.ProjectInformation.ClearanceStandard.IsUs())
        {
            var watts = MepSystems.FedBy(document, board, SystemKind.Power).Select(circuit => Circuits.Design(document, circuit)).OfType<CircuitDesign>()
                .Sum(design => design.Current * design.Voltage * (design.ThreePhase ? Math.Sqrt(3) : 1));
            var amps = watts / (Math.Sqrt(3) * voltage);
            return (new[] { amps, amps, amps }, false);
        }

        if (Circuits.Demand(document, board) is not { } demand) return (new[] { 0.0, 0, 0 }, false);
        return demand.Phases.Count == 3 ? (demand.Phases.Select(phase => phase.Demand).ToList(), false) : (new[] { demand.Demand }, true);
    }

    /// <summary>One network worked out, at its own ratings or at another all along it.</summary>
    private static BuswayNetwork Solve(BimDocument document, IReadOnlyList<Busway> runs, IReadOnlyList<IReadOnlyList<RunEnd>> nodes, double? rating)
    {
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var source = runs.Select(run => document.Find<Component>(run.SourceId)).FirstOrDefault(board => board is not null);

        // Its open end nearest what feeds it.
        var open = nodes.Where(node => node.Count == 1).Select(node => node[0]).ToList();
        var first = nodes.SelectMany(node => node).First(end => ReferenceEquals(end.Run, runs[0]) && end.AtStart);
        var fed = source is null || open.Count == 0 ? first : open.MinBy(end => ServiceFittings.Distance(end.At, TopOf(document, source)))!;

        BuswaySize SizeOf(Busway run) => rating is { } chosen && document.FindType<BuswayType>(run.TypeId) is { } type ? BuswaySizes.Nearest(type, chosen) : run.Size(document);
        double VoltageOf(Busway run) => document.FindType<BuswayType>(run.TypeId)?.Voltage ?? (us ? 208 : 400);

        // Out from there along each, a length once: a loop is opened where it closes.
        var nodeOf = new Dictionary<(Guid, bool), int>();
        for (var i = 0; i < nodes.Count; i++)
            foreach (var end in nodes[i]) nodeOf[(end.Run.Id, end.AtStart)] = i;
        var order = new List<(Busway Run, bool FromStart, int From, int To, int Before)>();
        var reached = new HashSet<Guid>();
        var queue = new Queue<(int Node, int Before)>();
        queue.Enqueue((nodeOf[(fed.Run.Id, fed.AtStart)], -1));
        while (queue.TryDequeue(out var at))
            foreach (var end in nodes[at.Node])
            {
                if (!reached.Add(end.Run.Id)) continue;
                var to = nodeOf[(end.Run.Id, !end.AtStart)];
                order.Add(((Busway)end.Run, end.AtStart, at.Node, to, at.Before));
                queue.Enqueue((to, order.Count - 1));
            }

        // Each board where it is tapped off, and what it draws.
        var taps = new List<(Component Board, Busway Run, double Along, Point3D At, double[] Amps, bool Single, double Draw)>();
        foreach (var run in runs)
            foreach (var board in run.Boards.Distinct().Select(id => document.Find<Component>(id)).OfType<Component>())
            {
                if (taps.Any(tap => tap.Board.Id == board.Id)) continue;
                var (start, end) = CarrierRuns.CentreLine(document, run);
                var way = ServiceFittings.Unit(start, end);
                var length = ServiceFittings.Distance(start, end);
                var clear = Math.Min(Clear, length / 2);
                var along = Math.Clamp(ServiceFittings.Dot(ServiceFittings.Minus(TopOf(document, board), start), way), clear, length - clear);
                var (amps, single) = Draws(document, board, VoltageOf(run));
                taps.Add((board, run, along, ServiceFittings.Along(start, way, along), single ? new double[3] : amps.ToArray(), single, amps.Max()));
            }

        // A single-phase board on the phase with least on it, the largest first.
        foreach (var tap in taps.Where(tap => tap.Single).OrderByDescending(tap => tap.Draw))
        {
            var least = Enumerable.Range(0, 3).MinBy(phase => taps.Sum(each => each.Amps[phase]));
            tap.Amps[least] = tap.Draw;
        }

        // The currents, in from the far ends.
        var beyond = order.Select(_ => new double[3]).ToList();
        var pieces = new List<BuswayPiece>();
        var stretches = order.Select(_ => new List<(double From, double To, double[] Amps)>()).ToList();
        for (var i = order.Count - 1; i >= 0; i--)
        {
            var (run, fromStart, _, _, before) = order[i];
            var length = run.Length;
            var sum = beyond[i].ToArray();
            var far = length;
            foreach (var tap in taps.Where(tap => ReferenceEquals(tap.Run, run)).Select(tap => (Out: fromStart ? tap.Along : length - tap.Along, tap.Amps)).OrderByDescending(tap => tap.Out))
            {
                stretches[i].Add((tap.Out, far, sum.ToArray()));
                for (var phase = 0; phase < 3; phase++) sum[phase] += tap.Amps[phase];
                far = tap.Out;
            }

            stretches[i].Add((0, far, sum.ToArray()));
            stretches[i].Reverse();
            foreach (var (from, to, amps) in stretches[i])
                pieces.Add(new BuswayPiece(run, fromStart ? from : length - to, fromStart ? to : length - from, amps.Select(each => each * run.DiversityFactor).ToList()));
            if (before >= 0)
                for (var phase = 0; phase < 3; phase++) beyond[before][phase] += sum[phase];
        }

        // The voltage dropped, out from the fed end: in the phase, and in the neutral as far as the phases are uneven.
        var dropped = order.Select(_ => new double[3]).ToList();
        var made = new List<BuswayTap>();
        for (var i = 0; i < order.Count; i++)
        {
            var (run, fromStart, _, _, before) = order[i];
            var size = SizeOf(run);
            var impedance = (size.Resistance * run.PowerFactor + size.Reactance * Math.Sqrt(1 - run.PowerFactor * run.PowerFactor)) / 1000;
            var volts = before >= 0 ? dropped[before].ToArray() : new double[3];
            var voltage = VoltageOf(run) / Math.Sqrt(3);
            foreach (var (from, to, amps) in stretches[i])
            {
                var now = amps.Select(each => each * run.DiversityFactor).ToArray();
                for (var phase = 0; phase < 3; phase++)
                    volts[phase] += impedance * (to - from) / 1000 * (now[phase] + Math.Max(0, 1.5 * now[phase] - now.Sum() / 2));
                foreach (var tap in taps.Where(tap => ReferenceEquals(tap.Run, run) && Math.Abs((fromStart ? tap.Along : run.Length - tap.Along) - to) < 1e-6 && made.All(each => each.Board.Id != tap.Board.Id)))
                {
                    var most = Enumerable.Range(0, 3).Where(phase => tap.Amps[phase] > 0).Select(phase => volts[phase]).DefaultIfEmpty(volts.Max()).Max();
                    var share = most / voltage;
                    var worst = MepSystems.FedBy(document, tap.Board, SystemKind.Power).Select(circuit => Circuits.Design(document, circuit)).OfType<CircuitDesign>()
                        .Select(design => (Design: design, Total: share + design.Drop / design.Voltage, Limit: us ? 0.05 : design.DropLimit > 0 ? design.DropLimit / design.Voltage : 0.05))
                        .OrderByDescending(each => each.Total - each.Limit).FirstOrDefault();
                    var ratings = us ? UsTaps : UkTaps;
                    made.Add(new BuswayTap(tap.Board, run, tap.Along, tap.At, tap.Amps, most, share, worst.Design, worst.Design is null ? share : worst.Total, worst.Design is null ? 0.05 : worst.Limit,
                        ratings.Where(each => each >= tap.Amps.Max() - 1e-6).DefaultIfEmpty(ratings[^1]).First()));
                }
            }

            dropped[i] = volts;
        }

        return new BuswayNetwork(runs, source, fed, made, pieces);
    }

    // ---- what is said of them ------------------------------------------------------------------------------

    private static string Amps(IReadOnlyList<double> amps) => string.Join(", ", amps.Select((each, i) => $"L{i + 1} {each:0.#}"));

    /// <summary>The current in a busway where it is most, of what it is rated for.</summary>
    public static string LoadSaid(BimDocument document, Busway busway)
    {
        if (Of(document, busway) is not { } network || network.Pieces.Where(piece => piece.Run.Id == busway.Id).MaxBy(piece => piece.Most) is not { } piece || piece.Most <= 0) return "Nothing fed from it yet";
        var rating = busway.Size(document).Rating;
        return $"{Amps(piece.Amps)} A, {piece.Most / rating:P0} of its {rating:0}";
    }

    /// <summary>The voltage dropped along a busway to the furthest of its boards from what they may, and with that board's worst circuit.</summary>
    public static string DropSaid(BimDocument document, Busway busway)
    {
        if (Of(document, busway) is not { } network) return "Nothing fed from it yet";
        var taps = network.Taps.Where(tap => tap.Run.Id == busway.Id).ToList();
        if (taps.MaxBy(tap => tap.Total - tap.Limit) is not { } worst) return "No boards tapped off it";
        return $"{worst.Drop:0.0#} V ({worst.Share:P1}) to {NameOf(document, worst.Board)}"
               + (worst.Circuit is { } circuit ? $"; {worst.Total:P1} of {worst.Limit:P0} with its {circuit.Circuit.Name}" : string.Empty);
    }

    /// <summary>What is wanting in one busway, as its Properties say it.</summary>
    public static IReadOnlyList<string> Problems(BimDocument document, Busway busway) =>
        Of(document, busway) is { } network ? Checked(document, network).Where(problem => problem.Run.Id == busway.Id).Select(problem => problem.Text).ToList() : Array.Empty<string>();

    /// <summary>What is wanting in the project's busways.</summary>
    public static IEnumerable<MepProblem> Problems(BimDocument document) =>
        Of(document).SelectMany(network => Checked(document, network)).Select(problem => new MepProblem(problem.Run, problem.Text.StartsWith("It ", StringComparison.Ordinal) ? "it" + problem.Text[2..] : problem.Text));

    private static IEnumerable<(Busway Run, string Text)> Checked(BimDocument document, BuswayNetwork network)
    {
        var us = document.ProjectInformation.ClearanceStandard.IsUs();

        // The length with a board on it asked what feeds them all.
        if (network.Source is null && network.Taps.Count > 0)
            yield return (network.Taps[0].Run, "It is not said what feeds it: set Fed From to the board it starts at.");
        if (network.Source is { } source && network.Taps.FirstOrDefault(tap => tap.Board.Id == source.Id) is { } own)
            yield return (own.Run, $"It feeds {NameOf(document, source)}, the board that feeds it.");

        foreach (var run in network.Runs)
        {
            var rating = run.Size(document).Rating;
            if (network.Pieces.Where(piece => piece.Run.Id == run.Id).MaxBy(piece => piece.Most) is { } piece && piece.Most > rating + 1e-6)
                yield return (run, $"It carries {piece.Most:0} A ({Amps(piece.Amps)}) and is rated for {rating:0} - {(us ? "NEC 368.17(A) protects a busway at its rating" : "BS 7671 433.1.1 asks Ib ≤ In ≤ Iz")}: a larger busway, or fewer boards on it.");
            foreach (var id in run.Boards.Where(id => document.Find<Component>(id) is not null && document.All<Busway>().First(other => other.Boards.Contains(id)).Id != run.Id))
                yield return (run, $"{NameOf(document, document.Find<Component>(id))} is tapped off another busway as well: it is fed from one.");
        }

        foreach (var tap in network.Taps.Where(tap => tap.Total > tap.Limit + 1e-6))
            yield return (tap.Run, $"Its voltage drops {tap.Drop:0.0#} V ({tap.Share:P1}) to {NameOf(document, tap.Board)}"
                + (tap.Circuit is { } circuit ? $", {tap.Total:P1} to the end of {circuit.Circuit.Name}" : string.Empty)
                + (us ? $" - the NEC (215.2(A)(2), Informational Note) suggests {tap.Limit:P0} at most for feeders and branch circuits together." : $" - BS 7671 (Appendix 4) keeps it to {tap.Limit:P0}{(tap.Limit < 0.04 ? " for lighting" : string.Empty)}."));
    }

    /// <summary>A board tapped off a busway, or taken off it: off any other it was on, which is fed from one.</summary>
    public static EditBuswaysCommand Tap(BimDocument document, Busway busway, Component board, bool on) =>
        new(on ? "Tap Off Board" : "Take Board Off Busway", document.All<Busway>().Where(each => ReferenceEquals(each, busway) || on && each.Boards.Contains(board.Id)).ToList(), each =>
        {
            each.Boards.Remove(board.Id);
            if (on && ReferenceEquals(each, busway)) each.Boards.Add(board.Id);
        });

    /// <summary>What feeds a busway and every other joined to it.</summary>
    public static EditBuswaysCommand Feed(BimDocument document, Busway busway, Component? source) =>
        new("Source of Busway", Of(document, busway)?.Runs ?? new[] { busway }, each => each.SourceId = source?.Id);

    /// <summary>
    /// The ratings Size Busways gives: for busways joined together, the smallest rating that carries every stretch and keeps the voltage within the rules all along them,
    /// where that differs from what they are. Where none keeps the voltage, the smallest that carries the current.
    /// </summary>
    public static IReadOnlyList<(Busway Busway, double Rating)> Sized(BimDocument document, IEnumerable<Busway> busways)
    {
        using var cache = ModelCache.Begin(document);
        var picked = busways.Select(busway => busway.Id).ToHashSet();
        var sized = new List<(Busway, double)>();
        foreach (var (runs, nodes) in Groups(document).Where(group => group.Runs.Any(run => picked.Contains(run.Id))))
        {
            if (document.FindType<BuswayType>(runs[0].TypeId) is not { } type) continue;
            double? carrying = null, chosen = null;
            foreach (var size in BuswaySizes.Of(type))
            {
                var network = Solve(document, runs, nodes, size.Rating);
                if (network.Taps.Count == 0) break;
                if (network.Pieces.Any(piece => piece.Most > size.Rating + 1e-6)) continue;
                carrying ??= size.Rating;
                if (network.Taps.Any(tap => tap.Total > tap.Limit + 1e-6)) continue;
                chosen = size.Rating;
                break;
            }

            if ((chosen ?? carrying) is not { } rating) continue;
            sized.AddRange(runs.Where(run => Math.Abs(run.Size(document).Rating - rating) > 0.5).Select(run => (run, rating)));
        }

        return sized;
    }
}

/// <summary>Busways' ratings set as Size Busways chooses them, as one step to undo.</summary>
public sealed class SetBuswayRatingsCommand : IUndoableCommand
{
    private readonly IReadOnlyList<(Busway Busway, double Before, double After)> _changes;

    public SetBuswayRatingsCommand(IEnumerable<(Busway Busway, double Rating)> sized)
    {
        _changes = sized.Select(entry => (entry.Busway, entry.Busway.Rating, entry.Rating)).ToList();
    }

    public string Name => "Size Busways";

    public void Redo()
    {
        foreach (var (busway, _, after) in _changes) busway.Rating = after;
    }

    public void Undo()
    {
        foreach (var (busway, before, _) in _changes) busway.Rating = before;
    }
}

/// <summary>What feeds busways, and the boards tapped off them, changed as one step to undo.</summary>
public sealed class EditBuswaysCommand : IUndoableCommand
{
    private readonly IReadOnlyList<(Busway Busway, Guid? Source, IReadOnlyList<Guid> Boards)> _before;
    private readonly Action<Busway> _edit;

    public EditBuswaysCommand(string name, IEnumerable<Busway> busways, Action<Busway> edit)
    {
        Name = name;
        _edit = edit;
        _before = busways.Distinct().Select(busway => (busway, busway.SourceId, (IReadOnlyList<Guid>)busway.Boards.ToList())).ToList();
    }

    public string Name { get; }

    public void Redo()
    {
        foreach (var (busway, _, _) in _before) _edit(busway);
    }

    public void Undo()
    {
        foreach (var (busway, source, boards) in _before)
        {
            busway.SourceId = source;
            busway.Boards.Clear();
            busway.Boards.AddRange(boards);
        }
    }
}

/// <summary>A busway in 3D: its casing, stopping where its elbows and tees take it.</summary>
public static class BuswayModel
{
    public static ColourRgb Colour(BusbarMaterial material) => material == BusbarMaterial.Copper ? new ColourRgb(0x9C, 0xA0, 0xA4) : new ColourRgb(0xDD, 0xDE, 0xDA);

    /// <summary>Its section as one piece, over the line of its underside.</summary>
    internal static IReadOnlyList<(double A0, double A1, double U0, double U1)> Section(BuswaySize size) => new[] { (-size.Width / 2, size.Width / 2, 0.0, size.Height) };

    public static Mesh3D? Mesh(BimDocument document, Busway busway, (double Start, double End)? trim = null)
    {
        if (busway.Length < 1) return null;
        var type = document.FindType<BuswayType>(busway.TypeId);
        var size = busway.Size(document);
        var (start, end) = ServiceFittings.Trimmed(busway.Ends(document), trim ?? CarrierFittings.TrimOf(document, busway));
        if (ServiceFittings.Distance(start, end) < 1) return null;
        var mesh = new Mesh3D(busway.Id, busway.LevelId, MeshKind.CableTray, Colour(type?.Material ?? BusbarMaterial.Aluminium), $"{type?.Name ?? "Busway"} {size.Name}");
        var (_, across, up) = CarrierRuns.Frame(document, busway);
        CarrierRuns.Sweep(mesh, new[] { start, end }, across, up, Section(size));
        return mesh.IsEmpty ? null : mesh;
    }
}

public static class BuswayParameters
{
    public static readonly ParameterDefinition Material = new("Busbars", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Construction);
    public static readonly ParameterDefinition Voltage = new("Voltage Between Phases", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Analytical);
    public static readonly ParameterDefinition Protection = new("Enclosure", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Construction);
    public static readonly ParameterDefinition SupportSpacing = new("Support Spacing", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Construction);
    public static readonly ParameterDefinition Ratings = new("Ratings", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Rating = new("Rating", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Source = new("Fed From", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Boards = new("Boards Tapped Off", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition PowerFactor = new("Power Factor", ParameterDataType.Number, ParameterBinding.Instance, ParameterGroup.Analytical);
    public static readonly ParameterDefinition Diversity = new("Diversity Factor", ParameterDataType.Number, ParameterBinding.Instance, ParameterGroup.Analytical);
    public static readonly ParameterDefinition Load = new("Load", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Analytical);
    public static readonly ParameterDefinition Drop = new("Voltage Drop", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Analytical);
}
