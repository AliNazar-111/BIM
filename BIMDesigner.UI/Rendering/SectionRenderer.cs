using System.Globalization;
using System.Windows;
using System.Windows.Media;
using BIMDesigner.Core;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Views;

namespace BIMDesigner.UI.Rendering;

/// <summary>
/// Draws a <see cref="SectionDrawing"/> into any <see cref="DrawingContext"/>, under any
/// transform - the section editor on screen, and a viewport on a sheet.
///
/// The cut itself is worked out in Core; this only decides how it looks. Splitting it that
/// way is what lets the same section be drawn on screen, on paper and, later, into a PDF
/// without three implementations disagreeing about where a floor slab sits.
/// </summary>
public sealed class SectionRenderer
{
    private readonly Pen _cutPen;
    private readonly Pen _seenPen;
    private readonly Pen _selectedPen;
    private readonly Pen _levelPen;
    private readonly Pen _groundPen;
    private readonly Brush _levelTextBrush;

    private readonly Dictionary<ColourRgb, Brush> _fills = new();

    // What the drawing is on - paper, or the editor's dark ground - which is what anything
    // beyond the cut fades toward.
    private readonly Color _ground;
    private readonly Dictionary<ColourRgb, Brush> _fadedFills = new();

    private Func<double, double, Point> _toScreen = (along, elevation) => new Point(along, -elevation);

    public SectionRenderer(DrawingPalette? palette = null)
    {
        var ink = palette ?? AppTheme.Drawing;

        // Cut heavy, seen light. That weight difference is the whole grammar of a section: it
        // is how a reader tells what the knife went through from what is behind it.
        _cutPen = RenderPens.Solid(ink.SectionCut, 1.4);
        _seenPen = RenderPens.Solid(ink.SectionSeen, 0.8);
        _selectedPen = RenderPens.Solid(ink.Selected, 2.2);

        _levelPen = RenderPens.Chain(ink.LevelLine, 1.0, 16, 4, 2, 4);
        _groundPen = RenderPens.Solid(ink.GroundLine, 1.0);

        _levelTextBrush = RenderPens.Fill(ink.LevelText);
        _ground = ReferenceEquals(ink, DrawingPalette.Paper) ? Colors.White : Color.FromRgb(0x14, 0x17, 0x1D);
    }

    private HashSet<Guid> _selected = new();

    /// <summary>What is highlighted while editing. Always empty on a sheet.</summary>
    public void SetSelection(IEnumerable<Element>? elements) =>
        _selected = elements is null
            ? new HashSet<Guid>()
            : elements.Select(element => element.Id).ToHashSet();

    public double PixelsPerPaperMm { get; set; } = PlanRenderer.ScreenPixelsPerPaperMm;

    public double PixelsPerDip { get; set; } = 1;

    /// <summary>
    /// Points the renderer at a surface. The transform takes distance along the cut and a
    /// true elevation; the renderer never has to know which way up the surface is.
    /// </summary>
    public void SetTransform(Func<double, double, Point> toScreen) => _toScreen = toScreen;

    private double Page(double pixelsAtScreenScale) =>
        pixelsAtScreenScale * (PixelsPerPaperMm / PlanRenderer.ScreenPixelsPerPaperMm);

    /// <summary>
    /// The whole drawing: level datums first, then everything beyond the cut, then the cut.
    /// <paramref name="labelLevels"/> is off inside a viewport, where the datum names would
    /// spill outside the frame.
    /// </summary>
    public void DrawContent(DrawingContext dc, SectionDrawing drawing, bool labelLevels = true)
    {
        DrawLevels(dc, drawing, labelLevels);
        DrawGrids(dc, drawing);

        foreach (var piece in drawing.Pieces) DrawPiece(dc, piece);
    }

