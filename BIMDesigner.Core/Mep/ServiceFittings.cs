using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Mep;

/// <summary>What joins pipes or ducts where their ends meet (round 187).</summary>
public enum FittingKind
{
    /// <summary>Two runs meeting at an angle: a bend round from one to the other.</summary>
    Bend,

    /// <summary>Three runs meeting: a tee - on a drain, a branch.</summary>
    Tee,

    /// <summary>Four runs meeting.</summary>
    Cross,

    /// <summary>Five or more: a header or manifold, as one junction.</summary>
    Junction,

    /// <summary>Two runs straight on from each other, of different sizes: a concentric reducer.</summary>
    Reducer,

    /// <summary>Two ducts straight on from each other, one round and the other rectangular.</summary>
    Transition
}

/// <summary>
/// One end of a fitting: the run it takes, which of the run's ends, the way the run goes from the fitting, the run's size - round by its diameter, or its width
/// across and height up - and how far from the fitting's centre the run stops, where its port is.
/// </summary>
public sealed record FittingLeg(Element Run, bool AtStart, Point3D Away, double Width, double Height, bool Round, string Size)
{
    /// <summary>How far from the fitting's centre the run stops, mm.</summary>
    public double Trim { get; init; }

    /// <summary>A pipe fitting's socket on this end, mm: how far it goes on over the pipe.</summary>
    public double Socket { get; init; }

    internal bool Flexible { get; init; }

    internal double RunLength { get; init; }

    /// <summary>Where the run stops: the fitting's port on this end.</summary>
    public Point3D Port(Point3D centre) => ServiceFittings.Along(centre, Away, Trim);

    /// <summary>Its bore's section, mm².</summary>
    public double Area => Round ? Math.PI * Width * Width / 4 : Width * Height;
}

/// <summary>
/// A fitting where pipes or ducts meet (round 187): a bend, a tee or cross, a reducer or a transition - found from how the runs meet rather than drawn, shaped to
/// them, the runs stopping short of its centre where it takes them. It is not kept in the project but worked out whenever it is asked for, so it is always
/// where its runs are; an element all the same, to be drawn, scheduled, measured and sent to IFC. It is reckoned with the first of its runs - its owner - whose
/// level, phase, workset and design option it shares, and which is picked when it is clicked.
/// </summary>
public sealed class ServiceFitting : Element
{
    /// <summary>Made only where runs are found to meet - never put in the project, nor copied: it comes with its runs.</summary>
    internal ServiceFitting()
    {
    }

    public override BuiltInCategory Category => Ducted ? BuiltInCategory.DuctFittings : BuiltInCategory.PipeFittings;

    public bool Ducted { get; init; }

    public FittingKind Kind { get; init; }

    public required Element Owner { get; init; }

    public bool OwnerAtStart { get; init; }

    /// <summary>Where its runs' centre lines meet.</summary>
    public Point3D At { get; init; }

    public IReadOnlyList<FittingLeg> Legs { get; init; } = Array.Empty<FittingLeg>();

    /// <summary>What its runs carry, and the system they are on.</summary>
    public SystemKind Carries { get; init; }

    public Guid? SystemId { get; init; }

    /// <summary>A bend's change of direction; a tee's branch's off its run's flow, degrees; 0 where it has none.</summary>
    public double Angle { get; init; }

    /// <summary>A bend's radius at its centre line, mm.</summary>
    public double Radius { get; init; }

    /// <summary>A branch on a foul drain's sweep, mm: Approved Document H 1.17's 25, or 50 for a branch of 75 or more into a stack as big; 0 at 45° or elsewhere.</summary>
    public double Sweep { get; init; }

    /// <summary>Whether it is the bend at the foot of a discharge stack (Approved Document H 1.26).</summary>
    public bool StackFoot { get; init; }

    /// <summary>A pipe fitting's wall, mm, beyond the pipe it takes.</summary>
    public double Wall { get; init; }

    /// <summary>Qto: from port to port along its centre line - a junction's longest way through - mm.</summary>
    public double Length { get; init; }

    /// <summary>Qto: its section at its largest end, the fitting and the bore, mm²; and the fitting's alone where its wall is known - a pipe fitting's.</summary>
    public double GrossArea { get; init; }

    public double? NetArea { get; init; }

    /// <summary>Qto: its outside, its ends left out, mm².</summary>
    public double OuterSurface { get; init; }

    /// <summary>What it is: "90° bend", "Tee", "Swept branch", "Reducer".</summary>
    public string Name => ServiceFittings.Describe(this);

    /// <summary>Its size by its ends': "22" for a bend, "22 x 22 x 15" for a reducing tee; a duct's "300 x 200 / 150".</summary>
    public string SizeName
    {
        get
        {
            var sizes = Legs.Select(leg => leg.Size).ToList();
            return sizes.Distinct().Count() == 1 ? sizes[0] : string.Join(Ducted ? " / " : " x ", sizes);
        }
    }

