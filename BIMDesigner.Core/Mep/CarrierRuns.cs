using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Mep;

/// <summary>
/// A straight length of something electrical on a storey - a cable tray or trunking, a conduit, a busway (round 245): from one end to the other, so high above
/// the storey's level at each, and whether it is fire-stopped where it passes through what separates compartments.
/// </summary>
public abstract class ElectricalRun : Element
{
    public Point2D Start { get; set; }

    public Point2D End { get; set; }

    /// <summary>How high it is above its level at its start, and at its end, mm: a conduit's centre line; a tray's or a busway's underside.</summary>
    public double StartOffset { get; set; } = 2700;

    public double EndOffset { get; set; } = 2700;

    /// <summary>Whether it is fire-stopped, round it and - where that is asked - inside it, where it passes through a wall or floor keeping fire back.</summary>
    public bool FireStopped { get; set; }

    public bool Upright => Start.DistanceTo(End) < 1;

    /// <summary>Its line at each end, in the model: its centre, or its underside.</summary>
    public (Point3D Start, Point3D End) Ends(BimDocument document)
    {
        var level = document.FindLevel(LevelId)?.Elevation ?? 0;
        return (Point3D.On(Start, level + StartOffset), Point3D.On(End, level + EndOffset));
    }

    public double Length
    {
        get
        {
            var rise = EndOffset - StartOffset;
            return Math.Sqrt(Math.Pow(Start.DistanceTo(End), 2) + rise * rise);
        }
    }

    /// <summary>Its outside: its width across and its height, or a round one's diameter as both, mm.</summary>
    public abstract (double Width, double Height, bool Round) Section(BimDocument document);

    /// <summary>Its size as it is said: "300 x 50", "20", "400 A".</summary>
    public abstract string SizeSaid(BimDocument document);
}

/// <summary>A run that carries circuits' cables: a cable tray, ladder, basket or trunking, or a conduit.</summary>
public abstract class CableCarrier : ElectricalRun
{
    /// <summary>The circuits whose cables run in it: power, lighting and switching circuits and fire alarm systems.</summary>
    public List<Guid> Circuits { get; } = new();

    /// <summary>Whether it closes its cables in - a conduit, or trunking under its lid - as single-core cables without a sheath must be.</summary>
    public abstract bool Encloses(BimDocument document);
}

/// <summary>One end of a run, where it is and the way the run goes from it.</summary>
public sealed record RunEnd(ElectricalRun Run, bool AtStart, Point3D At, Point3D Away);

/// <summary>Where electrical runs of one kind meet, end to end, and the way each lies (round 245).</summary>
public static class CarrierRuns
{
    /// <summary>How near two ends are to be joined, mm.</summary>
    public const double Touch = 10;

    /// <summary>The points where ends of one kind of run are - each with the ends at it, in the order the project has the runs - worked out once a drawing.</summary>
    public static IReadOnlyList<IReadOnlyList<RunEnd>> Meets<T>(BimDocument document) where T : ElectricalRun =>
        ModelCache.Of(document) is { } cache ? cache.Keep($"{typeof(T).Name} meets", document, null, null, () => Gather<T>(document)) : Gather<T>(document);

    private static IReadOnlyList<IReadOnlyList<RunEnd>> Gather<T>(BimDocument document) where T : ElectricalRun
    {
        var nodes = new List<List<RunEnd>>();
        var cells = new Dictionary<(long, long, long), List<int>>();
        static (long X, long Y, long Z) Cell(Point3D point) => ((long)Math.Floor(point.X / 50), (long)Math.Floor(point.Y / 50), (long)Math.Floor(point.Z / 50));
        foreach (var run in document.All<T>().Where(run => run.Length >= 1))
        {
            var (start, end) = run.Ends(document);
            var way = ServiceFittings.Unit(start, end);
            foreach (var each in new[] { new RunEnd(run, true, start, way), new RunEnd(run, false, end, ServiceFittings.Negate(way)) })
            {
                var (x, y, z) = Cell(each.At);
                int? found = null;
                for (var dx = -1; dx <= 1 && found is null; dx++)
                    for (var dy = -1; dy <= 1 && found is null; dy++)
                        for (var dz = -1; dz <= 1 && found is null; dz++)
                            if (cells.TryGetValue((x + dx, y + dy, z + dz), out var near))
                                found = near.Where(index => ServiceFittings.Distance(nodes[index][0].At, each.At) <= Touch).Select(index => (int?)index).FirstOrDefault();

                if (found is { } at) nodes[at].Add(each);
                else
                {
                    nodes.Add(new List<RunEnd> { each });
                    if (!cells.TryGetValue((x, y, z), out var list)) cells[(x, y, z)] = list = new List<int>();
                    list.Add(nodes.Count - 1);
                }
            }
        }

        return nodes;
    }

