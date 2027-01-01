using System.Windows;
using System.Windows.Media;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.UI.Controls;

/// <summary>
/// The drawing of the model kept between repaints. Hovering, picking and panning change nothing
/// in the model, so the storey below and this one are drawn again only when something that is
/// drawn has changed: an edit made or undone, an element added or taken away, a refresh asked
/// for, the zoom, the storey, how the plan is shown. Panned, the drawing kept is moved with the
/// view; while something is dragged it is made afresh each time, as it changes. Something picked
/// or let go is drawn again alone, in its place in the drawing kept (round 265).
/// </summary>
public partial class PlanView
{
    /// <summary>Counted up whenever the model may have changed, so the drawing kept of it is made again.</summary>
    private int _modelVersion;

    /// <summary>
    /// The drawing of the model last made, what it was made for, where the model's origin was on the screen then, the
    /// elements' own drawings in it, and what is drawn picked in it.
    /// </summary>
    private (string Key, Point Origin, DrawingGroup Drawing, Rendering.ElementDrawings Pieces, HashSet<Guid> Picked)? _kept;

    /// <summary>How many times the whole drawing of the model has been made: for a test to see a pick draw only what it changed.</summary>
    private int _drawnWhole;

    private UndoStackListener? _historyListener;

    /// <summary>Whether something has been dragged since all was last worked out - what was kept of the rest then is to go.</summary>
    private bool _dragDirty;

    /// <summary>What has been worked out of the model while it has not changed, shared by this storey's drawing and the one under it.</summary>
    private readonly Rendering.ModelMemo _memo = new();

    /// <summary>That the model may have changed: its drawing is made again at the next repaint, and all worked out of it again.</summary>
    private void ModelMayHaveChanged()
    {
        _modelVersion++;
        _kept = null;
        _memo.Clear();
        _lasting?.Dispose();
        _lasting = null;
    }

    /// <summary>What the model's rules work out - a storey's escape walked, a wall's verdict - kept from one drawing to the next as the memo is.</summary>
    private BIMDesigner.Core.Documents.ModelCache? _lasting;

    /// <summary>
    /// The cache that lasts while the model does not change, in use for a while: the plan drawn, a selection's Properties shown, without a
    /// big building's storeys walked again each time (round 122). Forgotten wherever the drawing's memo is.
    /// </summary>
    public IDisposable KeepingModel(BIMDesigner.Core.Documents.BimDocument document)
    {
        if (_lasting is null || !_lasting.Holds(document))
        {
            _lasting?.Dispose();
            _lasting = BIMDesigner.Core.Documents.ModelCache.Lasting(document);
        }

        return BIMDesigner.Core.Documents.ModelCache.Use(_lasting);
    }

    /// <summary>
    /// A reckoning of the model as it now is - an edit's, once the window has followed it - taken on as the one the plan goes on drawing
    /// and showing its selection's Properties from (round 266): not made again, so a big storey's escape walk is not walked a second time
    /// for the doors' checks after every edit and undo. Let go, as the plan's own is, the next time the model may have changed.
    /// </summary>
    public void KeepModel(BIMDesigner.Core.Documents.ModelCache reckoning)
    {
        if (ReferenceEquals(_lasting, reckoning)) return;
        _lasting?.Dispose();
        _lasting = reckoning;
    }

    /// <summary>What the drawing of the model depends on, besides where the view is panned to and what is picked.</summary>
    private string ContentKey()
    {
        var document = Document!;
        var view = CurrentView;
        return string.Join("|",
            _modelVersion, document.Elements.Count, document.Levels.Count, ActiveLevelId, view, PixelsPerMm.ToString("R"), EffectiveDetailLevel, ShowUnderlay,
            _renderer.ShowWallLabels, SketchedElement?.Id, VisualTreeHelper.GetDpi(this).PixelsPerDip, document.ViewSettings.Version,
            document.ProjectInformation.ClearanceStandard, GroundColouring);
    }

    /// <summary>
    /// The model - the storey below, faintly, then this one - drawn as it was last time where
    /// nothing drawn has changed since, moved to where the view is panned to; otherwise drawn again.
    /// </summary>
    private void DrawModel(DrawingContext dc)
    {
        var key = ContentKey();
        var origin = ModelToScreen(new Point2D(0, 0));

        // Something being dragged - a grip, a handle, a stair - changes the model as it goes: drawn
        // as it is, each time - what is worked out of what is dragged worked out again, the rest
        // kept till it is let go, when all is.
        var dragged = IsMouseCaptured && !_isPanning;
        if (dragged)
        {
            _memo.Forget(_selection.Select(element => element.Id).Concat(_handleElement is { } handled ? new[] { handled.Id } : Array.Empty<Guid>()));
            _dragDirty = true;
        }
        else if (_dragDirty)
        {
            // Let go: whatever it moved, all of it worked out again.
            _dragDirty = false;
            _memo.Clear();
            _kept = null;
        }
        (_renderer.Memo, _underlayRenderer.Memo) = (_memo, _memo);
        PrepareRenderer();
        var picked = _selection.Select(element => element.Id).ToHashSet();
        if (!dragged && _kept is { } kept && kept.Key == key && DrawnPicked(kept, picked, origin))
        {
            dc.PushTransform(new TranslateTransform(origin.X - kept.Origin.X, origin.Y - kept.Origin.Y));
            dc.DrawDrawing(kept.Drawing);
            dc.Pop();
            return;
        }

        // Dragged, it is drawn for this once, and nothing of it kept.
        var pieces = new Rendering.ElementDrawings();
        var drawing = new DrawingGroup();
        _drawnWhole++;
        using (var context = drawing.Open())
        {
            DrawUnderlay(context);
            PrepareRenderer();
            _renderer.Keeping = dragged ? null : pieces;
            try { _renderer.DrawContent(context); }
            finally { _renderer.Keeping = null; }
            DrawRemoved(context);
        }

        pieces.FreezeAround(drawing);
        dc.DrawDrawing(drawing);
        _kept = dragged ? null : (key, origin, drawing, pieces, picked);
    }

    /// <summary>
    /// The drawing kept made to show what is picked now: those picked or let go since, drawn again in their places - true,
    /// unless one of them shows being picked in another's drawing, or so many changed that drawing the whole is as quick.
    /// </summary>
    private bool DrawnPicked((string Key, Point Origin, DrawingGroup Drawing, Rendering.ElementDrawings Pieces, HashSet<Guid> Picked) kept, HashSet<Guid> picked, Point origin)
    {
        if (kept.Picked.SetEquals(picked)) return true;

        var changed = new HashSet<Guid>(kept.Picked);
        changed.SymmetricExceptWith(picked);
        if (changed.Count > Math.Max(50, kept.Pieces.Count / 4)) return false;
        if (!_renderer.DrawAgain(kept.Pieces, changed, new Vector(kept.Origin.X - origin.X, kept.Origin.Y - origin.Y))) return false;

        _kept = kept with { Picked = picked };
        return true;
    }

    /// <summary>Listens to an edit history for the model changing through it: done, undone, redone.</summary>
    private sealed class UndoStackListener
    {
        private readonly Core.Documents.Commands.UndoStack _history;
        private readonly EventHandler _changed;

        public UndoStackListener(Core.Documents.Commands.UndoStack history, Action changed)
        {
            _history = history;
            _changed = (_, _) => changed();
            _history.Changed += _changed;
        }

        public void Stop() => _history.Changed -= _changed;
    }
}
