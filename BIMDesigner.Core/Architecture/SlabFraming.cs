using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Architecture;

/// <summary>What a piece of a floor's or roof's timber frame does.</summary>
public enum FrameRole
{
    /// <summary>A floor's or a flat roof's joist, at the spacing - and one along each side the joists run beside.</summary>
    Joist,

    /// <summary>The joist across the others' ends, over the wall that carries them - a rim or header joist.</summary>
    RimJoist,

    /// <summary>A rafter, at the spacing: common, or a jack to a hip or a valley.</summary>
    Rafter,

    HipRafter,
    ValleyRafter,

    /// <summary>The board the rafters' heads are cut against.</summary>
    RidgeBoard,

    /// <summary>The timber along a line where the roof changes pitch.</summary>
    Purlin,

    /// <summary>The plate on a masonry wall's inner leaf the rafters stand on.</summary>
    WallPlate,

    /// <summary>The full-length joist or rafter each side of an opening - in the UK a trimming joist.</summary>
    Trimmer,

    /// <summary>The piece across an opening's end that carries the cut joists or rafters - in the UK a trimmer.</summary>
    Header,

    /// <summary>A ceiling joist beside a pair of rafters, tying their feet.</summary>
    CeilingJoist,

    /// <summary>A collar across a pair of rafters, up near the ridge.</summary>
    CollarTie,

    /// <summary>A solid strut between two joists.</summary>
    Strutting
}

/// <summary>What ties a pair of rafters together.</summary>
public enum RafterTies
{
    None,
    CeilingJoists,
    CollarTies,
    CeilingJoistsAndCollarTies
}

/// <summary>
/// One timber of a floor's or roof's frame: what it does, its size, how long it is along itself, its line in plan and the outline it
/// covers there. A doubled one is two of these side by side.
/// </summary>
public sealed record FrameMember(FrameRole Role, JoistSection Section, double Length, Point2D From, Point2D To, IReadOnlyList<Point2D> Outline)
{
    /// <summary>How much longer it is than its plan: 1 for a level one.</summary>
    public double Stretch { get; init; } = 1;

    /// <summary>The height of its top, for one lying at a height of its own - a ceiling joist, a collar, a plate; none for one in the build-up.</summary>
    public double? Level { get; init; }

    /// <summary>Whether it lies on its flat side, as a plate does.</summary>
    public bool Flat { get; init; }

    /// <summary>Whether another timber of the frame holds each end: a ridge, a hip, a header.</summary>
    public bool FromHeld { get; init; }

    public bool ToHeld { get; init; }

    /// <summary>Where along its plan from its start the roof says it bears, mm, whatever is drawn under it there; none for a floor's.</summary>
    public double? Plate { get; init; }

    public double PlanLength => From.DistanceTo(To);

    /// <summary>Its volume, mm³.</summary>
    public double Volume => Length * Section.Thickness * Section.Depth;
}

/// <summary>A stretch of a frame's timber as a solid: its outline in plan, and the planes it runs between there.</summary>
public sealed record FrameSolid(FrameMember Member, IReadOnlyList<Point2D> Outline, RoofPlane Bottom, RoofPlane Top);

/// <summary>
/// The timber frame of a floor or a roof (round 251): a floor's joists and a pitched roof's rafters as members, in place of the layer of its
/// build-up that stands for them. Laid out from the floor or the roof each time, so it follows it: joists the way the floor spans, rafters up
/// each face at the spacing and in line across the ridge; the ridge board, hips and valleys; double timbers each side of an opening and
/// across its ends; what ties the rafters' feet; plates on masonry; strutting between long joists.
/// </summary>
public sealed class SlabFraming : Element, IHostedElement
{
    public override BuiltInCategory Category => BuiltInCategory.StructuralFraming;

    /// <summary>The floor or roof it frames.</summary>
    public Guid HostId { get; set; }

    /// <summary>What its joists or rafters are, by name.</summary>
    public string Section { get; set; } = JoistSection.Fitting(false, 200).Name;

    /// <summary>How far apart its joists or rafters are, centre to centre, mm.</summary>
    public double Spacing { get; set; } = 400;

    /// <summary>Whether a floor's joists run the other way: square to the way its span direction says, or it would take.</summary>
    public bool Turned { get; set; }

    /// <summary>How many timbers side by side go each side of an opening, and across its ends.</summary>
    public int TrimmerPlies { get; set; } = 2;

    public bool RidgeBoard { get; set; } = true;

    public RafterTies Ties { get; set; } = RafterTies.CeilingJoists;

    /// <summary>What its ceiling joists and collars are, by name.</summary>
    public string TieSection { get; set; } = JoistSection.Fitting(false, 100).Name;

