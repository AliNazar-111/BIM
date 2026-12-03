using System.Windows;
using System.Windows.Media;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.UI.Rendering;

/// <summary>
/// Ducts in plan, each in its system's colour - supply blue, extract violet, outside air green: a run
/// along the storey as its two sides, as wide as it is, washed in its colour; one rising or dropping
/// as its outline with a cross through it; flexible duct dashed. Where a duct keeps a fire-separating
/// wall with a damper, the damper is marked across it in the wall. Each stops where a fitting takes it, and the fittings are drawn (round 187).
/// </summary>
public sealed partial class PlanRenderer
{
    private void DrawDucts(DrawingContext dc)
    {
        var fittings = ServiceFittings.Of(Document!).Where(fitting => fitting.Ducted).ToList();
        var trims = ServiceFittings.Trims(fittings);
        foreach (var duct in OnActiveLevel<Duct>()) Styled(dc, duct, d => DrawDuct(d, duct, trims.GetValueOrDefault(duct.Id)));
        foreach (var fitting in fittings.Where(fitting => fitting.Owner.LevelId == ActiveLevelId && Filter(fitting.Owner)))
            Styled(dc, fitting.Owner, d => DrawDuctFitting(d, fitting));
    }

    /// <summary>
    /// A duct fitting in plan (round 187), in its system's colour as its ducts are: a bend as its band swept round, a tee's or cross's ends out to their joints, a
    /// reducer tapering - washed and outlined as one, a line across at each joint. Where it rises or drops, the upright duct's own box shows that end.
    /// </summary>
    private void DrawDuctFitting(DrawingContext dc, ServiceFitting fitting)
    {
        var colour = fitting.Carries.Colour();
        var brush = new SolidColorBrush(Color.FromRgb(colour.R, colour.G, colour.B));
        brush.Freeze();
        var wash = new SolidColorBrush(Color.FromArgb(0x40, colour.R, colour.G, colour.B));
        wash.Freeze();
        var edge = new Pen(IsSelected(fitting.Owner) ? _selectedPen.Brush : brush, Page(1.2));
        var at = fitting.At;
        static Point2D Plan(Point3D point) => new(point.X, point.Y);
        static bool Flat(FittingLeg leg) => Math.Abs(leg.Away.Z) < 0.9;

        // Each piece as an outline in plan: a band either side of a line, so wide.
        var pieces = new List<IReadOnlyList<Point2D>>();
        IReadOnlyList<Point2D> Band(IReadOnlyList<Point2D> line, Func<int, double> half)
        {
            var left = new List<Point2D>();
            var right = new List<Point2D>();
            for (var i = 0; i < line.Count; i++)
            {
                var way = (line[Math.Min(i + 1, line.Count - 1)] - line[Math.Max(i - 1, 0)]).NormalisedOrDefault(Vector2D.UnitX);
                var side = new Vector2D(-way.Y, way.X) * half(i);
                left.Add(line[i] + side);
                right.Add(line[i] - side);
            }

            right.Reverse();
            return left.Concat(right).ToList();
        }

        var legs = fitting.Legs;
        if (fitting.Kind == FittingKind.Bend && legs.All(Flat))
        {
            var arc = ServiceFittings.Arc(at, legs[0], legs[1], fitting.Radius, fitting.Angle).Select(Plan).ToList();
            pieces.Add(Band(arc, _ => legs[0].Width / 2));
        }
        else if (fitting.Kind is FittingKind.Reducer or FittingKind.Transition && legs.All(Flat))
            pieces.Add(Band(new[] { Plan(legs[0].Port(at)), Plan(legs[1].Port(at)) }, i => legs[i].Width / 2));
        else
            foreach (var leg in legs.Where(Flat))
                pieces.Add(Band(new[] { Plan(at), Plan(leg.Port(at)) }, _ => leg.Width / 2));
        if (pieces.Count == 0) return;

        Geometry? outline = null;
        foreach (var piece in pieces.Where(piece => piece.Count >= 3))
        {
            var shape = new StreamGeometry();
            using (var context = shape.Open())
            {
                context.BeginFigure(ModelToScreen(piece[0]), true, true);
                context.PolyLineTo(piece.Skip(1).Select(ModelToScreen).ToList(), true, false);
            }

            shape.Freeze();
            outline = outline is null ? shape : Geometry.Combine(outline, shape, GeometryCombineMode.Union, null);
        }

        if (outline is null) return;
        dc.DrawGeometry(wash, edge, outline);

        // The joints, across each end that lies along the storey.
        foreach (var leg in legs.Where(Flat))
        {
            var port = Plan(leg.Port(at));
            var way = new Vector2D(leg.Away.X, leg.Away.Y).NormalisedOrDefault(Vector2D.UnitX);
            var across = new Vector2D(-way.Y, way.X) * (leg.Width / 2);
            dc.DrawLine(edge, ModelToScreen(port + across), ModelToScreen(port - across));
        }
    }