    public override IEnumerable<ParameterValue> GetInstanceParameters(BimDocument document)
    {
        yield return ParameterValue.ReadOnly(FittingParameters.Fitting, () => Name);
        yield return ParameterValue.ReadOnly(PipeParameters.SystemName, () => document.Find<MepSystem>(SystemId)?.Name ?? "<none>");
        yield return ParameterValue.ReadOnly(PipeParameters.SystemType, () => Carries.Title());
        yield return ParameterValue.ReadOnly(PipeParameters.Size, () => SizeName);
        yield return ParameterValue.ReadOnly(PipeParameters.Level, () => document.FindLevel(LevelId)?.Name ?? "<none>");
        yield return ParameterValue.ReadOnly(FittingParameters.Angle, () => Math.Round(Angle, 1));
        yield return ParameterValue.ReadOnly(FittingParameters.Radius, () => Math.Round(Radius, 1));
        yield return ParameterValue.ReadOnly(PipeParameters.Length, () => Math.Round(Length, 1));
    }
}

/// <summary>
/// The fittings joining pipes and ducts (round 187), worked out from where the runs' ends meet - within 5 mm for pipes, 10 for ducts, as the networks join them -
/// carrying the same thing: two at an angle of more than 5° a bend, two straight on of different sizes a reducer (or, a round duct and a rectangular one, a
/// transition), three a tee, four a cross, more a junction. Not where the runs end at a fitting's connector, nor where drains meet under an access point, a gully
/// or an outfall, whose channel joins them; not between two flexible ducts, which bend themselves.
/// <para>
/// Shaped to the runs, which stop where it takes them. A duct's bend at the radius the pressure it loses is worked out for (<see cref="DuctNetworks.BendCoefficient"/>):
/// a smooth round bend at 1.5 times its diameter on its centre line, a flexible duct's at 1.0, a rectangular one at 1.0 times its width in the plane it turns in. A
/// pipe's bend at one diameter, its sockets going on over the pipes; the bend at the foot of a discharge stack at 200 mm at its centre line, the least Approved
/// Document H (1.26) allows; a branch into a foul drain swept at 25 mm where they are about the same size, at 50 where a branch of 75 or more joins a stack as big
/// (1.17), unless it joins at 45°. A tee's ends go far enough out to clear the runs beside them. A reducer tapers - a duct's at 15° a side, a pipe's at 30°. Those
/// proportions - a pipe fitting's socket half its diameter and 8 mm, its wall a twentieth and 1 mm, a duct fitting's 50 mm spigot beyond a tee's run and its joints'
/// 6 mm beads - are the model's, not a maker's.
/// </para>
/// </summary>
public static class ServiceFittings
{
    /// <summary>The least change of direction made with a bend, degrees: less, and the runs are joined straight.</summary>
    public const double LeastTurn = 5;

    /// <summary>The least radius at its centre line of the bend at the foot of a discharge stack, mm (Approved Document H 1.26).</summary>
    public const double StackFootRadius = 200;

    /// <summary>The sweeps of a branch into a foul drain (Approved Document H 1.17), mm.</summary>
    public const double Sweep = 25, StackSweep = 50;

    /// <summary>Two ends this far apart or more, degrees, are a junction's run straight through it.</summary>
    private const double Straight = 150;

    private const double Spigot = 50, Bead = 6;

    private sealed record End(FittingLeg Leg, Point3D At, (bool Duct, SystemKind Kind, bool Return) Carries, Guid? SystemId);

    /// <summary>Every fitting joining the project's pipes and ducts, its runs in the order the project has them - worked out once a drawing.</summary>
    public static IReadOnlyList<ServiceFitting> Of(BimDocument document) =>
        ModelCache.Of(document) is { } cache ? cache.Keep("service fittings", document, null, null, () => Work(document)) : Work(document);