    /// <summary>
    /// The grid lines the cut crosses: each upright through the whole height of the section,
    /// its name in a bubble over the top - the same setting-out the plan shows, seen from the side.
    /// </summary>
    private void DrawGrids(DrawingContext dc, SectionDrawing drawing)
    {
        if (drawing.Grids.Count == 0) return;

        var bottom = drawing.MinElevation - 600;
        var top = drawing.MaxElevation + 900;
        var radius = Page(9);
        foreach (var grid in drawing.Grids)
        {
            var low = _toScreen(grid.Along, bottom);
            var high = _toScreen(grid.Along, top);
            dc.DrawLine(_levelPen, low, high);

            var centre = new Point(high.X, high.Y - radius);
            dc.DrawEllipse(null, _groundPen, centre, radius, radius);
            var text = Text(grid.Name, Page(10), _levelTextBrush);
            dc.DrawText(text, new Point(centre.X - text.Width / 2, centre.Y - text.Height / 2));
        }
    }

    private void DrawLevels(DrawingContext dc, SectionDrawing drawing, bool labelLevels)
    {
        // Level lines run right across the drawing, past the building at both ends, because a
        // datum belongs to the project rather than to whatever happens to sit on it.
        var overhang = Math.Max(1500, drawing.Width * 0.04);

        foreach (var level in drawing.Levels)
        {
            var left = _toScreen(-overhang, level.Elevation);
            var right = _toScreen(drawing.Width + overhang, level.Elevation);

            dc.DrawLine(level.Elevation == 0 ? _groundPen : _levelPen, left, right);

            if (!labelLevels) continue;

            var text = Text($"{level.Name}   {(level.Label.Length > 0 ? level.Label : Units.Elevation(level.Elevation))}", Page(11), _levelTextBrush);
            dc.DrawText(text, new Point(right.X + Page(6), right.Y - text.Height - Page(2)));
        }
    }

    /// <summary>
    /// The callouts drawn on a section: each box, rounded, with a bubble off its corner carrying
    /// its detail number over its sheet's - all but the one whose own view this is.
    /// </summary>
    public void DrawCallouts(DrawingContext dc, Core.Documents.BimDocument document, Core.Sheets.ViewReference section, Core.Sheets.ViewReference? shown = null)
    {
        foreach (var callout in Callouts.On(document, section))
        {
            if (shown == Callouts.Reference(callout)) continue;
            var pen = _selected.Contains(callout.Id) ? _selectedPen : _cutPen;
            var box = new Rect(_toScreen(callout.Region.MinX, callout.Region.MaxY), _toScreen(callout.Region.MaxX, callout.Region.MinY));
            dc.DrawRoundedRectangle(null, pen, box, Page(6), Page(6));

            var radius = Page(11);
            var from = box.TopRight;
            var centre = new Point(from.X + Page(22), from.Y - Page(22));
            dc.DrawLine(pen, from, centre + (from - centre) / (from - centre).Length * radius);
            dc.DrawEllipse(Brushes.White, pen, centre, radius, radius);
            dc.DrawLine(pen, new Point(centre.X - radius, centre.Y), new Point(centre.X + radius, centre.Y));

            var placed = Callouts.PlacedOn(document, Callouts.Reference(callout));
            var detail = Text(placed?.Detail ?? "–", Page(9), _levelTextBrush);
            var sheet = Text(placed?.Sheet ?? "–", Page(7), _levelTextBrush);
            dc.DrawText(detail, new Point(centre.X - detail.Width / 2, centre.Y - detail.Height));
            dc.DrawText(sheet, new Point(centre.X - sheet.Width / 2, centre.Y));
            var name = Text(callout.Name, Page(9), _levelTextBrush);
            dc.DrawText(name, new Point(centre.X + radius + Page(4), centre.Y - name.Height / 2));
        }
    }

    private void DrawPiece(DrawingContext dc, SectionPiece piece)
    {
        if (piece.Cuts is not { Count: > 0 } cuts)
        {
            DrawWhole(dc, piece);
            return;
        }

        // What the voids of what is fixed to it cut away (round 231): nothing of it drawn inside them,
        // and their outlines where they meet it, as the cut's own edge.
        var voids = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var ctx = voids.Open())
        {
            foreach (var loop in cuts.Where(loop => loop.Count >= 3))
            {
                ctx.BeginFigure(_toScreen(loop[0].X, loop[0].Y), true, true);
                ctx.PolyLineTo(loop.Skip(1).Select(p => _toScreen(p.X, p.Y)).ToArray(), true, false);
            }
        }

