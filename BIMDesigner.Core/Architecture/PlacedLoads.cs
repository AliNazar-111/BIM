using System.Globalization;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Architecture;

/// <summary>What shape a placed load is: at a point, along a line, or over an area.</summary>
public enum PlacedLoadKind
{
    Point,
    Line,
    Area
}

/// <summary>
/// A load the designer puts on the structure (round 236): a tank or a piece of plant at a point,
/// a heavy partition or a balustrade along a line, a store or a plant deck over an area. It sits
/// on its storey's level, raised by its offset, and is put on what is under it there - a column's
/// top, a beam or a bearing wall's head, a floor or roof plate, or a floor that spans onto its
/// beams and walls - in the case of its nature: dead with the rest of what is built (G2 / D2),
/// imposed with the floors' (Q1 / L1), the roofs' imposed load (Q2 / Lr1), or snow (S1). Its
/// value is kN, kN/m or kN/m², the way it pushes down unless it is set otherwise.
/// </summary>
public sealed class PlacedLoad : Element
{
    public override BuiltInCategory Category => BuiltInCategory.StructuralLoads;

    public PlacedLoadKind Kind { get; set; } = PlacedLoadKind.Point;

    /// <summary>Where it is on plan, model millimetres: one point, a line's two ends, or an area's corners in order.</summary>
    public List<Point2D> Points { get; set; } = new();

    /// <summary>How far over its level it is, mm.</summary>
    public double Offset { get; set; }

    public LoadNature Nature { get; set; } = LoadNature.Imposed;

    /// <summary>kN at a point, kN/m along a line, kN/m² over an area.</summary>
    public double Value { get; set; } = 10;

    /// <summary>The way it pushes, a unit vector in the building's directions: down unless set otherwise.</summary>
    public Direction3D Way { get; set; } = new(0, 0, -1);

    /// <summary>What it is: "water tank", "plant".</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>A line's length, mm.</summary>
    public double Length => Kind == PlacedLoadKind.Line && Points.Count >= 2 ? Points[0].DistanceTo(Points[1]) : 0;

    /// <summary>An area's, mm².</summary>
    public double Area => Kind == PlacedLoadKind.Area && Points.Count >= 3 ? Polygon2D.Area(Points) : 0;

    /// <summary>What it comes to in all, kN.</summary>
    public double Total => Value * Kind switch
    {
        PlacedLoadKind.Line => Length / 1000,
        PlacedLoadKind.Area => Area / 1e6,
        _ => 1
    };

    /// <summary>Its force in the building's directions: kN, kN/m or kN/m².</summary>
    public Direction3D Force => new(Way.X * Value, Way.Y * Value, Way.Z * Value);

    /// <summary>Whether it has the points its kind wants.</summary>
    public bool IsWhole => Kind switch
    {
        PlacedLoadKind.Point => Points.Count >= 1,
        PlacedLoadKind.Line => Points.Count >= 2 && Length >= 1,
        _ => Points.Count >= 3 && Area >= 1
    };

    public override IEnumerable<ParameterValue> GetInstanceParameters(BimDocument document)
    {
        yield return ParameterValue.ReadOnly(PlacedLoadParameters.Kind, () => PlacedLoads.KindSaid(Kind));
        yield return ParameterValue.BindChoice(PlacedLoadParameters.Level,
            () => document.FindLevel(LevelId)?.Name ?? "<none>",
            v => { if (document.Levels.FirstOrDefault(level => level.Name == v) is { } level) LevelId = level.Id; },
            document.Levels.Select(level => level.Name).ToArray());
        yield return ParameterValue.BindValidated<double>(PlacedLoadParameters.Offset, () => Offset, v =>
        {
            if (!double.IsFinite(v) || Math.Abs(v) > 100_000) return false;
            Offset = v;
            return true;
        });

        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        yield return ParameterValue.BindChoice(PlacedLoadParameters.Nature, () => PlacedLoads.NatureSaid(Nature, us), v =>
        {
            if (PlacedLoads.Natures.FirstOrDefault(nature => PlacedLoads.NatureSaid(nature, us) == v) is var nature && PlacedLoads.Natures.Contains(nature)) Nature = nature;
        }, PlacedLoads.Natures.Select(nature => PlacedLoads.NatureSaid(nature, us)).ToArray());
        yield return ParameterValue.ReadOnly(PlacedLoadParameters.Case, () => PlacedLoads.CaseName(Nature, us));

        bool SetValue(double v)
        {
            if (!double.IsFinite(v) || v <= 0 || v > 100_000) return false;
            Value = v;
            return true;
        }

        yield return Kind switch
        {
            PlacedLoadKind.Line => ParameterValue.BindScaled(PlacedLoadParameters.LineValue, PlacedLoadParameters.LineValuePounds, Units.PoundsPerFootPerKilonewtonPerMetre, 1, () => Value, SetValue),
            PlacedLoadKind.Area => ParameterValue.BindScaled(PlacedLoadParameters.AreaValue, PlacedLoadParameters.AreaValuePounds, Units.PoundsPerSquareFootPerKilopascal, 1, () => Value, SetValue),
            _ => ParameterValue.BindScaled(PlacedLoadParameters.PointValue, PlacedLoadParameters.PointValuePounds, Units.PoundsPerKilonewton, 0, () => Value, SetValue)
        };
        yield return ParameterValue.BindChoice(PlacedLoadParameters.Direction, () => PlacedLoads.WaySaid(Way), v =>
        {
            if (PlacedLoads.Ways.FirstOrDefault(way => way.Said == v) is { Said: not null } chosen) Way = chosen.Way;
        }, PlacedLoads.Ways.Select(way => way.Said).ToArray());
        yield return ParameterValue.Bind(PlacedLoadParameters.Description, () => Description, v => Description = v?.Trim() ?? string.Empty);
        if (Kind == PlacedLoadKind.Line) yield return ParameterValue.ReadOnly(PlacedLoadParameters.Length, () => Length);
        if (Kind == PlacedLoadKind.Area) yield return ParameterValue.ReadOnly(PlacedLoadParameters.Area, () => Area / 1e6);
        yield return Units.Imperial
            ? ParameterValue.ReadOnly(PlacedLoadParameters.TotalPounds, () => Math.Round(Total * Units.PoundsPerKilonewton))
            : ParameterValue.ReadOnly(PlacedLoadParameters.Total, () => Math.Round(Total, 2));

        foreach (var parameter in GetCommonParameters(document)) yield return parameter;
    }
}