    private static IReadOnlyList<ServiceFitting> Work(BimDocument document)
    {
        var ends = new List<End>();
        foreach (var pipe in document.All<Pipe>())
        {
            if (pipe.Length < 1) continue;
            var size = Nominal(pipe.SizeName(document.FindType<PipeType>(pipe.TypeId)));
            var (start, end) = pipe.Ends(document);
            var way = Unit(start, end);
            var carries = (false, pipe.Kind, pipe.Kind.HasReturn() && pipe.Return);
            var socket = 8 + 0.5 * pipe.Diameter;
            ends.Add(new End(new FittingLeg(pipe, true, way, pipe.Diameter, pipe.Diameter, true, size) { RunLength = pipe.Length, Socket = socket }, start, carries, pipe.SystemId));
            ends.Add(new End(new FittingLeg(pipe, false, Negate(way), pipe.Diameter, pipe.Diameter, true, size) { RunLength = pipe.Length, Socket = socket }, end, carries, pipe.SystemId));
        }

        foreach (var duct in document.All<Duct>())
        {
            if (duct.Length < 1) continue;
            var size = duct.Size(document);
            var round = size.Shape == DuctShape.Round;
            var flexible = document.FindType<DuctType>(duct.TypeId)?.Material == DuctMaterial.Flexible;
            var (start, end) = duct.Ends(document);
            var way = Unit(start, end);
            var carries = (true, duct.Kind, false);
            var height = round ? size.Width : size.Height;
            ends.Add(new End(new FittingLeg(duct, true, way, size.Width, height, round, size.Name) { RunLength = duct.Length, Flexible = flexible }, start, carries, duct.SystemId));
            ends.Add(new End(new FittingLeg(duct, false, Negate(way), size.Width, height, round, size.Name) { RunLength = duct.Length, Flexible = flexible }, end, carries, duct.SystemId));
        }

        if (ends.Count < 2) return Array.Empty<ServiceFitting>();

        // The ends gathered into the points where they meet, carrying the same.
        var nodes = new List<List<End>>();
        var cells = new Dictionary<(long, long, long), List<int>>();
        static (long, long, long) Cell(Point3D point) => ((long)Math.Floor(point.X / 50), (long)Math.Floor(point.Y / 50), (long)Math.Floor(point.Z / 50));
        foreach (var end in ends)
        {
            var touch = end.Carries.Duct ? DuctNetworks.Touch : PipeNetworks.Touch;
            var (x, y, z) = Cell(end.At);
            int? found = null;
            for (var dx = -1; dx <= 1 && found is null; dx++)
                for (var dy = -1; dy <= 1 && found is null; dy++)
                    for (var dz = -1; dz <= 1 && found is null; dz++)
                        if (cells.TryGetValue((x + dx, y + dy, z + dz), out var near))
                            foreach (var index in near)
                                if (nodes[index][0].Carries == end.Carries && Distance(nodes[index][0].At, end.At) <= touch)
                                {
                                    found = index;
                                    break;
                                }

            if (found is { } at) nodes[at].Add(end);
            else
            {
                nodes.Add(new List<End> { end });
                if (!cells.TryGetValue((x, y, z), out var list)) cells[(x, y, z)] = list = new List<int>();
                list.Add(nodes.Count - 1);
            }
        }

        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        List<Point3D>? connectors = null;
        List<Point2D>? accesses = null;
        HashSet<Guid>? square = null;
        var fittings = new List<ServiceFitting>();
        foreach (var node in nodes)
        {
            // A run with both its ends here is too short to hold a fitting.
            var legs = node.GroupBy(end => end.Leg.Run.Id).Where(group => group.Count() == 1).Select(group => group.First()).ToList();
            if (legs.Count < 2) continue;

            // Not at a fitting's connector, nor under a drain's access point, gully or outfall.
            connectors ??= document.All<Component>().SelectMany(component => Connectors.Placed(document, component)).Where(placed => placed.Connector.Domain != ConnectorDomain.Electrical).Select(placed => placed.At).ToList();
            var touch = legs[0].Carries.Duct ? DuctNetworks.Touch : PipeNetworks.Touch;
            if (connectors.Any(point => Distance(point, legs[0].At) <= touch)) continue;
            if (!legs[0].Carries.Duct && Drainage.IsDrainage(legs[0].Carries.Kind))
            {
                accesses ??= document.All<Component>().Where(component => document.FindType<ComponentType>(component.TypeId)?.Form is
                    ComponentForm.DrainAccess or ComponentForm.Gully or ComponentForm.FoulOutfall or ComponentForm.SurfaceWaterOutfall or ComponentForm.Soakaway).Select(component => component.Location).ToList();
                if (accesses.Any(point => point.DistanceTo(new Point2D(legs[0].At.X, legs[0].At.Y)) <= PipeNetworks.Reach)) continue;
            }

            square ??= document.All<MepSystem>().Where(system => system.Entries == StackEntries.Square).Select(system => system.Id).ToHashSet();
            if (Shape(legs, us, square) is { } fitting) fittings.Add(fitting);
        }

        return fittings;
    }

    /// <summary>The fittings at a run's ends.</summary>
    public static IReadOnlyList<ServiceFitting> At(BimDocument document, Element run) =>
        Of(document).Where(fitting => fitting.Legs.Any(leg => leg.Run.Id == run.Id)).ToList();

    /// <summary>How far each run stops short of its ends where fittings take them, mm, by the run.</summary>
    public static IReadOnlyDictionary<Guid, (double Start, double End)> Trims(IEnumerable<ServiceFitting> fittings)
    {
        var trims = new Dictionary<Guid, (double Start, double End)>();
        foreach (var fitting in fittings)
            foreach (var leg in fitting.Legs)
            {
                var known = trims.GetValueOrDefault(leg.Run.Id);
                trims[leg.Run.Id] = leg.AtStart ? (leg.Trim, known.End) : (known.Start, leg.Trim);
            }

        return trims;
    }

    /// <summary>How far one run stops short of each end, mm.</summary>
    public static (double Start, double End) TrimOf(BimDocument document, Element run) => Trims(At(document, run)).GetValueOrDefault(run.Id);

    /// <summary>A run's ends brought in so far from each, along it - where it stops at its fittings.</summary>
    public static (Point3D Start, Point3D End) Trimmed((Point3D Start, Point3D End) ends, (double Start, double End) trim)
    {
        var length = Distance(ends.Start, ends.End);
        if (length < 1 || trim.Start + trim.End <= 0) return ends;
        var way = Unit(ends.Start, ends.End);
        return (Along(ends.Start, way, trim.Start), Along(ends.End, way, -trim.End));
    }

