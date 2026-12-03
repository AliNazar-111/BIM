using System.Windows.Media;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.UI.Rendering;

/// <summary>
/// Cable trays in plan (round 186), in amber, which reads on a light page and a dark one: a run as its two sides, as wide as it is, washed light; a ladder's rungs across it every 300; trunking with its lid's
/// centre line dashed; a divider along its middle where it has one. One rising or dropping, its outline with a cross through it.
/// </summary>
public sealed partial class PlanRenderer
{
    private void DrawCableTrays(DrawingContext dc)
    {
        foreach (var tray in OnActiveLevel<CableTray>()) Styled(dc, tray, d => DrawCableTray(d, tray));
    }

    private void DrawCableTray(DrawingContext dc, CableTray tray)
    {
        var ink = new SolidColorBrush(Color.FromRgb(0xC0, 0x84, 0x30));
        ink.Freeze();
        var wash = new SolidColorBrush(Color.FromArgb(0x40, 0xC0, 0x84, 0x30));
        wash.Freeze();
        var edge = new Pen(IsSelected(tray) ? _selectedPen.Brush : ink, Page(1.1));
        var type = Document!.FindType<CableTrayType>(tray.TypeId);
        var size = tray.Size(Document!);
        var half = size.Width / 2;

        if (tray.Upright)
        {
            var centre = tray.Start;
            var box = new[] { centre + new Vector2D(-half, -size.Height / 2), centre + new Vector2D(half, -size.Height / 2), centre + new Vector2D(half, size.Height / 2), centre + new Vector2D(-half, size.Height / 2) };
            var outline = new StreamGeometry();
            using (var context = outline.Open())
            {
                context.BeginFigure(ModelToScreen(box[0]), true, true);
                context.PolyLineTo(box.Skip(1).Select(ModelToScreen).ToList(), true, false);
            }

            outline.Freeze();
            dc.DrawGeometry(wash, edge, outline);
            dc.DrawLine(edge, ModelToScreen(box[0]), ModelToScreen(box[2]));
            dc.DrawLine(edge, ModelToScreen(box[1]), ModelToScreen(box[3]));
            return;
        }

        var along = (tray.End - tray.Start).NormalisedOrDefault(Vector2D.UnitX);
        var across = new Vector2D(-along.Y, along.X) * half;
        var corners = new[] { tray.Start + across, tray.End + across, tray.End - across, tray.Start - across };
        var band = new StreamGeometry();
        using (var context = band.Open())
        {
            context.BeginFigure(ModelToScreen(corners[0]), true, true);
            context.PolyLineTo(corners.Skip(1).Select(ModelToScreen).ToList(), false, false);
        }

        band.Freeze();
        dc.DrawGeometry(wash, null, band);
        dc.DrawLine(edge, ModelToScreen(corners[0]), ModelToScreen(corners[1]));
        dc.DrawLine(edge, ModelToScreen(corners[3]), ModelToScreen(corners[2]));

        var length = tray.Start.DistanceTo(tray.End);
        var thin = new Pen(ink, Page(0.6));
        switch (type?.Kind)
        {
            // A ladder's rungs, where they are far enough apart on the page to read.
            case CarrierKind.Ladder when 300 * PixelsPerMm >= 4:
                for (var s = 150.0; s < length; s += 300)
                    dc.DrawLine(thin, ModelToScreen(tray.Start + along * s + across), ModelToScreen(tray.Start + along * s - across));
                break;
            case CarrierKind.Trunking:
                dc.DrawLine(new Pen(ink, Page(0.6)) { DashStyle = DashStyles.Dash }, ModelToScreen(tray.Start), ModelToScreen(tray.End));
                break;
        }

        if (tray.Divided) dc.DrawLine(new Pen(ink, Page(0.9)), ModelToScreen(tray.Start), ModelToScreen(tray.End));
    }
}
