using System.Windows.Media;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.UI.Controls;

/// <summary>
/// Cable trays, conduits and busways drawn on the plan (rounds 186, 245), as a run of ducts is: a click where it starts, then each point it runs to; Esc or a double-click
/// stops it.
/// <para>
/// A tray goes from anywhere, or from another's end or a point along one, level at its offset, its underside so high over the storey, and joins another where it ends on one.
/// A conduit rises from the socket, switch, light or board it starts at to its offset, goes along, and drops to the one it ends at, beside any that rise or drop there already;
/// it may start or end at another conduit, or at a cable tray's side. A busway rises from the board that feeds it; a board clicked on its way is tapped off it.
/// </para>
/// <para>
/// Joined part of the way along another, that is cut in two there, for a tee or a box. A tray or conduit carries the circuits of what it is joined to: where it joins two, those
/// both have.
/// </para>
/// </summary>
public partial class PlanView
{
    /// <summary>The cable tray type new trays are drawn in.</summary>
    public Guid ActiveCableTrayTypeId { get; set; }

    /// <summary>The size new trays are drawn at, mm - or 0 for the type's nearest to 300 wide.</summary>
    public double NewCableTrayWidth { get; set; }

    public double NewCableTrayHeight { get; set; }

    /// <summary>How high above the level a tray's underside goes, mm.</summary>
    public double NewCableTrayOffset { get; set; } = 2700;

    /// <summary>The conduit type new conduits are drawn in.</summary>
    public Guid ActiveConduitTypeId { get; set; }

    /// <summary>The outside diameter new conduits are drawn at, mm - or 0 for the conduit's a run goes on from, or the size nearest 20.</summary>
    public double NewConduitDiameter { get; set; }

    /// <summary>How high above the level a conduit goes along, to its centre, mm: where the circuits' cables are reckoned to run.</summary>
    public double NewConduitOffset { get; set; } = Circuits.RunHeight;

    /// <summary>The busway type new busways are drawn in.</summary>
    public Guid ActiveBuswayTypeId { get; set; }

    /// <summary>The rating new busways are drawn at, A - or 0 for the busway's a run goes on from, or 160 A, 225 in the US.</summary>
    public double NewBuswayRating { get; set; }

    /// <summary>How high above the level a busway's underside goes, mm.</summary>
    public double NewBuswayOffset { get; set; } = 2600;

    /// <summary>What a busway is rated with no rating picked.</summary>
    public static BuswaySize UsualRating(BuswayType type) => BuswaySizes.Nearest(type, type.American ? 225 : 160);

    private Point3D? _trayFrom;
    private Point2D? _trayHover;

    // The run being drawn: what it rises from, how high it goes along, its size, the circuits it carries so far - and how surely, a fitting's over a tray's - and its lengths.
    private Component? _runFitting;
    private CableTray? _runTray;
    private double _runHeight;
    private double _runSize;
    private List<Guid> _runCircuits = new();
    private int _runSure;
    private bool _runAny;
    private readonly List<CableCarrier> _runMade = new();

