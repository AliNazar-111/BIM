using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Sheets;

namespace BIMDesigner.Core.Views;

/// <summary>
/// A plan's crop: the box it is cut down to, whether it is cut down to it (Crop View), and
/// whether the box is drawn round it on screen (Crop Region Visible). Turned off, the box is
/// kept, to come back to when it is turned on again.
/// </summary>
public sealed record ViewCrop(BoundingBox2D Region, bool Active = true, bool Shown = true);

/// <summary>
/// Crop regions on plans (specification section 6.1). A plan cropped shows only what is inside
/// its box - on screen, and on a sheet, where its viewport is as big as the box at its scale. A
/// plan set to a scope box is cropped to the box, wherever the box is moved to.
///
/// Floor, ceiling, services and area plans each have a crop of their own. A callout is cropped
/// to its own box already.
/// </summary>
public static class ViewCrops
{
    /// <summary>The smallest a crop is, mm each way: a metre, the least a view is drawn as.</summary>
    public const double Smallest = 1000;

    /// <summary>Whether a view is cropped here: a plan of a storey.</summary>
    public static bool Croppable(ViewReference view) => view.Kind == ViewKind.FloorPlan && view.TargetId != Guid.Empty;

    /// <summary>The scope box a plan is set to, where it is still there and reaches the plan's storey.</summary>
    public static ScopeBox? BoxOf(BimDocument document, ViewReference view) =>
        Croppable(view) && document.ViewSettings.ScopeBoxOf(view) is { } id && document.FindElement(id) is ScopeBox box && ScopeBoxes.Spans(document, box, view.TargetId)
            ? box
            : null;

    /// <summary>A plan's crop box, cropping or not: its scope box's where it is set to one, otherwise its own; null where it has none.</summary>
    public static BoundingBox2D? FrameOf(BimDocument document, ViewReference view)
    {
        if (!Croppable(view) || document.ViewSettings.CropOf(view) is not { } crop) return null;
        return BoxOf(document, view)?.Region ?? crop.Region;
    }

    /// <summary>What a plan is cropped to: its crop box with Crop View on; null where the whole storey shows.</summary>
    public static BoundingBox2D? RegionOf(BimDocument document, ViewReference view) =>
        document.ViewSettings.CropOf(view) is { Active: true } ? FrameOf(document, view) : null;

    /// <summary>Whether a plan's crop box is drawn round it on screen. Never on a sheet.</summary>
    public static bool Shown(BimDocument document, ViewReference view) =>
        document.ViewSettings.CropOf(view) is { Shown: true } && FrameOf(document, view) is not null;

    /// <summary>Whether a plan's crop box is its own, to drag: not a scope box's, which is moved as the box.</summary>
    public static bool OwnFrame(BimDocument document, ViewReference view) =>
        FrameOf(document, view) is not null && BoxOf(document, view) is null;

    /// <summary>Why a plan cannot be cropped to a box; null where it can.</summary>
    public static string? Refusal(ViewReference view, BoundingBox2D region)
    {
        if (!Croppable(view)) return "Only a plan is cropped: a callout is cropped to its own box.";
        if (region.IsEmpty || !double.IsFinite(region.MinX) || !double.IsFinite(region.MinY) || !double.IsFinite(region.MaxX) || !double.IsFinite(region.MaxY))
            return "A crop is a box with a size.";
        if (region.Width < Smallest - 1e-6 || region.Height < Smallest - 1e-6)
            return $"A crop is at least {Units.Millimetres(Smallest, "0")} each way.";
        return null;
    }

    /// <summary>
    /// Crop View turned on or off. Turned on with no box yet, the plan is cropped round all it
    /// shows - and refused, an <see cref="ArgumentException"/>, where it shows nothing yet.
    /// </summary>
    public static IUndoableCommand Crop(BimDocument document, ViewReference view, bool on)
    {
        var crop = document.ViewSettings.CropOf(view);
        if (crop is null && on)
        {
            var whole = ViewExtent.Whole(document, view);
            if (whole.IsEmpty)
                throw new ArgumentException($"There is nothing on {view.TitleIn(document)} to crop round yet: draw something first, or set it to a scope box.", nameof(view));
            crop = new ViewCrop(whole.OrAtLeast(Smallest));
        }

        return new SetViewCropCommand(document, view, crop is null ? null : crop with { Active = on }, "Crop View");
    }

    /// <summary>Crop Region Visible turned on or off: the box drawn round the plan on screen, or not.</summary>
    public static IUndoableCommand Show(BimDocument document, ViewReference view, bool shown)
    {
        if (document.ViewSettings.CropOf(view) is not { } crop)
            throw new ArgumentException($"{view.TitleIn(document)} has no crop region to show: turn Crop View on first.", nameof(view));
        return new SetViewCropCommand(document, view, crop with { Shown = shown }, "Crop Region Visible");
    }

    /// <summary>A plan's crop box made another: the same box dragged at a corner or a side.</summary>
    public static IUndoableCommand Resize(BimDocument document, ViewReference view, BoundingBox2D region)
    {
        var crop = document.ViewSettings.CropOf(view) ?? new ViewCrop(region);
        return new SetViewCropCommand(document, view, crop with { Region = region }, "Crop Region");
    }

