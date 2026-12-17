using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A precast prestressed hollowcore unit (round 239): a plank of strong concrete so deep and so wide, extruded on a long bed, its round cores
/// running its length at mid-depth and its strands - seven-wire, pulled tight along the bed before it is cast and cut free once the concrete is
/// strong enough - in its webs near its soffit (BS EN 1168). Laid side by side the way a floor spans, their joints grouted, they are the layer of a
/// floor type marked as its units, as thick as they are deep.
/// </summary>
public sealed class HollowcoreType : ElementType
{
    /// <summary>The strands' characteristic tensile strength fpk and 0.1% proof stress fp0.1k, N/mm² - Y1860S7 - and their modulus Ep (BS EN 1992-1-1 3.3.6(3)).</summary>
    public const double TensileStrength = 1860, ProofStress = 1600, StrandModulus = 195000;

    /// <summary>The seven-wire strands sold, their nominal diameter, mm, and steel area, mm² (BS 5896 Table 6).</summary>
    public static readonly IReadOnlyList<(double Diameter, double Area)> StrandSizes = new[] { (9.3, 52.0), (11.0, 71.0), (12.5, 93.0), (12.9, 100.0), (15.2, 139.0), (15.7, 150.0) };

    public HollowcoreType(string name) : base(name)
    {
    }

    public override BuiltInCategory Category => BuiltInCategory.Profiles;

    /// <summary>How deep a unit is, h, mm: the layer's thickness.</summary>
    public double Depth { get; set; } = 200;

    /// <summary>How wide a unit is made, b, mm.</summary>
    public double Width { get; set; } = 1200;

    /// <summary>How many cores run along a unit, evenly across it.</summary>
    public int Cores { get; set; } = 6;

    /// <summary>How wide each core is, round, mm.</summary>
    public double CoreDiameter { get; set; } = 140;

    /// <summary>How many strands a unit has, in its webs.</summary>
    public int Strands { get; set; } = 7;

    /// <summary>Their nominal diameter, mm: one of the sizes sold.</summary>
    public double StrandDiameter { get; set; } = 12.5;

    /// <summary>How high their middles are over the soffit, mm: their axis distance, a.</summary>
    public double StrandHeight { get; set; } = 40;

    /// <summary>The concrete's characteristic cylinder strength fck, N/mm², and what it has reached when the strands are cut free, fck(t).</summary>
    public double Strength { get; set; } = 45;

    public double TransferStrength { get; set; } = 30;

    /// <summary>The stress in the strands just after they are cut free, σpm0, N/mm², and how much of it is lost after - creep, shrinkage, relaxation - as a percentage.</summary>
    public double Prestress { get; set; } = 1250;

    public double Losses { get; set; } = 15;

    /// <summary>How far a unit's end sits on what carries it, mm.</summary>
    public double Bearing { get; set; } = 75;

    /// <summary>One strand's steel area, mm².</summary>
    public double StrandArea => StrandSizes.FirstOrDefault(size => Math.Abs(size.Diameter - StrandDiameter) < 0.05) is { Area: > 0 } sold ? sold.Area : 0.75 * Math.PI * StrandDiameter * StrandDiameter / 4;

    /// <summary>A unit's prestressing steel, Ap, mm².</summary>
    public double SteelArea => Strands * StrandArea;

    /// <summary>The area of its cores, mm².</summary>
    public double CoreArea => Cores * Math.PI * CoreDiameter * CoreDiameter / 4;

    /// <summary>A unit's concrete across it, A, mm².</summary>
    public double Area => Width * Depth - CoreArea;

    /// <summary>How much concrete a square metre of it holds, as a depth, mm.</summary>
    public double SolidThickness => Area / Width;

    /// <summary>Its second moment of area about its middle, where its centroid is, mm⁴: the whole, less each core's.</summary>
    public double Inertia => Width * Math.Pow(Depth, 3) / 12 - Cores * Math.PI * Math.Pow(CoreDiameter, 4) / 64;

