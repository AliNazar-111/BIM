using System.Windows.Media;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.UI.Controls;

/// <summary>
/// Braces on the plan (round 234): click where one starts, at its foot, and where it ends, at its top - it runs up from this level to the one over it, or the
/// one the option bar names - and crossed, two braces at once, one each way, an X across the bay.
/// </summary>
public partial class PlanView
{
    /// <summary>The beam type the Brace tool puts in - a hollow section - none for the first there is.</summary>
    public Guid ActiveBraceTypeId { get; set; }

    /// <summary>The level a brace's top is measured from; none for the level over this one.</summary>
    public Guid ActiveBraceTopLevelId { get; set; }

    /// <summary>How far above this level a brace's foot is, and above its top level its top, mm: 0 for each at its level, where the beams and columns meet.</summary>
    public double ActiveBraceBaseOffset { get; set; }

    public double ActiveBraceTopOffset { get; set; }

    /// <summary>Whether each pair of clicks puts in two braces crossed - an X - not one.</summary>
    public bool ActiveBraceCrossed { get; set; }

    private Point2D? _braceStart;
    private Point2D? _braceHover;

    private void BraceHover(Point2D at)
    {
        _braceHover = at;
        InvalidateVisual();
    }

    /// <summary>The level a brace put in from this one runs up to: the one the option bar names, if it is above this one, or the next one up.</summary>
    public Level? BraceTopLevel()
    {
        if (Document?.FindLevel(ActiveLevelId) is not { } level) return null;
        if (Document.FindLevel(ActiveBraceTopLevelId) is { } chosen && chosen.Elevation > level.Elevation) return chosen;
        return Levels.Above(Document, ActiveLevelId);
    }

    /// <summary>
    /// A click with the Brace tool: where a brace's foot is, then where its top is - and the brace goes in, or two crossed. Public so it can be driven from tests.
    /// </summary>
    public bool ClickBrace(Point2D at)
    {
        if (Document is null || Document.FindLevel(ActiveLevelId) is not { } level) return false;

        if (_braceStart is not { } start)
        {
            _braceStart = at;
            HintChanged?.Invoke(this, ActiveBraceCrossed ? "Now click the bay's other side: two braces go in, crossed. Esc to stop." : "Now click where it reaches its top. Esc to stop.");
            InvalidateVisual();
            return true;
        }

        if ((at - start).Length < 100) return false;

        var top = BraceTopLevel();
        var type = Document.FindType<BeamType>(ActiveBraceTypeId) ?? Document.TypesOf<BeamType>().FirstOrDefault(each => each.IsHollow) ?? Document.TypesOf<BeamType>().FirstOrDefault();
        Beam Brace(Point2D foot, Point2D head) => new()
        {
            LevelId = level.Id, TypeId = type?.Id ?? Guid.Empty, Start = foot, End = head, Usage = BeamUsage.Brace, Justification = BeamJustification.Centre,
            StartOffset = ActiveBraceBaseOffset,
            EndLevelId = top?.Id ?? Guid.Empty,
            // With no level over this one, up a storey's usual height.
            EndOffset = top is null ? ActiveBraceBaseOffset + 3000 : ActiveBraceTopOffset
        };

        var braces = ActiveBraceCrossed ? new[] { Brace(start, at), Brace(at, start) } : new[] { Brace(start, at) };
        Apply(braces.Length == 1 ? new AddElementCommand(Document, braces[0], "Brace") : new AddElementsCommand(Document, braces, "Crossed braces"));
        _braceStart = null;

        var first = braces[0];
        var said = Beams.Verdict(Document, first);
        HintChanged?.Invoke(this, $"{(braces.Length == 1 ? "Brace" : "Two braces, crossed,")} in: {Beams.TypeOf(Document, first).Name}, {Core.Units.Metres(Beams.TrueLength(Document, first), "0.00")} long, slenderness {Beams.Slenderness(Document, first):0}. {(said == "Clear" ? "" : said + " ")}Click the next one's foot; Esc to stop.");
        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
        return true;
    }

    /// <summary>Esc with a brace begun: its foot forgotten.</summary>
    private bool CancelBrace()
    {
        if (_braceStart is null) return false;
        _braceStart = null;
        InvalidateVisual();
        return true;
    }

    /// <summary>The brace - or the two crossed - the next click would put in, from its foot to the cursor.</summary>
    private void DrawBracePreview(DrawingContext dc)
    {
        if (ActiveTool != PlanTool.Brace || Document is null || _braceStart is not { } start || _braceHover is not { } hover || (hover - start).Length < 1) return;

        var type = Document.FindType<BeamType>(ActiveBraceTypeId) ?? Document.TypesOf<BeamType>().FirstOrDefault(each => each.IsHollow);
        var half = (type?.Width ?? 100) / 2;
        var across = (hover - start).NormalisedOrDefault(Vector2D.UnitX).PerpendicularLeft() * half;
        dc.DrawGeometry(null, SketchPreviewPen, Outline(new[] { start - across, hover - across, hover + across, start + across }));
        dc.DrawLine(SketchPreviewPen, ModelToScreen(start), ModelToScreen(hover));
    }
}
