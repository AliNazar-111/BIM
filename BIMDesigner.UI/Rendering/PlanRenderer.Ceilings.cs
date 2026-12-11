using System.Windows;
using System.Windows.Media;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Views;

namespace BIMDesigner.UI.Rendering;

/// <summary>
/// The ceilings on a reflected ceiling plan (round 227): each filled faintly and outlined solid -
/// seen, not hidden, as a floor plan's dashed ceilings are - with its tile grid set out over it, and
/// labelled with its type mark and its height over the floor.
/// </summary>
public sealed partial class PlanRenderer
{
    private Pen? _ceilingPen;
    private Pen? _ceilingGridPen;

    private Pen CeilingPen => _ceilingPen ??= RenderPens.Solid(_ink.SlabOutline, 1.2);

    // In the fittings' ink, a shade over the slabs' - read apart from the editing canvas's own drafting grid behind it.
    private Pen CeilingGridPen => _ceilingGridPen ??= RenderPens.Solid(_ink.Component, 0.7);

    private void DrawCeiling(DrawingContext dc, Ceiling ceiling)
    {
        if (Document is null || ceiling.Boundary.Count < 3 || Document.FindType<SlabType>(ceiling.TypeId) is not { } type) return;

        var pen = IsSelected(ceiling) ? _selectedPen : CeilingPen;
        dc.DrawGeometry(SlabBrush(type), pen, BuildLoops(new[] { ceiling.Boundary }.Concat(ceiling.Holes).ToList()));

        foreach (var (from, to) in Kept($"ceiling grid {ceiling.Id}", () => CeilingPlans.GridLines(Document, ceiling)))
            dc.DrawLine(CeilingGridPen, ModelToScreen(from), ModelToScreen(to));
    }

    /// <summary>A ceiling's type mark and height, in the middle of it on a backdrop, the size it prints at.</summary>
    private void DrawCeilingLabel(DrawingContext dc, Ceiling ceiling)
    {
        if (Document is null || ceiling.Boundary.Count < 3) return;

        var text = Text(CeilingPlans.Label(Document, ceiling), Page(10), _tagTextBrush, bold: true);
        var at = ModelToScreen(Floors.SymbolPlace(ceiling));
        var origin = new Point(at.X - text.Width / 2, at.Y - text.Height / 2);
        dc.DrawRoundedRectangle(_labelBackdrop, IsSelected(ceiling) ? _selectedPen : CeilingGridPen,
            new Rect(origin.X - Page(3), origin.Y - Page(1.5), text.Width + Page(6), text.Height + Page(3)), Page(2), Page(2));
        dc.DrawText(text, origin);
    }
}
