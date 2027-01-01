using System.Windows;
using System.Windows.Media;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;

namespace BIMDesigner.UI.Rendering;

/// <summary>
/// A plan's drawing kept element by element as it was made, each element's own drawing in its place among the rest: so when
/// what is picked changes, only the elements picked or let go are drawn again - in the selection's colour, or out of it - and
/// not the whole storey (round 265). An element whose being picked shows in a drawing not its own - a sweep placed on a wall,
/// drawn with the wall - or outside any element's, is noted: picked or let go, the whole is drawn again.
/// </summary>
public sealed class ElementDrawings
{
    private readonly Dictionary<Guid, List<(DrawingGroup Holder, Action<DrawingContext> Draw)>> _drawn = new();
    private readonly HashSet<DrawingGroup> _holders = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<Guid> _elsewhere = new();

    /// <summary>How many elements have drawings of their own here.</summary>
    public int Count => _drawn.Count;

    internal void Add(Guid element, DrawingGroup holder, Action<DrawingContext> draw)
    {
        if (!_drawn.TryGetValue(element, out var drawings)) _drawn[element] = drawings = new();
        drawings.Add((holder, draw));
        _holders.Add(holder);
    }

    /// <summary>That whether this element is picked was asked while drawing something else, or nothing in particular.</summary>
    internal void AskedElsewhere(Guid element) => _elsewhere.Add(element);

    /// <summary>Whether these elements, picked or let go, can each be drawn again alone: none of them shows being picked anywhere but in its own drawing.</summary>
    public bool CanDrawAgain(IEnumerable<Guid> elements) => !elements.Any(_elsewhere.Contains);

    internal IReadOnlyList<(DrawingGroup Holder, Action<DrawingContext> Draw)> Of(Guid element) =>
        _drawn.TryGetValue(element, out var drawings) ? drawings : Array.Empty<(DrawingGroup, Action<DrawingContext>)>();

    /// <summary>
    /// The drawing made fast, as a drawing shown is best: all of it but the elements' own drawings - which are drawn again in
    /// place - and what holds them. What is inside each of those is made fast as it is drawn.
    /// </summary>
    public void FreezeAround(DrawingGroup drawing)
    {
        if (!Holds(drawing) && drawing.CanFreeze) drawing.Freeze();
    }

    private bool Holds(Drawing drawing)
    {
        if (drawing.IsFrozen || drawing is not DrawingGroup group) return false;
        if (_holders.Contains(group)) return true;

        var holds = false;
        var rest = new List<Drawing>();
        foreach (var child in group.Children)
            if (Holds(child)) holds = true;
            else rest.Add(child);

        if (holds)
            foreach (var child in rest)
                if (child.CanFreeze) child.Freeze();
        return holds;
    }
}

public sealed partial class PlanRenderer
{
    /// <summary>Where the drawing being made is kept element by element, or none: only the plan on screen keeps one.</summary>
    public ElementDrawings? Keeping { get; set; }

    /// <summary>The element whose own drawing is being made, if one is.</summary>
    private Guid? _drawingFor;

    private bool IsSelected(Element element) => IsSelected(element.Id);

    private bool IsSelected(Guid element)
    {
        if (Keeping is { } keeping && _drawingFor != element) keeping.AskedElsewhere(element);
        return _selected.Count > 0 && _selected.Contains(element);
    }

    /// <summary>An element drawn into a drawing of its own, its layer kept on it, for a DWG.</summary>
    private void Layered(DrawingContext dc, Element element, Action<DrawingContext> draw, string? layer = null) =>
        OwnDrawing(dc, element, d => CadLayers.Draw(d, element, draw, layer));

    /// <summary>
    /// One element drawn: where the drawing is kept element by element, into a holder of its own, kept with how it was drawn,
    /// so it can be drawn again alone. Drawn inside another's, it is part of that one's.
    /// </summary>
    private void OwnDrawing(DrawingContext dc, Element element, Action<DrawingContext> draw)
    {
        if (Keeping is not { } keeping || _drawingFor is not null)
        {
            draw(dc);
            return;
        }

        var holder = new DrawingGroup();
        DrawInto(holder, element.Id, draw, default);
        dc.DrawDrawing(holder);
        keeping.Add(element.Id, holder, draw);
    }

    private void DrawInto(DrawingGroup holder, Guid element, Action<DrawingContext> draw, Vector shift)
    {
        _drawingFor = element;
        try
        {
            using var context = holder.Open();
            var moved = shift != default;
            if (moved) context.PushTransform(new TranslateTransform(shift.X, shift.Y));
            draw(context);
            if (moved) context.Pop();
        }
        finally
        {
            _drawingFor = null;
        }

        foreach (var child in holder.Children)
            if (child.CanFreeze) child.Freeze();
    }

    /// <summary>
    /// The elements whose being picked has changed drawn again, each in its place in the drawing kept of them, as they are
    /// picked now - moved by <paramref name="shift"/> from where the view is now to where it was when that drawing was made.
    /// False, and nothing drawn, where one of them shows being picked in a drawing not its own: the whole is to be drawn again.
    /// </summary>
    public bool DrawAgain(ElementDrawings drawings, IReadOnlyCollection<Guid> elements, Vector shift)
    {
        if (Document is null || !drawings.CanDrawAgain(elements)) return false;

        using var joins = WallJoins.TakingPart(Filter);
        using var cache = ModelCache.Begin(Document);
        Keeping = drawings;
        try
        {
            foreach (var element in elements)
                foreach (var (holder, draw) in drawings.Of(element))
                    DrawInto(holder, element, draw, shift);
        }
        finally
        {
            Keeping = null;
        }

        return true;
    }
}