    private void DrawDuct(DrawingContext dc, Duct duct, (double Start, double End) trim)
    {
        var colour = duct.Kind.Colour();
        var brush = new SolidColorBrush(Color.FromRgb(colour.R, colour.G, colour.B));
        brush.Freeze();
        var wash = new SolidColorBrush(Color.FromArgb(0x40, colour.R, colour.G, colour.B));
        wash.Freeze();
        var selected = IsSelected(duct);
        var edge = new Pen(selected ? _selectedPen.Brush : brush, Page(1.2));
        if (Document!.FindType<DuctType>(duct.TypeId)?.Material == DuctMaterial.Flexible) edge.DashStyle = DashStyles.Dash;
        var size = duct.Size(Document!);
        var half = size.Width / 2;

        if (duct.Upright)
        {
            var centre = duct.Start;
            var outline = size.Shape == DuctShape.Round
                ? Enumerable.Range(0, 24).Select(i => centre + new Vector2D(Math.Cos(i * Math.PI / 12), Math.Sin(i * Math.PI / 12)) * half).ToList()
                : new List<Point2D> { centre + new Vector2D(-half, -size.Height / 2), centre + new Vector2D(half, -size.Height / 2), centre + new Vector2D(half, size.Height / 2), centre + new Vector2D(-half, size.Height / 2) };
            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                context.BeginFigure(ModelToScreen(outline[0]), true, true);
                context.PolyLineTo(outline.Skip(1).Select(ModelToScreen).ToList(), true, false);
            }

            geometry.Freeze();
            dc.DrawGeometry(wash, edge, geometry);
            dc.DrawLine(edge, ModelToScreen(centre + new Vector2D(-half, -half) * 0.7), ModelToScreen(centre + new Vector2D(half, half) * 0.7));
            dc.DrawLine(edge, ModelToScreen(centre + new Vector2D(-half, half) * 0.7), ModelToScreen(centre + new Vector2D(half, -half) * 0.7));
            return;
        }

        var along = (duct.End - duct.Start).NormalisedOrDefault(Vector2D.UnitX);
        var across = new Vector2D(-along.Y, along.X) * half;

        // Where its fittings take it, so far along it in plan as along its length.
        var flat = duct.Start.DistanceTo(duct.End) / Math.Max(1, duct.Length);
        var (start, end) = (duct.Start + along * (trim.Start * flat), duct.End - along * (trim.End * flat));
        var corners = new[] { start + across, end + across, end - across, start - across };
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

        // Its insulation, a dashed line round it as thick as it is.
        if (duct.Insulation > 0)
        {
            var wrap = new Vector2D(-along.Y, along.X) * (half + duct.Insulation);
            var lagging = new Pen(brush, Page(0.8)) { DashStyle = DashStyles.Dash };
            dc.DrawLine(lagging, ModelToScreen(start + wrap), ModelToScreen(end + wrap));
            dc.DrawLine(lagging, ModelToScreen(start - wrap), ModelToScreen(end - wrap));
        }

        // A damper where it passes a fire-separating wall: a line across it and a ring.
        if (duct.FireProtection is FireProtection.FireDamper or FireProtection.FireAndSmokeDamper)
            foreach (var (_, at) in DuctNetworks.Crossings(Document!, duct).Where(crossing => Document!.GetWallType(crossing.Wall)?.Separating == true))
            {
                var mark = new Pen(brush, Page(1.6));
                dc.DrawLine(mark, ModelToScreen(at + across * 1.2), ModelToScreen(at - across * 1.2));
                dc.DrawEllipse(null, mark, ModelToScreen(at), Math.Max(Page(3), half * 0.5 * PixelsPerMm), Math.Max(Page(3), half * 0.5 * PixelsPerMm));
            }
    }
}
