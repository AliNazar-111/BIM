using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Architecture;

/// <summary>A beam's cross-section: a rectangle - timber, glulam, concrete - a steel I, or a steel hollow section, round or square, as a brace usually is (round 234).</summary>
public enum BeamSection
{
    Rectangular,
    IBeam,
    HollowRound,
    HollowRectangular
}

/// <summary>What a beam is made of, for its weight and how it reads.</summary>
public enum BeamMaterial
{
    Steel,
    Timber,
    Glulam,
    Concrete
}

/// <summary>What a beam does: carries others, carries a floor, spans an opening, carries a roof - or braces the frame against what pushes it sideways, running up from one level to the next (round 234).</summary>
public enum BeamUsage
{
    Beam,
    Joist,
    Lintel,
    Purlin,
    Brace
}

/// <summary>Where a beam hangs from the line it is drawn on: its top there - under a floor - its middle, or its underside.</summary>
public enum BeamJustification
{
    Top,
    Centre,
    Bottom
}

/// <summary>
/// A beam type: its section - a steel universal beam or wide flange, or a rectangle of timber,
/// glulam or concrete - its sizes, and what it is made of.
/// </summary>
/// <summary>How a steel beam's end is joined to what holds it, where the joint is a simple one: a partial depth end plate, or a fin plate welded to the support.</summary>
public enum BeamConnection
{
    EndPlate,
    FinPlate
}

public sealed class BeamType : ElementType
{
    public BeamType(string name) : base(name)
    {
    }

    public override BuiltInCategory Category => BuiltInCategory.StructuralFraming;

    public BeamSection Section { get; set; } = BeamSection.Rectangular;

    public BeamMaterial Material { get; set; } = BeamMaterial.Timber;

    /// <summary>How deep it is, top to bottom, mm.</summary>
    public double Depth { get; set; } = 225;

    /// <summary>How wide it is, or its flanges are, mm.</summary>
    public double Width { get; set; } = 75;

    /// <summary>An I-section's web, mm.</summary>
    public double WebThickness { get; set; }

    /// <summary>An I-section's flanges, mm.</summary>
    public double FlangeThickness { get; set; }

    /// <summary>A hollow section's wall, mm: a round one's width its diameter (round 234).</summary>
    public double WallThickness { get; set; }

    /// <summary>Whether it is a hollow section, round or square.</summary>
    public bool IsHollow => Section is BeamSection.HollowRound or BeamSection.HollowRectangular;

    /// <summary>A material of the project's for it, where it has one; none for its usual colour.</summary>
    public Guid MaterialId { get; set; }

    /// <summary>Fire resistance period the member has as it is protected, e.g. "60 min", tested with what is on it. Free text, as on drawings. None for a bare member.</summary>
    public string FireRating { get; set; } = string.Empty;

    /// <summary>How deep a notch is cut out of its underside at each end, over its bearing or into a hanger, mm; none for a member left whole.</summary>
    public double EndNotch { get; set; }

    /// <summary>How far that notch runs in, mm, from the middle of the bearing to its corner - BS EN 1995-1-1 Figure 6.11's x.</summary>
    public double EndNotchLength { get; set; }

    /// <summary>How a steel one is joined at a simple end: by a partial depth end plate, the usual, or by a fin plate.</summary>
    public BeamConnection Connection { get; set; } = BeamConnection.EndPlate;

    /// <summary>The area of its section, mm²: an I's flanges and web, root radii left out; a hollow section's ring of wall - a square one's corners square, as the analysis takes them.</summary>
    public double SectionArea => Section switch
    {
        BeamSection.IBeam => 2 * Width * FlangeThickness + Math.Max(0, Depth - 2 * FlangeThickness) * WebThickness,
        BeamSection.HollowRound => Math.PI / 4 * (Width * Width - Math.Pow(Hollowed(Width), 2)),
        BeamSection.HollowRectangular => Width * Depth - Hollowed(Width) * Hollowed(Depth),
        _ => Width * Depth
    };

    /// <summary>What is left inside a hollow section's wall across a size of it; none for one with no wall given, taken solid.</summary>
    private double Hollowed(double size) => WallThickness > 0 ? Math.Max(0, size - 2 * WallThickness) : 0;

    /// <summary>
    /// The least radius of gyration of its section, mm: the root of its second moment over its area, about whichever axis it is least - what a brace's slenderness is
    /// worked from. A round hollow section's is √(D² + d²) / 4.
    /// </summary>
    public double LeastRadiusOfGyration
    {
        get
        {
            var area = SectionArea;
            if (area <= 0) return 0;
            double least;
            switch (Section)
            {
                case BeamSection.HollowRound:
                    least = Math.PI / 64 * (Math.Pow(Width, 4) - Math.Pow(Hollowed(Width), 4));
                    break;
                case BeamSection.HollowRectangular:
                {
                    var (h, b) = (Hollowed(Depth), Hollowed(Width));
                    least = Math.Min((Width * Math.Pow(Depth, 3) - b * Math.Pow(h, 3)) / 12, (Depth * Math.Pow(Width, 3) - h * Math.Pow(b, 3)) / 12);
                    break;
                }
                case BeamSection.IBeam:
                    least = (2 * FlangeThickness * Math.Pow(Width, 3) + Math.Max(0, Depth - 2 * FlangeThickness) * Math.Pow(WebThickness, 3)) / 12;
                    break;
                default:
                    least = Math.Max(Width, Depth) * Math.Pow(Math.Min(Width, Depth), 3) / 12;
                    break;
            }

            return Math.Sqrt(least / area);
        }
    }

    /// <summary>What it weighs, kg a metre: its section by what it is made of - steel 7850 kg/m³, timber and glulam 420, concrete 2400.</summary>
    public double MassPerMetre => SectionArea / 1e6 * Density(Material);

    public static double Density(BeamMaterial material) => material switch
    {
        BeamMaterial.Steel => 7850,
        BeamMaterial.Concrete => 2400,
        _ => 420
    };

    /// <summary>How it reads with no material of its own.</summary>
    public static ColourRgb Colour(BeamMaterial material) => material switch
    {
        BeamMaterial.Steel => new ColourRgb(0x8B, 0x3A, 0x2F),
        BeamMaterial.Concrete => new ColourRgb(0xB5, 0xB3, 0xAE),
        BeamMaterial.Glulam => new ColourRgb(0xD8, 0xB8, 0x86),
        _ => new ColourRgb(0xC8, 0xA8, 0x7A)
    };

