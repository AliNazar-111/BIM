using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Mep;

/// <summary>What a pipe is made of - each with its own sizes and its own sizing table in BS EN 806-3.</summary>
public enum PipeMaterial
{
    Copper,
    StainlessSteel,
    PeX,
    GalvanisedSteel,

    /// <summary>PVC-U soil, waste and drain pipe (BS EN 1329 above the ground, BS EN 1401 below it): for drainage, not water.</summary>
    PvcU,

    /// <summary>Copper tube to ASTM B88, Type L, in the US's copper tube sizes - 1/2", 3/4", 1" - sized by the IRC.</summary>
    CopperTypeL,

    /// <summary>PEX tubing to ASTM F876 in copper tube sizes, SDR 9 - the same outside as Type L copper, its wall thicker.</summary>
    PexCts,

    /// <summary>PVC drain, waste and vent pipe to ASTM D2665, Schedule 40, in the US's nominal inches: for drainage, not water.</summary>
    PvcDwv,

    /// <summary>Black steel pipe to ASTM A53, Schedule 40, in the US's nominal inches - threaded and malleable-iron fitted: for gas, not water.</summary>
    SteelSchedule40
}

public static class PipeMaterials
{
    /// <summary>What a US material is - Type L copper copper, CTS PEX PE-X - for what goes by the material rather than its sizes: its roughness, its fire-stopping, its supports.</summary>
    public static PipeMaterial Like(this PipeMaterial material) => material switch
    {
        PipeMaterial.CopperTypeL => PipeMaterial.Copper,
        PipeMaterial.PexCts => PipeMaterial.PeX,
        PipeMaterial.PvcDwv => PipeMaterial.PvcU,
        PipeMaterial.SteelSchedule40 => PipeMaterial.GalvanisedSteel,
        _ => material
    };

    /// <summary>Whether it comes in the US's copper tube sizes, named by their nominal inches.</summary>
    public static bool IsCts(this PipeMaterial material) => material is PipeMaterial.CopperTypeL or PipeMaterial.PexCts;
}

/// <summary>A size a pipe is made in: its name, its outside diameter and wall, and its bore - what the water flows through.</summary>
public sealed record PipeSize(string Name, double Outside, double Inside);

/// <summary>
/// One column of BS EN 806-3's Table 3: a pipe size, the most loading units it carries, the most
/// any one draw-off on it may have, and how long it may be - where the table limits them.
/// </summary>
public sealed record PipeSizingColumn(PipeSize Size, int MaxLoad, int? Highest, double? MaxLength);

/// <summary>
/// Pipe sizes and how they are chosen, by BS EN 806-3's simplified method: each draw-off's
/// loading units (Table 2: a washbasin, a WC cistern 1; a kitchen sink, a shower, a washing
/// machine or dishwasher 2; a domestic bath 4; one unit is 0.1 l/s), added up from the last
/// draw-off back toward the supply, and the pipe each section needs read off Table 3 for the
/// material - which takes in how many draw-offs run at once, and keeps the water to 2 m/s in the
/// mains and risers and 4 m/s in the pipes to single fittings.
/// </summary>
public static class PipeSizes
{
    private static PipeSize Size(string name, double outside, double inside) => new(name, outside, inside);

    private static readonly PipeSize[] CopperSizes =
    {
        Size("12 x 1.0", 12, 10.0), Size("15 x 1.0", 15, 13.0), Size("18 x 1.0", 18, 16.0), Size("22 x 1.0", 22, 20.0), Size("28 x 1.5", 28, 25),
        Size("35 x 1.5", 35, 32), Size("42 x 1.5", 42, 39), Size("54 x 2.0", 54, 50), Size("76.1 x 2.0", 76.1, 72.1)
    };

    private static readonly PipeSize[] StainlessSizes =
    {
        Size("15 x 1.0", 15, 13.0), Size("18 x 1.0", 18, 16.0), Size("22 x 1.0", 22, 19.6), Size("28 x 1.2", 28, 25.6), Size("35 x 1.5", 35, 32),
        Size("42 x 1.5", 42, 39), Size("54 x 1.5", 54, 51), Size("76.1 x 2.0", 76.1, 72.1)
    };