    /// <summary>Whether its rafters stand on a plate where the wall under them is masonry.</summary>
    public bool WallPlates { get; set; } = true;

    /// <summary>Whether a joist closes the others' ends over a framed wall.</summary>
    public bool RimJoists { get; set; }

    /// <summary>Whether its joists are strutted: a row halfway along a clear span over 2.5 m, two over 4.5 m.</summary>
    public bool Strutting { get; set; } = true;

    public JoistSection SectionSize => JoistSection.Named(Section);

    public JoistSection TieSize => JoistSection.Named(TieSection);

    public override IEnumerable<ParameterValue> GetInstanceParameters(BimDocument document)
    {
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var host = SlabFramings.Host(document, this);
        var sections = JoistSection.Catalogue.Where(section => section.Us == us || section.Name == Section).Select(section => section.Name).ToArray();
        yield return ParameterValue.BindChoice(SlabFramingParameters.Section, () => Section,
            value => { if (JoistSection.Catalogue.Any(section => section.Name == value)) Section = value; }, sections);
        yield return ParameterValue.BindValidated(SlabFramingParameters.Spacing, () => Spacing, (double value) =>
        {
            if (!double.IsFinite(value) || value < 150 || value > 1200) return false;
            Spacing = value;
            return true;
        });
        var pitched = host is Roof roof && SlabFramings.IsPitched(document, roof);
        if (!pitched) yield return ParameterValue.Bind(SlabFramingParameters.Turned, () => Turned, value => Turned = value);
        yield return ParameterValue.BindValidated(SlabFramingParameters.TrimmerPlies, () => TrimmerPlies, (int value) =>
        {
            if (value is < 1 or > 4) return false;
            TrimmerPlies = value;
            return true;
        });
        if (pitched)
        {
            yield return ParameterValue.Bind(SlabFramingParameters.RidgeBoard, () => RidgeBoard, value => RidgeBoard = value);
            yield return ParameterValue.BindChoice(SlabFramingParameters.Ties, () => EnumText.Humanise(Ties),
                value => { if (EnumText.TryParse<RafterTies>(value, out var ties)) Ties = ties; }, EnumText.Choices<RafterTies>());
            if (Ties != RafterTies.None)
                yield return ParameterValue.BindChoice(SlabFramingParameters.TieSection, () => TieSection,
                    value => { if (JoistSection.Catalogue.Any(section => section.Name == value)) TieSection = value; },
                    JoistSection.Catalogue.Where(section => section.Us == us || section.Name == TieSection).Select(section => section.Name).ToArray());
            yield return ParameterValue.Bind(SlabFramingParameters.WallPlates, () => WallPlates, value => WallPlates = value);
        }
        else
        {
            if (host is Floor) yield return ParameterValue.Bind(SlabFramingParameters.RimJoists, () => RimJoists, value => RimJoists = value);
            yield return ParameterValue.Bind(SlabFramingParameters.Strutting, () => Strutting, value => Strutting = value);
        }

        yield return ParameterValue.ReadOnly(SlabFramingParameters.Members, () => SlabFramings.Layout(document, this).Count);
        yield return ParameterValue.ReadOnly(SlabFramingParameters.TotalLength, () => SlabFramings.Layout(document, this).Sum(member => member.Length));
        yield return ParameterValue.ReadOnly(SlabFramingParameters.Volume, () => SlabFramings.Layout(document, this).Sum(member => member.Volume));
        yield return ParameterValue.ReadOnly(SlabFramingParameters.LongestSpan, () => SlabFramings.LongestSpan(document, this));
        yield return ParameterValue.ReadOnly(SlabFramingParameters.Regulations, () => SlabFramings.Verdict(document, this));

        foreach (var parameter in GetCommonParameters(document)) yield return parameter;
    }
}