        voids.Freeze();
        dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(-1e7, -1e7, 2e7, 2e7)), voids));
        DrawWhole(dc, piece);
        dc.Pop();

        Geometry within = piece.Shape is { Count: >= 3 } shape
            ? new PathGeometry(new[] { new PathFigure(_toScreen(shape[0].X, shape[0].Y), shape.Skip(1).Select(p => (PathSegment)new LineSegment(_toScreen(p.X, p.Y), true)), true) })
            : new RectangleGeometry(new Rect(_toScreen(piece.Bounds.Left, piece.Bounds.Top), _toScreen(piece.Bounds.Right, piece.Bounds.Bottom)));
        dc.PushClip(within);
        dc.DrawGeometry(null, _selected.Contains(piece.ElementId) ? _selectedPen : _cutPen, voids);
        dc.Pop();
    }

    private void DrawWhole(DrawingContext dc, SectionPiece piece)
    {
        var topLeft = _toScreen(piece.Bounds.Left, piece.Bounds.Top);
        var bottomRight = _toScreen(piece.Bounds.Right, piece.Bounds.Bottom);

        var rect = new Rect(topLeft, bottomRight);
        if (rect.Width <= 0 || rect.Height <= 0) return;

        var isSelected = _selected.Count > 0 && _selected.Contains(piece.ElementId);
        var isCut = piece.Depth == SectionDepth.Cut;

        // Below about two pixels a stroke covers more of the piece than the piece does, so the
        // drawing would read as a smear. Same rule as the layer lines in plan.
        var strokeable = rect.Width > 2 && rect.Height > 2;
        var outline = isSelected ? _selectedPen : isCut ? _cutPen : _seenPen;

        // A leaning wall's piece is its true shape rather than an upright rectangle.
        if (piece.Shape is { Count: >= 3 } shape)
        {
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(_toScreen(shape[0].X, shape[0].Y), true, true);
                ctx.PolyLineTo(shape.Skip(1).Select(p => _toScreen(p.X, p.Y)).ToArray(), true, false);
            }

            geometry.Freeze();
            dc.DrawGeometry(isCut ? Fill(piece.Fill) : FadedFill(piece.Fill), strokeable || isSelected ? outline : null, geometry);
            return;
        }

        dc.DrawRectangle(
            isCut ? Fill(piece.Fill) : FadedFill(piece.Fill),
            strokeable || isSelected ? outline : null,
            rect);
    }

    private FormattedText Text(string value, double size, Brush brush) => new(
        value,
        CultureInfo.CurrentCulture,
        FlowDirection.LeftToRight,
        new Typeface("Segoe UI"),
        Math.Max(1, size),
        brush,
        PixelsPerDip);

    private Brush Fill(ColourRgb colour)
    {
        if (_fills.TryGetValue(colour, out var cached)) return cached;

        var brush = RenderPens.Fill(Color.FromRgb(colour.R, colour.G, colour.B));
        _fills[colour] = brush;
        return brush;
    }

    /// <summary>
    /// What lies beyond the cut, drawn quietly. Fading it toward the background is what makes
    /// depth read on a flat drawing. Mixed toward it rather than made see-through, so a nearer
    /// wall still hides what is behind it.
    /// </summary>
    private Brush FadedFill(ColourRgb colour)
    {
        if (_fadedFills.TryGetValue(colour, out var cached)) return cached;

        const double strength = 0x55 / 255.0;
        byte Mix(byte of, byte ground) => (byte)Math.Round(of * strength + ground * (1 - strength));
        var brush = RenderPens.Fill(Color.FromRgb(Mix(colour.R, _ground.R), Mix(colour.G, _ground.G), Mix(colour.B, _ground.B)));
        _fadedFills[colour] = brush;
        return brush;
    }
}
