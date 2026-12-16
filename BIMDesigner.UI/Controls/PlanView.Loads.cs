using System.Windows.Media;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.UI.Controls;

/// <summary>
/// Loads placed on the structure (round 236): Point Load, a click where it is; Line Load, a click at each end; Area Load, a click at each corner and the
/// first again to close it. Each in the nature, value and direction on the option bar, at this level raised by its offset; the hint says what it lands on.
/// </summary>
public partial class PlanView
{
    /// <summary>The nature the load tools put loads in as.</summary>
    public LoadNature ActiveLoadNature { get; set; } = LoadNature.Imposed;

    /// <summary>The value each load tool puts: kN at a point, kN/m along a line, kN/m² over an area.</summary>
    public double ActivePointLoad { get; set; } = 10;

    public double ActiveLineLoad { get; set; } = 5;

    public double ActiveAreaLoad { get; set; } = 2.5;

    /// <summary>The way the loads push: down unless set otherwise.</summary>
    public Direction3D ActiveLoadWay { get; set; } = new(0, 0, -1);

    /// <summary>How far over this level the loads are put, mm.</summary>
    public double ActiveLoadOffset { get; set; }

    /// <summary>What the loads are: "water tank".</summary>
    public string ActiveLoadDescription { get; set; } = string.Empty;

    private Point2D? _lineLoadStart;
    private Point2D? _lineLoadHover;

    private void LineLoadHover(Point2D at)
    {
        _lineLoadHover = at;
        InvalidateVisual();
    }

    /// <summary>A click with the Point Load tool: a load where it is. Public so it can be driven from tests.</summary>
    public bool ClickPointLoad(Point2D at) => PutLoad(PlacedLoadKind.Point, new List<Point2D> { at }, ActivePointLoad);

    /// <summary>A click with the Line Load tool: where it starts, then where it ends. Public so it can be driven from tests.</summary>
    public bool ClickLineLoad(Point2D at)
    {
        if (Document is null || Document.FindLevel(ActiveLevelId) is null) return false;
        if (_lineLoadStart is not { } start)
        {
            _lineLoadStart = at;
            HintChanged?.Invoke(this, "Now click where it ends. Esc to stop.");
            InvalidateVisual();
            return true;
        }

        if ((at - start).Length < 10) return false;
        _lineLoadStart = null;
        return PutLoad(PlacedLoadKind.Line, new List<Point2D> { start, at }, ActiveLineLoad);
    }

    /// <summary>The outline the Area Load tool closed, made a load over it.</summary>
    private bool MakeAreaLoad(IReadOnlyList<Point2D> outline) => PutLoad(PlacedLoadKind.Area, outline.ToList(), ActiveAreaLoad);

    private bool PutLoad(PlacedLoadKind kind, List<Point2D> points, double value)
    {
        if (Document is null || Document.FindLevel(ActiveLevelId) is null) return false;
        var load = new PlacedLoad
        {
            LevelId = ActiveLevelId, Kind = kind, Points = points, Offset = ActiveLoadOffset, Nature = ActiveLoadNature, Value = Math.Max(1e-3, value), Way = ActiveLoadWay,
            Description = ActiveLoadDescription.Trim()
        };
        Apply(new AddElementCommand(Document, load, PlacedLoads.KindSaid(kind)));

        // What it lands on: the loading worked out with it.
        var said = string.Empty;
        try
        {
            var loading = StructuralLoading.Of(Document, AnalyticalModel.Of(Document));
            var on = loading.On(load);
            said = loading.Problems.FirstOrDefault(problem => problem.Elements.Contains(load)) is { } problem ? $" {problem.Said}"
                : on.Count > 0 ? $" On {string.Join(", ", on)}." : " On the ground.";
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            // Where the model cannot be worked out, the load is in all the same: Loads says why.
        }

        var us = Document.ProjectInformation.ClearanceStandard.IsUs();
        HintChanged?.Invoke(this, $"{PlacedLoads.KindSaid(kind)} in: {Core.Units.Kilonewtons(load.Total, "0.##")} {PlacedLoads.NatureSaid(load.Nature, us).ToLowerInvariant()} ({PlacedLoads.CaseName(load.Nature, us)}), {PlacedLoads.WaySaid(load.Way).ToLowerInvariant()}.{said} Place the next; Esc to stop.");
        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
        return true;
    }

    /// <summary>Esc with a line load begun: its start forgotten.</summary>
    private bool CancelLineLoad()
    {
        if (_lineLoadStart is null) return false;
        _lineLoadStart = null;
        InvalidateVisual();
        return true;
    }

    /// <summary>The line load the next click would put in.</summary>
    private void DrawLineLoadPreview(DrawingContext dc)
    {
        if (ActiveTool != PlanTool.LineLoad || _lineLoadStart is not { } start || _lineLoadHover is not { } hover || (hover - start).Length < 1) return;
        dc.DrawLine(SketchPreviewPen, ModelToScreen(start), ModelToScreen(hover));
    }

    /// <summary>The placed loads at a point of this plan: on one at a point, along one on a line, on or in one over an area.</summary>
    private IEnumerable<PlacedLoad> PlacedLoadsAt(Point2D model)
    {
        var reach = 6 / PixelsPerMm;
        foreach (var load in OnActiveLevel<PlacedLoad>().Where(load => load.IsWhole))
        {
            var near = load.Kind switch
            {
                PlacedLoadKind.Point => load.Points[0].DistanceTo(model) <= 2 * reach,
                PlacedLoadKind.Line => Line2D.DistanceFromSegment(model, load.Points[0], load.Points[1]) <= reach,
                _ => Polygon2D.Contains(load.Points, model)
                     || Enumerable.Range(0, load.Points.Count).Any(i => Line2D.DistanceFromSegment(model, load.Points[i], load.Points[(i + 1) % load.Points.Count]) <= reach)
            };
            if (near) yield return load;
        }
    }
}