public static class SlabFramingParameters
{
    public static readonly ParameterDefinition Section = new("Section", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Spacing = new("Spacing", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Turned = new("Run the Other Way", ParameterDataType.YesNo, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition TrimmerPlies = new("Timbers Each Side of an Opening", ParameterDataType.Integer, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition RidgeBoard = new("Ridge Board", ParameterDataType.YesNo, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Ties = new("Rafter Ties", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition TieSection = new("Tie Section", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition WallPlates = new("Wall Plates on Masonry", ParameterDataType.YesNo, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition RimJoists = new("Rim Joists", ParameterDataType.YesNo, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Strutting = new("Strutting", ParameterDataType.YesNo, ParameterBinding.Instance, ParameterGroup.Construction);
    public static readonly ParameterDefinition Members = new("Timbers", ParameterDataType.Integer, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition TotalLength = new("Total Length", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Volume = new("Volume", ParameterDataType.Volume, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition LongestSpan = new("Longest Clear Span", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Regulations = new("Regulations", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.IdentityData);
}

/// <summary>Laying out, building and listing the timber frames of floors and roofs.</summary>
public static partial class SlabFramings
{
    /// <summary>The least a layer of a build-up is for joists or rafters to go in it, mm.</summary>
    private const double LeastDepth = 75;

    /// <summary>The colour sawn timber is drawn: a wall's frame's.</summary>
    public static readonly ColourRgb Colour = new(0xD9, 0xB8, 0x86);

    public static SlabFraming? Of(BimDocument document, Slab slab) =>
        document.All<SlabFraming>().FirstOrDefault(framing => framing.HostId == slab.Id);

    public static Slab? Host(BimDocument document, SlabFraming framing) => document.Find<Slab>(framing.HostId);

    /// <summary>The layer of a build-up that stands for its joists or rafters: a structural one of timber, or the space between them - and how far down its top is.</summary>
    public static (MaterialLayer Layer, double Start, double End)? LayerOf(BimDocument document, SlabType? type)
    {
        if (type is null || type is RoofType { SlopedGlazing: true }) return null;
        foreach (var (layer, start, end) in type.Structure.GetLayerOffsets())
        {
            if (layer.Function != LayerFunction.Structure || layer.Thickness < LeastDepth) continue;
            if (layer.DeckTypeId != Guid.Empty || layer.UnitTypeId != Guid.Empty || layer.PanelTypeId != Guid.Empty) continue;
            var name = document.FindMaterial(layer.MaterialId)?.Name ?? string.Empty;
            if (Has(name, "Glulam", "Cross Laminated", "CLT")) continue;
            if (Has(name, "Air Cavity", "Softwood", "Rafters", "Joists", "Timber", "Lumber")) return (layer, start, end);
        }

        return null;
    }

    /// <summary>Whether a frame's layer has something between its timbers, and is still there once it is framed: insulation, not air or a solid of timber.</summary>
    public static bool IsFilled(BimDocument document, MaterialLayer layer) =>
        document.FindMaterial(layer.MaterialId)?.Name is { } name && Has(name, "PIR", "Wool", "Insulation", "Cellulose", "Batt");

    private static bool Has(string name, params string[] words) => words.Any(word => name.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether a roof has a face that slopes, for rafters.</summary>
    public static bool IsPitched(BimDocument document, Roof roof) => roof.Surface(document).Facets.Any(facet => facet.Plane.Rise > 0.02);

    /// <summary>Why a floor or a roof cannot be framed, or null.</summary>
    public static string? WhyNot(BimDocument document, Slab slab)
    {
        if (slab is not (Floor or Roof) || slab.Boundary.Count < 3) return "Pick a floor or a roof.";
        var what = slab is Floor ? "floor" : "roof";
        if (LayerOf(document, document.FindType<SlabType>(slab.TypeId)) is null)
            return $"That {what}'s build-up has no layer for {(slab is Floor ? "joists" : "rafters")}: a structural layer of timber, or the air between timbers, at least {Units.Bare(LeastDepth)} deep.";
        if (slab is Roof roof)
        {
            if (roof.IsExtrusion) return "A roof by extrusion cannot be framed yet: frame one drawn by its footprint.";
            if (roof.Surface(document).Facets.Any(facet => facet.ArcId is not null)) return "A roof rising from an arc cannot be framed yet: its rafters would each stand differently.";
            if (roof.ShapePoints.Count > 0 || roof.SplitLines.Count > 0) return "A roof with its shape edited cannot be framed yet.";
        }

        if (Of(document, slab) is not null) return $"That {what} is framed already.";
        if (slab is Floor && document.All<BeamSystem>().Any(system => system.Boundary.Count >= 3 && slab.Contains(Polygon2D.Centroid(system.Boundary, system.Boundary[0]))
                                                                       && BeamSystems.Top(document, system) <= slab.GetTopElevation(document) + 1
                                                                       && BeamSystems.Top(document, system) >= slab.GetBottomElevation(document) - 50))
            return "Joists are laid out in that floor already, with the Joists tool.";
        return null;
    }

    /// <summary>
    /// A frame for a floor or a roof: timbers as deep as its build-up leaves room for, at 400 centres or 16 in; joists closed by a rim over
    /// framed walls; a pitched roof's rafters tied by ceiling joists deep enough for what they span - unless a floor is there to tie them.
    /// </summary>
    public static SlabFraming New(BimDocument document, Slab slab)
    {
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var layer = LayerOf(document, document.FindType<SlabType>(slab.TypeId))!.Value.Layer;
        var framing = new SlabFraming
        {
            HostId = slab.Id, LevelId = slab.LevelId,
            Section = JoistSection.Fitting(us, layer.Thickness).Name,
            Spacing = us ? 406.4 : 400,
            TieSection = JoistSection.Fitting(us, us ? 140 : 97).Name,
            Ties = us ? RafterTies.CeilingJoistsAndCollarTies : RafterTies.CeilingJoists,
            Strutting = !us
        };

        if (slab is Floor)
        {
            var carriers = Carriers(document, slab);
            framing.RimJoists = !carriers.Any(carrier => carrier.Masonry) && (us || carriers.Count > 0);
        }
        else if (slab is Roof roof && IsPitched(document, roof))
        {
            if (FloorAt(document, roof) is not null) framing.Ties = us ? RafterTies.CollarTies : RafterTies.None;
            else
            {
                // The shallowest of the thinner sizes that goes as far as the ceiling joists have to.
                var span = Layout(document, framing).Where(member => member.Role == FrameRole.CeilingJoist)
                    .Select(member => Spans(document, framing, member).Longest).DefaultIfEmpty(0).Max();
                var sizes = JoistSection.Family(framing.TieSize).Where(size => !us || size.Depth >= 100).ToList();
                framing.TieSection = (sizes.FirstOrDefault(size => CeilingGoes(size, framing.Spacing, us).Span >= span) ?? sizes[^1]).Name;
            }
        }

        return framing;
    }

    /// <summary>A floor at the height a roof stands, whose joists could tie its rafters' feet.</summary>
    private static Floor? FloorAt(BimDocument document, Roof roof)
    {
        var bottom = roof.BaseElevation(document);
        var middle = Polygon2D.Centroid(roof.Boundary, roof.Boundary[0]);
        return document.All<Floor>().FirstOrDefault(floor => floor.Boundary.Count >= 3 && Polygon2D.Contains(floor.Boundary, middle)
            && floor.GetTopElevation(document) <= bottom + 600 && floor.GetTopElevation(document) >= bottom - 1000);
    }

    /// <summary>What a role is called: the UK's trimming joists and trimmers are the US's trimmers and headers.</summary>
    public static string Name(FrameRole role, bool us, bool rafters = false) => role switch
    {
        FrameRole.Trimmer => us ? "Trimmer" : rafters ? "Trimming Rafter" : "Trimming Joist",
        FrameRole.Header => us ? "Header" : "Trimmer",
        FrameRole.CollarTie => us ? "Collar Tie" : "Collar",
        FrameRole.Strutting => us ? "Blocking" : "Solid Strutting",
        _ => EnumText.Humanise(role)
    };

    /// <summary>A frame's own name: "Joists 47 x 195 C24 at 400".</summary>
    public static string Description(BimDocument document, SlabFraming framing) =>
        $"{(Host(document, framing) is Roof roof && IsPitched(document, roof) ? "Rafters" : "Joists")} {framing.Section} at {Units.Bare(framing.Spacing)}";

    // ---- the frame ------------------------------------------------------------------------

    /// <summary>The frame laid out: every timber in it. Empty for a floor or a roof that is gone, or that cannot be framed.</summary>
    public static IReadOnlyList<FrameMember> Layout(BimDocument document, SlabFraming framing) =>
        ModelCache.Of(document) is { } cache ? cache.Keep("slab framing", framing, null, null, () => Laid(document, framing)) : Laid(document, framing);

    private static IReadOnlyList<FrameMember> Laid(BimDocument document, SlabFraming framing)
    {
        if (Host(document, framing) is not { } slab || slab.Boundary.Count < 3 || LayerOf(document, document.FindType<SlabType>(slab.TypeId)) is not { } framed)
            return Array.Empty<FrameMember>();
        if (slab is Roof { IsExtrusion: true } || slab is Roof roof && roof.Surface(document).Facets.Any(facet => facet.ArcId is not null)) return Array.Empty<FrameMember>();
        return new SlabFramer(document, framing, slab, framed.Start).Lay();
    }

    /// <summary>
    /// The timbers as solids: a floor's between its joists' tops and undersides, a roof's cut from the pieces the roof is built of - at its
    /// eaves and its openings as its build-up is - so the two agree. Ends are cut plumb; no birdsmouths are cut over the plates.
    /// </summary>
    public static IReadOnlyList<FrameSolid> Solids(BimDocument document, SlabFraming framing) =>
        ModelCache.Of(document) is { } cache ? cache.Keep("slab framing solids", framing, null, null, () => Built(document, framing)) : Built(document, framing);

    internal static BoundingBox2D BoxOf(IEnumerable<Point2D> points) => points.Aggregate(BoundingBox2D.Empty, (box, point) => box.Include(point));

    private static RoofPlane Flat(double height) => new(0, 0, height, height);

    private static RoofPlane Lift(RoofPlane plane, double by) => new(plane.A, plane.B, plane.C + by, plane.Eave + by);

    private static IReadOnlyList<FrameSolid> Built(BimDocument document, SlabFraming framing)
    {
        var solids = new List<FrameSolid>();
        if (Host(document, framing) is not { } slab || document.FindType<SlabType>(slab.TypeId) is not { } type || LayerOf(document, type) is not { } framed) return solids;

        var members = Layout(document, framing);
        foreach (var member in members.Where(member => member.Level is not null))
            solids.Add(new FrameSolid(member, member.Outline, Flat(member.Level!.Value - (member.Flat ? member.Section.Thickness : member.Section.Depth)), Flat(member.Level.Value)));

        if (slab is not Roof roof)
        {
            var top = slab.GetTopElevation(document) - framed.Start;
            solids.AddRange(members.Where(member => member.Level is null).Select(member => new FrameSolid(member, member.Outline, Flat(top - member.Section.Depth), Flat(top))));
            return solids;
        }

        var surface = roof.Surface(document);
        var pieces = RoofSolid.Pieces(document, roof).Where(piece => ReferenceEquals(piece.Layer, framed.Layer) && piece.Outline.Count >= 3).Select(piece =>
        {
            // The layer's own top and underside there, whatever its eaves and openings have cut it to.
            var face = surface.FaceAt(Polygon2D.Centroid(piece.Outline, piece.Outline[0]))?.Plane ?? Flat(roof.BaseElevation(document));
            var stretch = face.VerticalStretch;
            var normal = face.Rise < 1e-6 ? piece.Top : Lift(face, (type.Structure.TotalWidth - framed.Start) * stretch);
            var cut = Math.Abs(piece.Bottom.A - normal.A) > 1e-9 || Math.Abs(piece.Bottom.B - normal.B) > 1e-9;
            return (Piece: piece, Box: BoxOf(piece.Outline), Normal: normal, Stretch: stretch, Cut: cut);
        }).ToList();

        foreach (var member in members.Where(member => member.Level is null))
        {
            var box = BoxOf(member.Outline);
            foreach (var (piece, covers, normal, stretch, cut) in pieces)
            {
                if (box.MinX > covers.MaxX || box.MaxX < covers.MinX || box.MinY > covers.MaxY || box.MaxY < covers.MinY) continue;
                foreach (var outline in PolygonBoolean.Combine(member.Outline, piece.Outline, BooleanOperation.Intersection).Where(region => region.Area > 50).SelectMany(PolygonBoolean.WithoutHoles))
                {
                    var middle = Polygon2D.Centroid(outline, outline[0]);
                    var own = member.Role switch
                    {
                        FrameRole.RidgeBoard => Flat(normal.HeightAt(member.From.MidpointTo(member.To)) - member.Section.Depth),
                        FrameRole.HipRafter or FrameRole.ValleyRafter or FrameRole.Purlin => Lift(normal, -member.Section.Depth * member.Stretch),
                        _ => Lift(normal, -member.Section.Depth * stretch)
                    };
                    if (own.HeightAt(middle) >= piece.Top.HeightAt(middle) - 0.5) continue;
                    solids.Add(new FrameSolid(member, outline, cut && piece.Bottom.HeightAt(middle) > own.HeightAt(middle) ? piece.Bottom : own, piece.Top));
                }
            }
        }

        return solids;
    }

    /// <summary>How much of the face of the layer it is in a frame's timbers take up, mm², measured up the slope: what is laid between them covers the rest.</summary>
    public static double FaceOf(BimDocument document, SlabFraming framing)
    {
        if (Host(document, framing) is not { } slab) return 0;
        return Solids(document, framing).Where(solid => solid.Member.Level is null).Sum(solid => solid.Top.VerticalStretch *
            (slab is Roof ? Polygon2D.Area(solid.Outline) : PolygonBoolean.Combine(solid.Outline, slab.Boundary, BooleanOperation.Intersection).Sum(region => region.Area)));
    }

    /// <summary>The frame as the 3D view draws it, as one thing: picking a timber picks the frame.</summary>
    public static Mesh3D? Mesh(BimDocument document, SlabFraming framing)
    {
        var solids = Solids(document, framing);
        if (solids.Count == 0 || Host(document, framing) is not { } slab) return null;

        var mesh = new Mesh3D(framing.Id, slab.LevelId, MeshKind.Framing, Colour, $"Timber Framing - {Description(document, framing)}");
        foreach (var stretch in solids.GroupBy(solid => solid.Member, ReferenceEqualityComparer.Instance)) Add(mesh, stretch.ToList());
        return mesh;
    }

    /// <summary>Each timber of a frame with its own solid, for what takes them one by one.</summary>
    public static IReadOnlyList<(FrameMember Member, Mesh3D Mesh)> MemberMeshes(BimDocument document, SlabFraming framing)
    {
        if (Host(document, framing) is not { } slab) return Array.Empty<(FrameMember, Mesh3D)>();
        return Solids(document, framing).GroupBy(solid => solid.Member, ReferenceEqualityComparer.Instance).Select(stretches =>
        {
            var member = (FrameMember)stretches.Key!;
            var mesh = new Mesh3D(framing.Id, slab.LevelId, MeshKind.Framing, Colour, member.Section.Name);
            Add(mesh, stretches.ToList());
            return (member, mesh);
        }).Where(built => !built.mesh.IsEmpty).ToList();
    }

    /// <summary>One timber's solids, their ends where they run on into each other left out.</summary>
    internal static void Add(Mesh3D mesh, IReadOnlyList<FrameSolid> stretches)
    {
        foreach (var solid in stretches)
        {
            bool Shared(Point2D a, Point2D b) => stretches.Count > 1 && stretches.Any(other => !ReferenceEquals(other, solid) && Enumerable.Range(0, other.Outline.Count).Any(i =>
                other.Outline[i].DistanceTo(b) < 0.5 && other.Outline[(i + 1) % other.Outline.Count].DistanceTo(a) < 0.5));
            mesh.AddExtrusion(solid.Outline, solid.Bottom.HeightAt, solid.Top.HeightAt, null, Shared);
        }
    }

    /// <summary>
    /// Where a framed roof's rafters come down to its edge, for the eave built there: each one's place along a line, from its start - those
    /// whose foot is within a depth of it. Null where the roof is not framed.
    /// </summary>
    public static IReadOnlyList<double>? Tails(BimDocument document, Roof roof, Point2D start, Vector2D along, Vector2D inward, double length, double depth)
    {
        if (Of(document, roof) is not { } framing) return null;
        return Layout(document, framing)
            .Where(member => member.Role is FrameRole.Rafter or FrameRole.Trimmer && Math.Abs((member.To - member.From).NormalisedOrDefault(inward).Dot(along)) < 0.01)
            .Select(member => (At: (member.From - start).Dot(along), In: (member.From - start).Dot(inward)))
            .Where(foot => foot.At > 0 && foot.At < length && foot.In > -1 && foot.In < depth)
            .Select(foot => foot.At).OrderBy(at => at).ToList();
    }

    /// <summary>
    /// The cut list of floors' and roofs' frames, as a wall frame's: every timber by what it is, its size and its length - along its top,
    /// its plumb and bevel cuts to come out of a longer piece - with how many, and the floors and roofs they are for.
    /// </summary>
    public static IReadOnlyList<CutListRow> CutList(BimDocument document, IEnumerable<SlabFraming> framings)
    {
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var rows = new List<(string Host, string Kind, string Section, double Length)>();
        foreach (var framing in framings)
        {
            var slab = Host(document, framing);
            var pitched = slab is Roof roof && IsPitched(document, roof);
            var name = !string.IsNullOrWhiteSpace(slab?.Mark) ? slab!.Mark : !string.IsNullOrWhiteSpace(framing.Mark) ? framing.Mark
                : $"{(slab is Roof ? "Roof" : "Floor")}, {document.FindLevel(slab?.LevelId ?? Guid.Empty)?.Name}";
            rows.AddRange(Layout(document, framing).Select(member => (name, Name(member.Role, us, pitched), member.Section.Name, Math.Round(member.Length))));
        }

        return rows
            .GroupBy(row => (row.Kind, row.Section, row.Length))
            .Select(group => new CutListRow(string.Join(", ", group.Select(row => row.Host).Distinct()), group.Key.Kind, group.Key.Section, group.Key.Length, group.Count()))
            .OrderBy(row => row.Section).ThenBy(row => row.Member).ThenByDescending(row => row.Length)
            .ToList();
    }

    // ---- what is under it -----------------------------------------------------------------

    /// <summary>A wall or a beam a frame can bear on: its loadbearing part in plan, and the heights it stands between - its top at a point for a beam.</summary>
    internal sealed record Carrier(Element Element, IReadOnlyList<Point2D> Footprint, double Foot, double Head, bool Follows, bool Masonry)
    {
        public Func<Point2D, (double Bottom, double Top)>? Heights { get; init; }

        public BoundingBox2D Box { get; } = BoxOf(Footprint);
    }

    /// <summary>How far past the end of a wall's build-up its loadbearing part starts and stops, from its middle toward the outside, and whether what faces each side is masonry.</summary>
    internal static (double Outer, double Inner, bool OuterMasonry, bool InnerMasonry, double OuterLeaf, double InnerLeaf)? Core(BimDocument document, WallType type)
    {
        var half = type.Structure.TotalWidth / 2;
        var layers = type.Structure.GetLayerOffsets().Where(entry => entry.Layer.Function == LayerFunction.Structure && entry.Layer.Thickness > 0).ToList();
        if (layers.Count == 0) return null;
        bool Masonry(MaterialLayer layer) => document.FindMaterial(layer.MaterialId)?.Name is { } name && Has(name, "Block", "Brick", "Concrete", "Stone", "Masonry", "CMU", "Aircrete");
        return (half - layers[0].Start, half - layers[^1].End, Masonry(layers[0].Layer), Masonry(layers[^1].Layer), layers[0].Layer.Thickness, layers[^1].Layer.Thickness);
    }

    /// <summary>
    /// The walls and beams that can carry a floor or a roof: outside walls, those set as bearing, and any of masonry - not a stud partition,
    /// which only stands there - and beams, where they reach up to it.
    /// </summary>
    internal static IReadOnlyList<Carrier> Carriers(BimDocument document, Slab slab)
    {
        var carriers = new List<Carrier>();
        var box = BoxOf(slab.Boundary).Expand(1000);
        var framed = LayerOf(document, document.FindType<SlabType>(slab.TypeId));
        var under = slab is Roof roof ? roof.BaseElevation(document) : slab.GetTopElevation(document) - (framed?.End ?? 0);

        foreach (var wall in document.Walls)
        {
            if (wall.Length < 1 || document.IsCurtainWall(wall) || document.GetWallType(wall) is not { } type || Core(document, type) is not { } core) continue;
            var reach = ModelCache.Bounds(wall).Expand(type.Structure.TotalWidth);
            if (reach.MinX > box.MaxX || reach.MaxX < box.MinX || reach.MinY > box.MaxY || reach.MaxY < box.MinY) continue;
            if (type.Function == WallFunction.Interior && wall.StructuralUsage == StructuralUsage.NonBearing && !core.OuterMasonry && !core.InnerMasonry) continue;

            var (foot, head) = Storeys.Span(document, wall);
            var follows = slab is Roof && wall.TopAttachedTo == slab.Id;
            if (foot > under - 300 || !follows && head < under - 75) continue;

            var steps = wall.IsCurved ? 24 : 1;
            var outline = Enumerable.Range(0, steps + 1).Select(i => wall.PointAt(type.Structure, wall.Length * i / steps, core.Outer))
                .Concat(Enumerable.Range(0, steps + 1).Reverse().Select(i => wall.PointAt(type.Structure, wall.Length * i / steps, core.Inner))).ToList();

            // Its end run on through a wall it meets at a corner, as its leaf is built there; and a little past, a timber that far off being shifted onto it.
            if (!wall.IsCurved)
            {
                double On(Point2D end) => document.Walls.Where(other => !ReferenceEquals(other, wall) && !other.IsCurved && other.Length > 1 && Line2D.DistanceFromSegment(end, other.Start, other.End) < 100
                        && Math.Abs(other.Direction.Dot(wall.Direction)) < 0.95).Select(other => (document.GetWallType(other)?.Width ?? 0) / 2 + 50).DefaultIfEmpty(0).Max();
                var (back, on) = (wall.Direction * -On(wall.Start), wall.Direction * On(wall.End));
                outline = new List<Point2D> { outline[0] + back, outline[1] + on, outline[2] + on, outline[3] + back };
            }

            carriers.Add(new Carrier(wall, outline, foot, head, follows, core.OuterMasonry || core.InnerMasonry));
        }

        foreach (var beam in document.All<Beam>().Where(beam => beam.Length >= 1 && beam.Usage != BeamUsage.Brace))
        {
            var outline = Beams.Footprint(document, beam);
            var carrier = new Carrier(beam, outline, 0, 0, false, false)
            {
                Heights = at => (Beams.UndersideAt(document, beam, at), Beams.Top(document, beam, Beams.Along(beam, at)))
            };
            if (carrier.Box.MinX > box.MaxX || carrier.Box.MaxX < box.MinX || carrier.Box.MinY > box.MaxY || carrier.Box.MaxY < box.MinY) continue;
            carriers.Add(carrier);
        }

        return carriers;
    }

    /// <summary>
    /// The stretches of a line in plan something holds a timber up along: from its start, mm. The timber's underside and top over each point
    /// given: a wall reaches up to its underside, a beam does or it is hung from one's side.
    /// </summary>
    internal static List<(double From, double To)> Held(IReadOnlyList<Carrier> carriers, Point2D from, Point2D to, Func<Point2D, double> underside, double depth)
    {
        var held = new List<(double From, double To)>();
        var way = (to - from).NormalisedOrDefault(Vector2D.UnitX);
        var box = BoundingBox2D.Empty.Include(from).Include(to);
        foreach (var carrier in carriers)
        {
            if (box.MinX > carrier.Box.MaxX || box.MaxX < carrier.Box.MinX || box.MinY > carrier.Box.MaxY || box.MaxY < carrier.Box.MinY) continue;
            foreach (var (a, b) in Polygon2D.Clip(from, to, carrier.Footprint, inside: true))
            {
                var under = Math.Min(underside(a), underside(b));
                if (carrier.Heights is { } heights)
                {
                    var (bottom, top) = heights(a.MidpointTo(b));
                    if (top < under - 75 || bottom > under + depth || top > Math.Max(underside(a), underside(b)) + depth + 100) continue;
                }
                else if (!carrier.Follows && carrier.Head < under - 75 || carrier.Foot > under - 300) continue;

                held.Add(((a - from).Dot(way), (b - from).Dot(way)));
            }
        }

        // Run together where they meet.
        var merged = new List<(double From, double To)>();
        foreach (var stretch in held.OrderBy(stretch => stretch.From))
        {
            if (merged.Count > 0 && stretch.From <= merged[^1].To + 1) merged[^1] = (merged[^1].From, Math.Max(merged[^1].To, stretch.To));
            else merged.Add(stretch);
        }

        return merged;
    }

    /// <summary>
    /// How a timber spans: the longest clear stretch between what holds it, on plan, and how far it runs on past the last of them at each end
    /// - everything, where nothing holds it.
    /// </summary>
    public readonly record struct FrameSpans(double Longest, double PastStart, double PastEnd);

    internal static IReadOnlyList<Carrier> CarriersOf(BimDocument document, Slab slab) =>
        ModelCache.Of(document) is { } cache ? cache.Keep("slab framing carriers", slab, null, null, () => Carriers(document, slab)) : Carriers(document, slab);

    public static FrameSpans Spans(BimDocument document, SlabFraming framing, FrameMember member)
    {
        if (Host(document, framing) is not { } slab) return default;
        var (underside, depth) = Stands(document, slab, member);
        return Spans(CarriersOf(document, slab), member, underside, depth);
    }

    internal static FrameSpans Spans(IReadOnlyList<Carrier> carriers, FrameMember member, Func<Point2D, double> underside, double depth)
    {
        var length = member.PlanLength;
        var held = Held(carriers, member.From, member.To, underside, depth);
        if (member.Plate is { } plate && !held.Any(stretch => stretch.From < plate + 600 && stretch.To > plate - 600)) held.Add((plate, plate));
        if (member.FromHeld) held.Add((0, 0));
        if (member.ToHeld) held.Add((length, length));
        if (held.Count == 0) return new FrameSpans(length, length, length);

        held.Sort();
        var longest = 0.0;
        var reached = held[0].To;
        foreach (var (from, to) in held)
        {
            longest = Math.Max(longest, from - reached);
            reached = Math.Max(reached, to);
        }

        return new FrameSpans(longest, held[0].From, Math.Max(0, length - reached));
    }

    /// <summary>
    /// The height a timber stands on what is under it, over a point in plan, and how deep it is there: the underside of the build-up it is
    /// in - what is under it inside, a ceiling, stops at a wall it bears on - or its own, for one lying at its own height.
    /// </summary>
    internal static (Func<Point2D, double> Underside, double Depth) Stands(BimDocument document, Slab slab, FrameMember member)
    {
        if (member.Level is { } level)
        {
            var own = member.Flat ? member.Section.Thickness : member.Section.Depth;
            return (_ => level - own, own);
        }

        var total = document.FindType<SlabType>(slab.TypeId)?.Thickness ?? 0;
        if (slab is not Roof roof)
        {
            var bottom = slab.GetTopElevation(document) - total;
            return (_ => bottom, total);
        }

        var surface = roof.Surface(document);
        return (at => surface.FaceAt(at)?.Plane.HeightAt(at) ?? roof.BaseElevation(document), total * member.Stretch);
    }

    /// <summary>The longest clear span of its joists or rafters, on plan, mm.</summary>
    public static double LongestSpan(BimDocument document, SlabFraming framing) =>
        Layout(document, framing).Where(member => member.Role is FrameRole.Joist or FrameRole.Rafter).Select(member => Spans(document, framing, member).Longest).DefaultIfEmpty(0).Max();
}