    /// <summary>A run's fittings as its Properties say them: "90° bend at its start; tee at its end".</summary>
    public static string Describe(BimDocument document, Element run)
    {
        var said = At(document, run).SelectMany(fitting => fitting.Legs.Where(leg => leg.Run.Id == run.Id)
            .Select(leg => (leg.AtStart, Text: $"{Lower(fitting.Name)} {fitting.SizeName}"))).OrderBy(entry => entry.AtStart ? 0 : 1)
            .Select(entry => $"{entry.Text} at its {(entry.AtStart ? "start" : "end")}").ToList();
        return said.Count == 0 ? "None" : string.Join("; ", said);
    }

    /// <summary>What a fitting is called.</summary>
    public static string Describe(ServiceFitting fitting)
    {
        var drain = !fitting.Ducted && Drainage.IsDrainage(fitting.Carries);
        var reducing = fitting.Legs.Select(leg => leg.Size).Distinct().Count() > 1;
        return fitting.Kind switch
        {
            FittingKind.Bend => $"{(reducing ? "Reducing " : string.Empty)}{fitting.Angle:0}° {(fitting.StackFoot ? "rest bend" : "bend")}",
            FittingKind.Tee when drain => fitting.Sweep > 0 ? "Swept branch" : fitting.Angle is > 0 and < 75 ? $"{fitting.Angle:0}° branch" : "Branch",
            FittingKind.Tee => fitting.Angle is > 0 and < 75 ? $"{fitting.Angle:0}° tee" : "Tee",
            FittingKind.Cross => "Cross",
            FittingKind.Junction => $"{fitting.Legs.Count}-way junction",
            FittingKind.Reducer => "Reducer",
            _ => "Transition"
        };
    }

    private static string Lower(string text) => text.Length == 0 || char.IsDigit(text[0]) ? text : char.ToLowerInvariant(text[0]) + text[1..];

    /// <summary>A pipe size's name to its outside: "22 x 1.0" is a 22.</summary>
    private static string Nominal(string name) => name.IndexOf(" x ", StringComparison.Ordinal) is var at and > 0 ? name[..at] : name;

    // ---- shaping ----------------------------------------------------------------------------------