    /// <summary>
    /// Where a crop box's corner or side goes when dragged to a point: the side or corner across
    /// from it stays, and the box is never smaller than <see cref="Smallest"/>. Corners are
    /// numbered round from the bottom left, 0 to 3; sides 0 to 3 are the bottom, right, top and
    /// left.
    /// </summary>
    public static BoundingBox2D Dragged(BoundingBox2D region, string key, Point2D to)
    {
        var (minX, minY, maxX, maxY) = (region.MinX, region.MinY, region.MaxX, region.MaxY);
        void Left(double x) => minX = Math.Min(x, maxX - Smallest);
        void Right(double x) => maxX = Math.Max(x, minX + Smallest);
        void Bottom(double y) => minY = Math.Min(y, maxY - Smallest);
        void Top(double y) => maxY = Math.Max(y, minY + Smallest);

        switch (key)
        {
            case "corner:0": Left(to.X); Bottom(to.Y); break;
            case "corner:1": Right(to.X); Bottom(to.Y); break;
            case "corner:2": Right(to.X); Top(to.Y); break;
            case "corner:3": Left(to.X); Top(to.Y); break;
            case "side:0": Bottom(to.Y); break;
            case "side:1": Right(to.X); break;
            case "side:2": Top(to.Y); break;
            case "side:3": Left(to.X); break;
        }

        return new BoundingBox2D(minX, minY, maxX, maxY);
    }

    /// <summary>A crop box's handles: its corners, then the middle of each side, keyed as <see cref="Dragged"/> takes them.</summary>
    public static IEnumerable<(string Key, Point2D At)> Handles(BoundingBox2D region)
    {
        yield return ("corner:0", new Point2D(region.MinX, region.MinY));
        yield return ("corner:1", new Point2D(region.MaxX, region.MinY));
        yield return ("corner:2", new Point2D(region.MaxX, region.MaxY));
        yield return ("corner:3", new Point2D(region.MinX, region.MaxY));
        yield return ("side:0", new Point2D(region.Centre.X, region.MinY));
        yield return ("side:1", new Point2D(region.MaxX, region.Centre.Y));
        yield return ("side:2", new Point2D(region.Centre.X, region.MaxY));
        yield return ("side:3", new Point2D(region.MinX, region.Centre.Y));
    }
}

/// <summary>Sets a plan's crop - its box, Crop View and Crop Region Visible - or with null takes it off.</summary>
public sealed class SetViewCropCommand : IUndoableCommand
{
    private readonly BimDocument _document;
    private readonly ViewReference _view;
    private readonly ViewCrop? _old;
    private readonly ViewCrop? _new;

    /// <summary>A box a plan cannot be cropped to is refused: see <see cref="ViewCrops.Refusal"/>.</summary>
    public SetViewCropCommand(BimDocument document, ViewReference view, ViewCrop? crop, string name = "Crop Region")
    {
        if (crop is { } set && ViewCrops.Refusal(view, set.Region) is { } refusal) throw new ArgumentException(refusal, nameof(crop));
        (_document, _view, _new, Name) = (document, view, crop, name);
        _old = document.ViewSettings.CropOf(view);
    }

    public string Name { get; }

    public void Redo() => _document.ViewSettings.SetCrop(_view, _new);

    public void Undo() => _document.ViewSettings.SetCrop(_view, _old);
}

/// <summary>
/// Sets the scope box a plan is cropped to, or none. Set to one, the plan is cropped to the box
/// - Crop View turned on. Taken off, the plan keeps its crop where the box was.
/// </summary>
public sealed class SetViewScopeBoxCommand : IUndoableCommand
{
    private readonly BimDocument _document;
    private readonly ViewReference _view;
    private readonly Guid? _oldBox;
    private readonly Guid? _newBox;
    private readonly ViewCrop? _oldCrop;
    private readonly ViewCrop? _newCrop;

    /// <summary>A box that is not there, or does not reach the plan's storey, is refused: an <see cref="ArgumentException"/>.</summary>
    public SetViewScopeBoxCommand(BimDocument document, ViewReference view, Guid? box)
    {
        if (!ViewCrops.Croppable(view)) throw new ArgumentException("Only a plan is set to a scope box.", nameof(view));
        _oldCrop = document.ViewSettings.CropOf(view);
        if (box is { } id)
        {
            if (document.FindElement(id) is not ScopeBox scope) throw new ArgumentException("There is no such scope box.", nameof(box));
            if (!ScopeBoxes.Spans(document, scope, view.TargetId))
                throw new ArgumentException($"{scope.Name} does not reach {document.FindLevel(view.TargetId)?.Name ?? "this storey"}: make it taller, or draw one there.", nameof(box));
            _newCrop = (_oldCrop ?? new ViewCrop(scope.Region)) with { Region = scope.Region, Active = true };
        }
        else
            _newCrop = ViewCrops.BoxOf(document, view) is { } was ? (_oldCrop ?? new ViewCrop(was.Region)) with { Region = was.Region } : _oldCrop;

        (_document, _view, _newBox) = (document, view, box);
        _oldBox = document.ViewSettings.ScopeBoxOf(view);
    }

    public string Name => "Scope Box";

    public void Redo()
    {
        _document.ViewSettings.SetScopeBox(_view, _newBox);
        _document.ViewSettings.SetCrop(_view, _newCrop);
    }

    public void Undo()
    {
        _document.ViewSettings.SetScopeBox(_view, _oldBox);
        _document.ViewSettings.SetCrop(_view, _oldCrop);
    }
}
