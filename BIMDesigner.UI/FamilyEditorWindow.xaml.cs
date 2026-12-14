using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BIMDesigner.Core;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using Microsoft.Win32;
using PartFinish = BIMDesigner.Core.Views.ComponentModel.PartFinish;

namespace BIMDesigner.UI;

/// <summary>
/// A small family editor: a family of your own drawn from simple solids - boxes, cylinders,
/// discs, spheres, cones, wedges - and from sketches of your own, an outline drawn out or a
/// section swept along a path, each placed and sized in millimetres in the family's own frame
/// and finished in its colour or a fixed finish; voids cut out of the solids they run into; or
/// loaded from a 3D model, an OBJ or STL file, stood up and turned round as it needs. Its box is
/// its size: what it takes in plan, what it backs onto a wall with - and what it stretches with
/// when a type of it is made bigger. Its parameters - a seat height, whether it has a back - are
/// each type's own, and drive its solids' places, sizes and whether they are shown by formulas.
///
/// The preview is the 3D view itself, showing the family alone, one piece to each solid, so a
/// solid is picked by clicking it. Nothing changes in the project until OK, and then as one step.
/// </summary>
public partial class FamilyEditorWindow : System.Windows.Window
{
    private readonly BimDocument _document;
    private readonly ComponentType? _editing;
    private readonly FamilyDefinition _family;
    private readonly BimDocument _preview = new();
    private readonly Dictionary<Guid, int> _solidOf = new();
    private readonly bool _loadAtStart;
    private bool _loading;
    private string _note = string.Empty;

    /// <summary>The family as edited: given to the type, or made a new one, by whoever opened this.</summary>
    public FamilyDefinition Family => _family;

    /// <param name="type">The family to edit, or none for a new one.</param>
    /// <param name="loadModel">Whether to ask for a 3D model to load as soon as it opens.</param>
    public FamilyEditorWindow(BimDocument document, ComponentType? type, bool loadModel = false)
    {
        InitializeComponent();
        ScreenFit.Apply(this);

        _document = document;
        _editing = type;
        _loadAtStart = loadModel;

        if (type is null)
        {
            _family = new FamilyDefinition
            {
                Name = TypeNames.Unique(document, loadModel ? "Model" : "My Family"),
                Kind = BuiltInCategory.Furniture,
                Width = 600, Depth = 600, Height = 600,
                Solids = loadModel ? new List<ComponentSolid>() : new List<ComponentSolid>
                {
                    new() { Name = "Box 1", From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1 }
                }
            };
            Title = "Family Editor - New Family";
        }
        else
        {
            _family = FamilyDefinition.Of(type);
            Title = $"Family Editor - {type.Name}";

            // One the program draws starts as the solids it is drawn with.
            if (type.Form != ComponentForm.Custom)
            {
                _family.Form = ComponentForm.Custom;
                _family.Solids = Families.SolidsOf(type);
                Note.Text = $"{type.Name} is drawn by the program as {EnumText.Humanise(type.Form).ToLowerInvariant()}. Here it is the {_family.Solids.Count} solids it is drawn with; " +
                            "on OK it is drawn with these instead - they stretch with its size, but no longer re-plan themselves as it changes.";
            }
        }

        _loading = true;
        CategoryPicker.ItemsSource = ComponentCategories.All.Select(category => EnumText.Humanise(category)).ToList();
        PlacementPicker.ItemsSource = EnumText.Choices<ComponentPlacement>();
        ShapePicker.ItemsSource = Enum.GetValues<SolidShape>().Select(shape => EnumText.Humanise(shape)).ToList();
        SketchPlanePicker.ItemsSource = new[] { "Above", "Front", "Side" };
        VoidCutsPicker.ItemsSource = new[] { "Cuts everything it meets", "Cuts its own solids only", "Cuts what it is fixed to only" };
        ParameterKindPicker.ItemsSource = new[] { "A length", "A number", "Yes or no" };
        FinishPicker.ItemsSource = Enum.GetValues<PartFinish>().Select(FinishName).ToList();
        UnitsPicker.ItemsSource = Enum.GetValues<ModelUnits>().Select(units => EnumText.Humanise(units)).ToList();
        UnitsPicker.SelectedIndex = 0;
        _loading = false;

        Preview.ElementClicked += (_, hit) =>
        {
            if (hit is { } clicked && _solidOf.TryGetValue(clicked.Id, out var index)) SolidList.SelectedIndex = index;
        };

        _note = Note.Text;
        ShowFamily();
        RefreshParameters(_family.Parameters.Count > 0 ? 0 : -1);
        RefreshSolids(_family.Solids.Count > 0 ? 0 : -1);

        Loaded += (_, _) =>
        {
            Look("3D");
            if (_loadAtStart) OnLoadModel(this, new RoutedEventArgs());
        };
    }

