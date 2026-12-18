using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Mep;

/// <summary>What a conduit is made of, and so the sizes it comes in (round 245).</summary>
public enum ConduitMaterial
{
    /// <summary>Heavy gauge galvanised steel, BS EN 61386-21, by its outside in mm.</summary>
    GalvanisedSteel,

    /// <summary>Rigid PVC, BS EN 61386-21, by its outside in mm.</summary>
    Pvc,

    /// <summary>In the US, electrical metallic tubing (NEC Article 358), by its trade size.</summary>
    Emt,

    /// <summary>Rigid metal conduit (Article 344).</summary>
    Rmc,

    /// <summary>Rigid PVC, Schedule 40 (Article 352).</summary>
    PvcSchedule40
}

/// <summary>A size a conduit comes in: what it is called, its outside and its bore, and the least radius its bends are made at on their centre line, mm.</summary>
public sealed record ConduitSize(string Name, double Nominal, double Outside, double Inside, double BendRadius)
{
    /// <summary>The section of its bore, mm².</summary>
    public double Bore => Math.PI * Inside * Inside / 4;
}

/// <summary>
/// The sizes conduits come in. In the UK steel 20 to 50 and PVC 16 to 50 by their outside, their bore that less two of the wall their type has, and their bends at an
/// inside radius of 2.5 times the outside at least, as the On-Site Guide asks. In the US the trade sizes 1/2 to 4 with the outsides and bores of the NEC's Chapter 9,
/// Table 4, and the bends of its Table 2 (one shot and full shoe benders).
/// </summary>
public static class ConduitSizes
{
    private static readonly (string Name, double Nominal, double Bend)[] Trade =
    {
        ("1/2\"", 0.5, 4), ("3/4\"", 0.75, 4.5), ("1\"", 1, 5.75), ("1-1/4\"", 1.25, 7.25), ("1-1/2\"", 1.5, 8.25),
        ("2\"", 2, 9.5), ("2-1/2\"", 2.5, 10.5), ("3\"", 3, 13), ("3-1/2\"", 3.5, 15), ("4\"", 4, 16)
    };

    private static readonly double[] EmtOutside = { 0.706, 0.922, 1.163, 1.510, 1.740, 2.197, 2.875, 3.500, 4.000, 4.500 };
    private static readonly double[] PipeOutside = { 0.840, 1.050, 1.315, 1.660, 1.900, 2.375, 2.875, 3.500, 4.000, 4.500 };
    private static readonly double[] EmtInside = { 0.622, 0.824, 1.049, 1.380, 1.610, 2.067, 2.731, 3.356, 3.834, 4.334 };
    private static readonly double[] RmcInside = { 0.632, 0.836, 1.063, 1.394, 1.624, 2.083, 2.489, 3.090, 3.570, 4.050 };
    private static readonly double[] PvcInside = { 0.602, 0.804, 1.029, 1.360, 1.590, 2.047, 2.445, 3.042, 3.521, 3.998 };

    private static IReadOnlyList<ConduitSize> Inches(double[] outside, double[] inside) =>
        Trade.Select((each, i) => new ConduitSize(each.Name, each.Nominal, outside[i] * Units.MillimetresPerInch, inside[i] * Units.MillimetresPerInch, each.Bend * Units.MillimetresPerInch)).ToList();

    private static readonly IReadOnlyList<ConduitSize> Emt = Inches(EmtOutside, EmtInside), Rmc = Inches(PipeOutside, RmcInside), Pvc40 = Inches(PipeOutside, PvcInside);

    public static IReadOnlyList<ConduitSize> Of(ConduitType type) => type.Material switch
    {
        ConduitMaterial.Emt => Emt,
        ConduitMaterial.Rmc => Rmc,
        ConduitMaterial.PvcSchedule40 => Pvc40,
        _ => (type.Material == ConduitMaterial.Pvc ? new[] { 16.0, 20, 25, 32, 38, 50 } : new[] { 20.0, 25, 32, 38, 50 })
            .Select(outside => new ConduitSize($"{outside:0}", outside, outside, Math.Max(1, outside - 2 * type.Wall), 3 * outside)).ToList()
    };