    private static readonly PipeSize[] PeXSizes =
    {
        Size("12 x 1.7", 12, 8.4), Size("16 x 2.2", 16, 11.6), Size("20 x 2.8", 20, 14.4), Size("25 x 3.5", 25, 18.0), Size("32 x 4.4", 32, 23.2),
        Size("40 x 5.5", 40, 29), Size("50 x 6.9", 50, 36.2), Size("63 x 8.6", 63, 45.6)
    };

    private static readonly PipeSize[] SteelSizes =
    {
        Size("DN 15", 21.3, 16.0), Size("DN 20", 26.9, 21.6), Size("DN 25", 33.7, 27.2), Size("DN 32", 42.4, 35.9), Size("DN 40", 48.3, 41.8),
        Size("DN 50", 60.3, 53), Size("DN 65", 76.1, 68.8),

        // On up, as a chilled water system's mains are (round 243): BS EN 10255's medium series to DN 150.
        Size("DN 80", 88.9, 80.9), Size("DN 100", 114.3, 105.3), Size("DN 125", 139.7, 129.7), Size("DN 150", 165.1, 155.1)
    };

    // The US's copper tube sizes, named by their nominal inches: Type L copper (ASTM B88) and SDR 9
    // PEX (ASTM F876) the same outside - an eighth of an inch over the nominal - PEX's bore smaller.
    private static PipeSize Inches(string name, double outside, double inside) => new(name, outside * Units.MillimetresPerInch, inside * Units.MillimetresPerInch);

    private static readonly PipeSize[] CopperTypeLSizes =
    {
        Inches("3/8\"", 0.500, 0.430), Inches("1/2\"", 0.625, 0.545), Inches("3/4\"", 0.875, 0.785), Inches("1\"", 1.125, 1.025),
        Inches("1-1/4\"", 1.375, 1.265), Inches("1-1/2\"", 1.625, 1.505), Inches("2\"", 2.125, 1.985), Inches("2-1/2\"", 2.625, 2.465)
    };

    private static readonly PipeSize[] PexCtsSizes =
    {
        Inches("3/8\"", 0.500, 0.360), Inches("1/2\"", 0.625, 0.485), Inches("3/4\"", 0.875, 0.681), Inches("1\"", 1.125, 0.875),
        Inches("1-1/4\"", 1.375, 1.069), Inches("1-1/2\"", 1.625, 1.263), Inches("2\"", 2.125, 1.653)
    };

    // Schedule 40 PVC DWV (ASTM D2665), named by its nominal inches: its outside, and its bore inside the least wall.
    private static readonly PipeSize[] PvcDwvSizes =
    {
        Inches("1-1/4\"", 1.660, 1.380), Inches("1-1/2\"", 1.900, 1.610), Inches("2\"", 2.375, 2.067), Inches("3\"", 3.500, 3.068),
        Inches("4\"", 4.500, 4.026), Inches("6\"", 6.625, 6.065)
    };

    // Schedule 40 steel pipe (ASTM A53, ASME B36.10M), named by its nominal inches: its outside, and its bore -
    // the actual inside diameters the IRC's Table G2413.4(1) heads its columns with.
    private static readonly PipeSize[] SteelSchedule40Sizes =
    {
        Inches("1/2\"", 0.840, 0.622), Inches("3/4\"", 1.050, 0.824), Inches("1\"", 1.315, 1.049), Inches("1-1/4\"", 1.660, 1.380),
        Inches("1-1/2\"", 1.900, 1.610), Inches("2\"", 2.375, 2.067), Inches("2-1/2\"", 2.875, 2.469), Inches("3\"", 3.500, 3.068),

        // On up, as a chilled water system's mains are (round 243): ASME B36.10's Schedule 40 to 6 in.
        Inches("4\"", 4.500, 4.026), Inches("5\"", 5.563, 5.047), Inches("6\"", 6.625, 6.065)
    };

