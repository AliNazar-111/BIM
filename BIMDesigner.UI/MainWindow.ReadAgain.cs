using System.Windows;
using System.Windows.Controls;
using BIMDesigner.Core.Annotation;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Sheets;
using BIMDesigner.Core.Views;

namespace BIMDesigner.UI;

/// <summary>
/// The same project read again - shared, synchronised, or the others' changes reloaded - with what was open on it
/// kept, as a project opened in its place does not keep it: the views open and their tabs, the plan, section and sheet
/// framed as they were, the 3D view looked through from where it was left, the plan windows, the component library and
/// Compare, what was picked, and the types the tools put in. Each is found again by its id, for the reading is new objects
/// throughout; what the others have taken away since is put away with it.
/// </summary>
public partial class MainWindow
{
    /// <summary>What was open on the project before it was read again, by id; the rest the views hold themselves.</summary>
    private sealed record ViewsOpen(
        Guid LevelId,
        Guid? PlanCallout,
        IReadOnlyList<Guid> Picked,
        IReadOnlyList<(ComboBox Picker, string? Key)> Picks,
        IReadOnlyList<Guid> ToolTypes,
        WallLocationLine LocationLine,
        Rect? Library);

    /// <summary>What is open now, to be opened again on the project read again.</summary>
    private ViewsOpen ViewsNowOpen() => new(
        Plan.ActiveLevelId,
        Plan.ActiveCallout?.Id,
        Plan.SelectedElements.Select(element => element.Id).ToList(),
        OptionPickers().Select(picker => (picker, KeyOf(picker.SelectedItem))).ToList(),
        KeptToolTypes().Select(type => type.Get()).ToList(),
        Plan.ActiveLocationLine,
        _library is { IsLoaded: true } library ? new Rect(library.Left, library.Top, library.ActualWidth, library.ActualHeight) : null);

    /// <summary>The pickers on the option bar that a project taken in starts afresh.</summary>
    private ComboBox[] OptionPickers() =>
    [
        WallTypePicker, DoorTypePicker, WindowTypePicker, RoofWindowTypePicker, ComponentTypePicker, ColumnTypePicker,
        ColumnDirectionPicker, ColumnLevelPicker, ColumnAttachmentStylePicker, PickNewHostModePicker, LocationLinePicker
    ];

    /// <summary>What a picker's item is known by from one reading to the next: a type or a storey by its id, a choice by its words.</summary>
    private static string? KeyOf(object? item) => item switch
    {
        null => null,
        ElementType type => $"type:{type.Id}",
        ComponentFamilyChoice family => $"type:{family.Type.Id}",
        Level level => $"level:{level.Id}",
        _ => item.ToString()
    };

    /// <summary>The types the tools put in that the option bar starts afresh as a project is taken in.</summary>
    private (Func<Guid> Get, Action<Guid> Set)[] KeptToolTypes() =>
    [
        (() => Plan.ActiveWallTypeId, id => Plan.ActiveWallTypeId = id),
        (() => Plan.ActiveDoorTypeId, id => Plan.ActiveDoorTypeId = id),
        (() => Plan.ActiveWindowTypeId, id => Plan.ActiveWindowTypeId = id),
        (() => Plan.ActiveRoofWindowTypeId, id => Plan.ActiveRoofWindowTypeId = id),
        (() => Plan.ActiveComponentTypeId, id => Plan.ActiveComponentTypeId = id),
        (() => Plan.ActiveColumnTypeId, id => Plan.ActiveColumnTypeId = id),
        (() => Plan.ActiveStructuralColumnTypeId, id => Plan.ActiveStructuralColumnTypeId = id),
        (() => Plan.ActiveFloorTypeId, id => Plan.ActiveFloorTypeId = id),
        (() => Plan.ActiveCeilingTypeId, id => Plan.ActiveCeilingTypeId = id),
        (() => Plan.ActiveRoofTypeId, id => Plan.ActiveRoofTypeId = id),
        (() => Plan.ActivePipeTypeId, id => Plan.ActivePipeTypeId = id),
        (() => Plan.ActiveDuctTypeId, id => Plan.ActiveDuctTypeId = id),
        (() => Plan.ActiveCableTrayTypeId, id => Plan.ActiveCableTrayTypeId = id),
        (() => Plan.ActiveConduitTypeId, id => Plan.ActiveConduitTypeId = id),
        (() => Plan.ActiveBuswayTypeId, id => Plan.ActiveBuswayTypeId = id)
    ];

