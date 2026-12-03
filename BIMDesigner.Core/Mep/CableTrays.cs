using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Mep;

/// <summary>What carries cables (round 186): a ladder of rungs between two side rails, a perforated tray, a solid-bottomed tray, a wire mesh basket, or trunking closed by its lid.</summary>
public enum CarrierKind
{
    Ladder,
    Perforated,
    SolidBottom,
    Basket,
    Trunking
}

/// <summary>What a cable tray or trunking is made of.</summary>
public enum CarrierMaterial
{
    GalvanisedSteel,
    StainlessSteel,
    Aluminium,
    Pvc
}

/// <summary>A size a cable tray, ladder, basket or trunking comes in: its width across and its depth - its side rails' or its sides' height, mm.</summary>
public sealed record CarrierSize(string Name, double Width, double Height)
{
    /// <summary>The space it gives cables, mm².</summary>
    public double Area => Width * Height;
}

/// <summary>
/// The sizes cable trays, ladders, baskets and trunking come in, as makers list them: in the UK trays 50 to 900 wide with 25 or 50 sides, ladders 150 to 900
/// with 100 rails, baskets 50 to 600 by 50 deep, trunking 50 x 50 to 300 x 150; in the US trays and ladders 6 to 36 in wide with a 4 in loading depth
/// (NEMA VE 1's widths), baskets 2 to 24 in by 2 in, wireways 2 1/2 to 12 in square.
/// </summary>
public static class CableTraySizes
{
    private static CarrierSize Mm(double width, double height) => new($"{width:0} x {height:0}", width, height);

    private static CarrierSize In(double width, double height) =>
        new($"{width.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} x {height.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)}\"", width * Units.MillimetresPerInch, height * Units.MillimetresPerInch);

    private static readonly CarrierSize[] Trays = new[] { 50.0, 75 }.Select(width => Mm(width, 25)).Concat(new[] { 100.0, 150, 225, 300, 450, 600, 750, 900 }.Select(width => Mm(width, 50))).ToArray();
    private static readonly CarrierSize[] Ladders = new[] { 150.0, 300, 450, 600, 750, 900 }.Select(width => Mm(width, 100)).ToArray();
    private static readonly CarrierSize[] Baskets = new[] { 50.0, 100, 150, 200, 300, 400, 500, 600 }.Select(width => Mm(width, 50)).ToArray();
    private static readonly CarrierSize[] Trunking =
    {
        Mm(50, 50), Mm(75, 75), Mm(100, 50), Mm(100, 75), Mm(100, 100), Mm(150, 50), Mm(150, 75), Mm(150, 100), Mm(150, 150), Mm(225, 75), Mm(225, 150), Mm(300, 75), Mm(300, 150)
    };

    private static readonly CarrierSize[] UsTrays = new[] { 6.0, 9, 12, 18, 24, 30, 36 }.Select(width => In(width, 4)).ToArray();
    private static readonly CarrierSize[] UsBaskets = new[] { 2.0, 4, 6, 8, 12, 16, 18, 20, 24 }.Select(width => In(width, 2)).ToArray();
    private static readonly CarrierSize[] UsWireways = new[] { 2.5, 4, 6, 8, 10, 12 }.Select(side => In(side, side)).ToArray();

    public static IReadOnlyList<CarrierSize> Of(CableTrayType type) => type.Kind switch
    {
        CarrierKind.Trunking => type.Inches ? UsWireways : Trunking,
        CarrierKind.Basket => type.Inches ? UsBaskets : Baskets,
        CarrierKind.Ladder => type.Inches ? UsTrays : Ladders,
        _ => type.Inches ? UsTrays : Trays
    };

    /// <summary>The size of a type nearest a width and depth.</summary>
    public static CarrierSize Nearest(CableTrayType type, double width, double height) =>
        Of(type).OrderBy(size => Math.Abs(size.Width - width) + Math.Abs(size.Height - height)).First();
}

