using System.Windows;
using System.Windows.Media;
using BIMDesigner.Core.Annotation;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.UI.Rendering;

/// <summary>
/// Detail lines and filled regions as the view draws them: each line at its weight on the paper -
/// thin, medium or wide, or a style of the project's own - dashed or chained as its style asks, in
/// the style's colour where it has one; each region solid, or hatched with
/// lines kept the same distance apart on the paper whatever the view's scale, cut to its outline
/// so it prints, plots and goes to a DWG the same; and its edge, where it has one. In the ink the
/// building is drawn in.
/// </summary>
public sealed partial class PlanRenderer
{
    /// <summary>Whether a drafting view is being drawn, not a storey's plan: no gridlines, nothing of the model.</summary>
    private bool Drafting => Document?.FindElement(ActiveLevelId) is DraftingView;

    /// <summary>
    /// A pen for a line: its weight and its dashes on the paper, mm, in a colour - the dashes named
    /// for the linetype a DWG draws them in, where they have a name.
    /// </summary>
    private Pen LinePen(double weight, Color colour, IReadOnlyList<double> dashes, string? lineType = null)
    {
        var width = Math.Max(0.6, weight * PixelsPerPaperMm);
        var pen = new Pen(new SolidColorBrush(colour), width) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat, LineJoin = PenLineJoin.Round };
        if (dashes.Count > 0)
        {
            pen.DashStyle = new DashStyle(dashes.Select(length => length * PixelsPerPaperMm / width), 0);
            if (lineType is not null) CadLayers.SetLineType(pen.DashStyle, lineType);
        }

        pen.Freeze();
        return pen;
    }

    /// <summary>A pen for one of the program's line styles, in a colour.</summary>
    private Pen DetailPen(DetailLineStyle style, Color colour) => LinePen(LineStyles.Weight(style), colour, LineStyles.Dashes(style), style switch
    {
        DetailLineStyle.Hidden => "HIDDEN",
        DetailLineStyle.Centre => "CENTER",
        DetailLineStyle.Overhead => "OVERHEAD",
        _ => null
    });

    /// <summary>
    /// The pen a line is drawn with in its style: the project's own where it is one - its weight,
    /// its dashes, and its colour, black being the ink the drawing is drawn in - else the program's.
    /// </summary>
    private Pen StylePen(DetailLineStyle style, Guid? custom, Color ink) =>
        Document is not null && LineStyles.Find(Document, custom) is { } own
            ? LinePen(own.Weight, own.Colour is { } colour && (colour.R | colour.G | colour.B) != 0 ? Color.FromRgb(colour.R, colour.G, colour.B) : ink, own.Dashes, own.Dashes.Count > 0 ? own.Name : null)
            : DetailPen(style, ink);

    private void DrawDetailLine(DrawingContext dc, DetailLine line)
    {
        var pen = IsSelected(line) ? _selectedPen : StylePen(line.Style, line.CustomStyleId, _ink.WallOutline);
        dc.DrawLine(pen, ModelToScreen(line.Start), ModelToScreen(line.End));
    }

    private void DrawFilledRegion(DrawingContext dc, FilledRegion region)
    {
        if (region.Boundary.Count < 3) return;
        var ink = _ink.WallOutline;
        var outline = BuildOutline(region.Boundary);

        // A pattern of the project's own: a drafting one sized on the paper, a model one in the building.
        if (Document is not null && FillPatterns.Find(Document, region.CustomPatternId) is { } custom)
        {
            var pen = DetailPen(DetailLineStyle.Thin, ink);
            foreach (var (from, to) in FillPatterns.Hatch(region.Boundary, custom, custom.Model ? 1 : OnPaperAsModel(1), OnPaperAsModel(0.3)))
                dc.DrawLine(pen, ModelToScreen(from), ModelToScreen(to));
        }
        else switch (region.Pattern)
        {
            case FillPattern.SolidBlack:
                dc.DrawGeometry(Brush(ink), null, outline);
                break;
            case FillPattern.SolidGrey:
                dc.DrawGeometry(Brush(Color.FromArgb(0x60, ink.R, ink.G, ink.B)), null, outline);
                break;
            default:
                // Hatched: each set of lines its spacing apart on the paper, cut to the outline.
                var hatch = DetailPen(DetailLineStyle.Thin, ink);
                foreach (var (degrees, spacing) in Detailing.Lines(region.Pattern))
                    foreach (var (from, to) in Detailing.Hatch(region.Boundary, degrees, OnPaperAsModel(spacing)))
                        dc.DrawLine(hatch, ModelToScreen(from), ModelToScreen(to));
                break;
        }

        if (region.Outlined || IsSelected(region))
            dc.DrawGeometry(null, IsSelected(region) ? _selectedPen : StylePen(region.OutlineStyle, region.OutlineCustomStyleId, ink), outline);
    }

    private static Brush Brush(Color colour)
    {
        var brush = new SolidColorBrush(colour);
        brush.Freeze();
        return brush;
    }
}

public sealed partial class PlanRenderer
{
    /// <summary>A repeating detail's strokes, thin, in the ink the building is drawn in.</summary>
    private void DrawRepeatingDetail(DrawingContext dc, RepeatingDetail detail)
    {
        var pen = IsSelected(detail) ? _selectedPen : DetailPen(DetailLineStyle.Thin, _ink.WallOutline);
        foreach (var stroke in Detailing.Strokes(detail))
        {
            if (stroke.Count < 2) continue;
            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                context.BeginFigure(ModelToScreen(stroke[0]), false, false);
                context.PolyLineTo(stroke.Skip(1).Select(ModelToScreen).ToList(), true, true);
            }

            geometry.Freeze();
            dc.DrawGeometry(null, pen, geometry);
        }
    }
}
