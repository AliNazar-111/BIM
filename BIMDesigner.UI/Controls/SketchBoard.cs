using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BIMDesigner.Core.Geometry;
using BIMDesigner.UI.Rendering;

namespace BIMDesigner.UI.Controls;

/// <summary>
/// The family editor's sketching board: corners clicked one after another - an outline closing
/// back on itself, or a path left open - seen square on, in millimetres, with the solid's box and
/// the family's drawn behind for reference. A click on a side puts a corner in it, a click near a
/// corner picks it up to drag, a right click takes it away, and Backspace takes the last one back.
///
/// It is fitted to what is drawn when it is first shown and when asked; not after every click,
/// which would move the drawing under the hand drawing it.
/// </summary>
public sealed class SketchBoard : Control
{
    private const double Reach = 7;

    private readonly Pen _grid;
    private readonly Pen _gridMajor;
    private readonly Pen _axis;
    private readonly Pen _box;
    private readonly Pen _family;
    private readonly Pen _outline;
    private readonly Brush _fill;
    private readonly Brush _handle;
    private readonly Brush _first;
    private readonly Brush _label;

    private double _scale = 0.5;
    private Point2D _centre;
    private int? _dragging;
    private Point2D? _cursor;

    public SketchBoard()
    {
        var ink = AppTheme.Drawing;
        _grid = RenderPens.Solid(ink.LayerSeparator, 0.4);
        _gridMajor = RenderPens.Solid(ink.LayerSeparator, 0.9);
        _axis = RenderPens.Solid(ink.LocationLine, 1.0);
        _box = RenderPens.Dashed(ink.Preview, 1.2, 5, 3);
        _family = RenderPens.Solid(ink.LayerSeparator, 1.4);
        _outline = RenderPens.Solid(ink.WallOutline, 1.8);
        _fill = RenderPens.Fill(Color.FromArgb(0x40, ink.ComponentFill.R, ink.ComponentFill.G, ink.ComponentFill.B));
        _handle = RenderPens.Fill(ink.Selected);
        _first = RenderPens.Fill(ink.Preview);
        _label = RenderPens.Fill(ink.RoomTagText);

        Focusable = true;
        ClipToBounds = true;
        SizeChanged += (_, e) =>
        {
            if (e.PreviousSize.Width <= 0) Fit();
            else InvalidateVisual();
        };
    }

    /// <summary>The corners, in millimetres: across to the right, up the board.</summary>
    public List<Point2D> Points { get; } = new();

    /// <summary>Whether the corners close back round to the first: an outline, or a path that is a loop.</summary>
    public bool Closed { get; set; } = true;

    /// <summary>The solid's box, drawn dashed behind; none to draw none.</summary>
    public (Point2D Min, Point2D Max)? Box { get; set; }

    /// <summary>The family's box, drawn faint behind; none to draw none.</summary>
    public (Point2D Min, Point2D Max)? FamilyBox { get; set; }

    /// <summary>Whether it is a sweep's section: the path is where the axes cross, and is marked there.</summary>
    public bool Section { get; set; }

    /// <summary>What a click snaps to, mm; nothing at or below nought.</summary>
    public double Snap { get; set; } = 10;

    /// <summary>What the axes are, for the corner of the board: "across", "up" and the like.</summary>
    public (string Right, string Up) Axes { get; set; } = ("across", "up");

    public event EventHandler? PointsChanged;

    /// <summary>Everything drawn - the corners and the boxes - brought into view with a margin round it.</summary>
    public void Fit()
    {
        var all = Points.ToList();
        if (Box is { } box) all.AddRange(new[] { box.Min, box.Max });
        if (FamilyBox is { } family) all.AddRange(new[] { family.Min, family.Max });
        if (Section) all.Add(new Point2D(0, 0));
        if (all.Count == 0) all.AddRange(new[] { new Point2D(-100, -100), new Point2D(100, 100) });

        var (minX, maxX, minY, maxY) = (all.Min(p => p.X), all.Max(p => p.X), all.Min(p => p.Y), all.Max(p => p.Y));
        var (width, height) = (Math.Max(maxX - minX, 20), Math.Max(maxY - minY, 20));
        _centre = new Point2D((minX + maxX) / 2, (minY + maxY) / 2);
        if (ActualWidth > 0 && ActualHeight > 0) _scale = Math.Min((ActualWidth - 60) / width, (ActualHeight - 60) / height);
        _scale = Math.Clamp(_scale, 1e-4, 100);
        InvalidateVisual();
    }