    /// <summary>Its elastic modulus, top and soffit alike, mm³.</summary>
    public double Modulus => Inertia / (Depth / 2);

    /// <summary>The first moment of area over its centroid about it, S, mm³: the top half, less each core's half - d³/12.</summary>
    public double FirstMoment => Width * Depth * Depth / 8 - Cores * Math.Pow(CoreDiameter, 3) / 12;

    /// <summary>How wide its webs are together at its centroid, bw, mm.</summary>
    public double WebWidth => Width - Cores * CoreDiameter;

    /// <summary>How far its strands are under its centroid, e, mm.</summary>
    public double Eccentricity => Depth / 2 - StrandHeight;

    /// <summary>Where the middle of each core is across a unit, from its edge, mm.</summary>
    public IReadOnlyList<double> CoreCentres => Enumerable.Range(0, Cores).Select(i => (i + 0.5) * Width / Cores).ToList();

    /// <summary>What a square metre of it weighs, kN, concrete of so much a cubic metre.</summary>
    public double WeightOf(double density) => SolidThickness / 1000 * density * 9.81 / 1000;

    /// <summary>Why a unit of these sizes could not be made, or null where it can.</summary>
    public static string? Unmade(double depth, double width, int cores, double diameter, double strandHeight, int strands) =>
        depth is < 100 or > 500 ? "A hollowcore unit is between 100 and 500 mm deep."
        : width is < 300 or > 2400 ? "A hollowcore unit is between 300 and 2400 mm wide."
        : cores is < 1 or > 20 ? "A hollowcore unit has between 1 and 20 cores."
        : diameter < 20 || diameter > depth - 50 ? "Its cores are at least 20 mm wide and leave at least 25 mm of concrete over and under them."
        : width / cores - diameter < 25 ? "Its webs between the cores are at least 25 mm wide."
        : strands is < 1 or > 40 ? "A hollowcore unit has between 1 and 40 strands."
        : strandHeight < 20 || strandHeight > depth / 2 - 10 ? "Its strands are at least 20 mm over its soffit and under its middle."
        : null;

    public HollowcoreType Duplicate(string name) => WithCommonOf(new HollowcoreType(name)
    {
        Depth = Depth, Width = Width, Cores = Cores, CoreDiameter = CoreDiameter, Strands = Strands, StrandDiameter = StrandDiameter, StrandHeight = StrandHeight,
        Strength = Strength, TransferStrength = TransferStrength, Prestress = Prestress, Losses = Losses, Bearing = Bearing
    });

    /// <summary>A strand size as it is picked.</summary>
    public static string StrandText(double diameter) =>
        $"{diameter.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} mm, {StrandSizes.FirstOrDefault(size => Math.Abs(size.Diameter - diameter) < 0.05).Area:0} mm²";