    public BeamType Duplicate(string name) => WithCommonOf(new BeamType(name)
    {
        Section = Section, Material = Material, Depth = Depth, Width = Width, WebThickness = WebThickness,
        FlangeThickness = FlangeThickness, WallThickness = WallThickness, MaterialId = MaterialId, FireRating = FireRating, EndNotch = EndNotch, EndNotchLength = EndNotchLength, Connection = Connection
    });

    public override IEnumerable<ParameterValue> GetTypeParameters(BimDocument? document = null)
    {
        yield return ParameterValue.BindChoice(BeamTypeParameters.Section,
            () => EnumText.Humanise(Section),
            v => { if (EnumText.TryParse<BeamSection>(v, out var section)) Section = section; },
            EnumText.Choices<BeamSection>());
        yield return ParameterValue.BindChoice(BeamTypeParameters.Material,
            () => EnumText.Humanise(Material),
            v => { if (EnumText.TryParse<BeamMaterial>(v, out var material)) Material = material; },
            EnumText.Choices<BeamMaterial>());
        yield return Size(BeamTypeParameters.Depth, () => Depth, v => Depth = v, 50, 2000);
        yield return Size(BeamTypeParameters.Width, () => Width, v => Width = v, 20, 1000);
        yield return Size(BeamTypeParameters.WebThickness, () => WebThickness, v => WebThickness = v, 0, 100);
        yield return Size(BeamTypeParameters.FlangeThickness, () => FlangeThickness, v => FlangeThickness = v, 0, 100);
        if (IsHollow)
            yield return ParameterValue.BindValidated(BeamTypeParameters.WallThickness, () => WallThickness,
                (double v) => { if (v <= 0 || 2 * v >= Math.Min(Width, Section == BeamSection.HollowRound ? Width : Depth)) return false; WallThickness = v; return true; });
        yield return ParameterValue.ReadOnly(BeamTypeParameters.SectionArea, () => SectionArea);
        yield return ParameterValue.ReadOnly(BeamTypeParameters.Mass, () => Math.Round(MassPerMetre, 1));
        yield return ParameterValue.Bind(BeamTypeParameters.FireRating, () => FireRating, v => FireRating = v.Trim());
        yield return Size(BeamTypeParameters.EndNotch, () => EndNotch, v => EndNotch = v, 0, Math.Max(0, Depth - 20));
        yield return Size(BeamTypeParameters.EndNotchLength, () => EndNotchLength, v => EndNotchLength = v, 0, 2000);
        yield return ParameterValue.BindChoice(BeamTypeParameters.Connection,
            () => EnumText.Humanise(Connection),
            v => { if (EnumText.TryParse<BeamConnection>(v, out var connection)) Connection = connection; },
            EnumText.Choices<BeamConnection>());

        if (document is not null)
        {
            var names = document.Materials.Select(material => material.Name).OrderBy(name => name).ToArray();
            yield return ParameterValue.BindChoice(BeamTypeParameters.MaterialName,
                () => document.FindMaterial(MaterialId)?.Name ?? ComponentType.ByColour,
                v => MaterialId = document.Materials.FirstOrDefault(material => material.Name == v)?.Id ?? Guid.Empty,
                names.Prepend(ComponentType.ByColour).ToArray());
        }

        foreach (var parameter in GetCommonTypeParameters()) yield return parameter;
    }

    private static ParameterValue Size(ParameterDefinition definition, Func<double> get, Action<double> set, double least, double most) =>
        ParameterValue.BindValidated(definition, get, (double v) =>
        {
            if (v < least || v > most) return false;
            set(v);
            return true;
        });

    /// <summary>A steel section, costed by the metre at its weight - about 3 a kilogram, supplied and fixed, painted.</summary>
    private static BeamType Steel(string name, double depth, double width, double web, double flange, string mark)
    {
        var kilograms = (2 * width * flange + (depth - 2 * flange) * web) * 1e-6 * 7850;
        return new BeamType(name)
        {
            Section = BeamSection.IBeam, Material = BeamMaterial.Steel, Depth = depth, Width = width, WebThickness = web, FlangeThickness = flange, TypeMark = mark,
            Cost = Math.Round((decimal)kilograms * 3m)
        };
    }

    private static BeamType Rectangle(string name, BeamMaterial material, double width, double depth, string mark, decimal cost) =>
        new(name) { Material = material, Width = width, Depth = depth, TypeMark = mark, Cost = cost };

    /// <summary>A steel hollow section, round - its width its diameter - or square, costed by the metre at its weight as an I is, a little over for its fabrication.</summary>
    private static BeamType Hollow(string name, BeamSection section, double width, double depth, double wall, string mark)
    {
        var type = new BeamType(name) { Section = section, Material = BeamMaterial.Steel, Width = width, Depth = depth, WallThickness = wall, TypeMark = mark };
        type.Cost = Math.Round((decimal)type.MassPerMetre * 3.5m);
        return type;
    }

