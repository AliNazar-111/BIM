using System.Globalization;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A cross laminated timber panel (round 240): lamellas - boards edge to edge - glued in layers each square across the last, so many thick,
/// its outer layers running the way a floor spans or up a wall (BS EN 16351). Panels are made so wide and laid side by side across a floor's span;
/// a floor or wall type's layer marked as of them is as thick as they are. An outer layer of two boards glued the same way is one thicker layer.
/// </summary>
public sealed class CltType : ElementType
{
    /// <summary>The lamellas' strength classes it may be made of, BS EN 338.</summary>
    public static readonly IReadOnlyList<string> Grades = new[] { "C24", "C16" };

    public CltType(string name) : base(name)
    {
    }

    public override BuiltInCategory Category => BuiltInCategory.Profiles;

    /// <summary>Its layers' thicknesses, mm, from its top or outer face: the first, third and fifth along it, the second and fourth across.</summary>
    public List<double> Lamellas { get; set; } = new() { 40, 20, 40, 20, 40 };

    /// <summary>How wide a panel is made, mm: laid side by side across a floor's span.</summary>
    public double Width { get; set; } = 2400;

    /// <summary>The lamellas' strength class.</summary>
    public string Grade { get; set; } = "C24";

    /// <summary>
    /// Its cross layers' rolling shear strength fr,k and modulus GR, N/mm²: the maker's European Technical Assessment's, 0.7 to 1.25 and about 50;
    /// 1.0 and 50 are taken until a maker's are put in.
    /// </summary>
    public double RollingShear { get; set; } = 1.0;

    public double RollingModulus { get; set; } = 50;

    /// <summary>How thick a panel is, mm.</summary>
    public double Thickness => Lamellas.Sum();

    /// <summary>Its lamellas' strength class as the checks take it.</summary>
    public TimberGrade TimberGrade => Grade == "C16" ? TimberDesign.C16 : TimberDesign.C24;

    /// <summary>Its layers from its top or outer face, each so thick and whether it runs along the panel.</summary>
    public IReadOnlyList<(double Thickness, bool Along)> Layers => Lamellas.Select((t, i) => (t, i % 2 == 0)).ToList();

    /// <summary>The timber in its layers along it, and across it, mm a square metre.</summary>
    public double Along => Layers.Where(layer => layer.Along).Sum(layer => layer.Thickness);

    public double Across => Layers.Where(layer => !layer.Along).Sum(layer => layer.Thickness);

    /// <summary>Its lay-up as it is written, its layers' thicknesses outer to outer: 40-20-40-20-40.</summary>
    public string LayUp => LayUpText(Lamellas);

    public static string LayUpText(IEnumerable<double> lamellas) => string.Join("-", lamellas.Select(t => t.ToString("0.#", CultureInfo.InvariantCulture)));