/// <summary>A cable tray type: what kind of carrier, what it is made of and how thick its sheet, and so the sizes it comes in and what it weighs. Its cost is by the metre.</summary>
public sealed class CableTrayType : ElementType
{
    public CableTrayType(string name, CarrierKind kind, CarrierMaterial material) : base(name)
    {
        Kind = kind;
        Material = material;
        SheetThickness = kind switch { CarrierKind.Ladder => 1.5, CarrierKind.Trunking => 1.0, CarrierKind.Basket => 4.5, _ => 1.25 };
        if (material == CarrierMaterial.Pvc) SheetThickness = 2.0;
    }

    public override BuiltInCategory Category => BuiltInCategory.CableTrays;

    public CarrierKind Kind { get; set; }

    public CarrierMaterial Material { get; set; }

    /// <summary>Whether it comes in the US's inch sizes rather than metric ones.</summary>
    public bool Inches { get; set; }

    /// <summary>The thickness of its sheet, mm - of a basket, its wire's diameter - what it weighs is worked out by.</summary>
    public double SheetThickness { get; set; }

    /// <summary>The density of what it is made of, kg/m³.</summary>
    public double Density => Material switch { CarrierMaterial.Aluminium => 2700, CarrierMaterial.Pvc => 1400, CarrierMaterial.StainlessSteel => 7900, _ => 7850 };

    /// <summary>
    /// What a metre of it weighs, kg, from its sheet: a tray's bottom and two sides, perforations left in; a ladder's two rails with 25 flanges top and bottom and a rung of
    /// 60 developed width every 300; trunking's four sides with its lid; a basket's wires, one every 50 along its bottom and sides and a cross wire every 100.
    /// </summary>
    public double MassPerMetre(CarrierSize size)
    {
        var t = SheetThickness / 1000;
        var (w, h) = (size.Width / 1000, size.Height / 1000);
        var volume = Kind switch
        {
            CarrierKind.Ladder => 2 * (h + 0.05) * t + 1 / 0.3 * w * 0.06 * t,
            CarrierKind.Trunking => (2 * w + 2 * h) * t,
            CarrierKind.Basket => ((w + 2 * h) / 0.05 + 1) * Math.PI * t * t / 4 + 10 * (w + 2 * h) * Math.PI * t * t / 4,
            _ => (w + 2 * h) * t
        };
        return volume * Density;
    }

    /// <summary>The cable tray types a project starts with, priced by the metre.</summary>
    public static IReadOnlyList<CableTrayType> Library() => new[]
    {
        new CableTrayType("Cable Tray - Perforated, Galvanised", CarrierKind.Perforated, CarrierMaterial.GalvanisedSteel) { TypeMark = "CT1", AssemblyCode = "D5010", Cost = 22m },
        new CableTrayType("Cable Ladder - Galvanised", CarrierKind.Ladder, CarrierMaterial.GalvanisedSteel) { TypeMark = "CT2", AssemblyCode = "D5010", Cost = 45m },
        new CableTrayType("Cable Basket - Zinc Plated", CarrierKind.Basket, CarrierMaterial.GalvanisedSteel) { TypeMark = "CT3", AssemblyCode = "D5010", Cost = 15m },
        new CableTrayType("Cable Trunking - Galvanised", CarrierKind.Trunking, CarrierMaterial.GalvanisedSteel) { TypeMark = "CT4", AssemblyCode = "D5010", Cost = 28m },
        new CableTrayType("Cable Tray - PVC", CarrierKind.Perforated, CarrierMaterial.Pvc) { TypeMark = "CT5", AssemblyCode = "D5010", Cost = 14m },
        new CableTrayType("Cable Tray - Ventilated Trough, Galvanized (in)", CarrierKind.Perforated, CarrierMaterial.GalvanisedSteel) { TypeMark = "CT6", AssemblyCode = "D5010", Cost = 20m, Inches = true },
        new CableTrayType("Cable Ladder - Aluminum (in)", CarrierKind.Ladder, CarrierMaterial.Aluminium) { TypeMark = "CT7", AssemblyCode = "D5010", Cost = 40m, Inches = true, SheetThickness = 2.0 },
        new CableTrayType("Wireway - Steel (in)", CarrierKind.Trunking, CarrierMaterial.GalvanisedSteel) { TypeMark = "CT8", AssemblyCode = "D5010", Cost = 30m, Inches = true, SheetThickness = 1.5 }
    };