    public override IEnumerable<ParameterValue> GetTypeParameters(BimDocument? document = null)
    {
        bool Shape(double depth, double width, int cores, double diameter, double height, int strands, Action apply)
        {
            if (!double.IsFinite(depth + width + diameter + height) || Unmade(depth, width, cores, diameter, height, strands) is not null) return false;
            apply();
            return true;
        }

        bool Within(double v, double least, double most, Action apply)
        {
            if (!double.IsFinite(v) || v < least || v > most) return false;
            apply();
            return true;
        }

        // The unit layer of each floor type laid of it is as thick as it is deep, so it follows - and back again on undo, which sets this the same way.
        yield return ParameterValue.BindValidated<double>(HollowcoreTypeParameters.Depth, () => Depth, v => Shape(v, Width, Cores, CoreDiameter, StrandHeight, Strands, () =>
        {
            Depth = v;
            if (document is null) return;
            foreach (var type in Hollowcores.UsedBy(document, this))
            foreach (var layer in type.Structure.Layers.Where(layer => layer.UnitTypeId == Id)) layer.Thickness = v;
        }));
        yield return ParameterValue.BindValidated<double>(HollowcoreTypeParameters.Width, () => Width, v => Shape(Depth, v, Cores, CoreDiameter, StrandHeight, Strands, () => Width = v));
        yield return ParameterValue.BindValidated<int>(HollowcoreTypeParameters.Cores, () => Cores, v => Shape(Depth, Width, v, CoreDiameter, StrandHeight, Strands, () => Cores = v));
        yield return ParameterValue.BindValidated<double>(HollowcoreTypeParameters.CoreDiameter, () => CoreDiameter, v => Shape(Depth, Width, Cores, v, StrandHeight, Strands, () => CoreDiameter = v));
        yield return ParameterValue.BindValidated<int>(HollowcoreTypeParameters.Strands, () => Strands, v => Shape(Depth, Width, Cores, CoreDiameter, StrandHeight, v, () => Strands = v));
        yield return ParameterValue.BindChoice(HollowcoreTypeParameters.Strand, () => StrandText(StrandDiameter),
            v => { if (StrandSizes.FirstOrDefault(size => StrandText(size.Diameter) == v) is { Area: > 0 } sold) StrandDiameter = sold.Diameter; },
            StrandSizes.Select(size => StrandText(size.Diameter)).ToArray());
        yield return ParameterValue.BindValidated<double>(HollowcoreTypeParameters.StrandHeight, () => StrandHeight, v => Shape(Depth, Width, Cores, CoreDiameter, v, Strands, () => StrandHeight = v));
        yield return ParameterValue.BindValidated<double>(HollowcoreTypeParameters.Strength, () => Strength, v => Within(v, Math.Max(25, TransferStrength), 70, () => Strength = v));
        yield return ParameterValue.BindValidated<double>(HollowcoreTypeParameters.TransferStrength, () => TransferStrength, v => Within(v, 15, Strength, () => TransferStrength = v));

        // At most what the strands may be pulled to, the lesser of 0.8 fpk and 0.9 fp0.1k (5.10.2.1(1), the UK National Annex's k1 and k2).
        yield return ParameterValue.BindValidated<double>(HollowcoreTypeParameters.Prestress, () => Prestress, v => Within(v, 500, Math.Min(0.8 * TensileStrength, 0.9 * ProofStress), () => Prestress = v));
        yield return ParameterValue.BindValidated<double>(HollowcoreTypeParameters.Losses, () => Losses, v => Within(v, 0, 40, () => Losses = v));
        yield return ParameterValue.BindValidated<double>(HollowcoreTypeParameters.Bearing, () => Bearing, v => Within(v, 40, 300, () => Bearing = v));

        yield return ParameterValue.ReadOnly(HollowcoreTypeParameters.SteelArea, () => Math.Round(SteelArea));
        yield return ParameterValue.ReadOnly(HollowcoreTypeParameters.Solid, () => Math.Round(SolidThickness / 1000, 4));
        yield return ParameterValue.ReadOnly(HollowcoreTypeParameters.Weight, () => Math.Round(WeightOf(2400), 2));
        yield return ParameterValue.ReadOnly(HollowcoreTypeParameters.Inertia, () => Math.Round(Inertia / 1e4));
        foreach (var parameter in GetCommonTypeParameters()) yield return parameter;
    }