    /// <summary>The corners replaced, the board fitted to them.</summary>
    public void Load(IEnumerable<Point2D> points)
    {
        Points.Clear();
        Points.AddRange(points);
        Fit();
        PointsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The last corner taken back.</summary>
    public void TakeBack()
    {
        if (Points.Count == 0) return;
        Points.RemoveAt(Points.Count - 1);
        Changed();
    }

    private void Changed()
    {
        InvalidateVisual();
        PointsChanged?.Invoke(this, EventArgs.Empty);
    }

    // ---- where things are ------------------------------------------------------------

    private Point ToScreen(Point2D p) => new(ActualWidth / 2 + (p.X - _centre.X) * _scale, ActualHeight / 2 - (p.Y - _centre.Y) * _scale);

    private Point2D ToModel(Point p) => new(_centre.X + (p.X - ActualWidth / 2) / _scale, _centre.Y - (p.Y - ActualHeight / 2) / _scale);

    private Point2D Snapped(Point2D p) => Snap > 0 ? new Point2D(Math.Round(p.X / Snap) * Snap, Math.Round(p.Y / Snap) * Snap) : p;

    private int? CornerAt(Point screen)
    {
        for (var i = Points.Count - 1; i >= 0; i--)
            if ((ToScreen(Points[i]) - screen).Length <= Reach) return i;
        return null;
    }

    /// <summary>The side a click is on, to put a corner into: the one after which it goes.</summary>
    private int? SideAt(Point screen)
    {
        var sides = Closed ? Points.Count : Points.Count - 1;
        if (Points.Count < 2) return null;
        for (var i = 0; i < sides; i++)
        {
            var (a, b) = (ToScreen(Points[i]), ToScreen(Points[(i + 1) % Points.Count]));
            var along = b - a;
            var squared = along.LengthSquared;
            if (squared < 1) continue;
            var t = Vector.Multiply(screen - a, along) / squared;
            if (t <= 0.05 || t >= 0.95) continue;
            if ((a + along * t - screen).Length <= Reach - 2) return i;
        }

        return null;
    }

    // ---- what is done to it ------------------------------------------------------------

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        var at = e.GetPosition(this);

        if (CornerAt(at) is { } corner)
        {
            _dragging = corner;
            CaptureMouse();
        }
        else if (SideAt(at) is { } side)
        {
            Points.Insert(side + 1, Snapped(ToModel(at)));
            _dragging = side + 1;
            CaptureMouse();
            Changed();
        }
        else
        {
            Points.Add(Snapped(ToModel(at)));
            Changed();
        }

        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var at = e.GetPosition(this);
        _cursor = Snapped(ToModel(at));
        if (_dragging is { } corner && corner < Points.Count && e.LeftButton == MouseButtonState.Pressed)
        {
            Points[corner] = _cursor.Value;
            Changed();
            return;
        }

        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        _dragging = null;
        ReleaseMouseCapture();
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonDown(e);
        if (CornerAt(e.GetPosition(this)) is not { } corner) return;
        Points.RemoveAt(corner);
        Changed();
        e.Handled = true;
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);

        // Zoomed about the cursor: what is under it stays under it.
        var at = e.GetPosition(this);
        var before = ToModel(at);
        _scale = Math.Clamp(_scale * (e.Delta > 0 ? 1.2 : 1 / 1.2), 1e-4, 100);
        var after = ToModel(at);
        _centre = new Point2D(_centre.X + before.X - after.X, _centre.Y + before.Y - after.Y);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key != Key.Back || Points.Count == 0) return;
        TakeBack();
        e.Handled = true;
    }

    // ---- what is drawn ------------------------------------------------------------------

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        dc.DrawRectangle(Background ?? Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));

        DrawGrid(dc);
        if (FamilyBox is { } family) dc.DrawRectangle(null, _family, new Rect(ToScreen(family.Min), ToScreen(family.Max)));
        if (Box is { } box) dc.DrawRectangle(null, _box, new Rect(ToScreen(box.Min), ToScreen(box.Max)));

        if (Section)
        {
            // Where the path runs through the section.
            var origin = ToScreen(new Point2D(0, 0));
            dc.DrawEllipse(null, _axis, origin, 6, 6);
            Text(dc, "path", new Point(origin.X + 8, origin.Y + 2));
        }

        if (Points.Count >= 2)
        {
            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                context.BeginFigure(ToScreen(Points[0]), Closed && Points.Count >= 3, Closed);
                context.PolyLineTo(Points.Skip(1).Select(ToScreen).ToList(), true, true);
            }

            geometry.Freeze();
            dc.DrawGeometry(Closed && Points.Count >= 3 ? _fill : null, _outline, geometry);
        }

        for (var i = 0; i < Points.Count; i++)
            dc.DrawEllipse(i == 0 ? _first : _handle, null, ToScreen(Points[i]), i == 0 ? 5 : 4, i == 0 ? 5 : 4);

        var said = $"{Axes.Right} →   {Axes.Up} ↑";
        if (_cursor is { } cursor) said += $"     {Number(cursor.X)}, {Number(cursor.Y)}";
        Text(dc, said, new Point(8, ActualHeight - 20));
    }

    private void DrawGrid(DrawingContext dc)
    {
        // In round steps - 10, 20, 50, 100 - fine enough to draw to, coarse enough to see.
        var step = Math.Max(Snap, 1);
        for (var k = 0; step * _scale < 8; k++) step *= k % 3 == 1 ? 2.5 : 2;

        var (topLeft, bottomRight) = (ToModel(new Point(0, 0)), ToModel(new Point(ActualWidth, ActualHeight)));
        for (var x = Math.Floor(topLeft.X / step) * step; x <= bottomRight.X; x += step)
        {
            var pen = Math.Abs(x) < step / 2 ? _axis : Math.Abs(Math.Round(x / (step * 5)) * step * 5 - x) < step / 2 ? _gridMajor : _grid;
            dc.DrawLine(pen, ToScreen(new Point2D(x, topLeft.Y)), ToScreen(new Point2D(x, bottomRight.Y)));
        }

        for (var y = Math.Floor(bottomRight.Y / step) * step; y <= topLeft.Y; y += step)
        {
            var pen = Math.Abs(y) < step / 2 ? _axis : Math.Abs(Math.Round(y / (step * 5)) * step * 5 - y) < step / 2 ? _gridMajor : _grid;
            dc.DrawLine(pen, ToScreen(new Point2D(topLeft.X, y)), ToScreen(new Point2D(bottomRight.X, y)));
        }
    }

    private void Text(DrawingContext dc, string text, Point at) =>
        dc.DrawText(new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, _label,
            VisualTreeHelper.GetDpi(this).PixelsPerDip), at);

    private static string Number(double value) => Math.Round(value, 1).ToString("0.#", CultureInfo.CurrentCulture);
}
