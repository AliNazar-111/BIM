using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Sheets;

namespace BIMDesigner.Core.Views;

/// <summary>
/// What each view leaves out (specification section 6.2, visibility and filters).
///
/// Settings belong to a view, not to the project: hiding interior partitions on the ground
/// floor plan to study the envelope does not hide them in the section or in 3D. A plan placed
/// on a sheet is the same view, so it shows the same thing there as on screen.
///
/// Only views that differ from the default are stored. A view nobody has filtered has no
/// entry, and shows everything.
/// </summary>
public sealed class ViewSettings
{
    private readonly Dictionary<ViewReference, HashSet<WallFunction>> _hiddenWallFunctions = new();
    private readonly Dictionary<ViewReference, double> _scales = new();
    private readonly Dictionary<ViewReference, WallJoinDisplay> _joinDisplays = new();
    private readonly Dictionary<ViewReference, DetailLevel> _detailLevels = new();
    private readonly Dictionary<ViewReference, Guid> _templates = new();
    private readonly Dictionary<ViewReference, DesignPhase> _phases = new();
    private readonly Dictionary<ViewReference, PhaseFilter> _phaseFilters = new();
    private readonly Dictionary<ViewReference, List<FilterOverride>> _filters = new();
    private readonly Dictionary<ViewReference, Dictionary<Guid, Guid>> _options = new();
    private readonly Dictionary<ViewReference, RoomColourBy> _colourBy = new();
    private readonly Dictionary<ViewReference, double> _cutHeights = new();

    /// <summary>How high over its floor a plan has been set to cut; null where it cuts at its kind's default. See <see cref="ViewRanges"/>.</summary>
    public double? CutHeightSet(ViewReference plan) => _cutHeights.TryGetValue(plan, out var height) ? height : null;

    /// <summary>Sets where a plan cuts over its floor, or with null gives it back its default.</summary>
    public void SetCutHeight(ViewReference plan, double? height)
    {
        Version++;
        if (height is { } set && double.IsFinite(set)) _cutHeights[plan] = set;
        else _cutHeights.Remove(plan);
    }

    /// <summary>Every plan cut at a height of its own, for saving.</summary>
    public IEnumerable<(ViewReference View, double Height)> CutHeights => _cutHeights.Select(entry => (entry.Key, entry.Value));

    private readonly Dictionary<ViewReference, ViewCrop> _crops = new();
    private readonly Dictionary<ViewReference, Guid> _scopeBoxes = new();

    /// <summary>A plan's crop, on or off; null where it has never had one. See <see cref="ViewCrops"/>.</summary>
    public ViewCrop? CropOf(ViewReference view) => _crops.TryGetValue(view, out var crop) ? crop : null;

    /// <summary>Sets a plan's crop, or with null takes it off.</summary>
    public void SetCrop(ViewReference view, ViewCrop? crop)
    {
        Version++;
        if (crop is not null) _crops[view] = crop;
        else _crops.Remove(view);
    }

    /// <summary>Every plan with a crop, for saving.</summary>
    public IEnumerable<(ViewReference View, ViewCrop Crop)> Crops => _crops.Select(entry => (entry.Key, entry.Value));

    /// <summary>The scope box a plan is set to, if one.</summary>
    public Guid? ScopeBoxOf(ViewReference view) => _scopeBoxes.TryGetValue(view, out var box) ? box : null;

    /// <summary>Sets a plan to a scope box, or with null to none.</summary>
    public void SetScopeBox(ViewReference view, Guid? box)
    {
        Version++;
        if (box is { } set) _scopeBoxes[view] = set;
        else _scopeBoxes.Remove(view);
    }

    /// <summary>Every plan set to a scope box, for saving.</summary>
    public IEnumerable<(ViewReference View, Guid Box)> ScopeBoxed => _scopeBoxes.Select(entry => (entry.Key, entry.Value)).ToList();

    /// <summary>What a view's rooms are coloured by: nothing, unless set.</summary>
    public RoomColourBy ColourByOf(ViewReference view) => _colourBy.TryGetValue(view, out var by) ? by : RoomColourBy.None;

    public void SetColourBy(ViewReference view, RoomColourBy by)
    {
        if (by == RoomColourBy.None) _colourBy.Remove(view);
        else _colourBy[view] = by;
    }

