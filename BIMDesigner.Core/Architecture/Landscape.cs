using System.Globalization;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Architecture;

/// <summary>What a hard surface is laid as (round 261): as such a surface usually is, or as said.</summary>
public enum PavingLaid
{
    /// <summary>As its surface usually is: paving as concrete flags, a path or a drive as concrete blocks, gravel as gravel.</summary>
    AsItsSurface,
    ConcreteBlocks,
    ConcreteFlags,
    StoneSetts,
    Asphalt,
    Gravel,
    Concrete
}

/// <summary>
/// Which of NRM 2's site works a hard surface is measured as: coated macadam and asphalt (35.12); gravel, hoggin and woodchip (35.13);
/// slabs, blocks, setts and cobbles (35.14); in-situ concrete (35.6).
/// </summary>
public enum PavingKind
{
    Macadam,
    Gravel,
    Units,
    Concrete
}

/// <summary>
/// A hard surface's make-up (round 261), mm: what it is laid as, and is; how thick; what it is bedded on, and how thick - sand under blocks,
/// mortar under flags and setts, none under the rest; and the granular sub-base under that.
/// </summary>
public sealed record PavingBuild(PavingLaid Laid, PavingKind Kind, string Name, double Thickness, string BeddingName, double Bedding, double SubBase)
{
    /// <summary>How far it goes down from its surface to the ground it is laid on - its formation - mm.</summary>
    public double Depth => Thickness + Bedding + SubBase;

    /// <summary>Said whole: "concrete paving blocks 60mm thick, on 30mm of sharp sand, on 100mm of Type 1 granular sub-base".</summary>
    public string Said
    {
        get
        {
            static string Mm(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
            var bed = Bedding > 0 ? $", on {Mm(Bedding)}mm of {BeddingName}" : string.Empty;
            var under = SubBase > 0 ? $", on {Mm(SubBase)}mm of {Pavings.SubBaseName}" : string.Empty;
            return $"{Name} {Mm(Thickness)}mm thick{bed}{under}";
        }
    }
}

/// <summary>
/// A surface laid on the ground - a region or a pad - and, where it is hard, its make-up as said: what it is laid as and each
/// thickness, none said to take it as such a surface usually is (round 261).
/// </summary>
public interface ILaidSurface
{
    GroundSurface Surface { get; }

    PavingLaid Laid { get; set; }

    double? PavingThickness { get; set; }

    double? BeddingThickness { get; set; }