    /// <summary>The end of a run of a kind within reach of a click, or - failing one - the point along one under it.</summary>
    private (Point3D At, T? Run, bool Along) RunAt<T>(Point2D raw, double height) where T : ElectricalRun
    {
        var reach = 12 / PixelsPerMm;
        static Point2D Plan(Point3D point) => new(point.X, point.Y);
        bool Here(Point3D point) => _trayFrom is { } from && Plan(point).DistanceTo(Plan(from)) <= 1;

        var runs = OnActiveLevel<T>().Select(run => (Run: run, Ends: run.Ends(Document!))).ToList();
        var end = runs.SelectMany(entry => new[] { (entry.Run, At: entry.Ends.Start), (entry.Run, At: entry.Ends.End) })
            .Where(entry => Plan(entry.At).DistanceTo(raw) <= reach && !Here(entry.At))
            .OrderBy(entry => Math.Round(Plan(entry.At).DistanceTo(raw))).ThenBy(entry => Math.Abs(entry.At.Z - height)).FirstOrDefault();
        if (end.Run is not null) return (end.At, end.Run, false);

        // Not the length just drawn, which the cursor is still over when it turns back on itself.
        var along = runs.Where(entry => !entry.Run.Upright && !Here(entry.Ends.Start) && !Here(entry.Ends.End))
            .Select(entry => (entry.Run, entry.Ends, On: Line2D.ClosestPointOnSegment(raw, entry.Run.Start, entry.Run.End)))
            .Where(entry => entry.On.DistanceTo(raw) <= Math.Max(reach / 2, entry.Run.Section(Document!).Width / 2))
            .OrderBy(entry => entry.On.DistanceTo(raw)).FirstOrDefault();
        if (along.Run is not { } found) return (Point3D.On(raw, height), null, false);

        // Within its width of an end it is the end, not a stub cut off it.
        var near = Math.Max(reach, found.Section(Document!).Width);
        if (along.On.DistanceTo(found.Start) <= near) return (along.Ends.Start, found, false);
        if (along.On.DistanceTo(found.End) <= near) return (along.Ends.End, found, false);
        var t = found.Start.DistanceTo(along.On) / found.Start.DistanceTo(found.End);
        return (Point3D.On(along.On, along.Ends.Start.Z + (along.Ends.End.Z - along.Ends.Start.Z) * t), found, true);
    }

    private void StartRun(Point3D from, double height, Component? fitting = null, CableTray? tray = null)
    {
        (_trayFrom, _runHeight, _runFitting, _runTray) = (from, height, fitting, tray);
        _runMade.Clear();
        (_runCircuits, _runSure, _runAny) = (new List<Guid>(), 0, false);
    }

    private static Point2D PlanOf(Point3D point) => new(point.X, point.Y);

    private static Point3D Shifted(Point3D point, Vector2D aside) => new(point.X + aside.X, point.Y + aside.Y, point.Z);

    private static bool Level(Point3D a, Point3D b) => Math.Abs(a.Z - b.Z) <= 1;

