using System.Windows;
using System.Windows.Media;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Views;

namespace BIMDesigner.UI.Controls;

/// <summary>
/// The services on the plan: which discipline's plan it is - the storey's own, or its
/// mechanical, electrical or plumbing plan - the connectors of the fittings selected, each a
/// dot in its kind's colour and ringed red where it is not connected; and a system being edited,
/// its fittings clicked on or off it, and the equipment feeding it picked.
/// </summary>
public partial class PlanView
{
    private Discipline _discipline;
    private MepSystem? _editingSystem;

    /// <summary>Which of the storey's plans this is: its own, or one of its services plans.</summary>
    public Discipline ActiveDiscipline
    {
        get => _discipline;
        set
        {
            // Any of the storey's own plans is not one of its area plans, nor its ceiling plan.
            var area = _areaScheme is not null || _ceilingPlan;
            _areaScheme = null;
            _ceilingPlan = false;
            if (_discipline == value && !area) return;
            _discipline = value;
            if (value != Discipline.Architectural) _activeCallout = null;
            ViewChanged?.Invoke(this, EventArgs.Empty);
            InvalidateVisual();
        }
    }

    private AreaScheme? _areaScheme;

    /// <summary>The scheme the storey is measured in where this is one of its area plans; null on its own plans.</summary>
    public AreaScheme? ActiveAreaScheme
    {
        get => _areaScheme;
        set
        {
            if (_areaScheme == value && _discipline == Discipline.Architectural && !_ceilingPlan) return;
            _discipline = Discipline.Architectural;
            _ceilingPlan = false;
            _areaScheme = value;
            if (value is not null) _activeCallout = null;
            ViewChanged?.Invoke(this, EventArgs.Empty);
            InvalidateVisual();
        }
    }

    private bool _ceilingPlan;

    /// <summary>Whether this is the storey's reflected ceiling plan rather than one of its floor plans (round 227).</summary>
    public bool ActiveCeilingPlan
    {
        get => _ceilingPlan;
        set
        {
            if (_ceilingPlan == value && _discipline == Discipline.Architectural && _areaScheme is null) return;
            _discipline = Discipline.Architectural;
            _areaScheme = null;
            _ceilingPlan = value;
            if (value) _activeCallout = null;
            ViewChanged?.Invoke(this, EventArgs.Empty);
            InvalidateVisual();
        }
    }

    /// <summary>How high over its floor this view cuts: what is picked by where it is cut is picked there.</summary>
    private double CutHeight => Document is null ? ViewRanges.FloorPlanCut : ViewRanges.CutOf(Document, CurrentView);

    /// <summary>The system whose fittings the Edit System tool clicks on and off, and whose source Pick Source picks.</summary>
    public MepSystem? EditingSystem
    {
        get => _editingSystem;
        private set
        {
            _editingSystem = value;
            InvalidateVisual();
        }
    }

    private Busway? _editingBusway;

    /// <summary>The busway whose boards Edit System clicks on and off it, and whose source Pick Source picks (round 245).</summary>
    public Busway? EditingBusway
    {
        get => _editingBusway;
        private set
        {
            _editingBusway = value;
            InvalidateVisual();
        }
    }

    /// <summary>Starts clicking boards on and off a busway: each is tapped off it at the point nearest the board.</summary>
    public void EditBusway(Busway busway)
    {
        SetTool(PlanTool.EditSystem);
        (EditingSystem, EditingBusway) = (null, busway);
        HintChanged?.Invoke(this, $"Click a board to tap it off this busway, or one on it to take it off - {busway.Boards.Count} on it now. Esc when done.");
    }

    /// <summary>Starts picking the board that feeds a busway.</summary>
    public void PickBuswaySource(Busway busway)
    {
        SetTool(PlanTool.PickSource);
        (EditingSystem, EditingBusway) = (null, busway);
        HintChanged?.Invoke(this, "Click the board that feeds this busway.");
    }

