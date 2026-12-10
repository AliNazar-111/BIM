using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using BIMDesigner.Core;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Geometry;
using Part = BIMDesigner.Core.Views.ComponentModel.Part;

namespace BIMDesigner.UI;

/// <summary>
/// A family's solid sketched: an extrusion's outline, or a sweep's path and its section - seen
/// from above, the front or the right side, in millimetres in the family's own frame, with the
/// solid's box and the family's behind. On OK the solid's box is made the size of what was drawn
/// - for a sweep, of its path - and the sketch kept as fractions of it, so it stretches with it.
/// </summary>
public partial class FamilySketchWindow : System.Windows.Window
{
    private static readonly double[] Snaps = { 0, 1, 5, 10, 25, 50, 100 };

    private readonly ComponentSolid _solid;
    private readonly double _width;
    private readonly double _depth;
    private readonly double _height;
    private Part _box;
    private SketchPlane _plane;
    private List<Point2D> _outline;
    private List<Point2D> _section;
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

        // The outline, or the path, from fractions of the box to millimetres; a section is in millimetres already.
        var (min, max) = InPlane(_plane, _box);
        var fractions = solid.Shape == SolidShape.Sweep ? solid.Path : solid.Profile;
        _outline = fractions.Select(p => new Point2D(min.X + (max.X - min.X) * p.X, min.Y + (max.Y - min.Y) * p.Y)).ToList();
        _section = solid.Shape == SolidShape.Sweep ? solid.Profile.ToList() : new List<Point2D>();

        _loading = true;
        Title = $"Sketch - {solid.Name}";
        PlanePicker.ItemsSource = new[] { "From above", "From the front", "From the right side" };
        PlanePicker.SelectedIndex = (int)_plane;
        SnapPicker.ItemsSource = Snaps.Select(snap => snap == 0 ? "Nothing" : $"{snap:0} mm").ToList();
        SnapPicker.SelectedIndex = 3;
        SweepPanel.Visibility = solid.Shape == SolidShape.Sweep ? Visibility.Visible : Visibility.Collapsed;
        ClosedBox.IsChecked = solid.ClosedPath;
        _loading = false;