    /// <summary>
    /// The way a run goes, the way across it and the way its open side - its top - faces. One along the storey has its top up; one rising or dropping is turned to the
    /// run along the storey it goes on from, as a bend between them carries it round: its top facing back over that run where it rises from it, and on from it where it
    /// drops. One that goes on from none faces north.
    /// </summary>
    public static (Point3D Along, Point3D Across, Point3D Up) Frame(BimDocument document, ElectricalRun run)
    {
        var (start, end) = run.Ends(document);
        var along = ServiceFittings.Unit(start, end);
        var flat = Math.Sqrt(along.X * along.X + along.Y * along.Y);
        if (flat > 1e-6)
        {
            var across = new Point3D(-along.Y / flat, along.X / flat, 0);
            return (along, across, ServiceFittings.Cross(along, across));
        }

        var up = new Point3D(0, 1, 0);
        if (run is not Conduit)
        {
            var meets = run is Busway ? Meets<Busway>(document) : Meets<CableTray>(document);
            foreach (var node in meets)
            {
                if (node.FirstOrDefault(each => ReferenceEquals(each.Run, run)) is not { } own) continue;
                if (node.FirstOrDefault(each => !each.Run.Upright && !ReferenceEquals(each.Run, run)) is not { } level) continue;

                // The way the level run comes to the riser: the riser's top faces back along it going up, and on along it going down.
                var length = Math.Sqrt(level.Away.X * level.Away.X + level.Away.Y * level.Away.Y);
                if (length < 1e-6) continue;
                var back = new Point3D(level.Away.X / length, level.Away.Y / length, 0);
                up = own.Away.Z > 0 ? back : ServiceFittings.Negate(back);
                break;
            }
        }

        return (along, ServiceFittings.Cross(up, along), up);
    }

    /// <summary>A run's centre line: its own, or half its height over its underside.</summary>
    public static (Point3D Start, Point3D End) CentreLine(BimDocument document, ElectricalRun run)
    {
        var (start, end) = run.Ends(document);
        if (run is Conduit) return (start, end);
        var up = Frame(document, run).Up;
        var half = run.Section(document).Height / 2;
        return (ServiceFittings.Along(start, up, half), ServiceFittings.Along(end, up, half));
    }

    /// <summary>
    /// A section of rectangles - each so far across, so high over the line - swept along a line of points, turned with it without twisting and mitred at each corner. A bend's
    /// line in short lengths is cut square, at its ends, to the ways given - the runs it joins - rather than to its first and last length.
    /// </summary>
    internal static void Sweep(Mesh3D mesh, IReadOnlyList<Point3D> path, Point3D across, Point3D up, IReadOnlyList<(double A0, double A1, double U0, double U1)> strips,
        (Point3D Into, Point3D Out)? square = null)
    {
        if (path.Count < 2) return;

        // The way into each point and the way on from it: a length each, and the runs' own ways before the first and after the last.
        var lengths = path.Zip(path.Skip(1), ServiceFittings.Unit).ToList();
        var ways = lengths.Prepend(square?.Into ?? lengths[0]).Append(square?.Out ?? lengths[^1]).ToList();
        var frames = new List<(Point3D Across, Point3D Up)> { (across, up) };
        for (var i = 1; i < ways.Count; i++)
        {
            // Turned from one length to the next as little as takes the one way to the other.
            var (from, to) = (ways[i - 1], ways[i]);
            var axis = ServiceFittings.Cross(from, to);
            var sine = Math.Sqrt(ServiceFittings.Dot(axis, axis));
            var (a, u) = frames[^1];
            if (sine > 1e-9)
            {
                var unit = ServiceFittings.Scale(axis, 1 / sine);
                var cosine = ServiceFittings.Dot(from, to);
                Point3D Turned(Point3D v)
                {
                    var cross = ServiceFittings.Cross(unit, v);
                    var along = ServiceFittings.Dot(unit, v) * (1 - cosine);
                    return new Point3D(v.X * cosine + cross.X * sine + unit.X * along, v.Y * cosine + cross.Y * sine + unit.Y * along, v.Z * cosine + cross.Z * sine + unit.Z * along);
                }

                (a, u) = (Turned(a), Turned(u));
            }

            frames.Add((a, u));
        }

        foreach (var (a0, a1, u0, u1) in strips)
        {
            var rings = new List<IReadOnlyList<Point3D>>();
            var centres = new List<Point3D>();
            for (var i = 0; i < path.Count; i++)
            {
                var into = i == path.Count - 1 ? ways[^1] : ways[i];
                var onward = i == 0 ? ways[0] : ways[i + 1];
                var (a, u) = i == path.Count - 1 ? frames[^1] : frames[i];
                var mitre = ServiceFittings.Normalised(new Point3D(into.X + onward.X, into.Y + onward.Y, into.Z + onward.Z));
                var lean = ServiceFittings.Dot(into, mitre);
                var at = path[i];
                Point3D Corner(double x, double y)
                {
                    var offset = new Point3D(a.X * x + u.X * y, a.Y * x + u.Y * y, a.Z * x + u.Z * y);
                    var slide = lean < 1e-6 ? 0 : -ServiceFittings.Dot(offset, mitre) / lean;
                    return new Point3D(at.X + offset.X + into.X * slide, at.Y + offset.Y + into.Y * slide, at.Z + offset.Z + into.Z * slide);
                }

                var ring = new[] { Corner(a0, u0), Corner(a1, u0), Corner(a1, u1), Corner(a0, u1) };
                rings.Add(ring);
                centres.Add(ServiceFittings.Mid(ring[0], ring[2]));
            }

            for (var i = 0; i + 1 < rings.Count; i++) ServiceFittings.Loft(mesh, rings[i], centres[i], rings[i + 1], centres[i + 1]);
            ServiceFittings.Cap(mesh, rings[0], centres[0], ServiceFittings.Negate(ways[0]));
            ServiceFittings.Cap(mesh, rings[^1], centres[^1], ways[^1]);
        }
    }
}