    // Each view's worksets shown or hidden against their default, by name.
    private readonly Dictionary<ViewReference, Dictionary<string, bool>> _worksetShown = new();

    /// <summary>Whether a view shows a workset where it has been told: null where it goes by the workset's default.</summary>
    public bool? WorksetShownIn(ViewReference view, string workset) =>
        _worksetShown.TryGetValue(view, out var shown) && shown.TryGetValue(workset, out var value) ? value : null;

    public void SetWorksetShown(ViewReference view, string workset, bool? shown)
    {
        if (!_worksetShown.TryGetValue(view, out var set)) _worksetShown[view] = set = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        if (shown is { } value) set[workset] = value;
        else set.Remove(workset);
        if (set.Count == 0) _worksetShown.Remove(view);
    }

    /// <summary>Every view's worksets shown or hidden, for saving.</summary>
    public IEnumerable<(ViewReference View, string Workset, bool Shown)> WorksetVisibility =>
        _worksetShown.SelectMany(entry => entry.Value.Select(pair => (entry.Key, pair.Key, pair.Value)));

    /// <summary>The worksets a view hides: those it is told to, and those hidden by default it is not told to show.</summary>
    public IReadOnlySet<string> HiddenWorksets(BimDocument document, ViewReference view) =>
        document.Worksharing.Enabled
            ? document.Worksharing.Worksets.Where(workset => !(WorksetShownIn(view, workset.Name) ?? workset.VisibleByDefault))
                .Select(workset => workset.Name).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>();

    /// <summary>
    /// How elements are drawn while worksharing is shown - each coloured by who has it or which workset
    /// it is on - over every view; null where it is not. Set while the project is open, not saved.
    /// </summary>
    public Func<Element, ElementStyle?>? Display { get; set; }

    /// <summary>The views whose rooms are coloured, and by what: what is saved.</summary>
    public IEnumerable<(ViewReference View, RoomColourBy By)> ColourSchemes => _colourBy.Select(entry => (entry.Key, entry.Value));

    // The colours picked by hand for what rooms are coloured by, kept by the value whatever its case.
    private readonly Dictionary<string, (RoomColourBy By, string Value, ColourRgb Colour)> _colourPicks = new(StringComparer.OrdinalIgnoreCase);

    private static string PickKey(RoomColourBy by, string value) => $"{by}|{value.Trim()}";

    /// <summary>The colour picked by hand for a value of a scheme, or null where it is the scheme's own.</summary>
    public ColourRgb? ColourPicked(RoomColourBy by, string value) => _colourPicks.TryGetValue(PickKey(by, value), out var pick) ? pick.Colour : null;

    /// <summary>A value's colour picked by hand, or given back to the scheme with null.</summary>
    public void PickColour(RoomColourBy by, string value, ColourRgb? colour)
    {
        if (colour is { } picked) _colourPicks[PickKey(by, value)] = (by, value.Trim(), picked);
        else _colourPicks.Remove(PickKey(by, value));
    }

    /// <summary>Every colour picked by hand: what is saved.</summary>
    public IEnumerable<(RoomColourBy By, string Value, ColourRgb Colour)> ColourPicks => _colourPicks.Values;

    /// <summary>The phase a view shows the building in: new construction, unless set.</summary>
    public DesignPhase PhaseOf(ViewReference view) => _phases.TryGetValue(view, out var phase) ? phase : DesignPhase.New;

    public void SetPhase(ViewReference view, DesignPhase phase)
    {
        Version++;
        if (phase == DesignPhase.New) _phases.Remove(view);
        else _phases[view] = phase;
    }

    /// <summary>Every view in a phase of its own, for saving.</summary>
    public IEnumerable<(ViewReference View, DesignPhase Phase)> Phased => _phases.Select(entry => (entry.Key, entry.Value));

    /// <summary>What a view shows of what is there in its phase, and how: Show All, unless set.</summary>
    public PhaseFilter PhaseFilterOf(ViewReference view) => _phaseFilters.TryGetValue(view, out var filter) ? filter : PhaseFilter.ShowAll;

    public void SetPhaseFilter(ViewReference view, PhaseFilter filter)
    {
        Version++;
        if (filter == PhaseFilter.ShowAll) _phaseFilters.Remove(view);
        else _phaseFilters[view] = filter;
    }

    /// <summary>Every view with a phase filter of its own, for saving.</summary>
    public IEnumerable<(ViewReference View, PhaseFilter Filter)> PhaseFiltered => _phaseFilters.Select(entry => (entry.Key, entry.Value));

