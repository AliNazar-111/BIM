using System.Globalization;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Annotation;

/// <summary>
/// A line style of the project's own, beside the program's six: how heavy its lines are on the
/// paper, what colour, and the dashes they are drawn in - for detail lines, and the edges of filled
/// regions. Its weight and dashes are sized on the paper, so it reads alike at every scale.
/// </summary>
public sealed class CustomLineStyle
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string Name { get; set; } = "Line Style";

    /// <summary>How heavy its lines are on the paper, mm.</summary>
    public double Weight { get; set; } = 0.25;

    /// <summary>Its colour; none, the ink the drawing is drawn in - black on paper.</summary>
    public ColourRgb? Colour { get; set; }

    /// <summary>The dashes its lines are drawn in, on the paper, mm: a dash, a gap, a dash, a gap ... None, drawn whole.</summary>
    public List<double> Dashes { get; } = new();
}

/// <summary>
/// Line styles: the program's six - thin, medium and wide, hidden, centre and overhead - and the
/// project's own, each a weight from the pen sizes drawings are made with, a colour, and a pattern
/// of dashes. Added, changed and deleted each as one step to undo; a style deleted leaves its lines
/// in the program's style nearest it.
/// </summary>
public static class LineStyles
{
    /// <summary>
    /// The pen sizes drawings are made with, mm on the paper: ISO 128-20's series, each about 1.4
    /// times the last, so a drawing reduced from A1 to A3 keeps a pen size it had.
    /// </summary>
    public static readonly IReadOnlyList<double> Weights = new[] { 0.13, 0.18, 0.25, 0.35, 0.5, 0.7, 1.0, 1.4, 2.0 };

    /// <summary>The lightest and heaviest a line style's lines may be, mm on the paper.</summary>
    public const double LightestWeight = 0.05, HeaviestWeight = 5;

    /// <summary>The most dashes and gaps a pattern may have, and the shortest and longest each may be, mm on the paper.</summary>
    public const int MostDashes = 12;

    public const double ShortestDash = 0.1, LongestDash = 50;

    /// <summary>
    /// Patterns to start a style from, each its dashes and gaps in turn on the paper, mm: hidden
    /// lines short dashes, centre lines long and short (chain), overhead long dashes, boundaries
    /// long and two short; a dotted line dots a millimetre apart.
    /// </summary>
    public static readonly IReadOnlyList<(string Name, IReadOnlyList<double> Dashes)> Patterns = new (string, IReadOnlyList<double>)[]
    {
        ("Solid", Array.Empty<double>()),
        ("Dashed", new[] { 3.0, 1.5 }),
        ("Hidden", new[] { 2.0, 1.0 }),
        ("Centre (chain)", new[] { 6.0, 1.0, 1.0, 1.0 }),
        ("Overhead (long dash)", new[] { 6.0, 2.0 }),
        ("Boundary (dash, two dots)", new[] { 6.0, 1.0, 1.0, 1.0, 1.0, 1.0 }),
        ("Long and short dash", new[] { 12.0, 1.5, 3.0, 1.5 }),
        ("Dotted", new[] { 0.25, 1.0 })
    };

    /// <summary>The weight of one of the program's styles on the paper, mm.</summary>
    public static double Weight(DetailLineStyle style) => style switch
    {
        DetailLineStyle.Thin => 0.13,
        DetailLineStyle.Wide => 0.5,
        _ => 0.25
    };

    /// <summary>The dashes of one of the program's styles on the paper, mm; none for a line drawn whole.</summary>
    public static IReadOnlyList<double> Dashes(DetailLineStyle style) => style switch
    {
        DetailLineStyle.Hidden => new[] { 2.0, 1.0 },
        DetailLineStyle.Centre => new[] { 6.0, 1.0, 1.0, 1.0 },
        DetailLineStyle.Overhead => new[] { 6.0, 2.0 },
        _ => Array.Empty<double>()
    };

    public static CustomLineStyle? Find(BimDocument document, Guid? id) =>
        id is { } wanted ? document.LineStyles.FirstOrDefault(style => style.Id == wanted) : null;

    /// <summary>Every style's name, the program's first, for a line's or a region edge's choice.</summary>
    public static IReadOnlyList<string> Names(BimDocument document) =>
        Detailing.LineStyles.Concat(document.LineStyles.Select(style => style.Name)).ToList();