    public static string Title(CarrierKind kind) => kind switch
    {
        CarrierKind.Perforated => "Perforated tray",
        CarrierKind.SolidBottom => "Solid bottom tray",
        CarrierKind.Basket => "Wire basket",
        CarrierKind.Trunking => "Trunking",
        _ => "Ladder"
    };

    public static string Title(CarrierMaterial material) => material switch
    {
        CarrierMaterial.StainlessSteel => "Stainless steel",
        CarrierMaterial.Aluminium => "Aluminium",
        CarrierMaterial.Pvc => "PVC",
        _ => "Galvanised steel"
    };

    public CableTrayType Duplicate(string name) => WithCommonOf(new CableTrayType(name, Kind, Material) { Inches = Inches, SheetThickness = SheetThickness });

    public override IEnumerable<ParameterValue> GetTypeParameters(BimDocument? document = null)
    {
        yield return ParameterValue.BindChoice(CableTrayParameters.Kind, () => Title(Kind),
            v => { foreach (var kind in Enum.GetValues<CarrierKind>()) if (Title(kind) == v) Kind = kind; },
            Enum.GetValues<CarrierKind>().Select(Title).ToArray());
        yield return ParameterValue.BindChoice(CableTrayParameters.Material, () => Title(Material),
            v => { foreach (var material in Enum.GetValues<CarrierMaterial>()) if (Title(material) == v) Material = material; },
            Enum.GetValues<CarrierMaterial>().Select(Title).ToArray());
        yield return ParameterValue.BindValidated(CableTrayParameters.SheetThickness, () => SheetThickness, v => { if (v is <= 0 or > 10) return false; SheetThickness = v; return true; });
        yield return ParameterValue.ReadOnly(CableTrayParameters.Sizes, () => string.Join(", ", CableTraySizes.Of(this).Select(size => size.Name)));
        foreach (var parameter in GetCommonTypeParameters()) yield return parameter;
    }
}

/// <summary>
/// A length of cable tray, ladder, basket or trunking on a storey (round 186): straight from one end to the other, its underside so high above the storey's level
/// at each, as wide and as deep as its size; the circuits whose cables it carries, and whether a divider runs along it keeping one side's from the other's.
/// </summary>
public sealed class CableTray : Element
{
    public override BuiltInCategory Category => BuiltInCategory.CableTrays;

    public Point2D Start { get; set; }

    public Point2D End { get; set; }

    /// <summary>How high its underside is above its level at its start, and at its end, mm.</summary>
    public double StartOffset { get; set; } = 2700;

    public double EndOffset { get; set; } = 2700;

    /// <summary>Its width across, mm.</summary>
    public double Width { get; set; } = 300;

    /// <summary>Its depth: its sides' or rails' height, mm.</summary>
    public double Height { get; set; } = 50;

    /// <summary>The circuits whose cables run in it: power, lighting and switching circuits and fire alarm systems.</summary>
    public List<Guid> Circuits { get; } = new();

    /// <summary>Whether a divider runs along its middle, keeping the cables either side of it apart.</summary>
    public bool Divided { get; set; }

    public bool Upright => Start.DistanceTo(End) < 1;

    /// <summary>Its underside's line at each end, in the model.</summary>
    public (Point3D Start, Point3D End) Ends(BimDocument document)
    {
        var level = document.FindLevel(LevelId)?.Elevation ?? 0;
        return (Point3D.On(Start, level + StartOffset), Point3D.On(End, level + EndOffset));
    }

    public double Length
    {
        get
        {
            var rise = EndOffset - StartOffset;
            return Math.Sqrt(Math.Pow(Start.DistanceTo(End), 2) + rise * rise);
        }
    }