    /// <summary>A lay-up as written - thicknesses between dashes, spaces or commas - or null where it is not numbers.</summary>
    public static List<double>? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var parts = text.Split(new[] { '-', ' ', ',', '/' }, StringSplitOptions.RemoveEmptyEntries);
        var lamellas = new List<double>();
        foreach (var part in parts)
        {
            if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var t) || !double.IsFinite(t)) return null;
            lamellas.Add(t);
        }

        return lamellas;
    }

    /// <summary>
    /// Why a panel of these layers and this width could not be made or checked, or null where it can: three layers or five - BS EN 1995-1-1 Annex B
    /// takes a section of two parts or three, its lengthwise layers - each 10 to 90 mm, an outer layer of two boards as one; 600 to 3500 wide.
    /// </summary>
    public static string? Unmade(IReadOnlyList<double> lamellas, double width) =>
        lamellas.Count is not (3 or 5) ? "A CLT panel here has three layers or five, an outer layer of two boards the same way as one."
        : lamellas.Any(t => !double.IsFinite(t) || t < 10 || t > 90) ? "Each of its layers is between 10 and 90 mm thick."
        : !double.IsFinite(width) || width < 600 || width > 3500 ? "A CLT panel is made between 600 and 3500 mm wide."
        : null;

    public CltType Duplicate(string name) => WithCommonOf(new CltType(name)
    {
        Lamellas = Lamellas.ToList(), Width = Width, Grade = Grade, RollingShear = RollingShear, RollingModulus = RollingModulus
    });

    public override IEnumerable<ParameterValue> GetTypeParameters(BimDocument? document = null)
    {
        bool Within(double v, double least, double most, Action apply)
        {
            if (!double.IsFinite(v) || v < least || v > most) return false;
            apply();
            return true;
        }

        // The CLT layer of each floor and wall type made of it is as thick as it is, so it follows - and back again on undo, which sets this the same way.
        yield return ParameterValue.BindValidated<string>(CltTypeParameters.LayUp, () => LayUp, v =>
        {
            if (Parse(v) is not { } lamellas || Unmade(lamellas, Width) is not null) return false;
            Lamellas = lamellas;
            if (document is null) return true;
            foreach (var type in Clts.UsedBy(document, this))
            foreach (var layer in Clts.StructureOf(type).Layers.Where(layer => layer.PanelTypeId == Id)) layer.Thickness = Thickness;
            return true;
        });
        yield return ParameterValue.BindValidated<double>(CltTypeParameters.Width, () => Width, v => Unmade(Lamellas, v) is null && Within(v, 600, 3500, () => Width = v));
        yield return ParameterValue.BindChoice(CltTypeParameters.Grade, () => Grade, v => { if (Grades.Contains(v)) Grade = v; }, Grades.ToArray());
        yield return ParameterValue.BindValidated<double>(CltTypeParameters.RollingShear, () => RollingShear, v => Within(v, 0.5, 2.0, () => RollingShear = v));
        yield return ParameterValue.BindValidated<double>(CltTypeParameters.RollingModulus, () => RollingModulus, v => Within(v, 20, 200, () => RollingModulus = v));
        yield return ParameterValue.ReadOnly(CltTypeParameters.Thickness, () => Thickness);
        yield return ParameterValue.ReadOnly(CltTypeParameters.Layers, () => Lamellas.Count);
        yield return ParameterValue.ReadOnly(CltTypeParameters.Along, () => Along);
        foreach (var parameter in GetCommonTypeParameters()) yield return parameter;
    }

    /// <summary>
    /// The panels a project starts with, of C24 lamellas, 2.4 m wide: 100 and 120 in three layers for walls; 140, 160 and 200 in five; and 240 in
    /// five, its outer layers each two 40 mm boards together. A maker's own lay-ups and strengths to be put in.
    /// </summary>
    public static IReadOnlyList<CltType> Library()
    {
        CltType Panel(string mark, params double[] lamellas) => new($"CLT {lamellas.Sum():0}, {lamellas.Length} layers {LayUpText(lamellas)}")
        {
            Lamellas = lamellas.ToList(), TypeMark = mark,
            Description = $"Cross laminated timber panel, {lamellas.Sum():0} mm in {lamellas.Length} layers of C24 lamellas, {LayUpText(lamellas)}"
        };

        return new[]
        {
            Panel("CLT100", 30, 40, 30),
            Panel("CLT120", 40, 40, 40),
            Panel("CLT140", 40, 20, 20, 20, 40),
            Panel("CLT160", 40, 20, 40, 20, 40),
            Panel("CLT200", 40, 40, 40, 40, 40),
            Panel("CLT240", 80, 20, 40, 20, 80)
        };
    }
}