    private static ServiceFitting? Shape(IReadOnlyList<End> ends, bool us, IReadOnlySet<Guid> square)
    {
        var first = ends[0];
        var ducted = first.Carries.Duct;
        var legs = ends.Select(end => end.Leg).ToList();
        var at = new Point3D(ends.Average(end => end.At.X), ends.Average(end => end.At.Y), ends.Average(end => end.At.Z));
        var foul = !ducted && first.Carries.Kind == SystemKind.Foul;
        var drain = !ducted && Drainage.IsDrainage(first.Carries.Kind);
        double Wall(FittingLeg leg) => ducted ? 0 : 1 + 0.05 * leg.Width;

        FittingKind kind;
        double angle = 0, radius = 0, sweep = 0;
        var stackFoot = false;
        var trims = new double[legs.Count];

        if (legs.Count == 2)
        {
            var (a, b) = (legs[0], legs[1]);
            var turn = 180 - Degrees(a.Away, b.Away);
            var same = Math.Abs(a.Width - b.Width) < 0.5 && Math.Abs(a.Height - b.Height) < 0.5 && a.Round == b.Round;
            if (turn <= LeastTurn)
            {
                if (same) return null;
                kind = a.Round == b.Round ? FittingKind.Reducer : FittingKind.Transition;

                // The larger end first, tapering to the smaller.
                if (Math.Max(b.Width, b.Height) > Math.Max(a.Width, a.Height)) (legs[0], legs[1]) = (b, a);
                var step = Math.Max(Math.Abs(legs[0].Width - legs[1].Width), Math.Abs(legs[0].Height - legs[1].Height)) / 2;
                var taper = ducted ? Math.Max(100, step / Math.Tan(15 * Math.PI / 180)) : Math.Max(10, step / Math.Tan(30 * Math.PI / 180));
                trims[0] = Math.Min(taper / 2, 0.45 * legs[0].RunLength);
                trims[1] = Math.Min(taper / 2, 0.45 * legs[1].RunLength);
            }
            else
            {
                // A flexible duct bends itself.
                if (ducted && a.Flexible && b.Flexible) return null;
                kind = FittingKind.Bend;
                angle = turn;
                var span = Math.Min(turn, 170) * Math.PI / 180;
                stackFoot = drain && !us && (a.Away.Z > 0.9 && Math.Abs(b.Away.Z) < 0.5 || b.Away.Z > 0.9 && Math.Abs(a.Away.Z) < 0.5);
                var level = Math.Abs(a.Away.Z) < 0.1 && Math.Abs(b.Away.Z) < 0.1;
                radius = stackFoot ? StackFootRadius
                    : !ducted ? Math.Max(a.Width, b.Width)
                    : a.Round && b.Round ? (a.Flexible || b.Flexible ? 1.0 : 1.5) * Math.Max(a.Width, b.Width)
                    : level ? Math.Max(a.Width, b.Width) : Math.Max(a.Height, b.Height);
                var reach = radius * Math.Tan(span / 2);
                var most = 0.45 * Math.Min(a.RunLength, b.RunLength);
                if (reach > most)
                {
                    reach = most;
                    radius = reach / Math.Tan(span / 2);
                }

                trims[0] = trims[1] = reach;
            }
        }
        else
        {
            kind = legs.Count switch { 3 => FittingKind.Tee, 4 => FittingKind.Cross, _ => FittingKind.Junction };

            // Its run straight through, where two ends are nearly opposite.
            var pair = (I: -1, J: -1, Between: 0.0);
            for (var i = 0; i < legs.Count; i++)
                for (var j = i + 1; j < legs.Count; j++)
                    if (Degrees(legs[i].Away, legs[j].Away) is var between && between > pair.Between) pair = (i, j, between);
            var straight = pair.Between >= Straight;

            // Each end far enough out to clear those beside it.
            for (var i = 0; i < legs.Count; i++)
            {
                var need = 0.0;
                for (var k = 0; k < legs.Count; k++)
                {
                    if (k == i || Degrees(legs[i].Away, legs[k].Away) is var between && between >= Straight) continue;
                    var phi = Math.Clamp(Degrees(legs[i].Away, legs[k].Away), 20, Straight) * Math.PI / 180;
                    need = Math.Max(need, (Half(legs[k], legs[i]) + Wall(legs[k])) / Math.Sin(phi) + (Half(legs[i], legs[k]) + Wall(legs[i])) / Math.Tan(phi));
                }

                trims[i] = Math.Min(need + (ducted ? Spigot : 0), 0.45 * legs[i].RunLength);
            }

            if (straight && legs.Count == 3)
            {
                var branch = legs[3 - pair.I - pair.J];
                angle = Math.Min(Degrees(legs[pair.I].Away, branch.Away), Degrees(legs[pair.J].Away, branch.Away));

                // Approved Document H 1.17: swept, unless at 45°.
                if (foul && !us && angle >= 60)
                {
                    var run = Math.Max(legs[pair.I].Width, legs[pair.J].Width);
                    var stack = Math.Abs(legs[pair.I].Away.Z) > 0.9 && Math.Abs(legs[pair.J].Away.Z) > 0.9;
                    sweep = stack && first.SystemId is { } system && square.Contains(system) ? 0
                        : stack && branch.Width >= 75 && Math.Abs(branch.Width - run) < 1 ? StackSweep
                        : Math.Abs(branch.Width - run) <= 0.25 * run ? Sweep : 0;
                }
            }
        }

        var shaped = legs.Select((leg, i) => leg with { Trim = trims[i] }).ToList();
        var owner = shaped[0];
        var (length, gross, net, surface) = Measure(kind, shaped, radius, angle, ducted, Wall);
        return new ServiceFitting
        {
            Id = IdOf(owner.Run.Id, owner.AtStart), Owner = owner.Run, OwnerAtStart = owner.AtStart, Ducted = ducted, Kind = kind, At = at, Legs = shaped,
            Carries = first.Carries.Kind, SystemId = first.SystemId, Angle = angle, Radius = radius, Sweep = sweep, StackFoot = stackFoot,
            Wall = ducted ? 0 : shaped.Max(Wall), Length = length, GrossArea = gross, NetArea = net, OuterSurface = surface,
            TypeId = Guid.Empty, LevelId = owner.Run.LevelId, PhaseCreated = owner.Run.PhaseCreated, PhaseDemolished = owner.Run.PhaseDemolished,
            Workset = owner.Run.Workset, DesignOptionId = owner.Run.DesignOptionId
        };
    }

    /// <summary>How far a run's section reaches from its centre line toward another end, in the plane the two are in, mm.</summary>
    private static double Half(FittingLeg leg, FittingLeg other) =>
        leg.Round ? leg.Width / 2
        : Math.Abs(leg.Away.Z) > 0.9 ? Math.Max(leg.Width, leg.Height) / 2
        : Math.Abs(other.Away.Z) < 0.1 ? leg.Width / 2 : leg.Height / 2;