    /// <summary>The size of a type nearest an outside diameter, mm.</summary>
    public static ConduitSize Nearest(ConduitType type, double outside) => Of(type).OrderBy(size => Math.Abs(size.Outside - outside)).First();
}

/// <summary>A conduit type: what it is made of, and for a metric one its wall; its cost is by the metre, its bends, couplers and saddles with it.</summary>
public sealed class ConduitType : ElementType
{
    public ConduitType(string name, ConduitMaterial material) : base(name)
    {
        Material = material;
        Wall = material == ConduitMaterial.Pvc ? 1.9 : 1.6;
    }

    public override BuiltInCategory Category => BuiltInCategory.Conduits;

    public ConduitMaterial Material { get; set; }

    /// <summary>A metric conduit's wall, mm; a US one's is its size's.</summary>
    public double Wall { get; set; }

    /// <summary>Whether it comes in the US's trade sizes.</summary>
    public bool Inches => Material is ConduitMaterial.Emt or ConduitMaterial.Rmc or ConduitMaterial.PvcSchedule40;

    public bool Metal => Material is not (ConduitMaterial.Pvc or ConduitMaterial.PvcSchedule40);

    /// <summary>What a metre of it weighs, kg: its wall's section in steel at 7850 kg/m³, or PVC at 1400.</summary>
    public double MassPerMetre(ConduitSize size) => Math.PI * (size.Outside * size.Outside - size.Inside * size.Inside) / 4 / 1e6 * (Metal ? 7850 : 1400);

    /// <summary>The conduit types a project starts with, priced by the metre.</summary>
    public static IReadOnlyList<ConduitType> Library() => new[]
    {
        new ConduitType("Conduit - Galvanised Steel", ConduitMaterial.GalvanisedSteel) { TypeMark = "CN1", AssemblyCode = "D5010", Cost = 12m },
        new ConduitType("Conduit - PVC, Heavy Gauge", ConduitMaterial.Pvc) { TypeMark = "CN2", AssemblyCode = "D5010", Cost = 6m },
        new ConduitType("Conduit - EMT (in)", ConduitMaterial.Emt) { TypeMark = "CN3", AssemblyCode = "D5010", Cost = 13m },
        new ConduitType("Conduit - Rigid Metal, RMC (in)", ConduitMaterial.Rmc) { TypeMark = "CN4", AssemblyCode = "D5010", Cost = 30m },
        new ConduitType("Conduit - PVC Schedule 40 (in)", ConduitMaterial.PvcSchedule40) { TypeMark = "CN5", AssemblyCode = "D5010", Cost = 10m }
    };

    public static string Title(ConduitMaterial material) => material switch
    {
        ConduitMaterial.Pvc => "Rigid PVC",
        ConduitMaterial.Emt => "Electrical metallic tubing (EMT)",
        ConduitMaterial.Rmc => "Rigid metal conduit (RMC)",
        ConduitMaterial.PvcSchedule40 => "Rigid PVC, Schedule 40",
        _ => "Galvanised steel"
    };

    public ConduitType Duplicate(string name) => WithCommonOf(new ConduitType(name, Material) { Wall = Wall });

    public override IEnumerable<ParameterValue> GetTypeParameters(BimDocument? document = null)
    {
        yield return ParameterValue.BindChoice(PipeParameters.Material, () => Title(Material),
            v => { foreach (var material in Enum.GetValues<ConduitMaterial>()) if (Title(material) == v) Material = material; },
            Enum.GetValues<ConduitMaterial>().Select(Title).ToArray());
        if (!Inches)
            yield return ParameterValue.BindValidated(ConduitParameters.Wall, () => Wall, v => { if (v is < 0.5 or > 5) return false; Wall = v; return true; });
        yield return ParameterValue.ReadOnly(PipeParameters.Sizes, () => string.Join(", ", ConduitSizes.Of(this).Select(size => size.Name)));
        foreach (var parameter in GetCommonTypeParameters()) yield return parameter;
    }
}

/// <summary>
/// A length of conduit on a storey (round 245): straight from one end to the other, its centre line so high above the storey's level at each, its size, the circuits
/// whose cables are drawn through it, and whether a box to draw them in by is at either end.
/// </summary>
public sealed class Conduit : CableCarrier
{
    public override BuiltInCategory Category => BuiltInCategory.Conduits;