    /// <summary>The name of the style a line is drawn in: the project's where it is one, else the program's.</summary>
    public static string NameOf(BimDocument document, DetailLineStyle style, Guid? custom) =>
        Find(document, custom)?.Name ?? Detailing.Name(style);

    /// <summary>A style picked by name: the project's one so named, or the program's; the program's kept as it was where neither is.</summary>
    public static (DetailLineStyle Style, Guid? Custom) Named(BimDocument document, string name, DetailLineStyle was)
    {
        if (document.LineStyles.FirstOrDefault(style => style.Name == name) is { } custom) return (was, custom.Id);
        var own = Enum.GetValues<DetailLineStyle>().Where(style => Detailing.Name(style) == name).Select(style => (DetailLineStyle?)style).FirstOrDefault();
        return (own ?? was, null);
    }

    /// <summary>
    /// What a line is drawn in, on the paper: its weight, mm; its colour, none for the drawing's ink;
    /// and its dashes, mm.
    /// </summary>
    public static (double Weight, ColourRgb? Colour, IReadOnlyList<double> Dashes) Look(BimDocument? document, DetailLineStyle style, Guid? custom) =>
        document is not null && Find(document, custom) is { } own ? (own.Weight, own.Colour, own.Dashes) : (Weight(style), null, Dashes(style));

    /// <summary>The program's style nearest a style of the project's own: hidden where it is dashed, else thin, medium or wide by its weight.</summary>
    public static DetailLineStyle Nearest(CustomLineStyle style) =>
        style.Dashes.Count > 0 ? DetailLineStyle.Hidden
        : new[] { DetailLineStyle.Thin, DetailLineStyle.Medium, DetailLineStyle.Wide }.MinBy(own => Math.Abs(Math.Log(Weight(own) / Math.Max(style.Weight, 1e-6))));

    /// <summary>A pattern's dashes written as they are typed: "6, 1, 1, 1"; none for a line drawn whole.</summary>
    public static string Format(IEnumerable<double> dashes) =>
        string.Join(", ", dashes.Select(dash => Math.Round(dash, 3).ToString("0.###", CultureInfo.InvariantCulture)));

    /// <summary>
    /// A pattern typed as dashes and gaps in turn, mm on the paper - "6, 1, 1, 1" - or nothing for a
    /// line drawn whole: each between a tenth of a millimetre and 50, an even number of them, a gap
    /// after each dash, twelve at most. Null, with what is wrong, where it is not one.
    /// </summary>
    public static IReadOnlyList<double>? ParseDashes(string? text, out string? problem)
    {
        problem = null;
        var parts = (text ?? string.Empty).Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return Array.Empty<double>();

        var dashes = new List<double>();
        foreach (var part in parts)
        {
            if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && !double.TryParse(part, NumberStyles.Float, CultureInfo.CurrentCulture, out value) || !double.IsFinite(value))
            {
                problem = $"\"{part}\" is not a length in mm.";
                return null;
            }

            if (value < ShortestDash || value > LongestDash)
            {
                problem = $"Each dash and gap is between {ShortestDash} and {LongestDash} mm on the paper: {part} is not.";
                return null;
            }

            dashes.Add(value);
        }

        if (dashes.Count % 2 != 0)
        {
            problem = "A dash, then a gap, in turn: give an even number of lengths.";
            return null;
        }

        if (dashes.Count > MostDashes)
        {
            problem = $"At most {MostDashes} dashes and gaps.";
            return null;
        }

