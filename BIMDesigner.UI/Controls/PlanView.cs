using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using BIMDesigner.Core;
using BIMDesigner.Core.Annotation;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;
using Separator = System.Windows.Controls.Separator;
using PlacementMode = System.Windows.Controls.Primitives.PlacementMode;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Sheets;
using BIMDesigner.Core.Views;
using BIMDesigner.UI.Rendering;

// System.Windows.Window is in scope here, so the model's Window needs a name of its own.
using BimWindow = BIMDesigner.Core.Architecture.Window;

namespace BIMDesigner.UI.Controls;

public enum PlanTool
{
    Select,
    Wall,
    Door,
    Window,
    Room,
    RoomSeparator,

    /// <summary>Draws cavity barriers: lines in the voids over ceilings and in roof spaces, closing them up to the floor or roof over them.</summary>
    CavityBarrier,

    /// <summary>Draws lines in the view and nowhere else: a detail's linework, or a mark on a plan.</summary>
    DetailLine,

    /// <summary>Fills an outline clicked round with a pattern, in the view and nowhere else.</summary>
    FilledRegion,

    /// <summary>Draws a detail over and over along a line - brick courses, insulation, timbers - in the view and nowhere else.</summary>
    RepeatingDetail,

    /// <summary>Draws lines splitting an area plan into areas, on that plan only.</summary>
    AreaBoundary,

    /// <summary>Places an area in a space an area plan's boundaries close round.</summary>
    Area,

    /// <summary>Clicks fittings on and off the system being edited.</summary>
    EditSystem,

    /// <summary>Picks the equipment that feeds the system being edited.</summary>
    PickSource,

    /// <summary>Draws pipes: from a fitting's connector or a pipe, level at its run height, to a fitting or a pipe.</summary>
    Pipe,
    Duct,

    /// <summary>Draws cable trays, ladders, baskets and trunking (round 186).</summary>
    CableTray,

    /// <summary>Draws conduits, and busways (round 245).</summary>
    Conduit,
    Busway,

    /// <summary>Places a component of a loadable family: furniture, casework, a fixture.</summary>
    Component,

    /// <summary>Places an architectural column.</summary>
    Column,

    Floor,
    Ceiling,
    Roof,

    /// <summary>A roof by extrusion: the profile's line, then how far it runs back.</summary>
    RoofExtrusion,
    Grid,
    Section,
    Dimension,
    Tag,
    Text,
    Split,
    Trim,
    Offset,

    /// <summary>Brings a wall, gridline, edge or column onto a line picked first.</summary>
    Align,
    Mirror,
    Array,
    SplitGap,
    Paint,
    SplitFace,
    Rotate,
    Scale,
    Sweep,
    Reveal,

    /// <summary>Picks the junctions where walls meet, to change how they join.</summary>
    WallJoins,

    /// <summary>Joins two parallel walls near each other, so openings cut through both.</summary>
    JoinGeometry
,

    /// <summary>Cuts a rectangular opening through a wall where it is clicked.</summary>
    WallOpening,

    /// <summary>Carries a roof back into another and trims it there - a dormer's roof into the main roof.</summary>
    JoinRoof,

    /// <summary>Cuts the selected roof away under a dormer, between its walls.</summary>
    DormerOpening,

    /// <summary>Raises a flat roof's corners and points, adds points and split lines: its falls by hand.</summary>
    RoofShape,

    /// <summary>Clicks a whole dormer onto a roof's slope: walls, roof, join and opening.</summary>
    Dormer,

    /// <summary>Runs a fascia along the roof edges clicked, round the corners between them.</summary>
    Fascia,

    /// <summary>Hangs a gutter along the roof edges clicked.</summary>
    Gutter,

    /// <summary>Closes the underside of the overhang along the roof eaves clicked.</summary>
    Soffit,

    /// <summary>Builds an eave - closed, open, exposed rafter, box or abbreviated - under the roof eaves clicked.</summary>
    Eave,

    /// <summary>Stands a structural column - steel, timber or concrete - where it is clicked.</summary>
    StructuralColumn,

    /// <summary>Puts a strip footing under each wall clicked.</summary>
    WallFooting,

    /// <summary>Puts a pad footing under each structural column clicked, or on its own.</summary>
    PadFooting,

    /// <summary>Puts a raft under the building clicked inside, to the outside of its walls.</summary>
    Raft,

    /// <summary>Puts a ground beam on piles under each wall clicked, or a pile on its own.</summary>
    Piles,

    /// <summary>Runs a slab edge - a thickened edge, an edge beam, a kerb - along floor edges picked one after another.</summary>
    SlabEdge,

    /// <summary>Draws a mass: a box, a circle or an outline, so high and so topped.</summary>
    Mass,

    /// <summary>Makes a side of a mass into a wall.</summary>
    WallByFace,

    /// <summary>Makes a side of a mass into a curtain wall.</summary>
    CurtainByFace,

    /// <summary>Makes a mass's floors into floors.</summary>
    FloorByFace,

    /// <summary>Makes a mass's top into a roof.</summary>
    RoofByFace,

    /// <summary>Cuts an opening in a roof's face, square to its slope.</summary>
    FaceOpening,

    /// <summary>Makes a 3D view in perspective, from where the eye stands to where it looks.</summary>
    Camera,

    /// <summary>Draws the path a walkthrough follows.</summary>
    Walkthrough,

    /// <summary>Places an interior elevation marker in a room.</summary>
    InteriorElevation,

    /// <summary>Draws a callout's box: part of the plan, larger, as a view of its own.</summary>
    Callout,

    /// <summary>Draws a scope box: a box over part of the building that plans are cropped to.</summary>
    ScopeBox,

    /// <summary>Measures the angle between two walls or gridlines.</summary>
    AngularDimension,

    /// <summary>Measures a curved wall's radius, diameter or length along it.</summary>
    RadialDimension,

    /// <summary>Clouds what a revision changed: corner by corner, or two opposite corners.</summary>
    RevisionCloud,

    /// <summary>A keynote: an element's, a material's, or a key of its own, with a leader.</summary>
    Keynote,

    /// <summary>Puts a roof window in the roof slope clicked, lined up with it.</summary>
    RoofWindow,

    /// <summary>Cuts a shaft straight down through the roofs, floors and ceilings where it is clicked.</summary>
    Shaft,

    /// <summary>Puts a downpipe on the gutter clicked, down the wall under it.</summary>
    Downpipe,

    /// <summary>Puts a valve on the pipe clicked, where it is clicked.</summary>
    Valve,

    /// <summary>Puts a drain in the flat roof clicked; the roof falls to it.</summary>
    RoofDrain,

    /// <summary>Puts up a chimney stack where clicked, through the roof over it.</summary>
    Chimney,

    /// <summary>A stair: its foot, then which way is up, to the level above.</summary>
    Stair,

    /// <summary>A ramp: where it starts, then which way it runs - up from the ground, or down from a floor's edge.</summary>
    Ramp,

    /// <summary>A railing along the corners clicked, guarding a balcony, a terrace or a floor's edge.</summary>
    Railing,

    /// <summary>A beam from one click to the next, hung from this level; then the next on from it.</summary>
    Beam,

    /// <summary>A brace from its foot on this level to its top on the level over it - or two, crossed (round 234).</summary>
    Brace,

    /// <summary>A truss from where it bears at one end to where it bears at the other, on this level (round 237).</summary>
    Truss,

    /// <summary>Loads placed on the structure: at a point, along a line, over an area (round 236).</summary>
    PointLoad,
    LineLoad,
    AreaLoad,

    /// <summary>A spot level on the ground at each click, at the height the option bar says.</summary>
    Terrain,

    /// <summary>A region of the ground - a lawn, a path, paving - by its corners, or along a path's middle.</summary>
    Region,

    /// <summary>A joist layout, by the outline its joists fill.</summary>
    Joists,

    /// <summary>A pad graded into the ground, by its corners.</summary>
    Pad,

    /// <summary>The line round the property, by its corners.</summary>
    PropertyLine,

    /// <summary>A spot elevation at each click, reading the height there.</summary>
    SpotElevation
}

/// <summary>What clicking walls does to the selected placed sweep, when not simply selecting.</summary>
public enum SweepEditMode
{
    None,

    /// <summary>Each wall clicked is added to the sweep, or taken off it if it is already on.</summary>
    AddRemoveWalls,

    /// <summary>Clicking near an end of the sweep turns its return on or off there.</summary>
    ModifyReturns
}

/// <summary>
/// The 2D floor-plan editor surface.
///
/// This is deliberately not built from XAML controls: it draws the model directly in
/// <see cref="OnRender"/>, the way a CAD viewport works. Model space is millimetres with Y
/// pointing up; screen space is pixels with Y pointing down.
///
/// It renders the document, never its own copy of it. A wall drawn here is the same object
/// the property panel edits and the 3D view will later extrude.
/// </summary>
public partial class PlanView : FrameworkElement
{
    private const double MinPixelsPerMm = 0.002;   // ~500 m across a 1000 px viewport
    private const double MaxPixelsPerMm = 8.0;     // ~12 cm across a 1000 px viewport: close enough to draw a detail
    private const double MinGridPixelSpacing = 8.0;

    /// <summary>Screen-space radius for grabbing a grip, and for snapping to an endpoint.</summary>
    private const double GripPixelRadius = 7.0;
    private const double SnapPixelRadius = 12.0;

    /// <summary>
    /// Draws the contents of the plan. It is shared with the sheet view, so a plan placed in
    /// a viewport is this drawing rather than a second rendering of the same model.
    /// </summary>
    private readonly PlanRenderer _renderer = new();

    /// <summary>
    /// The storey below, drawn faintly underneath. It is a second renderer rather than a flag
    /// on the first because the whole difference is which ink it uses.
    /// </summary>
    private readonly PlanRenderer _underlayRenderer = new(AppTheme.Underlay);

    // The background grid and the editing affordances. Everything that is part of the drawing
    // itself lives on the renderer; what is left here is the graph paper and the handles.
    private readonly Pen _minorGridPen;
    private readonly Pen _majorGridPen;
    private readonly Pen _axisPen;
    private readonly Pen _selectedPen;
    private readonly Pen _previewPen;
    private readonly Pen _gripPen;
    private readonly Pen _snapPen;
    private readonly Pen _targetPen;
    private readonly Brush _gripBrush;
    private readonly Brush _bandFill;

    private BimDocument? _document;
    private Point2D? _pendingWallStart;

    /// <summary>An arc wall's end, once clicked, while its third point is being chosen.</summary>
    private Point2D? _pendingArcEnd;

    /// <summary>The points clicked so far on a spline wall, after its start.</summary>
    private readonly List<Point2D> _splinePoints = new();

    /// <summary>A freehand stroke being dragged out, in model space, or null.</summary>
    private List<Point2D>? _stroke;

    /// <summary>Which of a spline wall's points is being dragged, and its shape before the drag.</summary>
    private int _dragSplineIndex;
    private WallSpline? _dragOriginalSpline;

    /// <summary>
    /// The chain being drawn: the wall placed by the last click, and the first one with the
    /// click it started from. An offset chain pulls each corner round to where the offset
    /// lines cross, and closes the loop when the last click lands back on the first.
    /// </summary>
    private Wall? _chainWall;
    private Wall? _chainFirstWall;
    private Point2D _chainFirstClick;

    private Point2D _cursorModel;
    private bool _cursorIsSnapped;

    private bool _isPanning;
    private Point _panScreenAnchor;
    private Point2D _panModelAnchor;

    private GripKind _dragging = GripKind.None;
    private Point2D _dragAnchor;
    private Point2D _dragOriginalStart;
    private Point2D _dragOriginalEnd;
    private double _dragOriginalBulge;

    /// <summary>First wall picked by the trim tool, waiting for its target.</summary>
    private Wall? _trimSubject;

    /// <summary>Where that wall was clicked: the part of it to keep, where its target crosses it.</summary>
    private Point2D? _trimKeep;

    /// <summary>First end picked by the dimension tool, waiting for its second.</summary>
    private DimensionReference? _pendingDimension;

    /// <summary>Second end picked by the dimension tool, waiting for a click on where its line goes.</summary>
    private DimensionReference? _pendingDimensionEnd;

    private enum GripKind
    {
        None,

        /// <summary>Reshaping one wall by an end. There is no such grip for a set of them.</summary>
        Start,
        End,

        /// <summary>Bending one wall into an arc through the cursor, or straightening it.</summary>
        Bend,

        /// <summary>Moving one of the points a spline wall passes through.</summary>
        SplinePoint,

        /// <summary>Moving the corner where selected walls meet, and every wall end there with it.</summary>
        Corner,

        /// <summary>Moving whatever is selected, however much of it there is.</summary>
        Move,

        /// <summary>Reshaping one selected stair by one of its handles.</summary>
        Stair,

        /// <summary>Moving a handle on one selected railing, beam, piece of ground, region or joist layout.</summary>
        Handle,

        /// <summary>Moving a corner or a side of the plan's crop box.</summary>
        Crop
    }

    /// <summary>The last snapped point a move drag was applied at, and the total so far.</summary>
    private Point2D _dragLastPoint;
    private Vector2D _dragTotal;

    /// <summary>The rubber band being dragged out, when one is.</summary>
    private Point2D? _bandStart;
    private Point2D _bandEnd;

    public PlanView()
    {
        Focusable = true;
        ClipToBounds = true;

        _minorGridPen = MakePen(AppTheme.Pick(Color.FromRgb(0xEE, 0xF0, 0xF3), Color.FromRgb(0x2A, 0x2F, 0x37)), 1);
        _majorGridPen = MakePen(AppTheme.Pick(Color.FromRgb(0xDD, 0xE1, 0xE6), Color.FromRgb(0x3C, 0x44, 0x4F)), 1);
        _axisPen = MakePen(AppTheme.Pick(Color.FromRgb(0xB8, 0xC0, 0xCA), Color.FromRgb(0x5A, 0x66, 0x76)), 1.4);

        _selectedPen = MakePen(AppTheme.Pick(Color.FromRgb(0x0B, 0x6F, 0xC2), Color.FromRgb(0x5A, 0xAB, 0xFF)), 2.2);
        _previewPen = MakeDashedPen(AppTheme.Pick(Color.FromRgb(0x0B, 0x6F, 0xC2), Color.FromRgb(0x5A, 0xAB, 0xFF)), 1.4, 4, 3);
        _gripPen = MakePen(AppTheme.Pick(Color.FromRgb(0x0B, 0x6F, 0xC2), Color.FromRgb(0x5A, 0xAB, 0xFF)), 1.6);
        _snapPen = MakePen(AppTheme.Pick(Color.FromRgb(0x14, 0x9A, 0x5A), Color.FromRgb(0x4A, 0xE0, 0x9A)), 1.8);
        _targetPen = MakeDashedPen(AppTheme.Pick(Color.FromRgb(0xD0, 0x8A, 0x00), Color.FromRgb(0xFF, 0xC4, 0x4D)), 2.0, 5, 3);
        _gripBrush = Freeze(new SolidColorBrush(AppTheme.Pick(Colors.White, Color.FromRgb(0x17, 0x1A, 0x21))));
        _bandFill = Freeze(new SolidColorBrush(Color.FromArgb(0x1C, 0x5A, 0xAB, 0xFF)));
    }

    /// <summary>The project being drawn. Setting it re-subscribes and repaints.</summary>
    public BimDocument? Document
    {
        get => _document;
        set
        {
            if (ReferenceEquals(_document, value)) return;

            if (_document is not null)
                _document.Elements.CollectionChanged -= OnElementsChanged;

            _document = value;
            ModelMayHaveChanged();
            _selection.Clear();
            _pendingWallStart = null;
            _trimSubject = null;
            _dragging = GripKind.None;

            // Materials belong to the project, so their cached brushes go with the old one.
            _renderer.InvalidateBrushes();

            if (_document is not null)
                _document.Elements.CollectionChanged += OnElementsChanged;

            RaiseSelectionChanged();
            InvalidateVisual();
        }
    }

    /// <summary>
    /// The project's edit history. Every change the canvas makes goes through it, so
    /// drawing, dragging and splitting are undoable like any other edit.
    /// </summary>
    public UndoStack? History
    {
        get => _history;
        set
        {
            if (ReferenceEquals(_history, value)) return;
            _historyListener?.Stop();
            _history = value;
            _historyListener = value is null ? null : new UndoStackListener(value, ModelMayHaveChanged);
            ModelMayHaveChanged();
        }
    }

    private UndoStack? _history;

    public PlanTool ActiveTool { get; private set; } = PlanTool.Select;

    /// <summary>The wall type new walls are created with.</summary>
    public Guid ActiveWallTypeId { get; set; }

    /// <summary>The door type new doors are created with.</summary>
    public Guid ActiveDoorTypeId { get; set; }

    /// <summary>The floor type new floors are created with.</summary>
    public Guid ActiveFloorTypeId { get; set; }

    /// <summary>The ceiling type new ceilings are created with.</summary>
    public Guid ActiveCeilingTypeId { get; set; }

    /// <summary>The roof type new roofs are created with.</summary>
    public Guid ActiveRoofTypeId { get; set; }

    /// <summary>The pitch new roofs are laid at.</summary>
    public double ActiveRoofSlopeDegrees { get; set; } = RoofEdge.DefaultSlopeDegrees;

    /// <summary>The window type new windows are created with.</summary>
    public Guid ActiveWindowTypeId { get; set; }

    private Guid _activeLevelId;

    /// <summary>
    /// The level this plan shows. A floor plan is a cut through one storey: showing every
    /// level at once would pile the whole building onto one drawing.
    /// </summary>
    public Guid ActiveLevelId
    {
        get => _activeLevelId;
        set
        {
            if (_activeLevelId == value) return;

            _activeLevelId = value;

            // A callout belongs to its storey: another storey is its own plan.
            if (_activeCallout is { } callout && callout.LevelId != value) _activeCallout = null;

            // Nor is the old plan's crop box.
            _cropPicked = false;

            // Anything selected on the old level is no longer on this drawing.
            if (_selection.Any(element => !IsOnActiveLevel(element)))
                SelectMany(_selection.Where(IsOnActiveLevel).ToList());

            CancelPendingOperation();
            InvalidateVisual();
        }
    }

    /// <summary>
    /// Whether an element belongs on this plan. Grids are datums of the whole building, so
    /// they appear on every level - that is what lets storeys be lined up with each other.
    /// </summary>
    /// <summary>
    /// Whether an element belongs to this plan: on its level, and not filtered out of it. A
    /// hidden element cannot be picked either - clicking where nothing is drawn and getting
    /// something would be baffling.
    /// </summary>
    private bool IsOnActiveLevel(Element element) =>
        element is Grid && !Drafting ||
        ((element.LevelId == ActiveLevelId ||
          // A shaft is on every plan it passes up through, and a downpipe on every one it passes down through.
          (element is ShaftOpening shaft && Document is not null && Shafts.ShownOn(Document, shaft, ActiveLevelId)) ||
          (element is Downpipe pipe && Document is not null && DownpipeShownHere(pipe)) ||
          (element is Chimney chimney && Document is not null && Chimneys.ShownOn(Document, chimney, ActiveLevelId)) ||
          // A stack, a riser or any upright run on every storey it stands in.
          (element is Core.Mep.Pipe or Core.Mep.Duct or Core.Mep.ElectricalRun && Document is not null && Core.Mep.Risers.ShownOn(Document, element, ActiveLevelId)) ||
          // A scope box on every plan it reaches up through.
          (element is ScopeBox box && Document is not null && ScopeBoxes.Spans(Document, box, ActiveLevelId))) &&
         _shows(element));

    /// <summary>This view's filters, worked out once per repaint or pick rather than per element.</summary>
    private Func<Element, bool> _shows = _ => true;

    private void RefreshViewFilter() =>
        _shows = Document is null ? _ => true : Document.ViewSettings.FilterFor(Document, CurrentView);

    private IEnumerable<T> OnActiveLevel<T>() where T : Element =>
        Document?.All<T>().Where(IsOnActiveLevel) ?? Enumerable.Empty<T>();

    /// <summary>The location line new walls are drawn to.</summary>
    public WallLocationLine ActiveLocationLine { get; set; } = WallLocationLine.WallCentreline;

    /// <summary>
    /// How far new walls are set off the clicked line, in millimetres. Positive goes toward
    /// the exterior of the wall being drawn.
    /// </summary>
    public double DrawOffset { get; set; }

    /// <summary>
    /// Whether the wall being drawn has its exterior on the right of the drawing direction
    /// rather than the left. The spacebar swaps it mid-drawing.
    /// </summary>
    public bool DrawFlipped { get; private set; }

    /// <summary>
    /// What the wall tool draws: one wall at a time, straight or arc, or a whole closed shape
    /// placed with two clicks.
    /// </summary>
    public WallShape DrawShape
    {
        get => _drawShape;
        set
        {
            _drawShape = value;
            CancelArcTools();
            CancelShapedWall();
            _pendingWallStart = null;
            _pendingArcEnd = null;
            _splinePoints.Clear();
            _stroke = null;
            InvalidateVisual();
            _placementPreview = Array.Empty<Wall>();
            _placementPreviewAt = null;
        }
    }

    private WallShape _drawShape = WallShape.Line;

    private bool DrawArcs => _drawShape is WallShape.Arc or WallShape.PartialEllipse;

    /// <summary>
    /// The curve of an arc or partial-ellipse wall from its start and end through a third point,
    /// or null when the point is on the straight line between them.
    /// </summary>
    private WallCurve? ThreePointCurve(Point2D start, Point2D end, Point2D through)
    {
        if (_drawShape == WallShape.PartialEllipse)
            return WallShapes.PartialEllipse(start, end, through) is { } ellipse ? WallCurve.Of(start, end, 0, ellipse) : null;

        var bulge = WallCurve.BulgeThrough(start, end, through);
        return bulge == 0 ? null : WallCurve.Of(start, end, bulge);
    }

    /// <summary>A three-point wall moved off its clicks by the offset, toward the exterior side.</summary>
    private Wall ThreePointWall(WallCurve curve)
    {
        var placed = curve.Offset(DrawOffset * (DrawFlipped ? -1 : 1));
        return new Wall
        {
            Start = placed.Start,
            End = placed.End,
            Bulge = placed.Bulge,
            Ellipse = placed.Ellipse,
            TypeId = ActiveWallTypeId,
            LevelId = ActiveLevelId,
            LocationLine = ActiveLocationLine,
            Flipped = DrawFlipped
        };
    }

    /// <summary>Whether the shape being drawn is a closed one, placed whole with two clicks.</summary>
    private bool DrawsClosedShape => _drawShape is WallShape.Rectangle or WallShape.Polygon or WallShape.Circle or WallShape.Oval or WallShape.Ellipse;

    /// <summary>Whether new walls hang down from their level by <see cref="NewWallHeight"/>, like a foundation wall.</summary>
    public bool NewWallDepth { get; set; }

    /// <summary>The level new walls reach up to, or null for an unconnected height.</summary>
    public Guid? NewWallTopLevelId { get; set; }

    /// <summary>The unconnected height, or the depth, of new walls. Millimetres.</summary>
    public double NewWallHeight { get; set; } = 3000;

    /// <summary>
    /// Auto Join: a new wall laid against the face of one already there is joined to it, so the
    /// doors and windows of either cut through both.
    /// </summary>
    public bool AutoJoinWalls { get; set; }

    /// <summary>Auto Join and Lock: joined walls also move together.</summary>
    public bool LockJoinedWalls { get; set; }

    /// <summary>Joins a wall about to be placed to the walls its faces lie against, when Auto Join is on.</summary>
    private void JoinToTouching(Wall wall, IEnumerable<Wall>? alsoAgainst = null)
    {
        if (!AutoJoinWalls || Document is null || !WallLamination.CanJoin(Document, wall)) return;

        foreach (var other in WallLamination.Touching(Document, wall).Concat(alsoAgainst ?? Array.Empty<Wall>()))
            if (!wall.JoinedTo.Contains(other.Id) && WallLamination.CanJoin(Document, other)) wall.JoinedTo.Add(other.Id);

        wall.LockedToJoined = LockJoinedWalls && wall.JoinedTo.Count > 0 && WallLamination.CanLock(wall);
    }

    /// <summary>Gives a wall about to be placed the height or depth set on the option bar.</summary>
    private Wall Configured(Wall wall)
    {
        JoinToTouching(wall);

        if (NewWallDepth)
        {
            // Up to its own level, from that far below it.
            wall.TopLevelId = wall.LevelId;
            wall.TopOffset = 0;
            wall.BaseOffset = -NewWallHeight;
        }
        else if (NewWallTopLevelId is { } top && top != wall.LevelId)
        {
            wall.TopLevelId = top;
        }
        else
        {
            wall.UnconnectedHeight = NewWallHeight;
        }

        // Drawn into the end of a wall of a different thickness, it runs flush with that wall's
        // inner face rather than standing in the middle of it. Offset Across undoes it.
        if (Document is { } document && WallAlignment.OffsetFor(document, wall) is { } offset)
            wall.AcrossOffset = offset;

        return wall;
    }

    /// <summary>How many sides the polygon shape has.</summary>
    public int PolygonSides { get; set; } = 6;

    /// <summary>Whether the polygon's second click is a corner (inscribed) or the middle of a side.</summary>
    public bool PolygonInscribed { get; set; } = true;

    /// <summary>
    /// The shape from its first click to a second point, moved out by the offset toward the
    /// walls' exterior. Shift makes a rectangle square and an oval round.
    /// </summary>
    private IReadOnlyList<WallPiece> ShapeFrom(Point2D anchor, Point2D to)
    {
        var square = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        if (square && _drawShape is WallShape.Rectangle or WallShape.Oval or WallShape.Ellipse) to = WallShapes.SquareCorner(anchor, to);

        var pieces = _drawShape switch
        {
            WallShape.Rectangle => WallShapes.Rectangle(anchor, to),
            WallShape.Polygon => WallShapes.Polygon(anchor, to, PolygonSides, PolygonInscribed),
            WallShape.Circle => WallShapes.Circle(anchor, to),
            WallShape.Oval => WallShapes.Oval(anchor, to),
            WallShape.Ellipse => WallShapes.Ellipse(anchor, to),
            _ => Array.Empty<WallPiece>()
        };

        // The offset goes toward the exterior: outward, unless the walls have been flipped.
        return WallShapes.Offset(pieces, DrawFlipped ? -DrawOffset : DrawOffset);
    }

    /// <summary>
    /// Pick lines: a wall along the gridline clicked, its full length (specification section
    /// 3.1, "pick lines"). The offset moves it off the gridline toward the side clicked on, so
    /// walls can be set out a known distance from a grid.
    /// </summary>
    private void PickLine(Point2D raw)
    {
        if (Document is null) return;

        var tolerance = 6 / PixelsPerMm;
        var grid = OnActiveLevel<Grid>()
            .Select(g => (Grid: g, Distance: DistanceToSegment(raw, g.Start, g.End)))
            .Where(g => g.Distance <= tolerance)
            .OrderBy(g => g.Distance)
            .Select(g => g.Grid)
            .FirstOrDefault();

        if (grid is null)
        {
            HintChanged?.Invoke(this, "No gridline there. Click on a gridline to put a wall along it.");
            return;
        }

        var line = WallCurve.Of(grid.Start, grid.End, 0);
        var side = line.Locate(raw).Left >= 0 ? 1.0 : -1.0;

        var wall = Configured(new Wall
        {
            Start = line.At(0, DrawOffset * side),
            End = line.At(line.Length, DrawOffset * side),
            TypeId = ActiveWallTypeId,
            LevelId = ActiveLevelId,
            LocationLine = ActiveLocationLine,
            Flipped = DrawFlipped
        });

        Apply(new AddElementCommand(Document, wall, "Pick Line"));
        Select(wall);
        HintChanged?.Invoke(this, $"Wall placed on grid {grid.Name}. Click another gridline, or Esc to stop.");
    }

    /// <summary>The second click of a closed shape: every wall of it placed as one step.</summary>
    private void PlaceShape(Point2D model)
    {
        if (Document is null || _pendingWallStart is not { } anchor) return;

        var walls = WallShapes.Walls(ShapeFrom(anchor, model), ActiveWallTypeId, ActiveLevelId, ActiveLocationLine, DrawFlipped)
            .Select(Configured)
            .ToList();
        if (walls.Count == 0)
        {
            HintChanged?.Invoke(this, "Too small to build. Drag further from the first click.");
            return;
        }

        Apply(new AddElementsCommand(Document, walls, $"Draw {_drawShape}"));
        _pendingWallStart = null;
        SelectMany(walls);

        HintChanged?.Invoke(this, $"{walls.Count} walls placed. Click to start another {_drawShape.ToString().ToLowerInvariant()}.");
    }

    private string FirstClickHint() => _drawShape switch
    {
        WallShape.Spline => "Click points the wall curves through. Enter or a double click finishes, the first point closes a loop, Esc cancels.",
        WallShape.Arc => "Click where the arc ends. Space flips it, Esc cancels.",
        WallShape.TangentArc => "Click where the arc ends: it leaves the wall smoothly. Esc stops.",
        WallShape.Rectangle => "Click the opposite corner. Shift makes it square, Space flips the walls, Esc cancels.",
        WallShape.Polygon => PolygonInscribed
            ? "Click where a corner goes. Esc cancels."
            : "Click where the middle of a side goes. Esc cancels.",
        WallShape.Circle => "Click a point on the circle. Esc cancels.",
        WallShape.Oval => "Click the opposite corner of the oval. Shift makes it round, Esc cancels.",
        WallShape.Ellipse => "Click the opposite corner of the ellipse. Shift makes it round, Esc cancels.",
        WallShape.PartialEllipse => "Click the other end of the axis. Space flips it, Esc cancels.",
        _ => "Click again to set the end of the wall, or type its length. Space flips it, Esc cancels."
    };

    /// <summary>What a view is known as for its settings: this plan is the active level's.</summary>
    public ViewReference CurrentView => ActiveCallout is { } callout ? Callouts.Reference(callout)
        : ActiveDrafting is { } drafting ? Detailing.Reference(drafting)
        : ActiveAreaScheme is { } scheme ? AreaPlans.View(ActiveLevelId, scheme)
        : ActiveCeilingPlan ? CeilingPlans.View(ActiveLevelId)
        : BIMDesigner.Core.Mep.ServicesPlans.Plan(ActiveLevelId, ActiveDiscipline);

    /// <summary>
    /// The spacebar: flips the wall being drawn, or failing that every selected wall.
    /// Returns whether it did anything, so the key can be left alone otherwise.
    /// </summary>
    public bool Flip()
    {
        // Placing doors and windows: Space swaps the side the next one hinges from.
        if (ActiveTool is PlanTool.Door or PlanTool.Window)
        {
            _placeFlipHand = !_placeFlipHand;
            if (_openingPreview is not null) _openingPreview.FlipHand = _placeFlipHand;
            HintChanged?.Invoke(this, "Hinged the other side. Move the cursor to the side of the wall it should swing toward.");
            InvalidateVisual();
            return true;
        }

        // A curtain wall's door panel selected: Space mirrors it, as it does an ordinary door.
        if (_selection.Count == 1 && _selection[0] is CurtainPanel selectedPanel && Document is not null)
            return FlipCurtainPanel(selectedPanel, hand: false);

        // A door or window selected: Space flips which way it faces.
        if (_selection.Count == 1 && _selection[0] is Opening selectedOpening && Document is not null)
        {
            FlipFacing(selectedOpening);
            InvalidateVisual();
            return true;
        }

        if (ActiveTool == PlanTool.Wall)
        {
            DrawFlipped = !DrawFlipped;
            HintChanged?.Invoke(this, DrawFlipped
                ? "Exterior on the right of the drawing direction. Space swaps it back."
                : "Exterior on the left of the drawing direction. Space swaps it.");
            InvalidateVisual();
            return true;
        }

        var walls = _selection.OfType<Wall>().ToList();
        if (Document is null || walls.Count == 0) return false;

        Apply(new FlipWallsCommand(walls));
        ModelChanged?.Invoke(this, EventArgs.Empty);

        InvalidateVisual();
        return true;
    }

    public DetailLevel DetailLevel { get; set; } = DetailLevel.Fine;

    private bool _showUnderlay = true;

    /// <summary>
    /// Whether the storey below is drawn faintly under this one (specification section 6.1).
    /// </summary>
    public bool ShowUnderlay
    {
        get => _showUnderlay;
        set
        {
            if (_showUnderlay == value) return;

            _showUnderlay = value;
            InvalidateVisual();
        }
    }

    /// <summary>Zoom, expressed as screen pixels per model millimetre.</summary>
    public double PixelsPerMm { get; private set; } = 0.05;

    /// <summary>Model point (mm) shown at the centre of the viewport.</summary>
    public Point2D ViewCentre { get; private set; } = new(5000, 4000);

    /// <summary>Where the plan looks and how near: kept over the project read again, and put back as it was.</summary>
    public (Point2D Centre, double PixelsPerMm) Framing
    {
        get => (ViewCentre, PixelsPerMm);
        set
        {
            ViewCentre = value.Centre;
            PixelsPerMm = Clamp(value.PixelsPerMm);
            RaiseViewChanged();
        }
    }

    public double GridStepMm { get; set; } = 100;

    public double SnapStepMm { get; set; } = 100;

    private readonly List<Element> _selection = new();

    /// <summary>
    /// Everything selected. Editing works on the set, so moving, mirroring, copying and
    /// deleting are all one operation whether one thing is picked or forty.
    /// </summary>
    public IReadOnlyList<Element> SelectedElements => _selection;

    /// <summary>
    /// The element the property panel shows: the one selected, or the last of several.
    ///
    /// Several elements have no single set of parameters, so the panel shows the most recently
    /// picked rather than nothing - that is the one the user was last thinking about.
    /// </summary>
    public Element? SelectedElement => _selection.Count == 0 ? null : _selection[^1];

    /// <summary>
    /// The selection when it is exactly one wall, which is what grips act on. Grips reshape a
    /// single wall; there is no sensible end grip for a set of them.
    /// </summary>
    public Wall? SelectedWall => _selection.Count == 1 ? _selection[0] as Wall : null;

    public bool IsSelected(Element element) => _selection.Contains(element);

    public event EventHandler<Point2D>? CursorMoved;
    public event EventHandler? SelectionChanged;

    /// <summary>An imported drawing double-clicked: its layers to show or hide.</summary>
    public event EventHandler<CadUnderlay>? UnderlayLayersRequested;
    public event EventHandler? ViewChanged;
    public event EventHandler? ModelChanged;

    /// <summary>Raised with a line of guidance for the status bar as tools change state.</summary>
    public event EventHandler<string>? HintChanged;

    /// <summary>Raised with why, when a door cannot be turned to open a way it would hit something over it.</summary>
    public event EventHandler<string>? DoorRefused;

    /// <summary>Raised when a section marker is drawn, so its view can be opened at once.</summary>
    public event EventHandler<SectionMarker>? SectionPlaced;

    public double ZoomPercent => PixelsPerMm / 0.05 * 100.0;

    // ---- placed sweeps and reveals ------------------------------------------------

    /// <summary>The sweep type the Sweep tool places, and the reveal type the Reveal tool places.</summary>
    public Guid ActiveSweepTypeId { get; set; }

    public Guid ActiveRevealTypeId { get; set; }

    /// <summary>Whether new sweeps stand upright at the click rather than running along the wall.</summary>
    public bool NewSweepVertical { get; set; }

    /// <summary>How high a new lying sweep sits above its wall's base. Millimetres.</summary>
    public double NewSweepHeight { get; set; }

    /// <summary>What clicking walls does to the selected placed sweep just now.</summary>
    public SweepEditMode SweepEdit { get; private set; }

    /// <summary>Modify Returns: whether a clicked end is given a return, or cut straight.</summary>
    public bool ReturnOnClick { get; set; } = true;

    private PlacedSweep? _sweepEditTarget;

    /// <summary>Raised when an Add/Remove Walls or Modify Returns mode starts or stops.</summary>
    public event EventHandler? SweepEditChanged;

    /// <summary>
    /// Add Point: clicks on the selected wall put points on it to drag its shape out by. Ends
    /// when the selection is no longer one wall.
    /// </summary>
    public bool AddingWallPoints
    {
        get => _addingWallPoints;
        set
        {
            if (_addingWallPoints == value) return;
            _addingWallPoints = value && _selection.Count > 0 && _selection.All(element => element is Wall);
            if (_addingWallPoints)
                HintChanged?.Invoke(this, "Click on the wall to add a point, then drag the round grip to shape it. Double-click a point to remove it. Esc when done.");
            WallPointModeChanged?.Invoke(this, EventArgs.Empty);
            InvalidateVisual();
        }
    }

    private bool _addingWallPoints;

    public event EventHandler? WallPointModeChanged;

    /// <summary>
    /// A click that shapes a wall: on one of its points, a double click removes it; anywhere
    /// else on the wall, a point is added there. Returns whether the click was taken.
    /// </summary>
    private bool ShapeWallAt(Wall wall, Point2D raw, bool doubleClick)
    {
        if (Document is null) return false;

        if (SplineGripAt(wall, raw) is { } index)
        {
            // A single click on a point is the start of dragging it.
            if (!doubleClick) return false;

            var fewer = WallPoints.RemovePoint(wall, index);
            Apply(new ReshapeSplineWallCommand(wall, wall.Spline, fewer, "Remove Wall Point"));
            InvalidateVisual();
            HintChanged?.Invoke(this, fewer is null ? "Last point removed: the wall is straight again." : "Point removed.");
            return true;
        }

        var reach = (Document.GetWallType(wall)?.Width ?? 0) / 2 + 4 / PixelsPerMm;
        if (wall.LocationCurve.DistanceTo(raw) > reach) return false;

        // A spline wall takes another smooth point; any other wall a corner, splitting it in two
        // straight walls that meet there.
        if (!wall.IsSpline)
        {
            AddCorner(wall, raw);
            return true;
        }

        if (WallPoints.AddPoint(wall, raw) is not { } more)
        {
            HintChanged?.Invoke(this, "Too close to an end or another point to add one there.");
            return true;
        }

        Apply(new ReshapeSplineWallCommand(wall, wall.Spline, more, "Add Wall Point"));
        InvalidateVisual();
        HintChanged?.Invoke(this, "Point added. Drag its round grip to reshape the curve; double-click it to remove it.");
        return true;
    }