    double? SubBaseThickness { get; set; }
}

public static class PavingParameters
{
    public static readonly ParameterDefinition Laid = new("Laid As", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Thickness = new("Paving Thickness", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Bedding = new("Bedding Thickness", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition SubBase = new("Sub-base Thickness", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition MadeUp = new("Made Up Of", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
}

/// <summary>
/// Hard surfaces and what they are made up of (round 261): paving, a path, a drive or gravel, laid on a sub-base of Type 1 granular material
/// over the ground dug down to take it. As usually laid - and so taken where nothing else is said:
/// <list type="bullet">
/// <item>concrete paving blocks (BS EN 1338) 60 thick, 80 for cars, on 30 of sharp sand - the laying course BS 7533-3 gives;</item>
/// <item>precast concrete paving flags (BS EN 1339) 50 thick on 30 of sand and cement mortar; natural stone setts 100 thick on 40 of mortar;</item>
/// <item>asphalt 60 thick in binder and surface courses, 80 for cars; gravel 50 thick; in-situ concrete 100 thick, 150 for cars;</item>
/// <item>each on 100 of Type 1 granular sub-base, 150 for cars.</item>
/// </list>
/// </summary>
public static class Pavings
{
    public const string SubBaseName = "Type 1 granular sub-base";

    /// <summary>Whether a surface is laid hard - paving, a path, a drive, gravel - rather than grown: a lawn, a planting bed.</summary>
    public static bool Hard(GroundSurface surface) => surface is GroundSurface.Paving or GroundSurface.Path or GroundSurface.Driveway or GroundSurface.Gravel;

    /// <summary>What a hard surface is usually laid as: paving as flags, gravel as gravel, a path or a drive as blocks.</summary>
    public static PavingLaid Usual(GroundSurface surface) => surface switch
    {
        GroundSurface.Paving => PavingLaid.ConcreteFlags,
        GroundSurface.Gravel => PavingLaid.Gravel,
        _ => PavingLaid.ConcreteBlocks
    };

    /// <summary>A surface's make-up where it is hard, as said or as usual; none for a lawn or a planting bed.</summary>
    public static PavingBuild? Build(ILaidSurface laid) =>
        Hard(laid.Surface) ? Build(laid.Surface, laid.Laid, laid.PavingThickness, laid.BeddingThickness, laid.SubBaseThickness) : null;

    /// <summary>A hard surface's make-up: laid as said, or as usual; each thickness as said, or as such a surface is usually laid.</summary>
    public static PavingBuild Build(GroundSurface surface, PavingLaid laid, double? thickness = null, double? bedding = null, double? subBase = null)
    {
        var cars = surface == GroundSurface.Driveway;
        var actually = laid == PavingLaid.AsItsSurface ? Usual(surface) : laid;
        var (kind, name, usualThickness, beddingName, usualBedding) = actually switch
        {
            PavingLaid.ConcreteFlags => (PavingKind.Units, "precast concrete paving flags", 50.0, "sand and cement mortar", 30.0),
            PavingLaid.StoneSetts => (PavingKind.Units, "natural stone setts", 100.0, "sand and cement mortar", 40.0),
            PavingLaid.Asphalt => (PavingKind.Macadam, "asphalt in binder and surface courses", cars ? 80.0 : 60.0, string.Empty, 0.0),
            PavingLaid.Gravel => (PavingKind.Gravel, "gravel", 50.0, string.Empty, 0.0),
            PavingLaid.Concrete => (PavingKind.Concrete, "plain in-situ concrete", cars ? 150.0 : 100.0, string.Empty, 0.0),
            _ => (PavingKind.Units, "concrete paving blocks", cars ? 80.0 : 60.0, "sharp sand", 30.0)
        };
        return new PavingBuild(actually, kind, name, thickness ?? usualThickness, beddingName, kind == PavingKind.Units ? bedding ?? usualBedding : 0, subBase ?? (cars ? 150 : 100));
    }

    /// <summary>A hard surface's make-up in Properties: what it is laid as, each thickness - its bedding for blocks, flags and setts - and the whole said.</summary>
    public static IEnumerable<ParameterValue> Parameters(ILaidSurface laid)
    {
        if (Build(laid) is not { } build) yield break;
        yield return ParameterValue.BindChoice(PavingParameters.Laid,
            () => EnumText.Humanise(laid.Laid),
            v => { if (EnumText.TryParse<PavingLaid>(v, out var choice)) laid.Laid = choice; },
            EnumText.Choices<PavingLaid>());
        yield return ParameterValue.BindValidated(PavingParameters.Thickness, () => Build(laid)?.Thickness ?? build.Thickness, (double v) =>
        {
            if (!double.IsFinite(v) || v < 10 || v > 500) return false;
            laid.PavingThickness = v;
            return true;
        });
        if (build.Kind == PavingKind.Units)
            yield return ParameterValue.BindValidated(PavingParameters.Bedding, () => Build(laid)?.Bedding ?? build.Bedding, (double v) =>
            {
                if (!double.IsFinite(v) || v < 0 || v > 200) return false;
                laid.BeddingThickness = v;
                return true;
            });
        yield return ParameterValue.BindValidated(PavingParameters.SubBase, () => Build(laid)?.SubBase ?? build.SubBase, (double v) =>
        {
            if (!double.IsFinite(v) || v < 0 || v > 1000) return false;
            laid.SubBaseThickness = v;
            return true;
        });
        yield return ParameterValue.ReadOnly(PavingParameters.MadeUp, () => Build(laid)?.Said ?? string.Empty);
    }

    /// <summary>A thickness as read from a file: kept where it is one, none - as usual - where not.</summary>
    public static double? Read(double? saved, double least, double most) => saved is { } value && double.IsFinite(value) && value >= least && value <= most ? value : null;
}

/// <summary>
/// Trees and shrubs planted (round 261): their botanical names - the library's own given them - and the size they are planted at, as BS 3936-1
/// designates nursery stock: "Selected standard, 10-12cm girth, rootballed"; or young stock - a whip, a feathered tree, a transplant - by its
/// height. A tree is drawn at its grown size, so what it is planted as is said of it.
/// </summary>
public static class Plants
{
    /// <summary>The library's trees' botanical names, by their type's name.</summary>
    public static readonly IReadOnlyDictionary<string, string> Botanical = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Tree - Oak, English"] = "Quercus robur",
        ["Tree - Willow, Weeping"] = "Salix × sepulcralis 'Chrysocoma'",
        ["Tree - Poplar, Lombardy"] = "Populus nigra 'Italica'",
        ["Tree - Ash"] = "Fraxinus excelsior",
        ["Tree - Beech"] = "Fagus sylvatica",
        ["Tree - Cherry, Japanese"] = "Prunus serrulata",
        ["Tree - Apple"] = "Malus domestica",
        ["Tree - Birch, Silver"] = "Betula pendula",
        ["Tree - Holly"] = "Ilex aquifolium",
        ["Conifer - Leyland Cypress"] = "× Cuprocyparis leylandii"
    };

    /// <summary>Whether a type is a tree, a conifer or a shrub.</summary>
    public static bool IsPlant(ComponentType type) => type.Form is ComponentForm.Tree or ComponentForm.Conifer or ComponentForm.Shrub;

    /// <summary>Whether a nursery size is young stock - a seedling, a transplant, a whip or a feathered tree - which NRM 2 measures by its height (37.6).</summary>
    public static bool Young(string size) =>
        new[] { "seedling", "transplant", "whip", "feather" }.Any(word => size.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>The library's botanical names given to a project's trees of the library's that have none: once, as a project from before opens.</summary>
    public static void Fill(BimDocument document)
    {
        foreach (var type in document.TypesOf<ComponentType>().Where(IsPlant))
            if (string.IsNullOrWhiteSpace(type.BotanicalName) && Botanical.TryGetValue(type.Name, out var name))
                type.BotanicalName = name;
    }
}