    /// <summary>
    /// IFC4's base quantities for a fitting (Qto_PipeFittingBaseQuantities, Qto_DuctFittingBaseQuantities): its length from port to port along its centre line -
    /// a junction's longest way through; its section at its largest end with its bore, and without where its wall is known; and its outside, its ends left out.
    /// </summary>
    private static (double Length, double Gross, double? Net, double Surface) Measure(FittingKind kind, IReadOnlyList<FittingLeg> legs, double radius, double angle, bool ducted, Func<FittingLeg, double> wall)
    {
        double Outside(FittingLeg leg) => leg.Round ? leg.Width + 2 * wall(leg) : 0;
        double Girth(FittingLeg leg) => leg.Round ? Math.PI * Outside(leg) : 2 * (leg.Width + leg.Height);
        var largest = legs.OrderByDescending(leg => leg.Area).First();

        double length;
        double surface;
        switch (kind)
        {
            case FittingKind.Bend:
                length = radius * Math.Min(angle, 170) * Math.PI / 180;
                surface = legs.Max(Girth) * length + legs.Sum(leg => Girth(leg) * leg.Socket);
                break;
            case FittingKind.Reducer or FittingKind.Transition:
                length = legs[0].Trim + legs[1].Trim;
                surface = (Girth(legs[0]) + Girth(legs[1])) / 2 * length + legs.Sum(leg => Girth(leg) * leg.Socket);
                break;
            default:
                length = legs.SelectMany((a, i) => legs.Skip(i + 1).Select(b => a.Trim + b.Trim)).DefaultIfEmpty(0).Max();
                surface = legs.Sum(leg => Girth(leg) * (leg.Trim + leg.Socket));
                break;
        }

        if (ducted) return (length, largest.Area, null, surface);
        var outside = Outside(largest);
        var gross = Math.PI * outside * outside / 4;
        return (length, gross, gross - largest.Area, surface);
    }

    /// <summary>A fitting's id, the same each time it is worked out: its owner's, with the end it is at.</summary>
    public static Guid IdOf(Guid run, bool atStart)
    {
        var bytes = run.ToByteArray();
        bytes[15] ^= atStart ? (byte)0x60 : (byte)0x61;
        bytes[14] ^= 0xF7;
        return new Guid(bytes);
    }

    // ---- 3D ---------------------------------------------------------------------------------------

    /// <summary>
    /// A fitting in 3D, in its system's colour, as its owner's: a bend swept round on its centre line, a tee's or cross's ends out from its centre, a reducer
    /// tapering - a pipe fitting with its sockets over the pipes, a duct fitting with a bead at each joint.
    /// </summary>
    public static Mesh3D? Mesh(ServiceFitting fitting)
    {
        var mesh = new Mesh3D(fitting.Owner.Id, fitting.Owner.LevelId, fitting.Ducted ? MeshKind.Duct : MeshKind.Pipe, fitting.Carries.Colour(), $"{fitting.Name} {fitting.SizeName}");
        var at = fitting.At;
        double Outer(FittingLeg leg) => leg.Width / 2 + (fitting.Ducted ? 0 : fitting.Wall);

        switch (fitting.Kind)
        {
            case FittingKind.Bend:
            {
                var (a, b) = (fitting.Legs[0], fitting.Legs[1]);
                var path = Arc(at, a, b, fitting.Radius, fitting.Angle);
                if (a.Round && b.Round) mesh.AddTube(path, Math.Max(Outer(a), Outer(b)), 16);
                else SweepSection(mesh, path, a.Width, a.Height);
                break;
            }
            case FittingKind.Reducer or FittingKind.Transition:
            {
                var (big, small) = (fitting.Legs[0], fitting.Legs[1]);
                var (from, to) = (big.Port(at), small.Port(at));
                if (big.Round && small.Round) Frustum(mesh, from, Outer(big), to, Outer(small));
                else Taper(mesh, from, big.Width, big.Height, to, small.Width, small.Height);
                break;
            }
            default:
            {
                var legs = fitting.Legs;
                var straight = legs.SelectMany((a, i) => legs.Skip(i + 1).Select(b => Degrees(a.Away, b.Away))).Any(between => between >= Straight);

                // Its run straight through in one piece where its two ends are the same size; the rest out from its centre.
                var through = (I: -1, J: -1);
                for (var i = 0; i < legs.Count; i++)
                    for (var j = i + 1; j < legs.Count; j++)
                        if (through.I < 0 && Degrees(legs[i].Away, legs[j].Away) >= Straight && legs[i].Round == legs[j].Round
                            && Math.Abs(legs[i].Width - legs[j].Width) < 0.5 && Math.Abs(legs[i].Height - legs[j].Height) < 0.5)
                            through = (i, j);
                void Piece(Point3D from, Point3D to, FittingLeg leg)
                {
                    if (leg.Round) mesh.AddTube(new[] { from, to }, Outer(leg), 16);
                    else Prism(mesh, from, to, leg.Width, leg.Height);
                }

                for (var i = 0; i < legs.Count; i++)
                {
                    if (i == through.J) continue;
                    if (i == through.I) Piece(legs[i].Port(at), legs[through.J].Port(at), legs[i]);
                    else Piece(at, legs[i].Port(at), legs[i]);
                }

                // Where no run goes straight through, a hub at the centre to close the ends' corners.
                if (!straight)
                {
                    var most = fitting.Legs.Max(leg => leg.Round ? Outer(leg) : Math.Max(leg.Width, leg.Height) / 2);
                    if (fitting.Legs.All(leg => leg.Round)) Sphere(mesh, at, most);
                    else Prism(mesh, Along(at, new Point3D(-1, 0, 0), most), Along(at, new Point3D(1, 0, 0), most), 2 * most, 2 * most);
                }

                break;
            }
        }

        // A pipe fitting's sockets, over the pipes; a duct fitting's beads at its joints.
        foreach (var leg in fitting.Legs)
        {
            var port = leg.Port(at);
            if (!fitting.Ducted) mesh.AddTube(new[] { port, Along(port, leg.Away, leg.Socket) }, Outer(leg), 16);
            else if (leg.Round) mesh.AddTube(new[] { Along(port, leg.Away, -10), Along(port, leg.Away, 10) }, leg.Width / 2 + Bead, 16);
            else Prism(mesh, Along(port, leg.Away, -10), Along(port, leg.Away, 10), leg.Width + 2 * Bead, leg.Height + 2 * Bead);
        }

        return mesh.IsEmpty ? null : mesh;
    }