    /// <summary>Its outside diameter, mm.</summary>
    public double Diameter { get; set; } = 20;

    /// <summary>Whether a box its cables are drawn in by is at its start, and at its end.</summary>
    public bool BoxAtStart { get; set; }

    public bool BoxAtEnd { get; set; }

    /// <summary>Its size as its type has it.</summary>
    public ConduitSize Size(BimDocument document) =>
        document.FindType<ConduitType>(TypeId) is { } type ? ConduitSizes.Nearest(type, Diameter) : new ConduitSize($"{Diameter:0}", Diameter, Diameter, Math.Max(1, Diameter - 3.2), 3 * Diameter);

    public override (double Width, double Height, bool Round) Section(BimDocument document) => Size(document).Outside is var outside ? (outside, outside, true) : default;

    public override string SizeSaid(BimDocument document) => Size(document).Name;

    public override bool Encloses(BimDocument document) => true;

    public override IEnumerable<ParameterValue> GetInstanceParameters(BimDocument document)
    {
        var type = document.FindType<ConduitType>(TypeId);
        yield return ParameterValue.BindChoice(PipeParameters.Size, () => Size(document).Name,
            v => { if (type is not null && ConduitSizes.Of(type).FirstOrDefault(size => size.Name == v) is { } size) Diameter = size.Outside; },
            type is null ? Array.Empty<string>() : ConduitSizes.Of(type).Select(size => size.Name).ToArray());
        yield return ParameterValue.BindChoice(PipeParameters.Level, () => document.FindLevel(LevelId)?.Name ?? "<none>",
            v => { if (document.Levels.FirstOrDefault(level => level.Name == v) is { } level) LevelId = level.Id; },
            document.Levels.Select(level => level.Name).ToArray());
        yield return ParameterValue.BindValidated(PipeParameters.StartOffset, () => StartOffset, v => { if (Math.Abs(v) > 20000) return false; StartOffset = v; return true; });
        yield return ParameterValue.BindValidated(PipeParameters.EndOffset, () => EndOffset, v => { if (Math.Abs(v) > 20000) return false; EndOffset = v; return true; });
        yield return ParameterValue.ReadOnly(PipeParameters.Length, () => Length);
        yield return ParameterValue.Bind(ConduitParameters.BoxAtStart, () => BoxAtStart, v => BoxAtStart = v);
        yield return ParameterValue.Bind(ConduitParameters.BoxAtEnd, () => BoxAtEnd, v => BoxAtEnd = v);
        yield return ParameterValue.BindValidated(CableTrayParameters.Circuits, () => CableTrays.CircuitNames(document, this), v => CableTrays.SetCircuits(document, this, v));
        yield return ParameterValue.ReadOnly(PipeParameters.Carries, () => CableTrays.Describe(document, this));
        yield return ParameterValue.ReadOnly(ConduitParameters.Trace, () => ConduitRuns.Of(document, this).Describe(document));
        yield return ParameterValue.ReadOnly(CarrierParameters.Fill, () => CableFills.Describe(document, this));
        yield return ParameterValue.ReadOnly(FittingParameters.Fittings, () => CarrierFittings.Describe(document, this));
        yield return ParameterValue.ReadOnly(PipeParameters.Supports, () => Supports.Describe(document, this));
        yield return ParameterValue.Bind(CarrierParameters.FireStopped, () => FireStopped, v => FireStopped = v);
        yield return ParameterValue.ReadOnly(CarrierParameters.Wanting, () => CarrierRules.Problems(document, this) is { Count: > 0 } problems ? string.Join(" ", problems) : "None");
        foreach (var parameter in GetCommonParameters(document)) yield return parameter;
    }
}

/// <summary>
/// The conduits cables are drawn through in one pull: joined end to end from one box, fitting or open end to the next. How long they are together, and how far they
/// turn, degrees.
/// </summary>
public sealed record ConduitTrace(IReadOnlyList<Conduit> Conduits, double Length, double Turn)
{
    /// <summary>How many right angles' worth of bends it has, as the On-Site Guide counts them: a right-angle bend or a double set one each.</summary>
    public int Bends => Turn <= 10 ? 0 : (int)Math.Ceiling((Turn - 10) / 90 - 1e-9);