public static class PlacedLoadParameters
{
    public static readonly ParameterDefinition Kind = new("Load Kind", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition Level = new("Level", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Constraints);
    public static readonly ParameterDefinition Offset = new("Offset From Level", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Constraints);
    public static readonly ParameterDefinition Nature = new("Nature", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition Case = new("Load Case", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition PointValue = new("Load (kN)", ParameterDataType.Number, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition PointValuePounds = new("Load (lb)", ParameterDataType.Number, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition LineValue = new("Load (kN/m)", ParameterDataType.Number, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition LineValuePounds = new("Load (lb/ft)", ParameterDataType.Number, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition AreaValue = new("Load (kN/m²)", ParameterDataType.Number, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition AreaValuePounds = new("Load (psf)", ParameterDataType.Number, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition Direction = new("Direction", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition Description = new("Description", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.IdentityData);
    public static readonly ParameterDefinition Length = new("Length", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Area = new("Area (m²)", ParameterDataType.Number, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Total = new("Total (kN)", ParameterDataType.Number, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition TotalPounds = new("Total (lb)", ParameterDataType.Number, ParameterBinding.Instance, ParameterGroup.Structural);
}

/// <summary>Placed loads (round 236): what they are said as, and the geometry of putting an area of one on a plate.</summary>
public static class PlacedLoads
{
    /// <summary>The natures a placed load may be: the wind and earthquakes are worked out, not placed.</summary>
    public static readonly IReadOnlyList<LoadNature> Natures = new[] { LoadNature.Dead, LoadNature.Imposed, LoadNature.RoofImposed, LoadNature.Snow };

    /// <summary>The ways it may be set to push, and what each is called.</summary>
    public static readonly IReadOnlyList<(string Said, Direction3D Way)> Ways = new[]
    {
        ("Down", new Direction3D(0, 0, -1)), ("Up", new Direction3D(0, 0, 1)),
        ("+X", new Direction3D(1, 0, 0)), ("-X", new Direction3D(-1, 0, 0)),
        ("+Y", new Direction3D(0, 1, 0)), ("-Y", new Direction3D(0, -1, 0))
    };

    public static string KindSaid(PlacedLoadKind kind) => kind switch
    {
        PlacedLoadKind.Line => "Line load",
        PlacedLoadKind.Area => "Area load",
        _ => "Point load"
    };

    public static string NatureSaid(LoadNature nature, bool us) => nature switch
    {
        LoadNature.Dead => "Dead",
        LoadNature.RoofImposed => us ? "Roof live" : "Roof imposed",
        LoadNature.Snow => "Snow",
        _ => us ? "Live" : "Imposed"
    };

    /// <summary>The case of the loading it goes in.</summary>
    public static string CaseName(LoadNature nature, bool us) => nature switch
    {
        LoadNature.Dead => us ? "D2" : "G2",
        LoadNature.RoofImposed => us ? "Lr1" : "Q2",
        LoadNature.Snow => "S1",
        _ => us ? "L1" : "Q1"
    };

    /// <summary>The way it pushes, said: one of <see cref="Ways"/>, or how it lies on plan once turned.</summary>
    public static string WaySaid(Direction3D way)
    {
        foreach (var (said, each) in Ways)
            if (Math.Abs(way.X - each.X) < 1e-6 && Math.Abs(way.Y - each.Y) < 1e-6 && Math.Abs(way.Z - each.Z) < 1e-6) return said;
        var bearing = Math.Atan2(way.Y, way.X) * 180 / Math.PI;
        return string.Create(CultureInfo.InvariantCulture, $"At {(bearing + 360) % 360:0.#}° on plan");
    }

    /// <summary>What it is, said in a load's terms: "Placed load, water tank, 12 kN down".</summary>
    public static string Said(PlacedLoad load)
    {
        var unit = load.Kind switch { PlacedLoadKind.Line => "kN/m", PlacedLoadKind.Area => "kN/m²", _ => "kN" };
        var what = string.IsNullOrWhiteSpace(load.Description) ? string.Empty : $", {load.Description.Trim()}";
        return string.Create(CultureInfo.InvariantCulture, $"Placed {KindSaid(load.Kind).ToLowerInvariant()}{what}, {load.Value:0.##} {unit} {WaySaid(load.Way).ToLowerInvariant()}");
    }

    /// <summary>Turns a load's way about the vertical with a plan transform's way, keeping what it does up or down.</summary>
    public static Direction3D Turned(Direction3D way, Func<Vector2D, Vector2D> turn)
    {
        var flat = new Vector2D(way.X, way.Y);
        if (flat.Length < 1e-9) return way;
        var turned = turn(flat);
        var length = turned.Length;
        if (length < 1e-9) return way;
        var scale = flat.Length / length;
        return new Direction3D(turned.X * scale, turned.Y * scale, way.Z);
    }

    /// <summary>What of a polygon - any shape - lies within a convex one: the polygon cut by each of its sides, in turn.</summary>
    public static List<Point2D> ClipToConvex(IReadOnlyList<Point2D> polygon, IReadOnlyList<Point2D> convex)
    {
        var kept = polygon.ToList();
        var turning = Polygon2D.SignedArea(convex) >= 0 ? 1 : -1;
        for (var i = 0; i < convex.Count && kept.Count > 0; i++)
        {
            var (a, b) = (convex[i], convex[(i + 1) % convex.Count]);
            double Side(Point2D p) => turning * (b - a).Cross(p - a);
            var next = new List<Point2D>();
            for (var j = 0; j < kept.Count; j++)
            {
                var (p, q) = (kept[j], kept[(j + 1) % kept.Count]);
                var (sp, sq) = (Side(p), Side(q));
                if (sp >= 0) next.Add(p);
                if (sp >= 0 != sq >= 0) next.Add(p + (q - p) * (sp / (sp - sq)));
            }

            kept = next;
        }

        return kept;
    }

    /// <summary>How much of a polygon - any shape - lies within another, mm²: the first cut by each triangle of the second.</summary>
    public static double Overlap(IReadOnlyList<Point2D> polygon, IReadOnlyList<Point2D> other)
    {
        if (polygon.Count < 3 || other.Count < 3) return 0;
        if (IsConvex(other)) return Polygon2D.Area(ClipToConvex(polygon, other));
        return Polygon2D.Triangulate(other).Sum(t => Polygon2D.Area(ClipToConvex(polygon, new[] { other[t.A], other[t.B], other[t.C] })));
    }

    /// <summary>The pieces of a polygon within another, each wholly inside it: one where the other is convex, else one for each of its triangles that it reaches.</summary>
    public static List<List<Point2D>> Within(IReadOnlyList<Point2D> polygon, IReadOnlyList<Point2D> other)
    {
        var pieces = new List<List<Point2D>>();
        if (polygon.Count < 3 || other.Count < 3) return pieces;
        var parts = IsConvex(other)
            ? new[] { other }
            : Polygon2D.Triangulate(other).Select(t => (IReadOnlyList<Point2D>)new[] { other[t.A], other[t.B], other[t.C] }).ToArray();
        foreach (var part in parts)
        {
            var piece = ClipToConvex(polygon, part);
            if (piece.Count >= 3 && Polygon2D.Area(piece) >= 1) pieces.Add(piece);
        }

        return pieces;
    }

    /// <summary>Whether a polygon turns the one way at every corner.</summary>
    public static bool IsConvex(IReadOnlyList<Point2D> polygon)
    {
        var sign = 0;
        for (var i = 0; i < polygon.Count; i++)
        {
            var (a, b, c) = (polygon[i], polygon[(i + 1) % polygon.Count], polygon[(i + 2) % polygon.Count]);
            var cross = (b - a).Cross(c - b);
            if (Math.Abs(cross) < 1e-6) continue;
            var each = Math.Sign(cross);
            if (sign == 0) sign = each;
            else if (each != sign) return false;
        }

        return true;
    }
}
