using System.Windows;
using System.Windows.Media;
using BIMDesigner.Core;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.UI.Rendering;

/// <summary>
/// Loads placed on the structure on the plan (round 236), each in the colour of its nature - dead slate, imposed red, roof imposed orange, snow blue: at a point, a
/// circle with a cross for a load pushing down into the plan, a dot for one pushing up, an arrow the way one pushes across it; along a line, the line with those
/// along it; over an area, its outline over a pale wash, one in its middle. Each labelled with its case and value.
/// </summary>
public sealed partial class PlanRenderer
{
    private static readonly Dictionary<LoadNature, (Pen Pen, Pen Edge, Brush Wash, Brush Ink)> LoadInks = new[]
    {
        (LoadNature.Dead, Color.FromRgb(0x4F, 0x5D, 0x6E)),
        (LoadNature.Imposed, Color.FromRgb(0xD2, 0x3A, 0x2E)),
        (LoadNature.RoofImposed, Color.FromRgb(0xE0, 0x8A, 0x1E)),
        (LoadNature.Snow, Color.FromRgb(0x1E, 0x7F, 0xD0))
    }.ToDictionary(each => each.Item1, each => (RenderPens.Solid(each.Item2, 1.6), RenderPens.Dashed(each.Item2, 1.4, 6, 3),
        (Brush)RenderPens.Fill(Color.FromArgb(0x30, each.Item2.R, each.Item2.G, each.Item2.B)), (Brush)RenderPens.Fill(each.Item2)));

    private void DrawPlacedLoad(DrawingContext dc, PlacedLoad load)
    {
        var (pen, edge, wash, ink) = LoadInks.TryGetValue(load.Nature, out var inks) ? inks : LoadInks[LoadNature.Imposed];
        if (IsSelected(load)) (pen, edge) = (_selectedPen, _selectedPen);
        var points = load.Points.Select(ModelToScreen).ToList();
        Point labelAt;
        switch (load.Kind)
        {
            case PlacedLoadKind.Point:
                LoadSymbol(dc, load.Points[0], load.Way, pen);
                labelAt = points[0] + new Vector(Page(10), -Page(16));
                break;

            case PlacedLoadKind.Line:
            {
                dc.DrawLine(pen, points[0], points[1]);
                var length = (points[1] - points[0]).Length;
                var marks = Math.Max(2, (int)(length / Page(36)) + 1);
                for (var i = 0; i < marks; i++)
                    LoadSymbol(dc, load.Points[0] + (load.Points[1] - load.Points[0]) * (i / (double)(marks - 1)), load.Way, pen);
                var across = new Vector(-(points[1] - points[0]).Y, (points[1] - points[0]).X);
                if (across.Length > 1e-9) across.Normalize();
                labelAt = points[0] + (points[1] - points[0]) / 2 + across * Page(14);
                break;
            }

            default:
            {
                var figure = new StreamGeometry();
                using (var context = figure.Open())
                {
                    context.BeginFigure(points[0], true, true);
                    context.PolyLineTo(points.Skip(1).ToList(), true, false);
                }

                figure.Freeze();
                dc.DrawGeometry(wash, edge, figure);
                var middle = Polygon2D.Centroid(load.Points, load.Points[0]);
                LoadSymbol(dc, middle, load.Way, pen);
                labelAt = ModelToScreen(middle) + new Vector(Page(10), -Page(16));
                break;
            }
        }

        var us = Document?.ProjectInformation.ClearanceStandard.IsUs() == true;
        var (value, unit) = load.Kind switch
        {
            PlacedLoadKind.Line => Units.Imperial ? (load.Value * Units.PoundsPerFootPerKilonewtonPerMetre, "lb/ft") : (load.Value, "kN/m"),
            PlacedLoadKind.Area => Units.Imperial ? (load.Value * Units.PoundsPerSquareFootPerKilopascal, "psf") : (load.Value, "kN/m²"),
            _ => Units.Imperial ? (load.Value * Units.PoundsPerKilonewton, "lb") : (load.Value, "kN")
        };
        var text = Text($"{PlacedLoads.CaseName(load.Nature, us)} {value:0.##} {unit}", Page(10), ink);
        var origin = new Point(labelAt.X - text.Width / 2, labelAt.Y - text.Height / 2);
        dc.DrawRoundedRectangle(_labelBackdrop, null, new Rect(origin.X - Page(3), origin.Y - Page(1), text.Width + Page(6), text.Height + Page(2)), Page(2), Page(2));
        dc.DrawText(text, origin);
    }

    /// <summary>Which way a load pushes at a point: into the plan, out of it, or an arrow across it.</summary>
    private void LoadSymbol(DrawingContext dc, Point2D at, Direction3D way, Pen pen)
    {
        var centre = ModelToScreen(at);
        var flat = new Vector2D(way.X, way.Y);
        if (flat.Length < 0.5)
        {
            var radius = Page(5);
            dc.DrawEllipse(_labelBackdrop, pen, centre, radius, radius);
            if (way.Z < 0)
            {
                var d = radius * 0.7;
                dc.DrawLine(pen, centre + new Vector(-d, -d), centre + new Vector(d, d));
                dc.DrawLine(pen, centre + new Vector(-d, d), centre + new Vector(d, -d));
            }
            else dc.DrawEllipse(pen.Brush, null, centre, radius * 0.3, radius * 0.3);
            return;
        }

        // Across the plan: the screen way of the model's, from a point a metre along it.
        var toward = ModelToScreen(at + flat.NormalisedOrDefault(Vector2D.UnitX) * 1000) - centre;
        if (toward.Length < 1e-9) return;
        toward.Normalize();
        var tail = centre - toward * Page(22);
        dc.DrawLine(pen, tail, centre);
        var side = new Vector(-toward.Y, toward.X);
        dc.DrawLine(pen, centre, centre - toward * Page(7) + side * Page(4));
        dc.DrawLine(pen, centre, centre - toward * Page(7) - side * Page(4));
    }
}