    /// <summary>PVC-U's sizes by their nominal bore - what Approved Document H sizes traps, branches, stacks and drains by - with their outside diameters.</summary>
    private static readonly PipeSize[] PvcSizes =
    {
        Size("32", 36, 32), Size("40", 43, 40), Size("50", 56, 50), Size("75", 82, 75), Size("100", 110, 100), Size("150", 160, 150), Size("225", 250, 225)
    };

    public static IReadOnlyList<PipeSize> Of(PipeMaterial material) => material switch
    {
        PipeMaterial.Copper => CopperSizes,
        PipeMaterial.StainlessSteel => StainlessSizes,
        PipeMaterial.PeX => PeXSizes,
        PipeMaterial.PvcU => PvcSizes,
        PipeMaterial.CopperTypeL => CopperTypeLSizes,
        PipeMaterial.PexCts => PexCtsSizes,
        PipeMaterial.PvcDwv => PvcDwvSizes,
        PipeMaterial.SteelSchedule40 => SteelSchedule40Sizes,
        _ => SteelSizes
    };

    /// <summary>Which part of BS EN 806-3's Table 3 a material is sized by.</summary>
    public static string TableOf(PipeMaterial material) => material switch
    {
        PipeMaterial.GalvanisedSteel => "Table 3.1",
        PipeMaterial.Copper => "Table 3.2",
        PipeMaterial.StainlessSteel => "Table 3.3",
        _ => "Table 3.4"
    };

    /// <summary>
    /// BS EN 806-3 Table 3 for a material, column by column: the small sizes take more loading
    /// units over shorter lengths, and the next column only where no one draw-off has more than its highest value.
    /// </summary>
    public static IReadOnlyList<PipeSizingColumn> Table(PipeMaterial material)
    {
        var sizes = Of(material);
        PipeSizingColumn Column(int size, int load, int? highest = null, double? length = null) => new(sizes[size], load, highest, length);
        return material switch
        {
            // Drain pipe, the US's copper tube sizes, which the IRC sizes instead, and gas pipe.
            PipeMaterial.PvcU or PipeMaterial.CopperTypeL or PipeMaterial.PexCts or PipeMaterial.PvcDwv or PipeMaterial.SteelSchedule40 => Array.Empty<PipeSizingColumn>(),
            PipeMaterial.GalvanisedSteel => new[]
            {
                Column(0, 6, 4, 10), Column(1, 16, 15, 6), Column(2, 40), Column(3, 160), Column(4, 300), Column(5, 600), Column(6, 1600)
            },
            PipeMaterial.Copper => new[]
            {
                Column(0, 1, length: 20), Column(0, 2, length: 7), Column(0, 3, 2, 5),
                Column(1, 3, length: 15), Column(1, 4, length: 9), Column(1, 6, 4, 7),
                Column(2, 10, 5), Column(3, 20, 8), Column(4, 50), Column(5, 165), Column(6, 430), Column(7, 1050), Column(8, 2100)
            },
            PipeMaterial.StainlessSteel => new[]
            {
                Column(0, 3, length: 15), Column(0, 4, length: 9), Column(0, 6, 4, 7),
                Column(1, 10, 5), Column(2, 20, 8), Column(3, 50), Column(4, 165), Column(5, 430), Column(6, 1050), Column(7, 2100)
            },
            _ => new[]
            {
                Column(0, 1, length: 13), Column(0, 2, length: 4),
                Column(1, 3, length: 9), Column(1, 4, length: 5), Column(1, 5, 4, 4),
                Column(2, 8, 5), Column(3, 16, 8), Column(4, 35), Column(5, 100), Column(6, 350), Column(7, 700)
            }
        };
    }

    /// <summary>
    /// The smallest pipe of a material a section needs: carrying so many loading units, the most of
    /// any one draw-off on it so many, so far to the last draw-off - or null past the table's end.
    /// </summary>
    public static PipeSizingColumn? Required(PipeMaterial material, double load, double highest, double length) =>
        Table(material).FirstOrDefault(column =>
            load <= column.MaxLoad + 1e-9 &&
            (column.Highest is not { } most || highest <= most + 1e-9) &&
            (column.MaxLength is not { } longest || length <= longest * 1000 + 1e-6));

