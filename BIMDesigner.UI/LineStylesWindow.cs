using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BIMDesigner.Core.Annotation;
using BIMDesigner.Core.Materials;

namespace BIMDesigner.UI;

/// <summary>
/// The project's own line styles, beside the program's six: each a weight from the pen sizes
/// drawings are made with, a colour - or the drawing's ink - and a pattern of dashes, sized on the
/// paper. A style picked fills the form, to change it or start another from it. Each change is one
/// step to undo; a style deleted leaves its lines in the program's style nearest it.
/// </summary>
internal sealed class LineStylesWindow : System.Windows.Window
{
    /// <summary>Pixels to a paper millimetre in the samples: twice as large as on the paper, so the finest pen shows.</summary>
    private const double SamplePerMm = 2 * 96 / 25.4;

    private readonly MainWindow _main;
    private readonly ListBox _list = new() { Margin = new Thickness(16, 0, 8, 8), MinHeight = 220 };
    private readonly Border _preview = new() { Width = 200, Height = 44, HorizontalAlignment = HorizontalAlignment.Left, BorderThickness = new Thickness(1), BorderBrush = Brushes.Gray, Margin = new Thickness(0, 0, 0, 8) };
    private readonly TextBox _name = new() { Text = "Line Style", Width = 200 };
    private readonly TextBox _weight = new() { Text = "0.35", Width = 70 };
    private readonly ComboBox _pens = new() { Width = 120, Margin = new Thickness(6, 0, 0, 0) };
    private readonly TextBox _colour = new() { Width = 90 };
    private readonly Border _swatch = new() { Width = 20, Height = 20, BorderThickness = new Thickness(1), BorderBrush = Brushes.Gray, Margin = new Thickness(6, 0, 0, 0) };
    private readonly ComboBox _pattern = new() { Width = 200 };
    private readonly TextBox _dashes = new() { Width = 200 };
    private readonly Button _change;
    private readonly TextBlock _said = new();
    private bool _filling, _refreshing;

