using System.Windows;
using System.Windows.Media;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.UI.Rendering;

/// <summary>
/// What the voids of the components fixed to a wall, floor or ceiling cut out of it, as a plan sees
/// it (round 231): a wall is drawn where the plan cuts it with nothing of it inside a void's outline
/// at that height - a cabinet's recess, a duct's hole - and the outline drawn where it meets the wall;
/// a floor seen from above, or a ceiling seen from below, has a hole a void cuts right through it
/// left open, and one that goes only part way in shown by its outline.
/// </summary>
public sealed partial class PlanRenderer
{
    /// <summary>A wall where this plan cuts it, less what the voids cut out of it at that height.</summary>
    private void DrawCutWall(DrawingContext dc, Wall wall)
    {
        if (Document is null || HostCuts.Of(Document, wall.Id).Count == 0 || Document.GetWallType(wall) is not { } type)
        {
            DrawWall(dc, wall);
            return;
        }

        var half = type.Width / 2;
        var at = wall.GetBaseElevation(Document) + CutHeightOf(wall);
        DrawCut(dc, wall, at, WallJoins.GetBandOutline(Document, wall, type, half, -half), _ => true, d => DrawWall(d, wall));
    }

    /// <summary>
    /// A floor seen from above - or a ceiling from below, on a reflected ceiling plan - just inside its
    /// face, a hole cut right through it left open and one cut part way in shown by its outline.
    /// </summary>
    private void DrawCutSlab(DrawingContext dc, Slab slab, bool fromBelow, Action<DrawingContext> draw)
    {
        if (Document is null || slab is Roof || HostCuts.Of(Document, slab.Id).Count == 0)
        {
            draw(dc);
            return;
        }

        var (top, bottom) = (slab.GetTopElevation(Document), slab.GetBottomElevation(Document));
        var at = fromBelow ? bottom + Math.Min(1, (top - bottom) / 2) : top - Math.Min(1, (top - bottom) / 2);
        bool Through(HostCut cut) => cut.Solid.Bounds is { } bounds && bounds.Min.Z <= bottom + 1e-3 && bounds.Max.Z >= top - 1e-3;
        DrawCut(dc, slab, at, slab.Boundary, Through, draw);
    }

    /// <summary>
    /// Draws a host with what the voids fixed to it cut away at a height: nothing of it drawn inside
    /// those that clear it, and every void's outline where it meets the host, kept to the host's own.
    /// </summary>
    private void DrawCut(DrawingContext dc, Element host, double elevation, IReadOnlyList<Point2D> within, Func<HostCut, bool> clears, Action<DrawingContext> draw)
    {
        var cut = HostCuts.Of(Document!, host.Id)
            .Select(each => (Clears: clears(each), Loops: HostCuts.At(each.Solid, elevation)))
            .Where(entry => entry.Loops.Count > 0)
            .ToList();
        if (cut.Count == 0)
        {
            draw(dc);
            return;
        }

        var cleared = cut.Where(entry => entry.Clears).SelectMany(entry => entry.Loops).ToList();
        if (cleared.Count > 0)
        {
            dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(-1e7, -1e7, 2e7, 2e7)), Joined(cleared)));
            draw(dc);
            dc.Pop();
        }
        else
        {
            draw(dc);
        }

        if (within.Count < 3) return;
        dc.PushClip(BuildOutline(within));
        dc.DrawGeometry(null, IsSelected(host) ? _selectedPen : _wallOutlinePen, Joined(cut.SelectMany(entry => entry.Loops).ToList()));
        dc.Pop();
    }

    /// <summary>Outlines made one shape, each round what its void cuts away: where two overlap, both cut.</summary>
    private StreamGeometry Joined(IReadOnlyList<IReadOnlyList<Point2D>> loops)
    {
        var geometry = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var ctx = geometry.Open())
        {
            foreach (var loop in loops.Where(loop => loop.Count >= 3))
            {
                ctx.BeginFigure(ModelToScreen(loop[0]), isFilled: true, isClosed: true);
                ctx.PolyLineTo(loop.Skip(1).Select(ModelToScreen).ToArray(), isStroked: true, isSmoothJoin: false);
            }
        }

        geometry.Freeze();
        return geometry;
    }
}