    /// <summary>The size of a material nearest an outside diameter.</summary>
    public static PipeSize Nearest(PipeMaterial material, double outside) =>
        Of(material).OrderBy(size => Math.Abs(size.Outside - outside)).First();

    /// <summary>
    /// A draw-off's loading units, BS EN 806-3 Table 2: a washbasin, a WC cistern 1; a domestic
    /// kitchen sink, a shower, a washing machine or a dishwasher 2; a domestic bath 4.
    /// </summary>
    public static int LoadingUnits(Architecture.ComponentForm form) => form switch
    {
        Architecture.ComponentForm.Basin or Architecture.ComponentForm.Toilet or Architecture.ComponentForm.WallHungToilet => 1,
        Architecture.ComponentForm.Sink or Architecture.ComponentForm.Shower or Architecture.ComponentForm.WashingMachine or Architecture.ComponentForm.Dishwasher => 2,
        Architecture.ComponentForm.Bath => 4,
        _ => 0
    };

    /// <summary>
    /// A fixture's water-supply fixture units in a dwelling, IRC Table P2903.6 (combined hot and
    /// cold): a lavatory 0.7, a tank WC 2.2, a bathtub, shower, kitchen sink, dishwasher or clothes washer 1.4.
    /// </summary>
    public static double FixtureUnits(Architecture.ComponentForm form) => FixtureUnitsOf(form).Combined;

    /// <summary>
    /// A fixture's water-supply fixture units, IRC Table P2903.6, hot, cold and the two together: a
    /// lavatory 0.5, 0.5 and 0.7; a bathtub, shower, kitchen sink or clothes washer 1.0, 1.0 and 1.4;
    /// a dishwasher 1.4 hot; a tank WC 2.2 cold.
    /// </summary>
    public static (double Hot, double Cold, double Combined) FixtureUnitsOf(Architecture.ComponentForm form) => form switch
    {
        Architecture.ComponentForm.Basin => (0.5, 0.5, 0.7),
        Architecture.ComponentForm.Toilet or Architecture.ComponentForm.WallHungToilet => (0, 2.2, 2.2),
        Architecture.ComponentForm.Bath or Architecture.ComponentForm.Shower or Architecture.ComponentForm.Sink or Architecture.ComponentForm.WashingMachine => (1.0, 1.0, 1.4),
        Architecture.ComponentForm.Dishwasher => (1.4, 0, 1.4),
        _ => (0, 0, 0)
    };
}

/// <summary>A pipe type: what it is made of, and so the sizes it comes in. Its cost is by the metre.</summary>
public sealed class PipeType : ElementType
{
    public PipeType(string name, PipeMaterial material) : base(name) => Material = material;

    public override BuiltInCategory Category => BuiltInCategory.Pipes;

    public PipeMaterial Material { get; set; }

    /// <summary>
    /// The pipe types a project starts with, priced by the metre: copper to BS EN 1057 for a home's
    /// water and heating, PE-X for its runs under floors, stainless and galvanised steel.
    /// </summary>
    public static IReadOnlyList<PipeType> Library() => new[]
    {
        new PipeType("Copper - BS EN 1057", PipeMaterial.Copper) { TypeMark = "PI1", AssemblyCode = "D2020", Cost = 22m },
        new PipeType("PE-X", PipeMaterial.PeX) { TypeMark = "PI2", AssemblyCode = "D2020", Cost = 12m },
        new PipeType("Stainless Steel", PipeMaterial.StainlessSteel) { TypeMark = "PI3", AssemblyCode = "D2020", Cost = 38m },
        new PipeType("Galvanised Steel", PipeMaterial.GalvanisedSteel) { TypeMark = "PI4", AssemblyCode = "D2020", Cost = 30m },
        new PipeType("PVC-U Soil and Waste - BS EN 1329", PipeMaterial.PvcU) { TypeMark = "PI5", AssemblyCode = "D2030", Cost = 16m },
        new PipeType("PVC-U Drain - BS EN 1401", PipeMaterial.PvcU) { TypeMark = "PI6", AssemblyCode = "G3020", Cost = 45m },
        new PipeType("Copper - Type L (ASTM B88)", PipeMaterial.CopperTypeL) { TypeMark = "PI7", AssemblyCode = "D2020", Cost = 26m },
        new PipeType("PEX - CTS SDR 9 (ASTM F876)", PipeMaterial.PexCts) { TypeMark = "PI8", AssemblyCode = "D2020", Cost = 9m },
        new PipeType("PVC DWV - Schedule 40 (ASTM D2665)", PipeMaterial.PvcDwv) { TypeMark = "PI9", AssemblyCode = "D2030", Cost = 14m },
        new PipeType("Steel - Schedule 40 Black (ASTM A53)", PipeMaterial.SteelSchedule40) { TypeMark = "PI10", AssemblyCode = "D2090", Cost = 24m }
    };

