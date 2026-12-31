using System.Globalization;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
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

/// <summary>What a hard surface's free edges are held by (round 262): as such a surface usually is, none, kerbs, or an edging.</summary>
public enum PavingEdging
{
    /// <summary>As its surface usually is: blocks and asphalt held by precast concrete edgings - kerbs along a drive - gravel by timber; flags and concrete by none.</summary>
    AsItsSurface,
    None,
    ConcreteKerbs,

    /// <summary>Precast concrete kerbs with a channel laid along them, as a road's edge is (round 263).</summary>
    ConcreteKerbsAndChannels,
    ConcreteEdgings,
    TimberEdging,
    SteelEdging
}

/// <summary>
/// A hard surface's kerb or edging (round 262): what it is, said as NRM 2 35.1 and 35.2 describe it - dimensioned - and its foundation or fixing;
/// and a channel laid along a kerb, and how (35.3, round 263).
/// </summary>
public sealed record PavingEdge(PavingEdging Edging, bool Kerb, string Name, string Fixing, string? Channel = null, string? ChannelFixing = null);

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

    /// <summary>What holds its free edges - those not against the building or another hard surface - as said, or as usual (round 262).</summary>
    PavingEdging Edging { get; set; }
}

public static class PavingParameters
{
    public static readonly ParameterDefinition Laid = new("Laid As", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Thickness = new("Paving Thickness", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Bedding = new("Bedding Thickness", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition SubBase = new("Sub-base Thickness", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Edging = new("Edged With", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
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

    /// <summary>
    /// What a hard surface's free edges are held by where nothing else is said: blocks, setts and asphalt by precast concrete edgings - by kerbs
    /// along a drive, for the cars - as BS 7533 asks of block paving's edges; gravel by treated timber boards; flags in mortar and concrete by none.
    /// </summary>
    public static PavingEdging UsualEdging(GroundSurface surface, PavingBuild build) => build switch
    {
        { Kind: PavingKind.Gravel } => PavingEdging.TimberEdging,
        { Kind: PavingKind.Concrete } or { Laid: PavingLaid.ConcreteFlags } => PavingEdging.None,
        _ => surface == GroundSurface.Driveway ? PavingEdging.ConcreteKerbs : PavingEdging.ConcreteEdgings
    };

    /// <summary>A hard surface's kerb or edging, as said or as usual; none where it has none, or is not hard.</summary>
    public static PavingEdge? Edge(ILaidSurface laid)
    {
        if (Build(laid) is not { } build) return null;
        var edging = laid.Edging != PavingEdging.AsItsSurface ? laid.Edging : UsualEdging(laid.Surface, build);
        return edging switch
        {
            PavingEdging.ConcreteKerbs => new PavingEdge(edging, true, "precast concrete kerbs to BS EN 1340, 125 x 255mm half battered", "bedded and haunched in concrete on a concrete foundation 300 x 150mm"),
            PavingEdging.ConcreteKerbsAndChannels => new PavingEdge(edging, true, "precast concrete kerbs to BS EN 1340, 125 x 255mm half battered",
                "bedded and haunched in concrete on a concrete foundation 500 x 150mm, the channel's with it",
                "precast concrete channels to BS EN 1340, 255 x 125mm", "bedded in concrete on the kerb's foundation"),
            PavingEdging.ConcreteEdgings => new PavingEdge(edging, false, "precast concrete edgings to BS EN 1340, 50 x 150mm round top", "bedded and haunched in concrete on a concrete foundation 150 x 100mm"),
            PavingEdging.TimberEdging => new PavingEdge(edging, false, "treated softwood edging boards, 25 x 150mm", "fixed to 50 x 50 x 450mm treated softwood pegs at not more than 1m centres"),
            PavingEdging.SteelEdging => new PavingEdge(edging, false, "galvanised steel edging strip, 3 x 100mm", "fixed with steel pins at not more than 1m centres"),
            _ => null
        };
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
        yield return ParameterValue.BindChoice(PavingParameters.Edging,
            () => EnumText.Humanise(laid.Edging),
            v => { if (EnumText.TryParse<PavingEdging>(v, out var choice)) laid.Edging = choice; },
            EnumText.Choices<PavingEdging>());
        yield return ParameterValue.ReadOnly(PavingParameters.MadeUp, () => Build(laid) is { } now
            ? $"{now.Said}; {(Edge(laid) is { } edge ? $"edged with {edge.Name}{(edge.Channel is { } channel ? $" and {channel}" : string.Empty)}" : "no edging")}"
            : string.Empty);
    }

    /// <summary>A thickness as read from a file: kept where it is one, none - as usual - where not.</summary>
    public static double? Read(double? saved, double least, double most) => saved is { } value && double.IsFinite(value) && value >= least && value <= most ? value : null;
}

/// <summary>How a hedge's plants are set out along it (round 263): in a row, or in two or three rows, staggered.</summary>
public enum HedgeLayout
{
    SingleRow,
    TwoStaggeredRows,
    ThreeStaggeredRows
}

public static class PlantingParameters
{
    public static readonly ParameterDefinition PlantedWith = new("Planted With (Botanical Name)", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Size = new("Size at Planting", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Density = new("Plants per m²", ParameterDataType.Number, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Spacing = new("Plant Spacing", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Layout = new("Planted In", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Count = new("Hedge Plants", ParameterDataType.Number, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Height = new("Hedge Height", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Length = new("Hedge Length", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);
}

/// <summary>
/// What a planting bed or a hedge is planted with (round 263): its plants' botanical name and the size they go in at - "9cm pot", "2 litre
/// container", "60-80cm transplant, bare root" - a bed's so many to the square metre, 5 where not said, as perennials and ground cover in small
/// pots usually go in; a hedge's 400 apart along each of two rows staggered where not said - five to the metre - and how high it is grown
/// and kept, 1500 where not said, which it is drawn to. A mixed bed is drawn as its drifts, each a bed of one plant, as a planting plan has it.
/// </summary>
public static class Plantings
{
    public const double UsualDensity = 5, UsualSpacing = 400, UsualHeight = 1500;

    /// <summary>Whether a surface is planted with what its region says: a planting bed, a hedge.</summary>
    public static bool Planted(GroundSurface surface) => surface is GroundSurface.Planting or GroundSurface.Hedge;

    public static double Density(GroundRegion region) => region.PlantDensity ?? UsualDensity;

    public static double Spacing(GroundRegion region) => region.HedgeSpacing ?? UsualSpacing;

    public static double Height(GroundRegion region) => region.HedgeHeight ?? UsualHeight;

    public static int Rows(GroundRegion region) => region.HedgeLayout switch { HedgeLayout.SingleRow => 1, HedgeLayout.ThreeStaggeredRows => 3, _ => 2 };

    /// <summary>A hedge's length along its middle: the line it was drawn along - or, drawn by its outline, half the way round it.</summary>
    public static double Length(GroundRegion region) =>
        region.PathLine.Count >= 2 ? Approaches.Length(region.PathLine) : region.Boundary.Count >= 3 ? Polygon2D.Perimeter(region.Boundary) / 2 : 0;

    /// <summary>How many plants a hedge takes: along each of its rows, one at each end and so far apart between.</summary>
    public static int Count(GroundRegion region) => Rows(region) * ((int)Math.Floor(Length(region) / Spacing(region) + 1e-9) + 1);

    /// <summary>A hedge's plants set out, as NRM 2 37.8 asks it said: "at 400mm centres, in two staggered rows".</summary>
    public static string SetOut(GroundRegion region) =>
        $"at {Spacing(region).ToString("0.#", CultureInfo.InvariantCulture)}mm centres, {(Rows(region) switch { 1 => "in a single row", 2 => "in two staggered rows", _ => "in three staggered rows" })}";

    /// <summary>A planting bed's or a hedge's planting in Properties: what with, how big, how close; a hedge's height, length and how many plants.</summary>
    public static IEnumerable<ParameterValue> Parameters(GroundRegion region)
    {
        if (!Planted(region.Surface)) yield break;
        yield return ParameterValue.Bind(PlantingParameters.PlantedWith, () => region.PlantedWith, v => region.PlantedWith = (v ?? string.Empty).Trim());
        yield return ParameterValue.Bind(PlantingParameters.Size, () => region.PlantSize, v => region.PlantSize = (v ?? string.Empty).Trim());
        if (region.Surface == GroundSurface.Planting)
        {
            yield return ParameterValue.BindValidated(PlantingParameters.Density, () => Density(region), (double v) =>
            {
                if (!double.IsFinite(v) || v <= 0 || v > 100) return false;
                region.PlantDensity = v;
                return true;
            });
            yield break;
        }

        yield return ParameterValue.BindValidated(PlantingParameters.Spacing, () => Spacing(region), (double v) =>
        {
            if (!double.IsFinite(v) || v < 100 || v > 3000) return false;
            region.HedgeSpacing = v;
            return true;
        });
        yield return ParameterValue.BindChoice(PlantingParameters.Layout,
            () => EnumText.Humanise(region.HedgeLayout),
            v => { if (EnumText.TryParse<HedgeLayout>(v, out var layout)) region.HedgeLayout = layout; },
            EnumText.Choices<HedgeLayout>());
        yield return ParameterValue.ReadOnly(PlantingParameters.Count, () => (double)Count(region));
        yield return ParameterValue.BindValidated(PlantingParameters.Height, () => Height(region), (double v) =>
        {
            if (!double.IsFinite(v) || v < 300 || v > 8000) return false;
            region.HedgeHeight = v;
            return true;
        });
        yield return ParameterValue.ReadOnly(PlantingParameters.Length, () => Length(region));
    }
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
