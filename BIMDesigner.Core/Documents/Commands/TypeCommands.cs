using BIMDesigner.Core.Annotation;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Materials;

namespace BIMDesigner.Core.Documents.Commands;

/// <summary>Names for new types that do not clash with the ones already there.</summary>
public static class TypeNames
{
    /// <summary>"Exterior 330mm" becomes "Exterior 330mm 2", then 3, and so on.</summary>
    public static string Unique(BimDocument document, string wanted)
    {
        var taken = document.ElementTypes.Select(type => type.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(wanted)) return wanted;

        // A copy of a copy should not become "Name 2 2".
        var stem = wanted;
        var space = wanted.LastIndexOf(' ');
        if (space > 0 && int.TryParse(wanted[(space + 1)..], out _)) stem = wanted[..space];

        for (var n = 2; ; n++)
        {
            var candidate = $"{stem} {n}";
            if (!taken.Contains(candidate)) return candidate;
        }
    }
}

/// <summary>
/// Making a new type from one there is - Revit's Duplicate in Type Properties - to be given
/// another size or material without touching anything built of the first: a 2400 table from the
/// 1800 one, a sofa in leather.
/// </summary>
public static class TypeDuplicates
{
    /// <summary>A copy of a type under a new name, not yet in the project; null for a type that cannot be copied here.</summary>
    public static ElementType? Duplicate(ElementType type, string name)
    {
        var copy = Copied(type, name);
        copy?.TakeIdentityFrom(type);
        return copy;
    }

    private static ElementType? Copied(ElementType type, string name) => type switch
    {
        ComponentType component => component.Duplicate(name),
        DoorType door => door.Duplicate(name),
        WindowType window => window.Duplicate(name),
        ChimneyType chimney => chimney.Duplicate(name),
        StairType stair => stair.Duplicate(name),
        RampType ramp => ramp.Duplicate(name),
        RailingType railing => railing.Duplicate(name),
        BeamType beam => beam.Duplicate(name),
        TrussType truss => truss.Duplicate(name),
        DeckType deck => deck.Duplicate(name),
        HollowcoreType unit => unit.Duplicate(name),
        CltType panel => panel.Duplicate(name),
        FasciaType fascia => fascia.Duplicate(name),
        GutterType gutter => gutter.Duplicate(name),
        SoffitType soffit => soffit.Duplicate(name),
        EaveType eave => eave.Duplicate(name),
        MullionType mullion => mullion.Duplicate(name),
        ColumnType column => column.Duplicate(name),
        FootingType footing => footing.Duplicate(name),
        SlabEdgeType slabEdge => slabEdge.Duplicate(name),
        RoofWindowType roofWindow => roofWindow.Duplicate(name),
        WallSweepType sweep => sweep.Duplicate(name),
        DimensionType dimension => dimension.Duplicate(name),
        _ => null
    };

    /// <summary>Whether a type can be duplicated here, rather than in the wall types window.</summary>
    public static bool CanDuplicate(ElementType type) =>
        type is ComponentType or DoorType or WindowType or ChimneyType or StairType or RampType or RailingType or BeamType or TrussType or DeckType or HollowcoreType or CltType or FasciaType or GutterType or SoffitType or EaveType or RoofWindowType or WallSweepType or SlabEdgeType
            or ColumnType or FootingType or MullionType
            or DimensionType;

    /// <summary>
    /// A type duplicated under a name - made unique if it is taken - added to the project, and
    /// the given elements of its category given the copy, the rest left on the original: one
    /// step to undo. Null for a type that cannot be copied here.
    /// </summary>
    public static (IUndoableCommand Command, ElementType Copy)? For(BimDocument document, ElementType type, string name, IEnumerable<Element> retype)
    {
        if (Duplicate(type, TypeNames.Unique(document, string.IsNullOrWhiteSpace(name) ? type.Name : name.Trim())) is not { } copy) return null;

        var steps = new List<IUndoableCommand> { new AddTypeCommand(document, copy) };
        var given = retype.Where(element => element.TypeId == type.Id).ToList();
        if (given.Count > 0) steps.Add(new SetElementsTypeCommand(given, copy, document));
        return (new CompositeCommand($"Duplicate Type {copy.Name}", steps), copy);
    }
}