    /// <summary>Its size as its type has it.</summary>
    public CarrierSize Size(BimDocument document) =>
        document.FindType<CableTrayType>(TypeId) is { } type ? CableTraySizes.Nearest(type, Width, Height) : new CarrierSize($"{Width:0} x {Height:0}", Width, Height);

    public override IEnumerable<ParameterValue> GetInstanceParameters(BimDocument document)
    {
        var type = document.FindType<CableTrayType>(TypeId);
        yield return ParameterValue.BindChoice(PipeParameters.Size, () => Size(document).Name,
            v => { if (type is not null && CableTraySizes.Of(type).FirstOrDefault(size => size.Name == v) is { } size) (Width, Height) = (size.Width, size.Height); },
            type is null ? Array.Empty<string>() : CableTraySizes.Of(type).Select(size => size.Name).ToArray());
        yield return ParameterValue.BindChoice(PipeParameters.Level, () => document.FindLevel(LevelId)?.Name ?? "<none>",
            v => { if (document.Levels.FirstOrDefault(level => level.Name == v) is { } level) LevelId = level.Id; },
            document.Levels.Select(level => level.Name).ToArray());
        yield return ParameterValue.BindValidated(CableTrayParameters.StartOffset, () => StartOffset, v => { if (Math.Abs(v) > 20000) return false; StartOffset = v; return true; });
        yield return ParameterValue.BindValidated(CableTrayParameters.EndOffset, () => EndOffset, v => { if (Math.Abs(v) > 20000) return false; EndOffset = v; return true; });
        yield return ParameterValue.ReadOnly(PipeParameters.Length, () => Length);
        yield return ParameterValue.BindValidated(CableTrayParameters.Circuits, () => CableTrays.CircuitNames(document, this), v => CableTrays.SetCircuits(document, this, v));
        yield return ParameterValue.Bind(CableTrayParameters.Divided, () => Divided, v => Divided = v);
        yield return ParameterValue.ReadOnly(PipeParameters.Carries, () => CableTrays.Describe(document, this));
        yield return ParameterValue.ReadOnly(CableTrayParameters.Rule, () => CableTrays.Problems(document, this) is { Count: > 0 } problems ? string.Join(" ", problems) : "Meets the rules checked");
        foreach (var parameter in GetCommonParameters(document)) yield return parameter;
    }
}

/// <summary>
/// The circuits a cable tray carries, and what is asked of them together (round 186). A fire detection and alarm system run from its panel - extra-low voltage, Band I
/// as BS 7671 has it - is kept apart from power and lighting circuits, Band II: BS 5839-1 asks a fire alarm system's cables be segregated from those of other systems
/// (as remembered), and BS 7671 528.1 counts a partition along a tray or ladder, or a compartment of trunking, as keeping Band I from Band II. In the US, NEC 760.136(A)
/// keeps power-limited fire alarm conductors out of a cable tray with electric light and power conductors, unless a barrier separates them (760.136(B)). A home's
/// alarms wired on its lighting circuit are Band II themselves, and are not asked it.
/// </summary>
public static class CableTrays
{
    /// <summary>The kinds of system whose cables a tray carries.</summary>
    public static bool IsElectrical(SystemKind kind) => kind is SystemKind.Power or SystemKind.Switching or SystemKind.FireAlarm;

    /// <summary>The circuits a tray carries, as the model has them.</summary>
    public static IReadOnlyList<MepSystem> CircuitsOf(BimDocument document, CableTray tray) =>
        tray.Circuits.Select(id => document.Find<MepSystem>(id)).OfType<MepSystem>().ToList();

    public static string CircuitNames(BimDocument document, CableTray tray) => string.Join("; ", CircuitsOf(document, tray).Select(system => system.Name));

