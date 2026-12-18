using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using BIMDesigner.Core.Energy;

namespace BIMDesigner.UI.Controls;

/// <summary>
/// A room's temperature hour by hour over the week round its warmest hour: its operative temperature and the air's outside as lines, and the
/// most it should be by TM59 as a dashed line - the summer's limit, which rises with the weather, and over the nights a bedroom's 26 °C - with
/// what each is in the hour under the pointer.
/// </summary>
public sealed class TemperatureChart : FrameworkElement
{
    /// <summary>The days shown.</summary>
    public const int Days = 7;

    private const double Left = 34, Right = 92, Top = 26, Bottom = 22;

    private DynamicAssessment? _assessment;
    private DynamicRoom? _room;
    private int? _hour;

    /// <summary>The colours a chart is drawn in: the room's line and the outside's, validated apart for the colour-blind on each surface, and the window's own inks.</summary>
    public sealed record Inks(Brush Surface, Brush Text, Brush Muted, Brush Grid, Brush Room, Brush Outside);

    private static Brush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    /// <summary>As a report prints it.</summary>
    public static readonly Inks Paper = new(Brushes.White, Frozen(0x1A, 0x1C, 0x20), Frozen(0x6A, 0x70, 0x78), Frozen(0xE2, 0xE5, 0xE9), Frozen(0x25, 0x7D, 0xE0), Frozen(0xF4, 0x72, 0x30));

    private static readonly Brush DarkRoom = Frozen(0x33, 0x8C, 0xED), DarkOutside = Frozen(0xE7, 0x66, 0x24);

    public TemperatureChart()
    {
        MinHeight = 170;
        Focusable = true;
        ClipToBounds = true;
    }

    /// <summary>A room to draw, of an assessment; none, nothing drawn.</summary>
    public void Show(DynamicAssessment? assessment, DynamicRoom? room)
    {
        (_assessment, _room, _hour) = (assessment, room, null);
        System.Windows.Automation.AutomationProperties.SetName(this, room is null ? "No room picked" : Title(room));
        InvalidateVisual();
    }

    /// <summary>The first hour shown: midnight three days before the day the room is warmest, held within the year.</summary>
    public static int First(DynamicRoom room) => Math.Clamp(room.Warmest.Hour / 24 - 3, 0, 365 - Days) * 24;

    /// <summary>A day of the year, as a sentence has it.</summary>
    public static string Day(int hour, string format = "d MMMM") => new DateTime(2023, 1, 1).AddHours(hour).ToString(format, CultureInfo.CurrentCulture);

    public static string Title(DynamicRoom room) =>
        $"{room.Name}: the week round its warmest hour, {room.Warmest.Temperature.ToString("0.0", CultureInfo.CurrentCulture)} °C at {room.Warmest.Hour % 24:00}:00 on {Day(room.Warmest.Hour)}";

