using System.Windows;
using System.Windows.Media;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.UI.Rendering;

/// <summary>
/// Cable trays, conduits and busways in plan (rounds 186, 245), in amber, which reads on a light page and a dark one. A tray as its two sides, as wide as it is, washed
/// light; a ladder's rungs across it every 300; trunking with its lid's centre line dashed; a divider along its middle where it has one. A conduit as one line, its
/// bends rounded and its boxes squares; a busway as a solid band, its tap-off and feed units beside and beyond it. One rising or dropping, its outline with a cross
/// through it - a conduit's a circle. Each stops where its fittings take it, and they are drawn between.
/// </summary>
public sealed partial class PlanRenderer
{
    private static readonly Brush ElectricalInk = Solid(Color.FromRgb(0xC0, 0x84, 0x30));
    private static readonly Brush ElectricalWash = Solid(Color.FromArgb(0x40, 0xC0, 0x84, 0x30));
    private static readonly Brush BuswayWash = Solid(Color.FromArgb(0xA0, 0xC0, 0x84, 0x30));

    private static Brush Solid(Color colour)
    {
        var brush = new SolidColorBrush(colour);
        brush.Freeze();
        return brush;
    }

    private void DrawElectricalRuns(DrawingContext dc)
    {
        if (Document is null) return;
        var runs = OnActiveLevel<CableTray>().Cast<ElectricalRun>().Concat(OnActiveLevel<Conduit>()).Concat(OnActiveLevel<Busway>()).ToList();
        if (runs.Count == 0) return;
        var fittings = CarrierFittings.Of(Document);
        var trims = CarrierFittings.Trims(fittings);
        foreach (var run in runs) Styled(dc, run, d => DrawElectricalRun(d, run, trims.GetValueOrDefault(run.Id)));
        // Not the fittings of a riser from another storey: they are on that one's plan.
        var shown = runs.Where(run => run.LevelId == ActiveLevelId).Select(run => run.Id).ToHashSet();
        foreach (var fitting in fittings.Where(fitting => shown.Contains(fitting.Owner.Id))) Styled(dc, fitting.Owner, d => DrawCarrierFitting(d, fitting));
    }

    private Pen ElectricalEdge(ElectricalRun run, double weight) => new(IsSelected(run) ? _selectedPen.Brush : ElectricalInk, Page(weight));

    private static Point2D Flat(Point3D point) => new(point.X, point.Y);

    private void DrawElectricalRun(DrawingContext dc, ElectricalRun run, (double Start, double End) trim)
    {
        var document = Document!;
        var (width, height, round) = run.Section(document);
        if (run.Upright)
        {
            if (round)
            {
                // A conduit going up or down: a ring large enough to see, a dot in it.
                var ring = Math.Max(width / 2, 2.2 / PixelsPerMm);
                dc.DrawEllipse(ElectricalWash, ElectricalEdge(run, 1.1), ModelToScreen(run.Start), ring * PixelsPerMm, ring * PixelsPerMm);
                return;
            }

            // Its body over its underside's line, turned as it stands.
            var (_, sideways, back) = CarrierRuns.Frame(document, run);
            var (a, u) = (new Vector2D(sideways.X, sideways.Y), new Vector2D(back.X, back.Y));
            var box = new[] { run.Start - a * (width / 2), run.Start + a * (width / 2), run.Start + a * (width / 2) + u * height, run.Start - a * (width / 2) + u * height };
            var edge = ElectricalEdge(run, 1.1);
            Polygon(dc, run is Busway ? BuswayWash : ElectricalWash, edge, box);
            dc.DrawLine(edge, ModelToScreen(box[0]), ModelToScreen(box[2]));
            dc.DrawLine(edge, ModelToScreen(box[1]), ModelToScreen(box[3]));
            return;
        }

        var ends = ServiceFittings.Trimmed(run.Ends(document), trim);
        var line = new[] { Flat(ends.Start), Flat(ends.End) };
        if (run is Conduit)
        {
            dc.DrawLine(new Pen(IsSelected(run) ? _selectedPen.Brush : ElectricalInk, Math.Max(Page(1.4), width * PixelsPerMm)), ModelToScreen(line[0]), ModelToScreen(line[1]));
            return;
        }

        Band(dc, run, line, width);
        var along = (line[1] - line[0]).NormalisedOrDefault(Vector2D.UnitX);
        var across = new Vector2D(-along.Y, along.X) * (width / 2);
        var thin = new Pen(ElectricalInk, Page(0.6));
        if (run is not CableTray tray) return;
        switch (document.FindType<CableTrayType>(tray.TypeId)?.Kind)
        {
            // A ladder's rungs, where they are far enough apart on the page to read.
            case CarrierKind.Ladder when 300 * PixelsPerMm >= 4:
                for (var s = 150.0; s < line[0].DistanceTo(line[1]); s += 300)
                    dc.DrawLine(thin, ModelToScreen(line[0] + along * s + across), ModelToScreen(line[0] + along * s - across));
                break;
            case CarrierKind.Trunking:
                dc.DrawLine(new Pen(ElectricalInk, Page(0.6)) { DashStyle = DashStyles.Dash }, ModelToScreen(line[0]), ModelToScreen(line[1]));
                break;
        }

        if (tray.Divided) dc.DrawLine(new Pen(ElectricalInk, Page(0.9)), ModelToScreen(line[0]), ModelToScreen(line[1]));
    }

