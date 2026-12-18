using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.Infrastructure.Interoperability;

/// <summary>
/// What an element with no build-up of layers is made of, for both IFC files (2026-12-09 audit: the IFC2x3 file gave a material to fittings and
/// furniture alone, and both left chimneys, gutters, fascias, downpipes, roof windows, sweeps and the parts of stairs, ramps and curtain walls with none):
/// the project's material its type sets, where it sets one, else what its type, its construction or its name says it is made of - none where
/// nothing does. A name comes with the id so that a material of the project's of that name is the one used.
/// </summary>
internal static class IfcMaterials
{
    /// <summary>A material: the project's of that id where it has one, else one of that name.</summary>
    internal readonly record struct Made(Guid Id, string Name)
    {
        public bool IsNothing => Id == Guid.Empty && string.IsNullOrWhiteSpace(Name);
    }

    /// <summary>What an element is made of, or nothing: for one whose type is a build-up of layers, those layers say it instead.</summary>
    public static Made? Of(BimDocument document, Element element)
    {
        Made? made = element switch
        {
            Door door => new Made(Guid.Empty, door.FrameMaterialOr(document.FindType<OpeningType>(door.TypeId) as DoorType)),
            Opening opening when document.FindType<OpeningType>(opening.TypeId) is { } type => new Made(Guid.Empty, type.FrameMaterial),
            Stair stair => Stair(document, Stairs.TypeOf(document, stair)),
            Ramp ramp => Ramp(document, Ramps.TypeOf(document, ramp)),
            Railing railing => Railing(Railings.TypeOf(document, railing)),
            Column column when document.FindType<ColumnType>(column.TypeId) is { } type =>
                new Made(type.MaterialId, type.Structural ? Structural(type.StructuralMaterial) : string.Empty),
            Beam beam => new Made(Beams.TypeOf(document, beam).MaterialId, Structural(Beams.TypeOf(document, beam).Material)),
            PadFooting or WallFooting or GroundBeam or RaftFoundation or Pile => new Made(document.FindType<FootingType>(element.TypeId)?.MaterialId ?? Guid.Empty, "Concrete"),
            Pipe pipe when document.FindType<PipeType>(pipe.TypeId) is { } type => new Made(Guid.Empty, PipeType.Title(type.Material)),
            Duct duct when document.FindType<DuctType>(duct.TypeId) is { } type => new Made(Guid.Empty, Duct(type.Material)),
            CableTray tray when document.FindType<CableTrayType>(tray.TypeId) is { } type => new Made(Guid.Empty, CableTrayType.Title(type.Material)),
            Conduit conduit when document.FindType<ConduitType>(conduit.TypeId) is { } type => new Made(Guid.Empty, type.Metal ? "Galvanised steel" : "PVC"),
            Busway busway when document.FindType<BuswayType>(busway.TypeId) is { } type => new Made(Guid.Empty, type.Material.ToString()),
            Gutter gutter when document.FindType<GutterType>(gutter.TypeId) is { } type => Named(type.MaterialId, type.Name),
            Fascia fascia when document.FindType<FasciaType>(fascia.TypeId) is { } type => Named(type.MaterialId, type.Name),
            Soffit soffit when document.FindType<SoffitType>(soffit.TypeId) is { } type => Named(type.MaterialId, type.Name),
            Eave eave when document.FindType<EaveType>(eave.TypeId) is { } type => Named(type.MaterialId, type.Name),
            Downpipe pipe when document.Find<Gutter>(pipe.GutterId) is { } gutter && document.FindType<GutterType>(gutter.TypeId) is { } type => Named(type.MaterialId, type.Name),
            Chimney chimney => Chimney(document, Chimneys.TypeOf(document, chimney)),
            RoofWindow window when document.FindType<RoofWindowType>(window.TypeId) is { } type => Named(window.FrameMaterialId ?? type.FrameMaterialId, type.Name),
            PolygonWall shaped => new Made(shaped.MaterialId, string.Empty),
            SlabEdge edge when document.FindType<SlabEdgeType>(edge.TypeId) is { } type => Named(type.MaterialId, type.Name),
            CavityBarrier barrier => new Made(Guid.Empty, barrier.Construction),
            PlacedSweep placed when document.FindType<WallSweepType>(placed.TypeId) is { } type => new Made(type.MaterialId, string.Empty),
            Component component when document.FindType<ComponentType>(component.TypeId) is { } type => new Made(type.MaterialId, type.MadeOf),
            _ => null
        };
        return made is { } found && !found.IsNothing && (found.Id == Guid.Empty || document.FindMaterial(found.Id) is not null || found.Name.Trim().Length > 0)
            ? found
            : null;
    }