/// <summary>Adds a type to the project - a duplicate made to be edited, usually.</summary>
public sealed class AddTypeCommand : IUndoableCommand
{
    private readonly BimDocument _document;
    private readonly ElementType _type;

    public AddTypeCommand(BimDocument document, ElementType type)
    {
        _document = document;
        _type = type;
    }

    public string Name => $"New Type {_type.Name}";

    public void Redo() => _document.AddType(_type);

    public void Undo() => _document.RemoveType(_type);
}

/// <summary>
/// Removes a type nothing is built from. A type in use cannot be deleted: every wall of it
/// would be left pointing at nothing, and quietly giving them another type instead is a
/// decision that belongs to the user.
/// </summary>
public sealed class DeleteTypeCommand : IUndoableCommand
{
    private readonly BimDocument _document;
    private readonly ElementType _type;

    public DeleteTypeCommand(BimDocument document, ElementType type)
    {
        if (document.ElementsOfType(type).Any() || UsedInStacks(document, type))
            throw new InvalidOperationException($"{type.Name} is in use and cannot be deleted.");

        _document = document;
        _type = type;
    }

    /// <summary>Whether a wall type is a tier of some stacked wall type.</summary>
    public static bool UsedInStacks(BimDocument document, ElementType type) =>
        document.TypesOf<StackedWallType>().Any(stacked => stacked.Tiers.Any(tier => tier.WallTypeId == type.Id));

    public string Name => $"Delete Type {_type.Name}";

    public void Redo() => _document.RemoveType(_type);

    public void Undo() => _document.AddType(_type);
}

public sealed class RenameTypeCommand : IUndoableCommand
{
    private readonly ElementType _type;
    private readonly string _oldName;
    private readonly string _newName;

    public RenameTypeCommand(ElementType type, string newName)
    {
        _type = type;
        _oldName = type.Name;
        _newName = newName;
    }

    public string Name => $"Rename Type to {_newName}";

    public void Redo() => _type.Name = _newName;

    public void Undo() => _type.Name = _oldName;
}

/// <summary>
/// Gives several elements the same type as one step, as picking a type for a selection does. A
/// chimney given a new type takes on its size, flues and fireplace too: a brick stack made a
/// twin-wall flue becomes a 200 mm pipe, not a 450 mm one. A fitting standing at its old type's
/// usual height goes to the new one's - a pedestal basin made a wall hung one is hung at 550, not
/// left on the floor (round 169); one set to a height of its own keeps it.
/// </summary>
public sealed class SetElementsTypeCommand : IUndoableCommand
{
    private readonly List<(Element Element, Guid OldTypeId)> _elements;
    private readonly Guid _newTypeId;
    private readonly ChimneyType? _chimneyType;
    private readonly List<(Chimney Chimney, double Width, double Depth, int Flues, ChimneyFireplace Fireplace)> _chimneys;
    private readonly List<(Component Piece, double Elevation)> _raised;
    private readonly double _height;

    public SetElementsTypeCommand(IEnumerable<Element> elements, ElementType type, BimDocument? document = null)
    {
        _elements = elements.Distinct().Select(element => (element, element.TypeId)).ToList();
        _newTypeId = type.Id;
        _chimneyType = type as ChimneyType;
        _chimneys = _elements.Select(entry => entry.Element).OfType<Chimney>()
            .Select(chimney => (chimney, chimney.Width, chimney.Depth, chimney.Flues, chimney.Fireplace)).ToList();
        _height = (type as ComponentType)?.DefaultElevation ?? 0;
        _raised = type is ComponentType && document is not null
            ? _elements.Select(entry => entry.Element).OfType<Component>()
                .Where(piece => document.FindType<ComponentType>(piece.TypeId) is { } old
                                && Math.Abs(piece.Elevation - old.DefaultElevation) < 0.5 && Math.Abs(_height - old.DefaultElevation) > 0.5)
                .Select(piece => (piece, piece.Elevation)).ToList()
            : new List<(Component, double)>();
        Name = _elements.Count == 1 ? $"Change Type to {type.Name}" : $"Change {_elements.Count} to {type.Name}";
    }