    public static string Title(PipeMaterial material) => material switch
    {
        PipeMaterial.StainlessSteel => "Stainless Steel",
        PipeMaterial.PeX => "PE-X",
        PipeMaterial.GalvanisedSteel => "Galvanised Steel",
        PipeMaterial.PvcU => "PVC-U",
        PipeMaterial.CopperTypeL => "Copper Type L",
        PipeMaterial.PexCts => "PEX (CTS)",
        PipeMaterial.PvcDwv => "PVC DWV",
        PipeMaterial.SteelSchedule40 => "Steel Sch 40",
        _ => "Copper"
    };

    public override IEnumerable<ParameterValue> GetTypeParameters(BimDocument? document = null)
    {
        yield return ParameterValue.BindChoice(PipeParameters.Material, () => Title(Material),
            v => { foreach (var material in Enum.GetValues<PipeMaterial>()) if (Title(material) == v) Material = material; },
            Enum.GetValues<PipeMaterial>().Select(Title).ToArray());
        yield return ParameterValue.ReadOnly(PipeParameters.Sizes, () => string.Join(", ", PipeSizes.Of(Material).Select(size => size.Name)));
        foreach (var parameter in GetCommonTypeParameters()) yield return parameter;
    }
}

/// <summary>
/// A length of pipe on a storey: straight, from one end to the other, each end so high above the
/// storey's level - level along a run, or upright where it rises or drops to a fitting. It carries
/// what its system carries, and is drawn in its colour. Pipes meeting end to end, or at a fitting's
/// connector, are joined: an elbow where two meet, a tee where three do.
/// </summary>
/// <summary>
/// How a pipe keeps a fire-separating wall or floor fire-separating where it passes through it, as
/// Approved Document B has it: a proprietary seal; the gap round it fire-stopped, for a pipe no larger
/// than its material allows; or sleeved in non-combustible pipe either side.
/// </summary>
public enum PipeSeal
{
    None,
    FireStopped,
    ProprietarySeal,
    Sleeved
}

/// <summary>
/// How a drain below the ground is protected where Approved Document H asks it to be: under a concrete slab over it
/// where it has too little cover or runs close under a building's floor (H1 2.44, Diagram 11), or in a trench filled with
/// concrete where it is dug below a foundation near it (2.25).
/// </summary>
public enum DrainProtection
{
    None,
    CoverSlab,
    ConcreteFill
}

public static class DrainProtections
{
    public static string Title(this DrainProtection protection) => protection switch
    {
        DrainProtection.CoverSlab => "Concrete slab over it (2.44)",
        DrainProtection.ConcreteFill => "Trench filled with concrete (2.25)",
        _ => "None"
    };
}

public static class PipeSeals
{
    public static string Title(this PipeSeal seal) => seal switch
    {
        PipeSeal.FireStopped => "Fire-stopped",
        PipeSeal.ProprietarySeal => "Proprietary seal",
        PipeSeal.Sleeved => "Sleeved",
        _ => "None"
    };
}

public sealed class Pipe : Element
{
    public override BuiltInCategory Category => BuiltInCategory.Pipes;