/// <summary>
/// A tray, a conduit or a busway cut in two at a point along it, for another to be joined there with a tee or a box: the second part as the first is, a conduit's box and
/// the boards off a busway with the part they are on.
/// </summary>
public sealed class SplitElectricalRunCommand : IUndoableCommand
{
    private readonly BimDocument _document;
    private readonly ElectricalRun _run;
    private readonly Point2D _at, _end;
    private readonly double _atOffset, _endOffset;
    private readonly bool _boxAtEnd;
    private readonly IReadOnlyList<Guid> _boards = Array.Empty<Guid>(), _near = Array.Empty<Guid>();

    public SplitElectricalRunCommand(BimDocument document, ElectricalRun run, Point2D at)
    {
        (_document, _run, _end, _endOffset) = (document, run, run.End, run.EndOffset);
        var length = run.Start.DistanceTo(run.End);
        var t = length < 1e-9 ? 0 : Math.Clamp(run.Start.DistanceTo(at) / length, 0, 1);
        _at = run.Start + (run.End - run.Start) * t;
        _atOffset = run.StartOffset + (run.EndOffset - run.StartOffset) * t;

        Second = (ElectricalRun)ElementCopy.Clone(run)!;
        (Second.Start, Second.StartOffset) = (_at, _atOffset);
        if (run is Conduit conduit)
        {
            _boxAtEnd = conduit.BoxAtEnd;
            ((Conduit)Second).BoxAtStart = false;
        }

        if (run is Busway busway)
        {
            _boards = busway.Boards.ToList();
            bool Near(Guid id) => document.Find<Architecture.Component>(id) is not { } board || (board.Location - run.Start).Dot(run.End - run.Start) <= t * length * length;
            _near = _boards.Where(Near).ToList();
            ((Busway)Second).Boards.RemoveAll(id => _near.Contains(id));
        }
    }

    public ElectricalRun Second { get; }

    /// <summary>Where it is cut, in the model.</summary>
    public Point3D At => Point3D.On(_at, (_document.FindLevel(_run.LevelId)?.Elevation ?? 0) + _atOffset);

    public string Name => "Split";

    public void Redo()
    {
        (_run.End, _run.EndOffset) = (_at, _atOffset);
        if (_run is Conduit conduit) conduit.BoxAtEnd = false;
        SetBoards(_near);
        _document.Add(Second);
    }

    public void Undo()
    {
        _document.Remove(Second);
        (_run.End, _run.EndOffset) = (_end, _endOffset);
        if (_run is Conduit conduit) conduit.BoxAtEnd = _boxAtEnd;
        SetBoards(_boards);
    }

    private void SetBoards(IReadOnlyList<Guid> boards)
    {
        if (_run is not Busway busway) return;
        busway.Boards.Clear();
        busway.Boards.AddRange(boards);
    }
}

/// <summary>A run's end taken along its own line: the corner a run turns at, where the length on from it is set aside of where it was clicked.</summary>
public sealed class StretchElectricalRunCommand : IUndoableCommand
{
    private readonly ElectricalRun _run;
    private readonly Point2D _before, _after;

    public StretchElectricalRunCommand(ElectricalRun run, Point2D end) => (_run, _before, _after) = (run, run.End, end);

    public string Name => "Stretch";

    public void Redo() => _run.End = _after;

    public void Undo() => _run.End = _before;
}

public static class CarrierParameters
{
    public static readonly ParameterDefinition Fill = new("Cable Fill", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Analytical);
    public static readonly ParameterDefinition FireStopped = new("Fire-Stopped", ParameterDataType.YesNo, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Wanting = new("Wanting", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Analytical);
}
