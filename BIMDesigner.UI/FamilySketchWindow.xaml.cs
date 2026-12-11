using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using BIMDesigner.Core;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Geometry;
using Part = BIMDesigner.Core.Views.ComponentModel.Part;

namespace BIMDesigner.UI;

/// <summary>
/// A family's solid sketched: an extrusion's outline and the holes through it, or a sweep's path
/// and its section - seen from above, the front or the right side, in millimetres in the family's
/// own frame, with the solid's box and the family's behind. Any side may be bowed into an arc. On
/// OK the solid's box is made the size of what was drawn - for a sweep, of its path - and the
/// sketch kept as fractions of it, so it stretches with it.
/// </summary>
public partial class FamilySketchWindow : System.Windows.Window
{
    private static readonly double[] Snaps = { 0, 1, 5, 10, 25, 50, 100 };

    /// <summary>A quarter circle's bulge: the tangent of a sixteenth of a turn.</summary>
    private static readonly double Quarter = Math.Tan(Math.PI / 8);

    private readonly ComponentSolid _solid;
    private readonly double _width;
    private readonly double _depth;
    private readonly double _height;
    private Part _box;
    private SketchPlane _plane;
    private SketchLoop _outline;
    private SketchLoop _section;
    private readonly List<SketchLoop> _holes;
    private int _loop = -1;
    private bool _onSection;
    private bool _loading;

    /// <param name="solid">The solid sketched: a copy is changed, and given back by <see cref="Solid"/>.</param>
    /// <param name="box">Where its box is now, millimetres in the family's frame - its formulas worked out.</param>
    public FamilySketchWindow(ComponentSolid solid, Part box, double width, double depth, double height)
    {
        InitializeComponent();
        ScreenFit.Apply(this);

        _solid = solid.Copy();
        (_width, _depth, _height) = (width, depth, height);
        _box = box;
        _plane = solid.Plane;

        // The outline and its holes, or the path, from fractions of the box to millimetres; a section is in millimetres already.
        var (min, max) = InPlane(_plane, _box);
        List<Point2D> Millimetres(IEnumerable<Point2D> fractions) => fractions.Select(p => new Point2D(min.X + (max.X - min.X) * p.X, min.Y + (max.Y - min.Y) * p.Y)).ToList();
        _outline = solid.Shape == SolidShape.Sweep
            ? new SketchLoop { Points = Millimetres(solid.Path), Bulges = solid.PathBulges.ToList() }
            : new SketchLoop { Points = Millimetres(solid.Profile), Bulges = solid.ProfileBulges.ToList() };
        _section = solid.Shape == SolidShape.Sweep
            ? new SketchLoop { Points = solid.Profile.ToList(), Bulges = solid.ProfileBulges.ToList() }
            : new SketchLoop();
        _holes = solid.Shape == SolidShape.Sweep
            ? new List<SketchLoop>()
            : solid.Holes.Select(hole => new SketchLoop { Points = Millimetres(hole.Points), Bulges = hole.Bulges.ToList() }).ToList();

        _loading = true;
        Title = $"Sketch - {solid.Name}";
        PlanePicker.ItemsSource = new[] { "From above", "From the front", "From the right side" };
        PlanePicker.SelectedIndex = (int)_plane;
        SnapPicker.ItemsSource = Snaps.Select(snap => snap == 0 ? "Nothing" : $"{snap:0} mm").ToList();
        SnapPicker.SelectedIndex = 3;
        SweepPanel.Visibility = solid.Shape == SolidShape.Sweep ? Visibility.Visible : Visibility.Collapsed;
        HolesPanel.Visibility = solid.Shape == SolidShape.Sweep ? Visibility.Collapsed : Visibility.Visible;
        ClosedBox.IsChecked = solid.ClosedPath;
        _loading = false;
        ShowLoops();

        Board.PointsChanged += (_, _) =>
        {
            Current.Points = Board.Points.ToList();
            Current.Bulges = Board.Bulges.ToList();
            ShowNumbers();
            Check();
        };
        Show(fit: false);
        Loaded += (_, _) => Board.Fit();
    }

    /// <summary>The solid with its sketch, and its box, as drawn.</summary>
    public ComponentSolid Solid => _solid;