        return dashes;
    }

    /// <summary>Whether lengths will do as a pattern's dashes and gaps: an even number, twelve at most, each a tenth of a millimetre to 50.</summary>
    public static bool AreDashes(IReadOnlyList<double> dashes) =>
        dashes.Count % 2 == 0 && dashes.Count <= MostDashes && dashes.All(dash => double.IsFinite(dash) && dash >= ShortestDash && dash <= LongestDash);

    /// <summary>Whether a weight will do for a line style, mm on the paper.</summary>
    public static bool IsWeight(double weight) => double.IsFinite(weight) && weight >= LightestWeight && weight <= HeaviestWeight;

    /// <summary>A name not taken by the program's styles or another of the project's, numbered on where it is.</summary>
    public static string Free(BimDocument document, string name, CustomLineStyle? self = null)
    {
        name = string.IsNullOrWhiteSpace(name) ? "Line Style" : name.Trim();
        var taken = document.LineStyles.Where(style => !ReferenceEquals(style, self)).Select(style => style.Name).Concat(Detailing.LineStyles)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var free = name;
        for (var i = 2; taken.Contains(free); i++) free = $"{name} {i}";
        return free;
    }

    /// <summary>A style added to the project, as one step to undo; a name already used is numbered on.</summary>
    public static IUndoableCommand Add(BimDocument document, CustomLineStyle style)
    {
        style.Name = Free(document, style.Name);
        return new DelegateCommand("Line Style", () => document.LineStyles.Add(style), () => document.LineStyles.Remove(style));
    }

    /// <summary>
    /// A style changed - its name, weight, colour and dashes - as one step to undo: every line and
    /// region edge drawn in it is drawn so. A name already used is numbered on.
    /// </summary>
    public static IUndoableCommand Change(BimDocument document, CustomLineStyle style, string name, double weight, ColourRgb? colour, IReadOnlyList<double> dashes)
    {
        var before = (style.Name, style.Weight, style.Colour, Dashes: style.Dashes.ToList());
        var after = (Name: Free(document, name, style), Weight: weight, Colour: colour, Dashes: dashes.ToList());
        void Set((string Name, double Weight, ColourRgb? Colour, List<double> Dashes) look)
        {
            (style.Name, style.Weight, style.Colour) = (look.Name, look.Weight, look.Colour);
            style.Dashes.Clear();
            style.Dashes.AddRange(look.Dashes);
        }

        return new DelegateCommand("Change Line Style", () => Set(after), () => Set(before));
    }

    /// <summary>
    /// A style taken out of the project, as one step to undo: the lines and region edges drawn in
    /// it go to the program's style nearest it.
    /// </summary>
    public static IUndoableCommand Remove(BimDocument document, CustomLineStyle style)
    {
        var nearest = Nearest(style);
        var lines = document.All<DetailLine>().Where(line => line.CustomStyleId == style.Id).Select(line => (Line: line, line.Style)).ToList();
        var edges = document.All<FilledRegion>().Where(region => region.OutlineCustomStyleId == style.Id).Select(region => (Region: region, region.OutlineStyle)).ToList();
        var at = document.LineStyles.IndexOf(style);
        return new DelegateCommand("Delete Line Style",
            () =>
            {
                document.LineStyles.Remove(style);
                foreach (var (line, _) in lines) (line.Style, line.CustomStyleId) = (nearest, null);
                foreach (var (region, _) in edges) (region.OutlineStyle, region.OutlineCustomStyleId) = (nearest, null);
            },
            () =>
            {
                document.LineStyles.Insert(Math.Clamp(at, 0, document.LineStyles.Count), style);
                foreach (var (line, was) in lines) (line.Style, line.CustomStyleId) = (was, style.Id);
                foreach (var (region, was) in edges) (region.OutlineStyle, region.OutlineCustomStyleId) = (was, style.Id);
            });
    }

    /// <summary>How many lines and region edges are drawn in a style.</summary>
    public static int Uses(BimDocument document, CustomLineStyle style)
    {
        var (lines, edges) = UsesOf(document, style);
        return lines + edges;
    }

    /// <summary>How many lines, and how many regions' edges, are drawn in a style.</summary>
    public static (int Lines, int Edges) UsesOf(BimDocument document, CustomLineStyle style) =>
        (document.All<DetailLine>().Count(line => line.CustomStyleId == style.Id), document.All<FilledRegion>().Count(region => region.OutlineCustomStyleId == style.Id));

    /// <summary>What is drawn in a style, said: "2 lines and a region's edge", "nothing".</summary>
    public static string Said(BimDocument document, CustomLineStyle style)
    {
        var (lines, edges) = UsesOf(document, style);
        var said = new List<string>();
        if (lines > 0) said.Add(lines == 1 ? "1 line" : $"{lines} lines");
        if (edges > 0) said.Add(edges == 1 ? "a region's edge" : $"{edges} regions' edges");
        return said.Count == 0 ? "nothing" : string.Join(" and ", said);
    }
}