    /// <summary>The view filters added to a view, in order: a later one's colour over an earlier's.</summary>
    public IReadOnlyList<FilterOverride> FiltersOf(ViewReference view) =>
        _filters.TryGetValue(view, out var uses) ? uses : Array.Empty<FilterOverride>();

    public void SetFilters(ViewReference view, IEnumerable<FilterOverride> uses)
    {
        Version++;
        var list = uses.ToList();
        if (list.Count == 0) _filters.Remove(view);
        else _filters[view] = list;
    }

    /// <summary>Every view with filters of its own, for saving.</summary>
    public IEnumerable<(ViewReference View, IReadOnlyList<FilterOverride> Filters)> WithFilters => _filters.Select(entry => (entry.Key, (IReadOnlyList<FilterOverride>)entry.Value));

    /// <summary>The option a view has been set to show of a set; null where it shows the primary.</summary>
    public Guid? OptionShownIn(ViewReference view, Guid set) =>
        _options.TryGetValue(view, out var shown) && shown.TryGetValue(set, out var option) ? option : null;

    public void SetOptionShown(ViewReference view, Guid set, Guid? option)
    {
        Version++;
        if (!_options.TryGetValue(view, out var shown))
        {
            if (option is null) return;
            _options[view] = shown = new Dictionary<Guid, Guid>();
        }

        if (option is { } id) shown[set] = id;
        else shown.Remove(set);
        if (shown.Count == 0) _options.Remove(view);
    }

    /// <summary>Every view showing an option other than a set's primary, for saving.</summary>
    public IEnumerable<(ViewReference View, Guid Set, Guid Option)> OptionsShown =>
        _options.SelectMany(entry => entry.Value.Select(choice => (entry.Key, choice.Key, choice.Value)));

    /// <summary>Something every view draws from changed - a filter's rules, the design options: what is kept of them is out of date.</summary>
    public void Touch() => Version++;

    /// <summary>The view template governing a view, where one does.</summary>
    public Guid? TemplateOf(ViewReference view) => _templates.TryGetValue(view, out var id) ? id : null;

    public void SetTemplate(ViewReference view, Guid? template)
    {
        Version++;
        if (template is { } id) _templates[view] = id;
        else _templates.Remove(view);
    }

    /// <summary>Every view governed by a template, for saving.</summary>
    public IEnumerable<(ViewReference View, Guid Template)> Templated => _templates.Select(entry => (entry.Key, entry.Value));

    /// <summary>Everything set on one view: what a change to it is put back to.</summary>
    public sealed record ViewState(ViewReference View, double? Scale, DetailLevel? Detail, WallJoinDisplay? Join, WallFunction[] Hidden, Guid? Template,
        DesignPhase Phase, PhaseFilter PhaseFilter, FilterOverride[] Filters, (Guid Set, Guid Option)[] Options)
    {
        /// <summary>Where the view cuts, where set: a plan's.</summary>
        public double? CutHeight { get; init; }

        /// <summary>Its crop and the scope box it is set to, where it has them: a plan's.</summary>
        public ViewCrop? Crop { get; init; }
        public Guid? ScopeBox { get; init; }
    }

    public ViewState Capture(ViewReference view) => new(
        view,
        _scales.TryGetValue(view, out var scale) ? scale : null,
        DetailLevelOf(view),
        _joinDisplays.TryGetValue(view, out var join) ? join : null,
        HiddenWallFunctions(view).ToArray(),
        TemplateOf(view),
        PhaseOf(view),
        PhaseFilterOf(view),
        FiltersOf(view).ToArray(),
        _options.TryGetValue(view, out var shown) ? shown.Select(entry => (entry.Key, entry.Value)).ToArray() : Array.Empty<(Guid, Guid)>())
    {
        CutHeight = CutHeightSet(view),
        Crop = CropOf(view),
        ScopeBox = ScopeBoxOf(view)
    };