    public Point2D Start { get; set; }

    public Point2D End { get; set; }

    /// <summary>How high its start is above its level, to its centre line.</summary>
    public double StartOffset { get; set; }

    public double EndOffset { get; set; }

    /// <summary>Its outside diameter, mm: one of its type's sizes.</summary>
    public double Diameter { get; set; } = 15;

    /// <summary>What it carries: cold or hot water, the heating's water, foul water, gas.</summary>
    public SystemKind Kind { get; set; } = SystemKind.ColdWater;

    /// <summary>The system it is part of, or none yet.</summary>
    public Guid? SystemId { get; set; }

    /// <summary>
    /// On a heating zone, whether it brings the water back to the heat source rather than out to
    /// the radiators - the return, not the flow. The two never join.
    /// </summary>
    public bool Return { get; set; }

    /// <summary>The insulation round it, mm thick - what it takes up beside it, and what clash tests allow for.</summary>
    public double Insulation { get; set; }

    /// <summary>How it keeps a fire-separating wall or floor it passes through fire-separating.</summary>
    public PipeSeal Seal { get; set; }

    /// <summary>A drain's protection below the ground: a concrete slab over it, or its trench filled with concrete.</summary>
    public DrainProtection Protection { get; set; }

    /// <summary>On a foul system, whether it is a ventilating pipe - carrying air to and from the discharge pipework, not what drains.</summary>
    public bool Vent { get; set; }

    /// <summary>Whether it runs up or down rather than along: its ends one over the other.</summary>
    public bool Upright => Start.DistanceTo(End) < 1;

    /// <summary>Where its ends are in the building, its level's height added.</summary>
    public (Point3D Start, Point3D End) Ends(BimDocument document)
    {
        var level = document.FindLevel(LevelId)?.Elevation ?? 0;
        return (Point3D.On(Start, level + StartOffset), Point3D.On(End, level + EndOffset));
    }

    /// <summary>Its length along it, mm, rising and falling included.</summary>
    public double Length
    {
        get
        {
            var rise = EndOffset - StartOffset;
            return Math.Sqrt(Math.Pow(Start.DistanceTo(End), 2) + rise * rise);
        }
    }

    public override IEnumerable<ParameterValue> GetInstanceParameters(BimDocument document)
    {
        var type = document.FindType<PipeType>(TypeId);
        yield return ParameterValue.ReadOnly(PipeParameters.SystemName, () => document.Find<MepSystem>(SystemId)?.Name ?? "<none>");
        yield return ParameterValue.ReadOnly(PipeParameters.SystemType, () => Kind.Title());
        if (Kind.HasReturn())
            yield return ParameterValue.BindChoice(PipeParameters.Circuit, () => Return ? "Return" : "Flow", v => Return = v == "Return", new[] { "Flow", "Return" });
        yield return ParameterValue.BindChoice(PipeParameters.Size, () => SizeName(type),
            v => { if (type is not null && PipeSizes.Of(type.Material).FirstOrDefault(size => size.Name == v) is { } size) Diameter = size.Outside; },
            type is null ? Array.Empty<string>() : PipeSizes.Of(type.Material).Select(size => size.Name).ToArray());
        yield return ParameterValue.BindChoice(PipeParameters.Level, () => document.FindLevel(LevelId)?.Name ?? "<none>",
            v => { if (document.Levels.FirstOrDefault(level => level.Name == v) is { } level) LevelId = level.Id; },
            document.Levels.Select(level => level.Name).ToArray());
        yield return ParameterValue.BindValidated(PipeParameters.StartOffset, () => StartOffset, v => { StartOffset = v; return true; });
        yield return ParameterValue.BindValidated(PipeParameters.EndOffset, () => EndOffset, v => { EndOffset = v; return true; });
        yield return ParameterValue.ReadOnly(PipeParameters.Length, () => Length);
        yield return ParameterValue.BindValidated(Units.Imperial ? PipeParameters.InsulationThickness : PipeParameters.Insulation, () => Insulation, v => { if (v is < 0 or > 200) return false; Insulation = v; return true; });
        if (Kind == SystemKind.ChilledWater && !Architecture.ClearanceStandards.IsUs(document.ProjectInformation.ClearanceStandard))
            yield return ParameterValue.ReadOnly(PipeParameters.InsulationGain, () => ChilledWater.DescribeInsulation(document, this));
        yield return ParameterValue.BindChoice(PipeParameters.Seal, () => Seal.Title(),
            v => { foreach (var seal in Enum.GetValues<PipeSeal>()) if (seal.Title() == v) Seal = seal; },
            Enum.GetValues<PipeSeal>().Select(seal => seal.Title()).ToArray());
        if (Kind == SystemKind.Foul)
            yield return ParameterValue.Bind(PipeParameters.Vent, () => Vent, v => Vent = v);
        if (Drainage.IsDrainage(Kind))
            yield return ParameterValue.BindChoice(PipeParameters.Protection, () => Protection.Title(),
                v => { foreach (var protection in Enum.GetValues<DrainProtection>()) if (protection.Title() == v) Protection = protection; },
                Enum.GetValues<DrainProtection>().Select(protection => protection.Title()).ToArray());
        yield return ParameterValue.ReadOnly(PipeParameters.Carries, () => PipeNetworks.Describe(document, this));
        yield return ParameterValue.ReadOnly(PipeParameters.Supports, () => Mep.Supports.Describe(document, this));
        yield return ParameterValue.ReadOnly(FittingParameters.Fittings, () => ServiceFittings.Describe(document, this));

        foreach (var parameter in GetCommonParameters(document)) yield return parameter;
    }