    /// <summary>The most a room should be in an hour, °C, by which of its limits: none in an hour it is not judged.</summary>
    public static IEnumerable<(string Name, double Most)> Limits(DynamicAssessment assessment, DynamicRoom room, int hour)
    {
        if (room.Profile == Tm59Profile.Communal) yield return ("Reported over", Tm59.Corridor);
        else if (room.Checks.Any(check => check.Requirement.StartsWith("Over 26 °C while", StringComparison.Ordinal))) yield return ("Limit", Tm59.Fixed);
        else
        {
            if (hour is >= Tm59.May and < Tm59.October) yield return ("Summer limit", assessment.Limit(hour / 24));
            if (Tm59.Sleeps(room.Profile) && Tm59.Night(hour % 24)) yield return ("Night limit", Tm59.Fixed);
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var area = new Rect(0, 0, ActualWidth, ActualHeight);
        Brush Look(string key) => (Brush)FindResource(key);
        var inks = new Inks(Look("Bg.Field"), Look("Text"), Look("Text.Muted"), Look("Line"), AppTheme.IsLight ? Paper.Room : DarkRoom, AppTheme.IsLight ? Paper.Outside : DarkOutside);
        dc.DrawRectangle(inks.Surface, null, area);
        if (_assessment is not { } assessment || _room is not { } room || ActualWidth < 260 || ActualHeight < 100) return;
        Draw(dc, area, assessment, room, inks, 11, VisualTreeHelper.GetDpi(this).PixelsPerDip, _hour);
    }

    /// <summary>Draws the chart in a rectangle, with the hour under the pointer read out where there is one.</summary>
    public static void Draw(DrawingContext dc, Rect area, DynamicAssessment assessment, DynamicRoom room, Inks inks, double size, double dip, int? hour = null)
    {
        var regular = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var strong = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        FormattedText Text(string text, Brush brush, bool bold = false) => new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, bold ? strong : regular, size, brush, dip);

        var first = First(room);
        const int hours = Days * 24;
        var plot = new Rect(area.X + Left, area.Y + Top, Math.Max(10, area.Width - Left - Right), Math.Max(10, area.Height - Top - Bottom));
        var outside = Enumerable.Range(first, hours).Select(at => assessment.Weather.Year[at].DryBulb).ToArray();
        var inside = Enumerable.Range(first, hours).Select(at => room.Operative[at]).ToArray();
        var limits = Enumerable.Range(first, hours).Select(at => Limits(assessment, room, at).ToArray()).ToArray();
        var low = Math.Floor(Math.Min(outside.Min(), inside.Min()) / 5) * 5;
        var high = Math.Ceiling((Math.Max(Math.Max(outside.Max(), inside.Max()), limits.SelectMany(each => each).Select(each => each.Most).DefaultIfEmpty(low).Max()) + 0.5) / 5) * 5;
        double X(double at) => plot.X + at / hours * plot.Width;
        double Y(double temperature) => plot.Bottom - (temperature - low) / (high - low) * plot.Height;

        // The degrees across, quietly, and the days along.
        var grid = Pen(inks.Grid, 1);
        for (var degrees = low; degrees <= high + 0.01; degrees += 5)
        {
            var y = Math.Round(Y(degrees)) + 0.5;
            dc.DrawLine(grid, new Point(plot.X, y), new Point(plot.Right, y));
            var said = Text($"{degrees:0}", inks.Muted);
            dc.DrawText(said, new Point(plot.X - 6 - said.Width, y - said.Height / 2));
        }

        dc.DrawText(Text("°C", inks.Muted), new Point(area.X + 6, area.Y + 6));
        for (var day = 0; day < Days; day++)
        {
            var said = Text(Day(first + day * 24, "d MMM"), inks.Muted);
            if (said.Width < plot.Width / Days) dc.DrawText(said, new Point(X(day * 24 + 12) - said.Width / 2, plot.Bottom + 5));
            if (day > 0) dc.DrawLine(grid, new Point(Math.Round(X(day * 24)) + 0.5, plot.Bottom), new Point(Math.Round(X(day * 24)) + 0.5, plot.Bottom + 4));
        }

        // The limits, dashed, under the lines: each through the hours it holds.
        var dashed = new Pen(inks.Muted, 1.5) { DashStyle = new DashStyle(new[] { 4.0, 2.7 }, 0) };
        dashed.Freeze();
        var names = limits.SelectMany(each => each.Select(limit => limit.Name)).Distinct().ToList();
        foreach (var name in names)
        {
            Point? from = null;
            for (var at = 0; at < hours; at++)
            {
                if (limits[at].Where(limit => limit.Name == name).Select(limit => (double?)limit.Most).FirstOrDefault() is not { } most)
                {
                    from = null;
                    continue;
                }

                var (start, end) = (new Point(X(at), Y(most)), new Point(X(at + 1), Y(most)));
                if (from is { } before && Math.Abs(before.Y - start.Y) > 0.01) dc.DrawLine(dashed, before, start);

                // Each day's as one line, so its dashes run on.
                var to = at;
                while (to + 1 < hours && (to + 1) % 24 != 0 && limits[to + 1].Any(limit => limit.Name == name && Math.Abs(limit.Most - most) < 1e-9)) to++;
                end = new Point(X(to + 1), end.Y);
                dc.DrawLine(dashed, start, end);
                from = end;
                at = to;
            }
        }

        void Line(double[] values, Brush brush)
        {
            var shape = new StreamGeometry();
            using (var context = shape.Open())
            {
                context.BeginFigure(new Point(X(0.5), Y(values[0])), false, false);
                context.PolyLineTo(Enumerable.Range(1, hours - 1).Select(at => new Point(X(at + 0.5), Y(values[at]))).ToList(), true, true);
            }

            shape.Freeze();
            dc.DrawGeometry(null, Pen(brush, 2), shape);
        }

        Line(outside, inks.Outside);
        Line(inside, inks.Room);

        // What each line is, at its end, kept clear of one another.
        var ends = new List<(string Name, double Y, Brush? Key)> { ("The room", Y(inside[^1]), inks.Room), ("Outside", Y(outside[^1]), inks.Outside) };
        if (limits[^1].Length > 0 || names.Count > 0)
            foreach (var name in names)
            {
                var last = Enumerable.Range(0, hours).Last(at => limits[at].Any(limit => limit.Name == name));
                ends.Add((name, Y(limits[last].First(limit => limit.Name == name).Most), null));
            }

        var lineHeight = size * 1.45;
        var placed = ends.OrderBy(end => end.Y).ToList();
        var tops = new double[placed.Count];
        for (var i = 0; i < placed.Count; i++) tops[i] = Math.Max(placed[i].Y - lineHeight / 2, i == 0 ? area.Y + 2 : tops[i - 1] + lineHeight);
        for (var i = placed.Count - 1; i >= 0; i--) tops[i] = Math.Min(tops[i], (i == placed.Count - 1 ? plot.Bottom + 4 : tops[i + 1]) - lineHeight);
        for (var i = 0; i < placed.Count; i++)
        {
            var middle = tops[i] + lineHeight / 2;
            dc.DrawLine(placed[i].Key is { } key ? Pen(key, 2) : dashed, new Point(plot.Right + 6, middle), new Point(plot.Right + 18, middle));
            dc.DrawText(Text(placed[i].Name, inks.Text), new Point(plot.Right + 22, tops[i]));
        }

        if (hour is not { } under || under < 0 || under >= hours)
        {
            var title = Text(Title(room), inks.Text, true);
            title.MaxTextWidth = Math.Max(50, area.Right - plot.X - 6);
            title.MaxLineCount = 1;
            title.Trimming = TextTrimming.CharacterEllipsis;
            dc.DrawText(title, new Point(plot.X, area.Y + 5));

            // The warmest hour marked.
            var peak = new Point(X(room.Warmest.Hour - first + 0.5), Y(room.Warmest.Temperature));
            if (room.Warmest.Hour >= first && room.Warmest.Hour < first + hours) dc.DrawEllipse(inks.Room, Pen(inks.Surface, 2), peak, 5, 5);
            return;
        }

        // The hour under the pointer: a line down it, a dot on each, and what they are.
        var x = X(under + 0.5);
        dc.DrawLine(Pen(inks.Muted, 1), new Point(x, plot.Y), new Point(x, plot.Bottom));
        dc.DrawEllipse(inks.Outside, Pen(inks.Surface, 2), new Point(x, Y(outside[under])), 5, 5);
        dc.DrawEllipse(inks.Room, Pen(inks.Surface, 2), new Point(x, Y(inside[under])), 5, 5);
        var readout = Text(Read(assessment, room, first + under), inks.Text, true);
        dc.DrawText(readout, new Point(plot.X, area.Y + 5));

        static Pen Pen(Brush brush, double thickness)
        {
            var pen = new Pen(brush, thickness) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            pen.Freeze();
            return pen;
        }
    }