    /// <summary>
    /// A corner point on a wall: split where it was clicked, the two halves selected, so the
    /// round grip between them can be dragged at once.
    /// </summary>
    private void AddCorner(Wall wall, Point2D raw)
    {
        if (Document is null) return;

        var curve = wall.LocationCurve;
        var along = curve.Locate(raw).Along;
        var margin = Math.Max(curve.Length * 0.02, 8 / PixelsPerMm);
        if (along < margin || along > curve.Length - margin)
        {
            HintChanged?.Invoke(this, "Too close to the end of the wall to add a point there.");
            return;
        }

        var split = new SplitWallCommand(Document, wall, curve.PointAt(along));
        Apply(split);

        var selection = _selection.Where(element => !ReferenceEquals(element, wall)).ToList();
        selection.Add(wall);
        selection.Add(split.Remainder);
        SelectMany(selection);

        HintChanged?.Invoke(this, "Point added. Drag the round grip to pull the corner anywhere; double-click it to take it out.");
        InvalidateVisual();
    }

    /// <summary>
    /// Where two or more selected walls meet end to end, under the cursor: a corner that can be
    /// dragged. Only with more than one wall selected - a single wall's ends have their own grips.
    /// </summary>
    private Point2D? CornerAt(Point2D model)
    {
        var radius = GripPixelRadius / PixelsPerMm;
        return Corners().Cast<Point2D?>().FirstOrDefault(corner => corner!.Value.DistanceTo(model) <= radius);
    }

    /// <summary>The points where two or more selected walls meet end to end.</summary>
    private IReadOnlyList<Point2D> Corners()
    {
        var walls = _selection.OfType<Wall>().ToList();
        if (walls.Count < 2) return Array.Empty<Point2D>();

        var corners = new List<Point2D>();
        foreach (var end in walls.SelectMany(w => new[] { w.Start, w.End }))
        {
            if (corners.Any(c => c.DistanceTo(end) <= WallJoins.JoinTolerance)) continue;
            if (walls.Count(w => w.Start.DistanceTo(end) <= WallJoins.JoinTolerance || w.End.DistanceTo(end) <= WallJoins.JoinTolerance) >= 2)
                corners.Add(end);
        }

        return corners;
    }

    /// <summary>Takes a corner out, making its two walls one straight wall again. Returns whether it could.</summary>
    private bool RemoveCorner(Point2D corner)
    {
        if (Document is null) return false;

        var walls = WallCorners.At(Document, ActiveLevelId, corner);
        if (walls.Count != 2 || !WallCorners.CanMerge(walls[0].Wall, walls[1].Wall))
        {
            HintChanged?.Invoke(this, walls.Count == 2
                ? "These two walls cannot become one: they differ in type, or one is curved or has an edited profile."
                : "More than two walls meet here, so there is no single wall to make of them.");
            return true;
        }

        var (keep, remove) = (walls[0].Wall, walls[1].Wall);
        Apply(new MergeWallsCommand(Document, keep, remove));
        SelectMany(_selection.Where(element => !ReferenceEquals(element, remove)).ToList());
        HintChanged?.Invoke(this, "Point taken out: the two walls are one straight wall again.");
        InvalidateVisual();
        return true;
    }

    // The walls whose ends are being dragged with a corner, and where they were before.
    private readonly List<(Wall Wall, bool AtStart, Point2D Start, Point2D End)> _cornerWalls = new();

    private void BeginCornerDrag(Point2D corner, Point2D raw)
    {
        if (Document is null) return;
        if (RefusePinned(WallCorners.At(Document, ActiveLevelId, corner).Select(entry => (Element)entry.Item1), "moved")) return;

        _cornerWalls.Clear();
        foreach (var (wall, atStart) in WallCorners.At(Document, ActiveLevelId, corner))
            _cornerWalls.Add((wall, atStart, wall.Start, wall.End));

        _dragging = GripKind.Corner;
        _dragAnchor = raw;
        CaptureMouse();
        Cursor = Cursors.SizeAll;
    }

    /// <summary>Starts Add/Remove Walls or Modify Returns on the selected placed sweep.</summary>
    public void BeginSweepEdit(SweepEditMode mode)
    {
        if (SelectedElement is not PlacedSweep sweep || mode == SweepEditMode.None)
        {
            EndSweepEdit();
            return;
        }

        SetTool(PlanTool.Select);
        _sweepEditTarget = sweep;
        SweepEdit = mode;
        HintChanged?.Invoke(this, mode == SweepEditMode.AddRemoveWalls
            ? "Click walls to add them to the sweep, or take them off it. Esc when done."
            : "Click near an end of the sweep to give it the return or straight cut chosen in the options bar. Esc when done.");
        SweepEditChanged?.Invoke(this, EventArgs.Empty);
    }