    /// <summary>A click with a busway being edited: the board there tapped off it or taken off, or made what feeds it.</summary>
    private bool ClickBuswayBoard(Busway busway, Point2D at, bool source)
    {
        if (ComponentAt(at) is not { } board || Document!.FindType<ComponentType>(board.TypeId)?.Form != ComponentForm.ConsumerUnit)
        {
            HintChanged?.Invoke(this, "A busway is fed from a board and feeds boards: click one.");
            return false;
        }

        var name = Busways.NameOf(Document, board);
        if (source)
        {
            if (Busways.Of(Document, busway)?.Runs.Any(run => run.Boards.Contains(board.Id)) == true)
            {
                HintChanged?.Invoke(this, $"{name} is tapped off this busway: it cannot feed it as well.");
                return false;
            }

            Apply(Busways.Feed(Document, busway, board));
            HintChanged?.Invoke(this, $"{name} feeds the busway.");
            ModelChanged?.Invoke(this, EventArgs.Empty);
            SetTool(PlanTool.Select);
            return true;
        }

        if (busway.SourceId == board.Id)
        {
            HintChanged?.Invoke(this, $"{name} feeds this busway: it is not fed from it.");
            return false;
        }

        var on = !busway.Boards.Contains(board.Id);
        Apply(Busways.Tap(Document, busway, board, on));
        HintChanged?.Invoke(this, $"{name} {(on ? "tapped off" : "taken off")} the busway - {busway.Boards.Count} on it. Click another, or Esc when done.");
        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
        return true;
    }

    /// <summary>Starts clicking fittings on and off a system.</summary>
    public void EditSystem(MepSystem system)
    {
        SetTool(PlanTool.EditSystem);
        EditingBusway = null;
        EditingSystem = system;
        HintChanged?.Invoke(this, $"Editing {system.Name}: click a fitting to put it on or take it off - {MepSystems.MembersOf(Document!, system).Count} on it now. Esc when done.");
    }

    /// <summary>Starts picking the equipment that feeds a system.</summary>
    public void PickSystemSource(MepSystem system)
    {
        SetTool(PlanTool.PickSource);
        EditingBusway = null;
        EditingSystem = system;
        HintChanged?.Invoke(this, $"Click what feeds {system.Name}: {system.Kind.Fed(Document?.ProjectInformation.ClearanceStandard.IsUs() == true) ?? "nothing needs to"}.");
    }

    /// <summary>
    /// A click with Edit System: the fitting there put on the system, or taken off it if it is on
    /// it. Public so it can be driven from tests.
    /// </summary>
    public bool ClickSystemMember(Point2D at)
    {
        if (Document is not null && EditingBusway is { } busway) return ClickBuswayBoard(busway, at, source: false);
        if (Document is null || EditingSystem is not { } system || ComponentAt(at) is not { } fitting) return false;

        var on = system.Members.Contains(fitting.Id);
        if (!on && MepSystems.WhyNotMember(Document, fitting, system) is { } why)
        {
            HintChanged?.Invoke(this, $"{why}.");
            return false;
        }

        var name = Document.FindType<ComponentType>(fitting.TypeId)?.Name ?? "Fitting";
        var (pipes, ducts) = on ? (Array.Empty<Pipe>(), Array.Empty<Duct>()) : MepSystems.Strays(Document, system, fitting);
        Apply(Joined(system, pipes, ducts, new EditSystemCommand(system, on ? $"Remove from {system.Name}" : $"Add to {system.Name}", edited =>
        {
            if (on) edited.Members.Remove(fitting.Id);
            else edited.Members.Add(fitting.Id);

            // A circuit made empty, or of fittings that said nothing of what it is for, is told by what is on it now.
            if (edited.Kind == SystemKind.Power && edited.Use == CircuitUse.Other)
                edited.Use = MepSystems.UseOf(Document, edited.Kind, MepSystems.MembersOf(Document, edited));
        })));
        HintChanged?.Invoke(this, $"{name} {(on ? "taken off" : "put on")} {system.Name} - {MepSystems.MembersOf(Document, system).Count} on it. Click another, or Esc when done.");
        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
        return true;
    }

    /// <summary>A click with Pick Source: the equipment there made what feeds the system. Public so it can be driven from tests.</summary>
    public bool ClickSystemSource(Point2D at)
    {
        if (Document is not null && EditingBusway is { } busway) return ClickBuswayBoard(busway, at, source: true);
        if (Document is null || EditingSystem is not { } system || ComponentAt(at) is not { } equipment) return false;

        if (MepSystems.WhyNotSource(Document, equipment, system) is { } why)
        {
            HintChanged?.Invoke(this, $"{why}.");
            return false;
        }

        var (pipes, ducts) = MepSystems.Strays(Document, system, equipment);
        Apply(Joined(system, pipes, ducts, new EditSystemCommand(system, $"Source of {system.Name}", edited => edited.SourceId = equipment.Id)));
        HintChanged?.Invoke(this, $"{Document.FindType<ComponentType>(equipment.TypeId)?.Name ?? "It"} feeds {system.Name}.");
        ModelChanged?.Invoke(this, EventArgs.Empty);
        SetTool(PlanTool.Select);
        return true;
    }