    /// <summary>
    /// The units a project starts with, as such units are commonly made - 1200 wide, of C45/55, their strands cut free at 30 N/mm²: 150 deep with
    /// seven cores of 100 and seven 9.3 mm strands, 200 with six of 140 and seven 12.5s, 250 with five of 180 and nine 12.5s, 300 with four of 220
    /// and ten 12.5s; and, in a US project's sizes, an 8 in unit 4 ft wide. A maker's own to be put in.
    /// </summary>
    public static IReadOnlyList<HollowcoreType> Library()
    {
        HollowcoreType Unit(string name, string mark, double depth, double width, int cores, double diameter, int strands, double strand, double height) => new(name)
        {
            Depth = depth, Width = width, Cores = cores, CoreDiameter = diameter, Strands = strands, StrandDiameter = strand, StrandHeight = height, TypeMark = mark,
            Description = $"Prestressed hollowcore unit, {depth:0} mm deep and {width:0} wide, {cores} cores, {strands} strands of {strand:0.0} mm"
        };

        const double inch = 25.4;
        return new[]
        {
            Unit("Hollowcore 150 x 1200", "HC150", 150, 1200, 7, 100, 7, 9.3, 35),
            Unit("Hollowcore 200 x 1200", "HC200", 200, 1200, 6, 140, 7, 12.5, 40),
            Unit("Hollowcore 250 x 1200", "HC250", 250, 1200, 5, 180, 9, 12.5, 40),
            Unit("Hollowcore 300 x 1200", "HC300", 300, 1200, 4, 220, 10, 12.5, 45),
            Unit("Hollowcore 8 in x 4 ft", "HC8", 8 * inch, 48 * inch, 6, 5.5 * inch, 7, 12.5, 1.75 * inch)
        };
    }
}