    private void DrawCarrierFitting(DrawingContext dc, CarrierFitting fitting)
    {
        var document = Document!;
        var run = fitting.Owner;
        var at = Flat(fitting.At);
        var (width, _, _) = run.Section(document);
        switch (fitting.Kind)
        {
            case CarrierFittingKind.Box:
            {
                // A square, no smaller than reads; dotted where conduits meet in it.
                var half = Math.Max(fitting.Length / 2, 3.2 / PixelsPerMm);
                var way = fitting.Legs.Select(leg => new Vector2D(leg.Away.X, leg.Away.Y)).FirstOrDefault(each => each.Length > 0.1).NormalisedOrDefault(Vector2D.UnitX);
                var side = new Vector2D(-way.Y, way.X);
                Polygon(dc, _labelBackdrop, ElectricalEdge(run, 1.2), new[] { at - way * half - side * half, at + way * half - side * half, at + way * half + side * half, at - way * half + side * half });
                return;
            }

            case CarrierFittingKind.TapOff or CarrierFittingKind.EndFeed:
            {
                var (along3, across3, _) = CarrierRuns.Frame(document, run);
                var (along, across) = (new Vector2D(along3.X, along3.Y), new Vector2D(across3.X, across3.Y));
                var board = fitting.Board;
                if (run.Upright)
                {
                    // On a rising busway, off the side of it.
                    if (fitting.Kind == CarrierFittingKind.EndFeed) return;
                    along = new Vector2D(-across.Y, across.X);
                }

                var edge = ElectricalEdge(run, 1.1);
                if (fitting.Kind == CarrierFittingKind.EndFeed)
                {
                    var on = fitting.OwnerAtStart ? along * -1 : along;
                    Polygon(dc, _labelBackdrop, edge, new[] { at - across * (width / 2 + 40), at + across * (width / 2 + 40), at + across * (width / 2 + 40) + on * fitting.Length, at - across * (width / 2 + 40) + on * fitting.Length });
                    return;
                }

                var side = board is not null && (board.Location - at).Dot(across) < 0 ? across * -1 : across;
                var (near, far, half) = (side * (width / 2), side * (width / 2 + 150), along * (fitting.Length / 2));
                Polygon(dc, _labelBackdrop, edge, new[] { at + near - half, at + near + half, at + far + half, at + far - half });

                // The cable from it to its board, where the board is on this storey.
                if (board is not null && board.LevelId == ActiveLevelId)
                    dc.DrawLine(new Pen(ElectricalInk, Page(0.6)) { DashStyle = DashStyles.Dash }, ModelToScreen(at + far), ModelToScreen(board.Location));
                return;
            }

            case CarrierFittingKind.Bend:
            {
                var (a, b) = (fitting.Legs[0], fitting.Legs[1]);
                IReadOnlyList<Point3D> path = fitting.Radius > 0 ? ServiceFittings.Arc(fitting.At, a, b, fitting.Radius, fitting.Angle) : new[] { a.Port(fitting.At), fitting.At, b.Port(fitting.At) };
                var line = new List<Point2D>();
                foreach (var point in path.Select(Flat))
                    if (line.Count == 0 || line[^1].DistanceTo(point) > 0.5) line.Add(point);
                if (line.Count < 2) return;
                if (run is Conduit)
                {
                    var pen = new Pen(IsSelected(run) ? _selectedPen.Brush : ElectricalInk, Math.Max(Page(1.4), width * PixelsPerMm)) { LineJoin = PenLineJoin.Round };
                    Polyline(dc, pen, line);
                }
                else Band(dc, run, line, fitting.Legs.Max(leg => leg.Width));
                return;
            }

            default:
            {
                if (run is CableTray && fitting.Legs.All(leg => Math.Abs(leg.Away.Z) < 0.05))
                {
                    // One piece, its sides drawn and its ends left open to the trays.
                    var (outline, open) = CarrierFittings.Outline(fitting);
                    Polygon(dc, ElectricalWash, null, outline);
                    var edge = ElectricalEdge(run, 1.1);
                    for (var i = 0; i < outline.Count; i++)
                        if (!open[i]) dc.DrawLine(edge, ModelToScreen(outline[i]), ModelToScreen(outline[(i + 1) % outline.Count]));
                    return;
                }

                foreach (var leg in fitting.Legs.Where(leg => Math.Abs(leg.Away.Z) < 0.9)) Band(dc, run, new[] { at, Flat(leg.Port(fitting.At)) }, leg.Width);
                return;
            }
        }
    }