    /// <summary>A stair's own material, else concrete or softwood as it is built: its flights, landings and the stair as a whole.</summary>
    public static Made Stair(BimDocument document, StairType type) =>
        new(type.MaterialId, type.Construction == StairConstruction.Concrete ? "Concrete" : "Softwood Timber");

    /// <summary>
    /// What carries a stair's treads: its strings' own material, else steel where it stands on steel stringers or a spine, else what the
    /// stair is made of.
    /// </summary>
    public static Made Strings(BimDocument document, StairType type) =>
        type.StringMaterialId != Guid.Empty && document.FindMaterial(type.StringMaterialId) is not null ? new Made(type.StringMaterialId, string.Empty)
        : type.Construction == StairConstruction.Timber && type.Support is StairSupport.SteelStringers or StairSupport.MonoStringer ? new Made(Guid.Empty, "Steel")
        : Stair(document, type);

    /// <summary>A stair's rails: their own material, else a timber stair's timber and a concrete one's stainless steel, as the 3D view draws them.</summary>
    public static Made StairRails(BimDocument document, StairType type) =>
        type.RailMaterialId != Guid.Empty && document.FindMaterial(type.RailMaterialId) is not null ? new Made(type.RailMaterialId, string.Empty)
        : type.Construction == StairConstruction.Concrete ? new Made(Guid.Empty, "Stainless Steel") : Stair(document, type);

    /// <summary>A ramp's own material, else concrete: its flights, landings and kerbs, and the ramp as a whole.</summary>
    public static Made Ramp(BimDocument document, RampType type) => new(type.MaterialId, "Concrete");

    /// <summary>A ramp's rails: their own material, else stainless steel, as the 3D view draws them.</summary>
    public static Made RampRails(BimDocument document, RampType type) =>
        type.RailMaterialId != Guid.Empty && document.FindMaterial(type.RailMaterialId) is not null ? new Made(type.RailMaterialId, string.Empty) : new Made(Guid.Empty, "Stainless Steel");

    /// <summary>
    /// A railing: its own material, else what its type's name says it is made of - steel, timber, glass, aluminium - else what its infill is
    /// made of where that says: glass, a stainless cable, a steel mesh (2026-12-04 audit).
    /// </summary>
    public static Made Railing(RailingType type)
    {
        var named = type.Name.ToLowerInvariant();
        return new Made(type.MaterialId, named.Contains("glass") ? "Toughened Glass" : named.Contains("stainless") ? "Stainless Steel" : named.Contains("steel") ? "Steel"
            : named.Contains("timber") || named.Contains("wood") ? "Softwood Timber" : named.Contains("aluminium") || named.Contains("aluminum") ? "Aluminium"
            : type.Infill switch
            {
                RailingInfill.Glass or RailingInfill.FramelessGlass => "Toughened Glass",
                RailingInfill.Cables => "Stainless Steel",
                RailingInfill.Mesh => "Steel",
                _ => string.Empty
            });
    }