    /// <summary>
    /// The beams a project starts with: UK universal beams (British Steel's sizes) and US wide
    /// flanges; C24 timber joists and beams; GL24h glulam; and reinforced concrete. Each costed
    /// by the metre, supplied and fixed, at rough rates to start a cost plan with - to be put
    /// right from the office's own.
    /// </summary>
    public static IReadOnlyList<BeamType> Library() => new[]
    {
        Steel("UB 152x89x16", 152.4, 88.7, 4.5, 7.7, "B1"),
        Steel("UB 203x133x25", 203.2, 133.2, 5.7, 7.8, "B2"),
        Steel("UB 254x146x31", 251.4, 146.1, 6.0, 8.6, "B3"),
        Steel("UB 305x165x40", 303.4, 165.0, 6.0, 10.2, "B4"),
        Steel("UB 356x171x51", 355.0, 171.5, 7.4, 11.5, "B5"),
        Steel("UB 457x191x67", 453.4, 189.9, 8.5, 12.7, "B6"),
        Steel("W8x10", 200.4, 100.1, 4.3, 5.2, "W1"),
        Steel("W10x12", 250.7, 100.6, 4.8, 5.3, "W2"),
        Steel("W12x26", 310.4, 164.8, 5.8, 9.7, "W3"),
        Steel("W16x31", 403.4, 140.5, 7.0, 11.2, "W4"),
        Rectangle("Timber C24 47x150 Joist", BeamMaterial.Timber, 47, 150, "T1", 6m),
        Rectangle("Timber C24 47x200 Joist", BeamMaterial.Timber, 47, 200, "T2", 8m),
        Rectangle("Timber C24 47x225 Joist", BeamMaterial.Timber, 47, 225, "T3", 9m),
        Rectangle("Timber C24 75x225", BeamMaterial.Timber, 75, 225, "T4", 15m),
        Rectangle("Glulam GL24h 90x270", BeamMaterial.Glulam, 90, 270, "G1", 55m),
        Rectangle("Glulam GL24h 115x315", BeamMaterial.Glulam, 115, 315, "G2", 80m),
        Rectangle("Glulam GL24h 140x360", BeamMaterial.Glulam, 140, 360, "G3", 110m),
        Rectangle("Concrete 300x500", BeamMaterial.Concrete, 300, 500, "C1", 180m),
        Rectangle("Concrete 300x600", BeamMaterial.Concrete, 300, 600, "C2", 210m),
        // Braces: hot-finished hollow sections (BS EN 10210-2), and the US's HSS at their design wall, 0.93 of the nominal (AISC 360-16 B4.2).
        Hollow("CHS 88.9x5.0", BeamSection.HollowRound, 88.9, 88.9, 5.0, "X1"),
        Hollow("CHS 114.3x6.3", BeamSection.HollowRound, 114.3, 114.3, 6.3, "X2"),
        Hollow("CHS 139.7x8.0", BeamSection.HollowRound, 139.7, 139.7, 8.0, "X3"),
        Hollow("SHS 100x100x6.3", BeamSection.HollowRectangular, 100, 100, 6.3, "X4"),
        Hollow("SHS 150x150x8.0", BeamSection.HollowRectangular, 150, 150, 8.0, "X5"),
        Hollow("HSS4.500x0.237", BeamSection.HollowRound, 114.3, 114.3, 5.61, "X6"),
        Hollow("HSS4x4x1/4", BeamSection.HollowRectangular, 101.6, 101.6, 5.92, "X7")
    };
}