    /// <summary>A bend's centre line: from one port round its arc to the other.</summary>
    public static IReadOnlyList<Point3D> Arc(Point3D at, FittingLeg a, FittingLeg b, double radius, double angle)
    {
        var span = Math.Min(angle, 170) * Math.PI / 180;
        var (from, to) = (a.Port(at), b.Port(at));
        var inward = Unit(new Point3D(0, 0, 0), new Point3D(a.Away.X + b.Away.X, a.Away.Y + b.Away.Y, a.Away.Z + b.Away.Z));
        var centre = Along(at, inward, radius / Math.Cos(span / 2));
        var (va, vb) = (Minus(from, centre), Minus(to, centre));
        var steps = Math.Max(6, (int)Math.Ceiling(Math.Min(angle, 170) / 7.5));
        var points = new List<Point3D>();
        for (var k = 0; k <= steps; k++)
        {
            var s = (double)k / steps;
            var (p, q) = (Math.Sin((1 - s) * span) / Math.Sin(span), Math.Sin(s * span) / Math.Sin(span));
            points.Add(new Point3D(centre.X + va.X * p + vb.X * q, centre.Y + va.Y * p + vb.Y * q, centre.Z + va.Z * p + vb.Z * q));
        }

        return points;
    }

    /// <summary>The way across and the way up a rectangular duct's section going one way, as its own body has them: across level, or along x where it rises.</summary>
    private static (Point3D Across, Point3D Up) Frame(Point3D way)
    {
        var flat = Math.Sqrt(way.X * way.X + way.Y * way.Y);
        var across = flat > 1e-6 ? new Point3D(-way.Y / flat, way.X / flat, 0) : new Point3D(1, 0, 0);
        return (across, Normalised(Cross(way, across)));
    }

    private static IReadOnlyList<Point3D> Rectangle(Point3D at, Point3D across, Point3D up, double width, double height)
    {
        var (w, h) = (width / 2, height / 2);
        Point3D Corner(double a, double u) => new(at.X + across.X * a + up.X * u, at.Y + across.Y * a + up.Y * u, at.Z + across.Z * a + up.Z * u);
        return new[] { Corner(-w, -h), Corner(w, -h), Corner(w, h), Corner(-w, h) };
    }

    private static IReadOnlyList<Point3D> Circle(Point3D at, Point3D across, Point3D up, double radius, int sides = 16) =>
        Enumerable.Range(0, sides).Select(k => 2 * Math.PI * k / sides)
            .Select(t => new Point3D(at.X + (across.X * Math.Cos(t) + up.X * Math.Sin(t)) * radius, at.Y + (across.Y * Math.Cos(t) + up.Y * Math.Sin(t)) * radius, at.Z + (across.Z * Math.Cos(t) + up.Z * Math.Sin(t)) * radius))
            .ToList();

    /// <summary>The sides between two rings of as many corners, facing out from the line between their centres.</summary>
    internal static void Loft(Mesh3D mesh, IReadOnlyList<Point3D> near, Point3D nearCentre, IReadOnlyList<Point3D> far, Point3D farCentre)
    {
        var middle = Mid(nearCentre, farCentre);
        for (var i = 0; i < near.Count; i++)
        {
            var j = (i + 1) % near.Count;
            var face = Mid(Mid(near[i], near[j]), Mid(far[i], far[j]));
            mesh.AddFace(near[i], near[j], far[j], far[i], Minus(face, middle));
        }
    }

    internal static void Cap(Mesh3D mesh, IReadOnlyList<Point3D> ring, Point3D centre, Point3D facing) =>
        mesh.AddFace(new[] { centre }.Concat(ring).ToList(), Enumerable.Range(1, ring.Count).Select(k => (0, k, k % ring.Count + 1)).ToList(), facing);

    /// <summary>A rectangular duct's body straight from one point to another, as its own body is.</summary>
    internal static void Prism(Mesh3D mesh, Point3D from, Point3D to, double width, double height) => Taper(mesh, from, width, height, to, width, height);

    /// <summary>A rectangular body from one section to another: a reducer, or a transition to a round duct's diameter square.</summary>
    private static void Taper(Mesh3D mesh, Point3D from, double fromWidth, double fromHeight, Point3D to, double toWidth, double toHeight)
    {
        if (Distance(from, to) < 0.5) return;
        var way = Unit(from, to);
        var (across, up) = Frame(way);
        var (near, far) = (Rectangle(from, across, up, fromWidth, fromHeight), Rectangle(to, across, up, toWidth, toHeight));
        Loft(mesh, near, from, far, to);
        Cap(mesh, near, from, Negate(way));
        Cap(mesh, far, to, way);
    }