    private bool IsSweep => _solid.Shape == SolidShape.Sweep;

    /// <summary>What is being drawn: a sweep's path or section, or an extrusion's outline or one of its holes.</summary>
    private SketchLoop Current => IsSweep ? (_onSection ? _section : _outline) : _loop >= 0 && _loop < _holes.Count ? _holes[_loop] : _outline;

    private static List<Point2D> Drawn(SketchLoop loop, bool closed = true) => SketchArcs.Expand(loop.Points, loop.Bulges, closed);

    // ---- the plane ----------------------------------------------------------------

    /// <summary>A box in the family's frame seen in a sketch's plane: its corners, to the right and up as it is seen.</summary>
    public static (Point2D Min, Point2D Max) InPlane(SketchPlane plane, Part box) => plane switch
    {
        SketchPlane.Front => (new Point2D(box.From, box.Bottom), new Point2D(box.To, box.Top)),
        SketchPlane.Side => (new Point2D(-box.Front, box.Bottom), new Point2D(-box.Back, box.Top)),
        _ => (new Point2D(box.From, -box.Front), new Point2D(box.To, -box.Back))
    };

    /// <summary>A box made what a sketch's corners reach in its plane, the third way as it was.</summary>
    public static Part Fitted(SketchPlane plane, Part box, Point2D min, Point2D max) => plane switch
    {
        SketchPlane.Front => box with { From = min.X, To = max.X, Bottom = min.Y, Top = max.Y },
        SketchPlane.Side => box with { Front = -min.X, Back = -max.X, Bottom = min.Y, Top = max.Y },
        _ => box with { From = min.X, To = max.X, Front = -min.Y, Back = -max.Y }
    };

    private static (string Right, string Up) AxesOf(SketchPlane plane) => plane switch
    {
        SketchPlane.Front => ("across", "up"),
        SketchPlane.Side => ("back", "up"),
        _ => ("across", "back")
    };