    public LineStylesWindow(MainWindow main)
    {
        _main = main;
        DialogLook.Apply(this, "Line Styles", 880, 620);
        MinWidth = 660;
        MinHeight = 480;

        Button Make(string text, string tip, Action click)
        {
            var button = new Button { Content = text, ToolTip = tip, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(10, 4, 10, 4) };
            button.Click += (_, _) => click();
            return button;
        }

        var add = Make("Add", "Make a style of the project's own as the form describes it", () => AddStyle());
        _change = Make("Change", "Give the style picked what the form describes: every line drawn in it changes", () => ChangePicked());
        var delete = Make("Delete", "Take the style picked out of the project: its lines go to the program's style nearest it", () => DeletePicked());
        var close = new Button { Content = "Close", IsCancel = true, IsDefault = true };
        close.Click += (_, _) => Close();

        foreach (var weight in LineStyles.Weights) _pens.Items.Add($"{Number(weight)} mm pen");
        foreach (var (name, _) in LineStyles.Patterns) _pattern.Items.Add(name);
        _pattern.SelectedIndex = 0;

        var form = new StackPanel { Margin = new Thickness(8, 0, 16, 8) };
        form.Children.Add(_preview);
        void Field(string label, FrameworkElement box, string tip)
        {
            box.ToolTip = tip;
            box.HorizontalAlignment = HorizontalAlignment.Left;
            form.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 4, 0, 2), Opacity = 0.8 });
            form.Children.Add(box);
        }

        Field("Name", _name, "What it is called, in a line's Line Style and on the option bar");
        var weightRow = new StackPanel { Orientation = Orientation.Horizontal };
        weightRow.Children.Add(_weight);
        weightRow.Children.Add(_pens);
        _weight.ToolTip = $"How heavy its lines are on the paper, {LineStyles.LightestWeight} to {LineStyles.HeaviestWeight} mm";
        _pens.ToolTip = "The pen sizes drawings are made with, 0.13 to 2.0 mm, each about 1.4 times the last";
        form.Children.Add(new TextBlock { Text = "Weight, mm on the paper", Margin = new Thickness(0, 4, 0, 2), Opacity = 0.8 });
        form.Children.Add(weightRow);
        var colourRow = new StackPanel { Orientation = Orientation.Horizontal };
        colourRow.Children.Add(_colour);
        colourRow.Children.Add(_swatch);
        _colour.ToolTip = "#RRGGBB - #C00000 red, #0050C8 blue - or leave it empty for the ink the drawing is drawn in, black on paper";
        form.Children.Add(new TextBlock { Text = "Colour", Margin = new Thickness(0, 4, 0, 2), Opacity = 0.8 });
        form.Children.Add(colourRow);
        Field("Pattern", _pattern, "A pattern to start from: its dashes are put below, to keep or change");
        Field("Dashes and gaps, mm on the paper", _dashes, "A dash, a gap, a dash, a gap ... - \"6, 1, 1, 1\" is a centre line - or nothing for a line drawn whole");
        var formButtons = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        formButtons.Children.Add(add);
        formButtons.Children.Add(_change);
        form.Children.Add(formButtons);

        var buttons = new WrapPanel { Margin = new Thickness(16, 0, 16, 8) };
        buttons.Children.Add(delete);
        DockPanel.SetDock(buttons, Dock.Top);
        var side = new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        DockPanel.SetDock(side, Dock.Right);

        var root = new DockPanel();
        root.Children.Add(DialogLook.Footer(_said, close));
        root.Children.Add(DialogLook.Intro("Line styles of the project's own, beside the program's: a weight, a colour and the dashes its lines are drawn in, all sized on the paper so they read alike at every scale. "
                                           + "Pick one for a detail line or a filled region's edge in its Properties, or for the Detail Line tool on the option bar. A DWG draws each in a linetype of its name."));
        root.Children.Add(buttons);
        root.Children.Add(side);
        root.Children.Add(_list);
        Content = root;

        _list.SelectionChanged += (_, _) =>
        {
            // Made again after a change, the list keeps what was picked without filling the form over what is typed.
            if (_refreshing) _change.IsEnabled = (_list.SelectedItem as ListBoxItem)?.Tag is CustomLineStyle;
            else FillFrom(_list.SelectedItem as ListBoxItem);
        };
        _pattern.SelectionChanged += (_, _) =>
        {
            if (_filling || _pattern.SelectedIndex < 0) return;
            _dashes.Text = LineStyles.Format(LineStyles.Patterns[_pattern.SelectedIndex].Dashes);
        };
        _pens.SelectionChanged += (_, _) =>
        {
            if (!_filling && _pens.SelectedIndex >= 0) _weight.Text = Number(LineStyles.Weights[_pens.SelectedIndex]);
        };
        foreach (var box in new[] { _colour, _dashes, _name }) box.TextChanged += (_, _) => Preview();
        _weight.TextChanged += (_, _) =>
        {
            // The pen of that size picked beside it, or none where the weight is not a pen's.
            var was = _filling;
            _filling = true;
            _pens.SelectedIndex = double.TryParse(_weight.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var typed)
                ? LineStyles.Weights.Select((pen, index) => (pen, index)).Where(each => Math.Abs(each.pen - typed) < 1e-9).Select(each => each.index).DefaultIfEmpty(-1).First() : -1;
            _filling = was;
            Preview();
        };
        _main.HistoryChanged += OnHistoryChanged;
        Closed += (_, _) => _main.HistoryChanged -= OnHistoryChanged;
    }

    private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private void OnHistoryChanged(object? sender, EventArgs e) => Refresh();

    /// <summary>The list made again from the project: the program's six, then the project's own, the one picked kept picked.</summary>
    internal void Refresh()
    {
        var picked = (_list.SelectedItem as ListBoxItem)?.Tag;
        _refreshing = true;
        _list.Items.Clear();
        foreach (var style in Enum.GetValues<DetailLineStyle>())
        {
            var dashes = LineStyles.Dashes(style);
            _list.Items.Add(Row(style, Sample(LineStyles.Weight(style), null, dashes),
                $"{Detailing.Name(style)}  -  {Number(LineStyles.Weight(style))} mm{(dashes.Count > 0 ? $", dashes {LineStyles.Format(dashes)}" : string.Empty)}; the program's", 0.7));
        }

        foreach (var style in _main.Document.LineStyles)
        {
            var uses = LineStyles.Uses(_main.Document, style);
            _list.Items.Add(Row(style, Sample(style.Weight, style.Colour, style.Dashes),
                $"{style.Name}  -  {Number(style.Weight)} mm{(style.Dashes.Count > 0 ? $", dashes {LineStyles.Format(style.Dashes)}" : string.Empty)}{(style.Colour is { } colour ? $", {colour}" : string.Empty)}; "
                + (uses == 0 ? "not used" : LineStyles.Said(_main.Document, style)), 1));
        }

        foreach (ListBoxItem item in _list.Items)
            if (Equals(item.Tag, picked) || ReferenceEquals(item.Tag, picked)) _list.SelectedItem = item;
        _refreshing = false;
        _change.IsEnabled = (_list.SelectedItem as ListBoxItem)?.Tag is CustomLineStyle;
        var count = _main.Document.LineStyles.Count;
        DialogLook.Say(_said, count == 0 ? "No line styles of the project's own yet: make one with the form." : $"{count} of the project's own.");
        Preview();
    }

    private static ListBoxItem Row(object tag, UIElement sample, string text, double opacity)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(sample);
        row.Children.Add(new TextBlock { Text = text, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Opacity = opacity });
        return new ListBoxItem { Tag = tag, Content = row, Padding = new Thickness(4, 3, 4, 3) };
    }

    /// <summary>A style's line drawn across a white strip, twice the size it is on the paper.</summary>
    private static UIElement Sample(double weight, ColourRgb? colour, IReadOnlyList<double> dashes, double width = 90, double height = 16)
    {
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
            var thickness = Math.Max(0.6, weight * SamplePerMm);
            var brush = new SolidColorBrush(colour is { } c ? Color.FromRgb(c.R, c.G, c.B) : Colors.Black);
            var pen = new Pen(brush, thickness) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
            if (dashes.Count > 0) pen.DashStyle = new DashStyle(dashes.Select(length => length * SamplePerMm / thickness), 0);
            dc.DrawLine(pen, new Point(4, height / 2), new Point(width - 4, height / 2));
        }

        drawing.Freeze();
        return new Image { Source = new DrawingImage(drawing), Width = width, Height = height, Stretch = Stretch.None };
    }

    /// <summary>The form filled from a style picked: the program's or the project's.</summary>
    private void FillFrom(ListBoxItem? item)
    {
        _change.IsEnabled = item?.Tag is CustomLineStyle;
        var (name, weight, colour, dashes) = item?.Tag switch
        {
            CustomLineStyle own => (own.Name, own.Weight, own.Colour, (IReadOnlyList<double>)own.Dashes),
            DetailLineStyle style => (Detailing.Name(style), LineStyles.Weight(style), (ColourRgb?)null, LineStyles.Dashes(style)),
            _ => (null, 0.0, null, Array.Empty<double>())
        };
        if (name is null) return;
        Form(name, Number(weight), colour?.ToString() ?? string.Empty, LineStyles.Format(dashes));
    }

    /// <summary>The form filled in: a name, a weight, a colour - empty for the drawing's ink - and dashes. Internal so tests and the harness can fill it.</summary>
    internal void Form(string name, string weight, string colour, string dashes)
    {
        _filling = true;
        _name.Text = name;
        _weight.Text = weight;
        _colour.Text = colour;
        _dashes.Text = dashes;
        var known = LineStyles.Patterns.Select((pattern, index) => (pattern, index)).FirstOrDefault(each => LineStyles.Format(each.pattern.Dashes) == LineStyles.Format(LineStyles.ParseDashes(dashes, out _) ?? Array.Empty<double>()));
        _pattern.SelectedIndex = known.pattern.Name is null ? -1 : known.index;
        _filling = false;
        Preview();
    }

    /// <summary>What the form describes - weight, colour and dashes - or null with what is wrong, said.</summary>
    private (string Name, double Weight, ColourRgb? Colour, IReadOnlyList<double> Dashes)? Described(bool say)
    {
        var text = (_weight.Text ?? string.Empty).Replace("mm", string.Empty).Trim();
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var weight) && !double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out weight) || !LineStyles.IsWeight(weight))
        {
            if (say) DialogLook.Warn(_said, $"Give a weight between {LineStyles.LightestWeight} and {LineStyles.HeaviestWeight} mm on the paper - 0.13, 0.25, 0.35, 0.5 ...");
            return null;
        }

        ColourRgb? colour = null;
        if (!string.IsNullOrWhiteSpace(_colour.Text))
        {
            if (!ColourRgb.TryParse(_colour.Text.Trim(), out var parsed))
            {
                if (say) DialogLook.Warn(_said, "Give the colour as #RRGGBB - #C00000 is red - or leave it empty for the drawing's ink.");
                return null;
            }

            colour = parsed;
        }

        if (LineStyles.ParseDashes(_dashes.Text, out var problem) is not { } dashes)
        {
            if (say) DialogLook.Warn(_said, problem ?? "Give the dashes and gaps in mm, or nothing for a line drawn whole.");
            return null;
        }

        return (string.IsNullOrWhiteSpace(_name.Text) ? "Line Style" : _name.Text.Trim(), weight, colour, dashes);
    }

    /// <summary>A style of the project's own made as the form describes it, as one step to undo. Internal so tests and the harness can make one.</summary>
    internal CustomLineStyle? AddStyle()
    {
        if (Described(true) is not { } look) return null;
        var style = new CustomLineStyle { Name = look.Name, Weight = look.Weight, Colour = look.Colour };
        style.Dashes.AddRange(look.Dashes);
        Apply(LineStyles.Add(_main.Document, style), $"{style.Name} added: pick it for a detail line, or on the option bar for the Detail Line tool.");
        Pick(style);
        return style;
    }

    /// <summary>The style picked given what the form describes, as one step to undo. Internal so tests and the harness can change one.</summary>
    internal bool ChangePicked()
    {
        if ((_list.SelectedItem as ListBoxItem)?.Tag is not CustomLineStyle style)
        {
            DialogLook.Warn(_said, "Pick a style of the project's own to change: the program's six stay as they are - start one of your own from one.");
            return false;
        }

        if (Described(true) is not { } look) return false;
        var uses = LineStyles.Uses(_main.Document, style);
        Apply(LineStyles.Change(_main.Document, style, look.Name, look.Weight, look.Colour, look.Dashes),
            $"{style.Name} changed{(uses == 0 ? "." : $": {LineStyles.Said(_main.Document, style)} drawn so.")}");
        return true;
    }

    /// <summary>The style picked taken out of the project, as one step to undo. Internal so tests and the harness can delete one.</summary>
    internal bool DeletePicked()
    {
        if ((_list.SelectedItem as ListBoxItem)?.Tag is not CustomLineStyle style)
        {
            DialogLook.Warn(_said, "Pick a style of the project's own to delete.");
            return false;
        }

        var (uses, said, nearest) = (LineStyles.Uses(_main.Document, style), LineStyles.Said(_main.Document, style), LineStyles.Nearest(style));
        Apply(LineStyles.Remove(_main.Document, style),
            $"{style.Name} deleted{(uses == 0 ? "." : $": {said} drawn in it {(uses == 1 ? "goes" : "go")} to {Detailing.Name(nearest)}.")}");
        return true;
    }

    /// <summary>A style picked in the list. Internal so tests and the harness can pick one.</summary>
    internal void Pick(CustomLineStyle style)
    {
        foreach (ListBoxItem item in _list.Items)
            if (ReferenceEquals(item.Tag, style)) _list.SelectedItem = item;
    }

    private void Apply(Core.Documents.Commands.IUndoableCommand command, string said)
    {
        _main.History.Execute(command);
        _main.AfterLineStyles();
        Refresh();
        DialogLook.Say(_said, said);
    }

    /// <summary>The line the form describes, drawn across the preview; the colour's swatch beside its box.</summary>
    private void Preview()
    {
        var look = Described(false);
        _swatch.Background = look?.Colour is { } colour ? new SolidColorBrush(Color.FromRgb(colour.R, colour.G, colour.B)) : Brushes.Transparent;
        _preview.Child = look is { } described
            ? Sample(described.Weight, described.Colour, described.Dashes, _preview.Width - 2, _preview.Height - 2)
            : new TextBlock { Text = "Not a line style yet", Margin = new Thickness(8), Opacity = 0.7 };
    }
}