    /// <summary>Its size as its type names it: "15 x 1.0".</summary>
    public string SizeName(PipeType? type) =>
        type is null ? $"{Diameter:0.#}" : PipeSizes.Nearest(type.Material, Diameter).Name;
}

/// <summary>A pipe in 3D: a round bar along it, as thick as it is, in its system's colour - stopping where the fittings at its ends take it (round 187).</summary>
public static class PipeModel
{
    public static Mesh3D? Mesh(BimDocument document, Pipe pipe, (double Start, double End)? trim = null)
    {
        if (pipe.Length < 1) return null;
        var type = document.FindType<PipeType>(pipe.TypeId);
        var (start, end) = ServiceFittings.Trimmed(pipe.Ends(document), trim ?? ServiceFittings.TrimOf(document, pipe));
        var mesh = new Mesh3D(pipe.Id, pipe.LevelId, MeshKind.Pipe, pipe.Kind.Colour(),
            $"{(type is null ? "Pipe" : PipeType.Title(type.Material))} {pipe.SizeName(type)}");
        mesh.AddTube(new[] { start, end }, Math.Max(pipe.Diameter, 6) / 2, 10);
        return mesh.IsEmpty ? null : mesh;
    }
}

public static class PipeParameters
{
    public static readonly ParameterDefinition Material = new("Material", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Construction);
    public static readonly ParameterDefinition Sizes = new("Sizes", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition SystemName = new("System", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.IdentityData);
    public static readonly ParameterDefinition SystemType = new("System Type", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.IdentityData);
    public static readonly ParameterDefinition Size = new("Size", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Level = new("Reference Level", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Constraints);
    public static readonly ParameterDefinition StartOffset = new("Start Offset", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Constraints);
    public static readonly ParameterDefinition EndOffset = new("End Offset", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Constraints);
    public static readonly ParameterDefinition Length = new("Length", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Carries = new("Carries", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Analytical);
    public static readonly ParameterDefinition Circuit = new("Flow or Return", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.IdentityData);
    public static readonly ParameterDefinition Insulation = new("Insulation (mm)", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition InsulationThickness = new("Insulation Thickness", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition InsulationGain = new("Heat Gain (BS 5422)", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Analytical);
    public static readonly ParameterDefinition Protection = new("Protection", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Seal = new("Fire Stopping", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Supports = new("Supports", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Vent = new("Ventilating Pipe", ParameterDataType.YesNo, ParameterBinding.Instance, ParameterGroup.IdentityData);
}