        Board.PointsChanged += (_, _) =>
        {
            if (_onSection) _section = Board.Points.ToList();
            else _outline = Board.Points.ToList();
            ShowNumbers();
            Check();
        };
        Show(fit: false);
        Loaded += (_, _) => Board.Fit();
    }

    /// <summary>The solid with its sketch, and its box, as drawn.</summary>
    public ComponentSolid Solid => _solid;

    private bool IsSweep => _solid.Shape == SolidShape.Sweep;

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

    /// <summary>The board showing what is being drawn: the outline or path in the solid's box, or the section round the path.</summary>
    private void Show(bool fit)
    {
        var section = IsSweep && _onSection;
        Board.Section = section;
        Board.Closed = section || !IsSweep || _solid.ClosedPath;
        Board.Axes = section ? ("across the path", "out of the plane") : AxesOf(_plane);
        Board.Box = section ? null : InPlane(_plane, _box);
        Board.FamilyBox = section ? null : InPlane(_plane, new Part(-_width / 2, _width / 2, -_depth / 2, _depth / 2, 0, _height));
        Board.Points.Clear();
        Board.Points.AddRange(section ? _section : _outline);
        if (fit) Board.Fit();
        else Board.InvalidateVisual();

        HowText.Text = section
            ? "The section, round where the path runs: across the path, and out of the plane toward you. Click to add a corner; drag one to move it; right-click it to take it away."
            : "Click to add a corner; click on a side to put one in it. Drag a corner to move it; right-click it to take it away. The wheel zooms. The dashed box is the solid's, the solid one the family's.";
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

        var points = shape == "Circle"
            ? Enumerable.Range(0, section ? 16 : 24).Select(i => 2 * Math.PI * i / (section ? 16 : 24))
                .Select(angle => new Point2D((min.X + max.X) / 2 + (max.X - min.X) / 2 * Math.Cos(angle), (min.Y + max.Y) / 2 + (max.Y - min.Y) / 2 * Math.Sin(angle)))
                .ToList()
            : new List<Point2D> { min, new(max.X, min.Y), max, new(min.X, max.Y) };

        // A path round a shape comes back to its start.
        if (IsSweep && !section)
        {
            _solid.ClosedPath = true;
            ClosedBox.IsChecked = true;
            Board.Closed = true;
        }

        Board.Load(points);
    }

    private void OnTakeBack(object sender, RoutedEventArgs e) => Board.TakeBack();

    private void OnClear(object sender, RoutedEventArgs e) => Board.Load(Array.Empty<Point2D>());

    private void OnFit(object sender, RoutedEventArgs e) => Board.Fit();

    private void ShowNumbers() =>
        NumbersBox.Text = string.Join(Environment.NewLine, Board.Points.Select(p =>
            $"{Math.Round(p.X, 1).ToString("0.#", CultureInfo.CurrentCulture)}, {Math.Round(p.Y, 1).ToString("0.#", CultureInfo.CurrentCulture)}"));

    /// <summary>Corners typed in: across and up, one to a line - or pairs separated by semicolons - in millimetres.</summary>
    public static List<Point2D>? ParseNumbers(string text)
    {
        var points = new List<Point2D>();
        foreach (var line in text.Split(new[] { '\n', '\r', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) return null;
            if (!TryNumber(parts[0], out var x) || !TryNumber(parts[1], out var y)) return null;
            points.Add(new Point2D(x, y));
        }

        return points;

        static bool TryNumber(string text, out double value) =>
            (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
             double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value)) && double.IsFinite(value);
    }

    private void OnApplyNumbers(object sender, RoutedEventArgs e)
    {
        if (ParseNumbers(NumbersBox.Text) is not { } points)
        {
            StatusText.Text = "Each line wants two numbers - across, then up - such as 120, 45.";
            return;
        }

        Board.Load(points);
    }

    // ---- finishing ----------------------------------------------------------------------

    /// <summary>What is wrong with the sketch, said in the status line; none when it can be made.</summary>
    private string? Check()
    {
        var problem = Problem();
        StatusText.Text = problem ?? (IsSweep
            ? $"A path of {_outline.Count} corners{(_solid.ClosedPath ? " coming back to its start" : string.Empty)}, a section of {_section.Count}."
            : $"An outline of {_outline.Count} corners, {Units.FormatArea(Polygon2D.Area(_outline))}.");
        return problem;
    }

    private string? Problem()
    {
        var shape = IsSweep ? _section : _outline;
        var what = IsSweep ? "The section" : "The outline";
        if (shape.Count < 3) return $"{what} wants three corners or more.";
        if (FamilyShapes.Crosses(shape, closed: true)) return $"{what} crosses itself: it must go round once, without its sides crossing.";
        if (Polygon2D.Area(shape) < 1) return $"{what} has no area.";
        if (!IsSweep) return null;

        var closed = _solid.ClosedPath;
        if (_outline.Count < (closed ? 3 : 2)) return closed ? "A path that comes back to its start wants three corners or more." : "The path wants two corners or more.";
        if (FamilyShapes.Crosses(_outline, closed)) return "The path crosses itself.";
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

    /// <summary>The solid given what was drawn: its box made what its outline or path reaches, and the sketch fractions of it.</summary>
    public void Finish()
    {
        var min = new Point2D(_outline.Min(p => p.X), _outline.Min(p => p.Y));
        var max = new Point2D(_outline.Max(p => p.X), _outline.Max(p => p.Y));
        static double Fraction(double value, double from, double to) => to - from < 1e-6 ? 0.5 : (value - from) / (to - from);
        var fractions = _outline.Select(p => new Point2D(Fraction(p.X, min.X, max.X), Fraction(p.Y, min.Y, max.Y))).ToList();

        _solid.Plane = _plane;
        if (IsSweep)
        {
            _solid.Path = fractions;
            _solid.Profile = _section.ToList();
        }
        else
        {
            _solid.Profile = fractions;
        }

        _box = Fitted(_plane, _box, min, max);
        _solid.Place(_box, _width, _depth, _height);
    }
}