    public string Describe(BimDocument document)
    {
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var length = us ? $"{Length / 304.8:0.#} ft" : $"{Length / 1000:0.0#} m";
        return Turn < 1 ? $"{length}, straight" : us ? $"{length}, turning {Turn:0}° of 360" : $"{length}, {Bends} bend{(Bends == 1 ? string.Empty : "s")} ({Turn:0}°)";
    }
}

/// <summary>
/// Conduits traced from one point cables are pulled at to the next: a box at an end, a box where three or more meet or where the size changes, or a fitting with a
/// cable into it - a light, a socket, a board - that the conduit goes by way of.
/// </summary>
public static class ConduitRuns
{
    /// <summary>How near a fitting's cable connection a conduit's end is for the fitting to be its box, mm.</summary>
    public const double Reach = 100;

    /// <summary>The least between the middles of conduits standing side by side into one fitting, mm: room for a bush or a locknut on each.</summary>
    public const double Beside = 40;

    /// <summary>
    /// Where a conduit rises from a fitting's cable connection, or drops to it, going along at a height: at the connection, or - another standing there already - beside it
    /// along the fitting's width, on the side it goes to first, as far out as the fitting is still its box. In line with its other end where that is given, how far aside
    /// of its own connection it is, for the length between them to stay square. None moved aside where the whole drop is in the fitting's box, nor where no place is left.
    /// </summary>
    public static Point3D PlaceAt(BimDocument document, Component fitting, Point3D connection, double height, double outside, Point2D towards, Vector2D line = default)
    {
        var (middle, across, furthest) = (new Point2D(connection.X, connection.Y), fitting.Across, Reach - CarrierRuns.Touch);
        var standing = document.All<Conduit>().Where(conduit => conduit.Upright && conduit.Length >= 1).Select(conduit => (Ends: conduit.Ends(document), conduit.Size(document).Outside))
            .Where(each => ServiceFittings.Distance(each.Ends.Start, connection) <= Reach || ServiceFittings.Distance(each.Ends.End, connection) <= Reach)
            .Select(each => (At: new Point2D(each.Ends.Start.X, each.Ends.Start.Y), each.Outside)).ToList();
        bool Free(Vector2D aside) => standing.All(each => each.At.DistanceTo(middle + aside) >= (each.Outside + outside) / 2 + 5);
        Point3D Place(Vector2D aside) => connection with { X = connection.X + aside.X, Y = connection.Y + aside.Y };

        if (line.Length > 0.1 && line.Length <= furthest && Math.Abs(line.Cross(across)) < 1 && Free(line)) return Place(line);
        if (Math.Abs(connection.Z - height) <= Reach || Free(default)) return connection;

        var step = Math.Max(Beside, (standing.Max(each => each.Outside) + outside) / 2 + 15);
        var side = (towards - middle).Dot(across) < -1 ? -1 : 1;
        for (var n = 1; n * step <= furthest; n++)
            foreach (var sign in new[] { side, -side })
                if (Free(across * (sign * n * step))) return Place(across * (sign * n * step));
        return connection;
    }

    public static ConduitTrace Of(BimDocument document, Conduit conduit) =>
        All(document).FirstOrDefault(trace => trace.Conduits.Any(each => each.Id == conduit.Id)) ?? new ConduitTrace(new[] { conduit }, conduit.Length, 0);

    public static IReadOnlyList<ConduitTrace> All(BimDocument document) =>
        ModelCache.Of(document) is { } cache ? cache.Keep("conduit traces", document, null, null, () => Work(document)) : Work(document);

    /// <summary>Whether cables are pulled at a point where conduits' ends are: a box there, or a fitting.</summary>
    internal static bool PulledAt(BimDocument document, IReadOnlyList<RunEnd> node) =>
        node.Count != 2 || Boxed(node) || ReferenceEquals(node[0].Run, node[1].Run)
        || Math.Abs(((Conduit)node[0].Run).Diameter - ((Conduit)node[1].Run).Diameter) > 0.5 || AtFitting(document, node[0].At);

    internal static bool Boxed(IReadOnlyList<RunEnd> node) => node.Any(end => end.Run is Conduit conduit && (end.AtStart ? conduit.BoxAtStart : conduit.BoxAtEnd));