    private static string FinishName(PartFinish finish) => finish == PartFinish.Body ? "Its own colour or material" : ComponentModel.Look(finish).Name;

    // ---- the family ---------------------------------------------------------------

    private void ShowFamily()
    {
        _loading = true;
        NameBox.Text = _family.Name;
        CategoryPicker.SelectedItem = EnumText.Humanise(_family.Kind);
        PlacementPicker.SelectedItem = EnumText.Humanise(_family.Placement);
        AgainstWallBox.IsChecked = _family.AgainstWall;
        WidthBox.Text = Length(_family.Width);
        DepthBox.Text = Length(_family.Depth);
        HeightBox.Text = Length(_family.Height);
        foreach (var (name, number, formula) in SizeBoxes)
        {
            formula.Text = _family.SizeFormulas.TryGetValue(name, out var said) ? said : string.Empty;

            // One worked out is shown, not typed.
            number.IsReadOnly = formula.Text.Trim().Length > 0;
            number.Foreground = number.IsReadOnly ? (Brush)FindResource("Text.Muted") : (Brush)FindResource("Text");
            number.ToolTip = number.IsReadOnly ? $"Worked out from {formula.Text.Trim()}" : null;
        }
        _loading = false;

        ModelText.Text = _family.Mesh is { } mesh
            ? $"{mesh.Source}: {mesh.TriangleCount:N0} triangles."
            : "None loaded. An OBJ or STL file's shape can be loaded, as well as or instead of solids.";
        StandUpButton.IsEnabled = TurnButton.IsEnabled = RemoveModelButton.IsEnabled = _family.Mesh is not null;
    }

    /// <summary>
    /// The name as it is typed, kept with the family: what it is shown with afresh - as its size or
    /// a parameter changes - then shows it, not the name it had.
    /// </summary>
    private void OnNameTyped(object sender, TextChangedEventArgs e)
    {
        if (!_loading && NameBox.Text.Trim() is { Length: > 0 } name) _family.Name = name;
    }

    private void OnFamilyChoiceChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;