    public void Restore(ViewState state)
    {
        SetScale(state.View, state.Scale ?? DefaultScale);
        SetDetailLevel(state.View, state.Detail);
        SetJoinDisplay(state.View, state.Join ?? WallJoinDisplay.CleanAllWallJoins);
        foreach (var function in Enum.GetValues<WallFunction>()) SetWallFunctionVisible(state.View, function, !state.Hidden.Contains(function));
        SetTemplate(state.View, state.Template);
        SetPhase(state.View, state.Phase);
        SetPhaseFilter(state.View, state.PhaseFilter);
        SetFilters(state.View, state.Filters);
        _options.Remove(state.View);
        foreach (var (set, option) in state.Options) SetOptionShown(state.View, set, option);
        SetCutHeight(state.View, state.CutHeight);
        SetCrop(state.View, state.Crop);
        SetScopeBox(state.View, state.ScopeBox);
    }

    /// <summary>How much detail a view is drawn in, where it has been set: a plan, a callout. Null where it never was.</summary>
    public DetailLevel? DetailLevelOf(ViewReference view) => _detailLevels.TryGetValue(view, out var level) ? level : null;

    public void SetDetailLevel(ViewReference view, DetailLevel? level)
    {
        Version++;
        if (level is { } set) _detailLevels[view] = set;
        else _detailLevels.Remove(view);
    }

    /// <summary>Every view with a detail level of its own, for saving.</summary>
    public IEnumerable<(ViewReference View, DetailLevel Level)> DetailLevels => _detailLevels.Select(entry => (entry.Key, entry.Value));

    /// <summary>How the view cleans the wall joins left to it. Every join, unless set otherwise.</summary>
    public WallJoinDisplay JoinDisplayOf(ViewReference view) =>
        _joinDisplays.TryGetValue(view, out var display) ? display : WallJoinDisplay.CleanAllWallJoins;

    /// <summary>Counted up each time anything here is changed: what a drawing kept of a view is checked against.</summary>
    public int Version { get; private set; }

    public void SetJoinDisplay(ViewReference view, WallJoinDisplay display)
    {
        Version++;
        if (display == WallJoinDisplay.CleanAllWallJoins) _joinDisplays.Remove(view);
        else _joinDisplays[view] = display;
    }

    /// <summary>Every view with its own Wall Join Display, for saving.</summary>
    public IEnumerable<(ViewReference View, WallJoinDisplay Display)> JoinDisplays => _joinDisplays.Select(e => (e.Key, e.Value));

    /// <summary>The scale a view is drawn at when nobody has chosen one.</summary>
    public const double DefaultScale = 100;

    /// <summary>
    /// The scale a view is meant to be drawn at, as the denominator of 1:n. It is what the view
    /// is placed on a sheet at, when it fits.
    /// </summary>
    public double ScaleOf(ViewReference view) => _scales.TryGetValue(view, out var scale) ? scale : DefaultScale;

    public void SetScale(ViewReference view, double denominator)
    {
        Version++;
        if (!double.IsFinite(denominator) || denominator <= 0 || denominator == DefaultScale) _scales.Remove(view);
        else _scales[view] = denominator;
    }

    /// <summary>Every view with a scale of its own, for saving.</summary>
    public IEnumerable<(ViewReference View, double Scale)> Scaled => _scales.Select(entry => (entry.Key, entry.Value));

    /// <summary>The wall functions this view does not draw.</summary>
    public IReadOnlySet<WallFunction> HiddenWallFunctions(ViewReference view) =>
        _hiddenWallFunctions.TryGetValue(view, out var hidden) ? hidden : new HashSet<WallFunction>();

    public bool IsWallFunctionVisible(ViewReference view, WallFunction function) =>
        !HiddenWallFunctions(view).Contains(function);

    public void SetWallFunctionVisible(ViewReference view, WallFunction function, bool visible)
    {
        Version++;
        if (!_hiddenWallFunctions.TryGetValue(view, out var hidden))
        {
            if (visible) return;
            _hiddenWallFunctions[view] = hidden = new HashSet<WallFunction>();
        }

        if (visible) hidden.Remove(function);
        else hidden.Add(function);

        if (hidden.Count == 0) _hiddenWallFunctions.Remove(view);
    }

    /// <summary>Every view with something hidden, for saving.</summary>
    public IEnumerable<(ViewReference View, IReadOnlySet<WallFunction> Hidden)> Filtered =>
        _hiddenWallFunctions.Select(entry => (entry.Key, (IReadOnlySet<WallFunction>)entry.Value));

