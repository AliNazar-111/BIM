using System.Windows.Media;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.UI.Controls;

/// <summary>
/// Trusses on the plan (round 237): click where one bears at one end and where it bears at the other - on a column, a beam or a wall - and it
/// goes in on this level, its bearing chord's underside there, raised by the offset on the option bar, or hung from it by its top chord.
/// </summary>
public partial class PlanView
{
    /// <summary>The truss type the Truss tool puts in; none for the first there is.</summary>
    public Guid ActiveTrussTypeId { get; set; }

    /// <summary>How far above this level a truss's bearing chord's underside is - or, hung, its top chord's top - mm.</summary>
    public double ActiveTrussOffset { get; set; }

    /// <summary>Which chord a truss put in bears on: its bottom, standing on what holds it, or its top, hung from it.</summary>
    public TrussBearing ActiveTrussBearing { get; set; } = TrussBearing.Bottom;

    private Point2D? _trussStart;
    private Point2D? _trussHover;

    private void TrussHover(Point2D at)
    {
        _trussHover = at;
        InvalidateVisual();
    }

    private TrussType? ActiveTrussType() =>
        Document?.FindType<TrussType>(ActiveTrussTypeId) ?? Document?.TypesOf<TrussType>().FirstOrDefault();

    /// <summary>
    /// A click with the Truss tool: where it bears at one end, then at the other - and the truss goes in. Public so it can be driven from tests.
    /// </summary>
    public bool ClickTruss(Point2D at)
    {
        if (Document is null || Document.FindLevel(ActiveLevelId) is not { } level || ActiveTrussType() is not { } type) return false;

        if (_trussStart is not { } start)
        {
            _trussStart = at;
            HintChanged?.Invoke(this, "Now click where it bears at its other end. Esc to stop.");
            InvalidateVisual();
            return true;
        }

        if ((at - start).Length < 500) return false;

        var truss = new Truss
        {
            LevelId = level.Id, TypeId = type.Id, Start = start, End = at, Offset = ActiveTrussOffset,
            Bearing = type.IsPitched ? TrussBearing.Bottom : ActiveTrussBearing
        };
        Apply(new AddElementCommand(Document, truss, "Truss"));
        _trussStart = null;

        HintChanged?.Invoke(this, $"Truss in: {type.Name}, a span of {Core.Units.Metres(truss.Length, "0.00")}, {Trusses.PanelsOf(type)} panels, "
                                  + $"{Core.Units.Metres(Trusses.OverallHeight(Document, truss), "0.00")} high overall, {Trusses.Mass(Document, truss):0} kg. Click the next one's first end; Esc to stop.");
        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
        return true;
    }

    /// <summary>Esc with a truss begun: its first end forgotten.</summary>
    private bool CancelTruss()
    {
        if (_trussStart is null) return false;
        _trussStart = null;
        InvalidateVisual();
        return true;
    }

    /// <summary>The truss the next click would put in, from its first end to the cursor: the band of its chords, its line and its panel points.</summary>
    private void DrawTrussPreview(DrawingContext dc)
    {
        if (ActiveTool != PlanTool.Truss || Document is null || _trussStart is not { } start || _trussHover is not { } hover || (hover - start).Length < 1) return;

        var type = ActiveTrussType();
        var half = type is null ? 75 : Math.Max(Trusses.MemberType(Document, type, TrussRole.TopChord).Width, Trusses.MemberType(Document, type, TrussRole.BottomChord).Width) / 2;
        var way = (hover - start).NormalisedOrDefault(Vector2D.UnitX);
        var across = way.PerpendicularLeft() * half;
        dc.DrawGeometry(null, SketchPreviewPen, Outline(new[] { start - across, hover - across, hover + across, start + across }));
        dc.DrawLine(SketchPreviewPen, ModelToScreen(start), ModelToScreen(hover));
        if (type is null) return;
        var span = (hover - start).Length;
        foreach (var s in Trusses.Layout(type.Layout, Trusses.PanelsOf(type), span, Trusses.Rise(type, span))
                     .Where(bar => bar.Role == TrussRole.Web).SelectMany(bar => new[] { bar.S0, bar.S1 }).Distinct())
            dc.DrawLine(SketchPreviewPen, ModelToScreen(start + way * s - across * 1.5), ModelToScreen(start + way * s + across * 1.5));
    }

    /// <summary>The trusses on this plan's level under a point: within the band of their chords, or a few pixels of their line.</summary>
    private IEnumerable<Truss> TrussesAt(Point2D model)
    {
        if (Document is null) yield break;

        foreach (var truss in OnActiveLevel<Truss>())
        {
            var type = Trusses.TypeOf(Document, truss);
            var reach = Math.Max(Math.Max(Trusses.MemberType(Document, type, TrussRole.TopChord).Width, Trusses.MemberType(Document, type, TrussRole.BottomChord).Width) / 2, 5 / PixelsPerMm);
            if (Line2D.DistanceFromSegment(model, truss.Start, truss.End) <= reach) yield return truss;
        }
    }
}