public static class CltTypeParameters
{
    public static readonly ParameterDefinition LayUp = new("Lay-up (mm)", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Width = new("Panel Width", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Grade = new("Lamella Strength Class", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition RollingShear = new("Rolling Shear Strength fr,k (N/mm²)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition RollingModulus = new("Rolling Shear Modulus GR (N/mm²)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition Thickness = new("Panel Thickness", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Layers = new("Layers", ParameterDataType.Integer, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Along = new("Lengthwise Timber", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Structural);

    /// <summary>On a floor or wall type made of CLT: which panels.</summary>
    public static readonly ParameterDefinition Panels = new("CLT Panels", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Structural);
}

/// <summary>
/// CLT floors and walls (round 240): which layer of a build-up is of CLT panels, where a floor's panels lie - side by side across its span, as
/// hollowcore units are - and the panels, floors and walls a project starts with.
/// </summary>
public static class Clts
{
    /// <summary>A layer's panels, where it is of them and their type is in the project.</summary>
    public static CltType? Of(BimDocument document, MaterialLayer layer) =>
        layer.PanelTypeId == Guid.Empty ? null : document.FindType<CltType>(layer.PanelTypeId);

    /// <summary>A build-up's CLT layer - the first - its place in the build-up, and its panels; null where it has none.</summary>
    public static (int Index, MaterialLayer Layer, CltType Panel)? In(BimDocument document, CompoundStructure structure)
    {
        for (var i = 0; i < structure.Layers.Count; i++)
            if (Of(document, structure.Layers[i]) is { } panel)
                return (i, structure.Layers[i], panel);
        return null;
    }

    /// <summary>A floor's CLT layer, where its type has one.</summary>
    public static (int Index, MaterialLayer Layer, CltType Panel)? In(BimDocument document, Slab slab) =>
        slab is Floor && document.FindType<SlabType>(slab.TypeId) is { } type ? In(document, type.Structure) : null;

    /// <summary>A wall's CLT layer, where its type has one.</summary>
    public static (int Index, MaterialLayer Layer, CltType Panel)? In(BimDocument document, Wall wall) =>
        document.GetWallType(wall) is { } type ? In(document, type.Structure) : null;

    /// <summary>A floor or wall type's build-up.</summary>
    public static CompoundStructure StructureOf(ElementType type) => type switch
    {
        SlabType slab => slab.Structure,
        WallType wall => wall.Structure,
        _ => new CompoundStructure()
    };

    /// <summary>The floor and wall types made of a panel: a panel is used through them, not placed.</summary>
    public static IReadOnlyList<ElementType> UsedBy(BimDocument document, CltType panel) =>
        document.ElementTypes.Where(type => type is SlabType or WallType && StructureOf(type).Layers.Any(layer => layer.PanelTypeId == panel.Id)).ToList();

    /// <summary>Where a floor's panels lie: side by side across the way it spans from its edge, each a panel wide and the last cut to what is left.</summary>
    public static IReadOnlyList<HollowcorePlank> Panels(Slab floor, CltType panel, IReadOnlyList<IReadOnlyList<Point2D>>? pieces = null) => Hollowcores.Planks(floor, panel.Width, pieces);

    /// <summary>The joints between a floor's panels on plan.</summary>
    public static IReadOnlyList<(Point2D From, Point2D To)> Joints(Slab floor, CltType panel) => Hollowcores.Joints(floor, panel.Width);

    /// <summary>A wall's panels standing side by side along it, each a panel wide and the last cut to what is left: their widths, mm.</summary>
    public static IReadOnlyList<double> WallPanels(double length, CltType panel)
    {
        var widths = new List<double>();
        for (var at = 0.0; at < length - 50; at += panel.Width) widths.Add(Math.Min(panel.Width, length - at));
        return widths;
    }

    /// <summary>
    /// The library's CLT floors: 160 mm panels under a 50 mm screed, their soffit bare; 200 under 65 of screed with a 15 mm plasterboard ceiling
    /// fixed to them; 240 under 50 of screed.
    /// </summary>
    public static IReadOnlyList<FloorType> FloorLibrary(IReadOnlyList<CltType> panels, Guid timber, Guid screed, Guid plasterboard)
    {
        FloorType Floor(string name, string mark, string mark2, double over, double ceiling)
        {
            var panel = panels.First(each => each.TypeMark == mark2);
            var layers = new List<MaterialLayer>
            {
                new(LayerFunction.Finish1, screed, over),
                new(LayerFunction.Structure, timber, panel.Thickness) { PanelTypeId = panel.Id }
            };
            if (ceiling > 0) layers.Add(new MaterialLayer(LayerFunction.Finish2, plasterboard, ceiling));
            return new FloorType(name, new CompoundStructure(layers.ToArray()))
            {
                TypeMark = mark, AssemblyCode = "B1010", Function = SlabFunction.Structural, FireRating = FireRatings.NotRated, CoarseScaleFillColour = ColourRgb.FromHex("C9A878"),
                Description = $"{panel.Name} panels under a {over:0} mm screed{(ceiling > 0 ? $", a {ceiling:0} mm plasterboard ceiling fixed under them" : ", their soffit bare")}"
            };
        }

        return new[]
        {
            Floor("Floor - CLT 160mm with 50mm Screed", "CL1", "CLT160", 50, 0),
            Floor("Floor - CLT 200mm with 65mm Screed and Plasterboard Ceiling", "CL2", "CLT200", 65, 15),
            Floor("Floor - CLT 240mm with 50mm Screed", "CL3", "CLT240", 50, 0)
        };
    }

    /// <summary>The library's CLT walls: 100 mm panels bare both faces, and 120 lined with 12.5 mm plasterboard both faces.</summary>
    public static IReadOnlyList<WallType> WallLibrary(IReadOnlyList<CltType> panels, Guid timber, Guid plasterboard)
    {
        var (bare, lined) = (panels.First(each => each.TypeMark == "CLT100"), panels.First(each => each.TypeMark == "CLT120"));
        return new[]
        {
            new WallType("CLT Wall - 100mm", new CompoundStructure(new MaterialLayer(LayerFunction.Structure, timber, bare.Thickness) { PanelTypeId = bare.Id }))
            {
                Function = WallFunction.Interior, TypeMark = "CLW1", AssemblyCode = "B2010", FireRating = FireRatings.NotRated, CoarseScaleFillColour = ColourRgb.FromHex("C9A878"),
                Description = $"{bare.Name} panels, both faces bare"
            },
            new WallType("CLT Wall - 120mm Lined Both Faces 145mm", new CompoundStructure(
                new MaterialLayer(LayerFunction.Finish2, plasterboard, 12.5),
                new MaterialLayer(LayerFunction.Structure, timber, lined.Thickness) { PanelTypeId = lined.Id },
                new MaterialLayer(LayerFunction.Finish2, plasterboard, 12.5)))
            {
                Function = WallFunction.Interior, TypeMark = "CLW2", AssemblyCode = "B2010", FireRating = FireRatings.NotRated, CoarseScaleFillColour = ColourRgb.FromHex("C9A878"), WrapAtEnds = WallWrapping.Exterior,
                Description = $"{lined.Name} panels lined with 12.5 mm plasterboard both faces"
            }
        };
    }

    /// <summary>
    /// The CLT panels, floors and walls a project is given - new, or saved before it had them: cross laminated timber, a sand and cement screed and
    /// gypsum plasterboard as the project has them, or added.
    /// </summary>
    public static void AddLibrary(BimDocument document)
    {
        Material Find(string name, Func<Material> make)
        {
            if (document.Materials.FirstOrDefault(material => material.Name == name) is { } found) return found;
            var made = make();
            document.AddMaterial(made);
            return made;
        }

        var timber = Find("Cross Laminated Timber", () => new Material("Cross Laminated Timber")
        {
            Density = 470, ThermalConductivity = 0.12, SurfaceColour = ColourRgb.FromHex("D9C49A"), CutColour = ColourRgb.FromHex("C9AE80"), CostPerCubicMetre = 950m,
            ReactionToFire = "D-s2, d0"
        });
        var screed = Find("Sand and Cement Screed", () => new Material("Sand and Cement Screed")
        {
            Density = 2000, ThermalConductivity = 1.4, SurfaceColour = ColourRgb.FromHex("B5B1A8"), CutColour = ColourRgb.FromHex("A5A198"), CostPerCubicMetre = 130m
        });
        var plasterboard = Find("Gypsum Plasterboard", () => new Material("Gypsum Plasterboard")
        {
            Density = 800, ThermalConductivity = 0.25, SurfaceColour = ColourRgb.FromHex("E4E0D6"), CutColour = ColourRgb.FromHex("D4D0C6"), CostPerCubicMetre = 160m
        });

        var panels = CltType.Library();
        foreach (var panel in panels) document.AddType(panel);
        foreach (var floor in FloorLibrary(panels, timber.Id, screed.Id, plasterboard.Id))
            if (document.ElementTypes.All(type => type.Name != floor.Name))
                document.AddType(floor);
        foreach (var wall in WallLibrary(panels, timber.Id, plasterboard.Id))
            if (document.ElementTypes.All(type => type.Name != wall.Name))
                document.AddType(wall);
    }
}