    /// <summary>
    /// The test a view applies to each element: whether it is drawn at all.
    ///
    /// A hidden wall takes what it hosts with it - a door floating where a wall has been
    /// filtered out is not a door anyone can read - and a tag goes with what it labels.
    /// </summary>
    public Func<Element, bool> FilterFor(BimDocument document, ViewReference view)
    {
        // A planning drawing draws only what such a plan shows, of what its view would.
        var shows = FilterOwn(document, view);
        if (PlanningDrawings.Of(document, view) is var drawing && drawing != PlanningDrawing.None)
        {
            var own = shows;
            shows = element => PlanningDrawings.Shows(drawing, element) && own(element);
        }

        // A reflected ceiling plan - or a callout on one - only what is seen looking up from its cut.
        if (CeilingPlans.Is(ViewRanges.PlanOf(document, view)))
        {
            var cut = ViewRanges.CutElevationOf(document, view);
            var own = shows;
            shows = element => CeilingPlans.Shows(document, element, cut) && own(element);
        }

        return shows;
    }

    private Func<Element, bool> FilterOwn(BimDocument document, ViewReference view)
    {
        var walls = WallFilter(document, view);
        var worksets = HiddenWorksets(document, view);
        var phase = PhaseOf(view);
        var phaseFilter = PhaseFilterOf(view);

        // The filters hiding what they pick out, and the option of each set the view shows.
        var hiding = FiltersOf(view).Where(use => !use.Visible)
            .Select(use => document.ParameterFilters.FirstOrDefault(filter => filter.Id == use.FilterId)).OfType<ParameterFilter>().ToList();
        var shownOf = new Dictionary<Guid, Guid?>();
        foreach (var set in document.DesignOptionSets)
        {
            var shown = DesignOptions.ShownIn(document, view, set);
            foreach (var option in set.Options) shownOf[option.Id] = shown;
        }

        if (walls is null && worksets.Count == 0 && hiding.Count == 0 && shownOf.Count == 0 && phase == DesignPhase.New && phaseFilter is not (PhaseFilter.ShowPrevious or PhaseFilter.ShowPreviousAndDemolition)
            && !document.Elements.Any(element => element.PhaseCreated != DesignPhase.New || element.PhaseDemolished is not null))
            return _ => true;

        var picked = new Dictionary<Guid, bool>();
        bool Shows(Element element)
        {
            if (walls is not null && !walls(element)) return false;
            if (worksets.Count > 0 && worksets.Contains(element.Workset)) return false;
            if (!Phasing.IsAnnotation(element.Category))
            {
                if (Phasing.StatusIn(element, phase) is not { } status || Phasing.Display(phaseFilter, status) == PhaseDisplay.NotDisplayed) return false;
            }
            else if (element is IHostedElement { HostId: var host } && host != element.Id && document.FindElement(host) is { } target && !Phasing.IsAnnotation(target.Category))
            {
                // A tag goes with what it labels.
                if (!Shows(target)) return false;
            }

            if (element.DesignOptionId is { } option && shownOf.TryGetValue(option, out var shown) && shown != option) return false;
            if (hiding.Count > 0)
            {
                if (!picked.TryGetValue(element.Id, out var hidden))
                    picked[element.Id] = hidden = hiding.Any(filter => filter.Picks(document, element));
                if (hidden) return false;
            }

            return true;
        }

        return Shows;
    }

    /// <summary>
    /// How a view draws each element it shows, beyond how it is drawn anyway: the phasing's
    /// overrides for what is existing, demolished or temporary, then each filter's colour or fading
    /// for what it picks out - a later filter's colour over an earlier's.
    /// </summary>
    public Func<Element, ElementStyle> StyleFor(BimDocument document, ViewReference view)
    {
        var phase = PhaseOf(view);
        var phaseFilter = PhaseFilterOf(view);
        var styling = FiltersOf(view).Where(use => use.Visible && (use.Colour is not null || use.Halftone))
            .Select(use => (Filter: document.ParameterFilters.FirstOrDefault(filter => filter.Id == use.FilterId), Use: use))
            .Where(entry => entry.Filter is not null).ToList();

        // A services plan: the building faint under its own discipline's fittings. In 3D nothing is faint: the pipes, ducts and trays are solid things.
        var services = view.Kind == Sheets.ViewKind.Model3D ? null : Mep.ServicesPlans.StyleFor(document, Mep.ServicesPlans.Of(view));

        return element =>
        {
            var style = services?.Invoke(element) ?? default;
            if (!Phasing.IsAnnotation(element.Category) && Phasing.StatusIn(element, phase) is { } status && Phasing.Display(phaseFilter, status) == PhaseDisplay.Overridden)
                style = style.Then(Phasing.Override(status));
            foreach (var (filter, use) in styling)
                if (filter!.Picks(document, element)) style = style.Then(new ElementStyle(use.Halftone, use.Colour));
            if (Display?.Invoke(element) is { } shown) style = style.Then(shown);
            return style;
        };
    }