    public string Name { get; }

    public void Redo()
    {
        foreach (var (element, _) in _elements) element.TypeId = _newTypeId;
        foreach (var (piece, _) in _raised) piece.Elevation = _height;
        if (_chimneyType is not { } type) return;

        foreach (var (chimney, _, _, _, _) in _chimneys)
        {
            chimney.Width = type.Width;
            chimney.Depth = type.IsRound ? type.Width : type.Depth;
            chimney.Flues = type.Flues;
            chimney.Fireplace = type.Fireplace;
        }
    }

    public void Undo()
    {
        foreach (var (element, oldTypeId) in _elements) element.TypeId = oldTypeId;
        foreach (var (piece, elevation) in _raised) piece.Elevation = elevation;
        foreach (var (chimney, width, depth, flues, fireplace) in _chimneys)
            (chimney.Width, chimney.Depth, chimney.Flues, chimney.Fireplace) = (width, depth, flues, fireplace);
    }
}

/// <summary>
/// Everything the wall type editor changes on a type, taken together: its name, what it is
/// for, how it wraps, and its layers.
/// </summary>
public sealed record WallTypeDesign(
    string Name,
    WallFunction Function,
    WallWrapping WrapAtInserts,
    WallWrapping WrapAtEnds,
    IReadOnlyList<MaterialLayer> Layers,
    IReadOnlyList<WallSweep>? Sweeps = null,
    IReadOnlyList<WallBand>? Bands = null)
{
    /// <summary>Why the bands cannot be, or null.</summary>
    public string? BandProblem() => Bands is { } bands ? WallBands.Problem(bands, Layers.Count) : null;

    /// <summary>What a type currently is, with its own copies of the layers.</summary>
    public static WallTypeDesign Of(WallType type) => new(
        type.Name, type.Function, type.WrapAtInserts, type.WrapAtEnds,
        type.Structure.Layers.Select(layer => layer.Clone()).ToList(),
        type.Sweeps.ToList(),
        type.Bands.ToList());

    /// <summary>Why this cannot be applied, or null if it can.</summary>
    public string? Problem(BimDocument document, WallType editing)
    {
        if (string.IsNullOrWhiteSpace(Name)) return "The type needs a name.";

        if (document.ElementTypes.Any(type =>
                !ReferenceEquals(type, editing) && string.Equals(type.Name, Name.Trim(), StringComparison.OrdinalIgnoreCase)))
            return $"Another type is already called {Name.Trim()}.";

        if (Layers.Count == 0) return "A wall needs at least one layer.";
        if (Layers.Any(layer => layer.Function == LayerFunction.Membrane ? layer.Thickness != 0 : !(layer.Thickness > 0)))
            return "Every layer except a membrane needs a thickness greater than zero.";
        if (Layers.All(layer => layer.Thickness <= 0)) return "A wall cannot be made of membranes alone.";
        if (Layers.Any(layer => document.FindMaterial(layer.MaterialId) is null)) return "Every layer needs a material.";
        if (Sweeps is { } sweeps && sweeps.Any(s => !(s.Depth > 0) || !(s.Height > 0) || s.Elevation < 0))
            return "Every sweep and reveal needs a depth and a height greater than zero, and an offset of zero or more.";
        if (Sweeps is { } reveals && reveals.Any(s => s.Kind == SweepKind.Reveal && s.Depth >= Layers.Sum(l => l.Thickness)))
            return "A reveal cannot be as deep as the wall is thick.";

        return null;
    }
}

/// <summary>
/// Applies an edit to a wall type as one step. Every wall of the type changes with it - that
/// is the point of a type - and undo puts the whole build-up back as it was.
/// </summary>
public sealed class EditWallTypeCommand : IUndoableCommand
{
    private readonly WallType _type;
    private readonly WallTypeDesign _before;
    private readonly WallTypeDesign _after;