public static class BeamTypeParameters
{
    public static readonly ParameterDefinition Section = new("Section", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Construction);
    public static readonly ParameterDefinition Material = new("Structural Material", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.MaterialsAndFinishes);
    public static readonly ParameterDefinition MaterialName = new("Material", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.MaterialsAndFinishes);
    public static readonly ParameterDefinition Depth = new("Depth", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Width = new("Width", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition WebThickness = new("Web Thickness", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition FlangeThickness = new("Flange Thickness", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition WallThickness = new("Wall Thickness", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition SectionArea = new("Section Area", ParameterDataType.Area, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Mass = new("Mass per Metre", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition FireRating = new("Fire Rating", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.IdentityData);
    public static readonly ParameterDefinition EndNotch = new("End Notch Depth", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Construction);
    public static readonly ParameterDefinition EndNotchLength = new("End Notch Length", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Construction);
    public static readonly ParameterDefinition Connection = new("End Connection", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Construction);
}

/// <summary>
/// A beam: a member spanning between two points in plan, hung from its level - its top there,
/// as under a floor, unless it is told otherwise - and each end raised or lowered from it, so it
/// can slope. What it passes over is measured against its underside: a stair's headroom, a
/// door's head.
/// </summary>
public sealed class Beam : Element
{
    public override BuiltInCategory Category => BuiltInCategory.StructuralFraming;

    public Point2D Start { get; set; }

    public Point2D End { get; set; }

    /// <summary>How far its line is above its level at its start, and at its end, mm - its end above its end level where it has one.</summary>
    public double StartOffset { get; set; }

    public double EndOffset { get; set; }

    /// <summary>The level its end's offset is from - a brace's top, up at the next floor - so it follows that level; none for its own reference level (round 234).</summary>
    public Guid EndLevelId { get; set; }

    public BeamJustification Justification { get; set; } = BeamJustification.Top;

    public BeamUsage Usage { get; set; } = BeamUsage.Beam;

    /// <summary>How each end is held where it meets what carries it, in the analytical model: pinned - a simple connection - unless it is set fixed.</summary>
    public MemberRelease StartRelease { get; set; }

    public MemberRelease EndRelease { get; set; }

    public double Length => Start.DistanceTo(End);

    /// <summary>A concrete beam's bars - "2 H16" top, "3 H20" bottom - and its links, "H8 @ 200"; none given where empty (round 181).</summary>
    public string TopBars { get; set; } = string.Empty;

    public string BottomBars { get; set; } = string.Empty;

    public string Links { get; set; } = string.Empty;

    /// <summary>Whether its top bars are bent down at both ends into a U, and its bottom bars up (BS 8666 shape 21; round 241).</summary>
    public BarEnds TopBarEnds { get; set; }

    public BarEnds BottomBarEnds { get; set; }

    /// <summary>A steel beam's joint at each end as it is made - "End plate 150 x 250 x 10 S275, 6 M20 8.8 in 3 rows at 70, 90 gauge, 6 fillets"; none given where empty (round 182).</summary>
    public string StartJoint { get; set; } = string.Empty;

    public string EndJoint { get; set; } = string.Empty;

    public override IEnumerable<ParameterValue> GetInstanceParameters(BimDocument document)
    {
        yield return ParameterValue.BindChoice(BeamParameters.ReferenceLevel,
            () => document.FindLevel(LevelId)?.Name ?? "<none>",
            v => { if (document.Levels.FirstOrDefault(level => level.Name == v) is { } level) LevelId = level.Id; },
            document.Levels.Select(level => level.Name).ToArray());
        yield return ParameterValue.BindValidated(BeamParameters.StartOffset, () => StartOffset, (double v) => Offset(v, value => StartOffset = value));
        yield return ParameterValue.BindValidated(BeamParameters.EndOffset, () => EndOffset, (double v) => Offset(v, value => EndOffset = value));
        if (Usage == BeamUsage.Brace || EndLevelId != Guid.Empty)
            yield return ParameterValue.BindChoice(BeamParameters.EndLevel,
                () => document.FindLevel(EndLevelId)?.Name ?? BeamParameters.OwnLevel,
                v => EndLevelId = document.Levels.FirstOrDefault(level => level.Name == v)?.Id ?? Guid.Empty,
                document.Levels.Select(level => level.Name).Prepend(BeamParameters.OwnLevel).ToArray());
        yield return ParameterValue.BindChoice(BeamParameters.Justification,
            () => EnumText.Humanise(Justification),
            v => { if (EnumText.TryParse<BeamJustification>(v, out var justification)) Justification = justification; },
            EnumText.Choices<BeamJustification>());
        yield return ParameterValue.BindChoice(BeamParameters.Usage,
            () => EnumText.Humanise(Usage),
            v => { if (EnumText.TryParse<BeamUsage>(v, out var usage)) Usage = usage; },
            EnumText.Choices<BeamUsage>());
        yield return ParameterValue.ReadOnly(BeamParameters.Length, () => Beams.TrueLength(document, this));
        yield return ParameterValue.ReadOnly(BeamParameters.TopElevation, () => Beams.Top(document, this, 0));
        yield return ParameterValue.ReadOnly(BeamParameters.BottomElevation, () => Math.Min(Beams.Bottom(document, this, 0), Beams.Bottom(document, this, 1)));
        yield return ParameterValue.ReadOnly(BeamParameters.Mass, () => Math.Round(Beams.TypeOf(document, this).MassPerMetre * Beams.TrueLength(document, this) / 1000, 1));
        yield return ParameterValue.ReadOnly(BeamParameters.Volume, () => Beams.TypeOf(document, this).SectionArea * Beams.TrueLength(document, this));
        if (Usage == BeamUsage.Brace) yield return ParameterValue.ReadOnly(BeamParameters.Slenderness, () => Math.Round(Beams.Slenderness(document, this)));
        yield return ParameterValue.ReadOnly(BeamParameters.Rule, () => Beams.Verdict(document, this));
        yield return AnalyticalParameters.Release(AnalyticalParameters.StartRelease, () => StartRelease, v => StartRelease = v);
        yield return AnalyticalParameters.Release(AnalyticalParameters.EndRelease, () => EndRelease, v => EndRelease = v);
        yield return AnalyticalParameters.Said(document, this);
        if (Reinforcement.IsConcrete(document, this))
        {
            yield return ParameterValue.BindValidated(DeepFoundationParameters.TopBars, () => TopBars, v => RaftFoundation.Spec(v, x => TopBars = x));
            yield return ParameterValue.BindValidated(DeepFoundationParameters.BottomBars, () => BottomBars, v => RaftFoundation.Spec(v, x => BottomBars = x));
            yield return ParameterValue.BindValidated(DeepFoundationParameters.Links, () => Links, v => RaftFoundation.Spec(v, x => Links = x));
            yield return BarShapeParameters.Ends(BarShapeParameters.TopBarEnds, "Bent Down", () => TopBarEnds, v => TopBarEnds = v);
            yield return BarShapeParameters.Ends(BarShapeParameters.BottomBarEnds, "Bent Up", () => BottomBarEnds, v => BottomBarEnds = v);
            yield return ParameterValue.ReadOnly(BarShapeParameters.Shapes, () => Reinforcement.ShapesSaid(document, this));
        }

        if (Beams.TypeOf(document, this) is { Section: BeamSection.IBeam, Material: BeamMaterial.Steel })
        {
            yield return ParameterValue.BindValidated(BeamParameters.StartJoint, () => StartJoint, v => SteelJoints.Take(v, x => StartJoint = x));
            yield return ParameterValue.BindValidated(BeamParameters.EndJoint, () => EndJoint, v => SteelJoints.Take(v, x => EndJoint = x));
        }

        foreach (var parameter in GetCommonParameters(document)) yield return parameter;
    }

    private static bool Offset(double value, Action<double> set)
    {
        if (!double.IsFinite(value) || Math.Abs(value) > 20000) return false;
        set(value);
        return true;
    }
}

public static class BeamParameters
{
    public static readonly ParameterDefinition ReferenceLevel = new("Reference Level", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Constraints);
    public static readonly ParameterDefinition StartOffset = new("Start Level Offset", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Constraints);
    public static readonly ParameterDefinition EndOffset = new("End Level Offset", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Constraints);
    public static readonly ParameterDefinition EndLevel = new("End Level", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Constraints);
    public static readonly ParameterDefinition Slenderness = new("Slenderness", ParameterDataType.Number, ParameterBinding.Instance, ParameterGroup.Structural);

    /// <summary>The End Level's choice for an end measured from the beam's own reference level.</summary>
    public const string OwnLevel = "(Reference Level)";
    public static readonly ParameterDefinition Justification = new("z-Justification", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Constraints);
    public static readonly ParameterDefinition Usage = new("Structural Usage", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Length = new("Length", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition TopElevation = new("Elevation at Top", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition BottomElevation = new("Elevation at Bottom", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Mass = new("Mass", ParameterDataType.Number, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Volume = new("Volume", ParameterDataType.Volume, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Rule = new("Clearances", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.IdentityData);
    public static readonly ParameterDefinition StartJoint = new(SteelJoints.StartField, ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition EndJoint = new(SteelJoints.EndField, ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Structural);
}

/// <summary>
/// Where a beam is: its footprint, how high its top and its underside are along it, what it
/// passes over too low; and its shape in 3D.
/// </summary>
public static class Beams
{
    private static readonly BeamType Fallback = BeamType.Library()[1];

    public static BeamType TypeOf(BimDocument document, Beam beam) => document.FindType<BeamType>(beam.TypeId) ?? Fallback;

    /// <summary>Its line's height at a point along it, from its start (0) to its end (1): its start above its level, its end above its end level where it has one.</summary>
    public static double Line(BimDocument document, Beam beam, double t)
    {
        var level = document.FindLevel(beam.LevelId)?.Elevation ?? 0;
        var (start, end) = (level + beam.StartOffset, EndLevelOf(document, beam) + beam.EndOffset);
        return start + (end - start) * Math.Clamp(t, 0, 1);
    }

    /// <summary>The height its end's offset is from: its end level's, or its own level's where it has none, or that level is gone.</summary>
    public static double EndLevelOf(BimDocument document, Beam beam) =>
        (beam.EndLevelId != Guid.Empty ? document.FindLevel(beam.EndLevelId) : null)?.Elevation ?? document.FindLevel(beam.LevelId)?.Elevation ?? 0;

    /// <summary>Its length along it, mm, its rise and all: what a brace or a sloping beam is cut to, and weighs.</summary>
    public static double TrueLength(BimDocument document, Beam beam)
    {
        var rise = Line(document, beam, 1) - Line(document, beam, 0);
        return Math.Sqrt(beam.Length * beam.Length + rise * rise);
    }

    /// <summary>How slender it is: its length along it over the least radius of gyration of its section - what a brace in compression is kept within.</summary>
    public static double Slenderness(BimDocument document, Beam beam)
    {
        var radius = TypeOf(document, beam).LeastRadiusOfGyration;
        return radius > 0 ? TrueLength(document, beam) / radius : double.PositiveInfinity;
    }

    /// <summary>
    /// The most slender a brace is kept to: 180 in the UK, as BS 5950-1 4.7.3.2(a) set it for a member carrying more than the wind, still the
    /// rule of thumb under the Eurocode, which sets none; 200 in the US, as AISC 360-16's user note to E2 has it.
    /// </summary>
    public static double SlendernessLimit(BimDocument document) => document.ProjectInformation.ClearanceStandard.IsUs() ? 200 : 180;

    /// <summary>Its top at a point along it.</summary>
    public static double Top(BimDocument document, Beam beam, double t)
    {
        var depth = TypeOf(document, beam).Depth;
        return Line(document, beam, t) + beam.Justification switch
        {
            BeamJustification.Centre => depth / 2,
            BeamJustification.Bottom => depth,
            _ => 0
        };
    }

    /// <summary>Its underside at a point along it.</summary>
    public static double Bottom(BimDocument document, Beam beam, double t) => Top(document, beam, t) - TypeOf(document, beam).Depth;

    /// <summary>How far along it a point in plan is, its start 0 and its end 1.</summary>
    public static double Along(Beam beam, Point2D at)
    {
        var way = beam.End - beam.Start;
        var length = way.Dot(way);
        return length < 1e-9 ? 0 : Math.Clamp((at - beam.Start).Dot(way) / length, 0, 1);
    }

    /// <summary>Its underside over a point in plan.</summary>
    public static double UndersideAt(BimDocument document, Beam beam, Point2D at) => Bottom(document, beam, Along(beam, at));

    /// <summary>Its footprint in plan: as wide as it is, from end to end - each end cut back to the face of a column, or of a beam it frames into.</summary>
    public static IReadOnlyList<Point2D> Footprint(BimDocument document, Beam beam)
    {
        var (start, end) = Ends(document, beam);
        return Band(start, end, TypeOf(document, beam).Width / 2);
    }

    private static IReadOnlyList<Point2D> Band(Point2D start, Point2D end, double half)
    {
        var across = (end - start).NormalisedOrDefault(Vector2D.UnitX).PerpendicularLeft() * half;
        return new[] { start - across, end - across, end + across, start + across };
    }

    /// <summary>
    /// Its ends as it is built: each cut back to the face of the column it lands on, or to the
    /// side of the beam it frames into - a joist into a beam, a beam into a girder - where its
    /// heights meet. Its line runs on to where it was drawn; what is built stops at the face.
    /// </summary>
    public static (Point2D Start, Point2D End) Ends(BimDocument document, Beam beam)
    {
        if (beam.Length < 1) return (beam.Start, beam.End);
        var (top, bottom) = (Math.Max(Top(document, beam, 0), Top(document, beam, 1)), Math.Min(Bottom(document, beam, 0), Bottom(document, beam, 1)));
        return (Trimmed(document, beam, beam.Start, beam.End, top, bottom).At, Trimmed(document, beam, beam.End, beam.Start, top, bottom).At);
    }

    /// <summary>What an end of a beam is cut back to: the column it lands on, or the beam it frames into; none where it runs on to nothing.</summary>
    public static Element? HeldBy(BimDocument document, Beam beam, bool atStart)
    {
        if (beam.Length < 1) return null;
        var (top, bottom) = (Math.Max(Top(document, beam, 0), Top(document, beam, 1)), Math.Min(Bottom(document, beam, 0), Bottom(document, beam, 1)));
        return (atStart ? Trimmed(document, beam, beam.Start, beam.End, top, bottom) : Trimmed(document, beam, beam.End, beam.Start, top, bottom)).By;
    }

    private static (Point2D At, Element? By) Trimmed(BimDocument document, Beam beam, Point2D end, Point2D other, double top, double bottom)
    {
        foreach (var column in document.All<Column>())
        {
            if (document.FindType<ColumnType>(column.TypeId) is not { } type) continue;
            if (column.GetBaseElevation(document) >= top || column.GetTopElevation(document) <= bottom) continue;
            var outline = column.Outline(type);
            if (outline.Count >= 3 && Polygon2D.Contains(outline, end)) return (Exit(outline, end, other) ?? end, column);
        }

        // A brace carries no beam's end: it is framed to, not into.
        foreach (var carrier in document.All<Beam>().Where(carrier => carrier.Usage != BeamUsage.Brace))
        {
            if (ReferenceEquals(carrier, beam) || FramesInto(document, end, other, carrier, top, bottom) is not { } face) continue;
            return (Exit(face, end, other) ?? end, carrier);
        }

        return (end, null);
    }

    /// <summary>
    /// The footprint of a beam another's end frames into: where the end lies in it, along its
    /// side - not at its own end, where two beams meet at a corner, nor running along it, as one
    /// laid over another in line does - and their heights meet.
    /// </summary>
    private static IReadOnlyList<Point2D>? FramesInto(BimDocument document, Point2D end, Point2D other, Beam carrier, double top, double bottom)
    {
        if (carrier.Length < 1 || Top(document, carrier, 0.5) <= bottom || Bottom(document, carrier, 0.5) >= top) return null;
        var half = TypeOf(document, carrier).Width / 2;
        var way = carrier.End - carrier.Start;
        if (Math.Abs((end - other).NormalisedOrDefault(Vector2D.UnitX).Cross(way.NormalisedOrDefault(Vector2D.UnitX))) < Math.Sin(Math.PI / 18)) return null;
        var along = (end - carrier.Start).Dot(way) / way.Dot(way);
        var margin = (half + 1) / carrier.Length;
        if (along <= margin || along >= 1 - margin) return null;
        var footprint = Band(carrier.Start, carrier.End, half);
        return Polygon2D.Contains(footprint, end) ? footprint : null;
    }

    /// <summary>Where a line from inside an outline toward a point leaves it: its first crossing of the outline's edges.</summary>
    private static Point2D? Exit(IReadOnlyList<Point2D> outline, Point2D from, Point2D toward)
    {
        var way = toward - from;
        double? nearest = null;
        for (var i = 0; i < outline.Count; i++)
        {
            var (a, b) = (outline[i], outline[(i + 1) % outline.Count]);
            var edge = b - a;
            var denominator = way.Cross(edge);
            if (Math.Abs(denominator) < 1e-12) continue;
            var t = (a - from).Cross(edge) / denominator;
            var u = (a - from).Cross(way) / denominator;
            if (t <= 1e-9 || t > 1 || u < -1e-9 || u > 1 + 1e-9) continue;
            if (nearest is not { } known || t < known) nearest = t;
        }

        return nearest is { } at ? from + way * at : null;
    }

    /// <summary>
    /// What carries an end of a beam: a column it lands on, a wall it bears on or is built into, a
    /// beam it frames into - whichever stands under it, up to its underside. None where nothing is.
    /// </summary>
    public static string? CarriedBy(BimDocument document, Beam beam, Point2D end)
    {
        var bottom = Bottom(document, beam, Along(beam, end));
        foreach (var column in document.All<Column>())
        {
            if (document.FindType<ColumnType>(column.TypeId) is not { } type) continue;
            var outline = column.Outline(type);
            if (outline.Count >= 3 && Polygon2D.Contains(outline, end) && column.GetTopElevation(document) >= bottom - 50 && column.GetBaseElevation(document) < bottom) return "a column";
        }

        // On a wall - its end on the wall's end or face counted, as a beam snapped to a corner is.
        bool On(StairModel.WallBand wall) => wall.Holds(end)
            || Enumerable.Range(0, wall.Band.Count).Any(i => Line2D.DistanceFromSegment(end, wall.Band[i], wall.Band[(i + 1) % wall.Band.Count]) <= 5);
        if (StairModel.WallBands(document).Any(wall => On(wall) && wall.Top >= bottom - 50 && wall.Base < bottom)) return "a wall";

        // On a beam under it - up to its underside, not one far below in another storey.
        foreach (var carrier in document.All<Beam>().Where(other => !ReferenceEquals(other, beam) && other.Length >= 1 && other.Usage != BeamUsage.Brace))
            if (Polygon2D.Contains(Band(carrier.Start, carrier.End, TypeOf(document, carrier).Width / 2 + 1), end)
                && UndersideAt(document, carrier, end) < bottom + TypeOf(document, beam).Depth
                && Top(document, carrier, Along(carrier, end)) >= bottom - 50)
                return "a beam";

        return null;
    }

    /// <summary>
    /// The longest stretch of a beam between what carries it, mm: from end to end, broken at each column, wall or beam carrying it along the way -
    /// a porch's beam over its posts spans from post to post (round 153).
    /// </summary>
    public static double LongestSpan(BimDocument document, Beam beam)
    {
        var length = beam.Length;
        if (length < 1) return 0;
        var unit = (beam.End - beam.Start) / length;
        var line = Line2D.Through(beam.Start, beam.End);
        var along = new List<double>();
        foreach (var column in document.All<Column>())
            along.Add((column.Location - beam.Start).Dot(unit));
        foreach (var wall in document.Walls)
            if (Line2D.TryIntersect(line, Line2D.Through(wall.Start, wall.End), out var crossing) && Line2D.DistanceFromSegment(crossing, wall.Start, wall.End) < 1)
                along.Add((crossing - beam.Start).Dot(unit));
        foreach (var other in document.All<Beam>().Where(other => !ReferenceEquals(other, beam) && other.Length >= 1 && other.Usage != BeamUsage.Brace))
            if (Line2D.TryIntersect(line, Line2D.Through(other.Start, other.End), out var crossing) && Line2D.DistanceFromSegment(crossing, other.Start, other.End) < 1)
                along.Add((crossing - beam.Start).Dot(unit));

        var supports = along.Where(t => t > 1 && t < length - 1).Distinct().Where(t => CarriedBy(document, beam, beam.Start + unit * t) is not null).ToList();
        supports.Add(0);
        supports.Add(length);
        supports.Sort();
        return Enumerable.Range(1, supports.Count - 1).Max(i => supports[i] - supports[i - 1]);
    }

    /// <summary>
    /// The lowest its underside comes over a region in plan - a step, a doorway - where it passes
    /// over it, measured where they overlap; none where it does not.
    /// </summary>
    public static double? LowestOver(BimDocument document, Beam beam, IReadOnlyList<Point2D> region)
    {
        var over = PolygonBoolean.Combine(Footprint(document, beam), region, BooleanOperation.Intersection);
        if (over.Sum(piece => piece.Area) < 100) return null;
        return over.SelectMany(piece => piece.Outer).Min(point => UndersideAt(document, beam, point));
    }

    /// <summary>
    /// What a beam comes down too low over: a doorway it crosses below the door's head. Each
    /// said, with how low it comes and how high the head is.
    /// </summary>
    public static IReadOnlyList<string> Problems(BimDocument document, Beam beam)
    {
        var problems = new List<string>();
        if (beam.Length < 1)
        {
            problems.Add("It has no length.");
            return problems;
        }

        if (beam.Usage == BeamUsage.Brace) return BraceProblems(document, beam, problems);

        // Each end carried by something: a column, a wall, a beam.
        if (CarriedBy(document, beam, beam.Start) is null) problems.Add("Its start rests on nothing: no column, wall or beam carries it there.");
        if (CarriedBy(document, beam, beam.End) is null) problems.Add("Its end rests on nothing: no column, wall or beam carries it there.");

        // Deep enough for its span, as a floor's beams are first sized: a span of about 19 times
        // its depth for solid timber (as TRADA's span tables come out for joists at 400 centres),
        // 18 for glulam, 20 for steel and concrete. A rule of thumb, not a calculation. Its span the
        // longest stretch between what carries it, not its length over posts along it (round 153).
        var type = TypeOf(document, beam);
        var ratio = type.Material switch { BeamMaterial.Timber => 19, BeamMaterial.Glulam => 18, _ => 20 };
        var span = LongestSpan(document, beam);
        if (type.Depth > 0 && span > ratio * type.Depth + 0.5)
            problems.Add($"It spans {Units.Metres(span, "0.0")}{(span < beam.Length - 1 ? " between its supports" : string.Empty)} on a section {Units.Bare(type.Depth)} deep - more than the {ratio} times its depth a floor's {EnumText.Humanise(type.Material).ToLowerInvariant()} beam is first sized at: have an engineer check it, or take a deeper section.");

        foreach (var door in document.All<Door>())
        {
            if (document.Find<Wall>(door.HostWallId) is not { } wall || document.GetWallType(wall) is not { } wallType) continue;
            if (document.FindType<DoorType>(door.TypeId) is not { } doorType) continue;
            var (from, to) = door.GetSpan(doorType);
            var half = wallType.Structure.TotalWidth / 2 + 1;
            var doorway = new[] { wall.PointAt(wallType.Structure, from, -half), wall.PointAt(wallType.Structure, to, -half), wall.PointAt(wallType.Structure, to, half), wall.PointAt(wallType.Structure, from, half) };
            var head = wall.GetBaseElevation(document) + door.SillHeight + doorType.Height;
            if (LowestOver(document, beam, doorway) is { } low && low < head - 0.5 && low > wall.GetBaseElevation(document) + door.SillHeight)
                problems.Add($"Its underside comes down to {Units.Bare(low)} across the doorway{(string.IsNullOrEmpty(door.Mark) ? "" : $" of door {door.Mark}")}, below the door's head at {Units.Bare(head)}: raise it, or carry it over the door as a lintel.");
        }

        return problems;
    }

    /// <summary>
    /// A brace's: each end on a column - between its foot and its top - or on a beam, where the frame it braces is; slender no more than a member in
    /// compression is kept to; and not across a doorway below its head.
    /// </summary>
    private static IReadOnlyList<string> BraceProblems(BimDocument document, Beam beam, List<string> problems)
    {
        foreach (var (atStart, which) in new[] { (true, "start"), (false, "end") })
            if (BracedTo(document, beam, atStart) is null)
                problems.Add($"Its {which} meets nothing: no column or beam is there for it to brace, at {Units.Bare(Line(document, beam, atStart ? 0 : 1))}.");

        var (slenderness, limit) = (Slenderness(document, beam), SlendernessLimit(document));
        if (slenderness > limit + 0.5)
        {
            var type = TypeOf(document, beam);
            problems.Add($"It is {slenderness:0} slender - its length of {Units.Metres(TrueLength(document, beam), "0.00")} over the {type.LeastRadiusOfGyration:0.0} mm radius of gyration of {type.Name} - more than the {limit:0} a brace in compression is kept to ({(limit >= 200 ? "AISC 360-16, the user note to E2" : "BS 5950-1 4.7.3.2(a), the usual rule")}): take a bigger section, or cross it with another and join them where they cross.");
        }

        foreach (var door in document.All<Door>())
        {
            if (document.Find<Wall>(door.HostWallId) is not { } wall || document.GetWallType(wall) is not { } wallType) continue;
            if (document.FindType<DoorType>(door.TypeId) is not { } doorType) continue;
            var (from, to) = door.GetSpan(doorType);
            var half = wallType.Structure.TotalWidth / 2 + 1;
            var doorway = new[] { wall.PointAt(wallType.Structure, from, -half), wall.PointAt(wallType.Structure, to, -half), wall.PointAt(wallType.Structure, to, half), wall.PointAt(wallType.Structure, from, half) };
            var head = wall.GetBaseElevation(document) + door.SillHeight + doorType.Height;
            if (LowestOver(document, beam, doorway) is { } low && low < head - 0.5)
                problems.Add($"It crosses the doorway{(string.IsNullOrEmpty(door.Mark) ? "" : $" of door {door.Mark}")} at {Units.Bare(low)}, below the door's head at {Units.Bare(head)}: brace another bay, or frame the door with a portal.");
        }

        return problems;
    }

    /// <summary>
    /// What an end of a brace meets: a column it lands on - in plan inside it or by its middle, between its foot and 600 mm over its top - or a beam it runs to, its end
    /// on the beam's line in plan and within 600 mm of its height there. None where it stops in the air.
    /// </summary>
    public static Element? BracedTo(BimDocument document, Beam brace, bool atStart)
    {
        var (end, height) = atStart ? (brace.Start, Line(document, brace, 0)) : (brace.End, Line(document, brace, 1));
        foreach (var column in document.All<Column>().Where(column => column.Structural))
        {
            if (document.FindType<ColumnType>(column.TypeId) is not { } type) continue;
            var outline = column.Outline(type);
            if (!(outline.Count >= 3 && Polygon2D.Contains(outline, end)) && end.DistanceTo(column.Location) > 150) continue;
            if (height >= column.GetBaseElevation(document) - 50 && height <= column.GetTopElevation(document) + 600) return column;
        }

        foreach (var beam in document.All<Beam>().Where(other => !ReferenceEquals(other, brace) && other.Length >= 1 && other.Usage != BeamUsage.Brace))
        {
            var t = Along(beam, end);
            var foot = beam.Start + (beam.End - beam.Start) * t;
            if (foot.DistanceTo(end) <= TypeOf(document, beam).Width / 2 + 100 && Math.Abs(Line(document, beam, t) - height) <= 600) return beam;
        }

        return null;
    }

    public static string Verdict(BimDocument document, Beam beam)
    {
        var problems = Problems(document, beam);
        return problems.Count == 0 ? "Clear" : string.Join(" ", problems);
    }

    /// <summary>
    /// A beam in 3D: its section carried from end to end - an I's flanges and web, or a
    /// rectangle - its top stopping under the floor or flat roof it is set into, where it is.
    /// </summary>
    public static Mesh3D? Mesh(BimDocument document, Beam beam) => Mesh(document, beam, beam.Id);

    /// <summary>A beam in 3D as another element's - a joist of a joist layout, picked as the layout.</summary>
    public static Mesh3D? Mesh(BimDocument document, Beam beam, Guid elementId)
    {
        if (beam.Length < 1) return null;
        var type = TypeOf(document, beam);
        var material = document.FindMaterial(type.MaterialId);
        var mesh = new Mesh3D(elementId, beam.LevelId, MeshKind.Beam, material?.SurfaceColour ?? BeamType.Colour(type.Material), material?.Name ?? EnumText.Humanise(type.Material));
        var (start, end) = Ends(document, beam);

        var along = (beam.End - beam.Start).NormalisedOrDefault(Vector2D.UnitX);
        var across = along.PerpendicularLeft();
        double Top(Point2D at) => Beams.Top(document, beam, Along(beam, at));
        double Bottom(Point2D at) => Beams.Bottom(document, beam, Along(beam, at));
        double Clip(Point2D at) => Embedding(document, beam, at);
        IReadOnlyList<Point2D> Strip(double half) => Band(start, end, half);

        // Each part of its section from so low to so high, cut off where the slab it is set into is: nothing of a part wholly in it.
        void Part(double half, Func<Point2D, double> low, Func<Point2D, double> high)
        {
            double High(Point2D at) => Math.Min(high(at), Clip(at));
            if (High(start) <= low(start) + 0.5 && High(end) <= low(end) + 0.5) return;
            mesh.AddExtrusion(Strip(half), low, at => Math.Max(low(at), High(at)));
        }

        // A brace, or a round section, swept along its axis: square to it, not cut plumb as a level beam is.
        if (beam.Usage == BeamUsage.Brace || type.Section == BeamSection.HollowRound)
        {
            Swept(mesh, type, Point3D.On(start, (Top(start) + Bottom(start)) / 2), Point3D.On(end, (Top(end) + Bottom(end)) / 2), across);
            return mesh.IsEmpty ? null : mesh;
        }

        if (type.Section == BeamSection.IBeam && type.FlangeThickness > 0 && type.WebThickness > 0)
        {
            var flange = type.FlangeThickness;
            Part(type.Width / 2, Bottom, at => Bottom(at) + flange);
            Part(type.WebThickness / 2, at => Bottom(at) + flange, at => Top(at) - flange);
            Part(type.Width / 2, at => Top(at) - flange, Top);
        }
        else Part(type.Width / 2, Bottom, Top);

        return mesh.IsEmpty ? null : mesh;
    }

    /// <summary>
    /// A member's section carried straight from one point to another, square to its length: a round one as a tube, a rectangle or a hollow square as a box, an I as
    /// its flanges and web - its width across it level, its depth up square to it.
    /// </summary>
    internal static void Swept(Mesh3D mesh, BeamType type, Point3D from, Point3D to, Vector2D across)
    {
        var (dx, dy, dz) = (to.X - from.X, to.Y - from.Y, to.Z - from.Z);
        var length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        if (length < 1) return;
        if (type.Section == BeamSection.HollowRound)
        {
            mesh.AddTube(new[] { from, to }, type.Width / 2, 16);
            return;
        }

        // Its way along, its width's way across - level - and its depth's way up, square to both.
        var (x, y, z) = (dx / length, dy / length, dz / length);
        var (ux, uy, uz) = (across.Y * z - 0 * y, 0 * x - across.X * z, across.X * y - across.Y * x);
        var up = Math.Sqrt(ux * ux + uy * uy + uz * uz);
        if (up < 1e-9) return;
        if (uz < 0) (ux, uy, uz) = (-ux, -uy, -uz);
        (ux, uy, uz) = (ux / up, uy / up, uz / up);

        Point3D At(Point3D on, double side, double high) => new(on.X + across.X * side + ux * high, on.Y + across.Y * side + uy * high, on.Z + uz * high);
        void Box(double left, double right, double low, double high)
        {
            if (right - left < 0.1 || high - low < 0.1) return;
            var ring = new[] { (left, low), (right, low), (right, high), (left, high) };
            var near = ring.Select(corner => At(from, corner.Item1, corner.Item2)).ToList();
            var far = ring.Select(corner => At(to, corner.Item1, corner.Item2)).ToList();
            mesh.AddLoft(near, far);
            mesh.AddFace(near[0], near[1], near[2], near[3], new Point3D(-x, -y, -z));
            mesh.AddFace(far[0], far[1], far[2], far[3], new Point3D(x, y, z));
            for (var k = 0; k < 4; k++)
            {
                mesh.AddEdge(near[k], near[(k + 1) % 4]);
                mesh.AddEdge(far[k], far[(k + 1) % 4]);
                mesh.AddEdge(near[k], far[k]);
            }
        }

        var (half, deep) = (type.Width / 2, type.Depth / 2);
        if (type.Section == BeamSection.IBeam && type.FlangeThickness > 0 && type.WebThickness > 0)
        {
            Box(-half, half, -deep, -deep + type.FlangeThickness);
            Box(-type.WebThickness / 2, type.WebThickness / 2, -deep + type.FlangeThickness, deep - type.FlangeThickness);
            Box(-half, half, deep - type.FlangeThickness, deep);
        }
        else Box(-half, half, -deep, deep);
    }

    /// <summary>
    /// The underside of the floor or flat roof a beam's top is set into, over a point - where the
    /// slab sits on it, the beam shows below the slab, not through it; infinity where none is.
    /// </summary>
    private static double Embedding(BimDocument document, Beam beam, Point2D at)
    {
        var top = Beams.Top(document, beam, Along(beam, at));
        var middle = beam.Start.MidpointTo(beam.End);
        foreach (var slab in document.All<Slab>())
        {
            if (slab.Boundary.Count < 3 || !slab.Contains(middle) || slab is Roof { IsExtrusion: true }) continue;
            if (slab is Roof roof && !roof.Surface(document).IsFlat) continue;
            var (bottom, above) = (slab.GetBottomElevation(document), slab.GetTopElevation(document));
            if (bottom < top - 0.5 && above >= top - 0.5) return bottom;
        }

        return double.PositiveInfinity;
    }
}