    /// <summary>Whether a point is at a fitting's or a board's cable connection.</summary>
    internal static bool AtFitting(BimDocument document, Point3D at)
    {
        IReadOnlyList<Point3D> Ports() => document.All<Component>().SelectMany(component => Connectors.Placed(document, component))
            .Where(placed => placed.Connector.Domain == ConnectorDomain.Electrical).Select(placed => placed.At).ToList();
        var ports = ModelCache.Of(document) is { } cache ? cache.Keep("cable connections", document, null, null, Ports) : Ports();
        return ports.Any(port => ServiceFittings.Distance(port, at) <= Reach);
    }

    private static IReadOnlyList<ConduitTrace> Work(BimDocument document)
    {
        var conduits = document.All<Conduit>().Where(conduit => conduit.Length >= 1).ToList();
        var group = conduits.ToDictionary(conduit => conduit.Id, conduit => conduit.Id);
        Guid Root(Guid id)
        {
            while (group[id] != id) id = group[id] = group[group[id]];
            return id;
        }

        var turns = new List<(Guid At, double Turn)>();
        foreach (var node in CarrierRuns.Meets<Conduit>(document))
        {
            if (PulledAt(document, node)) continue;
            group[Root(node[1].Run.Id)] = Root(node[0].Run.Id);
            turns.Add((node[0].Run.Id, 180 - ServiceFittings.Degrees(node[0].Away, node[1].Away)));
        }

        return conduits.GroupBy(conduit => Root(conduit.Id))
            .Select(each => new ConduitTrace(each.ToList(), each.Sum(conduit => conduit.Length), turns.Where(turn => Root(turn.At) == each.Key).Sum(turn => turn.Turn))).ToList();
    }
}

/// <summary>Conduits' sizes set as Size Conduits chooses them, as one step to undo.</summary>
public sealed class SetConduitSizesCommand : IUndoableCommand
{
    private readonly IReadOnlyList<(Conduit Conduit, double Before, double After)> _changes;

    public SetConduitSizesCommand(IEnumerable<(Conduit Conduit, ConduitSize Size)> sized)
    {
        _changes = sized.Select(entry => (entry.Conduit, entry.Conduit.Diameter, entry.Size.Outside)).ToList();
    }

    public string Name => "Size Conduits";

    public void Redo()
    {
        foreach (var (conduit, _, after) in _changes) conduit.Diameter = after;
    }

    public void Undo()
    {
        foreach (var (conduit, before, _) in _changes) conduit.Diameter = before;
    }
}

/// <summary>A conduit in 3D: a round body in the colour of what it is made of, stopping where its bends and boxes take it.</summary>
public static class ConduitModel
{
    public static ColourRgb Colour(ConduitMaterial material) => material switch
    {
        ConduitMaterial.Pvc => new ColourRgb(0xE8, 0xE8, 0xE4),
        ConduitMaterial.PvcSchedule40 => new ColourRgb(0x8C, 0x90, 0x92),
        _ => new ColourRgb(0xAC, 0xB1, 0xB6)
    };

    public static Mesh3D? Mesh(BimDocument document, Conduit conduit, (double Start, double End)? trim = null)
    {
        if (conduit.Length < 1) return null;
        var type = document.FindType<ConduitType>(conduit.TypeId);
        var size = conduit.Size(document);
        var (start, end) = ServiceFittings.Trimmed(conduit.Ends(document), trim ?? CarrierFittings.TrimOf(document, conduit));
        var mesh = new Mesh3D(conduit.Id, conduit.LevelId, MeshKind.CableTray, Colour(type?.Material ?? ConduitMaterial.GalvanisedSteel), $"{type?.Name ?? "Conduit"} {size.Name}");
        mesh.AddTube(new[] { start, end }, size.Outside / 2, 12);
        return mesh.IsEmpty ? null : mesh;
    }
}

public static class ConduitParameters
{
    public static readonly ParameterDefinition Wall = new("Wall Thickness", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition BoxAtStart = new("Draw-in Box at Start", ParameterDataType.YesNo, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition BoxAtEnd = new("Draw-in Box at End", ParameterDataType.YesNo, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Trace = new("Between Boxes", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Analytical);
}