    /// <summary>
    /// The section, the sheet and the 3D view put on the reading taken in, as they were: cut, laid out and built once each,
    /// framed where they were rather than fitted afresh - or closed, where the others have taken away what they showed.
    /// </summary>
    private void ViewsOnNewReading(BimDocument document)
    {
        // The section open under the plan - or its callout, or an interior elevation.
        var hadMarker = Section.Marker is not null;
        var marker = Section.Marker is { } cut ? document.Find<SectionMarker>(cut.Id) : null;
        var callout = Section.Callout is { } detail ? document.Find<Callout>(detail.Id) : null;
        Section.ReadAgain(document, marker, callout);
        Projected.Document = document;
        var interior = Projected.Visibility == Visibility.Visible;
        if (SectionPanel.Visibility == Visibility.Visible &&
            (interior ? Projected.View is not { } elevation || !elevation.ExistsIn(document) : Section.Visibility == Visibility.Visible && hadMarker && marker is null))
            OnCloseSection(this, new RoutedEventArgs());

        // The sheet open.
        var hadSheet = SheetSurface.Sheet is not null;
        var sheet = SheetSurface.Sheet is { } shown ? document.Find<Sheet>(shown.Id) : null;
        SheetSurface.ReadAgain(document, sheet);
        if (hadSheet && sheet is null && SheetPanel.Visibility == Visibility.Visible) OnCloseSheet(this, new RoutedEventArgs());

        // The 3D view shown, looked through from where it was left. An elevation's and a walkthrough's view are the
        // window's own, not the project's, and stay; one of the project's that the others have deleted gives way to {3D}.
        var before = Model3D.Document;
        var view = Model3D.View;
        Camera3D? camera = null;
        if (before is not null && ReferenceEquals(view, before.Default3D)) (view, camera) = (document.Default3D, view.Camera);
        else if (before is not null && before.Elements.Contains(view))
            (view, camera) = document.Find<View3D>(view.Id) is { } same ? (same, view.Camera) : (document.Default3D, null);
        Model3D.ReadAgain(document, view, camera);

        if (_shownWalkthrough is { } walk)
        {
            _shownWalkthrough = document.Find<Walkthrough>(walk.Id);
            if (_shownWalkthrough is { } again) Model3D.ShowFrame(again, Math.Clamp(_walkFrame, 0, Math.Max(again.Frames - 1, 0)));
            else if (ModelPanel.Visibility == Visibility.Visible) OnClose3D(this, new RoutedEventArgs());
        }

        ModelCaption.Text = Model3D.Elevation is { } side ? Elevations.Name(side) : _shownWalkthrough?.Name ?? Model3D.View.Name;
    }

    /// <summary>
    /// The rest put back as it was, once the reading has been taken in: the plan's storey or drafting view and its callout,
    /// the option bar and the types the tools put in, the pickers over the section and sheet, what was picked, and the
    /// library where it stood.
    /// </summary>
    private void ShowViewsAgain(ViewsOpen open)
    {
        _loadingOptions = true;
        if (_document.FindLevel(open.LevelId) is { } level)
        {
            LevelPicker.SelectedItem = level;
            Plan.ActiveLevelId = level.Id;
        }
        else if (_document.Find<DraftingView>(open.LevelId) is { } drafting)
        {
            LevelPicker.SelectedItem = null;
            Plan.ActiveLevelId = drafting.Id;
        }

        foreach (var (picker, key) in open.Picks)
            if (key is not null && picker.Items.OfType<object>().FirstOrDefault(item => KeyOf(item) == key) is { } same)
                picker.SelectedItem = same;
        _loadingOptions = false;

        var types = KeptToolTypes();
        for (var at = 0; at < types.Length; at++)
            if (_document.FindType<ElementType>(open.ToolTypes[at]) is not null)
                types[at].Set(open.ToolTypes[at]);
        Plan.ActiveLocationLine = open.LocationLine;
        Plan.ActiveCallout = open.PlanCallout is { } calloutId ? _document.Find<Callout>(calloutId) : null;

        ShowDetailLevel();
        RefreshNewWallTopChoices();
        OnNewWallHeightChanged(this, new RoutedEventArgs());
        SyncModelOptions();

        _loadingSections = true;
        SectionPicker.SelectedItem = Projected.Visibility == Visibility.Visible ? null : Section.Marker;
        _loadingSections = false;
        RefreshSectionSummary();

        _loadingSheets = true;
        SheetPicker.SelectedItem = SheetSurface.Sheet;
        _loadingSheets = false;
        RefreshViewportControls();

        // What was picked, as this reading has it: what the others have deleted is not.
        if (open.Picked.Count > 0) Plan.SelectMany(open.Picked.Select(_document.FindElement).OfType<Element>().ToList());

        // The library browses one reading of the project: opened again on this one, where it stood, as it was left.
        if (open.Library is { } bounds)
        {
            var library = MakeComponentLibrary();
            library.WindowStartupLocation = WindowStartupLocation.Manual;
            (library.Left, library.Top, library.Width, library.Height) = (bounds.Left, bounds.Top, bounds.Width, bounds.Height);
            library.ShowActivated = false;
            _library = Stand(library);
        }

        QueueViewTabs();
    }
}
