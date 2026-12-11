using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.UI.Controls;

/// <summary>
/// Crop regions and scope boxes on the plan (round 228). A plan cropped shows only what is in
/// its box, and only that is picked. Its box, where Crop Region Visible, is drawn round it: a
/// click on its edge picks it, and its corners and sides are dragged to crop the plan larger or
/// smaller, one step to undo each. The Scope Box tool takes two corners of a box over part of
/// the building, drawn on every storey it reaches; a plan set to one is cropped to it.
/// </summary>
public partial class PlanView
{
    private static readonly Pen ScopeBoxPen = Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromRgb(0x7A, 0x5C, 0xC8))), 1.2) { DashStyle = new DashStyle(new double[] { 8, 3, 2, 3 }, 0) });
    private static readonly Pen CropPickedPen = Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromRgb(0x0B, 0x6F, 0xC2))), 1.6) { DashStyle = DashStyles.Dash });

    // The crop's box picked, to drag; the handle being dragged and where the box is going.
    private bool _cropPicked;
    private string? _cropKey;
    private BoundingBox2D? _cropDrag;
    private Point2D? _scopeCorner;

    /// <summary>What the view shows is cropped to: a callout's box, or a plan's crop with Crop View on; null for the whole storey.</summary>
    public BoundingBox2D? CropRegion =>
        Document is null ? null : ActiveCallout is { } callout ? callout.Region : ViewCrops.RegionOf(Document, CurrentView);

    /// <summary>Whether the plan's crop box is picked, its handles shown to drag.</summary>
    public bool CropPicked => _cropPicked;

    private Rect ScreenRect(BoundingBox2D box) =>
        new(ModelToScreen(new Point2D(box.MinX, box.MaxY)), ModelToScreen(new Point2D(box.MaxX, box.MinY)));

    private static bool OutsideBox(BoundingBox2D box, Point2D point) =>
        point.X < box.MinX || point.X > box.MaxX || point.Y < box.MinY || point.Y > box.MaxY;

    private static IEnumerable<(Point2D A, Point2D B)> Edges(BoundingBox2D box)
    {
        var corners = new[] { new Point2D(box.MinX, box.MinY), new Point2D(box.MaxX, box.MinY), new Point2D(box.MaxX, box.MaxY), new Point2D(box.MinX, box.MaxY) };
        for (var i = 0; i < 4; i++) yield return (corners[i], corners[(i + 1) % 4]);
    }

    private bool NearEdge(BoundingBox2D box, Point2D model) => Edges(box).Any(edge => DistanceToSegment(model, edge.A, edge.B) <= 5 / PixelsPerMm);

    // ---- the crop box -----------------------------------------------------------------------

    /// <summary>The plan's own crop box where it is drawn: not a callout's, which is drawn as one.</summary>
    private BoundingBox2D? ShownFrame =>
        Document is not null && ActiveCallout is null && ViewCrops.Shown(Document, CurrentView) ? ViewCrops.FrameOf(Document, CurrentView) : null;

    /// <summary>The plan's crop box picked: the selection let go, its handles shown.</summary>
    private void PickCrop()
    {
        Select(null);
        _cropPicked = true;
        var boxed = Document is not null && ViewCrops.BoxOf(Document, CurrentView) is { } box ? box : null;
        HintChanged?.Invoke(this, boxed is not null
            ? $"Crop region: set to {boxed.Name}, so it is cropped as the box is - drag the box's corners, or set Scope Box to None in Properties to crop it on its own."
            : "Crop region: drag a corner or the middle of a side to crop the plan larger or smaller. Crop View in Properties turns it off.");
        InvalidateVisual();
    }

    private void UnpickCrop()
    {
        if (!_cropPicked) return;
        _cropPicked = false;
        InvalidateVisual();
    }

    /// <summary>The crop box's handles, where it is picked and its own to drag.</summary>
    private IEnumerable<(string Key, Point2D At)> CropHandles() =>
        _cropPicked && ActiveTool == PlanTool.Select && ShownFrame is { } frame && ViewCrops.OwnFrame(Document!, CurrentView)
            ? ViewCrops.Handles(_cropDrag ?? frame)
            : Enumerable.Empty<(string, Point2D)>();

    /// <summary>A press on one of the picked crop box's handles: picked up to drag.</summary>
    private bool BeginCropHandle(Point2D raw)
    {
        var reach = (GripPixelRadius + 2) / PixelsPerMm;
        var handle = CropHandles().Where(handle => handle.At.DistanceTo(raw) <= reach).OrderBy(handle => handle.At.DistanceTo(raw)).Select(handle => handle.Key).FirstOrDefault();
        if (handle is null || ShownFrame is not { } frame) return false;

        (_cropKey, _cropDrag) = (handle, frame);
        _dragging = GripKind.Crop;
        CaptureMouse();
        Cursor = handle.StartsWith("side", StringComparison.Ordinal) ? (handle is "side:0" or "side:2" ? Cursors.SizeNS : Cursors.SizeWE) : Cursors.SizeAll;
        return true;
    }

    /// <summary>The crop box's handle followed to the cursor - snapped as corners are.</summary>
    private void FollowCrop(Point2D raw)
    {
        if (_cropKey is not { } key || ShownFrame is not { } frame) return;
        _cropDrag = ViewCrops.Dragged(frame, key, SnapPoint(raw, null, out _));
        HintChanged?.Invoke(this, $"Cropped to {Core.Units.Metres(_cropDrag.Value.Width, "0.00")} by {Core.Units.Metres(_cropDrag.Value.Height, "0.00")}.");
        InvalidateVisual();
    }

    /// <summary>The end of the crop box's drag: the plan cropped to where it was left, one step to undo.</summary>
    private void EndCrop()
    {
        var (region, frame) = (_cropDrag, ShownFrame);
        (_cropKey, _cropDrag) = (null, null);
        if (Document is null || region is not { } to || frame is not { } from || to == from) { InvalidateVisual(); return; }

        Apply(ViewCrops.Resize(Document, CurrentView, to));
        InvalidateVisual();
    }

    /// <summary>
    /// A whole drag of the plan's crop box by a handle - "corner:0" to "corner:3", "side:0" to
    /// "side:3", as <see cref="ViewCrops.Dragged"/> takes them - to a point, in one go. Public so
    /// it can be driven from tests.
    /// </summary>
    public bool DragCrop(string key, Point2D to)
    {
        if (Document is null || ShownFrame is not { } frame || !ViewCrops.OwnFrame(Document, CurrentView)) return false;
        (_cropKey, _cropDrag) = (key, ViewCrops.Dragged(frame, key, to));
        EndCrop();
        return true;
    }

    /// <summary>What a click at a point picks, cropped as the plan is. Public so it can be driven from tests.</summary>
    public Core.Elements.Element? ElementAt(Point2D model) => HitTest(model);

    /// <summary>A click on the crop box's edge, as the Select tool takes it. Public so it can be driven from tests.</summary>
    public bool ClickCropEdge(Point2D model) => PickCropAt(model);

    /// <summary>A click on the crop box's edge, with nothing else there: the box picked.</summary>
    private bool PickCropAt(Point2D model)
    {
        if (ActiveTool != PlanTool.Select || ShownFrame is not { } frame || !NearEdge(frame, model)) return false;
        PickCrop();
        return true;
    }

    /// <summary>The plan's crop box, dashed, where it is shown; picked, with its handles.</summary>
    private void DrawPlanCrop(DrawingContext dc)
    {
        if (ShownFrame is not { } frame) return;
        var box = _cropDrag ?? frame;
        dc.DrawRectangle(null, _cropPicked ? CropPickedPen : CropPen, ScreenRect(box));
        if (_isPanning) return;
        foreach (var (_, at) in CropHandles())
        {
            var point = ModelToScreen(at);
            dc.DrawRectangle(_gripBrush, _gripPen, new Rect(point.X - 4, point.Y - 4, 8, 8));
        }
    }

    // ---- scope boxes ------------------------------------------------------------------------

    /// <summary>The scope boxes drawn on this plan: those reaching its storey. None in a callout.</summary>
    private IEnumerable<ScopeBox> ScopeBoxesShown() =>
        Document is null || ActiveCallout is not null || ActiveDrafting is not null ? Enumerable.Empty<ScopeBox>() : ScopeBoxes.On(Document, ActiveLevelId);

    /// <summary>The scope boxes whose edge passes near a point.</summary>
    private IEnumerable<ScopeBox> ScopeBoxesAt(Point2D model) => ScopeBoxesShown().Where(box => NearEdge(box.Region, model));

    /// <summary>Each scope box reaching this storey: dashed, with its name over its top left corner. On screen only, never on a sheet.</summary>
    private void DrawScopeBoxes(DrawingContext dc)
    {
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        foreach (var box in ScopeBoxesShown())
        {
            var picked = IsSelected(box);
            var pen = picked ? _selectedPen : ScopeBoxPen;
            var rect = ScreenRect(box.Region);
            dc.DrawRectangle(null, pen, rect);
            var label = new FormattedText(box.Name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, pen.Brush, dpi);
            dc.DrawText(label, new Point(rect.Left + 2, rect.Top - label.Height - 2));
        }
    }

    /// <summary>A click with the Scope Box tool: one corner, then the other. Public so it can be driven from tests.</summary>
    public bool ClickScopeBox(Point2D at)
    {
        if (Document is null || Document.FindLevel(ActiveLevelId) is null) return false;
        if (_scopeCorner is not { } first)
        {
            _scopeCorner = at;
            HintChanged?.Invoke(this, "Now click the corner across from it.");
            InvalidateVisual();
            return true;
        }

        if (Math.Abs(at.X - first.X) < ScopeBoxes.Smallest || Math.Abs(at.Y - first.Y) < ScopeBoxes.Smallest)
        {
            HintChanged?.Invoke(this, $"A scope box is at least {Core.Units.Millimetres(ScopeBoxes.Smallest, "0")} each way: click further from the first corner.");
            return false;
        }

        _scopeCorner = null;
        var (box, command) = ScopeBoxes.Draw(Document, ActiveLevelId, first, at);
        Apply(command);
        Select(box);
        HintChanged?.Invoke(this, $"{box.Name}: over {ScopeBoxes.LevelsSpanned(Document, box)}. Set a plan's Scope Box in its Properties to crop it to the box.");
        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
        return true;
    }

    private bool CancelScopeBox()
    {
        var was = _scopeCorner is not null;
        _scopeCorner = null;
        if (was) InvalidateVisual();
        return was;
    }

    private void DrawScopeBoxPreview(DrawingContext dc)
    {
        if (ActiveTool != PlanTool.ScopeBox || _scopeCorner is not { } first || _cameraHover is not { } at) return;
        dc.DrawRectangle(null, ScopeBoxPen, new Rect(ModelToScreen(first), ModelToScreen(at)));
    }
}