    /// <summary>The walls this view hides by their function, and what they carry; null where it hides none.</summary>
    private Func<Element, bool>? WallFilter(BimDocument document, ViewReference view)
    {
        var hidden = HiddenWallFunctions(view);
        if (hidden.Count == 0) return null;

        var hiddenWalls = document.Walls
            .Where(wall => document.GetWallType(wall) is { } type && hidden.Contains(type.Function))
            .Select(wall => wall.Id)
            .ToHashSet();

        var hiddenHosted = document.All<Opening>()
            .Where(opening => hiddenWalls.Contains(opening.HostWallId))
            .Select(opening => opening.Id)
            .ToHashSet();

        return element => element switch
        {
            Wall wall => !hiddenWalls.Contains(wall.Id),
            Opening opening => !hiddenHosted.Contains(opening.Id),
            IHostedElement hosted => !hiddenWalls.Contains(hosted.HostId) && !hiddenHosted.Contains(hosted.HostId),
            _ => true
        };
    }
}

/// <summary>Sets the scale a view is drawn at.</summary>
public sealed class SetViewScaleCommand : IUndoableCommand
{
    private readonly BimDocument _document;
    private readonly ViewReference _view;
    private readonly double _old;
    private readonly double _new;

    public SetViewScaleCommand(BimDocument document, ViewReference view, double denominator)
    {
        _document = document;
        _view = view;
        _old = document.ViewSettings.ScaleOf(view);
        _new = denominator;
    }

    public string Name => "View Scale";

    public void Redo() => _document.ViewSettings.SetScale(_view, _new);

    public void Undo() => _document.ViewSettings.SetScale(_view, _old);
}

/// <summary>Sets where a plan cuts over its floor, or gives it back its default.</summary>
public sealed class SetCutHeightCommand : IUndoableCommand
{
    private readonly BimDocument _document;
    private readonly ViewReference _plan;
    private readonly double? _old;
    private readonly double? _new;

    /// <summary>For a plan, or a callout - whose cut is its plan's. A height its plan cannot be cut at is refused: see <see cref="ViewRanges.Refusal"/>.</summary>
    public SetCutHeightCommand(BimDocument document, ViewReference view, double? height)
    {
        if (height is { } set && ViewRanges.Refusal(document, view, set) is { } refusal) throw new ArgumentException(refusal, nameof(height));
        _document = document;
        _plan = ViewRanges.PlanOf(document, view);
        _old = document.ViewSettings.CutHeightSet(_plan);

        // Set to what the plan cuts at anyway, it is left to its default.
        _new = height is { } value && Math.Abs(value - ViewRanges.DefaultOf(_plan)) < 1e-6 ? null : height;
    }

    public string Name => "Cut Plane";

    public void Redo() => _document.ViewSettings.SetCutHeight(_plan, _new);

    public void Undo() => _document.ViewSettings.SetCutHeight(_plan, _old);
}

/// <summary>Shows or hides walls of one function in one view.</summary>
public sealed class SetWallFunctionVisibilityCommand : IUndoableCommand
{
    private readonly BimDocument _document;
    private readonly ViewReference _view;
    private readonly WallFunction _function;
    private readonly bool _visible;
    private readonly bool _wasVisible;

    public SetWallFunctionVisibilityCommand(
        BimDocument document, ViewReference view, WallFunction function, bool visible)
    {
        _document = document;
        _view = view;
        _function = function;
        _visible = visible;
        _wasVisible = document.ViewSettings.IsWallFunctionVisible(view, function);
    }

    public string Name => _visible ? $"Show {EnumText.Humanise(_function)} Walls" : $"Hide {EnumText.Humanise(_function)} Walls";

    public void Redo() => _document.ViewSettings.SetWallFunctionVisible(_view, _function, _visible);

    public void Undo() => _document.ViewSettings.SetWallFunctionVisible(_view, _function, _wasVisible);
}