    /// <summary>
    /// A chimney by how it is built, as the 3D view draws it: masonry in the project's brick, a block chimney in pumice block, the metal flues
    /// in stainless steel, a steel stack in steel, an industrial stack's windshield and a solar chimney's walls in the project's cast concrete.
    /// </summary>
    public static Made? Chimney(BimDocument document, ChimneyType type)
    {
        Made Project(string name, string otherwise) =>
            document.Materials.FirstOrDefault(material => material.Name.Contains(name, StringComparison.OrdinalIgnoreCase)) is { } found
                ? new Made(found.Id, found.Name)
                : new Made(Guid.Empty, otherwise);
        return type.Construction switch
        {
            ChimneyConstruction.Masonry => Project("Brick", "Brick"),
            ChimneyConstruction.PrecastBlock => new Made(Guid.Empty, "Pumice Block"),
            ChimneyConstruction.SteelStack or ChimneyConstruction.GuyedStack => new Made(Guid.Empty, "Steel"),
            ChimneyConstruction.IndustrialMultiFlue or ChimneyConstruction.SolarChimney => Project("Concrete, Cast", "Concrete"),
            _ => new Made(Guid.Empty, "Stainless Steel")
        };
    }

    /// <summary>A curtain wall's mullions and transoms of a type: its own material, else aluminium, steel or softwood as it is made.</summary>
    public static Made Mullion(MullionType type) => new(type.MaterialId, type.Material switch
    {
        MullionMaterial.Steel => "Steel",
        MullionMaterial.Timber => "Softwood Timber",
        _ => "Aluminium"
    });

    /// <summary>A curtain wall's glazing: its glass, else glass.</summary>
    public static Made Glazing(CurtainWallType type) => new(type.GlassMaterialId, "Glass");

    /// <summary>
    /// The brackets anchoring a curtain wall's mullions to the floors, as the 3D view draws them: the project's galvanised material, else its
    /// mullions', else galvanised steel.
    /// </summary>
    public static Made Anchors(BimDocument document, CurtainWallType type) =>
        document.Materials.FirstOrDefault(material => material.Name.Contains("Galvanised", StringComparison.OrdinalIgnoreCase)) is { } galvanised
            ? new Made(galvanised.Id, galvanised.Name)
            : type.MullionMaterialId != Guid.Empty && document.FindMaterial(type.MullionMaterialId) is not null
                ? new Made(type.MullionMaterialId, string.Empty)
                : new Made(Guid.Empty, "Galvanised Steel");

    /// <summary>A structural member's material by name where its type names no project material: steel, softwood, glulam or concrete.</summary>
    public static string Structural(BeamMaterial material) => material switch
    {
        BeamMaterial.Steel => "Structural Steel",
        BeamMaterial.Glulam => "Glulam Timber",
        BeamMaterial.Concrete => "Concrete",
        _ => "Softwood Timber"
    };

    /// <summary>A duct's material by name.</summary>
    public static string Duct(DuctMaterial material) => material switch
    {
        DuctMaterial.Pvc => "PVC",
        DuctMaterial.Flexible => "Aluminium Laminate",
        _ => "Galvanised Steel"
    };

    /// <summary>
    /// A type's own material, else what its name says it is made of - PVC-U, aluminium, cast iron, copper, zinc, stainless or galvanised steel,
    /// timber - else nothing.
    /// </summary>
    private static Made Named(Guid materialId, string name)
    {
        var said = name.ToLowerInvariant();
        return new Made(materialId, said.Contains("upvc") || said.Contains("pvc-u") || said.Contains(" pvc") ? "PVC-U"
            : said.Contains("aluminium") || said.Contains("aluminum") ? "Aluminium"
            : said.Contains("cast iron") ? "Cast Iron"
            : said.Contains("copper") ? "Copper"
            : said.Contains("zinc") ? "Zinc"
            : said.Contains("stainless") ? "Stainless Steel"
            : said.Contains("galvanised") || said.Contains("galvanized") ? "Galvanised Steel"
            : said.Contains("timber") || said.Contains("wood") ? "Softwood Timber"
            : string.Empty);
    }
}