    public EditWallTypeCommand(WallType type, WallTypeDesign design)
    {
        _type = type;
        _before = WallTypeDesign.Of(type);
        _after = design with
        {
            Name = design.Name.Trim(),
            Layers = design.Layers.Select(layer => layer.Clone()).ToList()
        };
    }

    public string Name => $"Edit Type {_after.Name}";

    public void Redo() => Apply(_after);

    public void Undo() => Apply(_before);

    private void Apply(WallTypeDesign design)
    {
        _type.Name = design.Name;
        _type.Function = design.Function;
        _type.WrapAtInserts = design.WrapAtInserts;
        _type.WrapAtEnds = design.WrapAtEnds;

        // Fresh copies each time, so later edits to the live layers can never reach back
        // into what undo will restore.
        _type.Structure.ReplaceLayers(design.Layers.Select(layer => layer.Clone()));

        if (design.Sweeps is { } sweeps)
        {
            _type.Sweeps.Clear();
            _type.Sweeps.AddRange(sweeps);
        }

        if (design.Bands is { } bands)
        {
            _type.Bands.Clear();
            _type.Bands.AddRange(bands);
        }
    }
}

/// <summary>Changes a stacked wall type's name and tiers as one step.</summary>
public sealed class EditStackedWallTypeCommand : IUndoableCommand
{
    private readonly StackedWallType _type;
    private readonly (string Name, List<StackTier> Tiers) _before;
    private readonly (string Name, List<StackTier> Tiers) _after;

    public EditStackedWallTypeCommand(StackedWallType type, string name, IEnumerable<StackTier> tiers)
    {
        _type = type;
        _before = (type.Name, type.Tiers.ToList());
        _after = (name.Trim(), tiers.ToList());
    }

    public string Name => $"Edit Type {_after.Name}";

    public void Redo() => Apply(_after);

    public void Undo() => Apply(_before);

    private void Apply((string Name, List<StackTier> Tiers) state)
    {
        _type.Name = state.Name;
        _type.Tiers.Clear();
        _type.Tiers.AddRange(state.Tiers);
    }
}

/// <summary>
/// Changes every setting of a curtain wall type as one step: its grid, panels and mullions.
/// The design is a detached copy the editor filled in; its settings are copied across.
/// </summary>
public sealed class EditCurtainWallTypeCommand : IUndoableCommand
{
    private readonly CurtainWallType _type;
    private readonly CurtainWallType _before;
    private readonly CurtainWallType _after;

    public EditCurtainWallTypeCommand(CurtainWallType type, CurtainWallType design)
    {
        _type = type;
        _before = type.Duplicate(type.Name);
        _after = design.Duplicate(design.Name.Trim());
    }

    public string Name => $"Edit Type {_after.Name}";

    public void Redo() => _type.CopyFrom(_after);

    public void Undo() => _type.CopyFrom(_before);
}

/// <summary>Renames a drawn sweep profile and replaces its outline, as one step.</summary>
public sealed class EditSweepProfileCommand : IUndoableCommand
{
    private readonly SweepProfileType _profile;
    private readonly (string Name, List<BIMDesigner.Core.Geometry.Point2D> Points) _before, _after;

    public EditSweepProfileCommand(SweepProfileType profile, string name, IEnumerable<BIMDesigner.Core.Geometry.Point2D> points)
    {
        _profile = profile;
        _before = (profile.Name, profile.Points.ToList());
        _after = (name.Trim(), points.ToList());
    }

    public string Name => $"Edit Profile {_after.Name}";

    public void Redo() => Apply(_after);

    public void Undo() => Apply(_before);

    private void Apply((string Name, List<BIMDesigner.Core.Geometry.Point2D> Points) state)
    {
        _profile.Name = state.Name;
        _profile.Points.Clear();
        _profile.Points.AddRange(state.Points);
    }

    /// <summary>Whether any wall type or sweep type draws its sweeps with this profile.</summary>
    public static bool InUse(BimDocument document, SweepProfileType profile) =>
        document.TypesOf<WallType>().Any(t => t.Sweeps.Any(s => s.ProfileId == profile.Id)) ||
        document.TypesOf<WallSweepType>().Any(t => t.ProfileId == profile.Id);
}