    /// <summary>The circuits a tray carries set from their names, ";" or "," between; false where one is not a circuit or alarm system of the project's.</summary>
    public static bool SetCircuits(BimDocument document, CableTray tray, string? names)
    {
        var said = (names ?? string.Empty).Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var found = new List<Guid>();
        foreach (var name in said)
        {
            if (document.All<MepSystem>().FirstOrDefault(system => IsElectrical(system.Kind) && string.Equals(system.Name, name, StringComparison.OrdinalIgnoreCase)) is not { } system) return false;
            if (!found.Contains(system.Id)) found.Add(system.Id);
        }

        tray.Circuits.Clear();
        tray.Circuits.AddRange(found);
        return true;
    }

    /// <summary>Whether a system is a fire detection and alarm system run from a panel - extra-low voltage - rather than a home's alarms on a lighting circuit.</summary>
    public static bool FromPanel(BimDocument document, MepSystem system) =>
        system.Kind == SystemKind.FireAlarm
        && (MepSystems.SourceOf(document, system) is { } source && document.FindType<ComponentType>(source.TypeId)?.Form == ComponentForm.FireAlarmPanel
            || MepSystems.MembersOf(document, system).Any(member => document.FindType<ComponentType>(member.TypeId)?.Form == ComponentForm.FireAlarmPanel));

    /// <summary>What a tray carries, said.</summary>
    public static string Describe(BimDocument document, CableTray tray)
    {
        var circuits = CircuitsOf(document, tray);
        if (circuits.Count == 0) return "No circuits given";
        return $"{circuits.Count} circuit{(circuits.Count == 1 ? string.Empty : "s")}: {string.Join(", ", circuits.Select(system => $"{system.Name} ({(system.Kind == SystemKind.Power ? system.Use.Title() : system.Kind.Title()).ToLowerInvariant()})"))}"
               + (tray.Divided ? "; divided along it" : string.Empty);
    }

    /// <summary>What is wrong with a tray: a fire alarm system's cables with power circuits' and nothing between them.</summary>
    public static IReadOnlyList<string> Problems(BimDocument document, CableTray tray)
    {
        var circuits = CircuitsOf(document, tray);
        var alarms = circuits.Where(system => FromPanel(document, system)).ToList();
        var power = circuits.Where(system => system.Kind is SystemKind.Power or SystemKind.Switching).ToList();
        if (alarms.Count == 0 || power.Count == 0 || tray.Divided) return Array.Empty<string>();
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var named = $"{string.Join(", ", alarms.Select(system => system.Name))} with {string.Join(", ", power.Select(system => system.Name))}";
        return new[]
        {
            us
                ? $"It carries the fire alarm's power-limited conductors ({named}) with light and power conductors and no barrier between: NEC 760.136(A) keeps them apart unless a barrier separates them (760.136(B)) - give it a divider, or the alarm a tray of its own."
                : $"It carries the fire alarm's cables ({named}) with power circuits' and nothing between them: BS 5839-1 asks they be segregated, and BS 7671 528.1 counts a partition along a tray as keeping Band I from Band II - give it a divider, or the alarm a tray of its own."
        };
    }

    /// <summary>Every tray's problems.</summary>
    public static IEnumerable<MepProblem> Problems(BimDocument document) =>
        document.All<CableTray>().SelectMany(tray => Problems(document, tray).Select(problem => new MepProblem(tray, problem)));
}

/// <summary>A cable tray in 3D (round 186), in what it is made of: a ladder's two side rails and its rungs every 300, a tray's or basket's bottom and sides, trunking closed all round; a divider along its middle where it has one.</summary>
public static class CableTrayModel
{
    public static ColourRgb Colour(CarrierMaterial material) => material switch
    {
        CarrierMaterial.Aluminium => new ColourRgb(0xC4, 0xC8, 0xCC),
        CarrierMaterial.Pvc => new ColourRgb(0x8A, 0x8C, 0x8E),
        CarrierMaterial.StainlessSteel => new ColourRgb(0xB8, 0xBC, 0xC0),
        _ => new ColourRgb(0xA0, 0xA6, 0xAC)
    };