    /// <summary>A round body from one radius to another.</summary>
    private static void Frustum(Mesh3D mesh, Point3D from, double fromRadius, Point3D to, double toRadius)
    {
        if (Distance(from, to) < 0.5) return;
        var way = Unit(from, to);
        var (across, up) = Frame(way);
        var (near, far) = (Circle(from, across, up, fromRadius), Circle(to, across, up, toRadius));
        Loft(mesh, near, from, far, to);
        Cap(mesh, near, from, Negate(way));
        Cap(mesh, far, to, way);
    }

    /// <summary>A rectangular section swept along a bend's centre line, its sides carried round without twisting.</summary>
    private static void SweepSection(Mesh3D mesh, IReadOnlyList<Point3D> path, double width, double height)
    {
        if (path.Count < 2) return;
        var ways = path.Select((point, i) => i == 0 ? Unit(path[0], path[1]) : i == path.Count - 1 ? Unit(path[^2], path[^1]) : Unit(path[i - 1], path[i + 1])).ToList();
        var (across, _) = Frame(ways[0]);
        var rings = new List<IReadOnlyList<Point3D>>();
        for (var i = 0; i < path.Count; i++)
        {
            across = Normalised(Minus(across, Scale(ways[i], Dot(across, ways[i]))));
            rings.Add(Rectangle(path[i], across, Normalised(Cross(ways[i], across)), width, height));
        }

        for (var i = 0; i + 1 < path.Count; i++) Loft(mesh, rings[i], path[i], rings[i + 1], path[i + 1]);
        Cap(mesh, rings[0], path[0], Negate(ways[0]));
        Cap(mesh, rings[^1], path[^1], ways[^1]);
    }

    /// <summary>A ball: a junction's hub where no run goes straight through it.</summary>
    private static void Sphere(Mesh3D mesh, Point3D at, double radius)
    {
        var (across, up) = (new Point3D(1, 0, 0), new Point3D(0, 1, 0));
        var rings = Enumerable.Range(1, 7).Select(k => -Math.PI / 2 + Math.PI * k / 8)
            .Select(t => (Centre: new Point3D(at.X, at.Y, at.Z + radius * Math.Sin(t)), Ring: Circle(new Point3D(at.X, at.Y, at.Z + radius * Math.Sin(t)), across, up, radius * Math.Cos(t)))).ToList();
        for (var k = 0; k + 1 < rings.Count; k++) Loft(mesh, rings[k].Ring, at, rings[k + 1].Ring, at);
        Fan(mesh, new Point3D(at.X, at.Y, at.Z - radius), rings[0].Ring, at);
        Fan(mesh, new Point3D(at.X, at.Y, at.Z + radius), rings[^1].Ring, at);
    }

    private static void Fan(Mesh3D mesh, Point3D apex, IReadOnlyList<Point3D> ring, Point3D inside)
    {
        for (var k = 0; k < ring.Count; k++)
        {
            var next = ring[(k + 1) % ring.Count];
            var face = new Point3D((apex.X + ring[k].X + next.X) / 3, (apex.Y + ring[k].Y + next.Y) / 3, (apex.Z + ring[k].Z + next.Z) / 3);
            mesh.AddFace(new[] { apex, ring[k], next }, new[] { (0, 1, 2) }, Minus(face, inside));
        }
    }

    // ---- vectors ----------------------------------------------------------------------------------

    internal static Point3D Along(Point3D from, Point3D way, double distance) => new(from.X + way.X * distance, from.Y + way.Y * distance, from.Z + way.Z * distance);

    internal static double Distance(Point3D a, Point3D b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2) + Math.Pow(a.Z - b.Z, 2));

    internal static Point3D Minus(Point3D a, Point3D b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    internal static Point3D Mid(Point3D a, Point3D b) => new((a.X + b.X) / 2, (a.Y + b.Y) / 2, (a.Z + b.Z) / 2);

    internal static Point3D Negate(Point3D a) => new(-a.X, -a.Y, -a.Z);

    internal static Point3D Scale(Point3D a, double s) => new(a.X * s, a.Y * s, a.Z * s);

    internal static double Dot(Point3D a, Point3D b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    internal static Point3D Cross(Point3D a, Point3D b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

    internal static Point3D Normalised(Point3D a)
    {
        var length = Math.Sqrt(Dot(a, a));
        return length < 1e-12 ? new Point3D(1, 0, 0) : Scale(a, 1 / length);
    }

    internal static Point3D Unit(Point3D from, Point3D to) => Normalised(Minus(to, from));

    /// <summary>The angle between two ways, degrees.</summary>
    internal static double Degrees(Point3D a, Point3D b) => Math.Acos(Math.Clamp(Dot(a, b), -1, 1)) * 180 / Math.PI;
}

public static class FittingParameters
{
    public static readonly ParameterDefinition Fitting = new("Fitting", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.IdentityData);
    public static readonly ParameterDefinition Angle = new("Angle", ParameterDataType.Angle, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Radius = new("Bend Radius", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Fittings = new("Fittings", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
}