        if (CategoryPicker.SelectedItem is string category && EnumText.TryParse<BuiltInCategory>(category, out var kind)) _family.Kind = kind;
        if (PlacementPicker.SelectedItem is string placement && EnumText.TryParse<ComponentPlacement>(placement, out var how)) _family.Placement = how;
        _family.AgainstWall = AgainstWallBox.IsChecked == true;
    }

    /// <summary>Its Width, Depth and Height: the boxes each is typed in, and the formula it may be worked out from instead.</summary>
    private IEnumerable<(string Name, TextBox Number, TextBox Formula)> SizeBoxes => new[]
    {
        ("Width", WidthBox, WidthFormulaBox), ("Depth", DepthBox, DepthFormulaBox), ("Height", HeightBox, HeightFormulaBox)
    };

    /// <summary>Its box made another size: what it is drawn with stretches to it.</summary>
    private void OnSizeCommitted(object sender, RoutedEventArgs e)
    {
        if (_loading) return;

        var was = (_family.Width, _family.Depth, _family.Height);
        if (!WidthBox.IsReadOnly && ParseLength(WidthBox.Text) is { } width and > 0) _family.Width = width;
        if (!DepthBox.IsReadOnly && ParseLength(DepthBox.Text) is { } depth and > 0) _family.Depth = depth;
        if (!HeightBox.IsReadOnly && ParseLength(HeightBox.Text) is { } height and > 0) _family.Height = height;
        Resized(was);
    }

    /// <summary>A formula typed for its Width, Depth or Height - or taken away, leaving the size as it is to be typed.</summary>
    private void OnSizeFormulaCommitted(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not TextBox { Tag: string name } box) return;

        var said = box.Text.Trim();
        var was = (_family.Width, _family.Depth, _family.Height);
        if (said.Length == 0) _family.SizeFormulas.Remove(name);
        else _family.SizeFormulas[name] = said;
        Resized(was);
    }

    /// <summary>
    /// Its size worked out again from its formulas - what one changed, or a parameter, comes to -
    /// and what it is drawn with stretched to it.
    /// </summary>
    private void Resized((double, double, double) was)
    {
        _family.SettleSize();
        ShowFamily();
        RefreshParameters(ParameterList.SelectedIndex);
        ShowSolid();
        RefreshPreview();

        // Made another size, it is seen whole again rather than running out of the preview.
        if (was != (_family.Width, _family.Depth, _family.Height)) Preview.ZoomToFit();
    }

    private void OnFitSize(object sender, RoutedEventArgs e)
    {
        Families.FitSize(_family);
        ShowFamily();
        ShowSolid();
        RefreshPreview();
        Preview.ZoomToFit();
    }

    // ---- the solids ---------------------------------------------------------------

    private ComponentSolid? Picked => SolidList.SelectedIndex is var index and >= 0 && index < _family.Solids.Count ? _family.Solids[index] : null;

    private void RefreshSolids(int select)
    {
        _loading = true;
        SolidList.ItemsSource = _family.Solids.Select(solid => $"{solid.Name}  ·  {EnumText.Humanise(solid.Shape)}{(solid.IsVoid ? solid.Cuts switch { VoidCuts.OwnSolids => "  ·  void of its own", VoidCuts.FixedTo => "  ·  void in what it is fixed to", _ => "  ·  void" } : string.Empty)}" +
            (solid.Shape == SolidShape.Extrusion && solid.Holes.Count > 0 ? $"  ·  {solid.Holes.Count} hole{(solid.Holes.Count == 1 ? string.Empty : "s")}" : string.Empty)).ToList();
        SolidList.SelectedIndex = Math.Min(select, _family.Solids.Count - 1);
        _loading = false;
        ShowSolid();
        RefreshPreview();
    }

    private void OnSolidPicked(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        ShowSolid();
        SelectInPreview();
    }

    /// <summary>The family's parameters worked out, with its Width, Depth and Height.</summary>
    private IReadOnlyDictionary<string, double> Values => FamilyParameters.Evaluate(_family.Parameters, _family.Width, _family.Depth, _family.Height, _family.SizeFormulas).Values;

    /// <summary>The boxes a solid's place and size are typed in, and the formulas beside them, by what they drive.</summary>
    private IEnumerable<(string Driven, TextBox Number, TextBox Formula)> DrivenBoxes => new[]
    {
        ("Across", AcrossBox, AcrossFormula), ("Forward", ForwardBox, ForwardFormula), ("Bottom", BottomBox, BottomFormula),
        ("Width", SolidWidthBox, WidthFormula), ("Depth", SolidDepthBox, DepthFormula), ("Height", SolidHeightBox, HeightFormula)
    };

    private void ShowSolid()
    {
        var solid = Picked;
        SolidPanel.IsEnabled = DuplicateSolidButton.IsEnabled = DeleteSolidButton.IsEnabled = solid is not null;
        if (solid is null)
        {
            _loading = true;
            foreach (var box in new[] { SolidNameBox, ShownFormula }.Concat(DrivenBoxes.SelectMany(row => new[] { row.Number, row.Formula }))) box.Text = string.Empty;
            ShapePicker.SelectedItem = FinishPicker.SelectedItem = SketchPlanePicker.SelectedItem = null;
            VoidBox.IsChecked = false;
            VoidCutsPicker.SelectedIndex = -1;
            _loading = false;
            return;
        }

        var part = solid.Part(_family.Width, _family.Depth, _family.Height, Values);
        _loading = true;
        SolidNameBox.Text = solid.Name;
        ShapePicker.SelectedItem = EnumText.Humanise(solid.Shape);
        FinishPicker.SelectedItem = FinishName(solid.Finish);
        VoidBox.IsChecked = solid.IsVoid;
        VoidCutsPicker.SelectedIndex = (int)solid.Cuts;
        VoidCutsPicker.IsEnabled = solid.IsVoid;
        SketchPlanePicker.SelectedIndex = (int)solid.Plane;
        SketchPlanePicker.IsEnabled = SketchButton.IsEnabled = solid.IsSketched;
        AcrossBox.Text = Length((part.From + part.To) / 2);
        ForwardBox.Text = Length((part.Back + part.Front) / 2);
        BottomBox.Text = Length(part.Bottom);
        SolidWidthBox.Text = Length(part.To - part.From);
        SolidDepthBox.Text = Length(part.Front - part.Back);
        SolidHeightBox.Text = Length(part.Top - part.Bottom);

        // A dimension a formula drives shows what it works out at, and is not typed over.
        foreach (var (driven, number, formula) in DrivenBoxes)
        {
            formula.Text = solid.FormulaOf(driven);
            number.IsReadOnly = formula.Text.Trim().Length > 0;
            number.ToolTip = number.IsReadOnly ? $"Worked out by its formula: {formula.Text}" : null;
        }

        ShownFormula.Text = solid.FormulaOf("Shown");
        _loading = false;
    }

    private void OnSolidChoiceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || Picked is not { } solid) return;

        if (ShapePicker.SelectedItem is string shape && EnumText.TryParse<SolidShape>(shape, out var picked) && picked != solid.Shape)
        {
            // Made an extrusion or a sweep from something else, it starts from a sketch of its own.
            var was = solid.Shape;
            solid.Shape = picked;
            if (picked is SolidShape.Extrusion or SolidShape.Sweep && was != picked) StartSketch(solid);
        }

        if (FinishPicker.SelectedIndex >= 0) solid.Finish = Enum.GetValues<PartFinish>()[FinishPicker.SelectedIndex];
        RefreshSolids(SolidList.SelectedIndex);
    }

    /// <summary>A solid's name, place or size typed in: where it is, in millimetres, made fractions of the family's box.</summary>
    private void OnSolidCommitted(object sender, RoutedEventArgs e)
    {
        if (_loading || Picked is not { } solid) return;

        var part = solid.Part(_family.Width, _family.Depth, _family.Height, Values);
        var across = ParseLength(AcrossBox.Text) ?? (part.From + part.To) / 2;
        var forward = ParseLength(ForwardBox.Text) ?? (part.Back + part.Front) / 2;
        var bottom = ParseLength(BottomBox.Text) ?? part.Bottom;
        var width = ParseLength(SolidWidthBox.Text) is { } w and > 0 ? w : part.To - part.From;
        var depth = ParseLength(SolidDepthBox.Text) is { } d and > 0 ? d : part.Front - part.Back;
        var height = ParseLength(SolidHeightBox.Text) is { } h and > 0 ? h : part.Top - part.Bottom;

        solid.Name = string.IsNullOrWhiteSpace(SolidNameBox.Text) ? solid.Name : SolidNameBox.Text.Trim();
        foreach (var (driven, _, formula) in DrivenBoxes.Append(("Shown", ShownFormula, ShownFormula)))
        {
            if (formula.Text.Trim() is { Length: > 0 } typed) solid.Formulas[driven] = typed;
            else solid.Formulas.Remove(driven);
        }

        solid.From = (across - width / 2) / _family.Width;
        solid.To = (across + width / 2) / _family.Width;
        solid.Back = (forward - depth / 2) / _family.Depth;
        solid.Front = (forward + depth / 2) / _family.Depth;
        solid.Bottom = bottom / _family.Height;
        solid.Top = (bottom + height) / _family.Height;

        RefreshSolids(SolidList.SelectedIndex);
    }

    private void OnAddSolid(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag } || !Enum.TryParse<SolidShape>(tag, out var shape)) return;

        var count = _family.Solids.Count(solid => solid.Shape == shape) + 1;
        var added = new ComponentSolid { Name = $"{EnumText.Humanise(shape)} {count}", Shape = shape };
        if (added.IsSketched) StartSketch(added);
        _family.Solids.Add(added);
        RefreshSolids(_family.Solids.Count - 1);
    }

    /// <summary>
    /// A sketch to start from: for an extrusion, an L filling its box seen from above; for a
    /// sweep, a round rail 30 across along three sides of its box seen from above - a handle.
    /// </summary>
    public static void StartSketch(ComponentSolid solid)
    {
        solid.Plane = SketchPlane.Top;
        solid.ClosedPath = false;
        if (solid.Shape == SolidShape.Sweep)
        {
            solid.Profile = Enumerable.Range(0, 12).Select(i => 2 * Math.PI * i / 12).Select(angle => new Point2D(15 * Math.Cos(angle), 15 * Math.Sin(angle))).ToList();
            solid.Path = new List<Point2D> { new(0, 0), new(0, 1), new(1, 1), new(1, 0) };
        }
        else
        {
            solid.Profile = new List<Point2D> { new(0, 0), new(1, 0), new(1, 0.4), new(0.4, 0.4), new(0.4, 1), new(0, 1) };
            solid.Path = new List<Point2D>();
        }
    }

    private void OnVoidChanged(object sender, RoutedEventArgs e)
    {
        if (_loading || Picked is not { } solid) return;
        solid.IsVoid = VoidBox.IsChecked == true;
        if (VoidCutsPicker.SelectedIndex >= 0) solid.Cuts = (VoidCuts)VoidCutsPicker.SelectedIndex;
        RefreshSolids(SolidList.SelectedIndex);
    }

    private void OnSketchPlaneChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || Picked is not { } solid || SketchPlanePicker.SelectedIndex < 0) return;
        solid.Plane = (SketchPlane)SketchPlanePicker.SelectedIndex;
        RefreshSolids(SolidList.SelectedIndex);
    }

    /// <summary>The picked solid's sketch drawn in its own window; what comes back, its box made what was drawn.</summary>
    private void OnEditSketch(object sender, RoutedEventArgs e)
    {
        if (Picked is not { IsSketched: true } solid) return;
        OnSolidCommitted(this, e);

        var sketch = new FamilySketchWindow(solid, solid.Part(_family.Width, _family.Depth, _family.Height, Values), _family.Width, _family.Depth, _family.Height) { Owner = this };
        if (sketch.ShowDialog() != true) return;
        TakeSketch(solid, sketch.Solid);
    }

    /// <summary>A solid given a sketch and the box it was drawn in.</summary>
    private void TakeSketch(ComponentSolid solid, ComponentSolid drawn)
    {
        (solid.Plane, solid.Profile, solid.Path, solid.ClosedPath) = (drawn.Plane, drawn.Profile.ToList(), drawn.Path.ToList(), drawn.ClosedPath);
        (solid.ProfileBulges, solid.PathBulges, solid.Holes) = (drawn.ProfileBulges.ToList(), drawn.PathBulges.ToList(), drawn.Holes.Select(hole => hole.Copy()).ToList());
        (solid.From, solid.To, solid.Back, solid.Front, solid.Bottom, solid.Top) = (drawn.From, drawn.To, drawn.Back, drawn.Front, drawn.Bottom, drawn.Top);
        RefreshSolids(SolidList.SelectedIndex);
    }

    private void OnDuplicateSolid(object sender, RoutedEventArgs e)
    {
        if (Picked is not { } solid) return;

        // Beside the one copied, so both can be seen.
        var copy = solid.Copy();
        var width = copy.To - copy.From;
        copy.From += width;
        copy.To += width;
        copy.Name = $"{solid.Name} copy";
        _family.Solids.Insert(SolidList.SelectedIndex + 1, copy);
        RefreshSolids(SolidList.SelectedIndex + 1);
    }

    private void OnDeleteSolid(object sender, RoutedEventArgs e)
    {
        if (Picked is not { } solid) return;

        var index = SolidList.SelectedIndex;
        _family.Solids.Remove(solid);
        RefreshSolids(Math.Max(0, index - 1));
    }

    // ---- the 3D model -------------------------------------------------------------

    private void OnLoadModel(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Load a 3D Model", Filter = ModelFiles.Filter };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var (corners, triangles, yUp) = ModelFiles.Read(dialog.FileName);
            var units = Enum.GetValues<ModelUnits>()[Math.Max(0, UnitsPicker.SelectedIndex)];
            if (ComponentMeshes.From(corners, triangles, units, yUp, Path.GetFileName(dialog.FileName)) is not var (mesh, width, depth, height))
            {
                MessageBox.Show(this, "There is nothing in that file to make a family of.", "Load a 3D Model", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // A new family named for the model it is.
            if (_editing is null && _family.Solids.Count == 0 && _family.Mesh is null)
            {
                _family.Name = TypeNames.Unique(_document, Path.GetFileNameWithoutExtension(dialog.FileName));
                Title = $"Family Editor - {_family.Name}";
            }

            Remodel(mesh, width, depth, height);

            var thinned = triangles.Count / 3 > ComponentMeshes.Budget ? $" It had {triangles.Count / 3:N0} triangles, and was thinned to {mesh.TriangleCount:N0} to keep the model quick." : string.Empty;
            Note.Text = $"{Path.GetFileName(dialog.FileName)} loaded, {Length(width)} x {Length(depth)} x {Length(height)} - if that is not its size, pick what it was drawn in and load it again. " +
                        $"If it is lying down, Stand Up; if it faces away, Turn Round.{thinned}";
        }
        catch (Exception failure) when (failure is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, failure.Message, "Load a 3D Model", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnStandUp(object sender, RoutedEventArgs e) => Turn(standUp: true);

    private void OnTurnRound(object sender, RoutedEventArgs e) => Turn(standUp: false);

    private void Turn(bool standUp)
    {
        if (_family.Mesh is not { } mesh) return;

        var (turned, width, depth, height) = ComponentMeshes.Turned(mesh, _family.Width, _family.Depth, _family.Height, standUp);
        Remodel(turned, width, depth, height);
    }

    private void OnRemoveModel(object sender, RoutedEventArgs e)
    {
        _family.Mesh = null;
        ShowFamily();
        RefreshPreview();
    }

    /// <summary>The family given a model, its box made the model's - its solids staying where they are.</summary>
    private void Remodel(ComponentMesh mesh, double width, double depth, double height)
    {
        foreach (var solid in _family.Solids)
        {
            var part = solid.Part(_family.Width, _family.Depth, _family.Height);
            (solid.From, solid.To) = (part.From / width, part.To / width);
            (solid.Back, solid.Front) = (part.Back / depth, part.Front / depth);
            (solid.Bottom, solid.Top) = (part.Bottom / height, part.Top / height);
        }

        (_family.Width, _family.Depth, _family.Height) = (width, depth, height);
        _family.Mesh = mesh;
        ShowFamily();
        ShowSolid();
        RefreshPreview();
        Preview.ZoomToFit();
    }

    // ---- the preview --------------------------------------------------------------

    /// <summary>The family alone in the preview: one piece to each solid, so each can be clicked on, and one for its model.</summary>
    private void RefreshPreview()
    {
        _preview.Elements.Clear();
        foreach (var type in _preview.ElementTypes.ToList()) _preview.RemoveType(type);
        _solidOf.Clear();

        if (_document.FindMaterial(_family.MaterialId) is { } material && _preview.FindMaterial(material.Id) is null) _preview.AddMaterial(material);

        ComponentType Piece(string name)
        {
            var type = new ComponentType(name, _family.Kind, ComponentForm.Custom, _family.Width, _family.Depth, _family.Height)
            {
                Colour = _family.Colour, MaterialId = _family.MaterialId
            };
            type.WithParameters(_family.Parameters);
            _preview.AddType(type);
            return type;
        }

        // Each solid with the voids cut out of it; each void as glass, to be seen and picked.
        var voids = _family.Solids.Where(solid => solid.IsVoid).ToList();
        for (var i = 0; i < _family.Solids.Count; i++)
        {
            var solid = _family.Solids[i];
            var type = Piece(solid.Name);
            if (solid.IsVoid)
            {
                var seen = solid.Copy();
                (seen.IsVoid, seen.Finish) = (false, PartFinish.Glass);
                type.Solids.Add(seen);
            }
            else
            {
                type.Solids.Add(solid);
                type.Solids.AddRange(voids);
            }

            var piece = new Component { TypeId = type.Id, TypeKind = type.Kind };
            _preview.Add(piece);
            _solidOf[piece.Id] = i;
        }

        if (_family.Mesh is { } mesh)
        {
            var type = Piece("Model");
            type.Mesh = mesh;
            _preview.Add(new Component { TypeId = type.Id, TypeKind = type.Kind });
        }

        Preview.Document = _preview;
        Preview.Rebuild();
        SelectInPreview();
        ShowProblems();
    }

    /// <summary>What cannot be worked out or drawn - a formula, a sketch - or, with nothing wrong, the note as it was.</summary>
    private IReadOnlyList<string> Problems()
    {
        var problems = FamilyShapes.Of(_family.Solids, _family.Parameters, _family.Width, _family.Depth, _family.Height, _family.SizeFormulas).Problems.ToList();
        var names = _family.Parameters.Select(parameter => parameter.Name);
        foreach (var (name, formula) in _family.SizeFormulas)
            if (FamilyParameters.Check(formula, names) is { } why) problems.Add($"Its {name.ToLowerInvariant()}: {why}");
        foreach (var solid in _family.Solids)
        foreach (var (driven, formula) in solid.Formulas)
            if (FamilyParameters.Check(formula, names) is { } why) problems.Add($"{solid.Name}'s {driven.ToLowerInvariant()}: {why}");
        return problems;
    }

    private void ShowProblems()
    {
        var problems = Problems();
        Note.Text = problems.Count == 0 ? _note : string.Join("  ", problems.Take(3)) + (problems.Count > 3 ? $"  And {problems.Count - 3} more." : string.Empty);
    }

    // ---- the parameters -----------------------------------------------------------

    private FamilyParameter? PickedParameter => ParameterList.SelectedIndex is var index and >= 0 && index < _family.Parameters.Count ? _family.Parameters[index] : null;

    private void RefreshParameters(int select)
    {
        var values = Values;
        _loading = true;
        ParameterList.ItemsSource = _family.Parameters.Select(parameter =>
        {
            var value = values.TryGetValue(parameter.Name.Trim(), out var worked) ? worked : parameter.Value;
            var shown = parameter.Kind switch
            {
                FamilyParameterKind.YesNo => value != 0 ? "yes" : "no",
                FamilyParameterKind.Length => $"{Length(value)} mm",
                _ => Length(value)
            };
            var said = parameter.IsWorkedOut ? $"{parameter.Name} = {parameter.Formula}  ({shown})" : $"{parameter.Name} = {shown}";
            return parameter.Instance ? $"{said}  ·  each component's own" : said;
        }).ToList();
        ParameterList.SelectedIndex = Math.Min(select, _family.Parameters.Count - 1);
        _loading = false;
        ShowParameter();
    }

    private void OnParameterPicked(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading) ShowParameter();
    }

    private void ShowParameter()
    {
        var parameter = PickedParameter;
        ParameterPanel.IsEnabled = RemoveParameterButton.IsEnabled = parameter is not null;
        _loading = true;
        ParameterNameBox.Text = parameter?.Name ?? string.Empty;
        ParameterKindPicker.SelectedIndex = parameter is null ? -1 : (int)parameter.Kind;
        ParameterValueBox.Text = parameter is null ? string.Empty
            : parameter.Kind == FamilyParameterKind.YesNo ? (parameter.Value != 0 ? "yes" : "no")
            : Length(parameter.Value);
        ParameterFormulaBox.Text = parameter?.Formula ?? string.Empty;
        ParameterInstanceBox.IsChecked = parameter?.Instance == true;
        _loading = false;
    }

    /// <summary>A parameter made each component's own, or each type's again.</summary>
    private void OnParameterInstanceChanged(object sender, RoutedEventArgs e)
    {
        if (_loading || PickedParameter is not { } parameter) return;
        parameter.Instance = ParameterInstanceBox.IsChecked == true;
        RefreshParameters(ParameterList.SelectedIndex);
        RefreshSolids(SolidList.SelectedIndex);
    }

    private void OnAddParameter(object sender, RoutedEventArgs e)
    {
        var number = 1;
        while (_family.Parameters.Any(parameter => string.Equals(parameter.Name, $"Parameter {number}", StringComparison.OrdinalIgnoreCase))) number++;
        _family.Parameters.Add(new FamilyParameter { Name = $"Parameter {number}", Kind = FamilyParameterKind.Length, Value = 0 });
        RefreshParameters(_family.Parameters.Count - 1);
        ParameterNameBox.Focus();
        ParameterNameBox.SelectAll();
    }

    private void OnRemoveParameter(object sender, RoutedEventArgs e)
    {
        if (PickedParameter is not { } parameter) return;
        var index = ParameterList.SelectedIndex;
        _family.Parameters.Remove(parameter);
        _family.SettleSize();
        ShowFamily();
        RefreshParameters(Math.Max(0, index - 1));
        RefreshSolids(SolidList.SelectedIndex);
    }

    private void OnParameterKindChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || PickedParameter is not { } parameter || ParameterKindPicker.SelectedIndex < 0) return;
        parameter.Kind = (FamilyParameterKind)ParameterKindPicker.SelectedIndex;
        if (parameter.Kind == FamilyParameterKind.YesNo) parameter.Value = parameter.Value != 0 ? 1 : 0;
        _family.SettleSize();
        ShowFamily();
        RefreshParameters(ParameterList.SelectedIndex);
        RefreshSolids(SolidList.SelectedIndex);
    }

    /// <summary>A parameter's name, value or formula typed in. Renamed, the formulas that name it follow it.</summary>
    private void OnParameterCommitted(object sender, RoutedEventArgs e)
    {
        if (_loading || PickedParameter is not { } parameter) return;

        var name = ParameterNameBox.Text.Trim();
        if (name.Length > 0 && !string.Equals(name, parameter.Name, StringComparison.Ordinal))
        {
            var taken = FamilyParameters.BuiltIn.Contains(name, StringComparer.OrdinalIgnoreCase) ||
                        _family.Parameters.Any(other => other != parameter && string.Equals(other.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
            if (taken) MessageBox.Show(this, $"The family already has a parameter called {name}.", "Family Editor", MessageBoxButton.OK, MessageBoxImage.Information);
            else
            {
                Rename(parameter.Name, name);
                parameter.Name = name;
            }
        }

        var typed = ParameterValueBox.Text.Trim();
        switch (parameter.Kind)
        {
            case FamilyParameterKind.YesNo:
                if (typed.ToLowerInvariant() is "yes" or "y" or "1" or "true" or "on") parameter.Value = 1;
                else if (typed.ToLowerInvariant() is "no" or "n" or "0" or "false" or "off") parameter.Value = 0;
                break;
            case FamilyParameterKind.Length:
                if (ParseLength(typed) is { } length) parameter.Value = length;
                break;
            default:
                if (double.TryParse(typed, NumberStyles.Float, CultureInfo.CurrentCulture, out var value) && double.IsFinite(value)) parameter.Value = value;
                break;
        }

        parameter.Formula = ParameterFormulaBox.Text.Trim();

        // What the size is worked out from may have changed with it.
        var was = (_family.Width, _family.Depth, _family.Height);
        _family.SettleSize();
        ShowFamily();
        RefreshParameters(ParameterList.SelectedIndex);
        RefreshSolids(SolidList.SelectedIndex);
        if (was != (_family.Width, _family.Depth, _family.Height)) Preview.ZoomToFit();
    }

    /// <summary>Every formula naming a parameter made to name it by its new name.</summary>
    private void Rename(string from, string to)
    {
        if (from.Trim().Length == 0) return;
        var pattern = new Regex($@"(?<![\w]){Regex.Escape(from.Trim())}(?![\w])", RegexOptions.IgnoreCase);
        foreach (var parameter in _family.Parameters) parameter.Formula = pattern.Replace(parameter.Formula, _ => to);
        foreach (var name in _family.SizeFormulas.Keys.ToList()) _family.SizeFormulas[name] = pattern.Replace(_family.SizeFormulas[name], _ => to);

        // The components put down keep their own values of it under its new name.
        _family.Renamed.Add((from.Trim(), to));
        foreach (var solid in _family.Solids)
        foreach (var driven in solid.Formulas.Keys.ToList())
            solid.Formulas[driven] = pattern.Replace(solid.Formulas[driven], _ => to);
    }

    private void SelectInPreview() =>
        Preview.SetSelection(_solidOf.Where(entry => entry.Value == SolidList.SelectedIndex).Select(entry => entry.Key));

    private void OnLook(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string view }) Look(view);
    }

    /// <summary>The preview looked at from the front, the side, above, or in three quarters.</summary>
    private void Look(string view)
    {
        switch (view)
        {
            case "Front": Preview.LookFrom(-90, 0); break;
            case "Side": Preview.LookFrom(0, 0); break;
            case "Top": Preview.LookFrom(-90, Controls.ModelView.MaxPitch); break;
            default: Preview.LookFrom(-60, 25); break;
        }

        Preview.ZoomToFit();
    }

    private void OnFit(object sender, RoutedEventArgs e) => Preview.ZoomToFit();

    // ---- typing -------------------------------------------------------------------

    private void OnFieldKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || sender is not TextBox box) return;

        // Enter commits what was typed, as leaving the box does.
        box.RaiseEvent(new RoutedEventArgs(LostFocusEvent, box));
        box.SelectAll();
        e.Handled = true;
    }

    private static string Length(double mm) => Math.Round(mm, 1).ToString("0.#", CultureInfo.CurrentCulture);

    /// <summary>A length typed in: millimetres, or with "mm", "cm" or "m" after it.</summary>
    private static double? ParseLength(string text)
    {
        var trimmed = text.Trim().ToLowerInvariant().Replace(" ", string.Empty);
        var scale = 1.0;
        if (trimmed.EndsWith("mm")) trimmed = trimmed[..^2];
        else if (trimmed.EndsWith("cm")) (trimmed, scale) = (trimmed[..^2], 10);
        else if (trimmed.EndsWith("m")) (trimmed, scale) = (trimmed[..^1], 1000);

        return double.TryParse(trimmed, NumberStyles.Float, CultureInfo.CurrentCulture, out var value)
               || double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            ? double.IsFinite(value) ? value * scale : null
            : null;
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        // What was being typed counts.
        OnSizeCommitted(this, e);
        foreach (var (_, _, formula) in SizeBoxes) OnSizeFormulaCommitted(formula, e);
        if (Picked is not null) OnSolidCommitted(this, e);
        if (PickedParameter is not null) OnParameterCommitted(this, e);

        var name = NameBox.Text.Trim();
        if (name.Length == 0)
        {
            MessageBox.Show(this, "Give the family a name.", "Family Editor", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (_document.ElementTypes.Any(type => type != _editing && string.Equals(type.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, $"There is already a type called {name}. Give this one another name.", "Family Editor", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (_family.Solids.Count == 0 && _family.Mesh is null)
        {
            MessageBox.Show(this, "Draw it with a solid, or load a 3D model, first.", "Family Editor", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (Problems() is { Count: > 0 } problems)
        {
            MessageBox.Show(this, "Put these right first:\n\n" + string.Join("\n", problems), "Family Editor", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _family.Name = name;
        _family.Form = ComponentForm.Custom;
        DialogResult = true;
    }
}