public static class HollowcoreTypeParameters
{
    public static readonly ParameterDefinition Depth = new("Unit Depth", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Width = new("Unit Width", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Cores = new("Cores", ParameterDataType.Integer, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition CoreDiameter = new("Core Diameter", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Strands = new("Strands", ParameterDataType.Integer, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition Strand = new("Strand Size", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition StrandHeight = new("Strand Axis Distance", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition Strength = new("Concrete Strength fck (N/mm²)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition TransferStrength = new("Strength at Transfer fck(t) (N/mm²)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition Prestress = new("Prestress after Transfer (N/mm²)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition Losses = new("Losses after Transfer (%)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition Bearing = new("Bearing Length", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition SteelArea = new("Prestressing Steel a Unit (mm²)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition Solid = new("Concrete (m³/m²)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Weight = new("Self-weight (kN/m²)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition Inertia = new("Second Moment of Area a Unit (cm⁴)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);

    /// <summary>On a floor type laid of units: which they are.</summary>
    public static readonly ParameterDefinition Units = new("Hollowcore Units", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Structural);
}

/// <summary>A hollowcore unit laid in a floor: how far across the floor its edge is, mm, how wide it is - a whole unit, or one sawn narrower to fit - and the stretches along it the floor covers.</summary>
public readonly record struct HollowcorePlank(double Across, double Width, IReadOnlyList<(double From, double To)> Stretches);

/// <summary>
/// Hollowcore floors (round 239): which layer of a build-up is laid of units, what over it is a structural topping, where the units lie under a
/// floor - side by side the way it spans - and the units and floors a project starts with.
/// </summary>
public static class Hollowcores
{
    /// <summary>A layer's units, where it is laid of them and their type is in the project.</summary>
    public static HollowcoreType? Of(BimDocument document, MaterialLayer layer) =>
        layer.UnitTypeId == Guid.Empty ? null : document.FindType<HollowcoreType>(layer.UnitTypeId);

    /// <summary>A build-up's unit layer - the first - its place in the build-up, and its units; null where it has none.</summary>
    public static (int Index, MaterialLayer Layer, HollowcoreType Unit)? In(BimDocument document, CompoundStructure structure)
    {
        for (var i = 0; i < structure.Layers.Count; i++)
            if (Of(document, structure.Layers[i]) is { } unit)
                return (i, structure.Layers[i], unit);
        return null;
    }

    /// <summary>A floor's unit layer, where its type has one.</summary>
    public static (int Index, MaterialLayer Layer, HollowcoreType Unit)? In(BimDocument document, Slab slab) =>
        slab is Floor && document.FindType<SlabType>(slab.TypeId) is { } type ? In(document, type.Structure) : null;

    /// <summary>
    /// The structural topping over a unit layer: the first layer over it with thickness, where it is a structure layer of concrete cast on the
    /// units; none where what is over them is a screed or a finish, or nothing.
    /// </summary>
    public static MaterialLayer? ToppingOf(BimDocument document, CompoundStructure structure, int index)
    {
        for (var i = index - 1; i >= 0; i--)
        {
            var layer = structure.Layers[i];
            if (layer.Thickness <= 0) continue;
            return layer.Function == LayerFunction.Structure && layer.UnitTypeId == Guid.Empty && layer.DeckTypeId == Guid.Empty
                   && AnalyticalModel.MaterialOf(document, document.FindMaterial(layer.MaterialId)).Kind == AnalyticalMaterialKind.Concrete ? layer : null;
        }

        return null;
    }

    /// <summary>The floor types laid of a unit: a unit is used through them, not placed.</summary>
    public static IReadOnlyList<SlabType> UsedBy(BimDocument document, HollowcoreType unit) =>
        document.ElementTypes.OfType<SlabType>().Where(type => type.Structure.Layers.Any(layer => layer.UnitTypeId == unit.Id)).ToList();

    /// <summary>
    /// Where a floor's units lie: side by side across the way it spans from its edge, each a unit wide and the last sawn to what is left - each the
    /// stretches along it where the floor covers its whole width, less the holes in it.
    /// </summary>
    public static IReadOnlyList<HollowcorePlank> Planks(Slab floor, HollowcoreType unit, IReadOnlyList<IReadOnlyList<Point2D>>? pieces = null) => Planks(floor, unit.Width, pieces);

    /// <summary>Where a floor's planks or panels so wide lie, as <see cref="Planks(Slab, HollowcoreType, IReadOnlyList{IReadOnlyList{Point2D}}?)"/>: CLT panels are laid so too (round 240).</summary>
    public static IReadOnlyList<HollowcorePlank> Planks(Slab floor, double made, IReadOnlyList<IReadOnlyList<Point2D>>? pieces = null)
    {
        var (along, across) = Decks.Ways(floor);
        var loops = pieces ?? new[] { floor.Boundary };
        var holes = pieces is null ? floor.Holes : Array.Empty<IReadOnlyList<Point2D>>();
        var all = loops.Concat(holes).Where(loop => loop.Count >= 3).ToList();
        if (all.Count == 0 || made < 1) return Array.Empty<HollowcorePlank>();
        var (low, high) = (all.SelectMany(loop => loop).Min(p => Decks.V(p, across)), all.SelectMany(loop => loop).Max(p => Decks.V(p, across)));
        var planks = new List<HollowcorePlank>();
        for (var v = low; v < high - 50; v += made)
        {
            var width = Math.Min(made, high - v);
            var stretches = Decks.Inside(all, along, across, v + width / 2);
            foreach (var edge in new[] { v + 1, v + width - 1 })
                stretches = Decks.Overlap(stretches, Decks.Inside(all, along, across, edge));
            stretches = stretches.Where(each => each.To - each.From >= 100).ToList();
            if (stretches.Count > 0) planks.Add(new HollowcorePlank(v, width, stretches));
        }

        return planks;
    }

    /// <summary>The joints between a floor's units on plan: a line along each unit's edge after the first, over the stretches it lies.</summary>
    public static IReadOnlyList<(Point2D From, Point2D To)> Joints(Slab floor, HollowcoreType unit) => Joints(floor, unit.Width);

    /// <summary>The joints between a floor's planks or panels so wide on plan.</summary>
    public static IReadOnlyList<(Point2D From, Point2D To)> Joints(Slab floor, double made)
    {
        var (along, across) = Decks.Ways(floor);
        var origin = new Point2D(0, 0);
        return Planks(floor, made).Skip(1).SelectMany(plank => plank.Stretches.Select(stretch =>
            (origin + along * stretch.From + across * plank.Across, origin + along * stretch.To + across * plank.Across))).ToList();
    }

    /// <summary>A core as a section cuts it square, round its middle, so many points round.</summary>
    public static IReadOnlyList<(double X, double Y)> Circle(double x, double y, double radius, int points = 24) =>
        Enumerable.Range(0, points).Select(i => (x + radius * Math.Cos(2 * Math.PI * i / points), y + radius * Math.Sin(2 * Math.PI * i / points))).ToList();

    /// <summary>
    /// The library's hollowcore floors: 150 mm units under a 50 mm screed, 200 under a 75 mm structural topping, 250 under a 65 mm screed, 300 under
    /// a 75 mm topping; and the 8 in unit under a 2 in topping in a US project's sizes.
    /// </summary>
    public static IReadOnlyList<FloorType> FloorLibrary(IReadOnlyList<HollowcoreType> units, Guid precast, Guid concrete, Guid screed)
    {
        FloorType Floor(string name, string mark, string unitName, double over, bool topping, string fire)
        {
            var unit = units.First(each => each.Name == unitName);
            var layer = new MaterialLayer(LayerFunction.Structure, precast, unit.Depth) { UnitTypeId = unit.Id };
            var top = topping ? new MaterialLayer(LayerFunction.Structure, concrete, over) : new MaterialLayer(LayerFunction.Finish1, screed, over);
            return new FloorType(name, new CompoundStructure(top, layer))
            {
                TypeMark = mark, AssemblyCode = "B1010", Function = SlabFunction.Structural, FireRating = fire, CoarseScaleFillColour = ColourRgb.FromHex("9A9A94"),
                Description = topping ? $"{unit.Name} units under concrete cast on them, a structural topping" : $"{unit.Name} units under a screed"
            };
        }

        const double inch = 25.4;
        return new[]
        {
            Floor("Floor - Hollowcore 150mm with 50mm Screed", "PC1", "Hollowcore 150 x 1200", 50, false, "60 min"),
            Floor("Floor - Hollowcore 200mm with 75mm Structural Topping", "PC2", "Hollowcore 200 x 1200", 75, true, "60 min"),
            Floor("Floor - Hollowcore 250mm with 65mm Screed", "PC3", "Hollowcore 250 x 1200", 65, false, "60 min"),
            Floor("Floor - Hollowcore 300mm with 75mm Structural Topping", "PC4", "Hollowcore 300 x 1200", 75, true, "90 min"),
            Floor("Floor - Hollowcore 8 in with 2 in Topping", "PC5", "Hollowcore 8 in x 4 ft", 2 * inch, true, "1 hr")
        };
    }

    /// <summary>
    /// The hollowcore units and floors a project is given - new, or saved before it had them: precast prestressed concrete, concrete cast in situ
    /// and a sand and cement screed as the project has them, or added.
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

        var precast = Find("Concrete, Precast Prestressed", () => new Material("Concrete, Precast Prestressed")
        {
            Density = 2400, ThermalConductivity = 2.3, SurfaceColour = ColourRgb.FromHex("B3B2AC"), CutColour = ColourRgb.FromHex("A09F99"), CostPerCubicMetre = 420m
        });
        var concrete = Find("Concrete, Cast In Situ", () => new Material("Concrete, Cast In Situ")
        {
            Density = 2400, ThermalConductivity = 2.3, SurfaceColour = ColourRgb.FromHex("9E9E9E"), CutColour = ColourRgb.FromHex("8A8A8A"), CostPerCubicMetre = 120m
        });
        var screed = Find("Sand and Cement Screed", () => new Material("Sand and Cement Screed")
        {
            Density = 2000, ThermalConductivity = 1.4, SurfaceColour = ColourRgb.FromHex("B5B1A8"), CutColour = ColourRgb.FromHex("A5A198"), CostPerCubicMetre = 130m
        });

        var units = HollowcoreType.Library();
        foreach (var unit in units) document.AddType(unit);
        foreach (var floor in FloorLibrary(units, precast.Id, concrete.Id, screed.Id))
            if (document.ElementTypes.All(type => type.Name != floor.Name))
                document.AddType(floor);
    }
}