    /// <summary>A change to a system with the pipes and ducts drawn to its fittings put on it too, as one step.</summary>
    private static IUndoableCommand Joined(MepSystem system, IReadOnlyList<Pipe> pipes, IReadOnlyList<Duct> ducts, EditSystemCommand edit) =>
        pipes.Count + ducts.Count == 0
            ? edit
            : new CompositeCommand(edit.Name, new IUndoableCommand[] { edit, new SetPipeSystemCommand(pipes, system.Id), new SetDuctSystemCommand(ducts, system.Id) });

    private static readonly Pen ConnectorRing = Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromRgb(0x1C, 0x21, 0x28))), 1));
    private static readonly Pen OpenRing = Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromRgb(0xE0, 0x30, 0x1E))), 2));

    private static Color ColourOf(SystemKind kind)
    {
        var colour = kind.Colour();
        return Color.FromRgb(colour.R, colour.G, colour.B);
    }

    /// <summary>
    /// The connectors of the fittings selected on this storey, and a system being edited: its
    /// fittings outlined in its colour, the equipment feeding it dashed.
    /// </summary>
    private void DrawSystems(DrawingContext dc)
    {
        if (Document is null) return;

        if (EditingSystem is { } system && ActiveTool is PlanTool.EditSystem or PlanTool.PickSource)
        {
            var colour = ColourOf(system.Kind);
            var member = new Pen(new SolidColorBrush(colour), 3);
            var source = new Pen(new SolidColorBrush(colour), 2) { DashStyle = DashStyles.Dash };
            foreach (var fitting in MepSystems.MembersOf(Document, system).Where(fitting => fitting.LevelId == ActiveLevelId))
                DrawFootprint(dc, fitting, member);
            if (MepSystems.SourceOf(Document, system) is { } feeding && feeding.LevelId == ActiveLevelId)
                DrawFootprint(dc, feeding, source);
        }

        // A busway being edited: the boards on it outlined, the one feeding it dashed.
        if (EditingBusway is { } busway && ActiveTool is PlanTool.EditSystem or PlanTool.PickSource)
        {
            var amber = new SolidColorBrush(Color.FromRgb(0xC0, 0x84, 0x30));
            foreach (var board in busway.Boards.Select(id => Document.Find<Component>(id)).OfType<Component>().Where(board => board.LevelId == ActiveLevelId))
                DrawFootprint(dc, board, new Pen(amber, 3));
            if (Document.Find<Component>(busway.SourceId) is { } feeder && feeder.LevelId == ActiveLevelId)
                DrawFootprint(dc, feeder, new Pen(amber, 2) { DashStyle = DashStyles.Dash });
        }

        foreach (var fitting in _selection.OfType<Component>().Where(fitting => fitting.LevelId == ActiveLevelId))
        {
            var placed = Connectors.Placed(Document, fitting);
            if (placed.Count == 0) continue;
            var open = MepSystems.OpenKinds(Document, fitting);
            foreach (var connector in placed)
            {
                var at = ModelToScreen(new Point2D(connector.At.X, connector.At.Y));
                var fill = new SolidColorBrush(ColourOf(connector.Connector.Kind));
                dc.DrawEllipse(fill, open.Contains(connector.Connector.Kind) && !connector.Connector.Optional ? OpenRing : ConnectorRing, at, 4, 4);
            }
        }
    }

    private void DrawFootprint(DrawingContext dc, Component fitting, Pen pen)
    {
        if (Document!.FindType<ComponentType>(fitting.TypeId) is not { } type) return;
        var outline = ComponentModel.Footprint(type, ComponentModel.FrameOf(fitting, 0));
        if (outline.Count < 3) return;

        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(ModelToScreen(outline[0]), false, true);
            context.PolyLineTo(outline.Skip(1).Select(ModelToScreen).ToList(), true, false);
        }

        geometry.Freeze();
        dc.DrawGeometry(null, pen, geometry);
    }
}