    /// <summary>An hour read out: what the room, the air outside and the limits are in it.</summary>
    public static string Read(DynamicAssessment assessment, DynamicRoom room, int hour)
    {
        static string F(double value) => value.ToString("0.0", CultureInfo.CurrentCulture);
        var limits = string.Concat(Limits(assessment, room, hour).Select(limit => $"   {limit.Name.ToLower(CultureInfo.CurrentCulture)} {F(limit.Most)}"));
        return $"{Day(hour)}, {hour % 24:00}:00   the room {F(room.Operative[hour])} °C   outside {F(assessment.Weather.Year[hour].DryBulb)}{limits}";
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        At(e.GetPosition(this).X);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        PointAt(null);
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_room is null || e.Key is not (Key.Left or Key.Right)) return;
        PointAt(Math.Clamp((_hour ?? _room.Warmest.Hour - First(_room)) + (e.Key == Key.Left ? -1 : 1), 0, Days * 24 - 1));
        e.Handled = true;
    }

    /// <summary>Reads out the hour at a distance across the chart.</summary>
    internal void At(double x)
    {
        var width = ActualWidth - Left - Right;
        PointAt(width > 10 && x >= Left && x <= Left + width ? Math.Clamp((int)((x - Left) / width * Days * 24), 0, Days * 24 - 1) : null);
    }

    private void PointAt(int? hour)
    {
        if (_hour == hour) return;
        _hour = hour;
        InvalidateVisual();
    }
}