    public static Mesh3D? Mesh(BimDocument document, CableTray tray)
    {
        if (tray.Length < 1) return null;
        var type = document.FindType<CableTrayType>(tray.TypeId);
        var size = tray.Size(document);
        var (start, end) = tray.Ends(document);
        var kind = type?.Kind ?? CarrierKind.Perforated;
        var mesh = new Mesh3D(tray.Id, tray.LevelId, MeshKind.CableTray, Colour(type?.Material ?? CarrierMaterial.GalvanisedSteel),
            $"{(type is null ? "Cable tray" : CableTrayType.Title(kind))} {size.Name}");

        var (dx, dy, dz) = (end.X - start.X, end.Y - start.Y, end.Z - start.Z);
        var length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        var along = (X: dx / length, Y: dy / length, Z: dz / length);
        var flat = Math.Sqrt(along.X * along.X + along.Y * along.Y);
        var across = flat > 1e-6 ? (X: -along.Y / flat, Y: along.X / flat, Z: 0.0) : (X: 1.0, Y: 0.0, Z: 0.0);
        var up = flat > 1e-6
            ? (X: along.Y * across.Z - along.Z * across.Y, Y: along.Z * across.X - along.X * across.Z, Z: along.X * across.Y - along.Y * across.X)
            : (X: 0.0, Y: 1.0, Z: 0.0);

        Point3D At(double s, double a, double u) => new(
            start.X + along.X * s + across.X * a + up.X * u, start.Y + along.Y * s + across.Y * a + up.Y * u, start.Z + along.Z * s + across.Z * a + up.Z * u);

        // A box from so far along to so far, so far across and so high up.
        void Piece(double s0, double s1, double a0, double a1, double u0, double u1)
        {
            var near = new[] { At(s0, a0, u0), At(s0, a1, u0), At(s0, a1, u1), At(s0, a0, u1) };
            var far = new[] { At(s1, a0, u0), At(s1, a1, u0), At(s1, a1, u1), At(s1, a0, u1) };
            for (var i = 0; i < 4; i++)
            {
                var j = (i + 1) % 4;
                mesh.AddQuad(near[i], near[j], far[j], far[i]);
            }

            mesh.AddQuad(near[3], near[2], near[1], near[0]);
            mesh.AddQuad(far[0], far[1], far[2], far[3]);
        }

        var (w, h) = (size.Width / 2, size.Height);
        var t = Math.Max(type?.SheetThickness ?? 1.25, 2);
        switch (kind)
        {
            case CarrierKind.Ladder:
                Piece(0, length, -w, -w + t, 0, h);
                Piece(0, length, w - t, w, 0, h);
                for (var s = 150.0; s + 15 <= length; s += 300) Piece(s - 15, s + 15, -w + t, w - t, 0, 15);
                break;
            case CarrierKind.Trunking:
                Piece(0, length, -w, w, 0, t);
                Piece(0, length, -w, w, h - t, h);
                Piece(0, length, -w, -w + t, t, h - t);
                Piece(0, length, w - t, w, t, h - t);
                break;
            default:
                Piece(0, length, -w, w, 0, t);
                Piece(0, length, -w, -w + t, t, h);
                Piece(0, length, w - t, w, t, h);
                break;
        }

        if (tray.Divided) Piece(0, length, -t / 2, t / 2, t, h);
        return mesh.IsEmpty ? null : mesh;
    }
}

public static class CableTrayParameters
{
    public static readonly ParameterDefinition Kind = new("Carrier", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Construction);
    public static readonly ParameterDefinition Material = new("Material", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Construction);
    public static readonly ParameterDefinition SheetThickness = new("Sheet Thickness", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Sizes = new("Sizes", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition StartOffset = new("Start Offset (underside)", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Constraints);
    public static readonly ParameterDefinition EndOffset = new("End Offset (underside)", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Constraints);
    public static readonly ParameterDefinition Circuits = new("Circuits Carried", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Divided = new("Divider", ParameterDataType.YesNo, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Rule = new("Segregation", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.IdentityData);
}
