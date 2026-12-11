using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Sheets;

namespace BIMDesigner.Core.Views;

/// <summary>
/// A scope box (specification section 6.1): a named box over part of the building, standing on
/// the storey it is drawn on and reaching up through the storeys over it. A plan set to it is
/// cropped to it, so every storey's plan of one wing is cropped alike, and moving the box or
/// dragging its corners crops all of them at once.
/// </summary>
public sealed class ScopeBox : Element
{
    public override BuiltInCategory Category => BuiltInCategory.ScopeBoxes;

    public string Name { get; set; } = "Scope Box 1";

    /// <summary>The box on plan, model millimetres: square to the plan.</summary>
    public BoundingBox2D Region { get; set; }

    /// <summary>How far it reaches up from its storey's floor, mm.</summary>
    public double Height { get; set; } = ScopeBoxes.LeastHeight;

    public override IEnumerable<ParameterValue> GetInstanceParameters(BimDocument document)
    {
        yield return ParameterValue.Bind(ScopeBoxParameters.Name, () => Name, value => { if (!string.IsNullOrWhiteSpace(value)) Name = value.Trim(); });
        yield return ParameterValue.ReadOnly(ScopeBoxParameters.Width, () => Region.Width);
        yield return ParameterValue.ReadOnly(ScopeBoxParameters.Depth, () => Region.Height);
        yield return ParameterValue.BindValidated<double>(ScopeBoxParameters.Height, () => Height, value =>
        {
            if (!double.IsFinite(value) || value < ScopeBoxes.LeastHeight) return false;
            Height = value;
            return true;
        });
        yield return ParameterValue.ReadOnly(ScopeBoxParameters.Levels, () => ScopeBoxes.LevelsSpanned(document, this));
        yield return ParameterValue.ReadOnly(ScopeBoxParameters.Views, () => ScopeBoxes.ViewsSetTo(document, this).Count());
        foreach (var common in GetCommonParameters(document)) yield return common;
    }
}

public static class ScopeBoxParameters
{
    public static readonly ParameterDefinition Name = new("Name", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.IdentityData);
    public static readonly ParameterDefinition Width = new("Width", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Extents);
    public static readonly ParameterDefinition Depth = new("Depth", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Extents);
    public static readonly ParameterDefinition Height = new("Height", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Extents);
    public static readonly ParameterDefinition Levels = new("Levels", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Extents);
    public static readonly ParameterDefinition Views = new("Views Cropped to It", ParameterDataType.Integer, ParameterBinding.Instance, ParameterGroup.IdentityData);
}

public static class ScopeBoxes
{
    /// <summary>The smallest a scope box is on plan, mm each way: the least a plan is cropped to.</summary>
    public const double Smallest = ViewCrops.Smallest;

    /// <summary>The least a scope box reaches up, mm: a storey.</summary>
    public const double LeastHeight = 3000;

    // A storey whose floor is this close over the top of a box is not in it.
    private const double Tolerance = 1;

    public static string NextName(BimDocument document)
    {
        var names = document.All<ScopeBox>().Select(box => box.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; ; i++)
            if (!names.Contains($"Scope Box {i}")) return $"Scope Box {i}";
    }

    /// <summary>The floor it stands on, mm.</summary>
    public static double Base(BimDocument document, ScopeBox box) => document.FindLevel(box.LevelId)?.Elevation ?? 0;

    /// <summary>
    /// Whether a box reaches a storey: the storey's floor is at or over the box's and under its
    /// top. A plan of a storey it does not reach is not cropped to it.
    /// </summary>
    public static bool Spans(BimDocument document, ScopeBox box, Guid levelId)
    {
        if (document.FindLevel(levelId) is not { } level) return false;
        var foot = Base(document, box);
        return level.Elevation >= foot - Tolerance && level.Elevation < foot + box.Height - Tolerance;
    }

    /// <summary>The boxes reaching a storey, which its plans can be set to: by name.</summary>
    public static IEnumerable<ScopeBox> On(BimDocument document, Guid levelId) =>
        document.All<ScopeBox>().Where(box => Spans(document, box, levelId)).OrderBy(box => box.Name, StringComparer.OrdinalIgnoreCase);

    /// <summary>"Level 1 to Level 3": the storeys a box reaches, lowest and highest.</summary>
    public static string LevelsSpanned(BimDocument document, ScopeBox box)
    {
        var spanned = document.Levels.Where(level => Spans(document, box, level.Id)).OrderBy(level => level.Elevation).ToList();
        return spanned.Count switch
        {
            0 => "None",
            1 => spanned[0].Name,
            _ => $"{spanned[0].Name} to {spanned[^1].Name}"
        };
    }

    /// <summary>The plans set to a box.</summary>
    public static IEnumerable<ViewReference> ViewsSetTo(BimDocument document, ScopeBox box) =>
        document.ViewSettings.ScopeBoxed.Where(entry => entry.Box == box.Id).Select(entry => entry.View);

    /// <summary>
    /// How high a box drawn on a storey reaches: through every storey over it to a storey's height
    /// over the top one, so one box crops the whole building's plans; never less than a storey.
    /// </summary>
    public static double DefaultHeight(BimDocument document, Guid levelId)
    {
        var foot = document.FindLevel(levelId)?.Elevation ?? 0;
        var top = document.Levels.Select(level => level.Elevation).DefaultIfEmpty(foot).Max();
        return Math.Max(LeastHeight, top - foot + LeastHeight);
    }

    /// <summary>
    /// A scope box drawn on a storey between two corners: named, reaching up through the storeys
    /// over it. One step to undo. Refused - an <see cref="ArgumentException"/> - where it would
    /// be smaller than <see cref="Smallest"/> either way.
    /// </summary>
    public static (ScopeBox Box, IUndoableCommand Command) Draw(BimDocument document, Guid levelId, Point2D corner, Point2D other)
    {
        var region = new BoundingBox2D(Math.Min(corner.X, other.X), Math.Min(corner.Y, other.Y), Math.Max(corner.X, other.X), Math.Max(corner.Y, other.Y));
        if (region.Width < Smallest - 1e-6 || region.Height < Smallest - 1e-6)
            throw new ArgumentException($"A scope box is at least {Units.Millimetres(Smallest, "0")} each way.", nameof(other));

        var box = new ScopeBox { Name = NextName(document), Region = region, LevelId = levelId, Height = DefaultHeight(document, levelId) };
        return (box, new AddElementCommand(document, box, "Scope Box"));
    }
}