    private static double Apart(Point3D a, Point3D b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2) + Math.Pow(a.Z - b.Z, 2));

    private static string Article(string noun) => ("aeiou".Contains(char.ToLowerInvariant(noun[0])) ? "An " : "A ") + noun;

    /// <summary>The way a run goes to a point: up - or down - from what it starts at to its height, along, and to the height of what it ends at.</summary>
    private static List<Point3D> Way(Point3D from, double height, bool rises, Point3D to, bool joins)
    {
        var points = new List<Point3D> { from };
        if (rises && Math.Abs(from.Z - height) > 1) points.Add(new Point3D(from.X, from.Y, height));
        points.Add(new Point3D(to.X, to.Y, points[^1].Z));
        if (joins && !Level(to, points[^1])) points.Add(to);
        return points;
    }

    private static IEnumerable<(Point3D From, Point3D To)> Lengths(IReadOnlyList<Point3D> points) => points.Zip(points.Skip(1)).Where(pair => Apart(pair.First, pair.Second) >= 1);

    // ---- the circuits ----------------------------------------------------------------------------------------

    /// <summary>The circuits and alarm systems a fitting is on or feeds; and whether it feeds several, so that which of them a run takes is not said until its other end.</summary>
    private (IReadOnlyList<Guid> Circuits, bool Any) CircuitsAt(Component fitting)
    {
        var on = MepSystems.SystemsOf(Document!, fitting).Where(system => CableTrays.IsElectrical(system.Kind)).ToList();
        return (on.Select(system => system.Id).ToList(), on.Count(system => system.SourceId == fitting.Id) > 1);
    }

    /// <summary>The circuits a run carries once it is joined to something else: those both have; or else the surer's, a fitting's before a tray's or a conduit's; two fittings', both.</summary>
    private void Carry(IReadOnlyList<Guid> there, int sure, bool any)
    {
        if (there.Count == 0) return;
        var both = _runCircuits.Intersect(there).ToList();
        if (both.Count > 0) (_runCircuits, _runSure, _runAny) = (both, Math.Max(sure, _runSure), _runAny && any);
        else if (_runCircuits.Count == 0 || _runAny && !any || sure > _runSure) (_runCircuits, _runSure, _runAny) = (there.ToList(), sure, any);
        else if (sure == _runSure && !any) _runCircuits = _runCircuits.Concat(there).Distinct().ToList();
    }

    /// <summary>The circuits to put on what is drawn now: none while a board's could be any of several.</summary>
    private IReadOnlyList<Guid> Carried() => _runAny ? Array.Empty<Guid>() : _runCircuits;

    /// <summary>The lengths of this run drawn already that carry other circuits than it is found to.</summary>
    private void Recarry(List<IUndoableCommand> commands)
    {
        var now = Carried();
        var others = _runMade.Where(carrier => !carrier.Circuits.SequenceEqual(now)).ToList();
        if (others.Count > 0 && now.Count > 0) commands.Add(new SetCarriedCircuitsCommand(others, now));
    }

    private string CarriedSaid() =>
        Carried().Select(id => Document!.Find<MepSystem>(id)?.Name).OfType<string>().ToList() is { Count: > 0 } names
            ? $" It carries {(names.Count <= 4 ? string.Join(", ", names) : $"{names.Count} circuits")}."
            : string.Empty;

    // ---- cable trays -------------------------------------------------------------------------------------------

    /// <summary>A click with the Cable Tray tool: where a run starts, then each point it goes to, until it ends on another tray.</summary>
    public bool ClickCableTray(Point2D raw)
    {
        if (Document is null || Document.FindLevel(ActiveLevelId) is not { } level) return false;
        var type = Document.FindType<CableTrayType>(ActiveCableTrayTypeId) ?? Document.TypesOf<CableTrayType>().FirstOrDefault(each => Core.Documents.ProjectTemplates.Fits(Document, each));
        if (type is null) return false;

        var target = RunAt<CableTray>(raw, _trayFrom?.Z ?? level.Elevation + NewCableTrayOffset);
        var commands = new List<IUndoableCommand>();
        if (target is { Run: { } met, Along: true }) commands.Add(new SplitElectricalRunCommand(Document, met, new Point2D(target.At.X, target.At.Y)));

        if (_trayFrom is null)
        {
            StartRun(target.At, target.At.Z);
            if (target.Run is { } on) Carry(on.Circuits, 1, false);
            if (commands.Count > 0) Apply(new CompositeCommand("Split Cable Tray", commands));
            HintChanged?.Invoke(this, $"{Article(CableTrayType.Title(type.Kind).ToLowerInvariant())} from here: click where it runs to - its underside {Core.Units.FormatLength(target.At.Z - level.Elevation)} up - and end it on another tray, or Esc to stop.");
            InvalidateVisual();
            return true;
        }

        var from = _trayFrom.Value;
        var joined = target.Run;
        var to = joined is null ? target.At with { Z = from.Z } : target.At;
        if (Apart(from, to) < 1) return false;
        if (joined is not null) Carry(joined.Circuits, 1, false);

        var size = NewCableTrayWidth > 0 ? CableTraySizes.Nearest(type, NewCableTrayWidth, NewCableTrayHeight) : CableTraySizes.Nearest(type, 300, 50);
        var tray = new CableTray
        {
            TypeId = type.Id, LevelId = ActiveLevelId, Start = new Point2D(from.X, from.Y), End = new Point2D(to.X, to.Y),
            StartOffset = from.Z - level.Elevation, EndOffset = to.Z - level.Elevation, Width = size.Width, Height = size.Height
        };
        tray.Circuits.AddRange(Carried());
        Recarry(commands);
        commands.Add(new AddElementCommand(Document, tray, "Draw Cable Tray"));
        Apply(commands.Count == 1 ? commands[0] : new CompositeCommand("Draw Cable Tray", commands));
        _runMade.Add(tray);
        if (joined is not null)
        {
            _trayFrom = null;
            HintChanged?.Invoke(this, $"Cable tray joined, {Core.Units.Metres(tray.Length, "0.00")}.{CarriedSaid()} Click where the next run starts.");
        }
        else
        {
            _trayFrom = to;
            HintChanged?.Invoke(this, $"Cable tray {Core.Units.Metres(tray.Length, "0.00")}. Click where it goes next, or end it on another tray; Esc to stop.");
        }

        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
        return true;
    }

    // ---- conduits ------------------------------------------------------------------------------------------------

    private sealed record ConduitTarget(Point3D At, Component? Fitting, Conduit? Conduit, bool Along, CableTray? Tray);

    private ConduitTarget ConduitTargetAt(Point2D raw, double height)
    {
        // A fitting's cable connection, or the body of one no larger than a light or a board.
        var reach = 12 / PixelsPerMm;
        var fitting = OnActiveLevel<Component>().Where(each => _trayFrom is null || !ReferenceEquals(each, _runFitting))
            .SelectMany(each => Connectors.Placed(Document!, each).Where(placed => placed.Connector.Domain == ConnectorDomain.Electrical).Select(placed => (Fitting: each, placed.At)))
            .Select(entry => (entry.Fitting, entry.At, Distance: new Point2D(entry.At.X, entry.At.Y).DistanceTo(raw), Type: Document!.FindType<ComponentType>(entry.Fitting.TypeId)))
            .Where(entry => entry.Distance <= Math.Max(reach, Math.Min(150, Math.Min(entry.Type?.Width ?? 0, entry.Type?.Depth ?? 0))))
            .OrderBy(entry => entry.Distance).FirstOrDefault();
        if (fitting.Fitting is not null) return new ConduitTarget(fitting.At, fitting.Fitting, null, false, null);

        if (RunAt<Conduit>(raw, height) is { Run: { } conduit } met) return new ConduitTarget(met.At, null, conduit, met.Along, null);

        var tray = OnActiveLevel<CableTray>().Where(each => !each.Upright && !ReferenceEquals(each, _trayFrom is null ? null : _runTray))
            .Select(each => (Tray: each, On: Line2D.ClosestPointOnSegment(raw, each.Start, each.End), Half: each.Size(Document!).Width / 2))
            .Where(entry => entry.On.DistanceTo(raw) <= Math.Max(reach / 2, entry.Half)).OrderBy(entry => entry.On.DistanceTo(raw)).FirstOrDefault();
        return tray.Tray is { } under ? new ConduitTarget(SideOf(under, raw, raw), null, null, false, under) : new ConduitTarget(Point3D.On(raw, height), null, null, false, null);
    }

    /// <summary>Where a conduit leaves a tray, or comes to it: its side over a point along it, on the side another point is, half way up.</summary>
    private Point3D SideOf(CableTray tray, Point2D along, Point2D towards)
    {
        var (start, end) = tray.Ends(Document!);
        var size = tray.Size(Document!);
        var on = Line2D.ClosestPointOnSegment(along, tray.Start, tray.End);
        var t = tray.Start.DistanceTo(on) / Math.Max(1, tray.Start.DistanceTo(tray.End));
        var way = (tray.End - tray.Start).NormalisedOrDefault(Vector2D.UnitX);
        var across = way.PerpendicularLeft();
        var side = (towards - on).Dot(across) >= 0 ? 1 : -1;
        return Point3D.On(on + across * (side * size.Width / 2), start.Z + (end.Z - start.Z) * t + size.Height / 2);
    }

    /// <summary>A click with the Conduit tool: where a run starts, then each point it goes through, until it ends at a fitting, a conduit or a tray.</summary>
    public bool ClickConduit(Point2D raw)
    {
        if (Document is null || Document.FindLevel(ActiveLevelId) is not { } level) return false;
        var type = Document.FindType<ConduitType>(ActiveConduitTypeId) ?? Document.TypesOf<ConduitType>().FirstOrDefault(each => Core.Documents.ProjectTemplates.Fits(Document, each));
        if (type is null) return false;

        var target = ConduitTargetAt(raw, _trayFrom is null ? level.Elevation + NewConduitOffset : _runHeight);
        var commands = new List<IUndoableCommand>();
        var (there, any) = target.Fitting is { } at ? CircuitsAt(at) : ((target.Conduit as CableCarrier ?? target.Tray)?.Circuits ?? (IReadOnlyList<Guid>)Array.Empty<Guid>(), false);
        var sure = target.Fitting is not null ? 2 : 1;

        if (_trayFrom is null)
        {
            StartRun(target.At, target.Fitting is not null ? level.Elevation + NewConduitOffset : target.At.Z, target.Fitting, target.Tray);
            _runSize = (NewConduitDiameter > 0 ? ConduitSizes.Nearest(type, NewConduitDiameter) : ConduitSizes.Nearest(type, target.Conduit?.Size(Document).Outside ?? 20)).Outside;
            Carry(there, sure, any);
            if (target is { Conduit: { } on, Along: true }) Apply(new CompositeCommand("Split Conduit", new[] { new SplitElectricalRunCommand(Document, on, PlanOf(target.At)) }));
            HintChanged?.Invoke(this, $"A {ConduitSizes.Nearest(type, _runSize).Name} conduit from here: click where it goes - it runs {Core.Units.FormatLength(_runHeight - level.Elevation)} up - and end it on a fitting, a conduit or a cable tray. Esc to stop.");
            InvalidateVisual();
            return true;
        }

        // Off the side of the tray it goes from.
        var joins = target.Fitting is not null || target.Conduit is not null || target.Tray is not null;
        var to = target.At;
        var from = _trayFrom.Value;
        if (_runTray is { } off) from = SideOf(off, PlanOf(from), PlanOf(to));

        // Beside the conduits standing already at the fitting it rises from or drops to, and its other end as far aside with it, so that the length between them is as square as it was clicked.
        var rises = _runFitting is not null && _runMade.Count == 0;
        Vector2D Aside(Point3D place, Point3D connection)
        {
            var (moved, way) = (PlanOf(place) - PlanOf(connection), (PlanOf(target.At) - PlanOf(_trayFrom!.Value)).NormalisedOrDefault(Vector2D.UnitX));
            return moved - way * moved.Dot(way);
        }

        if (rises) from = ConduitRuns.PlaceAt(Document, _runFitting!, _trayFrom.Value, _runHeight, _runSize, PlanOf(to));
        var aside = rises ? Aside(from, _trayFrom.Value) : default;
        if (target.Fitting is { } last)
        {
            to = ConduitRuns.PlaceAt(Document, last, target.At, _runHeight, _runSize, PlanOf(from), aside);
            var across = Aside(to, target.At);
            if (aside.Length < 0.1 && across.Length > 0.1)
            {
                if (rises) from = ConduitRuns.PlaceAt(Document, _runFitting!, _trayFrom.Value, _runHeight, _runSize, PlanOf(to), across);

                // The corner it turns at taken along the length that comes to it.
                else if (_runMade.LastOrDefault() is { Upright: false } before && Math.Abs((before.End - before.Start).NormalisedOrDefault(Vector2D.UnitX).Cross(across)) < 1
                    && before.Start.DistanceTo(before.End + across) > ConduitRuns.Reach)
                {
                    commands.Add(new StretchElectricalRunCommand(before, before.End + across));
                    from = Shifted(from, across);
                }
            }
        }
        else if (target.Tray is { } onto) to = SideOf(onto, raw + aside, PlanOf(from));
        else if (target is { Conduit: { } met, Along: true })
        {
            var way = (met.End - met.Start).NormalisedOrDefault(Vector2D.UnitX);
            var cut = PlanOf(to) + way * aside.Dot(way);
            if (cut.DistanceTo(met.Start) < ConduitRuns.Reach || cut.DistanceTo(met.End) < ConduitRuns.Reach) cut = PlanOf(to);
            var split = new SplitElectricalRunCommand(Document, met, cut);
            commands.Add(split);
            to = split.At;
        }
        else if (!joins) to = Shifted(to, aside);

        var lengths = Lengths(Way(from, _runHeight, rises, to, joins)).ToList();
        if (lengths.Count == 0) return false;

        if (joins) Carry(there, sure, any);
        var made = lengths.Select(each =>
        {
            var conduit = new Conduit
            {
                TypeId = type.Id, LevelId = ActiveLevelId, Start = new Point2D(each.From.X, each.From.Y), End = new Point2D(each.To.X, each.To.Y),
                StartOffset = each.From.Z - level.Elevation, EndOffset = each.To.Z - level.Elevation, Diameter = _runSize
            };
            conduit.Circuits.AddRange(Carried());
            return conduit;
        }).ToList();
        Recarry(commands);
        commands.AddRange(made.Select(conduit => (IUndoableCommand)new AddElementCommand(Document, conduit, "Draw Conduit")));
        Apply(new CompositeCommand("Draw Conduit", commands));
        _runMade.AddRange(made);
        var length = Core.Units.Metres(made.Sum(conduit => conduit.Length), "0.00");
        if (joins)
        {
            _trayFrom = null;
            HintChanged?.Invoke(this, $"Conduit joined, {length}.{CarriedSaid()} Click where the next run starts.");
        }
        else
        {
            _trayFrom = lengths[^1].To;
            _runTray = null;
            HintChanged?.Invoke(this, $"Conduit {length}. Click where it goes next, or end it on a fitting, a conduit or a tray; Esc to stop.");
        }

        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
        return true;
    }

    // ---- busways -------------------------------------------------------------------------------------------------

    /// <summary>The board under a click, or within reach of one.</summary>
    private Component? BoardAt(Point2D raw) =>
        Busways.BoardsOf(Document!).Where(board => board.LevelId == ActiveLevelId)
            .Select(board => (Board: board, Distance: board.Location.DistanceTo(raw), Reach: Math.Max(12 / PixelsPerMm, ReferenceEquals(ComponentAt(raw), board) ? double.MaxValue : 0)))
            .Where(entry => entry.Distance <= entry.Reach).OrderBy(entry => entry.Distance).FirstOrDefault().Board;

    /// <summary>A click with the Busway tool: the board it is fed from, or where it starts, then each point it goes through; a board on its way is tapped off it.</summary>
    public bool ClickBusway(Point2D raw)
    {
        if (Document is null || Document.FindLevel(ActiveLevelId) is not { } level) return false;
        var type = Document.FindType<BuswayType>(ActiveBuswayTypeId) ?? Document.TypesOf<BuswayType>().FirstOrDefault(each => Core.Documents.ProjectTemplates.Fits(Document, each));
        if (type is null) return false;

        var board = BoardAt(raw);
        var target = board is null ? RunAt<Busway>(raw, _trayFrom is null ? level.Elevation + NewBuswayOffset : _runHeight) : (At: default, Run: null, Along: false);
        var commands = new List<IUndoableCommand>();
        if (target is { Run: { } met, Along: true }) commands.Add(new SplitElectricalRunCommand(Document, met, new Point2D(target.At.X, target.At.Y)));

        if (_trayFrom is null)
        {
            if (board is not null) StartRun(Busways.TopOf(Document, board), level.Elevation + NewBuswayOffset, board);
            else StartRun(target.At, target.At.Z);
            _runSize = (NewBuswayRating > 0 ? BuswaySizes.Nearest(type, NewBuswayRating) : target.Run is { } on ? BuswaySizes.Nearest(type, on.Rating) : UsualRating(type)).Rating;
            if (commands.Count > 0) Apply(new CompositeCommand("Split Busway", commands));
            HintChanged?.Invoke(this, $"A {_runSize:0} A busway {(board is null ? "from here" : $"fed from {Busways.NameOf(Document, board)}")}: click where it goes - its underside {Core.Units.FormatLength(_runHeight - level.Elevation)} up - and any board to tap off it. Esc to stop.");
            InvalidateVisual();
            return true;
        }

        if (board is not null && ReferenceEquals(board, _runFitting))
        {
            HintChanged?.Invoke(this, $"{Busways.NameOf(Document, board)} feeds this busway: click where it runs to.");
            return false;
        }

        var joins = target.Run is not null;
        var to = board is not null ? Point3D.On(raw, _runHeight) : target.At;
        var lengths = Lengths(Way(_trayFrom.Value, _runHeight, _runFitting is not null && Level(_trayFrom.Value, Busways.TopOf(Document, _runFitting)), to, joins)).ToList();
        if (lengths.Count == 0) return false;

        var made = lengths.Select(each => new Busway
        {
            TypeId = type.Id, LevelId = ActiveLevelId, Start = new Point2D(each.From.X, each.From.Y), End = new Point2D(each.To.X, each.To.Y),
            StartOffset = each.From.Z - level.Elevation, EndOffset = each.To.Z - level.Elevation, Rating = _runSize, SourceId = _runFitting?.Id
        }).ToList();
        commands.AddRange(made.Select(busway => (IUndoableCommand)new AddElementCommand(Document, busway, "Draw Busway")));
        if (board is not null) commands.Add(Busways.Tap(Document, made[^1], board, true));
        Apply(new CompositeCommand("Draw Busway", commands));
        var length = Core.Units.Metres(made.Sum(busway => busway.Length), "0.00");
        if (joins)
        {
            _trayFrom = null;
            HintChanged?.Invoke(this, $"Busway joined, {length}. Click where the next run starts.");
        }
        else
        {
            _trayFrom = lengths[^1].To;
            HintChanged?.Invoke(this, $"Busway {length}{(board is null ? string.Empty : $", {Busways.NameOf(Document, board)} tapped off it")}. Click where it goes next, or Esc to stop - then, with it selected, Edit System to click the boards it feeds.");
        }

        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
        return true;
    }

    // ---- all three -------------------------------------------------------------------------------------------------

    private bool CancelCableTray()
    {
        if (_trayFrom is null) return false;
        _trayFrom = null;
        (_runFitting, _runTray) = (null, null);
        _runMade.Clear();
        InvalidateVisual();
        return true;
    }

    private void CableTrayHover(Point2D at)
    {
        _trayHover = at;
        InvalidateVisual();
    }

    /// <summary>The length the next click would draw, from where the run is to the cursor.</summary>
    private void DrawCableTrayPreview(DrawingContext dc)
    {
        if (ActiveTool is not (PlanTool.CableTray or PlanTool.Conduit or PlanTool.Busway) || _trayFrom is not { } from || _trayHover is not { } hover) return;
        var width = ActiveTool switch
        {
            PlanTool.Conduit => _runSize,
            PlanTool.Busway => Document?.FindType<BuswayType>(ActiveBuswayTypeId) is { } type ? BuswaySizes.Nearest(type, _runSize).Width : 54,
            _ => NewCableTrayWidth > 0 ? NewCableTrayWidth : 300
        };
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(0x80, 0xC0, 0x84, 0x30)), Math.Max(2, width * PixelsPerMm)) { DashStyle = DashStyles.Dash };
        dc.DrawLine(pen, ModelToScreen(new Point2D(from.X, from.Y)), ModelToScreen(hover));
    }

    /// <summary>The conduits, busways and cable trays on this level under a point, the narrowest first.</summary>
    private IEnumerable<ElectricalRun> ElectricalRunsAt(Point2D model) =>
        OnActiveLevel<Conduit>().Cast<ElectricalRun>().Concat(OnActiveLevel<Busway>()).Concat(OnActiveLevel<CableTray>()).Where(run =>
        {
            var half = run.Section(Document!).Width / 2;
            return run.Upright ? run.Start.DistanceTo(model) <= half + 5 / PixelsPerMm : Line2D.DistanceFromSegment(model, run.Start, run.End) <= Math.Max(half, 5 / PixelsPerMm);
        });
}
