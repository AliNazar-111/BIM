using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Mep;

/// <summary>
/// The pipes, ducts, conduits, cable trays and busways that meet what is moving - a fitting's connector, a board's top, or the end of a run of its kind moved with it -
/// and follow it.
/// The end that meets it goes where the connector or the end goes, the run stretching to it; an upright drop goes whole, keeping
/// upright, and what meets its other end follows that in turn. Each end keeps the little it stood off what it met, so moving there
/// and back puts it back where it was. A conduit meets a fitting as far as the fitting is its box (<see cref="ConduitRuns.Reach"/>), where no other
/// fitting is nearer: those standing side by side into one go with it, and round with it as it turns.
///
/// Worked out from where things stand when it is made: <see cref="Follow"/> then sets each end to follow wherever what it met now
/// is - while a drag goes on, after a move, and after the move is undone, the fitting back where it was.
/// </summary>
public sealed class RunsFollowing
{
    private readonly BimDocument _document;
    private readonly List<Follower> _followers;

    private sealed record Follower(Element Run, bool AtStart, Func<Point3D> Source, double Dx, double Dy, double Dz, Component? Fitting, Vector2D Across);

    private RunsFollowing(BimDocument document, List<Follower> followers) => (_document, _followers) = (document, followers);

    /// <summary>Whether nothing follows.</summary>
    public bool IsEmpty => _followers.Count == 0;

    /// <summary>The runs that follow, each once.</summary>
    public IReadOnlyList<Element> Runs => _followers.Select(follower => follower.Run).Distinct().ToList();

    /// <summary>The runs meeting what is moving, as they stand now.</summary>
    public static RunsFollowing For(BimDocument document, IEnumerable<Element> moving)
    {
        var set = moving.ToHashSet();
        var sources = new Queue<(Point3D At, Type Kind, Func<Point3D> Now, Component? Fitting)>();
        foreach (var fitting in set.OfType<Component>())
        {
            var placed = Connectors.Placed(document, fitting);
            for (var i = 0; i < placed.Count; i++)
            {
                var index = i;
                var kind = placed[i].Connector.Domain switch { ConnectorDomain.Pipe => typeof(Pipe), ConnectorDomain.Duct => typeof(Duct), _ => typeof(Conduit) };
                sources.Enqueue((placed[i].At, kind, () => Connectors.Placed(document, fitting)[index].At, fitting));
            }

            if (document.FindType<ComponentType>(fitting.TypeId)?.Form == ComponentForm.ConsumerUnit)
                sources.Enqueue((Busways.TopOf(document, fitting), typeof(Busway), () => Busways.TopOf(document, fitting), fitting));
        }

        foreach (var run in set.Where(element => element is Pipe or Duct or ElectricalRun))
        {
            var (start, end) = EndsOf(document, run);
            sources.Enqueue((start, run.GetType(), () => EndsOf(document, run).Start, null));
            sources.Enqueue((end, run.GetType(), () => EndsOf(document, run).End, null));
        }

        var followers = new List<Follower>();
        if (sources.Count == 0) return new RunsFollowing(document, followers);

        var runs = document.All<Pipe>().Cast<Element>().Concat(document.All<Duct>()).Concat(document.Elements.OfType<ElectricalRun>()).Where(run => !set.Contains(run))
            .Select(run => (Run: run, Ends: EndsOf(document, run), Touch: run switch { Pipe => PipeNetworks.Touch, Duct => DuctNetworks.Touch, _ => CarrierRuns.Touch })).ToList();
        var taken = new HashSet<(Element, bool)>();

        // The cable connections staying where they are, which keep the conduits nearer them.
        var staying = new Lazy<List<Point3D>>(() => document.All<Component>().Where(fitting => !set.Contains(fitting)).SelectMany(fitting => Connectors.Placed(document, fitting))
            .Where(placed => placed.Connector.Domain == ConnectorDomain.Electrical).Select(placed => placed.At).ToList());
        while (sources.Count > 0)
        {
            var source = sources.Dequeue();
            foreach (var (run, (start, end), touch) in runs)
            {
                if (run.GetType() != source.Kind) continue;
                foreach (var atStart in Distance(start, source.At) <= Distance(end, source.At) ? new[] { true, false } : new[] { false, true })
                {
                    var at = atStart ? start : end;
                    var apart = Distance(at, source.At);
                    var boxed = source.Fitting is not null && run is Conduit && apart > touch && apart <= ConduitRuns.Reach && !staying.Value.Any(other => Distance(at, other) < apart);
                    if (apart > touch && !boxed || !taken.Add((run, atStart))) continue;
                    followers.Add(Off(run, atStart, source.Now, at, source.At, source.Fitting));

                    // An upright drop goes whole: its other end with the same source, and what meets that end follows it.
                    if (!Upright(run) || !taken.Add((run, !atStart))) continue;
                    var other = atStart ? end : start;
                    followers.Add(Off(run, !atStart, source.Now, other, source.At, source.Fitting));
                    var otherAtStart = !atStart;
                    sources.Enqueue((other, source.Kind, () => otherAtStart ? EndsOf(document, run).Start : EndsOf(document, run).End, null));
                }
            }
        }

        return new RunsFollowing(document, followers);
    }