    /// <summary>A run or a bend of one as wide as it is along a line: washed, its two sides drawn.</summary>
    private void Band(DrawingContext dc, ElectricalRun run, IReadOnlyList<Point2D> line, double width)
    {
        var left = new List<Point2D>();
        var right = new List<Point2D>();
        for (var i = 0; i < line.Count; i++)
        {
            var into = (line[Math.Max(1, i)] - line[Math.Max(1, i) - 1]).NormalisedOrDefault(Vector2D.UnitX);
            var onward = (line[Math.Min(line.Count - 1, i + 1)] - line[Math.Min(line.Count - 1, i + 1) - 1]).NormalisedOrDefault(Vector2D.UnitX);
            var (n, m) = (new Vector2D(-into.Y, into.X), new Vector2D(-onward.Y, onward.X));
            var mitre = (n + m) * (width / 2 / Math.Max(0.2, 1 + n.Dot(m)));
            left.Add(line[i] + mitre);
            right.Add(line[i] - mitre);
        }

        Polygon(dc, run is Busway ? BuswayWash : ElectricalWash, null, left.Concat(right.AsEnumerable().Reverse()).ToList());
        var edge = ElectricalEdge(run, 1.1);
        Polyline(dc, edge, left);
        Polyline(dc, edge, right);
    }

    private void Polygon(DrawingContext dc, Brush? fill, Pen? pen, IReadOnlyList<Point2D> corners)
    {
        if (corners.Count < 3) return;
        var outline = new StreamGeometry();
        using (var context = outline.Open())
        {
            context.BeginFigure(ModelToScreen(corners[0]), true, true);
            context.PolyLineTo(corners.Skip(1).Select(ModelToScreen).ToList(), pen is not null, false);
        }

        outline.Freeze();
        dc.DrawGeometry(fill, pen, outline);
    }

    private void Polyline(DrawingContext dc, Pen pen, IReadOnlyList<Point2D> points)
    {
        var line = new StreamGeometry();
        using (var context = line.Open())
        {
            context.BeginFigure(ModelToScreen(points[0]), false, false);
            context.PolyLineTo(points.Skip(1).Select(ModelToScreen).ToList(), true, true);
        }

        line.Freeze();
        dc.DrawGeometry(null, pen, line);
    }
}