    private void OnPlaneChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || PlanePicker.SelectedIndex < 0) return;
        _plane = (SketchPlane)PlanePicker.SelectedIndex;
        Show(fit: true);
    }

    private void OnPartChanged(object sender, RoutedEventArgs e)
    {
        // Ticked as the window is built, before there is anything to show.
        if (_loading || _solid is null) return;
        _onSection = SectionButton.IsChecked == true;
        Show(fit: true);
    }

    private void OnClosedChanged(object sender, RoutedEventArgs e)
    {
        _solid.ClosedPath = ClosedBox.IsChecked == true;
        Show(fit: false);
    }

    private void OnSnapChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SnapPicker.SelectedIndex >= 0) Board.Snap = Snaps[SnapPicker.SelectedIndex];
    }

    // ---- the holes ----------------------------------------------------------------------

    /// <summary>The outline and its holes listed to pick which is drawn.</summary>
    private void ShowLoops()
    {
        _loading = true;
        LoopPicker.ItemsSource = new[] { "The outline" }.Concat(_holes.Select((_, i) => $"Hole {i + 1}")).ToList();
        LoopPicker.SelectedIndex = _loop + 1;
        RemoveHoleButton.IsEnabled = _loop >= 0;
        _loading = false;
    }

    private void OnLoopPicked(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LoopPicker.SelectedIndex < 0) return;
        _loop = LoopPicker.SelectedIndex - 1;
        RemoveHoleButton.IsEnabled = _loop >= 0;
        Show(fit: false);
    }

    /// <summary>A hole put through the outline: a rectangle a third the size of its box, in its middle, to be drawn as wanted.</summary>
    private void OnAddHole(object sender, RoutedEventArgs e)
    {
        var (min, max) = Middle(InPlane(_plane, _box));
        _holes.Add(new SketchLoop { Points = new List<Point2D> { min, new(max.X, min.Y), max, new(min.X, max.Y) }, Bulges = new List<double> { 0, 0, 0, 0 } });
        _loop = _holes.Count - 1;
        ShowLoops();
        Show(fit: false);
    }

    private void OnRemoveHole(object sender, RoutedEventArgs e)
    {
        if (_loop < 0 || _loop >= _holes.Count) return;
        _holes.RemoveAt(_loop);
        _loop = -1;
        ShowLoops();
        Show(fit: false);
    }

    /// <summary>The middle third of a box, each way.</summary>
    private static (Point2D Min, Point2D Max) Middle((Point2D Min, Point2D Max) box)
    {
        var (w, h) = (box.Max.X - box.Min.X, box.Max.Y - box.Min.Y);
        return (new Point2D(box.Min.X + w / 3, box.Min.Y + h / 3), new Point2D(box.Max.X - w / 3, box.Max.Y - h / 3));
    }

    /// <summary>The board showing what is being drawn: the outline, a hole or path in the solid's box, or the section round the path.</summary>
    private void Show(bool fit)
    {
        var section = IsSweep && _onSection;
        Board.Section = section;
        Board.Closed = section || !IsSweep || _solid.ClosedPath;
        Board.Axes = section ? ("across the path", "out of the plane") : AxesOf(_plane);
        Board.Box = section ? null : InPlane(_plane, _box);
        Board.FamilyBox = section ? null : InPlane(_plane, new Part(-_width / 2, _width / 2, -_depth / 2, _depth / 2, 0, _height));

        // An extrusion's other loops behind: the outline a hole is in, the holes the outline has.
        Board.Others.Clear();
        if (!IsSweep)
            Board.Others.AddRange(new[] { _outline }.Concat(_holes).Where(loop => loop != Current && loop.Points.Count >= 2).Select(loop => (IReadOnlyList<Point2D>)Drawn(loop)));

        var current = Current;
        Board.Points.Clear();
        Board.Points.AddRange(current.Points);
        Board.Bulges.Clear();
        Board.Bulges.AddRange(current.Bulges);
        if (fit) Board.Fit();
        else Board.InvalidateVisual();

        const string bow = " Drag the small square in the middle of a side to bow it into an arc; right-click it to make the side straight again.";
        HowText.Text = section
            ? "The section, round where the path runs: across the path, and out of the plane toward you. Click to add a corner; drag one to move it; right-click it to take it away." + bow
            : "Click to add a corner; click on a side to put one in it. Drag a corner to move it; right-click it to take it away." + bow +
              " The wheel zooms. The dashed box is the solid's, the solid one the family's.";
        ShowNumbers();
        Check();
    }

    // ---- shapes and numbers ------------------------------------------------------------

    private void OnShape(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string shape }) return;

        var section = IsSweep && _onSection;
        var (min, max) = section ? (new Point2D(-20, -20), new Point2D(20, 20)) : InPlane(_plane, _box);
        if (max.X - min.X < 1 || max.Y - min.Y < 1)
        {
            // A box flat one way - a straight sweep's - gives a shape a fifth of the family's size.
            var (familyMin, familyMax) = InPlane(_plane, new Part(-_width / 2, _width / 2, -_depth / 2, _depth / 2, 0, _height));
            (min, max) = (new Point2D(familyMin.X * 0.4, familyMin.Y + (familyMax.Y - familyMin.Y) * 0.3), new Point2D(familyMax.X * 0.4, familyMin.Y + (familyMax.Y - familyMin.Y) * 0.7));
        }

        // A hole starts in the middle of its outline's box.
        if (!IsSweep && _loop >= 0) (min, max) = Middle((min, max));

        List<Point2D> points;
        List<double> bulges;
        if (shape == "Circle")
        {
            // A true circle, as big as fits: four quarter arcs, a corner at each end of it across and up.
            var (x, y, r) = ((min.X + max.X) / 2, (min.Y + max.Y) / 2, Math.Min(max.X - min.X, max.Y - min.Y) / 2);
            points = new List<Point2D> { new(x + r, y), new(x, y + r), new(x - r, y), new(x, y - r) };
            bulges = new List<double> { Quarter, Quarter, Quarter, Quarter };
        }
        else
        {
            points = new List<Point2D> { min, new(max.X, min.Y), max, new(min.X, max.Y) };
            bulges = new List<double> { 0, 0, 0, 0 };
        }

        // A path round a shape comes back to its start.
        if (IsSweep && !section)
        {
            _solid.ClosedPath = true;
            ClosedBox.IsChecked = true;
            Board.Closed = true;
        }

        Board.Load(points, bulges);
    }

    private void OnTakeBack(object sender, RoutedEventArgs e) => Board.TakeBack();

    private void OnClear(object sender, RoutedEventArgs e) => Board.Load(Array.Empty<Point2D>());

    private void OnFit(object sender, RoutedEventArgs e) => Board.Fit();

    /// <summary>Which way is out of a loop, to its sides' right plus: one going round anticlockwise has its outside on the right.</summary>
    private static double Outward(IReadOnlyList<Point2D> corners, bool closed) => !closed || Polygon2D.SignedArea(corners) >= -1e-9 ? 1 : -1;

    private void ShowNumbers()
    {
        var (points, bulges, closed) = (Board.Points, Board.Bulges, Board.Closed);
        var outward = Outward(points, closed);
        NumbersBox.Text = string.Join(Environment.NewLine, points.Select((p, i) =>
        {
            var said = $"{Number(p.X)}, {Number(p.Y)}";
            var bulge = SketchArcs.BulgeOf(bulges, i);
            var side = closed || i < points.Count - 1;
            return bulge == 0 || !side ? said : $"{said}, {Number(outward * SketchArcs.Sagitta(p, points[(i + 1) % points.Count], bulge))}";
        }));
    }

    // Written with a point whatever the computer's own way, for the comma here parts the numbers; to a hundredth of a
    // millimetre, so that numbers shown and used again unchanged leave the sketch as it was.
    private static string Number(double value) => Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>
    /// Corners typed in: across and up, one to a line - or pairs separated by semicolons - in
    /// millimetres; and a third number for a side bowed into an arc, how far the middle of the side
    /// to the next corner stands out from the straight: out of the outline plus, into it minus.
    /// </summary>
    public static List<(Point2D Point, double Sagitta)>? ParseCorners(string text)
    {
        var corners = new List<(Point2D, double)>();
        foreach (var line in text.Split(new[] { '\n', '\r', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length is not (2 or 3)) return null;
            if (!TryNumber(parts[0], out var x) || !TryNumber(parts[1], out var y)) return null;
            var sagitta = 0.0;
            if (parts.Length == 3 && !TryNumber(parts[2], out sagitta)) return null;
            corners.Add((new Point2D(x, y), sagitta));
        }

        return corners;

        static bool TryNumber(string text, out double value) =>
            (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
             double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value)) && double.IsFinite(value);
    }

    /// <summary>The corners typed in, as <see cref="ParseCorners"/> reads them, without how their sides bow.</summary>
    public static List<Point2D>? ParseNumbers(string text) => ParseCorners(text)?.Select(corner => corner.Point).ToList();

    /// <summary>Corners typed in made bulges: a side's sagitta out of the loop made how much it bows to the right as it runs.</summary>
    public static List<double> BulgesOf(IReadOnlyList<(Point2D Point, double Sagitta)> corners, bool closed)
    {
        var points = corners.Select(corner => corner.Point).ToList();
        var outward = Outward(points, closed);
        return corners.Select((corner, i) => closed || i < corners.Count - 1
            ? SketchArcs.FromSagitta(corner.Point, points[(i + 1) % points.Count], outward * corner.Sagitta)
            : 0).ToList();
    }

    private void OnApplyNumbers(object sender, RoutedEventArgs e)
    {
        if (ParseCorners(NumbersBox.Text) is not { } corners)
        {
            StatusText.Text = "Each line wants two numbers - across, then up - such as 120, 45; or three, the third how far the side to the next corner bows out, mm.";
            return;
        }

        if (!Board.Closed && corners.Count > 0 && corners[^1].Sagitta != 0)
        {
            StatusText.Text = "A path's last corner starts no side, so it has nothing to bow: put the third number on the corner the side runs from.";
            return;
        }

        Board.Load(corners.Select(corner => corner.Point), BulgesOf(corners, Board.Closed));
    }

    // ---- finishing ----------------------------------------------------------------------

    /// <summary>What is wrong with the sketch, said in the status line; none when it can be made.</summary>
    private string? Check()
    {
        var problem = Problem();
        if (problem is not null)
        {
            StatusText.Text = problem;
            return problem;
        }

        static string Arcs(SketchLoop loop) => loop.Bulges.Count(bulge => bulge != 0) switch { 0 => string.Empty, 1 => ", 1 side an arc", var n => $", {n} sides arcs" };
        if (IsSweep)
        {
            StatusText.Text = $"A path of {_outline.Points.Count} corners{Arcs(_outline)}{(_solid.ClosedPath ? " coming back to its start" : string.Empty)}, a section of {_section.Points.Count}{Arcs(_section)}.";
            return null;
        }

        var area = Polygon2D.Area(Drawn(_outline)) - _holes.Sum(hole => Polygon2D.Area(Drawn(hole)));
        var holes = _holes.Count switch { 0 => string.Empty, 1 => ", 1 hole through it", var n => $", {n} holes through it" };
        StatusText.Text = $"An outline of {_outline.Points.Count} corners{Arcs(_outline)}{holes}: {Units.FormatArea(area)}.";
        return null;
    }

    private string? Problem()
    {
        var shape = IsSweep ? _section : _outline;
        var what = IsSweep ? "The section" : "The outline";
        var drawn = Drawn(shape);
        var arcs = SketchArcs.AnyArc(shape.Bulges);
        if (shape.Points.Count < (arcs ? 2 : 3) || drawn.Count < 3) return $"{what} wants three corners or more - or two, with a side bowed.";
        if (FamilyShapes.Crosses(drawn, closed: true)) return $"{what} crosses itself: it must go round once, without its sides crossing.";
        if (Polygon2D.Area(drawn) < 1) return $"{what} has no area.";
        if (!IsSweep) return SketchArcs.HoleProblem(drawn, _holes.Select(hole => (IReadOnlyList<Point2D>)Drawn(hole)).ToList());

        var closed = _solid.ClosedPath;
        if (_outline.Points.Count < (closed ? 3 : 2)) return closed ? "A path that comes back to its start wants three corners or more." : "The path wants two corners or more.";
        if (FamilyShapes.Crosses(Drawn(_outline, closed), closed)) return "The path crosses itself.";
        return null;
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        if (Check() is { } problem)
        {
            MessageBox.Show(this, problem, Title, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        Finish();
        DialogResult = true;
    }

    /// <summary>
    /// The solid given what was drawn: its box made what its outline or path reaches - its arcs
    /// with it - and the sketch fractions of it, its holes too, each side's bow kept.
    /// </summary>
    public void Finish()
    {
        var reach = Drawn(_outline, !IsSweep || _solid.ClosedPath);
        var min = new Point2D(reach.Min(p => p.X), reach.Min(p => p.Y));
        var max = new Point2D(reach.Max(p => p.X), reach.Max(p => p.Y));
        static double Fraction(double value, double from, double to) => to - from < 1e-6 ? 0.5 : (value - from) / (to - from);
        List<Point2D> Fractions(IEnumerable<Point2D> points) => points.Select(p => new Point2D(Fraction(p.X, min.X, max.X), Fraction(p.Y, min.Y, max.Y))).ToList();
        static List<double> Bulges(SketchLoop loop) => loop.Points.Select((_, i) => SketchArcs.BulgeOf(loop.Bulges, i)).ToList();

        _solid.Plane = _plane;
        if (IsSweep)
        {
            (_solid.Path, _solid.PathBulges) = (Fractions(_outline.Points), Bulges(_outline));
            (_solid.Profile, _solid.ProfileBulges) = (_section.Points.ToList(), Bulges(_section));
            _solid.Holes = new List<SketchLoop>();
        }
        else
        {
            (_solid.Profile, _solid.ProfileBulges) = (Fractions(_outline.Points), Bulges(_outline));
            _solid.Holes = _holes.Where(hole => hole.Points.Count >= 2).Select(hole => new SketchLoop { Points = Fractions(hole.Points), Bulges = Bulges(hole) }).ToList();
            _solid.PathBulges = new List<double>();
        }

        _box = Fitted(_plane, _box, min, max);
        _solid.Place(_box, _width, _depth, _height);
    }
}