    /// <summary>Sets each following end to where what it met now is, off it as it stood.</summary>
    public void Follow()
    {
        foreach (var follower in _followers)
        {
            var source = follower.Source();
            var off = new Vector2D(follower.Dx, follower.Dy);
            if (follower.Fitting?.Across is { } across && across != follower.Across)
            {
                // Round with the fitting, as far along its width and out from it as it stood.
                var (along, outward) = (off.Dot(follower.Across), follower.Across.Cross(off));
                off = across * along + across.PerpendicularLeft() * outward;
            }

            Set(_document, follower.Run, follower.AtStart, new Point3D(source.X + off.X, source.Y + off.Y, source.Z + follower.Dz));
        }
    }

    private static Follower Off(Element run, bool atStart, Func<Point3D> source, Point3D at, Point3D from, Component? fitting) =>
        new(run, atStart, source, at.X - from.X, at.Y - from.Y, at.Z - from.Z, fitting, fitting?.Across ?? default);

    private static double Distance(Point3D a, Point3D b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));

    private static bool Upright(Element run) => run switch
    {
        Pipe pipe => pipe.Upright,
        Duct duct => duct.Upright,
        ElectricalRun electrical => electrical.Upright,
        _ => false
    };

    private static (Point3D Start, Point3D End) EndsOf(BimDocument document, Element run) => run switch
    {
        Pipe pipe => pipe.Ends(document),
        Duct duct => duct.Ends(document),
        ElectricalRun electrical => electrical.Ends(document),
        _ => default
    };

    private static void Set(BimDocument document, Element run, bool atStart, Point3D at)
    {
        var level = document.FindLevel(run.LevelId)?.Elevation ?? 0;
        var plan = new Point2D(at.X, at.Y);
        switch (run)
        {
            case Pipe pipe when atStart:
                (pipe.Start, pipe.StartOffset) = (plan, at.Z - level);
                break;
            case Pipe pipe:
                (pipe.End, pipe.EndOffset) = (plan, at.Z - level);
                break;
            case Duct duct when atStart:
                (duct.Start, duct.StartOffset) = (plan, at.Z - level);
                break;
            case Duct duct:
                (duct.End, duct.EndOffset) = (plan, at.Z - level);
                break;
            case ElectricalRun electrical when atStart:
                (electrical.Start, electrical.StartOffset) = (plan, at.Z - level);
                break;
            case ElectricalRun electrical:
                (electrical.End, electrical.EndOffset) = (plan, at.Z - level);
                break;
        }
    }
}

/// <summary>
/// A move made already - a drag, its pieces then set against a wall - with the pipes and ducts that met them following, both when it is
/// done again and when it is undone: whatever its steps did, the runs end where the fittings end.
/// </summary>
public sealed class FollowingRunsCommand : IUndoableCommand
{
    private readonly IUndoableCommand _moved;
    private readonly RunsFollowing _runs;

    public FollowingRunsCommand(IUndoableCommand moved, RunsFollowing runs) => (_moved, _runs) = (moved, runs);

    public string Name => _moved.Name;

    public void Redo()
    {
        _moved.Redo();
        _runs.Follow();
    }

    public void Undo()
    {
        _moved.Undo();
        _runs.Follow();
    }
}