    public void EndSweepEdit()
    {
        if (SweepEdit == SweepEditMode.None) return;
        SweepEdit = SweepEditMode.None;
        _sweepEditTarget = null;
        SweepEditChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Places a sweep or reveal on the wall clicked, on the face nearer the click: along the wall
    /// at the height set on the options bar, or upright at the click (Revit's Wall: Sweep).
    /// </summary>
    private void PlaceSweep(Point2D raw, SweepKind kind)
    {
        if (Document is null) return;

        if (HitTestWall(raw) is not { } wall || Document.GetWallType(wall) is not { } wallType)
        {
            HintChanged?.Invoke(this, $"A {kind.ToString().ToLowerInvariant()} goes on a wall. Click one, on the face it belongs on.");
            return;
        }

        if (Document.IsCurtainWall(wall))
        {
            HintChanged?.Invoke(this, "That is a curtain wall: sweeps and reveals go on ordinary walls.");
            return;
        }

        var typeId = kind == SweepKind.Sweep ? ActiveSweepTypeId : ActiveRevealTypeId;
        if (Document.FindType<WallSweepType>(typeId) is not { } type || type.Kind != kind)
        {
            HintChanged?.Invoke(this, $"Pick a {kind.ToString().ToLowerInvariant()} type on the options bar first.");
            return;
        }

        var (along, across) = wall.Locate(wallType.Structure, raw);
        var placed = new PlacedSweep
        {
            TypeId = type.Id,
            LevelId = wall.LevelId,
            Kind = kind,
            Side = across >= 0 ? WallSide.Exterior : WallSide.Interior,
            Vertical = NewSweepVertical,
            Elevation = Math.Max(0, NewSweepHeight),
            Along = Math.Clamp(Units.SnapToGrid(along, SnapStepMm), 0, wall.Length)
        };
        placed.HostWallIds.Add(wall.Id);

        Apply(new AddElementCommand(Document, placed, $"Place Wall {kind}"));
        Select(placed);
        HintChanged?.Invoke(this, $"{type.Name} placed on the {placed.Side.ToString().ToLowerInvariant()} face. Click another wall, or Esc.");
    }

    /// <summary>A click while Add/Remove Walls or Modify Returns is on. True if it was used.</summary>
    private bool SweepEditClick(Point2D raw)
    {
        if (Document is null || _sweepEditTarget is not { } sweep || !Document.Elements.Contains(sweep)) return false;

        if (SweepEdit == SweepEditMode.AddRemoveWalls)
        {
            if (HitTestWall(raw) is not { } wall) return true;

            var hosts = sweep.HostWallIds.ToList();
            if (hosts.Contains(wall.Id))
            {
                if (hosts.Count == 1)
                {
                    HintChanged?.Invoke(this, "A sweep needs one wall. Delete it instead to take it off its last wall.");
                    return true;
                }

                hosts.Remove(wall.Id);
            }
            else if (!Document.IsCurtainWall(wall))
            {
                hosts.Add(wall.Id);
            }

            Apply(new EditPlacedSweepCommand(sweep, hosts, sweep.ReturnAtStart, sweep.ReturnAtEnd, "Add/Remove Walls"));
            HintChanged?.Invoke(this, $"The sweep is on {hosts.Count} wall{(hosts.Count == 1 ? "" : "s")}. Click more, or Esc when done.");
            return true;
        }

        if (SweepEdit == SweepEditMode.ModifyReturns)
        {
            var walls = sweep.HostWallIds.Select(id => Document.Find<Wall>(id)).OfType<Wall>().ToList();
            if (walls.Count == 0) return true;

            // The sweep's own two ends: where its first wall starts and its last wall ends.
            var nearStart = raw.DistanceTo(walls[0].Start) <= raw.DistanceTo(walls[^1].End);
            Apply(new EditPlacedSweepCommand(sweep, sweep.HostWallIds,
                nearStart ? ReturnOnClick : sweep.ReturnAtStart,
                nearStart ? sweep.ReturnAtEnd : ReturnOnClick,
                "Modify Returns"));
            var now = nearStart ? sweep.ReturnAtStart : sweep.ReturnAtEnd;
            HintChanged?.Invoke(this, $"That end now {(now ? "returns round the wall end" : "is cut straight")}. A return shows where the wall end is exposed.");
            return true;
        }

        return false;
    }

    /// <summary>The placed sweep or reveal under the cursor, drawn beside or in a wall face.</summary>
    private PlacedSweep? HitTestSweep(Point2D model) => SweepsAt(model).FirstOrDefault();

    /// <summary>Every placed sweep or reveal under the cursor.</summary>
    private IEnumerable<PlacedSweep> SweepsAt(Point2D model)
    {
        if (Document is null) return Array.Empty<PlacedSweep>();
        var reach = 5 / PixelsPerMm;

        return OnActiveLevel<PlacedSweep>().Where(placed => IsOnSweep(placed, model, reach)).ToList();
    }

    private bool IsOnSweep(PlacedSweep placed, Point2D model, double reach)
    {
        if (Document is null) return false;

        foreach (var id in placed.HostWallIds)
        {
            if (Document.Find<Wall>(id) is not { } wall || Document.GetWallType(wall) is not { } type) continue;
            if (placed.On(Document, wall) is not { } sweep) continue;

            var (along, across) = wall.Locate(type.Structure, model);
            var half = type.Width / 2;
            var sign = sweep.Side == WallSide.Exterior ? 1.0 : -1.0;
            var outward = sign * across - half;

            var (from, to) = sweep.Vertical ? (sweep.Along - sweep.Height / 2, sweep.Along + sweep.Height / 2) : (0.0, wall.Length);
            var (inner, outer) = sweep.Kind == SweepKind.Reveal ? (-sweep.Depth, 0.0) : (sweep.Offset, sweep.Offset + sweep.Depth);

            if (along >= from - reach && along <= to + reach && outward >= inner - reach && outward <= outer + reach)
                return true;
        }

        return false;
    }

    public void SetTool(PlanTool tool)
    {
        // Another tool leaves a sketch without making anything - the window asks first. The
        // Roof, Floor and Ceiling tools themselves open one, as Revit's do, rather than placing
        // anything: a roof's footprint, a floor's or a ceiling's boundary.
        var sketchTool = _sketchTarget switch { SketchTarget.Floor => PlanTool.Floor, SketchTarget.Ceiling => PlanTool.Ceiling, _ => PlanTool.Roof };
        if (IsSketching && tool != sketchTool) EndSketch();

        ActiveTool = tool;
        CancelPendingOperation();
        if (tool is not (PlanTool.EditSystem or PlanTool.PickSource)) (EditingSystem, EditingBusway) = (null, null);

        if (!IsSketching && tool is PlanTool.Roof or PlanTool.Floor or PlanTool.Ceiling)
        {
            if (tool == PlanTool.Roof) BeginRoofSketch();
            else BeginSlabSketch(tool == PlanTool.Ceiling ? SketchTarget.Ceiling : SketchTarget.Floor);
            return;
        }
        _joinFirst = null;
        if (_selectedJunctions.Count > 0)
        {
            _selectedJunctions.Clear();
            JunctionsChanged?.Invoke(this, EventArgs.Empty);
        }

        Cursor = tool == PlanTool.Select ? Cursors.Arrow : Cursors.Cross;
        HintChanged?.Invoke(this, DefaultHintFor(tool));
    }

    private static string DefaultHintFor(PlanTool tool) => tool switch
    {
        PlanTool.Wall => "Click to set the wall start, click again to set the end. Esc cancels.",
        PlanTool.Door => "Click a wall where the door should go.",
        PlanTool.Sweep => "Click a wall on the face the sweep goes on. Set the height, or Vertical, above.",
        PlanTool.Reveal => "Click a wall on the face the reveal is cut into. Set the height, or Vertical, above.",
        PlanTool.Window => "Click a wall where the window should go.",
        PlanTool.Grid => "Click to start a gridline, click again to finish it.",
        PlanTool.Section => "Click to start the cut line, click again to finish it.",
        PlanTool.Dimension => "Click what to measure from, what to measure to, then where the dimension line goes - or, with String ticked, each thing in turn and a double-click where its line goes. Esc cancels.",
        PlanTool.AngularDimension => "Click a wall or gridline, then another, then where the arc goes - in the angle to measure.",
        PlanTool.RadialDimension => "Click a curved wall, then where the dimension goes.",
        PlanTool.RevisionCloud => "Click round what changed, corner by corner; double-click the last. Two corners make a rectangle.",
        PlanTool.Keynote => "Click what the keynote is of, then where its box goes.",
        PlanTool.Tag => "Click an element to tag it.",
        PlanTool.Text => "Click where the note goes, then type it. Double-click a note to change it.",
        PlanTool.Room => "Click inside a space enclosed by walls.",
        PlanTool.Component => "Click where the component should go; on a wall for one fixed to a face. Space turns it.",
        PlanTool.Column => "Click where the column should stand. Space turns it a quarter turn.",
        PlanTool.StructuralColumn => "Click where the structural column stands - or select gridlines and use At Grids. Space turns it a quarter turn.",
        PlanTool.WallFooting => "Click a wall: a strip footing goes under it, as wide and as deep as the rules ask, the masonry on it up to the wall.",
        PlanTool.Raft => "Click inside the building: a raft goes under it to the outside of its walls and a little beyond, thickened round its edge and under the walls inside.",
        PlanTool.Piles => "Click a wall: a ground beam goes under it on piles at its ends and no more than 3 m apart, each as long as its load asks in the clay - or click anywhere for a pile on its own.",
        PlanTool.PadFooting => "Click a structural column: a pad goes under it, sized for the load it brings down and as deep as the rules ask - or click anywhere for a pad on its own.",
        PlanTool.Floor => "Pick the walls round the floor, or click inside a room for all of it; draw holes inside. Finish ✓ makes the floor.",
        PlanTool.Ceiling => "Pick the walls round the ceiling, or click inside a room for all of it; draw holes inside. Finish ✓ makes the ceiling.",
        PlanTool.Roof => "Pick Walls: hover just outside a wall and click - the roof edge goes on that face. Finish ✓ when the outline closes.",
        PlanTool.RoofExtrusion => "Roof by Extrusion: click where the profile's line starts, then where it ends, then how far the roof runs back from it.",
        PlanTool.Split => "Click a wall where it should be split.",
        PlanTool.SplitGap => "Click a wall where the joint goes: it is split in two with the Joint Gap between them.",
        PlanTool.Paint => "Pick a material above, then click a wall's face: in plan on the side to paint, or anywhere on it in an elevation or the 3D view.",
        PlanTool.SplitFace => "Open an elevation or the 3D view and click two opposite corners on a wall's face to split that part off it.",
        PlanTool.Trim => "Click the wall to trim or extend - on the part to keep, where it runs past - then the wall to trim or extend it to.",
        PlanTool.Offset => "Click on or beside a wall, on the side the copy should go - it shows dashed. Set the distance above.",
        PlanTool.Align => "Click the line to align to - a wall's face or centreline, or a gridline - then what is to come onto it.",
        PlanTool.Mirror => "Select what to mirror first, then click two points on the mirror line.",
        PlanTool.Array => "Select what to repeat first, then click two points for the spacing - or tick Radial and click the centre to repeat it round.",
        PlanTool.Rotate => "Select what to rotate first. Click where the angle starts, then where it ends - or type an Angle and press Enter.",
        PlanTool.Scale => "Select what to scale first, set the scale above, then click the point it is scaled about.",
        PlanTool.WallJoins => "Click the square at a wall join to change it; Ctrl+click adds more. Then choose on the option bar.",
        PlanTool.JoinGeometry => "Click a wall, then a parallel wall beside it (up to 150 mm away) to join them, or two joined walls to unjoin them.",
        PlanTool.JoinRoof => "Click the edge of the roof to join - a dormer's back edge - then the roof it runs into. Click a joined roof's edge to unjoin it.",
        PlanTool.DormerOpening => "Click the dormer's roof: the selected roof is cut away under it, between its walls.",
        PlanTool.RoofShape => "Click a corner or a point to raise it to the rise on the options bar; inside the roof to add a point; Ctrl+click two points for a split line.",
        PlanTool.Dormer => "Click on a roof's slope where the dormer's front wall should be. Shape and size are on the options bar.",
        PlanTool.Fascia => "Click a roof's edges one after another: the fascia runs along them all, round the corners. Esc finishes it.",
        PlanTool.Gutter => "Click a roof's eaves one after another: the gutter hangs along them all. Esc finishes it.",
        PlanTool.Eave => "Click a roof's eaves one after another: the eave is built under them all - its rafters, and the soffit, frieze, moulding and brackets its type has - the roof cut back to its rafters over it. Esc finishes it.",
        PlanTool.Soffit => "Click a roof's eaves or verges one after another: the soffit closes the overhang under them, back to the wall - under a verge sloping with the roof. Esc finishes it.",
        PlanTool.SlabEdge => "Click a floor's edges one after another: the slab edge runs along them all, round the corners. Click one again to take it off; Esc finishes it.",
        PlanTool.Mass => "Draw the mass's footprint - a box by two corners, a circle by its centre and a point on it, or an outline by its corners - so high and so topped as the option bar says.",
        PlanTool.WallByFace => "Click the edge of a mass, in plan or on its face in 3D: a wall is made on that face, its outside on it.",
        PlanTool.CurtainByFace => "Click the edge of a mass, in plan or on its face in 3D: a curtain wall is made on that face.",
        PlanTool.FloorByFace => "Click a mass: floors are made at its mass floors - every level through it, if it has none yet.",
        PlanTool.RoofByFace => "Click a mass: its top is made a roof - flat, pitched as its top slopes, or up from its foot to a point.",
        PlanTool.FaceOpening => "Click on a roof's face where the opening's middle goes: it is cut square to the slope, as wide across it and as long up it as the option bar says.",
        PlanTool.Camera => "Click where the camera stands, then where it looks: a 3D view in perspective from eye height above this floor.",
        PlanTool.Walkthrough => "Click along the way a camera is to go, and double-click where it ends: a walkthrough, played in the 3D view.",
        PlanTool.InteriorElevation => "Click in a room: a marker looking at each of its four walls, each a view cropped to the room, its floor and ceiling.",
        PlanTool.Callout => "Click two corners of the part of the plan to call out: it becomes a view of its own, at 1:50 and fine detail, under Callouts.",
        PlanTool.ScopeBox => "Click two corners of a box over part of the building: it stands on this storey and reaches up through those over it. A plan set to it in Properties is cropped to it.",
        PlanTool.RoofWindow => "Click on a roof's slope where the roof window's middle goes: it lies in the slope, lined up with it, the roof cut away under it. The type is on the option bar.",
        PlanTool.Chimney => "Click where the chimney stack goes: it rises from this storey up through the roof over it, as far above it as the height rule asks, capped with a pot on each flue. Size and flues on the option bar.",
        PlanTool.Stair => "Click where the stair's first riser goes, then which way is up: it runs up to the level above, its risers worked out from the storey's height, and cuts its opening in the floor over it. Shape, turn and width are on the option bar.",
        PlanTool.Ramp => "Click where the ramp starts, then which way it runs: up from the ground to this storey's floor, or - from the edge of a floor, a doorway or a terrace - down to the ground. Its flights and landings it lays out itself, as Approved Document M or the ADA asks at the gradient on the option bar.",
        PlanTool.Railing => "Click along where the railing runs - each corner - and double-click where it ends, or click its first point to take it all the way round. It stands on the floor, balcony or terrace under it. To guard a whole balcony or terrace, pick it and use Guard Edges.",
        PlanTool.Beam => "Click where the beam starts, then where it ends: it hangs from this level, its top there, under the floor it carries - the next starts where it ended. Type and offset are on the option bar; Esc to stop.",
        PlanTool.Truss => "Click where the truss bears at one end - on a column, a beam or a wall - then where it bears at the other. It stands on this level, its bearing chord's underside there; type, offset and bearing chord are on the option bar; Esc to stop.",
        PlanTool.Brace => "Click where the brace's foot is, then where its top is: it runs up from this level to the one over it, pinned to the columns and beams it meets. Type, top level, offsets and Crossed - an X, two at once - are on the option bar; Esc to stop.",
        PlanTool.PointLoad => "Click where the load is: it goes on what is under it at this level - a column, a beam, a bearing wall's head, a floor or roof plate, or a floor that spans onto its beams and walls - in the case of the nature on the option bar.",
        PlanTool.LineLoad => "Click where the line load starts, then where it ends: along the beams and wall heads it runs on, or across the floor it is over.",
        PlanTool.AreaLoad => "Click the corners of the area the load is over, and its first again to close it - or double-click: on the floors and roofs under it, the whole of each or the part.",
        PlanTool.RoomSeparator => "Click where the room separator starts, then where it ends: rooms are bounded by it where there is no wall - the next starts where it ended. Esc to stop.",
        PlanTool.CavityBarrier => "Click where the cavity barrier starts, then where it ends: it closes the void over the ceilings, or the roof space, up to the floor or roof over it - along the line of a wall that stops short, or across a large void. The next starts where it ended. Esc to stop.",
        PlanTool.DetailLine => "Click where the detail line starts, then where it ends - or type its length: the next starts where it ended. Esc to stop.",
        PlanTool.FilledRegion => "Click the corners of the region to fill, then its first again or double-click. Esc to stop.",
        PlanTool.RepeatingDetail => "Click where the repeating detail starts, then where it ends - or type its length: the detail on the option bar is drawn along it, to its left, at its true size. Esc to stop.",
        PlanTool.AreaBoundary => "On an area plan, click where the area boundary starts, then where it ends - or type its length: the next starts where it ended. Areas are measured within the boundaries and the storey's outline. Esc to stop.",
        PlanTool.Area => "On an area plan, click in each space its area boundaries close round to place an area there: it is named and numbered on, and measured as the plan measures the storey.",
        PlanTool.Valve => "Click a pipe where the valve goes: a servicing valve, to be made a stopvalve, a double check valve or a drain-off tap in Properties.",
        PlanTool.Pipe => "Click a fitting's connector, the end of a pipe or a point along one - or anywhere - where the pipe starts; then where it goes. It runs level at the height on the option bar and rises or drops to the fitting or pipe it ends at.",
        PlanTool.Duct => "Click a spigot - a heat recovery unit's, a valve's, an outside terminal's - the end of a duct or a point along one, or anywhere, where the duct starts; then where it goes. It runs level at the height on the option bar and rises or drops to the spigot or duct it ends at.",
        PlanTool.CableTray => "Click where a cable tray starts - anywhere, or a tray's end - then each point it runs to, level with its underside at the offset on the option bar; end it on another tray's end. Esc to stop",
        PlanTool.Conduit => "Click where a conduit starts - a socket, a switch, a light or a board, a conduit's end, a cable tray, or anywhere - then each point it runs to, at the height on the option bar; end it on a fitting, a conduit or a tray. It carries the circuits of the fitting it goes to. Esc to stop",
        PlanTool.Busway => "Click the board a busway is fed from, another busway's end, or anywhere - then each point it runs to, level at the offset on the option bar. Then select it and use Edit System to click the boards tapped off it. Esc to stop",
        PlanTool.Terrain => "Click where each spot level goes, at the elevation on the option bar - three make the ground, and each one after adds to it. Or read a points file in with Import Points.",
        PlanTool.Region => "Click the corners of the region of ground - a lawn, paving, gravel, planting - and its first again to close it; or, drawing a path, click along its middle and double-click where it ends. It lies on the ground, following it.",
        PlanTool.Joists => "Click the corners of the outline the joists fill - the faces of what carries their ends - and its first again to close it. They run across the short way, at the spacing on the option bar, and stop short of a stairwell, with trimmers across its ends.",
        PlanTool.Pad => "Click the corners of the pad - a patio, a drive, a terrace - and its first again to close it. The ground is cut down or made up to its height on the option bar, and battered back to the ground round it; set its fall in Properties.",
        PlanTool.PropertyLine => "Click the corners of the property, and its first again to close it: its area, and each side's length and bearing. Give it a setback on the option bar to keep the building behind it.",
        PlanTool.SpotElevation => "Click where to read a height: the floor, ramp, pad or ground there, written beside it - FFL +0.000, GL -0.450.",
        PlanTool.RoofDrain => "Click on a flat roof where a drain goes: the roof's insulation is tapered to fall to it - at the roof's Drainage Fall, 1 in 40 to start - in valleys from its corners, with ridges between drains.",
        PlanTool.Downpipe => "Click on a gutter where the downpipe goes: an outlet in its bottom, a swan neck back to the wall, down the wall to the ground and a shoe at its foot. Its size and section come from the gutter's type.",
        PlanTool.Shaft => "Click where the shaft's middle goes: it is cut straight down through the roof on this level, or up through the floor of the level above. Shape and size are on the option bar.",
        PlanTool.WallOpening => "Click a wall where the opening goes. Set its size on the option bar; change it afterwards in Properties.",
        _ => "Click to select, TAB for alternates, Ctrl+click to add, or drag a box. Drag a selection to move it."
    };

    /// <summary>Tells the window the selection changed. Add Point is for one wall, so it ends with any other selection.</summary>
    private void RaiseSelectionChanged()
    {
        // A run of arrow-key nudges belongs to the selection it started on: once that changes,
        // the next press starts a move of its own rather than growing the last one.
        _nudgeRun = null;

        if (_selection.Count == 0 || !_selection.All(element => element is Wall)) AddingWallPoints = false;
        if (ActiveTool == PlanTool.Select && LockGrips().Count > 0)
            HintChanged?.Invoke(this, "Another wall lies against this one: click the padlock on their shared face to lock them together, so they move as one.");
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Replaces the selection with one element, or clears it.</summary>
    public void Select(Element? element) =>
        SelectMany(element is null ? Array.Empty<Element>() : new[] { element });

    /// <summary>
    /// Picks what was clicked in another view, the 3D view. A dormer's roof or wall picks the
    /// whole dormer, as a group is picked; clicked again once the dormer is picked, the part.
    /// </summary>
    public void SelectPicked(Element? element)
    {
        if (Document is not null && Dormers.Of(Document, element) is { } dormer &&
            Dormers.Parts(Document, dormer) is var parts && !(parts.Count == _selection.Count && parts.All(IsSelected)))
        {
            SelectMany(parts);
            ReportSelection();
            return;
        }

        Select(element);
    }

    public void SelectMany(IEnumerable<Element> elements)
    {
        UnpickCrop();
        var replacement = WithGroups(elements).Distinct().ToList();
        if (replacement.SequenceEqual(_selection)) return;

        _selection.Clear();
        _selection.AddRange(replacement);

        RaiseSelectionChanged();
        InvalidateVisual();
    }

    /// <summary>Adds an element to the selection, or takes it out if it is already in.</summary>
    public void ToggleSelected(Element element)
    {
        // A group, or anything in one, goes in or out whole.
        var whole = WithGroups(new[] { element }).ToList();
        if (whole.Count > 1)
        {
            if (whole.All(_selection.Contains)) _selection.RemoveAll(whole.Contains);
            else _selection.AddRange(whole.Where(part => !_selection.Contains(part)));
        }
        else if (!_selection.Remove(element)) _selection.Add(element);

        RaiseSelectionChanged();
        InvalidateVisual();
    }

    /// <summary>Everything on this storey, which is what Ctrl+A means on a floor plan.</summary>
    public void SelectAllOnLevel()
    {
        if (Document is null) return;
        RefreshViewFilter();

        SelectMany(Document.Elements.Where(IsOnActiveLevel).Where(element => element is not Sheet));
        HintChanged?.Invoke(this, $"{_selection.Count} selected.");
    }

    /// <summary>
    /// Select All Instances: everything of the selected elements' types - shown on this storey,
    /// or in the whole project, every storey. Something with no type takes in all of its kind -
    /// every room, every gridline - and a group every group of its name. What stands in a group
    /// goes with its group, so is left out. How many were selected. Public so tests can drive it.
    /// </summary>
    public int SelectAllInstances(bool wholeProject)
    {
        if (Document is null) return 0;
        RefreshViewFilter();

        // Picked in a group, a member stands for its group: the group's kind is what is meant.
        bool Grouped(Element element) => element is not Group && Groups.Of(Document, element) is { } group && !ReferenceEquals(group, EditingGroup);
        var picked = _selection.Where(element => !Grouped(element)).ToList();
        if (picked.Count == 0)
        {
            HintChanged?.Invoke(this, "Select one of them first, then Select All Instances.");
            return 0;
        }

        var types = picked.Where(element => element is not Group && element.TypeId != Guid.Empty).Select(element => element.TypeId).ToHashSet();
        var kinds = picked.Where(element => element is not Group && element.TypeId == Guid.Empty).Select(element => element.GetType()).ToHashSet();
        var groups = picked.OfType<Group>().Select(group => group.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Alike(Element element) => element switch
        {
            Group group => groups.Contains(group.Name),
            _ when element.TypeId != Guid.Empty => types.Contains(element.TypeId),
            _ => kinds.Contains(element.GetType())
        };

        // Shown here: on this storey and not hidden in it - a door or window by its wall's storey.
        bool Here(Element element) => IsOnActiveLevel(element) ||
                                      element is Opening opening && Document.Find<Wall>(opening.HostWallId) is { } wall && IsOnActiveLevel(wall) && _shows(element);
        var alike = Document.Elements.Where(element => element is not Sheet && Alike(element) && !Grouped(element)).ToList();
        var chosen = wholeProject ? alike : alike.Where(Here).ToList();
        var leftInGroups = Document.Elements.Count(element => Alike(element) && Grouped(element) && (wholeProject || Here(element)));

        SelectMany(chosen);
        var elsewhere = wholeProject ? chosen.Count(element => !Here(element)) : alike.Count - chosen.Count;
        var named = types.Count + kinds.Count + groups.Count == 1
            ? picked[0] is Group onlyGroup ? onlyGroup.Name
            : picked[0].TypeId != Guid.Empty && Document.ElementTypes.FirstOrDefault(type => type.Id == picked[0].TypeId) is { } type ? type.Name
            : picked[0].Category.ToString()
            : $"of {types.Count + kinds.Count + groups.Count} kinds";
        HintChanged?.Invoke(this, $"{chosen.Count} {named} selected{(wholeProject ? " in the whole project" : " on this storey")}"
                                  + (elsewhere > 0 ? wholeProject ? $" - {elsewhere} of them on other storeys or hidden here" : $" - {elsewhere} more on other storeys or hidden here" : string.Empty)
                                  + (leftInGroups > 0 ? $"; {leftInGroups} in groups left with their groups" : string.Empty) + ".");
        return chosen.Count;
    }

    public void DeleteSelected()
    {
        if (Document is null || _selection.Count == 0) return;
        if (RefusePinned(_selection, "deleted")) return;

        Apply(new DeleteElementsCommand(Document, _selection.ToList()));
        Select(null);
    }

    /// <summary>Runs a change through the history, or directly when there is none.</summary>
    private void Apply(IUndoableCommand command)
    {
        FollowedCommand? divided = null;
        if (Document is not null)
        {
            // What it adds - in a step of its own, or among others, as the wall tool's corner and offset steps are.
            static IEnumerable<Element> Adds(IUndoableCommand step) => step switch
            {
                AddElementCommand one => new[] { one.Element },
                AddElementsCommand many => many.Elements,
                CompositeCommand steps => steps.Commands.SelectMany(Adds),
                _ => Array.Empty<Element>()
            };
            IReadOnlyList<Element> added = Adds(command).ToList();

            // What is put on a storey stands on its floor's top, not in it; and a floor or flat roof
            // put in under what is there already lifts it onto its top - in the same step.
            command = FloorSurfaces.Standing(Document, command);

            // A floor put in across walls, or a wall put up through a floor, divides the wall
            // there - and a floor with a room over it is made a storey - in the same step too.
            if (added.Any(element => element is Slab or Wall))
            {
                var document = Document;
                command = divided = new FollowedCommand(command, () => Storeys.Divide(document, added));
            }
        }

        if (History is not null) History.Execute(command);
        else command.Redo();
        if (divided?.Said is { } said) HintChanged?.Invoke(this, said);
    }

    /// <summary>
    /// Abandons whatever multi-click operation is part-way through. Returns whether there was
    /// one, so Esc can fall through to clearing the selection when there was nothing to cancel.
    /// </summary>
    public bool CancelPendingOperation()
    {
        var changed = CloseTypedLength()
                      | CancelImageScale()
                      | CancelImageCrop()
                      | CancelStair()
                      | CancelRamp()
                      | CancelRailing()
                      | CancelBeam()
                      | CancelBrace()
                      | CancelTruss()
                      | CancelLineLoad()
                      | CancelRoomSeparator()
                      | CancelCavityBarrier()
                      | CancelDetailLine()
                      | CancelAreaBoundary()
                      | CancelRepeatingDetail()
                      | CancelPipe()
                      | CancelDuct()
                      | CancelCableTray()
                      | CancelGround()
                      | CancelOutline()
                      | CancelExtrusion()
                      | CancelRoofJoin()
                      | CancelRoofEdgePick()
                      | CancelSlabEdgePick()
                      | CancelMass()
                      | CancelCamera()
                      | CancelCallout()
                      | CancelScopeBox()
                      | CancelDimensionTools()
                      | CancelAlign()
                      | CancelRevisionTools()
                      | CancelSplitFace()
                      | CancelArcTools()
                      | CancelShapedWall()
                      || _pendingWallStart is not null
                      || _rehosting is not null
                      || PastePending
                      || _rehostingComponent is not null
                      || _attachingColumns is not null
                      || AddingWallPoints
                      || _stroke is not null
                      || _trimSubject is not null
                      || _pendingDimension is not null
                      || _bandStart is not null
                      || _rotateFrom is not null
                      || _rotateCentre is not null
                      || _placingRotateCentre
                      || SweepEdit != SweepEditMode.None;

        ResetRotate();

        EndSweepEdit();
        AddingWallPoints = false;
        _rehosting = null;
        PastePending = false;
        if (_rehostingComponent is not null)
        {
            _rehostingComponent = null;
            PickNewHostChanged?.Invoke(this, EventArgs.Empty);
        }

        if (_attachingColumns is not null)
        {
            _attachingColumns = null;
            AttachColumnsChanged?.Invoke(this, EventArgs.Empty);
        }

        _pendingWallStart = null;
        _trimSubject = null;
        _pendingDimension = null;
        _pendingDimensionEnd = null;
        _bandStart = null;
        _pendingArcEnd = null;
        _splinePoints.Clear();
        _stroke = null;

        if (!changed) return false;

        HintChanged?.Invoke(this, DefaultHintFor(ActiveTool));
        InvalidateVisual();
        return true;
    }

    /// <summary>Repaints after the model was edited from outside, e.g. the property panel.</summary>
    public void RefreshModel()
    {
        ModelMayHaveChanged();
        InvalidateVisual();
    }

    public void ZoomToFit()
    {
        // A drafting view round what is drawn in it, at a detail's size; empty, a sheet's width at 1:5.
        if (Document is not null && ActiveDrafting is { } drafting && ActualWidth > 0 && ActualHeight > 0)
        {
            var drawn = ViewExtent.Of(Document, Detailing.Reference(drafting));
            if (drawn.IsEmpty) drawn = new BoundingBox2D(-500, -350, 500, 350);
            PixelsPerMm = Clamp(Math.Min(ActualWidth / Math.Max(drawn.Width + 100, 200), ActualHeight / Math.Max(drawn.Height + 100, 200)));
            ViewCentre = drawn.Centre;
            RaiseViewChanged();
            return;
        }

        // A callout, or a plan cropped, round its box.
        var points = Document is null ? new List<Point2D>() : CropRegion is { } crop
            ? new List<Point2D> { new(crop.MinX, crop.MinY), new(crop.MaxX, crop.MaxY) }
            : ExtentPoints(Document).ToList();

        if (points.Count == 0 || ActualWidth <= 0 || ActualHeight <= 0)
        {
            PixelsPerMm = 0.05;
            ViewCentre = new Point2D(5000, 4000);
        }
        else
        {
            var (minX, maxX) = (points.Min(p => p.X), points.Max(p => p.X));
            var (minY, maxY) = (points.Min(p => p.Y), points.Max(p => p.Y));

            const double marginMm = 1000;
            var widthMm = Math.Max(maxX - minX, 1000) + marginMm * 2;
            var heightMm = Math.Max(maxY - minY, 1000) + marginMm * 2;

            PixelsPerMm = Clamp(Math.Min(ActualWidth / widthMm, ActualHeight / heightMm));
            ViewCentre = new Point2D((minX + maxX) / 2, (minY + maxY) / 2);
        }

        RaiseViewChanged();
    }

    /// <summary>
    /// Everything a zoom to fit has to take in: walls, bowed ones by their curve; the outlines
    /// of floors and roofs, overhangs and all; the notes on the drawing - dimensions set off
    /// from the walls, tags, rooms, grids and sections; and drawings imported to work over.
    /// </summary>
    private static IEnumerable<Point2D> ExtentPoints(BimDocument document)
    {
        // A picture by its corners.
        foreach (var picture in document.All<ImageUnderlay>())
            foreach (var corner in picture.Corners) yield return corner;

        // An imported drawing by the corners of what it holds.
        foreach (var underlay in document.All<CadUnderlay>())
            if (underlay.Bounds is { IsEmpty: false } box)
            {
                yield return new Point2D(box.MinX, box.MinY);
                yield return new Point2D(box.MaxX, box.MaxY);
            }

        foreach (var wall in document.Walls)
        {
            var curve = wall.LocationCurve;
            for (var i = 0; i <= 16; i++) yield return curve.PointAt(curve.Length * i / 16);
        }

        foreach (var slab in document.All<Slab>())
        foreach (var point in slab.Boundary) yield return point;

        foreach (var element in document.Elements)
        {
            switch (element)
            {
                case Dimension dimension:
                    var (from, to) = dimension.GetDimensionLine(document);
                    yield return from;
                    yield return to;
                    break;
                case Tag tag: yield return tag.Position; break;
                case TextNote note: yield return note.Position; break;
                case Room room: yield return room.Location; break;
                case Column column: yield return column.Location; break;
                case Component component:
                    // All of it - a tree's spread, a car's length - not just its middle.
                    if (document.FindType<ComponentType>(component.TypeId) is { } family)
                        foreach (var point in ComponentModel.Footprint(family, ComponentModel.FrameOf(component, 0))) yield return point;
                    else
                        yield return component.Location;
                    break;
                case Ramp ramp:
                    foreach (var point in Ramps.Layout(document, ramp).Footprint) yield return point;
                    break;
                case SitePad pad:
                    foreach (var point in pad.Boundary) yield return point;
                    break;
                case PropertyLine line:
                    foreach (var point in line.Boundary) yield return point;
                    break;
                case SpotElevation spot: yield return spot.Location; break;
                case Grid grid:
                    yield return grid.Start;
                    yield return grid.End;
                    break;
                case SectionMarker section:
                    yield return section.Start;
                    yield return section.End;
                    break;
            }
        }
    }

    private void OnElementsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        ModelMayHaveChanged();
        _hoverCandidates.Clear();
        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    // ---- coordinate conversion -------------------------------------------------

    /// <summary>Where a point of the model lands on the screen.</summary>
    public Point ScreenFor(Point2D model) => ModelToScreen(model);

    /// <summary>
    /// Where the pointer is taken to be, in the view, in place of the mouse: so a script - a test, a
    /// session played back - can click and drag at points of its choosing. Null to follow the mouse.
    /// </summary>
    public Point? PointerAt { get; set; }

    private Point Pointer(MouseEventArgs e) => PointerAt ?? e.GetPosition(this);

    /// <summary>Where a point of the model is in the view, at its zoom and pan now.</summary>
    public Point ScreenPointOf(Point2D model) => ModelToScreen(model);

    private Point ModelToScreen(Point2D model) => new(
        ActualWidth / 2 + (model.X - ViewCentre.X) * PixelsPerMm,
        ActualHeight / 2 - (model.Y - ViewCentre.Y) * PixelsPerMm);

    private Point2D ScreenToModel(Point screen) => new(
        ViewCentre.X + (screen.X - ActualWidth / 2) / PixelsPerMm,
        ViewCentre.Y - (screen.Y - ActualHeight / 2) / PixelsPerMm);

    /// <summary>A point on the drawing grid: the project's step on a plan, a millimetre in a drafting view - a detail is drawn finer.</summary>
    private Point2D SnapToGrid(Point2D model) => new(
        Units.SnapToGrid(model.X, Drafting ? 1 : SnapStepMm),
        Units.SnapToGrid(model.Y, Drafting ? 1 : SnapStepMm));

    /// <summary>
    /// Snaps to a wall end or a gridline crossing in preference to the drawing grid.
    ///
    /// Wall ends matter because walls that share an exact endpoint are what lets them mitre.
    /// Grid crossings matter because setting a building out against its grid is the entire
    /// reason for having one - a grid you cannot snap to is decoration.
    /// </summary>
    private Point2D SnapPoint(Point2D model, Wall? ignore, out bool snappedToFeature)
    {
        snappedToFeature = false;
        if (Document is null) return SnapToGrid(model);

        var best = model;
        var bestDistance = SnapPixelRadius / PixelsPerMm;
        var found = false;

        void Consider(Point2D candidate)
        {
            var distance = candidate.DistanceTo(model);
            if (distance >= bestDistance) return;

            best = candidate;
            bestDistance = distance;
            found = true;
        }

        foreach (var wall in OnActiveLevel<Wall>())
        {
            if (ReferenceEquals(wall, ignore)) continue;

            Consider(wall.Start);
            Consider(wall.End);
        }

        if (!Drafting) foreach (var crossing in Grids.Intersections(Document)) Consider(crossing);

        // Detail lines' ends and filled regions' corners: a detail is drawn line to line.
        foreach (var detail in OnActiveLevel<DetailLine>().Where(detail => !ReferenceEquals(detail, _snapIgnore)))
        {
            Consider(detail.Start);
            Consider(detail.End);
        }

        foreach (var filled in OnActiveLevel<FilledRegion>().Where(filled => !ReferenceEquals(filled, _snapIgnore)))
            foreach (var corner in filled.Boundary) Consider(corner);

        // Repeating details' ends, to run one on from another.
        foreach (var repeating in OnActiveLevel<RepeatingDetail>().Where(repeating => !ReferenceEquals(repeating, _snapIgnore)))
        {
            Consider(repeating.Start);
            Consider(repeating.End);
        }

        // Area boundaries' ends, on the area plan they split.
        foreach (var boundary in AreaBoundariesShown.Where(boundary => !ReferenceEquals(boundary, _snapIgnore)))
        {
            Consider(boundary.Start);
            Consider(boundary.End);
        }

        // The corners of floors, balconies, terraces and roofs on this level and the one above - a
        // stair set out under a balcony's edge - railings' corners, beams' ends, columns, stairs' heads.
        // A terrace that is the roof of the storey below, or a balcony set down, is at this level's height whatever level it is on.
        var above = Levels.Above(Document, ActiveLevelId)?.Id;
        var height = Document.FindLevel(ActiveLevelId)?.Elevation ?? 0;
        var slabs = Document.All<Slab>().Where(slab => slab.Boundary.Count >= 3
            && (slab.LevelId == ActiveLevelId || slab.LevelId == above || Math.Abs(slab.GetTopElevation(Document) - height) <= Stairs.FloorReach)).ToList();
        foreach (var slab in slabs)
            foreach (var corner in slab.Boundary) Consider(corner);
        // Not the points of what is being dragged by its handles: its corner would land back where it was.
        foreach (var railing in OnActiveLevel<Railing>().Where(railing => !ReferenceEquals(railing, _snapIgnore)))
            foreach (var corner in railing.Path) Consider(corner);
        foreach (var beam in OnActiveLevel<Beam>().Where(beam => !ReferenceEquals(beam, _snapIgnore)))
        {
            Consider(beam.Start);
            Consider(beam.End);
        }

        foreach (var column in OnActiveLevel<Column>()) Consider(column.Location);

        // An imported drawing's ends and corners, so walls can be traced over it - and where nothing else is near, a point along its lines.
        var traced = new List<Point2D>();
        foreach (var underlay in OnActiveLevel<CadUnderlay>().Where(underlay => !ReferenceEquals(underlay, _snapIgnore)))
        {
            var (ends, along) = underlay.Near(model, SnapPixelRadius / PixelsPerMm);
            foreach (var end in ends) Consider(end);
            traced.AddRange(along);
        }
        foreach (var stair in Document.All<Stair>().Where(stair => stair.LevelId == ActiveLevelId || stair.TopLevelId == ActiveLevelId))
            foreach (var (from, to) in Stairs.Layout(Document, stair).Arrivals)
            {
                Consider(from);
                Consider(to);
            }

        // Nothing to land on there, putting a stair, a railing or an outline down: onto the nearest
        // edge of a floor or a balcony, or a wall's line - round it, where it curves.
        if (!found && ActiveTool is PlanTool.Stair or PlanTool.Ramp or PlanTool.Railing or PlanTool.Region or PlanTool.Joists or PlanTool.Pad or PlanTool.PropertyLine)
        {
            void Along(Point2D a, Point2D b)
            {
                var way = b - a;
                var length = way.Dot(way);
                if (length < 1) return;
                Consider(a + way * Math.Clamp((model - a).Dot(way) / length, 0, 1));
            }

            foreach (var slab in slabs)
                for (var i = 0; i < slab.Boundary.Count; i++) Along(slab.Boundary[i], slab.Boundary[(i + 1) % slab.Boundary.Count]);
            foreach (var wall in OnActiveLevel<Wall>().Where(wall => !ReferenceEquals(wall, ignore) && wall.Length > 1))
                Consider(wall.LocationCurve.PointAt(Math.Clamp(wall.LocationCurve.Locate(model).Along, 0, wall.LocationCurve.Length)));
        }

        if (!found)
            foreach (var point in traced) Consider(point);

        snappedToFeature = found;
        return found ? best : SnapToGrid(model);
    }

    // ---- input -----------------------------------------------------------------

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var screen = Pointer(e);

        if (_isPanning)
        {
            ViewCentre = new Point2D(
                _panModelAnchor.X - (screen.X - _panScreenAnchor.X) / PixelsPerMm,
                _panModelAnchor.Y + (screen.Y - _panScreenAnchor.Y) / PixelsPerMm);
            RaiseViewChanged();
            return;
        }

        var raw = ScreenToModel(screen);

        if (IsSketching)
        {
            SketchHover(raw);
            CursorMoved?.Invoke(this, raw);
            return;
        }

        // A freehand stroke follows the mouse for as long as the button is down.
        if (_stroke is not null)
        {
            if (e.LeftButton == MouseButtonState.Pressed && _stroke[^1].DistanceTo(raw) * PixelsPerMm >= 2)
            {
                _stroke.Add(raw);
                InvalidateVisual();
            }

            return;
        }

        if (_dragging != GripKind.None)
        {
            DragTo(raw);
            return;
        }

        if (_bandStart is not null)
        {
            _bandEnd = raw;
            InvalidateVisual();
            return;
        }

        // Feature snapping only matters where a point has to land exactly on something: a
        // wall end so walls mitre, and a dimension end so the dimension follows the model.
        // Showing the marker while placing a room or a door would suggest a precision those
        // tools do not have and do not need.
        if (ActiveTool == PlanTool.RoofExtrusion)
        {
            // Roof by Extrusion locks onto wall corners as well, and names what it found.
            ExtrusionHover(raw);
        }
        else if (ActiveTool is PlanTool.Fascia or PlanTool.Gutter or PlanTool.Soffit or PlanTool.Eave)
        {
            RoofEdgeHover(raw);
            _cursorModel = raw;
            _cursorIsSnapped = false;
        }
        else if (ActiveTool == PlanTool.SlabEdge)
        {
            SlabEdgeHover(raw);
            _cursorModel = raw;
            _cursorIsSnapped = false;
        }
        else if (ActiveTool == PlanTool.Mass && ActiveMassFootprint != MassFootprint.Outline)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
            InvalidateVisual();
        }
        else if (ActiveTool == PlanTool.RoofWindow)
        {
            RoofWindowHover(raw);
            _cursorModel = raw;
            _cursorIsSnapped = false;
        }
        else if (ActiveTool == PlanTool.Chimney)
        {
            _cursorModel = SnapToGrid(raw);
            _cursorIsSnapped = false;
            ChimneyHover(_cursorModel);
        }
        else if (ActiveTool == PlanTool.Stair)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
            StairHover(_cursorModel);
        }
        else if (ActiveTool == PlanTool.Ramp)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
            RampHover(_cursorModel);
        }
        else if (ActiveTool == PlanTool.Railing)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
            RailingHover(_cursorModel);
        }
        else if (ActiveTool == PlanTool.Beam)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
            BeamHover(_cursorModel);
        }
        else if (ActiveTool == PlanTool.Brace)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
            BraceHover(_cursorModel);
        }
        else if (ActiveTool == PlanTool.Truss)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
            TrussHover(_cursorModel);
        }
        else if (ActiveTool is PlanTool.PointLoad or PlanTool.LineLoad)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
            LineLoadHover(_cursorModel);
        }
        else if (ActiveTool == PlanTool.Pipe)
        {
            _cursorModel = raw;
            PipeHover(raw);
        }
        else if (ActiveTool == PlanTool.Duct)
        {
            _cursorModel = raw;
            DuctHover(raw);
        }
        else if (ActiveTool is PlanTool.CableTray or PlanTool.Conduit or PlanTool.Busway)
        {
            _cursorModel = raw;
            CableTrayHover(raw);
        }
        else if (ActiveTool == PlanTool.RoomSeparator)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
            RoomSeparatorHover(_cursorModel);
        }
        else if (ActiveTool == PlanTool.CavityBarrier)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
            CavityBarrierHover(_cursorModel);
        }
        else if (ActiveTool == PlanTool.DetailLine)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
            DetailHover(_cursorModel);
        }
        else if (ActiveTool == PlanTool.RepeatingDetail)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
            RepeatingHover(_cursorModel);
        }
        else if (ActiveTool == PlanTool.AreaBoundary)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
            AreaBoundaryHover(_cursorModel);
        }
        else if (ActiveTool == PlanTool.Terrain)
        {
            _cursorModel = SnapToGrid(raw);
            _cursorIsSnapped = false;
            GroundHover(_cursorModel);
        }
        else if (ActiveTool is PlanTool.Region or PlanTool.Joists or PlanTool.Pad or PlanTool.PropertyLine or PlanTool.FilledRegion or PlanTool.AreaLoad || ActiveTool == PlanTool.Mass)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
            OutlineHover(_cursorModel);
        }
        else if (ActiveTool == PlanTool.SpotElevation)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
            InvalidateVisual();
        }
        else if (ActiveTool == PlanTool.RoofDrain)
        {
            _cursorModel = SnapToGrid(raw);
            _cursorIsSnapped = false;
            DrainHover(_cursorModel);
        }
        else if (ActiveTool == PlanTool.Downpipe)
        {
            DownpipeHover(raw);
            _cursorModel = raw;
            _cursorIsSnapped = false;
        }
        else if (ActiveTool == PlanTool.Shaft)
        {
            _cursorModel = SnapToGrid(raw);
            _cursorIsSnapped = false;
            ShaftHover(_cursorModel);
        }
        else if (ActiveTool == PlanTool.FaceOpening)
        {
            _cursorModel = raw;
            _cursorIsSnapped = false;
            FaceOpeningHover(raw);
        }
        else if (ActiveTool is PlanTool.Camera or PlanTool.Walkthrough or PlanTool.InteriorElevation or PlanTool.Callout or PlanTool.ScopeBox)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
            CameraHover(_cursorModel);
        }
        else if (ActiveTool == PlanTool.Dormer)
        {
            DormerHover(raw);
            _cursorModel = SnapToGrid(raw);
            _cursorIsSnapped = false;
        }
        else if (ActiveTool is PlanTool.Wall or PlanTool.Dimension or PlanTool.Section
            or PlanTool.Mirror or PlanTool.Array or PlanTool.Rotate or PlanTool.Scale)
        {
            _cursorModel = SnapPoint(raw, null, out _cursorIsSnapped);
        }
        else if (ActiveTool is PlanTool.Offset or PlanTool.Align)
        {
            // Which side of the wall the cursor is decides where the copy goes, shown as it moves.
            _cursorModel = raw;
            _cursorIsSnapped = false;
            InvalidateVisual();
        }
        else
        {
            _cursorModel = SnapToGrid(raw);
            _cursorIsSnapped = false;
        }

        CursorMoved?.Invoke(this, _cursorModel);

        // What is being pasted follows the cursor until it is clicked down.
        if (PastePending) InvalidateVisual();

        UpdateHoverCursor(raw);

        // The door or window a click here would place, shown where it would go - or, on a
        // curtain wall, the panel a click would turn into a door.
        if (ActiveTool is PlanTool.Door or PlanTool.Window)
        {
            _openingPreview = OpeningAt(raw, ActiveTool == PlanTool.Door, out _);
            _curtainDoorPreview = ActiveTool == PlanTool.Door ? CurtainDoorAt(raw) : null;
            InvalidateVisual();
        }

        // Placing against walls: the walls a click here would make, shown before it is made.
        if (ActiveTool == PlanTool.Wall && _drawShape is WallShape.BySegment or WallShape.ByRoom &&
            (_placementPreviewAt is not { } last || last.DistanceTo(raw) * PixelsPerMm > 6))
        {
            _placementPreview = PlacementAt(raw, out _);
            _placementPreviewAt = raw;
            InvalidateVisual();
        }

        if (ActiveTool == PlanTool.Select && _dragging == GripKind.None && _bandStart is null && SweepEdit == SweepEditMode.None)
            UpdateHover(raw);

        // What is being drawn, or turned, or scaled, follows the cursor as it goes - not only
        // when it snaps to something.
        if (_pendingWallStart is not null || _pendingDimension is not null || _cursorIsSnapped ||
            ActiveTool is PlanTool.Rotate or PlanTool.Scale or PlanTool.Mirror or PlanTool.Array)
            InvalidateVisual();
    }

    /// <summary>Shows a move cursor over a grip so the wall reads as draggable.</summary>
    private void UpdateHoverCursor(Point2D raw)
    {
        if (ActiveTool != PlanTool.Select) return;

        var overGrip = SelectedWall is not null && GripAt(SelectedWall, raw) != GripKind.None || StairGripAt(raw) is not null || HandleAt(raw) is not null;
        var overSelection = HitTest(raw) is { } hit && IsSelected(hit);

        Cursor = overGrip || overSelection ? Cursors.SizeAll : Cursors.Arrow;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();

        if (Document is null) return;
        var raw = ScreenToModel(Pointer(e));

        // A click where the line ends instead of the length being typed for it.
        CloseTypedLength();

        // While a roof is being sketched, every click belongs to the sketch.
        if (IsSketching)
        {
            SketchClick(raw);
            return;
        }

        // While a picture is being scaled, the clicks are its two points.
        if (ImageScaleAt(raw) || ImageCropAt(raw)) return;

        // A double-click on a callout's box opens its view.
        if (ActiveTool == PlanTool.Select && e.ClickCount == 2 && OpenCalloutAt(raw)) return;

        // Double-clicking a roof opens its sketch, as it does in Revit - or, for a roof by
        // extrusion, its profile. A floor or ceiling opens its boundary.
        if (ActiveTool == PlanTool.Select && e.ClickCount == 2 && HitTest(raw) is Roof doubleClicked)
        {
            Select(doubleClicked);
            if (doubleClicked.IsExtrusion) EditProfileRequested?.Invoke(this, doubleClicked);
            else EditFootprint();
            return;
        }

        // Double-clicking an imported drawing opens its layers.
        if (ActiveTool == PlanTool.Select && e.ClickCount == 2 && HitTest(raw) is CadUnderlay underlayClicked)
        {
            Select(underlayClicked);
            UnderlayLayersRequested?.Invoke(this, underlayClicked);
            return;
        }

        // Double-clicking a note types into it where it is.
        if (ActiveTool is PlanTool.Select or PlanTool.Text && e.ClickCount == 2 && HitTest(raw) is TextNote noteClicked)
        {
            Select(noteClicked);
            BeginNoteEdit(noteClicked.Position, noteClicked);
            return;
        }

        if (ActiveTool == PlanTool.Select && e.ClickCount == 2 && HitTest(raw) is Floor or Ceiling && HitTest(raw) is Slab slabClicked)
        {
            Select(slabClicked);
            EditFootprint();
            return;
        }

        if (ActiveTool == PlanTool.Select && SweepEdit != SweepEditMode.None && SweepEditClick(raw)) return;
        if (PastePending)
        {
            Paste(inPlace: false);
            return;
        }

        if (ActiveTool == PlanTool.Select && _rehosting is not null && RehostAt(raw)) return;
        if (ActiveTool == PlanTool.Select && _rehostingComponent is not null && RehostComponentAt(raw)) return;
        if (ActiveTool == PlanTool.Select && _attachingColumns is not null && AttachColumnsAt(raw)) return;

        switch (ActiveTool)
        {
            case PlanTool.Wall:
                if (DrawShape == WallShape.Pick) PickLine(raw);
                else if (DrawShape == WallShape.Freehand) BeginStroke(raw);
                else if (DrawShape is WallShape.BySegment or WallShape.ByRoom) PlaceAgainst(raw);
                else if (DrawShape == WallShape.Spline && e.ClickCount == 2 && _pendingWallStart is not null) FinishSpline(closed: false);
                else if (DrawShape == WallShape.PolygonOutline && e.ClickCount == 2 && _shapedPoints.Count >= 3) FinishPolygonWall();
                else PlaceWallPoint(SnapPoint(raw, null, out _));
                return;

            case PlanTool.Grid:
                PlaceGridPoint(SnapToGrid(raw));
                return;

            case PlanTool.Section:
                PlaceSectionPoint(SnapPoint(raw, null, out _));
                return;

            case PlanTool.Dimension when DimensionString:
                if (e.ClickCount == 2 && FinishDimensionString(SnapPoint(raw, null, out _))) return;
                ClickDimensionString(raw);
                return;

            case PlanTool.Dimension:
                PlaceDimensionPoint(raw);
                return;

            case PlanTool.AngularDimension:
                ClickAngular(raw);
                return;

            case PlanTool.RadialDimension:
                ClickRadial(raw);
                return;

            case PlanTool.RevisionCloud:
                if (e.ClickCount == 2 && _cloudPoints.Count >= 2)
                {
                    FinishCloud();
                    return;
                }

                ClickCloud(raw);
                return;

            case PlanTool.Keynote:
                ClickKeynote(raw);
                return;

            case PlanTool.Tag:
                PlaceTag(raw);
                return;

            case PlanTool.Text:
                PlaceTextNote(raw);
                return;

            case PlanTool.Sweep:
                PlaceSweep(raw, SweepKind.Sweep);
                return;

            case PlanTool.Reveal:
                PlaceSweep(raw, SweepKind.Reveal);
                return;

            case PlanTool.Door:
                PlaceOpening(raw, isDoor: true);
                return;

            case PlanTool.Window when Bay.Shape != BayShape.None:
                PlaceBay(raw);
                return;

            case PlanTool.Window:
                PlaceOpening(raw, isDoor: false);
                return;

            case PlanTool.Room:
                PlaceRoom(raw);
                return;

            case PlanTool.Component:
                PlaceComponent(raw);
                return;

            case PlanTool.Column or PlanTool.StructuralColumn:
                PlaceColumn(raw);
                return;

            case PlanTool.WallFooting:
                PlaceWallFootingAt(raw);
                return;

            case PlanTool.PadFooting:
                PlacePadFootingAt(raw);
                return;

            case PlanTool.Raft:
                PlaceRaftAt(raw);
                return;

            case PlanTool.Piles:
                PlacePilesAt(raw);
                return;

            case PlanTool.Floor:
            case PlanTool.Ceiling:
                PlaceSlab(raw, ActiveTool);
                return;

            case PlanTool.RoofExtrusion:
                ExtrusionClick(raw);
                return;

            case PlanTool.Split:
                SplitAt(raw);
                return;

            case PlanTool.Trim:
                TrimAt(raw);
                return;

            case PlanTool.Align:
                AlignClick(raw);
                return;

            case PlanTool.Offset:
                OffsetAt(raw);
                return;

            case PlanTool.SplitGap:
                SplitWithGapAt(raw);
                return;

            case PlanTool.Paint:
                PaintInPlan(raw);
                return;

            case PlanTool.SplitFace:
                HintChanged?.Invoke(this, DefaultHintFor(PlanTool.SplitFace));
                return;

            case PlanTool.Mirror:
                PlaceMirrorPoint(SnapPoint(raw, null, out _));
                return;

            case PlanTool.Array:
                PlaceArrayPoint(SnapPoint(raw, null, out _));
                return;

            case PlanTool.Rotate:
            {
                var point = SnapPoint(raw, null, out var snapped);
                PlaceRotatePoint(point, snapped);
                return;
            }

            case PlanTool.Scale:
                PlaceScalePoint(SnapPoint(raw, null, out _));
                return;

            case PlanTool.WallJoins:
                PickJunction(Pointer(e));
                return;

            case PlanTool.JoinGeometry:
                JoinGeometryAt(raw);
                return;

            case PlanTool.WallOpening:
                PlaceWallOpening(raw);
                return;

            case PlanTool.JoinRoof:
                JoinRoofAt(raw);
                return;

            case PlanTool.DormerOpening:
                DormerOpeningAt(raw);
                return;

            case PlanTool.RoofShape:
                RoofShapeAt(raw);
                return;

            case PlanTool.Dormer:
                DormerAt(raw);
                return;

            case PlanTool.Fascia or PlanTool.Gutter or PlanTool.Soffit or PlanTool.Eave:
                PickRoofEdgeAt(raw);
                return;

            case PlanTool.SlabEdge:
                PickSlabEdgeAt(raw);
                return;

            case PlanTool.Mass when ActiveMassFootprint == MassFootprint.Outline:
                if (e.ClickCount == 2 && FinishOutline()) return;
                ClickOutline(SnapPoint(raw, null, out _));
                return;

            case PlanTool.Mass:
                MassClick(SnapPoint(raw, null, out _));
                return;

            case PlanTool.WallByFace or PlanTool.CurtainByFace or PlanTool.FloorByFace or PlanTool.RoofByFace:
                ByFaceAt(raw);
                return;

            case PlanTool.RoofWindow:
                PlaceRoofWindowAt(raw);
                return;

            case PlanTool.Shaft:
                PlaceShaftAt(SnapToGrid(raw));
                return;

            case PlanTool.FaceOpening:
                PlaceFaceOpeningAt(raw);
                return;

            case PlanTool.Camera:
                ClickCamera(SnapPoint(raw, null, out _));
                return;

            case PlanTool.InteriorElevation:
                PlaceInteriorElevation(SnapPoint(raw, null, out _));
                return;

            case PlanTool.Callout:
                ClickCallout(SnapPoint(raw, null, out _));
                return;

            case PlanTool.ScopeBox:
                ClickScopeBox(SnapPoint(raw, null, out _));
                return;

            case PlanTool.Walkthrough:
                if (e.ClickCount == 2 && FinishWalkthrough()) return;
                ClickWalkthrough(SnapPoint(raw, null, out _));
                return;

            case PlanTool.Downpipe:
                PlaceDownpipeAt(raw);
                return;

            case PlanTool.RoofDrain:
                PlaceRoofDrainAt(SnapToGrid(raw));
                return;

            case PlanTool.Chimney:
                PlaceChimneyAt(SnapToGrid(raw));
                return;

            case PlanTool.Stair:
                // A custom stair is finished with a double-click where it ends.
                if (e.ClickCount == 2 && FinishStair()) return;
                ClickStair(SnapPoint(raw, null, out _));
                return;

            case PlanTool.Ramp:
                // A drawn ramp is finished with a double-click.
                if (e.ClickCount == 2 && FinishRamp()) return;
                ClickRamp(SnapPoint(raw, null, out _));
                return;

            case PlanTool.Railing:
                // Along an edge clicked; or finished with a double-click where it ends.
                if (PickingEdges)
                {
                    // A double-click: all the way round.
                    if (e.ClickCount == 2) PickRailingOutline(raw);
                    else PickRailingEdge(raw);
                    return;
                }

                if (e.ClickCount == 2 && FinishRailing()) return;
                ClickRailing(SnapPoint(raw, null, out _));
                return;

            case PlanTool.Beam:
                ClickBeam(SnapPoint(raw, null, out _));
                return;

            case PlanTool.Brace:
                ClickBrace(SnapPoint(raw, null, out _));
                return;

            case PlanTool.Truss:
                ClickTruss(SnapPoint(raw, null, out _));
                return;

            case PlanTool.PointLoad:
                ClickPointLoad(SnapPoint(raw, null, out _));
                return;

            case PlanTool.LineLoad:
                ClickLineLoad(SnapPoint(raw, null, out _));
                return;

            case PlanTool.RoomSeparator:
                ClickRoomSeparator(SnapPoint(raw, null, out _));
                return;

            case PlanTool.CavityBarrier:
                ClickCavityBarrier(SnapPoint(raw, null, out _));
                return;

            case PlanTool.Duct:
                if (e.ClickCount == 2 && CancelDuct()) return;
                ClickDuct(raw);
                break;

            case PlanTool.CableTray:
                if (e.ClickCount == 2 && CancelCableTray()) return;
                ClickCableTray(raw);
                break;

            case PlanTool.Conduit:
                if (e.ClickCount == 2 && CancelCableTray()) return;
                ClickConduit(raw);
                break;

            case PlanTool.Busway:
                if (e.ClickCount == 2 && CancelCableTray()) return;
                ClickBusway(raw);
                break;

            case PlanTool.Pipe:
                if (e.ClickCount == 2 && CancelPipe()) return;
                ClickPipe(raw);
                return;

            case PlanTool.Valve:
                PlaceValveAt(raw);
                return;

            case PlanTool.EditSystem:
                ClickSystemMember(raw);
                return;

            case PlanTool.PickSource:
                ClickSystemSource(raw);
                return;

            case PlanTool.Terrain:
                ClickGround(SnapToGrid(raw));
                return;

            case PlanTool.DetailLine:
                ClickDetailLine(SnapPoint(raw, null, out _));
                return;

            case PlanTool.RepeatingDetail:
                ClickRepeatingDetail(SnapPoint(raw, null, out _));
                return;

            case PlanTool.AreaBoundary:
                ClickAreaBoundary(SnapPoint(raw, null, out _));
                return;

            case PlanTool.Area:
                PlaceAreaAt(raw);
                return;

            case PlanTool.Region or PlanTool.Joists or PlanTool.Pad or PlanTool.PropertyLine or PlanTool.FilledRegion or PlanTool.AreaLoad:
                if (e.ClickCount == 2 && FinishOutline()) return;
                ClickOutline(SnapPoint(raw, null, out _));
                return;

            case PlanTool.SpotElevation:
                PlaceSpotElevation(SnapPoint(raw, null, out _));
                return;
        }

        // Shaping a wall by hand: a double click on it adds a point, on a point takes it away;
        // with Add Point on, a single click on the wall adds one.
        if (e.ClickCount == 2 || AddingWallPoints)
        {
            // A corner between selected walls: a double click takes it out.
            if (e.ClickCount == 2 && CornerAt(raw) is { } corner && RemoveCorner(corner)) return;

            var target = SelectedWall ?? (HitTest(raw) is Wall hitWall && IsSelected(hitWall) ? hitWall : null);
            if (target is not null && ShapeWallAt(target, raw, e.ClickCount == 2)) return;
        }

        // A door or window's flip arrows: facing across the wall, hand along it.
        if (OpeningFlipAt(Pointer(e)) is { } flip && _selection[0] is Opening flipped)
        {
            if (flip.Facing) FlipFacing(flipped);
            else Apply(new FlipOpeningCommand(flipped, facing: false));
            InvalidateVisual();
            return;
        }

        // An elevation marker opens its elevation; an interior marker's arrow, the view it looks at.
        if (ElevationMarkerAt(Pointer(e)) is { } elevation)
        {
            ElevationPicked?.Invoke(this, elevation);
            return;
        }

        if (InteriorArrowAt(Pointer(e)) is { } interior)
        {
            InteriorViewPicked?.Invoke(this, interior);
            return;
        }

        // The padlock at a corner: locks or unlocks the walls meeting there.
        if (CornerLockAt(Pointer(e)) is { } lockedCorner)
        {
            ToggleCornerLock(lockedCorner);
            return;
        }

        // The padlock on a face two walls share: locks or unlocks them.
        if (LockGripAt(Pointer(e)) is { } padlock)
        {
            ToggleLock(padlock.Partner);
            return;
        }

        // A handle on the plan's crop box, picked: crops the plan larger or smaller.
        if (BeginCropHandle(raw)) return;

        // A handle on a selected stair: widens it, moves its turn, turns or flips it.
        if (BeginStairGrip(raw)) return;

        // A handle on a selected railing, beam, piece of ground, region or joist layout: moves a corner, an end, a spot level.
        if (BeginHandle(raw)) return;

        // A corner between selected walls, dragged: every wall meeting there follows.
        if (CornerAt(raw) is { } dragged)
        {
            BeginCornerDrag(dragged, raw);
            return;
        }

        // What the cursor has outlined - TAB may have stepped past the first thing under it.
        var hovered = Hovered is not null && _hoverAnchor.DistanceTo(raw) * PixelsPerMm < HoverSlop;
        var hit = hovered ? Hovered : HitTest(raw);

        // A dormer's roof or wall picks the whole dormer - unless TAB stepped on to the part.
        var whole = Document is null || hit is null ? null
            : hovered ? (HoveredWhole ? _hoverDormer : null)
            : Dormers.Of(Document, hit);
        var group = whole is null ? null : Dormers.Parts(Document!, whole);

        // Ctrl adds to or removes from the selection rather than replacing it. It never starts
        // a drag: extending a selection and moving it are different intentions, and doing both
        // on one gesture makes the second one an accident.
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            if (group is not null)
                SelectMany(group.All(IsSelected) ? _selection.Except(group).ToList() : _selection.Concat(group).ToList());
            else if (hit is not null) ToggleSelected(hit);
            ReportSelection();
            return;
        }

        // An edge of a selected roof: clicking it turns its slope on or off.
        if (ToggleRoofEdgeAt(raw)) return;

        // A grip on a single selected wall wins over picking something new.
        if (SelectedWall is { } selected)
        {
            if (IsOnFlipControl(selected, Pointer(e)))
            {
                Flip();
                return;
            }

            var grip = GripAt(selected, raw);
            if (grip is GripKind.Start or GripKind.End or GripKind.Bend or GripKind.SplinePoint)
            {
                BeginEndGripDrag(grip, raw);
                return;
            }
        }

        // Clicking something already selected drags the whole selection, so several elements
        // can be moved together without having to pick them again.
        // A part TAB reached is picked on its own, even out of its dormer already picked.
        if (group is not null)
        {
            if (!group.All(IsSelected)) SelectMany(group);
        }
        else if (hit is not null && (!IsSelected(hit) || hovered && _hoverDormer is not null)) Select(hit);

        if (hit is not null)
        {
            ReportSelection();
            BeginMoveDrag(raw);
            return;
        }

        // The plan's crop box, by its edge: picked, to drag its handles.
        if (PickCropAt(raw)) return;

        // Nothing under the cursor: drag out a band and take whatever it touches.
        Select(null);
        _bandStart = raw;
        _bandEnd = raw;
        CaptureMouse();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (IsSketching && EndSketchDrag()) return;
        if (_stroke is not null)
        {
            FinishStroke();
            return;
        }

        EndBand();
        EndDrag();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _bandStart = null;
        _stroke = null;
        EndDrag();
    }

    /// <summary>
    /// Turns the slope on or off at the edge of a selected roof that was clicked.
    ///
    /// This is the roof equivalent of Revit's "Defines slope" tick on a sketch line, put where
    /// the thing it changes is: the edge itself. An edge that slopes is an eave the roof rises
    /// from, one that does not is a gable the roof is cut off at, and turning one off is how a
    /// hip roof becomes a gable roof.
    /// </summary>
    public bool ToggleRoofEdgeAt(Point2D raw)
    {
        if (Document is null || ActiveTool != PlanTool.Select) return false;
        if (_selection.Count != 1 || _selection[0] is not Roof roof) return false;
        if (roof.Boundary.Count < 3 || roof.IsExtrusion) return false;

        var reach = 6 / PixelsPerMm;
        var picked = -1;

        for (var i = 0; i < roof.Boundary.Count; i++)
        {
            var distance = Line2D.DistanceFromSegment(
                raw, roof.Boundary[i], roof.Boundary[(i + 1) % roof.Boundary.Count]);

            if (distance >= reach) continue;

            reach = distance;
            picked = i;
        }

        if (picked < 0 || picked >= roof.Edges.Count) return false;

        var edges = roof.Edges.Select(edge => edge.Copy()).ToList();
        var now = !edges[picked].DefinesSlope;
        edges[picked].DefinesSlope = now;

        // A newly sloping edge takes the roof's own pitch, so one roof does not end up with
        // two pitches by accident; a roof with nothing sloping yet takes the tool's.
        if (now) edges[picked].SlopeDegrees = roof.SlopeDegrees > 0 ? roof.SlopeDegrees : ActiveRoofSlopeDegrees;

        Apply(new SetRoofEdgesCommand(roof, edges, now ? "Slope Roof Edge" : "Flatten Roof Edge"));

        HintChanged?.Invoke(this, now
            ? $"That edge is an eave now: {EnumText.Humanise(roof.Form).ToLowerInvariant()} roof, {Units.FormatArea(roof.SlopingArea(Document))} of covering."
            : $"That edge is a gable now: {EnumText.Humanise(roof.Form).ToLowerInvariant()} roof.");

        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
        return true;
    }

    /// <summary>Tells the status bar how much is selected, which is not otherwise obvious.</summary>
    private void ReportSelection()
    {
        if (_selection.Count <= 1) return;

        if (Document is not null && Dormers.Of(Document, _selection[0]) is { } dormer &&
            Dormers.Parts(Document, dormer) is var parts && parts.Count == _selection.Count && parts.All(IsSelected))
        {
            HintChanged?.Invoke(this, $"{Dormers.Describe(Document, dormer)} - its roof and {parts.Count - 1} walls. Drag to move it or press Del; " +
                                      "TAB before clicking, or click it again in 3D, picks one part.");
            return;
        }

        HintChanged?.Invoke(this, $"{_selection.Count} selected. Drag to move them, or press Del.");
    }

    // ---- band selection --------------------------------------------------------

    /// <summary>
    /// Finishes a band drag by selecting everything it touches.
    ///
    /// It is a crossing selection - anything the band overlaps, not only what it completely
    /// surrounds. On a plan the things worth picking are long and thin, and a band that only
    /// took what it fully enclosed would miss every wall that ran off the edge of it.
    /// </summary>
    private void EndBand()
    {
        if (_bandStart is not { } start || Document is null) return;

        var end = _bandEnd;
        _bandStart = null;
        ReleaseMouseCapture();

        var box = new BoundingBox2D(
            Math.Min(start.X, end.X), Math.Min(start.Y, end.Y),
            Math.Max(start.X, end.X), Math.Max(start.Y, end.Y));

        // A band smaller than a couple of pixels is a click that wobbled, not a drag.
        if (box.Width * PixelsPerMm < 3 && box.Height * PixelsPerMm < 3)
        {
            InvalidateVisual();
            return;
        }

        // A plan cropped: only what is inside its crop is there to take.
        if (CropRegion is { } crop)
            box = new BoundingBox2D(Math.Max(box.MinX, crop.MinX), Math.Max(box.MinY, crop.MinY), Math.Min(box.MaxX, crop.MaxX), Math.Min(box.MaxY, crop.MaxY));

        SelectMany(Document.Elements
            .Where(IsOnActiveLevel)
            .Where(element => element is not Sheet)
            .Where(element => !box.IsEmpty && Touches(element, box)));

        HintChanged?.Invoke(this, _selection.Count switch
        {
            0 => "Nothing in there.",
            1 => "1 selected.",
            _ => $"{_selection.Count} selected. Drag to move them, or press Del."
        });

        InvalidateVisual();
    }

    /// <summary>Whether an element is inside a band, or crosses it.</summary>
    private bool Touches(Element element, BoundingBox2D box)
    {
        if (Document is null) return false;

        switch (element)
        {
            case Wall wall:
            {
                var points = wall.LocationCurve.Points();
                return points.Zip(points.Skip(1)).Any(piece => SegmentTouches(piece.First, piece.Second, box));
            }

            case Grid grid:
                return SegmentTouches(grid.Start, grid.End, box);

            case SectionMarker section:
                return SegmentTouches(section.Start, section.End, box);

            case Dimension dimension:
                var (from, to) = dimension.GetDimensionLine(Document);
                return SegmentTouches(from, to, box);

            case AngularDimension angular:
                return Contains(box, angular.Through);

            case RadialDimension radial:
                return Contains(box, radial.Through);

            case RevisionCloud cloud:
                return cloud.Outline.Any(point => Contains(box, point));

            case KeynoteTag keynote:
                return Contains(box, keynote.Position);

            case Opening opening:
                var host = Document.Find<Wall>(opening.HostWallId);
                return host is not null && Contains(box, opening.GetCentre(host));

            case Slab slab:
                return slab.Boundary.Any(point => Contains(box, point));

            case Room room:
                var boundary = room.GetBoundary(Document);
                return boundary.IsEnclosed
                    ? boundary.Polygon.Any(point => Contains(box, point)) || Contains(box, boundary.Centroid)
                    : Contains(box, room.Location);

            case Tag tag:
                return Contains(box, tag.Position);

            case TextNote note:
                return Contains(box, note.Position);

            case Component component when Document.FindType<ComponentType>(component.TypeId) is { } componentType:
                return Overlaps(ComponentModel.Footprint(componentType, ComponentModel.FrameOf(component, 0)), box);

            default:
            {
                // Anything else by the points it is set out by: a column where it stands, a beam,
                // a pipe or a railing along its run, a stair along its path.
                var points = ElementTransforms.PlanPoints(element);
                return points.Any(point => Contains(box, point)) || points.Zip(points.Skip(1)).Any(piece => SegmentTouches(piece.First, piece.Second, box));
            }
        }
    }

    /// <summary>Whether an outline and a band overlap: a corner of either inside the other, or an edge crossing.</summary>
    private static bool Overlaps(IReadOnlyList<Point2D> outline, BoundingBox2D box) =>
        outline.Count > 0 && (outline.Any(point => Contains(box, point))
                              || Polygon2D.Contains(outline, new Point2D(box.MinX, box.MinY))
                              || outline.Select((point, i) => (point, next: outline[(i + 1) % outline.Count])).Any(edge => SegmentTouches(edge.point, edge.next, box)));

    private static bool Contains(BoundingBox2D box, Point2D point) =>
        point.X >= box.MinX && point.X <= box.MaxX && point.Y >= box.MinY && point.Y <= box.MaxY;

    /// <summary>
    /// Whether a segment meets a box: either end inside it, or the segment crossing an edge.
    ///
    /// Comparing bounding boxes instead would pick up a long diagonal wall from a band nowhere
    /// near it, which makes band selection feel arbitrary.
    /// </summary>
    private static bool SegmentTouches(Point2D a, Point2D b, BoundingBox2D box)
    {
        if (Contains(box, a) || Contains(box, b)) return true;

        var corners = new[]
        {
            new Point2D(box.MinX, box.MinY), new Point2D(box.MaxX, box.MinY),
            new Point2D(box.MaxX, box.MaxY), new Point2D(box.MinX, box.MaxY)
        };

        for (var i = 0; i < 4; i++)
            if (SegmentsCross(a, b, corners[i], corners[(i + 1) % 4])) return true;

        return false;
    }

    private static bool SegmentsCross(Point2D a, Point2D b, Point2D c, Point2D d)
    {
        double Side(Point2D p, Point2D q, Point2D r) => (q - p).Cross(r - p);

        var d1 = Side(c, d, a);
        var d2 = Side(c, d, b);
        var d3 = Side(a, b, c);
        var d4 = Side(a, b, d);

        return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) &&
               ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
    }

    // ---- dragging --------------------------------------------------------------

    private GripKind GripAt(Wall wall, Point2D model)
    {
        var radius = GripPixelRadius / PixelsPerMm;

        if (wall.Start.DistanceTo(model) <= radius) return GripKind.Start;
        if (wall.End.DistanceTo(model) <= radius) return GripKind.End;
        if (SplineGripAt(wall, model) is not null) return GripKind.SplinePoint;

        // An elliptical or spline wall keeps its shape: bending it would make it an arc.
        if (!wall.IsElliptical && !wall.IsSpline && BendGrip(wall).DistanceTo(model) <= radius) return GripKind.Bend;

        return GripKind.None;
    }

    /// <summary>
    /// Which of a spline wall's points is under the cursor. Only a whole spline has them to
    /// drag: a wall split off one is a stretch of a curve whose other points are in another wall.
    /// </summary>
    private int? SplineGripAt(Wall wall, Point2D model)
    {
        if (!IsWholeSpline(wall)) return null;

        var radius = GripPixelRadius / PixelsPerMm;
        foreach (var (index, point) in wall.LocationCurve.SplinePoints())
            if (point.DistanceTo(model) <= radius) return index;

        return null;
    }

    private static bool IsWholeSpline(Wall wall) =>
        wall.IsSpline && wall.Spline!.From == 0 && wall.Spline.To == wall.Spline.Segments;

    /// <summary>Where the bend grip sits: halfway along the wall, on its drawn line.</summary>
    /// <summary>
    /// Where the bend grip is: off the middle of the wall, just beyond its inside face - not on its
    /// line, where a person takes hold of a wall to move it, and not outside it, where its flip arrows are.
    /// </summary>
    private Point2D BendGrip(Wall wall) =>
        Document?.GetWallType(wall) is { } type
            ? wall.PointAt(type.Structure, wall.Length / 2, -(type.Width / 2 + BendGripGap / PixelsPerMm))
            : wall.LocationCurve.PointAt(wall.Length / 2);

    private const double BendGripGap = 16;

    /// <summary>How far from the middle of the wall the bend grip was taken hold of: the wall bends through the cursor less that.</summary>
    private Vector2D _bendGrab;

    /// <summary>
    /// How close to the chord the cursor must come for a bent wall to snap straight again, in
    /// screen pixels: without it a wall could only ever be made almost straight.
    /// </summary>
    private const double StraightenPixels = 6;

    /// <summary>The most a wall may turn through: just short of a full circle.</summary>
    private const double MaxBulge = 20;

    private void BeginEndGripDrag(GripKind grip, Point2D raw)
    {
        if (SelectedWall is not { } wall) return;
        if (RefusePinned(new[] { wall }, "reshaped")) return;

        _dragging = grip;
        _dragAnchor = raw;
        _dragOriginalStart = wall.Start;
        _dragOriginalEnd = wall.End;
        _dragOriginalBulge = wall.Bulge;
        _dragOriginalSpline = wall.Spline;
        _bendGrab = raw - wall.LocationCurve.PointAt(wall.Length / 2);
        if (grip == GripKind.SplinePoint) _dragSplineIndex = SplineGripAt(wall, raw) ?? 0;

        // At a locked corner the other walls' ends go where this end goes.
        _followers.Clear();
        if (Document is not null && grip is GripKind.Start or GripKind.End)
        {
            var corner = grip == GripKind.Start ? wall.Start : wall.End;
            if (WallJointLock.IsLocked(Document, wall.LevelId, corner))
                foreach (var (other, atStart) in WallCorners.At(Document, wall.LevelId, corner).Where(e => !ReferenceEquals(e.Wall, wall)))
                    _followers.Add((other, atStart, other.Start, other.End, new WallFollower(other, atStart)));
        }

        CaptureMouse();
        Cursor = Cursors.SizeAll;
    }

    /// <summary>
    /// Starts moving the selection.
    ///
    /// The move is written straight to the model so the plan follows the cursor, and recorded
    /// as one command on release. Recording each mouse move would bury real edits under
    /// hundreds of one-pixel nudges.
    /// </summary>
    /// <summary>The wall ends at locked corners that follow a drag, and where their walls were before it.</summary>
    private readonly List<(Wall Wall, bool AtStart, Point2D Start, Point2D End, WallFollower Follows)> _followers = new();

    private void MoveFollowersTo(Point2D corner)
    {
        foreach (var (follower, atStart, _, _, _) in _followers)
        {
            if (atStart) follower.Start = corner;
            else follower.End = corner;
        }
    }

    /// <summary>Whether a move this far would leave a following wall with no length, or turned back on itself.</summary>
    private bool FollowerCollapses(Vector2D total) => _followers.GroupBy(f => f.Wall).Any(group =>
    {
        var (start, end) = (group.First().Start, group.First().End);
        var (newStart, newEnd) = (start, end);
        foreach (var (_, atStart, _, _, follows) in group)
            if (atStart) newStart += follows.For(total);
            else newEnd += follows.For(total);
        return (newEnd - newStart).Dot((end - start).NormalisedOrDefault(Vector2D.UnitX)) <= WallJoins.JoinTolerance;
    });

    /// <summary>The following walls' moves, to record with the drag that caused them.</summary>
    private IEnumerable<IUndoableCommand> FollowerMoves() =>
        _followers.Select(f => (IUndoableCommand)new MoveWallCommand(f.Wall, f.Start, f.End, f.Wall.Start, f.Wall.End, "Move").KeepingOpenings(Document!));

    /// <summary>What a move drag carries: the selection, and whatever is locked to it.</summary>
    private readonly List<Element> _moveSet = new();

    /// <summary>The pipes and ducts meeting what a drag carries, following it as it goes.</summary>
    private Core.Mep.RunsFollowing? _runsFollowing;

    /// <summary>What a drag carries that cannot be moved on its own: the components fixed to the walls it moves.</summary>
    private readonly List<Element> _carried = new();

    /// <summary>The valves a drag slides along their pipes: each, how far along it was, and where it stood in plan.</summary>
    private readonly List<(Core.Mep.PipeValve Valve, double Along, Point2D At)> _slidingValves = new();

    /// <summary>The wall-hung components a drag slides along their walls: each, where it was and how it was turned.</summary>
    private readonly List<(Core.Architecture.Component Component, Point2D Location, double Rotation)> _slidingHung = new();

    private bool Carried(Element element) => ElementTransforms.CanMove(element) || _carried.Contains(element);

    /// <summary>Whether an element is a component hung on a wall, which a drag slides along it.</summary>
    private bool WallHungOn(Element element) =>
        element is Core.Architecture.Component { IsHosted: true } component && Document?.Find<Wall>(component.HostId) is not null;

    /// <summary>Each valve slid to where the drag has taken the point it stood at, along its pipe.</summary>
    private void SlideValves()
    {
        if (Document is null) return;
        foreach (var (valve, _, at) in _slidingValves)
            if (Document.Find<Core.Mep.Pipe>(valve.PipeId) is { } pipe)
                valve.Along = Core.Mep.PipeValves.For(pipe, at + _dragTotal, valve.Kind).Along;
        foreach (var (component, location, _) in _slidingHung)
            WallHung.Slide(Document, component, location, _dragTotal);
    }

    /// <summary>
    /// Works out what a move carries, whether it is dragged or nudged with the arrow keys.
    /// </summary>
    private void CollectMoveSet()
    {
        // Walls locked to the ones selected move with them, as Revit's locked joins do.
        _moveSet.Clear();
        _moveSet.AddRange(_selection);
        if (Document is not null)
            foreach (var wall in _selection.OfType<Wall>().ToList())
            foreach (var locked in WallLamination.LockedGroup(Document, wall))
                if (!_moveSet.Contains(locked)) _moveSet.Add(locked);

        // The windows in a roof go with it.
        if (Document is not null) _moveSet.AddRange(RoofWindows.Following(Document, _moveSet));
        if (Document is not null) _moveSet.AddRange(Downpipes.Following(Document, _moveSet));
        if (Document is not null) _moveSet.AddRange(RoofDrainage.Following(Document, _moveSet));

        // What is fixed to a wall that moves goes with it: a wall-hung basin, a wall cupboard.
        _carried.Clear();
        if (Document is not null)
        {
            var walls = _moveSet.OfType<Wall>().Select(wall => wall.Id).ToHashSet();
            _carried.AddRange(Document.All<Core.Architecture.Component>().Where(component => component.IsHosted && walls.Contains(component.HostId) && !_moveSet.Contains(component)));
            _moveSet.AddRange(_carried);
        }

        // At the locked corners of what moves, and where walls are teed into its sides, the walls
        // staying put stretch to keep meeting it.
        _followers.Clear();
        if (Document is not null)
            foreach (var follower in WallJointLock.Following(Document, _moveSet.OfType<Wall>().ToList()))
                _followers.Add((follower.Wall, follower.AtStart, follower.Wall.Start, follower.Wall.End, follower));
    }

    private void BeginMoveDrag(Point2D raw)
    {
        if (!_selection.Any(element => ElementTransforms.CanMove(element) || element is Core.Mep.PipeValve || WallHungOn(element))) return;

        // A pinned element in the selection holds it all: nothing of it moves.
        if (_selection.Any(IsLocked))
        {
            RefusePinned(_selection, "moved");
            return;
        }

        _dragging = GripKind.Move;
        CollectMoveSet();
        _runsFollowing = Document is null ? null : Core.Mep.RunsFollowing.For(Document, _moveSet.Where(Carried));
        _slidingValves.Clear();
        if (Document is not null)
            foreach (var valve in _selection.OfType<Core.Mep.PipeValve>())
                if (Core.Mep.PipeValves.At(Document, valve) is { } at)
                    _slidingValves.Add((valve, valve.Along, new Point2D(at.X, at.Y)));
        _slidingHung.Clear();
        foreach (var component in _selection.OfType<Core.Architecture.Component>().Where(WallHungOn))
            _slidingHung.Add((component, component.Location, component.Rotation));

        _dragAnchor = raw;
        _dragLastPoint = SnapToGrid(raw);
        _dragTotal = default;

        CaptureMouse();
        Cursor = Cursors.SizeAll;
    }

    /// <summary>The run of arrow-key nudges in progress, so a held key is one thing to undo.</summary>
    private NudgeElementsCommand? _nudgeRun;

    /// <summary>
    /// Moves the selection one step with an arrow key.
    ///
    /// Revit nudges by a distance that depends on the zoom, so the same key press means a
    /// different move at every zoom level and nothing lands on a round number - zoom in and a
    /// wall creeps, zoom out and it jumps across the room. Here a nudge is the snapping step,
    /// the distance the drawing is already set out on, so it is the same wherever the view
    /// is: 100 mm a press, and a metre with Shift held for crossing the plan.
    ///
    /// Held down, the key repeats, and the whole run is one move to undo.
    /// </summary>
    public bool Nudge(Vector2D direction, bool far, bool continuing)
    {
        if (Document is null || _dragging != GripKind.None) return false;
        if (!_selection.Any(ElementTransforms.CanMove)) return false;

        if (RefusePinned(_selection, "moved")) return false;

        var distance = far ? SnapStepMm * 10 : SnapStepMm;
        var step = direction * distance;

        // A roof window stops at the edge of its slope rather than being nudged off it.
        if (!continuing || _nudgeRun is null) CollectMoveSet();
        if ((RoofWindowStepProblem(_moveSet, step) ?? ChimneyStepProblem(_moveSet, step)) is { } stuck)
        {
            HintChanged?.Invoke(this, stuck);
            return false;
        }

        // A run of nudges grows one step - but with a dimension locked, each is its own, so what follows it follows each.
        const string Collapsing = "A wall meeting it would be left with no length: it goes no further.";
        if (continuing && _nudgeRun is not null && !Document.All<Dimension>().Any(dimension => dimension.Locked || dimension.Equal))
        {
            if (_nudgeRun.Collapses(_nudgeRun.Delta + step))
            {
                HintChanged?.Invoke(this, Collapsing);
                return false;
            }

            _nudgeRun.Grow(step);
        }
        else
        {
            CollectMoveSet();
            var run = new NudgeElementsCommand(_moveSet, _followers.Select(f => f.Follows), step, Document);
            if (run.IsEmpty) return false;
            if (run.Collapses(step))
            {
                HintChanged?.Invoke(this, Collapsing);
                return false;
            }

            _nudgeRun = run;

            History?.Execute(_nudgeRun);
        }

        var way = direction.Y > 0 ? "up" : direction.Y < 0 ? "down" : direction.X > 0 ? "right" : "left";
        HintChanged?.Invoke(this, _nudgeRun.Delta.Length > distance
            ? $"Moved {Units.FormatLength(_nudgeRun.Delta.Length)} altogether. Undo takes back the whole run."
            : $"Moved {Units.FormatLength(distance)} {way}. Hold Shift for {Units.FormatLength(SnapStepMm * 10)} a press.");

        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
        return true;
    }

    private void DragTo(Point2D raw)
    {
        if (_dragging == GripKind.Stair)
        {
            DragStairGrip(raw);
            return;
        }

        if (_dragging == GripKind.Handle)
        {
            FollowHandle(raw);
            return;
        }

        if (_dragging == GripKind.Crop)
        {
            FollowCrop(raw);
            return;
        }

        if (_dragging == GripKind.Move)
        {
            var target = SnapToGrid(raw);
            var step = target - _dragLastPoint;

            if (step.X == 0 && step.Y == 0) return;

            // A wall meeting what moves is not pushed back past its own other end.
            if (FollowerCollapses(_dragTotal + step))
            {
                HintChanged?.Invoke(this, "A wall meeting it would be left with no length: it stops here.");
                return;
            }

            foreach (var element in _moveSet)
                if (Carried(element))
                    ElementTransforms.Move(element, step);

            foreach (var (follower, atStart, _, _, follows) in _followers)
            {
                if (atStart) follower.Start += follows.For(step);
                else follower.End += follows.For(step);
            }

            _dragLastPoint = target;
            _dragTotal += step;
            SlideValves();
            _runsFollowing?.Follow();

            // A roof window dragged off its slope says so as it goes; let go there, it goes back.
            if (Document is not null && RoofWindows.Misplaced(Document, _moveSet) is { } misplaced)
                HintChanged?.Invoke(this, misplaced);

            _cursorIsSnapped = false;
            InvalidateVisual();
            return;
        }

        if (_dragging == GripKind.Corner)
        {
            var at = SnapToGrid(raw);
            foreach (var (cornerWall, atStart, _, _) in _cornerWalls)
            {
                if (atStart) cornerWall.Start = at;
                else cornerWall.End = at;
            }

            _cursorModel = at;
            _cursorIsSnapped = false;
            CursorMoved?.Invoke(this, _cursorModel);
            InvalidateVisual();
            return;
        }

        if (SelectedWall is not { } wall) return;

        switch (_dragging)
        {
            case GripKind.Start:
                wall.Start = _followers.Count > 0 ? SnapToGrid(raw) : SnapPoint(raw, wall, out _cursorIsSnapped);
                MoveFollowersTo(wall.Start);
                break;

            case GripKind.End:
                wall.End = _followers.Count > 0 ? SnapToGrid(raw) : SnapPoint(raw, wall, out _cursorIsSnapped);
                MoveFollowersTo(wall.End);
                break;

            case GripKind.SplinePoint:
            {
                // The point goes where the cursor is, in the frame the wall's ends set, and the
                // curve is drawn again through it.
                var at = SnapPoint(raw, wall, out _cursorIsSnapped);
                wall.Spline = wall.Spline!.WithPointAt(_dragSplineIndex, at, wall.Start, wall.End);

                _cursorModel = at;
                CursorMoved?.Invoke(this, _cursorModel);
                HintChanged?.Invoke(this, $"Length {Units.FormatLength(wall.Length)}.");
                InvalidateVisual();
                return;
            }

            case GripKind.Bend:
            {
                // The arc passes through the cursor - less where the grip was taken hold of, off the
                // wall - unless that is back on the straight line between the ends, where the wall snaps straight.
                var through = raw - _bendGrab;
                var offChord = Line2D.Through(wall.Start, wall.End).ClosestPointTo(through).DistanceTo(through);
                wall.Bulge = offChord * PixelsPerMm <= StraightenPixels
                    ? 0
                    : Math.Clamp(WallCurve.BulgeThrough(wall.Start, wall.End, through), -MaxBulge, MaxBulge);

                _cursorModel = raw;
                _cursorIsSnapped = false;
                HintChanged?.Invoke(this, wall.IsCurved
                    ? $"Radius {Units.FormatLength(wall.LocationCurve.Radius)}, length {Units.FormatLength(wall.Length)}. Bring it back to the straight line to straighten."
                    : "Straight.");
                CursorMoved?.Invoke(this, _cursorModel);
                InvalidateVisual();
                return;
            }

            default:
                return;
        }

        _cursorModel = _dragging == GripKind.Start ? wall.Start : wall.End;
        CursorMoved?.Invoke(this, _cursorModel);
        InvalidateVisual();
    }

    private void EndDrag()
    {
        if (_dragging == GripKind.None) return;

        var grip = _dragging;
        _dragging = GripKind.None;
        ReleaseMouseCapture();
        Cursor = Cursors.Arrow;

        if (grip == GripKind.Stair)
        {
            EndStairGrip();
            return;
        }

        if (grip == GripKind.Handle)
        {
            EndHandle();
            return;
        }

        if (grip == GripKind.Crop)
        {
            EndCrop();
            return;
        }

        if (grip == GripKind.Move)
        {
            if (_dragTotal.X == 0 && _dragTotal.Y == 0) return;

            // A roof window left where it does not fit - off its roof, over a ridge, on another
            // opening - goes back to where it was, and says why.
            if (Document is not null && RoofWindows.Misplaced(Document, _moveSet) is { } misplaced)
            {
                foreach (var element in _moveSet.Where(Carried)) ElementTransforms.Move(element, -_dragTotal);
                foreach (var (follower, _, start, end, _) in _followers) (follower.Start, follower.End) = (start, end);
                foreach (var (valve, along, _) in _slidingValves) valve.Along = along;
                foreach (var (component, location, rotation) in _slidingHung) (component.Location, component.Rotation) = (location, rotation);
                _runsFollowing?.Follow();

                _dragTotal = default;
                HintChanged?.Invoke(this, misplaced);
                RoofWindowRefused?.Invoke(this, misplaced);
                InvalidateVisual();
                return;
            }

            // A chimney dragged into a wall comes back out into the room, against the wall's face;
            // a bed or a kitchen unit dragged up to a wall backs onto it.
            var command = new MoveElementsCommand(_moveSet.ToList(), _dragTotal, document: Document);
            var fitted = Document is null ? null : FitChimneysCommand.For(Document, _moveSet.OfType<Chimney>());
            if (fitted is not null)
                HintChanged?.Invoke(this, "A chimney stands in the room: it is set against the wall's face, its fireplace to the room.");
            var against = Document is null || _moveSet.OfType<Wall>().Any() ? null : FitComponentsCommand.For(Document, _moveSet.OfType<Core.Architecture.Component>());
            if (against is not null)
                HintChanged?.Invoke(this, "Set against the wall, facing the room.");

            // The pipes and ducts meeting what moved follow it to where it was set, against a wall too - and back with Undo.
            _runsFollowing?.Follow();
            IUndoableCommand Following(IUndoableCommand moved) =>
                _runsFollowing is { IsEmpty: false } runs ? new Core.Mep.FollowingRunsCommand(moved, runs) : moved;

            // Valves slid along their pipes.
            var slid = _slidingValves.Where(entry => Math.Abs(entry.Valve.Along - entry.Along) > 1e-6).Select(entry => (entry.Valve, entry.Along, entry.Valve.Along)).ToList();
            IUndoableCommand? slide = slid.Count == 0 ? null : new Core.Mep.SlideValvesCommand(slid);
            if (slide is not null && command.IsEmpty)
                HintChanged?.Invoke(this, slid.Count == 1 ? $"Slid along its pipe: {Units.FormatLength(slid[0].Item3)} from its start." : $"{slid.Count} valves slid along their pipes.");

            // Wall-hung components slid along their walls.
            var hung = _slidingHung.Where(entry => entry.Component.Location.DistanceTo(entry.Location) > 1e-6)
                .Select(entry => (entry.Component, entry.Location, entry.Rotation, entry.Component.Location, entry.Component.Rotation)).ToList();
            if (hung.Count > 0)
            {
                var along = new SlideOnWallCommand(hung);
                slide = slide is null ? along : new CompositeCommand("Slide", new IUndoableCommand[] { slide, along });
                if (command.IsEmpty) HintChanged?.Invoke(this, hung.Count == 1 ? "Slid along its wall." : $"{hung.Count} slid along their walls.");
            }

            if (_followers.Count > 0 || fitted is not null || against is not null || slide is not null && !command.IsEmpty)
            {
                var steps = FollowerMoves().Prepend(command).ToList();
                if (fitted is not null) steps.Add(fitted);
                if (against is not null) steps.Add(against);
                if (slide is not null) steps.Add(slide);
                History?.Record(Following(new CompositeCommand("Move", steps)));
            }
            else if (!command.IsEmpty)
            {
                History?.Record(Following(command));
            }
            else if (slide is not null)
            {
                History?.Record(slide);
            }

            _dragTotal = default;
            ModelChanged?.Invoke(this, EventArgs.Empty);
            InvalidateVisual();
            return;
        }

        if (grip == GripKind.Corner)
        {
            var shifted = _cornerWalls.Where(c => c.Wall.Start != c.Start || c.Wall.End != c.End).ToList();
            if (shifted.Count == 0) return;

            // A corner dragged onto a wall's other end would leave it no length at all.
            if (shifted.Any(c => c.Wall.Length <= WallJoins.JoinTolerance))
            {
                foreach (var (cornerWall, _, start, end) in _cornerWalls) (cornerWall.Start, cornerWall.End) = (start, end);
                HintChanged?.Invoke(this, "A wall cannot have zero length.");
                InvalidateVisual();
                return;
            }

            History?.Record(new CompositeCommand("Move Wall Point",
                shifted.Select(c => new MoveWallCommand(c.Wall, c.Start, c.End, c.Wall.Start, c.Wall.End, "Move Wall Point").KeepingOpenings(Document!))));
            ModelChanged?.Invoke(this, EventArgs.Empty);
            InvalidateVisual();
            return;
        }

        if (SelectedWall is not { } wall) return;

        if (grip == GripKind.SplinePoint)
        {
            if (Equals(wall.Spline, _dragOriginalSpline)) return;

            History?.Record(new ReshapeSplineWallCommand(wall, _dragOriginalSpline, wall.Spline));
            ModelChanged?.Invoke(this, EventArgs.Empty);
            InvalidateVisual();
            return;
        }

        if (grip == GripKind.Bend)
        {
            if (wall.Bulge == _dragOriginalBulge) return;

            History?.Record(new BendWallCommand(wall, _dragOriginalBulge, wall.Bulge));
            ModelChanged?.Invoke(this, EventArgs.Empty);
            InvalidateVisual();
            return;
        }

        var moved = wall.Start != _dragOriginalStart || wall.End != _dragOriginalEnd;
        if (!moved) return;

        // A drag that collapses a wall to nothing is refused rather than recorded.
        if (wall.Length <= WallJoins.JoinTolerance || _followers.Any(f => f.Wall.Length <= WallJoins.JoinTolerance))
        {
            wall.Start = _dragOriginalStart;
            wall.End = _dragOriginalEnd;
            foreach (var (follower, _, start, end, _) in _followers) (follower.Start, follower.End) = (start, end);
            HintChanged?.Invoke(this, "A wall cannot have zero length.");
            InvalidateVisual();
            return;
        }

        var endMove = new MoveWallCommand(wall, _dragOriginalStart, _dragOriginalEnd, wall.Start, wall.End, "Move Wall End").KeepingOpenings(Document!);
        History?.Record(_followers.Count == 0
            ? endMove
            : new CompositeCommand("Move Wall End", FollowerMoves().Prepend(endMove).ToList()));

        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    // ---- tools -----------------------------------------------------------------

    /// <summary>A click with the Wall tool, at a point already snapped. Public so tests can drive it.</summary>
    public void PlaceWallPointAt(Point2D model) => PlaceWallPoint(model);

    /// <summary>A click with the Array tool, at a point already snapped. Public so tests can drive it.</summary>
    public void PlaceArrayPointAt(Point2D model) => PlaceArrayPoint(model);

    /// <summary>A click with the Mirror tool, at a point already snapped. Public so tests can drive it.</summary>
    public void PlaceMirrorPointAt(Point2D model) => PlaceMirrorPoint(model);

    /// <summary>Ctrl+V with the cursor here. Public so tests can drive it.</summary>
    public void PasteAt(Point2D model)
    {
        _cursorModel = model;
        Paste(inPlace: false);
    }

    /// <summary>A band dragged from one corner to the other with the Select tool. Public so tests can drive it.</summary>
    public void SelectInBand(Point2D from, Point2D to)
    {
        _bandStart = from;
        _bandEnd = to;
        EndBand();
    }

    private void PlaceWallPoint(Point2D model)
    {
        if (Document is null) return;

        switch (_drawShape)
        {
            case WallShape.TangentArc:
                PlaceTangentArcPoint(model);
                InvalidateVisual();
                return;
            case WallShape.CentreEndsArc:
                PlaceCentreArcPoint(model);
                InvalidateVisual();
                return;
            case WallShape.FilletArc:
                PickFilletWall(model);
                InvalidateVisual();
                return;
            case WallShape.Trapezoid or WallShape.PolygonOutline:
                PlaceShapedWallPoint(model);
                InvalidateVisual();
                return;
        }

        if (_pendingWallStart is null)
        {
            _pendingWallStart = model;
            _chainWall = null;
            _chainFirstWall = null;
            _chainWalls.Clear();
            _chainFirstClick = model;
            _pendingArcEnd = null;
            _splinePoints.Clear();
            HintChanged?.Invoke(this, FirstClickHint());
        }
        else if (DrawsClosedShape)
        {
            PlaceShape(model);
        }
        else if (_drawShape == WallShape.Spline)
        {
            PlaceSplinePoint(model);
        }
        else if (DrawArcs)
        {
            PlaceArcPoint(model);
        }
        else if (_pendingWallStart.Value.DistanceTo(model) >= SnapStepMm)
        {
            var from = _pendingWallStart.Value;
            var (start, end) = WallDrawing.OffsetSegment(from, model, DrawOffset, DrawFlipped);
            var commands = new List<IUndoableCommand>();

            // With an offset, the clicks are not where the walls meet: pull the previous wall
            // round to the corner of the two offset lines, and start this one there.
            if (DrawOffset != 0 && _chainWall is { } previous && Document.Elements.Contains(previous) &&
                WallDrawing.Corner((previous.Start, previous.End), (start, end), from, DrawOffset) is { } corner)
            {
                commands.Add(new MoveWallCommand(previous, previous.Start, previous.End, previous.Start, corner, "Draw Wall"));
                start = corner;
            }

            // Arriving back at the first click closes the loop at its corner too.
            if (DrawOffset != 0 && _chainFirstWall is { } first && !ReferenceEquals(first, _chainWall) &&
                Document.Elements.Contains(first) && model.DistanceTo(_chainFirstClick) < 1 &&
                WallDrawing.Corner((start, end), (first.Start, first.End), model, DrawOffset) is { } closing)
            {
                commands.Add(new MoveWallCommand(first, first.Start, first.End, closing, first.End, "Draw Wall"));
                end = closing;
            }

            var wall = new Wall
            {
                Start = start,
                End = end,
                TypeId = ActiveWallTypeId,
                LevelId = ActiveLevelId,
                LocationLine = ActiveLocationLine,
                Flipped = DrawFlipped
            };

            // With a radius set, the corner with the wall before is rounded off.
            commands.AddRange(RoundChainCorner(wall));
            var closes = LockChainCorners(wall);
            commands.Add(new AddElementCommand(Document, Configured(wall), "Draw Wall"));
            Apply(commands.Count == 1 ? commands[0] : new CompositeCommand("Draw Wall", commands));

            // Chain into the next wall so a room can be traced without re-clicking.
            _pendingWallStart = model;
            _chainWall = wall;
            _chainFirstWall ??= wall;
            _chainWalls.Add(wall);
            Select(wall);
            if (closes) TurnLoopOutward();
        }

        InvalidateVisual();
    }

    /// <summary>
    /// The second and third clicks of an arc wall: where it ends, then a point it passes
    /// through (specification section 3.1, "start-end-radius arc"). Arcs chain like straight
    /// walls, each starting where the last ended.
    /// </summary>
    private void PlaceArcPoint(Point2D model)
    {
        if (Document is null || _pendingWallStart is not { } from) return;

        if (_pendingArcEnd is null)
        {
            if (from.DistanceTo(model) < SnapStepMm) return;

            _pendingArcEnd = model;
            HintChanged?.Invoke(this, _drawShape == WallShape.PartialEllipse
                ? "Now click a point the ellipse passes through: it sets the other axis. Esc cancels."
                : "Now click a point the arc passes through. Esc cancels.");
            return;
        }

        var end = _pendingArcEnd.Value;
        if (ThreePointCurve(from, end, model) is not { } curve)
        {
            HintChanged?.Invoke(this, "That point is on the straight line between the ends. Pick one off it.");
            return;
        }

        // An offset moves the curve in or out toward the exterior side.
        var wall = ThreePointWall(curve);
        var closes = LockChainCorners(wall);

        Apply(new AddElementCommand(Document, Configured(wall), "Draw Wall"));

        _pendingWallStart = end;
        _pendingArcEnd = null;
        _chainWall = wall;
        _chainFirstWall ??= wall;
        _chainWalls.Add(wall);
        Select(wall);
        if (closes) TurnLoopOutward();

        HintChanged?.Invoke(this, $"{(curve.IsElliptical ? "Half ellipse" : "Arc")} placed. Click where the next one ends, or Esc to stop.");
    }

    /// <summary>
    /// Walls drawn one after another as a chain stay together: the corner with the wall before is
    /// locked, and so is the one that closes the loop back onto the first - so moving any wall of a
    /// room drawn round, the others stretch to keep meeting it, as joined walls do. A corner can be
    /// unlocked again with its padlock.
    /// </summary>
    /// <returns>Whether this wall closes the chain back onto its first.</returns>
    private bool LockChainCorners(Wall wall)
    {
        if (Document is null) return false;

        if (_chainWall is { } previous && Document.Elements.Contains(previous) && previous.End.DistanceTo(wall.Start) <= WallJoins.JoinTolerance)
            wall.StartLocked = true;

        if (_chainFirstWall is { } first && !ReferenceEquals(first, _chainWall) && Document.Elements.Contains(first) &&
            first.Start.DistanceTo(wall.End) <= WallJoins.JoinTolerance)
        {
            wall.EndLocked = true;
            return true;
        }

        return false;
    }

    /// <summary>The walls of the chain being drawn, in order.</summary>
    private readonly List<Wall> _chainWalls = new();

    /// <summary>
    /// A chain closed round into a room: any wall of it with its outside facing into the room - as
    /// every wall does of a room drawn round anticlockwise, a wall's outside being on its left as
    /// it is drawn - turned to face out, as one step to undo. A wall flipped on purpose while it
    /// was drawn, already facing out, is left as it is.
    /// </summary>
    private void TurnLoopOutward()
    {
        if (Document is null || _chainWalls.Count < 3) return;

        var loop = _chainWalls.Where(Document.Elements.Contains).Select(each => each.Start).ToList();
        if (loop.Count < 3) return;

        var inward = _chainWalls.Where(each => Document.Elements.Contains(each) && Document.GetWallType(each) is { } type &&
                                               Polygon2D.Contains(loop, each.PointAt(type.Structure, each.Length / 2, type.Width / 2 + 1)))
            .ToList();
        if (inward.Count == 0) return;

        Apply(new FlipWallsCommand(inward));
        HintChanged?.Invoke(this, $"The room closes. Its walls were drawn round with their outsides facing in, so {(inward.Count == 1 ? "one has" : $"{inward.Count} have")} been turned to face out - Undo turns them back.");
    }

    // ---- the Wall Joins tool --------------------------------------------------------------

    private readonly List<Point2D> _selectedJunctions = new();

    /// <summary>The junctions picked with the Wall Joins tool.</summary>
    public IReadOnlyList<Point2D> SelectedJunctions => _selectedJunctions;

    /// <summary>Raised when the junctions picked change, so the option bar can show their settings.</summary>
    public event EventHandler? JunctionsChanged;

    /// <summary>A click with the Wall Joins tool: the junction under it, added with Ctrl, or instead of the others.</summary>
    private void PickJunction(Point screen)
    {
        if (Document is null) return;

        var junction = WallJunctions.On(Document, ActiveLevelId)
            .Cast<Point2D?>()
            .FirstOrDefault(point => (ModelToScreen(point!.Value) - screen).Length <= 10);

        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) _selectedJunctions.Clear();

        if (junction is { } picked)
        {
            var already = _selectedJunctions.FindIndex(p => p.DistanceTo(picked) <= WallJoins.JoinTolerance);
            if (already >= 0) _selectedJunctions.RemoveAt(already);
            else _selectedJunctions.Add(picked);

            if (WallJunctions.Ends(Document, ActiveLevelId, picked).Count > WallJunctions.MaximumWalls)
                HintChanged?.Invoke(this, "More than four walls meet here. Change their ends one by one in Properties instead.");
        }

        JunctionsChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    /// <summary>Applies settings to every picked junction's wall ends, as one step.</summary>
    private void ApplyToJunctions(Func<Point2D, IEnumerable<(Wall Wall, bool AtStart, WallJoinKind? Join, WallJoinCleanup? Cleanup)>> ends, string name)
    {
        if (Document is null || _selectedJunctions.Count == 0) return;

        var all = _selectedJunctions.SelectMany(ends).ToList();
        if (all.Count == 0) return;

        Apply(new SetWallEndsCommand(all, name));
        JunctionsChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    /// <summary>Butt, mitre or square off at the picked junctions, keeping each one's order.</summary>
    public void SetJunctionType(JunctionType type) =>
        ApplyToJunctions(point => WallJunctions
            .Configure(Document!, ActiveLevelId, point, type, WallJunctions.OrderOf(Document!, ActiveLevelId, point))
            .Select(e => (e.Wall, e.AtStart, (WallJoinKind?)e.Join, (WallJoinCleanup?)null)),
            type switch { JunctionType.Mitre => "Mitre Join", JunctionType.SquareOff => "Square Off Join", _ => "Butt Join" });

    /// <summary>Previous and Next: the one picked junction put together the other way round.</summary>
    public void CycleJunctionOrder(int step)
    {
        if (Document is null || _selectedJunctions.Count != 1) return;

        var point = _selectedJunctions[0];
        var type = WallJunctions.TypeOf(Document, ActiveLevelId, point);
        if (type == JunctionType.Mitre) return;

        var order = WallJunctions.OrderOf(Document, ActiveLevelId, point) + step;
        ApplyToJunctions(p => WallJunctions.Configure(Document, ActiveLevelId, p, type, order)
            .Select(e => (e.Wall, e.AtStart, (WallJoinKind?)e.Join, (WallJoinCleanup?)null)), "Wall Join Order");
    }

    /// <summary>Whether Previous and Next have anything to step through.</summary>
    public bool CanCycleJunctionOrder =>
        Document is not null && _selectedJunctions.Count == 1 &&
        WallJunctions.TypeOf(Document, ActiveLevelId, _selectedJunctions[0]) != JunctionType.Mitre &&
        WallJunctions.Orders(Document, ActiveLevelId, _selectedJunctions[0]).Count > 1;

    /// <summary>How the picked junctions are cleaned up in plan.</summary>
    public void SetJunctionCleanup(WallJoinCleanup cleanup) =>
        ApplyToJunctions(point => WallJunctions.Ends(Document!, ActiveLevelId, point)
            .Select(e => (e.Wall, e.AtStart, (WallJoinKind?)null, (WallJoinCleanup?)cleanup)), "Wall Join Display");

    /// <summary>Allow Join or Disallow Join at the picked junctions: disallowed, the ends stop joining anything.</summary>
    public void SetJunctionsAllowed(bool allowed) =>
        ApplyToJunctions(point => WallJunctions.Ends(Document!, ActiveLevelId, point)
            .Select(e => (e.Wall, e.AtStart, (WallJoinKind?)(allowed ? WallJoinKind.Auto : WallJoinKind.Disallow), (WallJoinCleanup?)null)),
            allowed ? "Allow Join" : "Disallow Join");

    /// <summary>The junction squares: grey where walls meet, blue where picked.</summary>
    private void DrawJunctions(DrawingContext dc)
    {
        if (Document is null || ActiveTool != PlanTool.WallJoins) return;

        foreach (var point in WallJunctions.On(Document, ActiveLevelId))
        {
            var at = ModelToScreen(point);
            var picked = _selectedJunctions.Any(p => p.DistanceTo(point) <= WallJoins.JoinTolerance);
            dc.DrawRectangle(picked ? _gripBrush : JunctionBrush, picked ? _selectedPen : _gripPen, new Rect(at.X - 6, at.Y - 6, 12, 12));
        }
    }

    private static readonly Brush JunctionBrush = CreateJunctionBrush();

    private static Brush CreateJunctionBrush()
    {
        var brush = new SolidColorBrush(Color.FromArgb(0x90, 0x9A, 0xA0, 0xA8));
        brush.Freeze();
        return brush;
    }

    // ---- wall openings ----------------------------------------------------------------------

    /// <summary>The size a new wall opening is cut at, from the option bar. Millimetres.</summary>
    public double NewOpeningWidth { get; set; } = 1000;

    public double NewOpeningHeight { get; set; } = 1000;

    public double NewOpeningSill { get; set; } = 900;

    /// <summary>Wall Opening: a rectangular hole through the wall clicked, centred where it was clicked and kept inside the wall.</summary>
    private void PlaceWallOpening(Point2D raw)
    {
        if (Document is null) return;

        if (HitTestWall(raw) is not { } wall || Document.IsCurtainWall(wall))
        {
            HintChanged?.Invoke(this, "Click on a wall - not a curtain wall - where the opening goes.");
            return;
        }

        var width = Math.Min(NewOpeningWidth, wall.Length);
        var along = Math.Clamp(wall.LocationCurve.Locate(raw).Along, width / 2, wall.Length - width / 2);
        var opening = new WallOpening
        {
            HostWallId = wall.Id,
            LevelId = wall.LevelId,
            DistanceAlongWall = along,
            Width = width,
            Height = NewOpeningHeight,
            SillHeight = NewOpeningSill
        };

        Apply(new AddElementCommand(Document, opening, "Wall Opening"));
        HintChanged?.Invoke(this, $"Opening cut, {Units.FormatLength(width)} wide and {Units.FormatLength(NewOpeningHeight)} high. Click another wall, or Esc.");
        InvalidateVisual();
    }

    /// <summary>The wall openings whose part of their wall the point is in.</summary>
    private IEnumerable<WallOpening> WallOpeningsAt(Point2D model)
    {
        if (Document is null) yield break;

        foreach (var cut in OnActiveLevel<WallOpening>())
        {
            if (Document.Find<Wall>(cut.HostWallId) is not { } wall || Document.GetWallType(wall) is not { } type) continue;

            var hole = cut.Hole(wall);
            var (along, across) = wall.Locate(type.Structure, model);
            if (along >= hole.From && along <= hole.To && Math.Abs(across) <= type.Width / 2 + 4 / PixelsPerMm) yield return cut;
        }
    }

    /// <summary>The opening's footprint in plan: where it runs through its wall, face to face.</summary>
    private IReadOnlyList<Point2D>? OpeningOutline(WallOpening cut)
    {
        if (Document?.Find<Wall>(cut.HostWallId) is not { } wall || Document.GetWallType(wall) is not { } type) return null;

        var hole = cut.Hole(wall);
        var half = type.Width / 2;
        return new[]
        {
            wall.PointAt(type.Structure, hole.From, half), wall.PointAt(type.Structure, hole.To, half),
            wall.PointAt(type.Structure, hole.To, -half), wall.PointAt(type.Structure, hole.From, -half)
        };
    }

    /// <summary>Selected openings outlined, since in plan an opening is otherwise only a gap.</summary>
    private void DrawSelectedOpenings(DrawingContext dc)
    {
        foreach (var cut in _selection.OfType<WallOpening>())
            if (OpeningOutline(cut) is { } ring)
                DrawModelPolyline(dc, _selectedPen, ring.Append(ring[0]).ToList());
    }

    // ---- Join Geometry for parallel walls -------------------------------------------------

    private Wall? _joinFirst;

    /// <summary>Join Geometry: the first wall clicked, then the one to join it to - or unjoin, if they are joined already.</summary>
    private void JoinGeometryAt(Point2D raw)
    {
        if (Document is null) return;

        if (HitTestWall(raw) is not { } wall)
        {
            HintChanged?.Invoke(this, "Click on a wall.");
            return;
        }

        if (_joinFirst is not { } first || ReferenceEquals(first, wall))
        {
            _joinFirst = wall;
            Select(wall);
            HintChanged?.Invoke(this, "Now click the parallel wall to join it to, up to 150 mm away.");
            return;
        }

        _joinFirst = null;
        var joined = WallLamination.Partners(Document, first).Contains(wall);
        if (!joined && !WallLamination.CanJoinGeometry(Document, first, wall))
        {
            HintChanged?.Invoke(this, "Those walls cannot be joined: they must be straight, parallel, alongside each other and no more than 150 mm apart.");
            return;
        }

        Apply(new JoinWallsCommand(first, wall, join: !joined));
        SelectMany(new Element[] { first, wall });
        HintChanged?.Invoke(this, joined
            ? "Unjoined: doors and windows in one no longer cut the other."
            : "Joined: doors and windows in either wall now cut through both. Click two more walls, or Esc.");
        InvalidateVisual();
    }

    // ---- padlocks between walls laid face to face ----------------------------------------

    private static readonly Brush LockedBrush = CreateLockedBrush();

    private static Brush CreateLockedBrush()
    {
        var brush = new SolidColorBrush(Color.FromRgb(0xE8, 0xB8, 0x3A));
        brush.Freeze();
        return brush;
    }

    /// <summary>
    /// The padlocks to show for the selected wall: one on each face it shares with another
    /// wall - joined to it already, or only lying against it - where a click locks the two.
    /// </summary>
    private IReadOnlyList<(Point2D At, Wall Partner)> LockGrips()
    {
        if (Document is null || SelectedWall is not { } wall || !WallLamination.CanJoin(Document, wall))
            return Array.Empty<(Point2D, Wall)>();

        return WallLamination.Partners(Document, wall)
            .Concat(WallLamination.Touching(Document, wall))
            .Distinct()
            .Where(partner => partner.LevelId == wall.LevelId && WallLamination.CanJoin(Document, partner))
            .Select(partner => (At: WallLockPoint.Between(Document, wall, partner), Partner: partner))
            .Where(grip => grip.At is not null)
            .Select(grip => (grip.At!.Value, grip.Partner))
            .ToList();
    }

    private (Point2D At, Wall Partner)? LockGripAt(Point screen)
    {
        foreach (var grip in LockGrips())
            if ((ModelToScreen(grip.At) - screen).Length <= 10) return grip;

        return null;
    }

    /// <summary>
    /// The padlocks at the selected wall's corners: at each end where other walls meet it,
    /// drawn a little in from the end so the end's own grip stays clear.
    /// </summary>
    private IReadOnlyList<(Point2D Corner, Point2D At)> CornerLocks()
    {
        if (Document is null || SelectedWall is not { } wall) return Array.Empty<(Point2D, Point2D)>();

        var inset = Math.Min(24 / PixelsPerMm, wall.Length / 3);
        var locks = new List<(Point2D, Point2D)>();
        foreach (var atStart in new[] { true, false })
        {
            var corner = atStart ? wall.Start : wall.End;
            if (!WallJointLock.IsCorner(Document, wall.LevelId, corner)) continue;

            var along = atStart ? inset : wall.Length - inset;
            locks.Add((corner, wall.LocationCurve.PointAt(along)));
        }

        return locks;
    }

    private Point2D? CornerLockAt(Point screen)
    {
        foreach (var (corner, at) in CornerLocks())
            if ((ModelToScreen(at) - screen).Length <= 10) return corner;

        return null;
    }

    /// <summary>Locks the corner, so the walls meeting there stay meeting when any of them moves, or unlocks it.</summary>
    private void ToggleCornerLock(Point2D corner)
    {
        if (Document is null || SelectedWall is not { } wall) return;

        var locked = WallJointLock.IsLocked(Document, wall.LevelId, corner);
        Apply(new SetJointLockCommand(Document, wall.LevelId, corner, !locked));
        HintChanged?.Invoke(this, locked
            ? "Corner unlocked: moving one of these walls leaves the others where they are."
            : "Corner locked: move any of these walls and the others stretch to stay joined at it.");
        InvalidateVisual();
    }

    /// <summary>Locks every corner of the walls given, or unlocks them all when they are all locked already.</summary>
    public void ToggleCornerLocks(IReadOnlyList<Wall> walls)
    {
        if (Document is null) return;

        var corners = walls
            .SelectMany(w => new[] { (w.LevelId, Point: w.Start), (w.LevelId, Point: w.End) })
            .Where(c => WallJointLock.IsCorner(Document, c.LevelId, c.Point))
            .DistinctBy(c => (c.LevelId, Math.Round(c.Point.X), Math.Round(c.Point.Y)))
            .ToList();
        if (corners.Count == 0)
        {
            HintChanged?.Invoke(this, "None of the selected walls meets another at an end.");
            return;
        }

        var lockThem = corners.Any(c => !WallJointLock.IsLocked(Document, c.LevelId, c.Point));
        Apply(new CompositeCommand(lockThem ? "Lock Corners" : "Unlock Corners",
            corners.Select(c => (IUndoableCommand)new SetJointLockCommand(Document, c.LevelId, c.Point, lockThem)).ToList()));
        HintChanged?.Invoke(this, lockThem
            ? $"{corners.Count} corner{(corners.Count == 1 ? "" : "s")} locked: the walls stay joined there when moved."
            : "Corners unlocked.");
        InvalidateVisual();
    }

    /// <summary>Locks the selected wall to one against it - joining them if they are not - or unlocks them.</summary>
    private void ToggleLock(Wall partner)
    {
        if (Document is null || SelectedWall is not { } wall) return;

        var locked = WallLockPoint.AreLocked(wall, partner);
        if (!locked && (!WallLamination.CanLock(wall) || !WallLamination.CanLock(partner)))
        {
            HintChanged?.Invoke(this, "A leaning wall cannot be locked: its faces are not where the plan shows them.");
            return;
        }

        Apply(new SetWallLockCommand(wall, partner, !locked));
        HintChanged?.Invoke(this, locked
            ? "Unlocked: the walls move separately now. They stay joined, so doors and windows still cut through both."
            : "Locked: the two walls move together, and doors and windows cut through both.");
        InvalidateVisual();
    }

    /// <summary>A padlock: shut and gold when the walls are locked, open when they are not.</summary>
    private void DrawPadlock(DrawingContext dc, Point at, bool locked)
    {
        var shackle = new StreamGeometry();
        using (var ctx = shackle.Open())
        {
            // An open lock has its shackle lifted clear of the body on one side.
            var lift = locked ? 0 : 4;
            ctx.BeginFigure(new Point(at.X - 4, at.Y - 1 - lift), false, false);
            ctx.LineTo(new Point(at.X - 4, at.Y - 5 - lift), true, false);
            ctx.ArcTo(new Point(at.X + 4, at.Y - 5 - lift), new Size(4, 4), 0, false, SweepDirection.Clockwise, true, false);
            ctx.LineTo(new Point(at.X + 4, at.Y - (locked ? 1 : 3) - lift), true, false);
        }

        shackle.Freeze();
        dc.DrawGeometry(null, _gripPen, shackle);
        dc.DrawRoundedRectangle(locked ? LockedBrush : _gripBrush, _gripPen, new Rect(at.X - 6, at.Y - 1, 12, 9), 1.5, 1.5);
    }

    // ---- place by segment and by room ---------------------------------------------------

    // The walls a click where the cursor is would place, and where they were worked out.
    private IReadOnlyList<Wall> _placementPreview = Array.Empty<Wall>();
    private Point2D? _placementPreviewAt;

    /// <summary>
    /// The wall a click beside it would line, and on which side: the nearest one whose body
    /// the cursor is on or just off.
    /// </summary>
    private (Wall Host, bool Exterior)? SegmentHostAt(Point2D raw)
    {
        if (Document is null) return null;
        RefreshViewFilter();

        (Wall Wall, bool Exterior, double Off)? best = null;
        foreach (var wall in OnActiveLevel<Wall>())
        {
            if (Document.GetWallType(wall) is not { } type || Document.IsCurtainWall(wall)) continue;

            var (along, across) = wall.Locate(type.Structure, raw);
            if (along < 0 || along > wall.Length) continue;

            var off = Math.Abs(across) - type.Width / 2;
            if (off > 24 / PixelsPerMm) continue;
            if (best is null || off < best.Value.Off) best = (wall, across >= 0, off);
        }

        return best is { } found ? (found.Wall, found.Exterior) : null;
    }

    /// <summary>The walls a click here would place, and the wall they are laid against for Place by Segment.</summary>
    private IReadOnlyList<Wall> PlacementAt(Point2D raw, out IReadOnlyList<Wall> against)
    {
        against = Array.Empty<Wall>();
        if (Document is null) return Array.Empty<Wall>();

        if (_drawShape == WallShape.BySegment)
        {
            if (SegmentHostAt(raw) is not { } target) return Array.Empty<Wall>();

            against = new[] { target.Host };
            return WallPlacement.BySegment(Document, target.Host, target.Exterior, ActiveWallTypeId, ActiveLevelId) is { } lining
                ? new[] { lining }
                : Array.Empty<Wall>();
        }

        var boundary = RoomBoundary.Trace(Document, ActiveLevelId, raw);
        return boundary.IsEnclosed
            ? WallPlacement.ByRoom(boundary.Polygon, ActiveWallTypeId, ActiveLevelId)
            : Array.Empty<Wall>();
    }

    /// <summary>
    /// Place by Segment: a wall along the face of the wall clicked beside. Place by Room: walls
    /// round every face of the room clicked in. Both as one step, joined where Auto Join is on.
    /// </summary>
    private void PlaceAgainst(Point2D raw)
    {
        if (Document is null) return;

        var walls = PlacementAt(raw, out var against).ToList();
        if (walls.Count == 0)
        {
            HintChanged?.Invoke(this, _drawShape == WallShape.BySegment
                ? "Click beside a wall, on the side the new wall goes."
                : "Click inside a space enclosed by walls.");
            return;
        }

        foreach (var wall in walls)
        {
            Configured(wall);
            JoinToTouching(wall, against);
        }

        var name = _drawShape == WallShape.BySegment ? "Place by Segment" : "Place by Room";
        Apply(walls.Count == 1 ? new AddElementCommand(Document, walls[0], name) : new AddElementsCommand(Document, walls, name));
        SelectMany(walls);

        _placementPreview = Array.Empty<Wall>();
        _placementPreviewAt = null;

        var joined = walls.Count(wall => wall.JoinedTo.Count > 0);
        HintChanged?.Invoke(this, (walls.Count == 1 ? "Wall placed along the face." : $"{walls.Count} walls placed round the room.") +
            (joined > 0 ? $" Joined: doors and windows cut through{(walls.Any(w => w.LockedToJoined) ? ", and they move together" : string.Empty)}." : string.Empty));
        InvalidateVisual();
    }

    // ---- spline and freehand walls ------------------------------------------------------

    /// <summary>How near its first point a spline or stroke has to come back to close into a loop, in screen pixels.</summary>
    private const double ClosePixels = 10;

    /// <summary>
    /// A click on a spline wall: another point it passes through. Clicking the last point
    /// again finishes it there, and clicking the first closes it into a loop.
    /// </summary>
    private void PlaceSplinePoint(Point2D model)
    {
        if (_pendingWallStart is not { } start) return;

        if (_splinePoints.Count >= 2 && model.DistanceTo(start) * PixelsPerMm <= ClosePixels)
        {
            FinishSpline(closed: true);
            return;
        }

        var last = _splinePoints.Count > 0 ? _splinePoints[^1] : start;
        if (last.DistanceTo(model) < SnapStepMm)
        {
            if (_splinePoints.Count > 0) FinishSpline(closed: false);
            return;
        }

        _splinePoints.Add(model);
        HintChanged?.Invoke(this, $"{_splinePoints.Count + 1} points. Keep clicking; Enter or a double click finishes at the last one, the first point closes the loop, Esc cancels.");
        InvalidateVisual();
    }

    /// <summary>Enter while drawing: finishes a spline wall at its last point. Returns whether there was one to finish.</summary>
    public bool FinishDrawing()
    {
        if (ActiveTool == PlanTool.Wall && _drawShape == WallShape.PolygonOutline) return FinishPolygonWall();

        if (ActiveTool != PlanTool.Wall || _drawShape != WallShape.Spline || _pendingWallStart is null || _splinePoints.Count == 0)
            return false;

        FinishSpline(closed: false);
        return true;
    }

    private void FinishSpline(bool closed)
    {
        if (_pendingWallStart is not { } start || _splinePoints.Count == 0) return;

        var points = new List<Point2D> { start };
        points.AddRange(_splinePoints);
        _pendingWallStart = null;
        _splinePoints.Clear();

        PlaceCurvePieces(WallShapes.Spline(points, closed), closed ? "Draw Spline Loop" : "Draw Spline Wall");
    }

    private void BeginStroke(Point2D raw)
    {
        _stroke = new List<Point2D> { raw };
        CaptureMouse();
        HintChanged?.Invoke(this, "Drawing: let go to place the wall. End where you started to close it into a loop.");
    }

    /// <summary>The end of a freehand stroke: a smooth wall along what it meant.</summary>
    private void FinishStroke()
    {
        var stroke = _stroke;
        _stroke = null;
        ReleaseMouseCapture();
        if (stroke is null || Document is null) return;

        var length = stroke.Zip(stroke.Skip(1), (a, b) => a.DistanceTo(b)).Sum();
        if (length * PixelsPerMm < 20)
        {
            HintChanged?.Invoke(this, "Too short to build. Hold the button down and drag out the line of the wall.");
            InvalidateVisual();
            return;
        }

        // Ending back where it began, having gone somewhere in between, closes it.
        var closed = stroke[0].DistanceTo(stroke[^1]) * PixelsPerMm <= ClosePixels * 2 &&
                     stroke.Max(p => p.DistanceTo(stroke[0])) * PixelsPerMm > ClosePixels * 4;

        // What the stroke meant without the wobble of a hand: points within a few pixels of
        // the straight line between their neighbours are dropped.
        var points = WallShapes.Simplify(stroke, Math.Max(6 / PixelsPerMm, 10)).ToList();
        if (closed && points.Count > 3) points.RemoveAt(points.Count - 1);

        PlaceCurvePieces(WallShapes.Spline(points, closed), "Draw Freehand Wall");
    }

    /// <summary>Builds the walls of a spline or freehand shape, moved off the line drawn by the offset toward their exterior.</summary>
    private void PlaceCurvePieces(IReadOnlyList<WallPiece> pieces, string name)
    {
        if (Document is null) return;

        var walls = WallShapes.Walls(WallShapes.Offset(pieces, DrawFlipped ? -DrawOffset : DrawOffset),
                ActiveWallTypeId, ActiveLevelId, ActiveLocationLine, DrawFlipped)
            .Select(Configured)
            .ToList();

        if (walls.Count == 0)
        {
            HintChanged?.Invoke(this, "Too small to build. Spread the points further apart.");
            InvalidateVisual();
            return;
        }

        Apply(walls.Count == 1 ? new AddElementCommand(Document, walls[0], name) : new AddElementsCommand(Document, walls, name));
        SelectMany(walls);

        HintChanged?.Invoke(this, walls.Count == 1
            ? "Wall placed. Drag its round grips to reshape the curve. Draw another, or Esc to stop."
            : $"{walls.Count} walls placed round the loop. Draw another, or Esc to stop.");
        InvalidateVisual();
    }

    /// <summary>The spline being clicked out, through the cursor, as it will be built.</summary>
    private void DrawPendingSpline(DrawingContext dc, WallType? type)
    {
        if (_pendingWallStart is not { } start) return;

        var points = new List<Point2D> { start };
        points.AddRange(_splinePoints);

        var closing = _splinePoints.Count >= 2 && _cursorModel.DistanceTo(start) * PixelsPerMm <= ClosePixels;
        foreach (var point in points) dc.DrawEllipse(Brushes.Transparent, _selectedPen, ModelToScreen(point), 4, 4);
        if (!closing && _cursorModel.DistanceTo(points[^1]) >= SnapStepMm) points.Add(_cursorModel);

        var drawn = WallShapes.Spline(points, closing);
        foreach (var piece in drawn) DrawModelPolyline(dc, _previewPen, piece.Curve.Points());
        if (type is null) return;

        var pieces = WallShapes.Offset(drawn, DrawFlipped ? -DrawOffset : DrawOffset);
        foreach (var piece in pieces)
            DrawWallBody(dc, PreviewWall(piece), type, _previewPen);

        if (pieces.Count > 0) DrawFlipArrows(dc, PreviewWall(pieces[0]), type);
    }

    private Wall PreviewWall(WallPiece piece) => new()
    {
        Start = piece.Start, End = piece.End, Bulge = piece.Bulge, Ellipse = piece.Ellipse, Spline = piece.Spline,
        LocationLine = ActiveLocationLine, Flipped = DrawFlipped
    };

    /// <summary>
    /// Works out what the user is pointing at, so a dimension can follow it afterwards.
    ///
    /// Snapping already lands the cursor on a wall end or a grid crossing; this records
    /// <em>which</em> one, which is what turns a drawn measurement into a measurement of the
    /// model.
    /// </summary>
    private DimensionReference ReferenceAt(Point2D point)
    {
        if (Document is null) return DimensionReference.ToPoint(point);

        var tolerance = Math.Max(WallJoins.JoinTolerance, 2 / PixelsPerMm);

        foreach (var wall in OnActiveLevel<Wall>())
        {
            if (wall.Start.DistanceTo(point) <= tolerance) return DimensionReference.ToWall(wall, atStart: true);
            if (wall.End.DistanceTo(point) <= tolerance) return DimensionReference.ToWall(wall, atStart: false);
        }

        // On a wall: the line of it the options bar prefers - its centreline, the face nearer
        // the click, its core's middle or the nearer core face.
        foreach (var wall in OnActiveLevel<Wall>())
        {
            if (Document.GetWallType(wall) is not { } type) continue;

            var (along, across) = wall.Locate(type.Structure, point);
            if (along >= 0 && along <= wall.Length && Math.Abs(across) <= type.Structure.TotalWidth / 2 + tolerance)
                return DimensionReference.ToWall(Document, wall, point, DimensionPrefer);
        }

        foreach (var grid in OnActiveLevel<Grid>())
        {
            if (grid.Line.ClosestPointTo(point).DistanceTo(point) <= tolerance)
                return DimensionReference.ToGrid(grid, point);
        }

        return DimensionReference.ToPoint(point);
    }

    /// <summary>A click with the Aligned dimension tool. Public so tests can drive it.</summary>
    public void PlaceDimensionPointAt(Point2D raw) => PlaceDimensionPoint(raw);

    /// <summary>
    /// A click with the Aligned dimension tool: what it measures from, what it measures to, then
    /// where its line goes - the third click, the dimension following the cursor until then.
    /// </summary>
    private void PlaceDimensionPoint(Point2D raw)
    {
        if (Document is null) return;

        var point = SnapPoint(raw, null, out _);

        if (_pendingDimension is null)
        {
            _pendingDimension = ReferenceAt(point);
            _cursorModel = point;
            HintChanged?.Invoke(this, "Now click what to measure to. Esc cancels.");
            InvalidateVisual();
            return;
        }

        if (_pendingDimensionEnd is null)
        {
            var end = ReferenceAt(point);
            if (new Dimension { Start = _pendingDimension, End = end }.Measure(Document) < 1)
            {
                HintChanged?.Invoke(this, "Those two are the same place. Pick somewhere else.");
                return;
            }

            _pendingDimensionEnd = end;
            HintChanged?.Invoke(this, "Now click where the dimension line goes. Esc cancels.");
            InvalidateVisual();
            return;
        }

        var dimension = new Dimension
        {
            Start = _pendingDimension,
            End = _pendingDimensionEnd,
            LevelId = ActiveLevelId,
            TypeId = ActiveDimensionType()
        };
        dimension.Offset = OffsetThrough(dimension, raw);

        Apply(new AddElementCommand(Document, dimension, "Add Dimension"));
        Select(dimension);

        _pendingDimension = null;
        _pendingDimensionEnd = null;
        HintChanged?.Invoke(this, dimension.IsAssociative(Document)
            ? $"{dimension.DisplayText(Document)} — follows the model."
            : $"{dimension.DisplayText(Document)} — measured between points, not attached.");

        InvalidateVisual();
    }

    /// <summary>Tags whatever is under the cursor, reading a sensible field for its category.</summary>
    private void PlaceTag(Point2D raw)
    {
        if (Document is null) return;

        var target = HitTest(raw);
        if (target is null)
        {
            HintChanged?.Invoke(this, "Nothing there to tag. Click an element.");
            return;
        }

        var field = target.Category switch
        {
            BuiltInCategory.Rooms => "Name",
            BuiltInCategory.Walls => "Type Name",
            BuiltInCategory.Grids => "Name",
            BuiltInCategory.Stairs => StairParameters.Summary.Name,
            BuiltInCategory.Ramps => RampParameters.Summary.Name,
            _ => "Mark"
        };

        var tag = new Tag
        {
            TargetId = target.Id,
            Field = field,
            Position = raw + new Vector2D(600, 600),
            LevelId = ActiveLevelId
        };

        Apply(new AddElementCommand(Document, tag, $"Tag {target.Category}"));
        Select(tag);
        HintChanged?.Invoke(this, $"Tagged: {tag.Read(Document)}. Change the field on the right.");
    }

    /// <summary>A click with the Text tool: a box opened there to type the note in.</summary>
    private void PlaceTextNote(Point2D raw)
    {
        if (Document is null) return;
        if (HitTest(raw) is TextNote existing) BeginNoteEdit(existing.Position, existing);
        else BeginNoteEdit(SnapToGrid(raw));
    }

    /// <summary>
    /// Draws a gridline. The name follows the drawing convention: grids running across the
    /// page are lettered, those running up it are numbered.
    /// </summary>
    private void PlaceGridPoint(Point2D model)
    {
        if (Document is null) return;

        if (_pendingWallStart is null)
        {
            _pendingWallStart = model;
            HintChanged?.Invoke(this, "Click again to finish the gridline. Esc cancels.");
        }
        else if (_pendingWallStart.Value.DistanceTo(model) >= SnapStepMm)
        {
            var grid = new Grid { Start = _pendingWallStart.Value, End = model };
            grid.Name = Grids.NextName(Document, grid.IsVertical);

            Apply(new AddElementCommand(Document, grid, $"Draw Grid {grid.Name}"));
            Select(grid);

            _pendingWallStart = null;
            HintChanged?.Invoke(this, $"Grid {grid.Name} added. Click to start another.");
        }

        InvalidateVisual();
    }

    // ---- editing tools ---------------------------------------------------------

    /// <summary>How far the Offset tool puts its copy, in millimetres.</summary>
    public double OffsetDistance { get; set; } = 1000;

    /// <summary>Whether Mirror leaves the originals where they are and reflects copies.</summary>
    public bool MirrorKeepsOriginal { get; set; } = true;

    /// <summary>How many there are in an array, the original included.</summary>
    public int ArrayCount { get; set; } = 3;

    /// <summary>Whether the Array tool repeats round a centre rather than along a line.</summary>
    public bool ArrayRadial { get; set; }

    /// <summary>
    /// How far round a radial array goes, degrees anticlockwise: 360 spaces the copies evenly
    /// all the way round; less puts the last of them that far round from the first.
    /// </summary>
    public double ArrayAngle { get; set; } = 360;

    /// <summary>
    /// Offsets a wall: a parallel copy, the set distance away, on the side that was clicked.
    ///
    /// The doors are not copied. An offset is setting out a new line of construction next to
    /// an existing one, and a second wall arriving with the first wall's doors already cut
    /// into it would be wrong far more often than right.
    /// </summary>
    private void OffsetAt(Point2D raw)
    {
        if (Document is null) return;

        if (OffsetTarget(raw) is not var (wall, side))
        {
            HintChanged?.Invoke(this, "Offset works on walls. Click on or beside one, on the side the copy should go.");
            return;
        }

        if (OffsetDistance <= 0)
        {
            HintChanged?.Invoke(this, "Set an offset distance greater than zero.");
            return;
        }

        if (ElementCopy.Clone(wall) is not Wall copy) return;

        // A curved wall's copy is concentric: its ends move along the radius, and it keeps its sweep.
        var curve = wall.LocationCurve;
        copy.Start = curve.At(0, OffsetDistance * side);
        copy.End = curve.At(curve.Length, OffsetDistance * side);

        Apply(new AddElementCommand(Document, copy, "Offset Wall"));
        Select(copy);

        HintChanged?.Invoke(this,
            $"Offset {Units.FormatLength(OffsetDistance)}. Click another wall, or Esc to stop.");
    }

    /// <summary>
    /// The wall Offset would copy from a click here, and which side of it the copy goes: the
    /// wall clicked, or the one whose face is nearest within reach - a click just off it in the
    /// room - on the side the click is.
    /// </summary>
    private (Wall Wall, double Side)? OffsetTarget(Point2D raw)
    {
        if ((HitTestWall(raw) ?? WallFaceNear(raw, Math.Max(NearWallReach, 12 / PixelsPerMm))) is not { } wall) return null;
        return (wall, wall.LocationCurve.Locate(raw).Left >= 0 ? 1.0 : -1.0);
    }

    /// <summary>Where the copy would go, dashed, as the cursor moves beside a wall with Offset.</summary>
    private void DrawOffsetPreview(DrawingContext dc)
    {
        if (ActiveTool != PlanTool.Offset || OffsetDistance <= 0 || OffsetTarget(_cursorModel) is not var (wall, side)) return;

        var curve = wall.LocationCurve;
        var steps = wall.IsCurved ? 24 : 1;
        DrawModelPolyline(dc, _previewPen, Enumerable.Range(0, steps + 1).Select(i => curve.At(curve.Length * i / steps, OffsetDistance * side)).ToList());
    }

    /// <summary>
    /// Mirrors the selection about a line picked with two clicks.
    ///
    /// By default it mirrors copies and leaves the originals, because the thing mirroring is
    /// almost always for is making the other half of something symmetrical.
    /// </summary>
    private void PlaceMirrorPoint(Point2D point)
    {
        if (Document is null) return;

        if (!HostedCopies.AnyToMove(_selection))
        {
            HintChanged?.Invoke(this, "Nothing to mirror. Select something with the Select tool first.");
            return;
        }

        if (_pendingWallStart is null)
        {
            _pendingWallStart = point;
            HintChanged?.Invoke(this, "Click a second point on the mirror line. Esc cancels.");
            InvalidateVisual();
            return;
        }

        if (_pendingWallStart.Value.DistanceTo(point) < SnapStepMm)
        {
            HintChanged?.Invoke(this, "The two points are too close to define a line.");
            return;
        }

        var axis = Line2D.Through(_pendingWallStart.Value, point);
        _pendingWallStart = null;

        Point2D Reflect(Point2D at) => ElementTransforms.ReflectPoint(at, axis);
        if (MirrorKeepsOriginal)
        {
            var copies = ElementCopy.Duplicate(Document, _selection);
            var copied = copies.Select(copy => copy.Id).ToHashSet();
            foreach (var copy in copies.Where(copy => !HostedCopies.Alone(copy, copied))) ElementTransforms.Mirror(copy, axis);

            // A door mirrored on its own goes into the wall its image lands in, hung the other way.
            var homeless = HostedCopies.Settle(Document, copies, Reflect);
            copies = copies.Except(homeless).ToList();
            if (copies.Count == 0)
            {
                HintChanged?.Invoke(this, HomelessHint(homeless, "mirrored"));
                InvalidateVisual();
                return;
            }

            FitLoneChimneys(copies);

            Apply(Dormers.AddCopies(Document, copies, "Mirror Copy"));
            var movable = copies.Where(ElementTransforms.CanMove).ToList();
            SelectMany(movable.Count > 0 ? movable : copies);

            HintChanged?.Invoke(this, $"Mirrored {Plural(copies.Count, "element")} as copies." + (homeless.Count > 0 ? " " + HomelessHint(homeless, "mirrored") : ""));
        }
        else
        {
            if (RefusePinned(_selection, "mirrored - Keep originals mirrors copies of it instead")) return;

            // A chimney mirrored to face a wall turns round to face the room, as one step with the mirror;
            // a door mirrored on its own goes into the wall its image lands in.
            var command = new MirrorElementsCommand(_selection.ToList(), axis, Document);
            var rehosted = HostedCopies.Move(Document, _selection.ToList(), Reflect, "Mirror", out var stayed);
            command.Redo();
            rehosted?.Redo();
            var fitted = _selection.OfType<Wall>().Any() ? null : FitChimneysCommand.For(Document, _selection.OfType<Chimney>());
            var steps = new IUndoableCommand?[] { command, rehosted, fitted }.OfType<IUndoableCommand>().ToList();
            History?.Record(steps.Count == 1 ? steps[0] : new CompositeCommand("Mirror", steps));

            HintChanged?.Invoke(this, $"Mirrored {Plural(_selection.Count - stayed.Count, "element")}." + (stayed.Count > 0 ? " " + HomelessHint(stayed, "mirrored") : ""));
        }

        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    /// <summary>
    /// Repeats the selection along a step picked with two clicks.
    ///
    /// The whole array is one command, so one undo takes it all back. An array undone copy by
    /// copy would leave a model half-built on every accidental undo.
    /// </summary>
    private void PlaceArrayPoint(Point2D point)
    {
        if (Document is null) return;

        if (!HostedCopies.AnyToMove(_selection))
        {
            HintChanged?.Invoke(this, "Nothing to repeat. Select something with the Select tool first.");
            return;
        }

        if (ArrayCount < 2)
        {
            HintChanged?.Invoke(this, "An array needs a count of at least 2.");
            return;
        }

        if (ArrayRadial)
        {
            RadialArrayAbout(point);
            return;
        }

        if (_pendingWallStart is null)
        {
            _pendingWallStart = point;
            HintChanged?.Invoke(this, $"Click where the next of {ArrayCount} goes. Esc cancels.");
            InvalidateVisual();
            return;
        }

        var step = point - _pendingWallStart.Value;
        _pendingWallStart = null;

        if (step.X == 0 && step.Y == 0)
        {
            HintChanged?.Invoke(this, "The spacing is zero, so every copy would sit on the original.");
            InvalidateVisual();
            return;
        }

        var placed = new List<Element>();
        var homeless = new List<Element>();
        var taken = new List<(Guid Wall, double From, double To)>();

        for (var i = 1; i < ArrayCount; i++)
        {
            var copies = ElementCopy.Duplicate(Document, _selection);
            var shift = step * i;
            foreach (var copy in copies)
                if (ElementTransforms.CanMove(copy))
                    ElementTransforms.Move(copy, shift);

            // Windows along a front go into it, each where its step takes it.
            var left = HostedCopies.Settle(Document, copies, point => point + shift, taken);
            homeless.AddRange(left);
            placed.AddRange(copies.Except(left));
        }

        if (placed.Count == 0)
        {
            HintChanged?.Invoke(this, HomelessHint(homeless, "repeated"));
            InvalidateVisual();
            return;
        }

        FitLoneChimneys(placed);
        Apply(Dormers.AddCopies(Document, placed, $"Array x{ArrayCount}"));

        HintChanged?.Invoke(this,
            $"Placed {ArrayCount - 1} {(ArrayCount - 1 == 1 ? "copy" : "copies")}, " +
            $"{Units.FormatLength(Math.Sqrt(step.X * step.X + step.Y * step.Y))} apart." + (homeless.Count > 0 ? " " + HomelessHint(homeless, "placed") : ""));

        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    /// <summary>The turn between one copy of a radial array and the next, degrees.</summary>
    private double RadialStep => Math.Abs(Math.Abs(ArrayAngle) - 360) < 1e-6 ? ArrayAngle / ArrayCount : ArrayAngle / (ArrayCount - 1);

    /// <summary>A point turned about a centre, anticlockwise.</summary>
    private static Point2D TurnedAbout(Point2D point, Point2D centre, double degrees)
    {
        var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
        var offset = point - centre;
        return centre + new Vector2D(offset.X * cos - offset.Y * sin, offset.X * sin + offset.Y * cos);
    }

    /// <summary>
    /// Repeats the selection round a centre - chairs round a table, columns round a rotunda -
    /// each copy turned as well as moved, as one step to undo. Doors and windows on their own go
    /// into the wall each copy lands in. Public so tests can drive it.
    /// </summary>
    public bool RadialArrayAbout(Point2D centre)
    {
        if (Document is null || !HostedCopies.AnyToMove(_selection) || ArrayCount < 2) return false;
        if (Math.Abs(ArrayAngle) < 1e-6 || Math.Abs(ArrayAngle) > 360 + 1e-6)
        {
            HintChanged?.Invoke(this, "Give an angle for the array between 1° and 360°: 360 spaces them all the way round.");
            return false;
        }

        var step = RadialStep;
        var placed = new List<Element>();
        var homeless = new List<Element>();
        var taken = new List<(Guid Wall, double From, double To)>();
        for (var i = 1; i < ArrayCount; i++)
        {
            var copies = ElementCopy.Duplicate(Document, _selection);
            var degrees = step * i;
            var ids = copies.Select(copy => copy.Id).ToHashSet();
            foreach (var copy in copies.Where(copy => !HostedCopies.Alone(copy, ids)))
                ElementTransforms.Rotate(copy, centre, degrees);

            var left = HostedCopies.Settle(Document, copies, point => TurnedAbout(point, centre, degrees), taken);
            homeless.AddRange(left);
            placed.AddRange(copies.Except(left));
        }

        if (placed.Count == 0)
        {
            HintChanged?.Invoke(this, HomelessHint(homeless, "repeated"));
            InvalidateVisual();
            return false;
        }

        FitLoneChimneys(placed);
        Apply(Dormers.AddCopies(Document, placed, $"Radial Array x{ArrayCount}"));
        HintChanged?.Invoke(this,
            $"Placed {ArrayCount - 1} {(ArrayCount - 1 == 1 ? "copy" : "copies")} round the centre, {Math.Abs(step).ToString("0.##", CultureInfo.CurrentCulture)}° apart." +
            (homeless.Count > 0 ? " " + HomelessHint(homeless, "placed") : ""));
        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
        return true;
    }

    /// <summary>A radial array as it would be made about the cursor: the selection's lines at each turn.</summary>
    private void DrawRadialArrayPreview(DrawingContext dc)
    {
        if (ActiveTool != PlanTool.Array || !ArrayRadial || Document is null || !IsMouseOver || _selection.Count == 0 || ArrayCount < 2) return;

        var centre = _cursorModel;
        DrawCentreMarker(dc, centre);
        var step = RadialStep;
        var lines = _selection.SelectMany(Ghost).ToList();
        for (var i = 1; i < ArrayCount; i++)
        foreach (var line in lines)
            DrawModelPolyline(dc, RotatePreviewPen, line.Select(point => TurnedAbout(point, centre, step * i)).ToList());
    }

    private static string Plural(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

    /// <summary>What a paste, an array or a mirror left out, for want of a wall or a face to go in.</summary>
    private static string HomelessHint(IReadOnlyCollection<Element> homeless, string done) =>
        homeless.Count == 0
            ? ""
            : $"{Plural(homeless.Count, homeless.All(element => element is Opening or WallOpening) ? "opening" : "hosted element")} not {done}: "
              + "no wall there to go in, or one already there. Doors and windows go into the wall under where they land.";

    // ---- clipboard -------------------------------------------------------------

    /// <summary>
    /// Copies of what was copied, taken at the moment of copying.
    ///
    /// They are copies rather than references so that editing the originals after pressing
    /// Ctrl+C does not change what gets pasted - which is what copying means everywhere else.
    /// </summary>
    private List<Element> _clipboard = new();

    /// <summary>The centre of what was copied, which is what lands on the cursor when pasting.</summary>
    private Point2D _clipboardCentre;

    /// <summary>What was copied takes up in plan, drawn on the cursor while a paste waits for a click.</summary>
    private BoundingBox2D _clipboardBox = BoundingBox2D.Empty;

    /// <summary>The lines what was copied is drawn by on the cursor, worked out once when it is copied.</summary>
    private List<IReadOnlyList<Point2D>> _clipboardGhost = new();

    public bool CanPaste => _clipboard.Count > 0;

    /// <summary>Whether a paste is waiting for a click to say where it goes: Paste picked from the ribbon, away from the plan.</summary>
    public bool PastePending { get; private set; }

    /// <summary>
    /// Paste picked where the cursor is not on the plan - the ribbon's button: what was copied
    /// follows the cursor onto the plan and goes where it is clicked, rather than where the
    /// cursor last left the plan.
    /// </summary>
    public void BeginPaste()
    {
        if (_clipboard.Count == 0) return;

        PastePending = true;
        HintChanged?.Invoke(this, $"Click where to paste {Plural(_clipboard.Count, "element")} - the middle of it goes where you click. Esc cancels.");
        InvalidateVisual();
    }

    /// <summary>What is being pasted, drawn on the cursor by its lines, with the box round it all.</summary>
    private void DrawPastePreview(DrawingContext dc)
    {
        if (!PastePending) return;

        var shift = _cursorModel - _clipboardCentre;
        foreach (var line in _clipboardGhost)
            DrawModelPolyline(dc, _previewPen, line.Select(point => point + shift).ToList());

        if (_clipboard.Count < 2 || _clipboardBox.IsEmpty) return;
        var (min, max) = (new Point2D(_clipboardBox.MinX, _clipboardBox.MinY) + shift, new Point2D(_clipboardBox.MaxX, _clipboardBox.MaxY) + shift);
        dc.DrawGeometry(null, _previewPen, _renderer.BuildOutline(new[] { min, new Point2D(max.X, min.Y), max, new Point2D(min.X, max.Y) }));
    }

    public void CopySelection()
    {
        if (Document is null || _selection.Count == 0) return;

        _clipboard = ElementCopy.Duplicate(Document, _selection);
        _clipboardBox = BoxOf(_clipboard);
        _clipboardGhost = _clipboard.SelectMany(Ghost).ToList();
        _clipboardCentre = CentreOf(_clipboard);

        HintChanged?.Invoke(this,
            $"Copied {Plural(_clipboard.Count, "element")}. Ctrl+V, then click where it goes; " +
            "Ctrl+Shift+V pastes in the same place, on whichever level is open.");
    }

    /// <summary>
    /// Pastes onto the level being drawn.
    ///
    /// <paramref name="inPlace"/> keeps the original coordinates, which is how a storey is
    /// built from the one below: copy the ground floor's walls, open the first floor, paste in
    /// place. Otherwise the copy is centred on the cursor.
    /// </summary>
    public void Paste(bool inPlace)
    {
        if (Document is null || _clipboard.Count == 0) return;

        // Pasting again must make new elements again, not add the same ones twice.
        var pasted = ElementCopy.Duplicate(Document, _clipboard);

        var elsewhere = pasted.Where(element => element.LevelId != ActiveLevelId && element is not Grid).Select(element => element.Id).ToHashSet();
        foreach (var element in pasted) MoveToLevel(element, ActiveLevelId);

        // Pasted onto another storey, what it was attached to or joined into stayed behind: a
        // wall pasted up a floor does not go on reaching for the roof of the floor below.
        var copied = pasted.Select(element => element.Id).ToHashSet();
        foreach (var element in pasted.Where(element => elsewhere.Contains(element.Id))) LetGoOfWhatStayed(element, copied);

        PastePending = false;
        var shift = inPlace ? new Vector2D(0, 0) : _cursorModel - _clipboardCentre;
        if (!inPlace)
        {
            foreach (var element in pasted)
                if (ElementTransforms.CanMove(element))
                    ElementTransforms.Move(element, shift);
        }

        // A door, a window or what is fixed to a wall, copied without it: into the wall it lands in.
        var homeless = HostedCopies.Settle(Document, pasted, point => point + shift);
        pasted = pasted.Except(homeless).ToList();
        var level = Document.FindLevel(ActiveLevelId)?.Name ?? "this level";
        if (pasted.Count == 0)
        {
            HintChanged?.Invoke(this, HomelessHint(homeless, "pasted"));
            InvalidateVisual();
            return;
        }

        FitLoneChimneys(pasted);

        Apply(Dormers.AddCopies(Document, pasted, inPlace ? "Paste in Place" : "Paste"));
        var selectable = pasted.Where(element => element is not IHostedElement).ToList();
        SelectMany(selectable.Count > 0 ? selectable : pasted);

        HintChanged?.Invoke(this, $"Pasted {Plural(pasted.Count, "element")} on {level}." + (homeless.Count > 0 ? " " + HomelessHint(homeless, "pasted") : ""));

        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    /// <summary>
    /// Re-hosts a pasted element on another storey, carrying a wall's, a column's or a stair's
    /// top constraint up or down with it.
    ///
    /// A ground-floor wall that reached up to the first floor, pasted onto the first floor,
    /// should reach up to the second - not keep pointing at the level it is now standing on,
    /// which would give it no height at all. A stair the same: from the first floor to the
    /// second, repeating as many storeys further as it did.
    /// </summary>
    private void MoveToLevel(Element element, Guid levelId)
    {
        if (Document is null || element.LevelId == levelId) return;

        var ordered = Document.Levels.OrderBy(level => level.Elevation).ToList();
        var from = ordered.FindIndex(level => level.Id == element.LevelId);
        var to = ordered.FindIndex(level => level.Id == levelId);

        // The level as many storeys up or down as the element moved, where there is one above where it now stands.
        Guid? Shifted(Guid top)
        {
            var topIndex = ordered.FindIndex(level => level.Id == top);
            var shifted = topIndex < 0 ? -1 : topIndex + (to - from);
            return shifted >= 0 && shifted < ordered.Count && shifted > to ? ordered[shifted].Id : null;
        }

        // Where there is no storey that far up, each keeps the height it was.
        if (from >= 0 && to >= 0)
        {
            switch (element)
            {
                case Wall { TopLevelId: { } top } wall:
                {
                    var height = wall.GetHeight(Document);
                    wall.TopLevelId = Shifted(top);
                    if (wall.TopLevelId is null && height > 0) wall.UnconnectedHeight = height;
                    break;
                }
                case Column { TopLevelId: { } top } column:
                {
                    var height = column.GetHeight(Document);
                    column.TopLevelId = Shifted(top);
                    if (column.TopLevelId is null && height > 0) column.UnconnectedHeight = height;
                    break;
                }
                case Ramp { TopLevelId: { } top } ramp:
                {
                    // Up to the level matching its own, or rising as far as it did.
                    var rise = Ramps.Top(Document, ramp) - Ramps.Bottom(Document, ramp);
                    ramp.TopLevelId = top == element.LevelId ? levelId : Shifted(top);
                    if (ramp.TopLevelId is null) ramp.UnconnectedHeight = Math.Max(Ramps.MinimumRise, rise);
                    break;
                }
                case Stair { TopLevelId: { } top } stair:
                {
                    var layout = Stairs.Layout(Document, stair);
                    stair.TopLevelId = Shifted(top);
                    if (stair.TopLevelId is null) stair.UnconnectedHeight = Math.Max(Stairs.MinimumRise, layout.Top - layout.Bottom);
                    stair.RepeatToLevelId = stair.TopLevelId is not null && stair.RepeatToLevelId is { } repeat ? Shifted(repeat) : null;
                    break;
                }
                case Beam beam when beam.EndLevelId != Guid.Empty:
                {
                    // A brace up to the next floor goes up to the next floor from where it now stands, or keeps the rise it had (round 234).
                    var rise = Beams.Line(Document, beam, 1) - (Document.FindLevel(beam.LevelId)?.Elevation ?? 0);
                    if (Shifted(beam.EndLevelId) is { } shifted) beam.EndLevelId = shifted;
                    else (beam.EndLevelId, beam.EndOffset) = (Guid.Empty, rise);
                    break;
                }
            }
        }

        element.LevelId = levelId;
    }

    /// <summary>A pasted element's attachments and joins to anything not pasted with it, let go.</summary>
    private static void LetGoOfWhatStayed(Element element, HashSet<Guid> pasted)
    {
        bool Stayed(Guid? id) => id is { } other && !pasted.Contains(other);

        switch (element)
        {
            case Wall wall:
                if (Stayed(wall.TopAttachedTo)) wall.TopAttachedTo = null;
                if (Stayed(wall.BaseAttachedTo)) wall.BaseAttachedTo = null;
                break;
            case Column column:
                if (Stayed(column.TopAttachedTo)) column.TopAttachedTo = null;
                if (Stayed(column.BaseAttachedTo)) column.BaseAttachedTo = null;
                break;
            case Roof roof when Stayed(roof.JoinedTo):
                roof.JoinedTo = null;
                break;
        }
    }

    private Point2D CentreOf(IEnumerable<Element> elements) => BoxOf(elements) is { IsEmpty: false } box ? box.Centre : _cursorModel;

    /// <summary>
    /// What elements take up in plan: every point they are set out by, and the place in its
    /// wall of a door, a window or an opening.
    /// </summary>
    private BoundingBox2D BoxOf(IEnumerable<Element> elements)
    {
        var box = BoundingBox2D.Empty;

        foreach (var element in elements)
        {
            switch (element)
            {
                case Opening opening when Document?.Find<Wall>(opening.HostWallId) is { } host:
                    box = box.Include(opening.GetCentre(host));
                    break;
                case WallOpening cut when Document?.Find<Wall>(cut.HostWallId) is { } host:
                    box = box.Include(host.LocationCurve.PointAt(cut.DistanceAlongWall));
                    break;
                default:
                    foreach (var point in ElementTransforms.PlanPoints(element)) box = box.Include(point);
                    break;
            }
        }

        return box;
    }

    /// <summary>
    /// Draws a section marker, which is also the section view itself: there is no separate
    /// "create the view" step, because the cut line is all a section is.
    /// </summary>
    private void PlaceSectionPoint(Point2D model)
    {
        if (Document is null) return;

        if (_pendingWallStart is null)
        {
            _pendingWallStart = model;
            HintChanged?.Invoke(this, "Click again to finish the cut line. Esc cancels.");
        }
        else if (_pendingWallStart.Value.DistanceTo(model) >= SnapStepMm)
        {
            var section = new SectionMarker
            {
                Start = _pendingWallStart.Value,
                End = model,
                LevelId = ActiveLevelId,
                Name = Sections.NextName(Document)
            };

            Apply(new AddElementCommand(Document, section, $"Draw Section {section.Name}"));
            Select(section);

            _pendingWallStart = null;
            HintChanged?.Invoke(this,
                $"Section {section.Name} added. It is shown in the section panel on the right.");

            SectionPlaced?.Invoke(this, section);
        }

        InvalidateVisual();
    }

    /// <summary>
    /// Places a door or window in the wall under the cursor. The opening is positioned by
    /// its distance along that wall, so it stays put when the wall is later moved.
    /// </summary>
    /// <summary>How high a window is placed above the floor when nothing else says.</summary>
    public const double NewWindowSillHeight = 900;

    /// <summary>Space while placing doors and windows: which side the next one hinges from.</summary>
    private bool _placeFlipHand;

    /// <summary>Tag on Placement: each door or window placed gets a tag of its mark beside it.</summary>
    public bool TagOnPlacement { get; set; }

    /// <summary>The door or window a click would place where the cursor is, shown before it is placed.</summary>
    private Opening? _openingPreview;

    /// <summary>
    /// The door or window a click here would place, or why not: in the wall under the cursor,
    /// snapped along it and kept inside it, swinging toward the side of the wall the cursor is
    /// on and hinged as Space last set - as Revit places them.
    /// </summary>
    private Opening? OpeningAt(Point2D raw, bool isDoor, out string? problem, Wall? on = null, double? sillHeight = null)
    {
        problem = null;
        if (Document is null) return null;

        // The wall under the cursor, or the one a click in the 3D view landed on.
        var wall = on ?? HitTestWall(raw);
        if (wall is null)
        {
            problem = isDoor ? "A door needs a wall. Click on one." : "A window needs a wall. Click on one.";
            return null;
        }

        // A curtain wall takes a door as a panel of its own rather than as a hole cut in it. A
        // window is cut in, so that it can be selected, sized and moved like any other.
        if (isDoor && Document.IsCurtainWall(wall))
        {
            problem = "That is a curtain wall: click a bottom panel to make it a door of the type selected.";
            return null;
        }

        var type = Document.FindType<OpeningType>(isDoor ? ActiveDoorTypeId : ActiveWindowTypeId);
        if (type is null)
        {
            problem = "No type is selected for that tool.";
            return null;
        }

        // Where along the wall the click landed, snapped, then nudged so it fits. Placed from
        // a view that shows heights, it goes at the height it was put.
        var distance = Units.SnapToGrid(wall.LocationCurve.Locate(raw).Along, SnapStepMm);
        var sill = sillHeight is { } asked ? Math.Max(0, asked) : isDoor ? 0 : NewWindowSillHeight;
        var (width, height) = (type.Width, type.Height);
        double placed;

        // A window is made to suit the wall it goes in: smaller, keeping its proportions, where
        // the wall has not room for it - a dormer's front, a gable, a short stretch between
        // corners - with a little wall left all round it. A curtain wall holds it in a panel.
        if (!isDoor && !Document.IsCurtainWall(wall))
        {
            if (WallOpenings.SizeToFit(Document, wall, Math.Clamp(distance, 0, wall.Length), sill, width, height) is not { } size)
            {
                problem = "There is no room in this wall for a window here, not even a small one. Try where the wall is taller or longer.";
                return null;
            }

            (placed, sill, width, height) = size;
        }
        else if (WallOpenings.ClampToWall(wall, width, distance) is { } clamped)
            placed = clamped;
        else
        {
            problem = $"That wall is {Units.FormatLength(wall.Length)} long - too short for a " +
                      $"{Units.FormatLength(width)} {(isDoor ? "door" : "window")}.";
            return null;
        }

        if (!WallOpenings.CanPlace(Document, wall, width, placed))
        {
            problem = "There is already an opening there.";
            return null;
        }

        // It opens toward the side of the wall the cursor is on.
        var interiorSide = Document.GetWallType(wall) is { } wallType && wall.Locate(wallType.Structure, raw).Across < 0;

        Opening opening = isDoor ? new Door() : new BimWindow();
        opening.SillHeight = sill;
        if (Math.Abs(width - type.Width) > 1e-6) (opening.WidthOverride, opening.HeightOverride) = (width, height);
        opening.HostWallId = wall.Id;
        opening.DistanceAlongWall = placed;
        opening.TypeId = type.Id;
        opening.LevelId = wall.LevelId;
        opening.FlipFacing = isDoor && interiorSide;
        opening.FlipHand = _placeFlipHand;

        // Hung to open to a side it has room to: not up into the soffit under the eaves.
        if (isDoor) opening.FlipFacing = DoorSwing.Settle(flip => DoorSwing.Hits(Document, opening, flip), opening.FlipFacing, out _);

        // Placed into a slanted wall, it leans with it. One that was already in the wall when
        // the wall was slanted keeps standing upright, which is Revit's rule.
        if (Document.GetWallType(wall) is { } lean && WallLean.Leans(wall, lean))
            opening.Orientation = OpeningOrientation.Slanted;

        // A door stays inside the wall too, made shorter under a slope - see Opening.Placed -
        // unless there is no room there for it at all.
        if (opening.PlacedIn(Document, wall, type, placed) is null)
        {
            problem = $"The wall is too low here for a {(isDoor ? "door" : "window")}. Try further along it, where it is higher.";
            return null;
        }

        return opening;
    }

    /// <summary>The bay the Window tool builds instead of a window, from its options bar: none for a window.</summary>
    public BaySettings Bay { get; set; } = BaySettings.Default;

    /// <summary>
    /// A click with the Window tool set to a bay: a whole bay rising out of the outside wall clicked - its walls, windows, floors and roof - as
    /// one step (round 139). Public so it can be driven from tests.
    /// </summary>
    public bool PlaceBay(Point2D raw)
    {
        if (Document is null) return false;
        if (HitTestWall(raw) is not { } wall)
        {
            HintChanged?.Invoke(this, "Click on an outside wall where the middle of the bay should be.");
            return false;
        }

        if (Bays.Add(Document, wall, raw, Bay, ActiveWindowTypeId, out var problem) is not { } command)
        {
            HintChanged?.Invoke(this, problem ?? string.Empty);
            return false;
        }

        // Already done: recorded as one step.
        History?.Record(command);
        HintChanged?.Invoke(this, $"{EnumText.Humanise(Bay.Shape)} bay added, {Bay.Storeys} storey{(Bay.Storeys == 1 ? string.Empty : "s")} high - its walls, windows, floors and roof are ordinary elements now, to change as any other; Undo takes it all away.");
        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
        return true;
    }

    private void PlaceOpening(Point2D raw, bool isDoor, Wall? on = null, double? sillHeight = null)
    {
        if (Document is null) return;

        // A curtain wall has no hole cut in it for a door: the panel clicked becomes the door.
        if (isDoor && (on ?? HitTestWall(raw)) is { } curtain && Document.IsCurtainWall(curtain) && PlaceCurtainDoor(raw, curtain)) return;

        if (OpeningAt(raw, isDoor, out var problem, on, sillHeight) is not { } opening)
        {
            HintChanged?.Invoke(this, problem ?? string.Empty);
            return;
        }

        // In a curtain wall it stays inside the panel it was put in.
        if (Document.FindType<OpeningType>(opening.TypeId) is { } placedType)
            (opening.DistanceAlongWall, opening.SillHeight) =
                opening.KeptInPanel(Document, placedType, opening.DistanceAlongWall, opening.SillHeight);

        // Numbered as they are placed, from 1, as door and window tags read them.
        opening.Mark = isDoor ? OpeningMarks.Next<Door>(Document) : OpeningMarks.Next<BimWindow>(Document);

        var commands = new List<IUndoableCommand> { new AddElementCommand(Document, opening, isDoor ? "Place Door" : "Place Window") };
        if (TagOnPlacement && TagBeside(opening) is { } tag)
            commands.Add(new AddElementCommand(Document, tag, "Tag"));

        Apply(commands.Count == 1 ? commands[0] : new CompositeCommand(isDoor ? "Place Door" : "Place Window", commands));
        _openingPreview = null;
        Select(opening);

        // Said when it had to be brought down or made shorter to fit its wall, so that is no surprise.
        var type = Document.FindType<OpeningType>(opening.TypeId);
        var (placedSill, placedHeight) = opening.Placed(Document, type);
        HintChanged?.Invoke(this, opening.WidthOverride is { } madeWidth
            ? $"Made smaller to fit the wall: {Units.FormatLength(madeWidth)} x {Units.FormatLength(placedHeight)}, " +
              $"sill {Units.FormatLength(placedSill)}. Change Width and Height in Properties for another size."
            : Math.Abs(placedHeight - opening.HeightOf(type)) > 1 || Math.Abs(placedSill - opening.SillHeight) > 1
                ? $"Fitted inside the wall: sill {Units.FormatLength(placedSill)}, {Units.FormatLength(placedHeight)} high. " +
                  "It goes back up to its full size if the wall is made taller."
                : DefaultHintFor(ActiveTool));
    }

    /// <summary>
    /// The Door tool on a curtain wall: the bottom panel clicked becomes a door of the type the
    /// tool has selected, mullion to mullion and standing on the floor, and the mullion under it
    /// goes - as replacing a panel with a curtain wall door does in Revit. Making it a panel
    /// again is what takes the door away.
    /// </summary>
    private bool PlaceCurtainDoor(Point2D raw, Wall wall)
    {
        if (Document is null || !Document.IsCurtainWall(wall)) return false;

        // A curtain wall takes a curtain wall door - a glass one made to be a panel - whatever
        // the tool holds, as Revit's Type Selector offers only those on a panel.
        if (CurtainDoors.TypeFor(Document, ActiveDoorTypeId) is not { } type)
        {
            HintChanged?.Invoke(this, "No door type is selected for the tool.");
            return true;
        }

        var swapped = type.Id != ActiveDoorTypeId;

        if (CurtainDoors.Place(Document, wall, type, wall.LocationCurve.Locate(raw).Along) is not { } placement)
        {
            HintChanged?.Invoke(this, $"There is no room for a {Units.FormatLength(type.Width)} door in that curtain wall.");
            return true;
        }

        Apply(new SetCurtainLayoutCommand(wall, placement.Grid, placement.Panels, "Place Door"));
        _curtainDoorPreview = null;
        Select(wall);
        HintChanged?.Invoke(this, swapped
            ? $"A curtain wall takes a glass door: {type.Name} went in. Edit Curtain Grid changes it."
            : placement.AddedLines
                ? $"A bay was cut for the {type.Name}, with glass around it. Drag a grid line in Edit Curtain Grid to resize it."
                : $"That panel is now a {type.Name}. Click another panel to place another.");
        InvalidateVisual();
        return true;
    }

    /// <summary>
    /// A door or window put in from the 3D view: the wall clicked takes it, at the point along
    /// it that was clicked, and a window at the height it was clicked at. Revit places doors
    /// and windows in plan, section, elevation and 3D alike, and a wall seen in 3D is often the
    /// one you want to put a window in.
    /// </summary>
    public bool PlaceOpeningIn3D(Guid elementId, Point3D at)
    {
        if (Document is null || ActiveTool is not (PlanTool.Door or PlanTool.Window)) return false;

        // The wall itself, or the curtain wall a clicked panel belongs to.
        var wall = Document.Find<Wall>(elementId)
                   ?? (CurtainPanel.Find(Document, elementId) is { } panel
                       ? Document.Find<Wall>(panel.HostWallId)
                       : null);
        if (wall is null) return false;

        var isDoor = ActiveTool == PlanTool.Door;
        var point = new Point2D(at.X, at.Y);

        // A window is centred on the height clicked; a door stands on the floor.
        double? sill = null;
        if (!isDoor && Document.FindType<OpeningType>(ActiveWindowTypeId) is { } type)
        {
            // No higher than the wall is tall - which for a gable or a wall under a slope is its outline's top.
            var tall = WallProfile.Of(Document, wall) is { } outline ? WallProfile.Top(outline) : wall.GetHeight(Document);
            var room = Math.Max(0, tall - type.Height);
            sill = Units.SnapToGrid(Math.Clamp(at.Z - wall.GetBaseElevation(Document) - type.Height / 2, 0, room), SnapStepMm);
        }

        PlaceOpening(point, isDoor, wall, sill);
        return true;
    }

    /// <summary>
    /// Mirrors a curtain wall's door panel: hinged the other side, or opening the other way.
    /// It is what Mirror means for a panel, which is fixed in its bay and has no line to be
    /// mirrored about. A panel that is not a door has nothing to mirror.
    /// </summary>
    public bool FlipCurtainPanel(CurtainPanel panel, bool hand)
    {
        if (Document is null || Document.Find<Wall>(panel.HostWallId) is not { } wall) return false;

        if (panel.Cell(Document) is not { Kind: CurtainPanelKind.Door })
        {
            HintChanged?.Invoke(this, "Only a door panel can be mirrored. Give the panel a door type first.");
            return true;
        }

        // Not turned to open to a side it would hit something opening to, when it clears this one.
        if (!hand && panel.Cell(Document) is { } here &&
            DoorSwing.Hits(Document, wall, here, !here.FlipFacing) is { } hit && DoorSwing.Hits(Document, wall, here, here.FlipFacing) is null)
        {
            var why = $"The door stays opening this way: the other way it would swing up into {hit}.";
            HintChanged?.Invoke(this, why);
            DoorRefused?.Invoke(this, why);
            return true;
        }

        var panels = (wall.CurtainPanels ?? Array.Empty<CurtainPanelOverride>())
            .Select(p => p.Column != panel.Column || p.Row != panel.Row
                ? p
                : hand
                    ? p with { FlipHand = !p.FlipHand }
                    : p with { FlipFacing = !p.FlipFacing })
            .ToList();

        Apply(new SetCurtainLayoutCommand(wall, wall.CurtainGrid, panels, "Mirror Panel"));
        Select(panel);
        HintChanged?.Invoke(this, hand ? "Hinged on the other side." : "Opening the other way.");
        InvalidateVisual();
        return true;
    }

    /// <summary>A door or window turned to face the other way - unless it would hit something opening that way and does not this way.</summary>
    private void FlipFacing(Opening opening)
    {
        if (Document is not null && DoorSwing.Hits(Document, opening, !opening.FlipFacing) is { } hit &&
            DoorSwing.Hits(Document, opening, opening.FlipFacing) is null)
        {
            var why = $"The door stays opening this way: the other way it would swing up into {hit}.";
            HintChanged?.Invoke(this, why);
            DoorRefused?.Invoke(this, why);
            return;
        }

        Apply(new FlipOpeningCommand(opening, facing: true));
    }

    /// <summary>A door opened to a side it has room to - turned to the other, if it would hit something opening the way it faces - or shut.</summary>
    private void OpenDoor(Opening opening, bool open)
    {
        if (open && Document is not null &&
            DoorSwing.Settle(flip => DoorSwing.Hits(Document, opening, flip), opening.FlipFacing, out var hit) != opening.FlipFacing)
        {
            Apply(new CompositeCommand("Open", new IUndoableCommand[] { new FlipOpeningCommand(opening, facing: true), new OpenOpeningCommand(opening, true) }));
            HintChanged?.Invoke(this, $"The door stands open - the other way: the way it faced, it would swing up into {hit}.");
            return;
        }

        Apply(new OpenOpeningCommand(opening, open));
    }

    /// <summary>
    /// Opens or shuts a curtain wall's door panel. A panel is not an element of its own on the
    /// wall, so this goes through the wall's list of panels the same way mirroring one does.
    /// </summary>
    public bool OpenCurtainPanel(CurtainPanel panel, bool open)
    {
        if (Document is null || Document.Find<Wall>(panel.HostWallId) is not { } wall) return false;

        if (panel.Cell(Document) is not { Kind: CurtainPanelKind.Door })
        {
            HintChanged?.Invoke(this, "Only a door panel opens. Give the panel a door type first.");
            return true;
        }

        // Opened, to a side it has room to.
        string? hit = null;
        var facing = open && panel.Cell(Document) is { } here
            ? DoorSwing.Settle(flip => DoorSwing.Hits(Document, wall, here, flip), here.FlipFacing, out hit)
            : (bool?)null;

        var panels = (wall.CurtainPanels ?? Array.Empty<CurtainPanelOverride>())
            .Select(p => p.Column != panel.Column || p.Row != panel.Row ? p : p with { IsOpen = open, FlipFacing = facing ?? p.FlipFacing })
            .ToList();

        Apply(new SetCurtainLayoutCommand(wall, wall.CurtainGrid, panels, open ? "Open Panel" : "Close Panel"));
        Select(panel);
        HintChanged?.Invoke(this, hit is not null
            ? $"The door stands open - the other way: the way it faced, it would swing up into {hit}."
            : open ? "The door stands open." : "The door is shut.");
        InvalidateVisual();
        return true;
    }

    /// <summary>A tag of an opening's mark, set off the wall on the side away from its swing, clear of the leaf and its controls.</summary>
    private Tag? TagBeside(Opening opening)
    {
        if (Document?.Find<Wall>(opening.HostWallId) is not { } wall || Document.GetWallType(wall) is not { } type) return null;

        var side = opening.FlipFacing ? 1.0 : -1.0;
        return new Tag
        {
            TargetId = opening.Id,
            Field = "Mark",
            LevelId = opening.LevelId,
            Position = wall.PointAt(type.Structure, opening.DistanceAlongWall, side * (type.Width / 2 + 450)),
            ShowLeader = false
        };
    }

    /// <summary>The curtain wall panel under the cursor that the Door tool would fill, if there is one.</summary>
    private (Wall Wall, CurtainWallType Type, CurtainCell Cell)? _curtainDoorPreview;

    /// <summary>Where a door would land in the curtain wall under this point: the bay it would fill.</summary>
    private (Wall Wall, CurtainWallType Type, CurtainCell Cell)? CurtainDoorAt(Point2D raw)
    {
        if (Document is null || HitTestWall(raw) is not { } wall || CurtainLayout.Of(Document, wall) is not { } layout) return null;
        if (CurtainDoors.TypeFor(Document, ActiveDoorTypeId) is not { } type) return null;

        return CurtainDoors.Place(Document, wall, type, wall.LocationCurve.Locate(raw).Along) is { } placement
            ? (wall, layout.Type, placement.Cell)
            : null;
    }

    /// <summary>The door or window that would be placed where the cursor is, drawn over the plan.</summary>
    private void DrawOpeningPreview(DrawingContext dc)
    {
        if (ActiveTool is not (PlanTool.Door or PlanTool.Window)) return;

        if (_curtainDoorPreview is var (curtain, curtainType, cell))
            _renderer.DrawCurtainDoorPreview(dc, curtain, curtainType, cell);

        if (_openingPreview is not null) _renderer.DrawOpeningPreview(dc, _openingPreview);
    }

    // ---- flip controls and Pick New Host for a selected door or window ---------------------

    /// <summary>
    /// The flip controls of the one door or window selected: a pair of arrows across the wall
    /// that flips which way it faces, and a pair along it that flips its hand.
    /// </summary>
    private IReadOnlyList<(Point2D At, Vector2D Direction, bool Facing)> OpeningFlipControls()
    {
        if (Document is null || _selection.Count != 1 || _selection[0] is not Opening opening) return Array.Empty<(Point2D, Vector2D, bool)>();
        if (Document.Find<Wall>(opening.HostWallId) is not { } wall || Document.GetWallType(wall) is not { } type) return Array.Empty<(Point2D, Vector2D, bool)>();
        if (Document.FindType<OpeningType>(opening.TypeId) is not { } openingType) return Array.Empty<(Point2D, Vector2D, bool)>();

        var side = opening.FlipFacing ? -1.0 : 1.0;
        var away = type.Width / 2 + 22 / PixelsPerMm;
        var normal = wall.ExteriorNormalAt(opening.DistanceAlongWall) * side;
        var tangent = wall.TangentAt(opening.DistanceAlongWall);

        return new[]
        {
            (wall.PointAt(type.Structure, opening.DistanceAlongWall, side * away), normal, true),
            (wall.PointAt(type.Structure, opening.DistanceAlongWall + opening.WidthOf(openingType) / 2 + 16 / PixelsPerMm, -side * away), tangent, false)
        };
    }

    private (Point2D At, Vector2D Direction, bool Facing)? OpeningFlipAt(Point screen)
    {
        foreach (var control in OpeningFlipControls())
            if ((ModelToScreen(control.At) - screen).Length <= 11) return control;

        return null;
    }

    /// <summary>A flip control: a line with an arrowhead at each end, blue as the other controls are.</summary>
    private void DrawOpeningFlipControls(DrawingContext dc)
    {
        foreach (var (at, direction, _) in OpeningFlipControls())
        {
            var centre = ModelToScreen(at);
            var screenDirection = ModelToScreen(at + direction * (10 / PixelsPerMm)) - centre;
            if (screenDirection.Length < 1e-6) continue;
            screenDirection.Normalize();
            var side = new Vector(-screenDirection.Y, screenDirection.X);

            var a = centre - screenDirection * 9;
            var b = centre + screenDirection * 9;
            dc.DrawLine(_selectedPen, a, b);
            foreach (var (tip, back) in new[] { (b, -screenDirection), (a, screenDirection) })
            {
                var head = new StreamGeometry();
                using (var ctx = head.Open())
                {
                    ctx.BeginFigure(tip, true, true);
                    ctx.PolyLineTo(new[] { tip + back * 6 + side * 4, tip + back * 6 - side * 4 }, true, false);
                }

                head.Freeze();
                dc.DrawGeometry(_gripBrush, _gripPen, head);
            }
        }
    }

    /// <summary>The door or window being moved to another wall, while Pick New Host waits for the click.</summary>
    private Opening? _rehosting;

    /// <summary>Pick New Host: the next wall clicked takes the selected door or window.</summary>
    /// <summary>The columns waiting for a target to attach to, and which end is being attached.</summary>
    private (IReadOnlyList<Column> Columns, bool Top)? _attachingColumns;

    /// <summary>Whether Attach Top/Base is waiting for a target to be clicked.</summary>
    public bool AttachingColumns => _attachingColumns is not null;

    /// <summary>What happens where the columns being attached meet the target they are given.</summary>
    public ColumnAttachmentStyle ColumnAttachmentStyle { get; set; } = ColumnAttachmentStyle.CutColumn;

    /// <summary>How far the attached end stops short of the target's face.</summary>
    public double ColumnAttachmentOffset { get; set; }

    /// <summary>Raised when Attach Top/Base starts waiting for a target, and when it stops.</summary>
    public event EventHandler? AttachColumnsChanged;

    /// <summary>
    /// Starts the attachment: the next click picks what the selected columns are attached to.
    ///
    /// The target is picked rather than found, because which one is meant is the person's
    /// decision - a column under two slabs should go to the one they mean, not the lower.
    /// </summary>
    public bool BeginAttachColumns(bool top)
    {
        if (Document is null) return false;

        var columns = _selection.OfType<Column>().ToList();
        if (columns.Count == 0) return false;

        _attachingColumns = (columns, top);
        AttachColumnsChanged?.Invoke(this, EventArgs.Empty);

        HintChanged?.Invoke(this,
            $"Click the floor, ceiling or roof to attach the {(top ? "top" : "base")} to. Esc cancels.");

        InvalidateVisual();
        return true;
    }

    /// <summary>A click while Attach waits: the columns take that slab as what holds them.</summary>
    private bool AttachColumnsAt(Point2D raw)
    {
        if (Document is null || _attachingColumns is not { } pending) return false;

        var target = Document.All<Slab>()
            .Where(slab => slab.LevelId == ActiveLevelId && slab.Contains(raw))
            .OrderByDescending(slab => slab.GetTopElevation(Document))
            .FirstOrDefault();

        if (target is null)
        {
            HintChanged?.Invoke(this, "Click a floor, ceiling or roof to attach to.");
            return true;
        }

        _attachingColumns = null;
        AttachColumnsChanged?.Invoke(this, EventArgs.Empty);

        Apply(new AttachColumnsCommand(
            pending.Columns.Select(column => (column, pending.Top, (Guid?)target.Id)),
            pending.Top ? "Attach Column Tops" : "Attach Column Bases",
            ColumnAttachmentStyle,
            ColumnAttachmentOffset));

        HintChanged?.Invoke(this,
            $"{Plural(pending.Columns.Count, "column")} attached to the {target.Category.ToString().TrimEnd('s').ToLowerInvariant()}.");

        InvalidateVisual();
        return true;
    }

    /// <summary>The component waiting to be moved onto another host, if one is.</summary>
    private Component? _rehostingComponent;

    /// <summary>Whether Pick New is waiting for a new host to be clicked.</summary>
    public bool PickingNewHost => _rehostingComponent is not null;

    /// <summary>
    /// What Pick New will take as the new host: only a vertical face, any face, or the view's
    /// work plane. Revit's Placement panel, which appears while the move is being made.
    /// </summary>
    public ComponentPlacementMode PickNewHostMode { get; set; } = ComponentPlacementMode.Face;

    /// <summary>Raised when Pick New starts waiting for a host, and when it stops.</summary>
    public event EventHandler? PickNewHostChanged;

    public void BeginPickNewHost()
    {
        if (_selection.Count == 1 && _selection[0] is Component component)
        {
            if (Document?.FindType<ComponentType>(component.TypeId) is not { IsHosted: true })
            {
                HintChanged?.Invoke(this, "That family stands on a level rather than on a face. Change its Level instead.");
                return;
            }

            _rehostingComponent = component;
            PickNewHostChanged?.Invoke(this, EventArgs.Empty);
            HintChanged?.Invoke(this, "Move over the new host and click. Placement above says what will be taken. Esc cancels.");
            InvalidateVisual();
            return;
        }

        if (_selection.Count != 1 || _selection[0] is not Opening opening)
        {
            HintChanged?.Invoke(this, "Select one door or window first.");
            return;
        }

        _rehosting = opening;
        HintChanged?.Invoke(this, "Click the wall to move it into, where it should go along it. Esc cancels.");
    }

    /// <summary>
    /// A click while Pick New Host waits on a component: it goes onto that wall's face, or off
    /// the wall and onto the level where empty space was clicked. A work-plane-based family can
    /// live on either; a face-based one must land on a wall.
    /// </summary>
    private bool RehostComponentAt(Point2D raw)
    {
        if (Document is null || _rehostingComponent is not { } component) return false;
        if (Document.FindType<ComponentType>(component.TypeId) is not { } type) return false;

        if (CandidateHost(component, type, raw) is not { } moved)
        {
            HintChanged?.Invoke(this, PickNewHostMode switch
            {
                ComponentPlacementMode.VerticalFace => "Nothing there stands up. Move over a wall.",
                ComponentPlacementMode.WorkPlane => "This family is fixed to a face; it cannot go on a work plane.",
                _ => "Nothing there can carry it. Move over a wall, a floor, a ceiling or a roof."
            });

            return true;
        }

        _rehostingComponent = null;
        PickNewHostChanged?.Invoke(this, EventArgs.Empty);

        Apply(new RehostComponentCommand(component, moved));
        Select(component);

        HintChanged?.Invoke(this,
            $"Moved onto {ComponentHosting.Describe(Document, component, type)}.");

        InvalidateVisual();
        return true;
    }

    /// <summary>
    /// Where the component would land if the new host were picked here: the same answer the
    /// click will give, so the preview cannot promise something the click will not do.
    /// </summary>
    private Component? CandidateHost(Component component, ComponentType type, Point2D raw)
    {
        if (Document is null) return null;

        var at = PickNewHostMode == ComponentPlacementMode.WorkPlane ? SnapPoint(raw, null, out _) : raw;
        return ComponentHosting.MovedTo(Document, component, type, PickNewHostMode, at, ActiveLevelId);
    }

    /// <summary>
    /// The component drawn where Pick New would put it, and the host it would land on outlined,
    /// so it can be seen before it is done rather than after.
    /// </summary>
    private void DrawPickNewHostPreview(DrawingContext dc)
    {
        if (Document is null || _rehostingComponent is not { } component) return;
        if (Document.FindType<ComponentType>(component.TypeId) is not { } type) return;
        if (CandidateHost(component, type, _cursorModel) is not { } moved) return;

        // What would carry it, outlined the way pre-highlighting outlines what a click picks.
        if (ComponentHosting.HostOf(Document, moved) is { } host) DrawHoverOutline(dc, host);

        var frame = ComponentModel.FrameOf(moved, 0);
        foreach (var outline in ComponentModel.PlanOutlines(type, frame, component))
            dc.DrawGeometry(null, _previewPen, _renderer.BuildOutline(outline));
    }

    /// <summary>A click while Pick New Host waits: the opening goes into that wall, there.</summary>
    private bool RehostAt(Point2D raw)
    {
        if (Document is null || _rehosting is not { } opening) return false;

        var type = Document.FindType<OpeningType>(opening.TypeId);
        var wall = HitTestWall(raw);
        if (wall is null || type is null || Document.IsCurtainWall(wall))
        {
            HintChanged?.Invoke(this, "Click a wall - not a curtain wall - to move it into.");
            return true;
        }

        var distance = Units.SnapToGrid(wall.LocationCurve.Locate(raw).Along, SnapStepMm);
        if (WallOpenings.ClampToWall(wall, type.Width, distance) is not { } placed)
        {
            HintChanged?.Invoke(this, "That wall is too short for it.");
            return true;
        }

        _rehosting = null;
        Apply(new RehostOpeningCommand(opening, wall, placed));
        Select(opening);
        HintChanged?.Invoke(this, "Moved into the new wall. Its type, sill and facing are as they were.");
        InvalidateVisual();
        return true;
    }

    /// <summary>
    /// Places a room in the enclosure under the cursor. The room is not drawn - the walls
    /// around the point are traced, so the room is whatever they enclose.
    /// </summary>
    private void PlaceRoom(Point2D raw)
    {
        if (Document is null) return;

        var boundary = RoomBoundary.Trace(Document, ActiveLevelId, raw);
        if (!boundary.IsEnclosed)
        {
            HintChanged?.Invoke(this,
                "That point is not enclosed by walls. Close the space, then place the room.");
            return;
        }

        if (RoomBoundary.FindRoomEnclosing(Document, ActiveLevelId, raw) is { } occupant)
        {
            Select(occupant);
            HintChanged?.Invoke(this,
                $"{occupant} is already here. It is now selected - edit it on the right.");
            return;
        }

        var number = Document.All<Room>().Count() + 1;
        var room = new Room
        {
            Location = raw,
            LevelId = ActiveLevelId,
            Name = "Room",
            Number = number.ToString("000")
        };

        Apply(new AddElementCommand(Document, room, "Place Room"));
        Select(room);
        HintChanged?.Invoke(this,
            $"Room {room.Number}: {Units.FormatArea(boundary.Area)}. Click another space.");
    }

    /// <summary>The type new components are placed from.</summary>
    public Guid ActiveComponentTypeId { get; set; }

    /// <summary>
    /// How far the component about to be placed has been turned, in degrees. Pressing Space
    /// while the tool is live turns it a quarter turn, which is how a chair is put at a table.
    /// </summary>
    public double ComponentRotation { get; set; }

    /// <summary>
    /// Puts a component where it was clicked (specification section 2.1, "Components").
    ///
    /// A freestanding one stands on the active level wherever it is put. One whose family is
    /// fixed to a face looks for a wall under the cursor and stands against it, at the fixing
    /// height its family says - a wall light at two metres, a wall-hung basin at eight hundred
    /// - and is carried by that wall from then on.
    /// </summary>
    private void PlaceComponent(Point2D raw)
    {
        if (Document is null) return;

        if (Document.FindType<ComponentType>(ActiveComponentTypeId) is not { } type)
        {
            HintChanged?.Invoke(this, "Pick a component family on the options bar first.");
            return;
        }

        var component = new Component
        {
            TypeId = type.Id,
            TypeKind = type.Kind,
            LevelId = ActiveLevelId,
            Location = SnapPoint(raw, null, out _),
            Rotation = ComponentRotation
        };

        // A ceiling light hangs from the ceiling over where it is put - or, with no ceiling over
        // it, at its height under the storey above. Never on a wall.
        if (ComponentModel.HangsFromCeiling(type))
        {
            var ceiling = Document.All<Ceiling>()
                .Where(candidate => candidate.LevelId == ActiveLevelId && candidate.Contains(component.Location))
                .OrderBy(candidate => candidate.GetBottomElevation(Document))
                .FirstOrDefault();
            component.Elevation = type.DefaultElevation;

            // A US smoke or heat detector or alarm, or a ceiling strobe, with no ceiling over it goes up against the floor above: NFPA 72 has it there (round 250).
            var above = ceiling is null && Document.ProjectInformation.ClearanceStandard.IsUs()
                        && type.Form is ComponentForm.SmokeAlarm or ComponentForm.HeatAlarm or ComponentForm.SmokeDetector or ComponentForm.HeatDetector or ComponentForm.VisualAlarm
                ? Services.CeilingOver(Document, ActiveLevelId, component.Location) - (Document.FindLevel(ActiveLevelId)?.Elevation ?? 0) - type.Height : null;
            if (ceiling is not null)
            {
                component.Elevation = 0;
                component.HostOn(Document, ceiling, component.Location, underneath: true);
            }
            else if (above > 0) component.Elevation = above.Value;

            Apply(new AddElementCommand(Document, component, "Place Component"));
            Select(component);
            HintChanged?.Invoke(this, ceiling is not null
                ? $"{type.Name} hung from the ceiling. Click for the next one."
                : above > 0 ? $"{type.Name} put up against the floor above. Click for the next one."
                : $"{type.Name} hung with its top {Core.Units.FormatMm(type.DefaultElevation + type.Height)} above the floor - there's no ceiling over it to hang from.");
            InvalidateVisual();
            return;
        }

        // On the wall clicked - or, for a fitting fixed to a wall, the face of the one just in front of where it was put, as a WC backs onto one.
        var host = type.IsHosted ? HitTestWall(raw) ?? (type.Placement == ComponentPlacement.FaceBased ? WallFaceNear(raw, Math.Max(NearWallReach, 12 / PixelsPerMm)) : null) : null;
        if (host is not null && component.HostOn(Document, host, raw))
        {
            // Its height above the floor - measured from the floor's top, where the floor is built up above the level.
            component.Elevation = type.DefaultElevation;
            component.StandsOn = FloorSurfaces.FloorUnder(Document, ActiveLevelId, component.Location)?.Id;

            // A wall unit closes up to the one beside it, and hangs its height above the worktop
            // under it; a cooker hood hangs its height over the hob.
            ComponentPlacing.CloseUp(Document, component, type);
            if (type.Kind == BuiltInCategory.Casework && ComponentPlacing.OverWorktop(Document, component, type) is { } over)
                component.Elevation = over;
            else if (type.Form == ComponentForm.CookerHood && ComponentPlacing.OverHob(Document, component, type) is { } hob)
                component.Elevation = hob;
        }
        else if (type.Placement == ComponentPlacement.FaceBased)
        {
            HintChanged?.Invoke(this, $"{type.Name} is fixed to a wall face. Click on a wall to place it.");
            return;
        }

        // A bed, a wardrobe, a WC, a kitchen unit put down near a wall backs onto it, facing the room.
        var fitted = !component.IsHosted && ComponentPlacing.FitToWalls(Document, component);

        Apply(new AddElementCommand(Document, component, "Place Component"));
        Select(component);

        HintChanged?.Invoke(this, component.IsHosted
            ? $"{type.Name} placed on the wall. Space turns the next one; Pick New Host moves this one."
            : fitted
                ? $"{type.Name} set against the wall, facing the room. Click beside it for the next of a run; Space turns one put down away from a wall."
                : $"{type.Name} placed. Space turns the next one a quarter turn.");

        InvalidateVisual();
    }

    /// <summary>Turns a component already in the model a quarter turn about where it stands.</summary>
    public bool TurnPlacedComponent(Component component)
    {
        if (Document is null) return false;

        var turned = ComponentHosting.Copy(component);
        turned.Rotation = (component.Rotation + 90) % 360;

        Apply(new RehostComponentCommand(component, turned, "Turn Component"));
        Select(component);
        InvalidateVisual();
        return true;
    }

    /// <summary>Turns the component about to be placed a quarter turn, as Space does in Revit.</summary>
    public bool TurnComponent()
    {
        if (ActiveTool != PlanTool.Component) return false;

        ComponentRotation = (ComponentRotation + 90) % 360;
        HintChanged?.Invoke(this, $"Next component turned to {ComponentRotation:0}°.");
        InvalidateVisual();
        return true;
    }

    /// <summary>The type new columns are placed from.</summary>
    public Guid ActiveColumnTypeId { get; set; }

    /// <summary>How far the column about to be placed has been turned, in degrees.</summary>
    public double ColumnRotation { get; set; }

    /// <summary>
    /// The level a new column is taken to. Null leaves it unconnected, standing its type's
    /// height, which is what it is until someone says what it reaches.
    /// </summary>
    public Guid? ColumnTopLevelId { get; set; }

    /// <summary>
    /// Whether a new column goes down from the level being drawn on rather than up from it -
    /// Revit's Depth against Height. Down, the level chosen is the one it stands on and the
    /// level being drawn on is the one it reaches.
    /// </summary>
    public bool ColumnGoesDown { get; set; }

    /// <summary>
    /// Stands an architectural column where it was clicked (specification section 3.2).
    ///
    /// It is put on the active level and left unconstrained above, which is what a column is
    /// until someone says what it meets: Top Level, or Attach Top to the slab over it.
    /// </summary>
    private void PlaceColumn(Point2D raw)
    {
        if (Document is null) return;

        if (Document.FindType<ColumnType>(ActiveTool == PlanTool.StructuralColumn ? ActiveStructuralColumnTypeId : ActiveColumnTypeId) is not { } type)
        {
            HintChanged?.Invoke(this, "Pick a column type on the options bar first.");
            return;
        }

        var column = NewColumn(type, SnapPoint(raw, null, out _));

        // Put on a wall, it sits against the face it was put on rather than straddling the
        // wall's line: a pier is flush with one face and steps out of the other.
        if (ColumnJoins.FlushWith(Document, column, type, ColumnJoins.NearestFace(Document, column, raw)) is { } flush)
            column.Location = flush;

        Apply(new AddElementCommand(Document, column, "Place Column"));
        Select(column);

        HintChanged?.Invoke(this, ColumnJoins.JoinedWall(Document, column) is not null
            ? $"{type.Name} placed in the wall; it is drawn as part of it. Attach Top takes it up to what is over it."
            : $"{type.Name} placed. Attach Top takes it up to the floor, ceiling or roof over it.");

        InvalidateVisual();
    }

    /// <summary>
    /// A column of this type at a point, constrained the way the options bar says: up from the
    /// level being drawn on to the level chosen, or down from it to that level.
    /// </summary>
    private Column NewColumn(ColumnType type, Point2D at)
    {
        var column = new Column
        {
            TypeId = type.Id,
            LevelId = ActiveLevelId,
            Location = at,
            Rotation = ColumnRotation,
            Structural = type.Structural
        };

        if (ColumnTopLevelId is not { } chosen) return column;

        // Going down, the level chosen is what it stands on and this plan's level is its top.
        if (ColumnGoesDown)
        {
            column.LevelId = chosen;
            column.TopLevelId = ActiveLevelId;
        }
        else
        {
            column.TopLevelId = chosen;
        }

        return column;
    }

    /// <summary>
    /// Stands a column at every intersection of the selected grids, which is how a frame is set
    /// out: the grid says where the columns go, so they are put there together rather than
    /// pointed at one at a time. Intersections already holding a column are left alone.
    /// </summary>
    public bool PlaceColumnsAtGrids()
    {
        if (Document is null) return false;

        if (Document.FindType<ColumnType>(ActiveTool == PlanTool.StructuralColumn ? ActiveStructuralColumnTypeId : ActiveColumnTypeId) is not { } type)
        {
            HintChanged?.Invoke(this, "Pick a column type on the options bar first.");
            return true;
        }

        var grids = _selection.OfType<Grid>().ToList();
        if (grids.Count < 2)
        {
            HintChanged?.Invoke(this, "Select two or more gridlines that cross, then use At Grids.");
            return true;
        }

        var columns = ColumnGrids.AtIntersections(Document, grids, type, ActiveLevelId,
            ColumnGoesDown ? ActiveLevelId : ColumnTopLevelId);

        // Going down, each column stands on the level chosen and reaches this one.
        if (ColumnGoesDown && ColumnTopLevelId is { } below)
            foreach (var column in columns) column.LevelId = below;

        if (columns.Count == 0)
        {
            HintChanged?.Invoke(this, "Those gridlines cross nowhere new - every intersection already has a column.");
            return true;
        }

        Apply(new AddElementsCommand(Document, columns, "Place Columns at Grids"));
        SelectMany(columns);

        HintChanged?.Invoke(this, $"{columns.Count} columns placed at the grid intersections.");
        InvalidateVisual();
        return true;
    }

    /// <summary>Turns the column about to be placed a quarter turn, as Space does for a component.</summary>
    public bool TurnColumn()
    {
        if (ActiveTool is not (PlanTool.Column or PlanTool.StructuralColumn)) return false;

        ColumnRotation = (ColumnRotation + 90) % 360;
        HintChanged?.Invoke(this, $"Next column turned to {ColumnRotation:0}°.");
        InvalidateVisual();
        return true;
    }

    /// <summary>The column standing at a point, if there is one on the active level.</summary>
    private Column? ColumnAt(Point2D raw) =>
        Document is null
            ? null
            : Document.All<Column>()
                .Where(column => column.LevelId == ActiveLevelId)
                .LastOrDefault(column =>
                    Document.FindType<ColumnType>(column.TypeId) is { } type &&
                    Polygon2D.Contains(column.Outline(type), raw));

    /// <summary>The component drawn at a point, if there is one on the active level.</summary>
    private Component? ComponentAt(Point2D raw) =>
        Document is null
            ? null
            : Document.All<Component>()
                .Where(component => component.LevelId == ActiveLevelId)
                .LastOrDefault(component =>
                    Document.FindType<ComponentType>(component.TypeId) is { } type &&
                    Polygon2D.Contains(
                        ComponentModel.Footprint(type, ComponentModel.FrameOf(component, 0)), raw));

    private static bool ContainsPoint(RoomBoundaryResult boundary, Point2D point) =>
        boundary.IsEnclosed && Polygon2D.Contains(boundary.Polygon, point);

    /// <summary>
    /// Lays a floor, ceiling or roof over the space under the cursor.
    ///
    /// Picking a space is a way of sketching the outline, not a link to it: the outline is
    /// then the slab's own. A floor does not change shape because someone moved a wall - it
    /// is a thing that was built, and it would have to be rebuilt.
    /// </summary>
    private void PlaceSlab(Point2D raw, PlanTool tool)
    {
        if (Document is null) return;

        var boundary = RoomBoundary.Trace(Document, ActiveLevelId, raw);
        if (!boundary.IsEnclosed)
        {
            HintChanged?.Invoke(this,
                "That point is not enclosed by walls. Close the space, then pick it again.");
            return;
        }

        var typeId = tool switch
        {
            PlanTool.Floor => ActiveFloorTypeId,
            PlanTool.Ceiling => ActiveCeilingTypeId,
            _ => ActiveRoofTypeId
        };

        var type = Document.FindType<SlabType>(typeId);
        if (type is null)
        {
            HintChanged?.Invoke(this,
                $"This project has no {tool.ToString().ToLowerInvariant()} types. " +
                "Reopen it and the template's types will be added.");
            return;
        }

        // One of each kind per space: two floors stacked in one room would both report their
        // area, and every takeoff downstream would count that floor twice.
        var existing = Document.All<Slab>()
            .FirstOrDefault(slab =>
                slab.LevelId == ActiveLevelId &&
                slab.Category == type.Category &&
                slab.Contains(raw));

        if (existing is not null)
        {
            Select(existing);
            HintChanged?.Invoke(this,
                $"There is already a {type.Category.ToString().TrimEnd('s').ToLowerInvariant()} here. " +
                "It is now selected.");
            return;
        }

        // Roofs are sketched, not picked from a room: see the roof sketch.
        Slab slab = tool == PlanTool.Ceiling ? new Ceiling { HeightOffset = 2400 } : new Floor();

        slab.SetBoundary(boundary.Polygon);
        slab.TypeId = type.Id;
        slab.LevelId = ActiveLevelId;
        if (slab is Floor floor) floor.SpanDirection = Decks.SpanFor(Document, type.Id, boundary.Polygon, null);

        Apply(new AddElementCommand(Document, slab, $"Place {type.Category.ToString().TrimEnd('s')}"));
        Select(slab);

        HintChanged?.Invoke(this, $"{type.Name}: {Units.FormatArea(slab.Area)}.");
    }

    private void SplitAt(Point2D raw)
    {
        if (Document is null) return;

        var wall = HitTestWall(raw);
        if (wall is null)
        {
            HintChanged?.Invoke(this, "No wall there. Click a wall where it should be split.");
            return;
        }

        // Split on the location line. Snapping moves the point off a sloping wall, so it is
        // projected back on afterwards - otherwise the two halves meet at a kink. A curved wall
        // is split where the click is round the arc, to the nearest 100 mm along it.
        Point2D splitPoint;
        if (wall.IsCurved)
        {
            var curve = wall.LocationCurve;
            splitPoint = curve.PointAt(Units.SnapToGrid(curve.Locate(raw).Along, SnapStepMm));
        }
        else
        {
            var line = Line2D.Through(wall.Start, wall.End);
            splitPoint = line.ClosestPointTo(SnapToGrid(line.ClosestPointTo(raw)));
        }

        if (splitPoint.DistanceTo(wall.Start) <= SnapStepMm ||
            splitPoint.DistanceTo(wall.End) <= SnapStepMm)
        {
            HintChanged?.Invoke(this, "Too close to the end of the wall to split.");
            return;
        }

        var command = new SplitWallCommand(Document, wall, splitPoint);
        Apply(command);
        Select(command.Remainder);
        HintChanged?.Invoke(this, "Wall split. Click another wall to split it.");
    }

    /// <summary>How wide Split with Gap leaves the joint, mm.</summary>
    public double JointGap { get; set; } = 25;

    /// <summary>
    /// Splits a wall with a gap between the two halves, centred where it is clicked - a movement
    /// joint. Refused where a door or window is in the way, or too near an end. Public so tests
    /// can drive it.
    /// </summary>
    public bool SplitWithGapAt(Point2D raw)
    {
        if (Document is null) return false;

        if (HitTestWall(raw) is not { } wall)
        {
            HintChanged?.Invoke(this, "No wall there. Click a wall where the joint should go.");
            return false;
        }

        if (RefusePinned(new[] { wall }, "split")) return false;

        var curve = wall.LocationCurve;
        var along = Units.SnapToGrid(curve.Locate(raw).Along, Math.Min(SnapStepMm, 10));
        if (WallGaps.Split(Document, wall, along, JointGap, out var problem) is not var (command, beyond))
        {
            HintChanged?.Invoke(this, problem ?? "That wall cannot be split there.");
            return false;
        }

        History?.Record(command);
        Select(beyond);
        HintChanged?.Invoke(this, $"Split with a {Units.FormatLength(JointGap)} gap. Click another wall for another joint.");
        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
        return true;
    }

    private void TrimAt(Point2D raw)
    {
        if (Document is null) return;

        var picked = HitTestWall(raw);
        if (picked is null)
        {
            HintChanged?.Invoke(this, "No wall there.");
            return;
        }

        if (picked.IsCurved && _trimSubject is null)
        {
            HintChanged?.Invoke(this, "A curved wall cannot be trimmed, but straight walls can be trimmed to it: pick the straight one first.");
            return;
        }

        if (_trimSubject is null)
        {
            _trimSubject = picked;
            _trimKeep = raw;
            Select(picked);
            HintChanged?.Invoke(this, "Now click the wall to trim or extend it to. Esc cancels.");
            InvalidateVisual();
            return;
        }

        if (ReferenceEquals(picked, _trimSubject))
        {
            HintChanged?.Invoke(this, "Pick a different wall as the boundary.");
            return;
        }

        if (!WallTrim.TryResolve(_trimSubject, picked, out var newStart, out var newEnd, _trimKeep))
        {
            HintChanged?.Invoke(this, "Those walls are parallel, so they never meet.");
            _trimSubject = null;
            InvalidateVisual();
            return;
        }

        Apply(new MoveWallCommand(
            _trimSubject, _trimSubject.Start, _trimSubject.End, newStart, newEnd, "Trim Wall").KeepingOpenings(Document));

        Select(_trimSubject);
        _trimSubject = null;
        HintChanged?.Invoke(this, DefaultHintFor(PlanTool.Trim));
        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonDown(e);
        _rightPressedAt = Pointer(e);

        // In a sketch, a right click stops the line being drawn, as Esc does.
        if (IsSketching) SketchEscape();
        else CancelPendingOperation();
    }

    /// <summary>Where the right button went down, so a click can be told from a pan.</summary>
    private Point? _rightPressedAt;

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);

        // A right drag pans the view; a right click on something asks what to do with it.
        var at = Pointer(e);
        var wasClick = _rightPressedAt is { } down && (at - down).Length <= 4;
        _rightPressedAt = null;
        if (!wasClick || Document is null) return;

        // The sketch has no menu of its own: a right click there has already stopped the line.
        if (IsSketching)
        {
            e.Handled = true;
            return;
        }

        // A spot level on the ground picked: taken out from its menu.
        if (GroundPointMenu(ScreenToModel(at)))
        {
            e.Handled = true;
            return;
        }

        if ((PickAt(at) ?? HitTest(ScreenToModel(at))) is not { } picked) return;

        if (!_selection.Contains(picked)) Select(picked);
        ShowMenuFor(picked, this);
        e.Handled = true;
    }

    /// <summary>The door or window drawn at this point, if there is one.</summary>
    private Opening? OpeningAt(Point2D raw) =>
        Document is null
            ? null
            : Document.Openings.FirstOrDefault(opening =>
                Document.Find<Wall>(opening.HostWallId) is { } wall &&
                Document.GetWallType(wall) is { } type &&
                opening.LevelId == ActiveLevelId &&
                wall.Locate(type.Structure, raw) is var (along, across) &&
                Math.Abs(across) <= type.Width / 2 + 60 &&
                along >= opening.GetSpan(Document.FindType<OpeningType>(opening.TypeId)!).From &&
                along <= opening.GetSpan(Document.FindType<OpeningType>(opening.TypeId)!).To);

    /// <summary>The thing drawn at a point on the screen: a door or window first, else a wall.</summary>
    public Element? PickAt(Point screen)
    {
        var raw = ScreenToModel(screen);
        return OpeningAt(raw) ?? (Element?)HitTestWall(raw);
    }

    /// <summary>
    /// What can be done with something, as a menu would list it: a header and what it does, or
    /// a null action for a line between groups. A door is opened and shut here because that is
    /// what one does with a door, and a right click is where anyone looks for it.
    /// </summary>
    public IReadOnlyList<(string Header, Action? Do)> MenuFor(Element picked)
    {
        var items = new List<(string, Action?)>();
        if (Document is null) return items;

        switch (picked)
        {
            case Opening opening:
                items.Add((opening.IsOpen ? "Close" : "Open", () => OpenDoor(opening, !opening.IsOpen)));
                items.Add((string.Empty, null));
                items.Add(("Flip Facing", () => FlipFacing(opening)));
                items.Add(("Flip Hand", () => Apply(new FlipOpeningCommand(opening, facing: false))));
                items.Add(("Pick New Host", BeginPickNewHost));
                items.Add((string.Empty, null));
                items.Add(("Delete", () => Apply(new DeleteElementCommand(Document, opening))));
                break;

            case Component component:
            {
                var family = Document.FindType<ComponentType>(component.TypeId);
                items.Add((family is null ? "Component" : $"{EnumText.Humanise(family.Kind)}: {family.Name}", null));
                items.Add((string.Empty, null));
                items.Add(("Turn 90°", () => TurnPlacedComponent(component)));
                items.Add(("Flip Hand", () => Apply(new FlipHandCommand(new[] { component }))));

                if (family?.IsHosted == true) items.Add(("Pick New Host", BeginPickNewHost));

                items.Add((string.Empty, null));
                items.Add(("Delete", () => Apply(new DeleteElementCommand(Document, component))));
                break;
            }

            case CurtainPanel panel:
                var cell = panel.Cell(Document);
                items.Add(($"Panel: column {panel.Column + 1}, row {panel.Row + 1}", null));
                if (cell?.Kind == CurtainPanelKind.Door)
                {
                    items.Add((cell.IsOpen ? "Close" : "Open", () => OpenCurtainPanel(panel, !cell.IsOpen)));
                    items.Add((string.Empty, null));
                    items.Add(("Mirror", () => FlipCurtainPanel(panel, hand: true)));
                    items.Add(("Flip Facing", () => FlipCurtainPanel(panel, hand: false)));
                }

                break;

            case Wall wall:
                items.Add(("Flip", () => Apply(new FlipWallsCommand(new[] { wall }))));
                items.Add((string.Empty, null));
                items.Add(("Delete", () => Apply(new DeleteElementCommand(Document, wall))));
                break;
        }

        // Everything of its type, here or everywhere.
        if (picked is not CurtainPanel)
        {
            if (items.Count > 0) items.Add((string.Empty, null));
            items.Add(("Select All Instances: Visible in View", () => SelectAllInstances(wholeProject: false)));
            items.Add(("Select All Instances: In Entire Project", () => SelectAllInstances(wholeProject: true)));
        }

        return items;
    }

    /// <summary>Shows that menu over a view, where the cursor is.</summary>
    public void ShowMenuFor(Element picked, UIElement over)
    {
        var entries = MenuFor(picked).Where(entry => entry.Do is not null || entry.Header.Length > 0).ToList();
        if (entries.Count == 0) return;

        var menu = new ContextMenu { PlacementTarget = over, Placement = PlacementMode.MousePoint };

        foreach (var (header, act) in entries)
        {
            if (act is null && header.Length == 0)
            {
                menu.Items.Add(new Separator());
                continue;
            }

            var item = new MenuItem { Header = header, IsEnabled = act is not null };
            if (act is { } run) item.Click += (_, _) => run();
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.ChangedButton is not (MouseButton.Middle or MouseButton.Right)) return;
        if (_dragging != GripKind.None) return;

        _isPanning = true;
        _panScreenAnchor = Pointer(e);
        _panModelAnchor = ViewCentre;
        Cursor = Cursors.SizeAll;
        CaptureMouse();
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_isPanning) return;

        _isPanning = false;
        ReleaseMouseCapture();
        Cursor = ActiveTool == PlanTool.Select ? Cursors.Arrow : Cursors.Cross;
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        var screen = Pointer(e);
        var modelUnderCursor = ScreenToModel(screen);

        var factor = e.Delta > 0 ? 1.15 : 1 / 1.15;
        var newScale = Clamp(PixelsPerMm * factor);
        if (Math.Abs(newScale - PixelsPerMm) < double.Epsilon) return;
        PixelsPerMm = newScale;

        // Keep the model point under the cursor pinned to the cursor.
        ViewCentre = new Point2D(
            modelUnderCursor.X - (screen.X - ActualWidth / 2) / PixelsPerMm,
            modelUnderCursor.Y + (screen.Y - ActualHeight / 2) / PixelsPerMm);

        RaiseViewChanged();
    }

    /// <summary>Picks whatever is under the point, preferring openings over their host.</summary>
    private Element? HitTest(Point2D model) => HitCandidates(model).FirstOrDefault();

    // ---- pre-highlighting and TAB ------------------------------------------------------

    /// <summary>How far, in screen pixels, the cursor may drift before what is under it is looked for again.</summary>
    private const double HoverSlop = 4;

    // Everything under the cursor where it last settled, in pick order, and which of them is
    // outlined: the first, until TAB steps on.
    private List<Element> _hoverCandidates = new();
    private int _hoverIndex;
    private Point2D _hoverAnchor;

    private Element? Hovered => _hoverCandidates.Count == 0 ? null : _hoverCandidates[_hoverIndex % _hoverCandidates.Count];

    // The dormer under the cursor, when what is under it is part of one: it is picked whole
    // until TAB steps on to the part itself.
    private Roof? _hoverDormer;

    private bool HoveredWhole => _hoverDormer is not null && _hoverCandidates.Count > 0 && _hoverIndex % _hoverCandidates.Count == 0;

    private readonly Pen _hoverPen = CreateHoverPen();

    private static Pen CreateHoverPen()
    {
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(0xA0, 0x2B, 0x8A, 0xE6)), 3) { LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pen;
    }

    /// <summary>
    /// Outlines what a click would pick, as Revit pre-highlights it, and names it in the status
    /// bar - with how many other things are under the cursor for TAB to reach.
    /// </summary>
    private void UpdateHover(Point2D raw)
    {
        if (_hoverCandidates.Count > 0 && _hoverAnchor.DistanceTo(raw) * PixelsPerMm < HoverSlop) return;

        var before = Hovered;
        _hoverCandidates = HitCandidates(raw).Distinct().ToList();
        _hoverIndex = 0;
        _hoverAnchor = raw;

        // A dormer is picked whole, as a group is: its roof stands first for all of it, and TAB
        // goes on to the part under the cursor on its own.
        _hoverDormer = Document is null ? null : Dormers.Of(Document, _hoverCandidates.FirstOrDefault());
        if (_hoverDormer is not null) _hoverCandidates.Insert(0, _hoverDormer);

        if (ReferenceEquals(before, Hovered)) return;
        ReportHover();
        InvalidateVisual();
    }

    /// <summary>TAB: outlines the next thing under the cursor. Returns whether there was another.</summary>
    public bool CycleHover()
    {
        if (ActiveTool != PlanTool.Select || _hoverCandidates.Count < 2) return false;

        _hoverIndex = (_hoverIndex + 1) % _hoverCandidates.Count;
        ReportHover();
        InvalidateVisual();
        return true;
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverCandidates.Count == 0) return;

        _hoverCandidates.Clear();
        InvalidateVisual();
    }

    /// <summary>"Walls : Exterior - Brick on Block", and "TAB for alternates (1 of 3)" when there are more.</summary>
    private void ReportHover()
    {
        if (Hovered is not { } element || Document is null)
        {
            HintChanged?.Invoke(this, DefaultHintFor(PlanTool.Select));
            return;
        }

        if (HoveredWhole && _hoverDormer is { } dormer)
        {
            HintChanged?.Invoke(this, $"{Dormers.Describe(Document, dormer)}: its roof and {Dormers.Parts(Document, dormer).Count - 1} walls   ·   " +
                                      $"TAB for one part of it ({_hoverIndex + 1} of {_hoverCandidates.Count})");
            return;
        }

        var category = string.Concat(element.Category.ToString().Select((c, i) => i > 0 && char.IsUpper(c) ? " " + c : c.ToString()));
        var type = Document.ElementTypes.FirstOrDefault(t => t.Id == element.TypeId);
        var name = type is null ? category : $"{category} : {type.Name}";

        HintChanged?.Invoke(this, _hoverCandidates.Count > 1
            ? $"{name}   ·   TAB for alternates ({_hoverIndex + 1} of {_hoverCandidates.Count})"
            : name);
    }

    /// <summary>The outline of whatever the cursor has picked out, drawn over the plan.</summary>
    private void DrawHover(DrawingContext dc)
    {
        if (Document is null || _isPanning || Hovered is not { } element) return;

        // A dormer picked whole is ringed whole.
        if (HoveredWhole && _hoverDormer is { } dormer)
        {
            var parts = Dormers.Parts(Document, dormer);
            if (!parts.All(IsSelected))
                foreach (var part in parts) DrawHoverOutline(dc, part);
            return;
        }

        if (IsSelected(element)) return;
        DrawHoverOutline(dc, element);
    }

    /// <summary>One element ringed the way pre-highlighting rings what a click would pick.</summary>
    private void DrawHoverOutline(DrawingContext dc, Element element)
    {
        if (Document is null) return;

        IReadOnlyList<Point2D>? ring = null;
        switch (element)
        {
            case Wall wall when Document.GetWallType(wall) is { } type:
                ring = WallJoins.GetBandOutline(Document, wall, type, type.Width / 2, -type.Width / 2);
                break;

            case Opening opening when Document.Find<Wall>(opening.HostWallId) is { } host &&
                                      Document.GetWallType(host) is { } hostType &&
                                      Document.FindType<OpeningType>(opening.TypeId) is { } openingType:
            {
                var (from, to) = opening.GetSpan(openingType);
                var half = hostType.Width / 2;
                ring = new[]
                {
                    host.PointAt(hostType.Structure, from, half), host.PointAt(hostType.Structure, to, half),
                    host.PointAt(hostType.Structure, to, -half), host.PointAt(hostType.Structure, from, -half)
                };
                break;
            }

            case WallOpening cut:
                ring = OpeningOutline(cut);
                break;

            case Slab slab:
                ring = slab.Boundary;
                break;

            case WallFooting or PadFooting or RaftFoundation or GroundBeam or Pile:
                if (Footings.Footprint(Document, element) is { Count: >= 3 } footingOutline)
                    DrawModelPolyline(dc, _hoverPen, footingOutline.Append(footingOutline[0]).ToList());
                return;

            case RoofEdgeSweep edgeSweep:
                foreach (var footprint in RoofEdgeSweeps.Footprints(Document, edgeSweep).Where(footprint => footprint.Count >= 3))
                    DrawModelPolyline(dc, _hoverPen, footprint.Append(footprint[0]).ToList());
                return;

            case RoofWindow roofWindow:
                if (RoofWindows.Frame(Document, roofWindow) is { } roofWindowFrame)
                    DrawModelPolyline(dc, _hoverPen, roofWindowFrame.Corners.Append(roofWindowFrame.Corners[0]).ToList());
                return;

            case ShaftOpening shaft:
                ring = shaft.Outline;
                break;

            case PolygonWall shaped:
                ring = shaped.Outline;
                break;

            case WallFraming framing:
            {
                var framed = Document.Find<Wall>(framing.HostId);
                ring = framed is null ? null : Document.GetWallType(framed) is { } framedType
                    ? WallJoins.GetBandOutline(Document, framed, framedType, framedType.Width / 2, -framedType.Width / 2)
                    : null;
                break;
            }

            case SlabFraming timbers:
                ring = SlabFramings.Host(Document, timbers)?.Boundary;
                break;

            case Part part:
            {
                var host = Document.Find<Wall>(part.HostId);
                ring = host is null ? null : Parts.PlanAt(Document, part, host.GetBaseElevation(Document) + CutHeight).FirstOrDefault();
                break;
            }

            case Chimney chimney:
                ring = Chimneys.Footprint(Document, chimney, ActiveLevelId);
                break;

            case RoofDrain drain:
            {
                var centre = ModelToScreen(drain.Location);
                var radius = (drain.OutletDiameter / 2 + 60) * PixelsPerMm;
                dc.DrawEllipse(null, _hoverPen, centre, radius, radius);
                return;
            }

            case Core.Mep.PipeValve valve:
                if (Core.Mep.PipeValves.At(Document, valve) is { } valveAt && Document.Find<Core.Mep.Pipe>(valve.PipeId) is { } valvePipe)
                {
                    var radius = Math.Max(valvePipe.Diameter * 2, 10 / PixelsPerMm) * PixelsPerMm;
                    dc.DrawEllipse(null, _hoverPen, ModelToScreen(new Point2D(valveAt.X, valveAt.Y)), radius, radius);
                }

                return;

            case Downpipe pipe:
                if (Downpipes.Path(Document, pipe) is { } pipePath)
                    DrawModelPolyline(dc, _hoverPen, pipePath.Footprint.Append(pipePath.Footprint[0]).ToList());
                return;

            case Room room:
                ring = room.GetBoundary(Document).Polygon;
                break;

            case Grid grid:
                DrawModelPolyline(dc, _hoverPen, new[] { grid.Start, grid.End });
                return;

            case SectionMarker section:
                DrawModelPolyline(dc, _hoverPen, new[] { section.Start, section.End });
                return;

            case Dimension dimension:
            {
                var (from, to) = dimension.GetDimensionLine(Document);
                DrawModelPolyline(dc, _hoverPen, new[] { from, to });
                return;
            }
        }

        if (ring is { Count: > 1 })
        {
            DrawModelPolyline(dc, _hoverPen, ring.Append(ring[0]).ToList());
            return;
        }

        // Anything else - a tag, a note, a sweep - is ringed where the cursor found it.
        dc.DrawEllipse(null, _hoverPen, ModelToScreen(_hoverAnchor), 9, 9);
    }

    /// <summary>
    /// Everything under a point, in the order a click picks them: annotation on top, then what
    /// is in or on walls, the walls, rooms, grids, and slabs under it all. The first is what a
    /// click takes; TAB steps through the rest, as in Revit, to reach what is underneath.
    /// </summary>
    private IEnumerable<Element> HitCandidates(Point2D model)
    {
        if (Document is null) yield break;
        RefreshViewFilter();

        // Outside a plan's crop nothing is drawn, so nothing is picked - but the scope boxes drawn over it.
        if (CropRegion is { } crop && OutsideBox(crop, model))
        {
            foreach (var box in ScopeBoxesAt(model)) yield return box;
            yield break;
        }

        // Annotation first: it is drawn on top of everything, so it must be picked from on
        // top of everything too. Its targets are sized in screen pixels, because that is how
        // big they look to the person clicking.
        var labelPick = 14 / PixelsPerMm;

        foreach (var tag in OnActiveLevel<Tag>())
            if (tag.Position.DistanceTo(model) <= labelPick) yield return tag;

        foreach (var note in OnActiveLevel<TextNote>())
            if (note.Position.DistanceTo(model) <= labelPick) yield return note;

        // Detail lines by their line, filled regions by their edge - inside one, only once nothing else is there.
        foreach (var detail in OnActiveLevel<DetailLine>())
            if (DistanceToSegment(model, detail.Start, detail.End) <= 6 / PixelsPerMm) yield return detail;
        foreach (var filled in OnActiveLevel<FilledRegion>())
            if (Enumerable.Range(0, filled.Boundary.Count).Any(i => DistanceToSegment(model, filled.Boundary[i], filled.Boundary[(i + 1) % filled.Boundary.Count]) <= 6 / PixelsPerMm)) yield return filled;

        // Repeating details by their line, or anywhere over what they draw.
        foreach (var repeating in OnActiveLevel<RepeatingDetail>())
            if (DistanceToSegment(model, repeating.Start, repeating.End) <= 6 / PixelsPerMm || OverRepeating(repeating, model)) yield return repeating;

        // On an area plan, its boundaries and areas.
        foreach (var element in AreasAt(model)) yield return element;

        foreach (var dimension in OnActiveLevel<Dimension>())
        {
            var (from, to) = dimension.GetDimensionLine(Document);
            if (DistanceToSegment(model, from, to) <= 6 / PixelsPerMm) yield return dimension;
        }

        foreach (var other in OtherDimensionsAt(model)) yield return other;
        foreach (var mark in RevisionMarksAt(model)) yield return mark;

        // A section marker crosses whatever it cuts, so it has to be picked from above the
        // walls - otherwise it could never be selected where it matters.
        foreach (var section in OnActiveLevel<SectionMarker>())
            if (DistanceToSegment(model, section.Start, section.End) <= 6 / PixelsPerMm) yield return section;

        foreach (var shaped in OnActiveLevel<PolygonWall>())
            if (Polygon2D.Contains(shaped.Outline, model)) yield return shaped;

        // A stud of a wall's frame picks the frame.
        foreach (var framing in Document.All<WallFraming>())
        {
            if (Document.Find<Wall>(framing.HostId) is not { } framed || !IsOnActiveLevel(framed)) continue;
            if (WallFramings.PlanAt(Document, framing, CutHeight).Any(stud => Polygon2D.Contains(stud, model))) yield return framing;
        }

        // A part of a wall, where the plan cuts it, before the wall it is a part of.
        foreach (var part in Document.All<Part>())
        {
            if (Document.Find<Wall>(part.HostId) is not { } host || !IsOnActiveLevel(host)) continue;
            var cut = host.GetBaseElevation(Document) + CutHeight;
            if (Parts.PlanAt(Document, part, cut).Any(outline => Polygon2D.Contains(outline, model))) yield return part;
        }

        foreach (var opening in OnActiveLevel<Opening>())
        {
            var wall = Document.Find<Wall>(opening.HostWallId);
            var wallType = wall is null ? null : Document.GetWallType(wall);
            var type = Document.FindType<OpeningType>(opening.TypeId);
            if (wall is null || wallType is null || type is null) continue;

            var centre = opening.GetCentre(wall);
            if (DistanceToSegment(model, centre, centre) <= Math.Max(type.Width, wallType.Width) / 2)
                yield return opening;
        }

        // A component stands on the floor or against a wall face, so it is picked before them:
        // it is what the cursor is actually over.
        if (ComponentAt(model) is { } component) yield return component;

        // A column stands in or beside a wall, and is drawn over it, so it is picked over it too.
        if (ColumnAt(model) is { } column) yield return column;

        // Openings are holes in walls, so they are picked before the walls they are in.
        foreach (var cut in WallOpeningsAt(model)) yield return cut;

        // Sweeps sit on wall faces, so they are picked before the walls they are on.
        foreach (var sweep in SweepsAt(model)) yield return sweep;

        // A shaft is a hole through what it passes, so it is picked before them.
        foreach (var shaft in ShaftsAt(model)) yield return shaft;

        // A downpipe stands against its wall, under its gutter: picked before either.
        foreach (var pipe in DownpipesAt(model)) yield return pipe;

        // A drain is in its roof, so it is picked before the roof; and a chimney before what it rises through.
        foreach (var drain in RoofDrainsAt(model)) yield return drain;
        foreach (var chimney in ChimneysAt(model)) yield return chimney;

        // A stair stands on the floor, and is picked before it; a railing along a floor's edge, the same.
        foreach (var spot in SpotElevationsAt(model)) yield return spot;
        foreach (var stair in StairsAt(model)) yield return stair;
        foreach (var ramp in RampsAt(model)) yield return ramp;
        foreach (var railing in RailingsAt(model)) yield return railing;
        foreach (var beam in BeamsAt(model)) yield return beam;
        foreach (var truss in TrussesAt(model)) yield return truss;
        foreach (var separator in RoomSeparatorsAt(model)) yield return separator;
        foreach (var barrier in CavityBarriersAt(model)) yield return barrier;
        foreach (var load in PlacedLoadsAt(model)) yield return load;
        foreach (var valve in ValvesAt(model)) yield return valve;
        foreach (var pipe in PipesAt(model)) yield return pipe;
        foreach (var duct in DuctsAt(model)) yield return duct;
        foreach (var run in ElectricalRunsAt(model)) yield return run;

        // An imported drawing by its lines, where it shows them: under the walls drawn over it, over the floors and rooms.
        foreach (var underlay in OnActiveLevel<CadUnderlay>())
            if (underlay.Near(model, 5 / PixelsPerMm) is var near && (near.Ends.Count > 0 || near.Along.Count > 0)) yield return underlay;

        // Roof windows are in roofs, so they are picked before the roofs they are in.
        foreach (var roofWindow in OnActiveLevel<RoofWindow>().Where(roofWindow =>
                     RoofWindows.Frame(Document, roofWindow) is { } frame && Polygon2D.Contains(frame.Corners, model)))
            yield return roofWindow;

        // Slab edges run along a floor's edge, under it or up out of it: picked before the floor.
        foreach (var slabEdge in SlabEdgesAt(model)) yield return slabEdge;

        // Fascias and gutters run round a roof's edge: thin, so picked by coming near them.
        var edgeReach = 5 / PixelsPerMm;
        foreach (var edgeSweep in OnActiveLevel<RoofEdgeSweep>().Where(edgeSweep =>
                     RoofEdgeSweeps.Footprints(Document, edgeSweep).Any(footprint => footprint.Count >= 3 &&
                         (Polygon2D.Contains(footprint, model) ||
                          footprint.Select((corner, i) => DistanceToSegment(model, corner, footprint[(i + 1) % footprint.Count])).Min() <= edgeReach))))
            yield return edgeSweep;

        // Walls before rooms: a room covers the whole floor, so it would swallow every click. A
        // joist layout under the floor is picked by its joists, before the room and the floor over it.
        foreach (var wall in WallsAt(model)) yield return wall;
        foreach (var system in JoistLayoutsAt(model)) yield return system;
        foreach (var framing in SlabFramesAt(model)) yield return framing;

        foreach (var room in OnActiveLevel<Room>().Where(room => ContainsPoint(room.GetBoundary(Document), model)))
            yield return room;

        // Grids are thin, so they are picked by proximity rather than by containing a point.
        var gridTolerance = 5 / PixelsPerMm;
        foreach (var grid in OnActiveLevel<Grid>().Where(grid => DistanceToSegment(model, grid.Start, grid.End) <= gridTolerance))
            yield return grid;

        // A callout is picked by its box's edge; a mass where this storey cuts it, before the slabs it may be built of.
        foreach (var callout in CalloutsAt(model)) yield return callout;
        foreach (var box in ScopeBoxesAt(model)) yield return box;
        foreach (var mass in MassesAt(model)) yield return mass;
        foreach (var walk in WalkthroughsAt(model)) yield return walk;
        foreach (var marker in InteriorMarkersAt(model)) yield return marker;

        // Slabs last: they are under everything, so anything above them wins the click - but for the ground, under them too.
        foreach (var slab in OnActiveLevel<Slab>().Where(slab => slab.Contains(model)).Reverse())
            yield return slab;
        foreach (var line in PropertyLinesAt(model)) yield return line;
        foreach (var footing in FootingsAt(model)) yield return footing;
        foreach (var pad in PadsAt(model)) yield return pad;
        foreach (var region in RegionsAt(model)) yield return region;
        foreach (var ground in GroundsAt(model)) yield return ground;
        foreach (var filled in OnActiveLevel<FilledRegion>().Reverse())
            if (Polygon2D.Contains(filled.Boundary, model)) yield return filled;

        // A linked model, by the lines it is cut in on this plan - under everything of this project.
        foreach (var link in LinksAt(model)) yield return link;

        // A picture worked over, last of all: picked where nothing else is.
        foreach (var picture in OnActiveLevel<ImageUnderlay>()) if (picture.Covers(model)) yield return picture;
    }

    /// <summary>Picks the wall whose body the point falls in, nearest first.</summary>
    private Wall? HitTestWall(Point2D model) => WallsAt(model).FirstOrDefault();

    /// <summary>How far in front of a wall a fitting fixed to one may be put down and still go on it, mm.</summary>
    public const double NearWallReach = 400;

    /// <summary>The wall on this storey whose face is nearest a point, no further from it than this, mm - straight or curved.</summary>
    private Wall? WallFaceNear(Point2D point, double reach)
    {
        if (Document is null) return null;
        Wall? best = null;
        foreach (var wall in OnActiveLevel<Wall>())
        {
            if (Document.GetWallType(wall) is not { } type) continue;
            var (along, left) = wall.LocationCurve.Locate(point);
            if (along < 0 || along > wall.Length) continue;
            var distance = Math.Abs(left - wall.LeftOf(type.Structure, 0)) - type.Width / 2;
            if (distance > reach) continue;
            reach = distance;
            best = wall;
        }

        return best;
    }

    /// <summary>Every wall whose body the point falls in, nearest first.</summary>
    private IEnumerable<Wall> WallsAt(Point2D model)
    {
        if (Document is null) return Array.Empty<Wall>();
        RefreshViewFilter();

        var found = new List<(Wall Wall, double Distance)>();

        foreach (var wall in OnActiveLevel<Wall>())
        {
            var type = Document.GetWallType(wall);
            if (type is null) continue;

            // Distance from the body centreline, which follows the arc of a curved wall.
            var (along, across) = wall.Locate(type.Structure, model);
            var distance = along >= 0 && along <= wall.Length
                ? Math.Abs(across)
                : Math.Min(model.DistanceTo(wall.PointAt(type.Structure, 0, 0)),
                           model.DistanceTo(wall.PointAt(type.Structure, wall.Length, 0)));
            var tolerance = type.Width / 2 + 4 / PixelsPerMm;

            if (distance <= tolerance) found.Add((wall, distance));
        }

        return found.OrderBy(f => f.Distance).Select(f => f.Wall).ToList();
    }

    private static double DistanceToSegment(Point2D p, Point2D a, Point2D b)
    {
        var ab = b - a;
        var lengthSquared = ab.Dot(ab);
        if (lengthSquared <= 0) return p.DistanceTo(a);

        var t = Math.Clamp((p - a).Dot(ab) / lengthSquared, 0, 1);
        return p.DistanceTo(a + ab * t);
    }

    // ---- rendering -------------------------------------------------------------

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (ActualWidth <= 0 || ActualHeight <= 0) return;

        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        DrawGrid(dc);

        if (Document is null) return;

        // One cache for the whole drawing - the model, and after it the clearances, whose walls', doors' and floors' rules would otherwise
        // each walk a big building's storeys again (round 122).
        using var kept = KeepingModel(Document);

        // The storey below first, so the drawing sits on top of what it is set out against. The
        // drawing itself comes from the shared renderer, so the plan on screen and the plan
        // inside a viewport on a sheet are the same drawing produced by the same code - kept
        // between repaints, where nothing it shows has changed.
        // A callout is its part of the plan only: the rest is cropped away.
        // A plan cropped likewise, to its crop box.
        var cropped = CropRegion is { } crop;
        if (cropped) dc.PushClip(new RectangleGeometry(ScreenRect(CropRegion!.Value)));
        DrawDaylight(dc);
        DrawSight(dc);
        DrawModel(dc);
        DrawAnalytical(dc);
        DrawClearances(dc);
        if (cropped) dc.Pop();
        DrawCrop(dc);
        DrawPlanCrop(dc);
        DrawScopeBoxes(dc);

        // Editing affordances go on top, and only here. Grips, snap rings and half-finished
        // walls belong to the editor rather than to the drawing, so none of them may ever
        // reach a sheet - which is exactly why the renderer does not know about them.
        DrawRoofSketch(dc);
        DrawRoofShape(dc);
        DrawExtrusionPreview(dc);
        DrawDormerPreview(dc);
        DrawRoofEdgePick(dc);
        DrawRoofWindowPreview(dc);
        DrawShaftPreview(dc);
        DrawCameras(dc);
        DrawCalloutPreview(dc);
        DrawScopeBoxPreview(dc);
        DrawFaceOpeningPreview(dc);
        DrawSlabEdgePick(dc);
        DrawMasses(dc);
        DrawDownpipePreview(dc);
        DrawRoofDrainPreview(dc);
        DrawChimneyPreview(dc);
        DrawStairPreview(dc);
        DrawRampPreview(dc);
        DrawRailingPreview(dc);
        DrawBeamPreview(dc);
        DrawBracePreview(dc);
        DrawTrussPreview(dc);
        DrawLineLoadPreview(dc);
        DrawRoomSeparatorPreview(dc);
        DrawCavityBarrierPreview(dc);
        DrawDetailLinePreview(dc);
        DrawAreaBoundaryPreview(dc);
        DrawRepeatingPreview(dc);
        DrawSystems(dc);
        DrawPipePreview(dc);
        DrawDuctPreview(dc);
        DrawCableTrayPreview(dc);
        DrawGroundPreview(dc);
        DrawOutlinePreview(dc);
        DrawElevationMarkers(dc);
        DrawInteriorMarkers(dc);
        DrawGroundLegend(dc);
        DrawArcToolPreview(dc);
        DrawShapedWallPreview(dc);
        DrawRotatePreview(dc);
        DrawScalePreview(dc);
        DrawOffsetPreview(dc);
        DrawAlignLine(dc);
        DrawRadialArrayPreview(dc);
        DrawPins(dc);
        DrawTrimSubject(dc);
        DrawHover(dc);
        DrawJunctions(dc);
        DrawSelectedOpenings(dc);
        DrawOpeningPreview(dc);
        DrawPickNewHostPreview(dc);
        DrawPastePreview(dc);
        DrawGroups(dc);
        DrawOpeningFlipControls(dc);
        DrawGrips(dc);
        DrawPendingWall(dc);
        DrawTemporaryDimension(dc);
        DrawPendingDimension(dc);
        DrawPendingDimensionTools(dc);
        DrawPendingRevisionTools(dc);
        DrawSnapMarker(dc);
        DrawBand(dc);
    }

    /// <summary>The selection box being dragged out.</summary>
    private void DrawBand(DrawingContext dc)
    {
        if (_bandStart is not { } start) return;

        var a = ModelToScreen(start);
        var b = ModelToScreen(_bandEnd);

        dc.DrawRectangle(_bandFill, _previewPen, new Rect(a, b));
    }

    /// <summary>Points the shared renderer at this canvas and its current view state.</summary>
    private void PrepareRenderer()
    {
        RefreshViewFilter();

        // A roof, floor or ceiling whose outline is open for editing is not drawn: its sketch stands in for it.
        var editing = SketchedElement;
        _renderer.Filter = editing is null ? _shows : element => !ReferenceEquals(element, editing) && _shows(element);
        Func<Core.Elements.Element, ElementStyle> styled = Document is null ? _ => default : Document.ViewSettings.StyleFor(Document, CurrentView);
        _renderer.Style = Comparison is { } comparing ? element => styled(element).Then(comparing.StyleOf(element)) : styled;
        _renderer.Comparison = Comparison;
        _renderer.Discipline = ActiveCallout is null ? ActiveDiscipline : Core.Mep.Discipline.Architectural;
        _renderer.Document = Document;
        _renderer.DetailLevel = EffectiveDetailLevel;
        _renderer.View = CurrentView;
        _renderer.SetSelection(_selection);
        _renderer.ActiveLevelId = ActiveLevelId;
        _renderer.GroundColouring = GroundColouring;
        _renderer.PixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // The editor's surface is treated as a page at 1:1, which is what makes a grid bubble
        // on screen the size it will print.
        _renderer.PixelsPerPaperMm = PlanRenderer.ScreenPixelsPerPaperMm;
        _renderer.SetTransform(ModelToScreen, PixelsPerMm);
    }

    /// <summary>
    /// Draws the storey below, faintly, under the one being edited.
    ///
    /// This is what a plan is set out against: a wall on the first floor usually wants to
    /// land on one below it, and without the underlay that has to be done from memory or by
    /// switching back and forth. It is construction only, and never hit-testable - it is
    /// something to look at, not something to edit from up here.
    /// </summary>
    private void DrawUnderlay(DrawingContext dc)
    {
        if (!ShowUnderlay || Document is null) return;
        if (Levels.Below(Document, ActiveLevelId) is not { } below) return;

        _underlayRenderer.Document = Document;
        _underlayRenderer.DetailLevel = EffectiveDetailLevel;
        _underlayRenderer.View = CurrentView;
        _underlayRenderer.SetSelection(null);
        _underlayRenderer.ActiveLevelId = below.Id;
        _underlayRenderer.Filter = Document.ViewSettings.FilterFor(Document, ViewReference.FloorPlan(below.Id));
        _underlayRenderer.Style = Document.ViewSettings.StyleFor(Document, ViewReference.FloorPlan(below.Id));
        _underlayRenderer.PixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        _underlayRenderer.PixelsPerPaperMm = PlanRenderer.ScreenPixelsPerPaperMm;
        _underlayRenderer.SetTransform(ModelToScreen, PixelsPerMm);

        _underlayRenderer.DrawContent(dc, underlay: true);
    }

    private void DrawGrid(DrawingContext dc)
    {
        var topLeft = ScreenToModel(new Point(0, 0));
        var bottomRight = ScreenToModel(new Point(ActualWidth, ActualHeight));

        // Step up through 100 mm -> 1 m -> 10 m so the grid never turns into mush.
        var step = GridStepMm;
        while (step * PixelsPerMm < MinGridPixelSpacing) step *= 10;
        const int majorEvery = 10;

        for (var x = Math.Floor(topLeft.X / step) * step; x <= bottomRight.X; x += step)
        {
            var isMajor = Math.Abs(Math.Round(x / step) % majorEvery) < 0.5;
            var pen = Math.Abs(x) < step / 2 ? _axisPen : isMajor ? _majorGridPen : _minorGridPen;
            var sx = Math.Round(ModelToScreen(new Point2D(x, 0)).X) + 0.5;
            dc.DrawLine(pen, new Point(sx, 0), new Point(sx, ActualHeight));
        }

        for (var y = Math.Floor(bottomRight.Y / step) * step; y <= topLeft.Y; y += step)
        {
            var isMajor = Math.Abs(Math.Round(y / step) % majorEvery) < 0.5;
            var pen = Math.Abs(y) < step / 2 ? _axisPen : isMajor ? _majorGridPen : _minorGridPen;
            var sy = Math.Round(ModelToScreen(new Point2D(0, y)).Y) + 0.5;
            dc.DrawLine(pen, new Point(0, sy), new Point(ActualWidth, sy));
        }
    }

    /// <summary>Square handles at each end and a ring at the middle for moving the wall.</summary>
    private void DrawGrips(DrawingContext dc)
    {
        DrawStairGrips(dc);
        DrawHandles(dc);

        // Corners between selected walls: round grips that pull the corner anywhere.
        if (!_isPanning)
            foreach (var corner in Corners())
                dc.DrawEllipse(_gripBrush, _gripPen, ModelToScreen(corner), 5, 5);

        if (SelectedWall is not { } wall || _isPanning) return;

        foreach (var point in new[] { wall.Start, wall.End })
        {
            var screen = ModelToScreen(point);
            dc.DrawRectangle(_gripBrush, _gripPen, new Rect(screen.X - 4.5, screen.Y - 4.5, 9, 9));
        }

        // The bend grip: a diamond halfway along, which curves the wall when dragged.
        var middle = ModelToScreen(BendGrip(wall));
        var diamond = new StreamGeometry();
        using (var ctx = diamond.Open())
        {
            ctx.BeginFigure(new Point(middle.X, middle.Y - 6), true, true);
            ctx.PolyLineTo(new[]
            {
                new Point(middle.X + 6, middle.Y), new Point(middle.X, middle.Y + 6), new Point(middle.X - 6, middle.Y)
            }, true, false);
        }

        diamond.Freeze();
        if (!wall.IsElliptical && !wall.IsSpline) dc.DrawGeometry(_gripBrush, _gripPen, diamond);

        // A spline wall's points: round grips that reshape the curve when dragged.
        if (IsWholeSpline(wall))
            foreach (var (_, point) in wall.LocationCurve.SplinePoints())
                dc.DrawEllipse(_gripBrush, _gripPen, ModelToScreen(point), 5, 5);

        // The padlocks at its corners with other walls.
        foreach (var (corner, at) in CornerLocks())
            DrawPadlock(dc, ModelToScreen(at), WallJointLock.IsLocked(Document!, wall.LevelId, corner));

        // The padlocks on faces shared with other walls.
        foreach (var (at, partner) in LockGrips())
            DrawPadlock(dc, ModelToScreen(at), WallLockPoint.AreLocked(wall, partner));

        if (Document?.GetWallType(wall) is { } type) DrawFlipArrows(dc, wall, type);
    }

    /// <summary>Highlights the wall the trim tool is waiting to trim.</summary>
    private void DrawTrimSubject(DrawingContext dc)
    {
        if (_trimSubject is null || Document is null) return;

        var type = Document.GetWallType(_trimSubject);
        if (type is null) return;

        var (start, end) = _trimSubject.GetBodyCentreline(type.Structure);
        dc.DrawLine(_targetPen, ModelToScreen(start), ModelToScreen(end));
    }

    /// <summary>
    /// The dimension being drawn, following the cursor with its measurement live.
    ///
    /// Seeing the number before committing is most of the value: a dimension is placed to
    /// find out what something measures as often as to report it.
    /// </summary>
    private void DrawPendingDimension(DrawingContext dc)
    {
        if (ActiveTool != PlanTool.Dimension || Document is null) return;

        // The wall line the cursor would measure to, lit along its length.
        var under = ReferenceAt(_cursorModel);
        if (under.WallLineSpan(Document) is { } span)
            dc.DrawLine(_selectedPen, ModelToScreen(span.From), ModelToScreen(span.To));

        if (_pendingDimension is null) return;
        if (_pendingDimension.WallLineSpan(Document) is { } first)
            dc.DrawLine(_selectedPen, ModelToScreen(first.From), ModelToScreen(first.To));
        if (_pendingDimensionEnd?.WallLineSpan(Document) is { } second)
            dc.DrawLine(_selectedPen, ModelToScreen(second.From), ModelToScreen(second.To));

        // Measured as it will be: square to a face or gridline, in the style it will have - and,
        // both ends picked, its line where the cursor is.
        var pending = new Dimension { Start = _pendingDimension, End = _pendingDimensionEnd ?? under };
        var (from, to) = pending.Ends(Document);
        var offset = _pendingDimensionEnd is null ? 600 : OffsetThrough(pending, _cursorModel);
        _renderer.DrawPendingDimension(dc, new[] { from, to }, offset, Document.FindType<DimensionType>(ActiveDimensionType()) ?? DimensionTypes.Defaults().First());

        // The end already fixed, so it is obvious which one is being dragged.
        if (from.DistanceTo(to) >= 1)
            dc.DrawEllipse(Brushes.Transparent, _selectedPen, ModelToScreen(from), 4, 4);
    }

    /// <summary>How far to the side of what it measures a dimension's line is drawn to pass through a point.</summary>
    private double OffsetThrough(Dimension dimension, Point2D through)
    {
        var (from, to) = dimension.Ends(Document!);
        return (through - from).Dot((to - from).NormalisedOrDefault(Vector2D.UnitX).PerpendicularLeft());
    }

    private void DrawPendingWall(DrawingContext dc)
    {
        // Placing by segment or room shows the walls a click would place where the cursor is.
        if (ActiveTool == PlanTool.Wall && _drawShape is WallShape.BySegment or WallShape.ByRoom)
        {
            if (Document?.PlanWallType(ActiveWallTypeId, NewWallHeight) is { } previewType)
                foreach (var wall in _placementPreview) DrawWallBody(dc, wall, previewType, _previewPen);
            return;
        }

        // A freehand stroke is shown as it is being drawn; the wall comes when it is let go.
        if (_stroke is { Count: > 1 } stroke)
        {
            DrawModelPolyline(dc, _previewPen, stroke);
            return;
        }

        if (_pendingWallStart is null || _drawShape is WallShape.TangentArc or WallShape.CentreEndsArc or WallShape.FilletArc
                or WallShape.Trapezoid or WallShape.PolygonOutline) return;

        var type = Document?.PlanWallType(ActiveWallTypeId, NewWallHeight);

        if (_drawShape == WallShape.Spline)
        {
            DrawPendingSpline(dc, type);
            return;
        }

        // A closed shape is shown whole, every wall of it, as it will be built.
        if (DrawsClosedShape)
        {
            dc.DrawEllipse(Brushes.Transparent, _selectedPen, ModelToScreen(_pendingWallStart.Value), 4, 4);

            var pieces = ShapeFrom(_pendingWallStart.Value, _cursorModel);
            foreach (var piece in pieces)
            {
                DrawModelPolyline(dc, _previewPen, piece.Curve.Points());
                if (type is null) continue;

                var shapeWall = new Wall
                {
                    Start = piece.Start, End = piece.End, Bulge = piece.Bulge, Ellipse = piece.Ellipse,
                    LocationLine = ActiveLocationLine, Flipped = DrawFlipped
                };
                DrawWallBody(dc, shapeWall, type, _previewPen);
            }

            if (type is not null && pieces.Count > 0)
            {
                var first = pieces[0];
                DrawFlipArrows(dc, new Wall
                {
                    Start = first.Start, End = first.End, Bulge = first.Bulge, Ellipse = first.Ellipse,
                    LocationLine = ActiveLocationLine, Flipped = DrawFlipped
                }, type);
            }

            return;
        }

        // An arc or half ellipse waiting for its third point bends through the cursor as it moves.
        if (_pendingArcEnd is { } arcEnd)
        {
            var curve = ThreePointCurve(_pendingWallStart.Value, arcEnd, _cursorModel) ?? WallCurve.Of(_pendingWallStart.Value, arcEnd, 0);

            dc.DrawEllipse(Brushes.Transparent, _selectedPen, ModelToScreen(_pendingWallStart.Value), 4, 4);
            dc.DrawEllipse(Brushes.Transparent, _selectedPen, ModelToScreen(arcEnd), 4, 4);
            DrawModelPolyline(dc, _previewPen, curve.Points());

            if (type is null) return;

            var arc = ThreePointWall(curve);

            DrawWallBody(dc, arc, type, _previewPen);
            DrawFlipArrows(dc, arc, type);
            return;
        }

        var start = ModelToScreen(_pendingWallStart.Value);
        var end = ModelToScreen(_cursorModel);
        dc.DrawLine(_previewPen, start, end);
        dc.DrawEllipse(Brushes.Transparent, _selectedPen, start, 4, 4);
        dc.DrawEllipse(Brushes.Transparent, _selectedPen, end, 4, 4);

        // The wall itself, where it will actually be built: off the clicks by the offset, off
        // the location line by the assembly, and with its exterior on the side it will have.
        // An arc's second click shows only the chord: its shape comes with the third.
        if (type is null || DrawArcs) return;
        if (_pendingWallStart.Value.DistanceTo(_cursorModel) < SnapStepMm) return;

        var (lineStart, lineEnd) = WallDrawing.OffsetSegment(
            _pendingWallStart.Value, _cursorModel, DrawOffset, DrawFlipped);

        var probe = new Wall
        {
            Start = lineStart,
            End = lineEnd,
            LocationLine = ActiveLocationLine,
            Flipped = DrawFlipped
        };

        DrawWallBody(dc, probe, type, _previewPen);
        DrawFlipArrows(dc, probe, type);
    }

    private void DrawModelPolyline(DrawingContext dc, Pen pen, IReadOnlyList<Point2D> points)
    {
        if (points.Count < 2) return;

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(ModelToScreen(points[0]), false, false);
            ctx.PolyLineTo(points.Skip(1).Select(ModelToScreen).ToArray(), true, false);
        }

        geometry.Freeze();
        dc.DrawGeometry(null, pen, geometry);
    }

    /// <summary>The outline of a wall's body, square-ended, following the arc of a curved one.</summary>
    private void DrawWallBody(DrawingContext dc, Wall wall, WallType type, Pen pen)
    {
        var structure = type.Structure;
        var half = type.Width / 2;
        var curve = wall.LocationCurve;

        var stations = new List<double> { 0 };
        stations.AddRange(curve.Between(0, curve.Length));
        stations.Add(curve.Length);

        var corners = stations.Select(along => wall.PointAt(structure, along, half))
            .Concat(stations.AsEnumerable().Reverse().Select(along => wall.PointAt(structure, along, -half)))
            .Select(ModelToScreen)
            .ToArray();

        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(corners[0], false, true);
            context.PolyLineTo(corners.Skip(1).ToArray(), true, false);
        }

        geometry.Freeze();
        dc.DrawGeometry(null, pen, geometry);
    }

    /// <summary>
    /// Where the flip control sits: just outside the exterior face, halfway along. It is on
    /// the exterior side by definition, so it doubles as the marker of which side that is.
    /// </summary>
    private Point FlipControlPosition(Wall wall, WallType type)
    {
        var structure = type.Structure;
        var halfway = wall.Length / 2;

        var middle = ModelToScreen(wall.PointAt(structure, halfway, 0));
        var face = ModelToScreen(wall.PointAt(structure, halfway, type.Width / 2));

        var outward = face - middle;
        if (outward.Length < 1e-6)
        {
            var normal = ModelToScreen(wall.PointAt(structure, halfway, 1)) - middle;
            outward = normal.Length < 1e-6 ? new Vector(0, -1) : normal / normal.Length;
        }
        else
        {
            outward /= outward.Length;
        }

        return face + outward * FlipControlGap;
    }

    private const double FlipControlGap = 16;
    private const double FlipControlRadius = 10;

    /// <summary>Two arrowheads pointing across the wall: the control that swaps its sides.</summary>
    private void DrawFlipArrows(DrawingContext dc, Wall wall, WallType type)
    {
        var centre = FlipControlPosition(wall, type);

        // Along the wall where the arrows are, which on a curved wall is its tangent there.
        var halfway = wall.Length / 2;
        var along = ModelToScreen(wall.PointAt(type.Structure, halfway + 1, 0)) -
                    ModelToScreen(wall.PointAt(type.Structure, halfway - 1, 0));
        along = along.Length < 1e-6 ? new Vector(1, 0) : along / along.Length;
        var across = new Vector(-along.Y, along.X);

        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            foreach (var sign in new[] { 1.0, -1.0 })
            {
                var tip = centre + across * (7 * sign);
                var baseMid = centre + across * (1.5 * sign);

                context.BeginFigure(tip, true, true);
                context.LineTo(baseMid + along * 4.5, true, false);
                context.LineTo(baseMid - along * 4.5, true, false);
            }
        }

        geometry.Freeze();
        dc.DrawGeometry(_selectedPen.Brush, null, geometry);
    }

    /// <summary>Whether a click lands on the selected wall's flip control.</summary>
    private bool IsOnFlipControl(Wall wall, Point screen) =>
        Document?.GetWallType(wall) is { } type &&
        (FlipControlPosition(wall, type) - screen).Length <= FlipControlRadius;

    /// <summary>A ring showing that the cursor has locked onto an existing wall end.</summary>
    private void DrawSnapMarker(DrawingContext dc)
    {
        if (!_cursorIsSnapped) return;
        dc.DrawEllipse(Brushes.Transparent, _snapPen, ModelToScreen(_cursorModel), 7, 7);
    }


    // ---- helpers ---------------------------------------------------------------

    private void RaiseViewChanged()
    {
        ViewChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    private static double Clamp(double pixelsPerMm) =>
        Math.Clamp(pixelsPerMm, MinPixelsPerMm, MaxPixelsPerMm);

    private static Pen MakePen(Color color, double thickness) =>
        Freeze(new Pen(Freeze(new SolidColorBrush(color)), thickness));

    private static Pen MakeDashedPen(Color color, double thickness, double dash, double gap) =>
        Freeze(new Pen(Freeze(new SolidColorBrush(color)), thickness)
        {
            DashStyle = new DashStyle(new[] { dash, gap }, 0)
        });

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
