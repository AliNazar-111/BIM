using BIMDesigner.Core;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Schedules;
using BIMDesigner.Core.Views;
using Xbim.Common;
using Xbim.Common.Step21;
using Xbim.Ifc;
using Xbim.Ifc4.ActorResource;
using Xbim.Ifc4.GeometricConstraintResource;
using Xbim.Ifc4.GeometricModelResource;
using Xbim.Ifc4.GeometryResource;
using Xbim.Ifc4.Interfaces;
using Xbim.Ifc4.Kernel;
using Xbim.Ifc4.MaterialResource;
using Xbim.Ifc4.MeasureResource;
using Xbim.Ifc4.ProductExtension;
using Xbim.Ifc4.ProfileResource;
using Xbim.Ifc4.PropertyResource;
using Xbim.Ifc4.QuantityResource;
using Xbim.Ifc4.RepresentationResource;
using Xbim.Ifc4.ElectricalDomain;
using Xbim.Ifc4.HvacDomain;
using Xbim.Ifc4.PlumbingFireProtectionDomain;
using Xbim.Ifc4.SharedBldgElements;
using Xbim.Ifc4.SharedComponentElements;
using Xbim.Ifc4.SharedFacilitiesElements;
using Xbim.Ifc4.UtilityResource;
using Xbim.Ifc4.DateTimeResource;
using Xbim.IO;

using CoreMaterial = BIMDesigner.Core.Materials.Material;
using CoreWall = BIMDesigner.Core.Architecture.Wall;
using CoreWindow = BIMDesigner.Core.Architecture.Window;

namespace BIMDesigner.Infrastructure.Interoperability;

/// <summary>Who produced the file, which IFC records in every entity's owner history.</summary>
public sealed class IfcExportOptions
{
    public string ApplicationName { get; init; } = "BIMDesigner";

    public string ApplicationVersion { get; init; } = "0.1";

    public string AuthorGivenName { get; init; } = Environment.UserName;

    public string AuthorFamilyName { get; init; } = string.Empty;

    public string Organisation { get; init; } = string.Empty;

    /// <summary>
    /// Where the model's origin goes, in place of its survey point: east, north and up, mm, and turned
    /// about it, degrees - a linked model written to a file of its own, put where its link puts it on
    /// the project it is linked into, so the two overlay when read together. Null for its own.
    /// </summary>
    public (double X, double Y, double Z, double Rotation)? Origin { get; init; }

    /// <summary>Whether the analytical model goes out with the building - its members, plates, supports, load cases and combinations - as the structural analysis view has it.</summary>
    public bool Analytical { get; init; }

    /// <summary>Told what is being written as it goes, and how far along - nought to one; null for nobody.</summary>
    public Action<string, double>? Progress { get; init; }

    /// <summary>Set to stop part-way: an OperationCanceledException, and no file written.</summary>
    public CancellationToken Cancel { get; init; }
}

/// <summary>
/// Exports the model as IFC4 (specification section 8).
///
/// This is the difference between BIM and CAD at the point of handover: the receiving
/// application gets walls, storeys, spaces and materials that it understands as such, not a
/// pile of lines it has to guess at.
///
/// The IFC schema itself is handled by Xbim.Essentials rather than written by hand. IFC4 has
/// hundreds of entity types with strict attribute ordering and derived and inverse
/// attributes; a file that looks right to us and that another application quietly refuses is
/// the expensive failure here, and schema correctness is what the library is for. It lives in
/// Infrastructure and nothing in Core knows it exists.
///
/// Geometry is written as <c>IfcExtrudedAreaSolid</c> - real profiles swept to real heights -
/// rather than as triangles, because every element in this model genuinely is an extruded
/// outline. A tessellated export would throw away the fact that a wall is a wall.
/// </summary>
public static partial class IfcExport
{
    /// <summary>Our model is millimetres, and so is the file. Nothing is scaled on the way out.</summary>
    private const double Precision = 1e-5;

    /// <summary>A project's currency as ISO 4217 has it, from the cost plan's symbol: £ GBP, $ USD, € EUR - or a code given as one.</summary>
    internal static string CurrencyCodeOf(BimDocument document) => CostPlanning.Currency(document).Trim() switch
    {
        "£" => "GBP",
        "$" or "US$" => "USD",
        "€" => "EUR",
        var code when code.Length == 3 && code.All(char.IsAsciiLetterUpper) => code,
        _ => document.ProjectInformation.ClearanceStandard.IsUs() ? "USD" : "GBP"
    };

    public static void Save(BimDocument document, string path, IfcExportOptions? options = null)
    {
        options ??= new IfcExportOptions();
        using var model = Build(document, options);

        // Written beside where it is going, then put there: stopped or gone wrong part-way, no half-written file is left in its place.
        options.Cancel.ThrowIfCancellationRequested();
        options.Progress?.Invoke("Writing the file", 0.95);
        var temporary = path + ".tmp.ifc";
        try
        {
            model.SaveAs(temporary, StorageType.Ifc);
            AsIfc4(temporary);
            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            try
            {
                File.Delete(temporary);
            }
            catch (IOException)
            {
                // Left behind, named as a temporary file: never in the place of the one asked for.
            }

            throw;
        }
    }

    /// <summary>
    /// A file written by the IFC library made to IFC4 ADD2 TC1, the schema its header names: IfcCartesianPointList3D has one attribute there,
    /// its points - the library writes the TagList IFC4.3 added after it, as $, which a strict reader of IFC4 refuses.
    /// </summary>
    internal static void AsIfc4(string path)
    {
        var text = File.ReadAllText(path);
        var fixedText = System.Text.RegularExpressions.Regex.Replace(text, @"(=IFCCARTESIANPOINTLIST3D\((?:[^;]*?)\)),\$\);", "$1);");
        if (!ReferenceEquals(fixedText, text) && fixedText != text) File.WriteAllText(path, fixedText);
    }

    /// <summary>
    /// Builds the whole model in memory. Separate from saving so tests can read it back
    /// without going near a file.
    /// </summary>
    public static IfcStore Build(BimDocument document, IfcExportOptions? options = null)
    {
        options ??= new IfcExportOptions();

        var credentials = new XbimEditorCredentials
        {
            ApplicationDevelopersName = options.ApplicationName,
            ApplicationFullName = options.ApplicationName,
            ApplicationIdentifier = options.ApplicationName,
            ApplicationVersion = options.ApplicationVersion,
            EditorsGivenName = options.AuthorGivenName,
            EditorsFamilyName = options.AuthorFamilyName,
            EditorsOrganisationName = options.Organisation
        };

        var model = IfcStore.Create(credentials, XbimSchemaVersion.Ifc4, XbimStoreType.InMemoryModel);

        // The header says which subset of IFC this file claims to be. Receiving applications
        // read it to decide how to interpret what follows, and a file that declares nothing
        // gets treated with suspicion - so the view definition is stated rather than left
        // blank, and the originating system is us rather than whatever process is running.
        model.Header.FileDescription.Description.Clear();
        model.Header.FileDescription.Description.Add(options.Analytical ? "ViewDefinition [CoordinationView, StructuralAnalysisView]" : "ViewDefinition [CoordinationView]");

        model.Header.FileName.Name = document.ProjectInformation.Name;
        model.Header.FileName.OriginatingSystem = $"{options.ApplicationName} {options.ApplicationVersion}";

        var author = $"{options.AuthorGivenName} {options.AuthorFamilyName}".Trim();
        if (author.Length > 0) model.Header.FileName.AuthorName.Add(author);
        if (options.Organisation.Length > 0) model.Header.FileName.Organization.Add(options.Organisation);

        // What is asked of the model again and again - each wall's joins and openings, each storey's outline - worked out once for
        // the export: the model does not change while it is written.
        using (ModelCache.Begin(document))
        using (var transaction = model.BeginTransaction("Export"))
        {
            new Exporter(model, document) { Origin = options.Origin, Analytical = options.Analytical, Progress = options.Progress, Cancel = options.Cancel }.Run();
            transaction.Commit();
        }

        return model;
    }

    /// <summary>
    /// One export. It is a class rather than a pile of static methods because almost every
    /// step needs the same few lookups - which storey an element belongs to, which IFC
    /// material stands for one of ours - and threading those through arguments obscures what
    /// each step is doing.
    /// </summary>
    /// <summary>The IFC class a component of this type goes out as - what COBie's ExtObject names it.</summary>
    internal static string ClassName(ComponentType type) => Exporter.ClassOf(type) switch
    {
        Exporter.ComponentClass.Furniture => "IfcFurniture",
        Exporter.ComponentClass.Sanitary => "IfcSanitaryTerminal",
        Exporter.ComponentClass.Appliance => "IfcElectricAppliance",
        Exporter.ComponentClass.Light => "IfcLightFixture",
        Exporter.ComponentClass.Heater => "IfcSpaceHeater",
        Exporter.ComponentClass.Outlet => "IfcOutlet",
        Exporter.ComponentClass.Switch => "IfcSwitchingDevice",
        Exporter.ComponentClass.Planting => "IfcGeographicElement",
        Exporter.ComponentClass.Fan => "IfcFan",
        Exporter.ComponentClass.Sensor => "IfcSensor",
        Exporter.ComponentClass.Alarm => "IfcAlarm",
        Exporter.ComponentClass.Board => "IfcElectricDistributionBoard",
        Exporter.ComponentClass.Control => "IfcUnitaryControlElement",
        Exporter.ComponentClass.Boiler => "IfcBoiler",
        Exporter.ComponentClass.Tank => "IfcTank",
        Exporter.ComponentClass.Valve or Exporter.ComponentClass.AirValve => "IfcValve",
        Exporter.ComponentClass.Meter => "IfcFlowMeter",
        Exporter.ComponentClass.Chamber => "IfcDistributionChamberElement",
        Exporter.ComponentClass.HeatPump or Exporter.ComponentClass.ExtractUnit => "IfcUnitaryEquipment",
        Exporter.ComponentClass.HeatRecovery => "IfcAirToAirHeatRecovery",
        Exporter.ComponentClass.Chiller => "IfcChiller",
        Exporter.ComponentClass.HeatExchanger => "IfcHeatExchanger",
        Exporter.ComponentClass.FanCoil or Exporter.ComponentClass.AirHandler => "IfcUnitaryEquipment",
        Exporter.ComponentClass.AirTerminalBox => "IfcAirTerminalBox",
        Exporter.ComponentClass.CooledBeam => "IfcCooledBeam",
        Exporter.ComponentClass.AirTerminal => "IfcAirTerminal",
        Exporter.ComponentClass.Sprinkler => "IfcFireSuppressionTerminal",
        Exporter.ComponentClass.Pump => "IfcPump",
        Exporter.ComponentClass.Transport => "IfcTransportElement",
        Exporter.ComponentClass.AudioVisual => "IfcAudioVisualAppliance",
        Exporter.ComponentClass.Communications => "IfcCommunicationsAppliance",
        _ => "IfcBuildingElementProxy"
    };

    private sealed partial class Exporter
    {
        private readonly IfcStore _model;
        private readonly BimDocument _document;

        private readonly Dictionary<Guid, IfcBuildingStorey> _storeys = new();
        private readonly Dictionary<Guid, IfcMaterial> _materials = new();
        private readonly Dictionary<Guid, IfcTypeProduct> _types = new();
        private readonly Dictionary<Guid, IfcMaterialLayerSet> _layerSets = new();
        private readonly Dictionary<Guid, IfcWall> _walls = new();

        private IfcGeometricRepresentationContext _context = null!;
        private IfcLocalPlacement _origin = null!;

        /// <summary>Where the origin goes instead of the survey point; null for that.</summary>
        public (double X, double Y, double Z, double Rotation)? Origin { get; init; }

        public Exporter(IfcStore model, BimDocument document)
        {
            _model = model;
            _document = document;
        }

        private T New<T>(Action<T>? initialise = null) where T : IInstantiableEntity, IPersistEntity =>
            _model.Instances.New(initialise ?? (_ => { }));

        public void Run()
        {
            // Rooms traced and chimneys measured once for the whole export, nothing changing under it.
            using var rooms = new RoomsOf.Outlines();
            using var cache = ModelCache.Begin(_document);
            using var heights = new Chimneys.Heights();

            var project = CreateProject();
            var building = CreateSpatialStructure(project);

            foreach (var material in _document.Materials) _materials[material.Id] = CreateMaterial(material);

            Step("Walls", 0.05);
            foreach (var wall in _document.Walls) ExportWall(wall);
            Step("Floors and roofs", 0.2);
            foreach (var slab in _document.All<Slab>()) ExportSlab(slab);
            foreach (var edge in _document.All<RoofEdgeSweep>()) ExportRoofEdgeSweep(edge);
            foreach (var pipe in _document.All<Downpipe>()) ExportDownpipe(pipe);
            foreach (var barrier in _document.All<CavityBarrier>()) ExportCavityBarrier(barrier);
            foreach (var slabEdge in _document.All<SlabEdge>())
                if (SlabEdgeRuns.Mesh(_document, slabEdge) is { } edgeMesh)
                    ExportMeshProxy(slabEdge, edgeMesh, _document.FindType<SlabEdgeType>(slabEdge.TypeId)?.Name ?? "Slab Edge", "Slab Edge");
            foreach (var drain in _document.All<RoofDrain>()) ExportRoofDrain(drain);
            foreach (var chimney in _document.All<Chimney>()) ExportChimney(chimney);
            Step("Stairs, ramps and railings", 0.3);
            foreach (var stair in _document.All<Stair>()) ExportStair(stair);
            foreach (var ramp in _document.All<Ramp>()) ExportRamp(ramp);
            foreach (var railing in _document.All<Railing>()) ExportRailing(railing);
            Step("The structure", 0.35);
            foreach (var beam in _document.All<Beam>()) ExportBeam(beam);
            foreach (var column in _document.All<Column>()) ExportColumn(column);
            foreach (var footing in _document.Elements.Where(Footings.IsFoundation).ToList()) ExportFooting(footing);
            foreach (var ground in _document.All<Toposurface>()) ExportGround(ground);
            foreach (var system in _document.All<BeamSystem>()) ExportBeamSystem(system);
            foreach (var framing in _document.All<SlabFraming>()) ExportSlabFraming(framing);
            foreach (var framing in _document.All<WallFraming>()) ExportWallFraming(framing);
            foreach (var truss in _document.All<Truss>()) ExportTruss(truss);
            Step("Fittings and furniture", 0.45);
            foreach (var component in _document.All<Component>()) ExportComponent(component);
            foreach (var shaped in _document.All<PolygonWall>()) ExportPolygonWall(shaped);
            foreach (var roofWindow in _document.All<RoofWindow>()) ExportRoofWindow(roofWindow);
            Step("Doors, windows and openings", 0.55);
            foreach (var opening in _document.Openings) ExportOpening(opening);
            Step("Rooms", 0.62);
            foreach (var room in _document.All<Room>()) ExportRoom(room);
            ExportDwellings();
            ExportGrids();

            // The services, the analytical model and the joints before what refers to them - their classification, their tasks in the
            // programme, their asset groups (2026-12-04 audit: exported after those, pipes, ducts, trays and valves had none of them).
            Step("Services", 0.68);
            ExportSystems(building);
            if (Analytical) ExportAnalytical(building);
            ExportJoints();
            Step("Classification, programme and handover", 0.75);
            ExportMaterials();
            ExportClassifications();
            ExportProgramme();
            ExportHandover();

            // Each element's base quantities (round 177); the site, the building and its storeys measured; then the levels that are only
            // references folded into their storeys.
            Step("Quantities", 0.82);
            ExportBaseQuantities();
            DescribeSpatialStructure(project, building);
            FoldReferenceLevels();
            Step("Putting the model together", 0.9);
        }

        /// <summary>Told what is being written, and how far along: stopped here where asked to.</summary>
        public Action<string, double>? Progress { get; init; }

        public CancellationToken Cancel { get; init; }

        private void Step(string doing, double share)
        {
            Cancel.ThrowIfCancellationRequested();
            Progress?.Invoke(doing, share);
        }

        // ---- steel joints (round 182) ------------------------------------------------

        private readonly Dictionary<string, IfcRelAssociatesMaterial> _grades = new();

        /// <summary>A part made of a grade of steel - S275, 8.8, F1554-36 - one material and one association a grade, holding every part of it.</summary>
        private void MadeOf(IfcProduct part, string grade)
        {
            if (_grades.TryGetValue(grade, out var association))
            {
                association.RelatedObjects.Add(part);
                return;
            }

            var material = New<IfcMaterial>(m =>
            {
                m.Name = SteelJoints.IsUsGrade(grade) ? $"ASTM {grade}" : grade.Contains('.') ? $"Grade {grade}" : grade;
                m.Category = "steel";
            });
            _grades[grade] = New<IfcRelAssociatesMaterial>(relation =>
            {
                relation.RelatingMaterial = material;
                relation.RelatedObjects.Add(part);
            });
        }

        /// <summary>
        /// Each steel joint (round 182) as an IfcElementAssembly - an end plate or fin plate made in the shop, a base plate put in on site - of its plate, an IfcPlate swept from a rectangle
        /// with Qto_PlateBaseQuantities, and its bolts, each an IfcMechanicalFastener, BOLT or ANCHORBOLT, swept along its length; each in its grade; the assembly on its member's storey and
        /// the parts placed within it. Where the joint holds its member to another - a beam to the column or beam it frames into, a column to the pad under it - it realises that
        /// connection: IfcRelConnectsWithRealizingElements.
        /// </summary>
        private void ExportJoints()
        {
            foreach (var laid in SteelJoints.All(_document))
            {
                if (!_products.TryGetValue(laid.Member.Id, out var member) || member is not IfcElement joined) continue;
                var storey = StoreyOf(laid.Member);
                var elevation = _document.FindLevel(laid.Member.LevelId)?.Elevation ?? 0;
                var joint = laid.Joint;
                var kind = joint.Kind switch { SteelJointKind.EndPlate => "END PLATE", SteelJointKind.FinPlate => "FIN PLATE", _ => "BASE PLATE" };
                var assembly = New<IfcElementAssembly>(a =>
                {
                    a.GlobalId = IfcGloballyUniqueId.ConvertToBase64(Derived(laid.Member.Id, $"joint {laid.Field}", 0));
                    a.Name = joint.Name;
                    a.Description = joint.ToString();
                    a.Tag = laid.Member.Mark;
                    a.ObjectType = kind;
                    a.PredefinedType = IfcElementAssemblyTypeEnum.USERDEFINED;
                    a.AssemblyPlace = joint.Kind == SteelJointKind.BasePlate ? IfcAssemblyPlaceEnum.SITE : IfcAssemblyPlaceEnum.FACTORY;
                    a.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                    {
                        placement.PlacementRelTo = storey?.ObjectPlacement;
                        placement.RelativePlacement = Placement(Point3D(0, 0, 0));
                    });
                });
                if (storey is not null)
                    New<IfcRelContainedInSpatialStructure>(relation =>
                    {
                        relation.RelatingStructure = storey;
                        relation.RelatedElements.Add(assembly);
                    });
                IfcLocalPlacement Within() => New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = assembly.ObjectPlacement;
                    placement.RelativePlacement = Placement(Point3D(0, 0, 0));
                });

                // The plate: its rectangle on the face it is swept from, swept through its thickness.
                var plate = laid.Plate;
                var face = plate.At(0, 0, -1);
                var body = New<IfcShapeRepresentation>(r =>
                {
                    r.ContextOfItems = _context;
                    r.RepresentationIdentifier = "Body";
                    r.RepresentationType = "SweptSolid";
                    r.Items.Add(New<IfcExtrudedAreaSolid>(solid =>
                    {
                        solid.SweptArea = New<IfcRectangleProfileDef>(profile =>
                        {
                            profile.ProfileType = IfcProfileTypeEnum.AREA;
                            profile.XDim = plate.Width;
                            profile.YDim = plate.Depth;
                        });
                        solid.Position = New<IfcAxis2Placement3D>(at =>
                        {
                            at.Location = Point3D(face.X, face.Y, face.Z - elevation);
                            at.Axis = Direction(Round(plate.Through.X), Round(plate.Through.Y), Round(plate.Through.Z));
                            at.RefDirection = Direction(Round(plate.Across.X), Round(plate.Across.Y), Round(plate.Across.Z));
                        });
                        solid.ExtrudedDirection = Direction(0, 0, 1);
                        solid.Depth = plate.Thickness;
                    }));
                });
                var made = New<IfcPlate>(p =>
                {
                    p.GlobalId = IfcGloballyUniqueId.ConvertToBase64(Derived(laid.Member.Id, $"joint {laid.Field} plate", 0));
                    p.Name = $"{joint.Name} {plate.Width:0.#} x {plate.Depth:0.#} x {plate.Thickness:0.#}";
                    p.Tag = laid.Member.Mark;
                    p.ObjectType = kind;
                    p.PredefinedType = IfcPlateTypeEnum.USERDEFINED;
                    p.ObjectPlacement = Within();
                    p.Representation = New<IfcProductDefinitionShape>(shape => shape.Representations.Add(body));
                });
                MadeOf(made, joint.Grade);
                WriteQuantities(made, BaseQuantities.Plate(joint));
                var parts = new List<IfcObjectDefinition> { made };

                // Its bolts, each a disk swept from its head's end past its nut.
                for (var index = 0; index < laid.Bolts.Count; index++)
                {
                    var bolt = laid.Bolts[index];
                    var line = New<IfcPolyline>(polyline =>
                    {
                        polyline.Points.Add(Point3D(bolt.From.X, bolt.From.Y, bolt.From.Z - elevation));
                        polyline.Points.Add(Point3D(bolt.To.X, bolt.To.Y, bolt.To.Z - elevation));
                    });
                    var shaft = New<IfcShapeRepresentation>(r =>
                    {
                        r.ContextOfItems = _context;
                        r.RepresentationIdentifier = "Body";
                        r.RepresentationType = "AdvancedSweptSolid";
                        r.Items.Add(New<IfcSweptDiskSolid>(disk =>
                        {
                            disk.Directrix = line;
                            disk.Radius = bolt.Diameter / 2;
                        }));
                    });
                    var number = index;
                    var fastener = New<IfcMechanicalFastener>(f =>
                    {
                        f.GlobalId = IfcGloballyUniqueId.ConvertToBase64(Derived(laid.Member.Id, $"joint {laid.Field} bolt", number));
                        f.Name = joint.BoltName;
                        f.Tag = laid.Member.Mark;
                        f.ObjectPlacement = Within();
                        f.Representation = New<IfcProductDefinitionShape>(shape => shape.Representations.Add(shaft));
                        f.NominalDiameter = bolt.Diameter;
                        f.NominalLength = Math.Round(bolt.Length);
                        f.PredefinedType = bolt.Anchor ? IfcMechanicalFastenerTypeEnum.ANCHORBOLT : IfcMechanicalFastenerTypeEnum.BOLT;
                    });
                    MadeOf(fastener, joint.BoltGrade);
                    parts.Add(fastener);
                }

                Aggregate(assembly, parts);

                // What it joins the member to.
                Element? held = laid.HeldBy ?? (laid.Member is Column column ? Footings.Under(_document, column) : null);
                if (held is not null && _products.TryGetValue(held.Id, out var other) && other is IfcElement holder && !ReferenceEquals(holder, joined))
                    New<IfcRelConnectsWithRealizingElements>(relation =>
                    {
                        relation.RelatingElement = holder;
                        relation.RelatedElement = joined;
                        relation.RealizingElements.Add(assembly);
                        relation.ConnectionType = kind;
                    });
            }
        }

        // ---- the spatial structure described (round 176) ---------------------------

        private IfcSite? _site;

        /// <summary>
        /// The site, the building and each storey as IFC4 describes them: Pset_SiteCommon and Qto_SiteBaseQuantities with the site's
        /// boundary as its footprint, Pset_BuildingCommon and Qto_BuildingBaseQuantities, Pset_BuildingStoreyCommon and
        /// Qto_BuildingStoreyBaseQuantities - and the client as the project's actor.
        /// </summary>
        private void DescribeSpatialStructure(IfcProject project, IfcBuilding building)
        {
            var information = _document.ProjectInformation;
            var sprinklered = information.Sprinklered;

            foreach (var level in BuildingStoreys.Storeys(_document))
            {
                if (!_storeys.TryGetValue(level.Id, out var storey)) continue;
                var figures = BuildingStoreys.Figures(_document, level);
                WriteSet(storey, "Pset_BuildingStoreyCommon", new Dictionary<string, IfcValue?>
                {
                    ["EntranceLevel"] = new IfcBoolean(figures.Entrance),
                    ["AboveGround"] = new IfcLogical(figures.AboveGround),
                    ["SprinklerProtection"] = new IfcBoolean(sprinklered),
                    ["SprinklerProtectionAutomatic"] = sprinklered ? new IfcBoolean(true) : null,
                    ["GrossPlannedArea"] = new IfcAreaMeasure(Math.Round(figures.GrossArea / 1e6, 3)),
                    ["NetPlannedArea"] = new IfcAreaMeasure(Math.Round(figures.NetArea / 1e6, 3))
                });
                WriteQuantities(storey, "Qto_BuildingStoreyBaseQuantities",
                    LengthQuantity("GrossHeight", figures.GrossHeight),
                    figures.NetHeight is { } net ? LengthQuantity("NetHeight", net) : null,
                    AreaQuantity("GrossFloorArea", figures.GrossArea / 1e6),
                    AreaQuantity("NetFloorArea", figures.NetArea / 1e6),
                    VolumeQuantity("GrossVolume", figures.GrossVolume / 1e9));
            }

            var whole = BuildingStoreys.Building(_document);
            var construction = information.ClearanceStandard.IsUs() && information.ConstructionType != ConstructionType.NotSet
                ? System.Text.RegularExpressions.Regex.Replace(information.ConstructionType.ToString(), "([IV]+)([AB])$", "$1-$2")
                : null;
            WriteSet(building, "Pset_BuildingCommon", new Dictionary<string, IfcValue?>
            {
                ["NumberOfStoreys"] = new IfcInteger(whole.Storeys),
                ["OccupancyType"] = string.IsNullOrWhiteSpace(information.BuildingType) ? null : new IfcLabel(information.BuildingType),
                ["FireProtectionClass"] = construction is null ? null : new IfcLabel(construction),
                ["SprinklerProtection"] = new IfcBoolean(sprinklered),
                ["SprinklerProtectionAutomatic"] = sprinklered ? new IfcBoolean(true) : null,
                ["GrossPlannedArea"] = new IfcAreaMeasure(Math.Round(whole.GrossArea / 1e6, 3)),
                ["NetPlannedArea"] = new IfcAreaMeasure(Math.Round(whole.NetArea / 1e6, 3)),
                ["YearOfConstruction"] = information.YearOfConstruction is { } year ? new IfcLabel(year.ToString(System.Globalization.CultureInfo.InvariantCulture)) : null,
                ["IsLandmarked"] = new IfcLogical(information.Listed)
            });
            WriteQuantities(building, "Qto_BuildingBaseQuantities",
                LengthQuantity("Height", whole.Height),
                whole.EaveHeight is { } eaves ? LengthQuantity("EavesHeight", eaves) : null,
                AreaQuantity("FootprintArea", whole.Footprint / 1e6),
                AreaQuantity("GrossFloorArea", whole.GrossArea / 1e6),
                AreaQuantity("NetFloorArea", whole.NetArea / 1e6),
                VolumeQuantity("GrossVolume", whole.GrossVolume / 1e9));

            if (_site is { } site && BuildingStoreys.Site(_document, whole) is { } land)
            {
                WriteSet(site, "Pset_SiteCommon", new Dictionary<string, IfcValue?>
                {
                    ["TotalArea"] = new IfcAreaMeasure(Math.Round(land.Area / 1e6, 3)),
                    ["BuildableArea"] = land.Buildable is { } buildable ? new IfcAreaMeasure(Math.Round(buildable / 1e6, 3)) : null,
                    ["SiteCoverageRatio"] = land.Coverage > 0 ? new IfcPositiveRatioMeasure(Math.Round(land.Coverage, 4)) : null,
                    ["FloorAreaRatio"] = land.FloorAreaRatio > 0 ? new IfcPositiveRatioMeasure(Math.Round(land.FloorAreaRatio, 4)) : null
                });
                WriteQuantities(site, "Qto_SiteBaseQuantities",
                    LengthQuantity("GrossPerimeter", land.Perimeter),
                    AreaQuantity("GrossArea", land.Area / 1e6));

                // Its boundary as its footprint, closed.
                var corners = land.Boundary.Boundary;
                site.Representation = New<IfcProductDefinitionShape>(shape => shape.Representations.Add(New<IfcShapeRepresentation>(r =>
                {
                    r.ContextOfItems = _context;
                    r.RepresentationIdentifier = "FootPrint";
                    r.RepresentationType = "GeometricCurveSet";
                    r.Items.Add(New<IfcGeometricCurveSet>(set => set.Elements.Add(New<IfcPolyline>(line =>
                    {
                        foreach (var corner in corners.Append(corners[0])) line.Points.Add(Point2Dto(corner));
                    }))));
                })));
            }

            // The client, as the project's actor in the role of client.
            if (!string.IsNullOrWhiteSpace(information.Client))
                New<IfcRelAssignsToActor>(relation =>
                {
                    relation.RelatedObjects.Add(project);
                    relation.RelatingActor = New<IfcActor>(actor =>
                    {
                        actor.Name = information.Client;
                        actor.TheActor = New<IfcOrganization>(organisation => organisation.Name = information.Client);
                    });
                    relation.ActingRole = New<IfcActorRole>(role => role.Role = IfcRoleEnum.CLIENT);
                });
        }

        /// <summary>
        /// A level that is only a reference is no storey: what stands on it is put in the storey it is in, the nearest storey under it,
        /// its spaces made that storey's, and its placement kept for what is placed on it, now on that storey's at its height over it.
        /// </summary>
        private void FoldReferenceLevels()
        {
            foreach (var level in _document.Levels.Where(level => !level.BuildingStorey).ToList())
            {
                var hostLevel = BuildingStoreys.Host(_document, level);
                if (hostLevel == level || !_storeys.TryGetValue(level.Id, out var reference) || !_storeys.TryGetValue(hostLevel.Id, out var host)) continue;

                foreach (var relation in _model.Instances.OfType<IfcRelContainedInSpatialStructure>().Where(each => each.RelatingStructure == reference).ToList())
                    relation.RelatingStructure = host;
                foreach (var relation in _model.Instances.OfType<IfcRelAggregates>().Where(each => each.RelatingObject == reference).ToList())
                    relation.RelatingObject = host;
                foreach (var relation in _model.Instances.OfType<IfcRelAggregates>().Where(each => each.RelatedObjects.Contains(reference)).ToList())
                {
                    relation.RelatedObjects.Remove(reference);
                    if (relation.RelatedObjects.Count == 0) _model.Delete(relation);
                }

                if (reference.ObjectPlacement is IfcLocalPlacement placement)
                {
                    placement.PlacementRelTo = host.ObjectPlacement;
                    placement.RelativePlacement = Placement(Point3D(0, 0, level.Elevation - hostLevel.Elevation));
                    reference.ObjectPlacement = null;
                }

                _model.Delete(reference);
                _storeys[level.Id] = host;
            }
        }

        /// <summary>
        /// Every element's base quantities - IFC4's Qto_ sets, measured by <see cref="BaseQuantities"/> - on what it went out as, where
        /// that is the entity the set is for: a wall's on its IfcWall, not on the sweeps along it; and each room's on its space.
        /// </summary>
        private void ExportBaseQuantities()
        {
            foreach (var (id, product) in _products)
            {
                if (_document.FindElement(id) is not { } element || element is Room) continue;
                if (BaseQuantities.Of(_document, element) is { } set && Takes(product, set.Name)) WriteQuantities(product, set);

                // What goes out as a proxy, by the surface and volume of its body as the 3D view draws it.
                else if (product is IfcBuildingElementProxy && element is not CoreWall)
                {
                    var body = ModelMeshBuilder.Build(_document, each => each.Id == element.Id).Where(mesh => !mesh.IsEmpty).ToList();
                    if (body.Count > 0) WriteQuantities(product, BaseQuantities.Proxy(body));
                }
            }

            foreach (var (id, space) in _spaces)
                if (_document.FindElement(id) is Room room && BaseQuantities.Space(_document, room) is { } set) WriteQuantities(space, set);
        }

        /// <summary>Whether a quantity set is for what an element went out as.</summary>
        private static bool Takes(IfcProduct product, string set) => set switch
        {
            "Qto_WallBaseQuantities" => product is IfcWall,
            "Qto_CurtainWallQuantities" => product is IfcCurtainWall,
            "Qto_SlabBaseQuantities" => product is IfcSlab,
            "Qto_RoofBaseQuantities" => product is IfcRoof,
            "Qto_CoveringBaseQuantities" => product is IfcCovering,
            "Qto_DoorBaseQuantities" => product is IfcDoor,
            "Qto_WindowBaseQuantities" => product is IfcWindow,
            "Qto_RailingBaseQuantities" => product is IfcRailing,
            "Qto_ChimneyBaseQuantities" => product is IfcChimney,
            "Qto_ColumnBaseQuantities" => product is IfcColumn,
            "Qto_BeamBaseQuantities" => product is IfcBeam,
            "Qto_MemberBaseQuantities" => product is IfcMember { PredefinedType: IfcMemberTypeEnum.BRACE },
            "Qto_FootingBaseQuantities" => product is Xbim.Ifc4.StructuralElementsDomain.IfcFooting,
            "Qto_PileBaseQuantities" => product is Xbim.Ifc4.StructuralElementsDomain.IfcPile,
            "Qto_PipeSegmentBaseQuantities" => product is Xbim.Ifc4.HvacDomain.IfcPipeSegment,
            "Qto_DuctSegmentBaseQuantities" => product is Xbim.Ifc4.HvacDomain.IfcDuctSegment,
            "Qto_CableCarrierSegmentBaseQuantities" => product is Xbim.Ifc4.ElectricalDomain.IfcCableCarrierSegment,
            "Qto_CableSegmentBaseQuantities" => product is Xbim.Ifc4.ElectricalDomain.IfcCableSegment,
            "Qto_PipeFittingBaseQuantities" => product is Xbim.Ifc4.HvacDomain.IfcPipeFitting,
            "Qto_DuctFittingBaseQuantities" => product is Xbim.Ifc4.HvacDomain.IfcDuctFitting,
            _ => false
        };

        /// <summary>A quantity set measured in the model's units - mm, mm², mm³, kg - written in the file's: mm, m², m³, kg.</summary>
        private void WriteQuantities(IfcObject product, QuantitySet set) =>
            WriteQuantities(product, set.Name, set.Quantities.Where(quantity => double.IsFinite(quantity.Value) && quantity.Value >= 0).Select(quantity => quantity.Kind switch
            {
                QuantityKind.Length => LengthQuantity(quantity.Name, quantity.Value),
                QuantityKind.Area => AreaQuantity(quantity.Name, quantity.Value / 1e6),
                QuantityKind.Volume => VolumeQuantity(quantity.Name, quantity.Value / 1e9),
                QuantityKind.Weight => New<IfcQuantityWeight>(q => { q.Name = quantity.Name; q.WeightValue = Math.Round(quantity.Value, 2); }),
                _ => (IfcPhysicalSimpleQuantity)New<IfcQuantityCount>(q => { q.Name = quantity.Name; q.CountValue = quantity.Value; })
            }).ToArray());

        /// <summary>A product's base quantities: an IfcElementQuantity of those given, related to it - nothing where none is.</summary>
        private void WriteQuantities(IfcObject product, string name, params IfcPhysicalSimpleQuantity?[] quantities)
        {
            var given = quantities.OfType<IfcPhysicalSimpleQuantity>().ToList();
            if (given.Count == 0) return;
            var set = New<IfcElementQuantity>(quantity =>
            {
                quantity.Name = name;
                foreach (var each in given) quantity.Quantities.Add(each);
            });
            New<IfcRelDefinesByProperties>(relation =>
            {
                relation.RelatingPropertyDefinition = set;
                relation.RelatedObjects.Add(product);
            });
        }

        private IfcQuantityLength LengthQuantity(string name, double millimetres) =>
            New<IfcQuantityLength>(quantity => { quantity.Name = name; quantity.LengthValue = Math.Round(millimetres, 1); });

        // To the square and cubic millimetre (round 187: to a thousandth of a metre until then, which made a small pipe's section or a joint's plate nothing).
        private IfcQuantityArea AreaQuantity(string name, double squareMetres) =>
            New<IfcQuantityArea>(quantity => { quantity.Name = name; quantity.AreaValue = Math.Round(squareMetres, 6); });

        private IfcQuantityVolume VolumeQuantity(string name, double cubicMetres) =>
            New<IfcQuantityVolume>(quantity => { quantity.Name = name; quantity.VolumeValue = Math.Round(cubicMetres, 9); });

        /// <summary>
        /// Each element's classification - its type's code, or a room's own - as a reference into
        /// the project's classification, Uniclass to start with: one reference to each code, related
        /// to everything coded to it and to the types themselves.
        /// </summary>
        /// <summary>
        /// The construction programme (4D) as IFC4 has it: an IfcWorkSchedule controlling an
        /// IfcTask for each task - its planned and actual dates, duration, float, completion and
        /// whether it is critical in an IfcTaskTime - IfcRelSequence for each finish-to-start link
        /// and its lag, and IfcRelAssignsToProcess for what each task builds or takes down.
        /// </summary>
        private void ExportProgramme()
        {
            var schedule = _document.Construction;
            if (schedule.Tasks.Count == 0) return;

            static string When(DateOnly date, bool end) => date.ToDateTime(end ? new TimeOnly(17, 0) : new TimeOnly(8, 0)).ToString("yyyy-MM-ddTHH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
            static string Days(int days) => $"P{Math.Max(0, days)}D";
            var times = ConstructionPlanning.Time(schedule);
            var work = New<Xbim.Ifc4.ProcessExtension.IfcWorkSchedule>(plan =>
            {
                plan.GlobalId = IfcGloballyUniqueId.ConvertToBase64(PartId(schedule.Tasks[0].Id, 0x4D, 0xD4));
                plan.Name = "Construction programme";
                plan.CreationDate = new IfcDateTime(DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", System.Globalization.CultureInfo.InvariantCulture));
                plan.StartTime = new IfcDateTime(When(ConstructionPlanning.FirstDay(schedule), false));
                plan.FinishTime = new IfcDateTime(When(ConstructionPlanning.Finish(schedule), true));
                plan.PredefinedType = schedule.Tasks.Any(task => task.BaselineStart is not null) ? Xbim.Ifc4.Interfaces.IfcWorkScheduleTypeEnum.BASELINE : Xbim.Ifc4.Interfaces.IfcWorkScheduleTypeEnum.PLANNED;
            });

            var tasks = new Dictionary<Guid, Xbim.Ifc4.ProcessExtension.IfcTask>();
            foreach (var timed in times)
            {
                var task = timed.Task;
                var time = New<Xbim.Ifc4.DateTimeResource.IfcTaskTime>(taskTime =>
                {
                    taskTime.DurationType = Xbim.Ifc4.Interfaces.IfcTaskDurationEnum.WORKTIME;
                    taskTime.ScheduleDuration = new IfcDuration(Days(task.Duration));
                    taskTime.ScheduleStart = new IfcDateTime(When(timed.Start, false));
                    taskTime.ScheduleFinish = new IfcDateTime(When(timed.Finish, true));
                    taskTime.EarlyStart = new IfcDateTime(When(timed.Start, false));
                    taskTime.LateStart = new IfcDateTime(When(ConstructionPlanning.DateOf(schedule, timed.LateStart), false));
                    taskTime.TotalFloat = new IfcDuration(Days(timed.TotalFloat));
                    taskTime.IsCritical = timed.Critical;
                    if (task.ActualStart is { } began) taskTime.ActualStart = new IfcDateTime(When(began, false));
                    if (task.ActualFinish is { } ended) taskTime.ActualFinish = new IfcDateTime(When(ended, true));
                    if (task.PercentComplete > 0) taskTime.Completion = new IfcPositiveRatioMeasure(task.PercentComplete / 100);
                });
                tasks[task.Id] = New<Xbim.Ifc4.ProcessExtension.IfcTask>(each =>
                {
                    each.GlobalId = task.Id.ToIfc();
                    each.Name = task.Name;
                    each.IsMilestone = task.Duration == 0;
                    each.TaskTime = time;
                    each.Status = task.ActualFinish is not null ? "Completed" : task.ActualStart is not null ? "Started" : "Not started";
                    each.PredefinedType = task.Kind switch
                    {
                        TaskKind.Demolish => Xbim.Ifc4.Interfaces.IfcTaskTypeEnum.DEMOLITION,
                        TaskKind.Temporary => Xbim.Ifc4.Interfaces.IfcTaskTypeEnum.USERDEFINED,
                        _ => Xbim.Ifc4.Interfaces.IfcTaskTypeEnum.CONSTRUCTION
                    };
                    if (task.Kind == TaskKind.Temporary) each.ObjectType = "Temporary works";
                });
            }

            New<IfcRelAssignsToControl>(relation =>
            {
                relation.RelatingControl = work;
                relation.RelatedObjects.AddRange(tasks.Values);
            });

            foreach (var timed in times)
            foreach (var link in timed.Task.Predecessors.Where(link => tasks.ContainsKey(link.Predecessor)))
                New<Xbim.Ifc4.ProcessExtension.IfcRelSequence>(sequence =>
                {
                    sequence.RelatingProcess = tasks[link.Predecessor];
                    sequence.RelatedProcess = tasks[timed.Task.Id];
                    sequence.SequenceType = Xbim.Ifc4.Interfaces.IfcSequenceEnum.FINISH_START;
                    if (link.Lag != 0)
                        sequence.TimeLag = New<Xbim.Ifc4.DateTimeResource.IfcLagTime>(lag =>
                        {
                            lag.LagValue = new IfcDuration(Days(link.Lag));
                            lag.DurationType = Xbim.Ifc4.Interfaces.IfcTaskDurationEnum.WORKTIME;
                        });
                });

            foreach (var timed in times)
            {
                var built = ConstructionPlanning.Elements(_document, timed.Task).Select(element => _products.GetValueOrDefault(element.Id)).OfType<IfcProduct>().ToList();
                if (built.Count == 0) continue;
                New<IfcRelAssignsToProcess>(relation =>
                {
                    relation.RelatingProcess = tasks[timed.Task.Id];
                    relation.RelatedObjects.AddRange(built);
                });
            }
        }

        /// <summary>
        /// What each element still with no material is made of, by <see cref="IfcMaterials"/> (2026-12-09 audit: chimneys, gutters, fascias,
        /// soffits, eaves, downpipes, roof windows, shaped walls, ramps, slab edges, cavity barriers and footings went out with none).
        /// </summary>
        private void ExportMaterials()
        {
            var made = _model.Instances.OfType<IfcRelAssociatesMaterial>().SelectMany(relation => relation.RelatedObjects).OfType<IfcProduct>().ToHashSet();
            foreach (var (id, product) in _products)
            {
                if (made.Contains(product) || _document.FindElement(id) is not { } element || element is Room) continue;
                if (IfcMaterials.Of(_document, element) is { } material) MadeOf(product, material);
            }
        }

        private void ExportClassifications()
        {
            var table = _document.Classification;
            var objects = _model.Instances.OfType<IfcObjectDefinition>()
                .GroupBy(item => item.GlobalId.ToString()).ToDictionary(group => group.Key, group => group.First());
            var coded = new Dictionary<string, List<IfcObjectDefinition>>(StringComparer.OrdinalIgnoreCase);
            void Code(string code, Guid id)
            {
                if (string.IsNullOrWhiteSpace(code) || !objects.TryGetValue(id.ToIfc().ToString(), out var item)) return;
                if (!coded.TryGetValue(code.Trim(), out var list)) coded[code.Trim()] = list = new List<IfcObjectDefinition>();
                if (!list.Contains(item)) list.Add(item);
            }

            foreach (var element in _document.Elements)
            {
                var code = element is Room room ? room.ClassificationCode : LibraryClassification.CodeOf(_document, element) ?? string.Empty;
                Code(code, element.Id);
            }

            foreach (var type in _document.ElementTypes) Code(type.ClassificationCode, type.Id);

            // The pipe and duct fittings, classified as their runs' types' fittings are (round 187).
            foreach (var (code, id) in _fittingCodes) Code(code, id);

            // The parts of a whole coded as their whole's type is.
            foreach (var (code, item) in _wholeCodes)
            {
                if (!coded.TryGetValue(code, out var list)) coded[code] = list = new List<IfcObjectDefinition>();
                if (!list.Contains(item)) list.Add(item);
            }

            // The downpipes, by what their gutters are made of - in Uniclass, whose codes these are (2026-12-09 audit: they had none).
            if (table.System.StartsWith("Uniclass", StringComparison.OrdinalIgnoreCase))
                foreach (var pipe in _document.All<Downpipe>())
                    if (_document.Find<Gutter>(pipe.GutterId) is { } gutter && _document.FindType<GutterType>(gutter.TypeId) is { } gutterType)
                        Code(LibraryClassification.DownpipeCode(gutterType, _document), pipe.Id);

            // The parts of a whole that are no element of the model's: a curtain wall's mullions, panels and anchors (2026-12-04 audit) - in Uniclass.
            foreach (var (code, item) in _partCodes.Where(part => part.Code.Length > 0 && (table.System.StartsWith("Uniclass", StringComparison.OrdinalIgnoreCase) || table.Find(part.Code) is not null)))
            {
                if (!coded.TryGetValue(code.Trim(), out var list)) coded[code.Trim()] = list = new List<IfcObjectDefinition>();
                if (!list.Contains(item)) list.Add(item);
            }
            if (coded.Count == 0) return;

            var system = New<Xbim.Ifc4.ExternalReferenceResource.IfcClassification>(c =>
            {
                c.Name = table.System;
                c.Source = table.System.StartsWith("Uniclass", StringComparison.OrdinalIgnoreCase) ? "NBS" : null;
                if (!string.IsNullOrWhiteSpace(table.Edition)) c.Edition = table.Edition;
            });

            foreach (var (code, items) in coded.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                var reference = New<Xbim.Ifc4.ExternalReferenceResource.IfcClassificationReference>(r =>
                {
                    r.Identification = code;
                    r.Name = table.Find(code)?.Title ?? (table.System.StartsWith("Uniclass", StringComparison.OrdinalIgnoreCase) ? LibraryClassification.TitleOf(code) : null);
                    r.ReferencedSource = system;
                });
                New<IfcRelAssociatesClassification>(relation =>
                {
                    relation.RelatingClassification = reference;
                    foreach (var item in items) relation.RelatedObjects.Add(item);
                });
            }
        }

        /// <summary>
        /// The gridlines as one <c>IfcGrid</c> on the lowest storey: those running one way its U
        /// axes, the rest its V axes, each named with its bubble's letter or number - what a
        /// structural engineer's model and a setting-out survey are tied to.
        /// </summary>
        private void ExportGrids()
        {
            var grids = _document.All<Grid>().Where(grid => grid.Start.DistanceTo(grid.End) > 1).ToList();
            if (grids.Count == 0 || _storeys.Count == 0) return;

            var first = (grids[0].End - grids[0].Start).NormalisedOrDefault(Vector2D.UnitX);
            IfcGridAxis Axis(Grid grid) => New<IfcGridAxis>(axis =>
            {
                axis.AxisTag = grid.Name;
                axis.SameSense = true;
                axis.AxisCurve = New<IfcPolyline>(line =>
                {
                    line.Points.Add(Point2Dto(grid.Start));
                    line.Points.Add(Point2Dto(grid.End));
                });
            });

            var lowest = _document.Levels.OrderBy(level => level.Elevation).First();
            var storey = _storeys[lowest.Id];

            // A single gridline is no grid - IFC's has two rows of axes at least - and goes out as an annotation of it, its ObjectType GRID.
            if (grids.Count == 1)
            {
                var lone = grids[0];
                var note = New<IfcAnnotation>(annotation =>
                {
                    annotation.GlobalId = lone.Id.ToIfc();
                    annotation.Name = lone.Name;
                    annotation.ObjectType = "GRID";
                    annotation.ObjectPlacement = New<IfcLocalPlacement>(p =>
                    {
                        p.PlacementRelTo = storey.ObjectPlacement;
                        p.RelativePlacement = Placement(Point3D(0, 0, 0));
                    });
                    annotation.Representation = New<IfcProductDefinitionShape>(shape => shape.Representations.Add(New<IfcShapeRepresentation>(r =>
                    {
                        r.ContextOfItems = _context;
                        r.RepresentationIdentifier = "FootPrint";
                        r.RepresentationType = "GeometricCurveSet";
                        r.Items.Add(New<IfcGeometricCurveSet>(set => set.Elements.Add(New<IfcPolyline>(line =>
                        {
                            line.Points.Add(Point2Dto(lone.Start));
                            line.Points.Add(Point2Dto(lone.End));
                        }))));
                    })));
                });
                New<IfcRelContainedInSpatialStructure>(relation =>
                {
                    relation.RelatingStructure = storey;
                    relation.RelatedElements.Add(note);
                });
                return;
            }

            var axes = grids.Select(grid => (Grid: grid, Axis: Axis(grid))).ToList();

            var ifcGrid = New<IfcGrid>(g =>
            {
                g.GlobalId = Guid.NewGuid().ToIfc();
                g.Name = "Grid";
                g.ObjectPlacement = New<IfcLocalPlacement>(p =>
                {
                    p.PlacementRelTo = storey.ObjectPlacement;
                    p.RelativePlacement = Placement(Point3D(0, 0, 0));
                });

                foreach (var (grid, axis) in axes)
                {
                    var along = (grid.End - grid.Start).NormalisedOrDefault(Vector2D.UnitX);
                    if (Math.Abs(along.Dot(first)) >= Math.Cos(Math.PI / 4)) g.UAxes.Add(axis);
                    else g.VAxes.Add(axis);
                }

                // IFC asks a grid for both its rows (UAxes and VAxes LIST [1:?], an axis in one row only): gridlines all one way keep the first as the
                // U row and the rest as the V, every line where it is drawn.
                if (g.VAxes.Count == 0 && g.UAxes.Count > 1)
                {
                    var rest = g.UAxes.Skip(1).ToList();
                    foreach (var axis in rest) g.UAxes.Remove(axis);
                    g.VAxes.AddRange(rest);
                }

                g.Representation = New<IfcProductDefinitionShape>(shape => shape.Representations.Add(New<IfcShapeRepresentation>(r =>
                {
                    r.ContextOfItems = _context;
                    r.RepresentationIdentifier = "FootPrint";
                    r.RepresentationType = "GeometricCurveSet";
                    r.Items.Add(New<IfcGeometricCurveSet>(set =>
                    {
                        foreach (var (_, axis) in axes) set.Elements.Add(axis.AxisCurve);
                    }));
                })));
            });

            New<IfcRelContainedInSpatialStructure>(relation =>
            {
                relation.RelatingStructure = storey;
                relation.RelatedElements.Add(ifcGrid);
            });
        }

        // ---- project, units and the spatial tree --------------------------------

        private IfcProject CreateProject()
        {
            // Millimetres, degrees, square and cubic millimetres: the units the model is in,
            // so no coordinate is scaled on the way out and nothing is lost to rounding.
            var units = New<IfcUnitAssignment>(assignment =>
            {
                assignment.Units.Add(SiUnit(IfcUnitEnum.LENGTHUNIT, IfcSIUnitName.METRE, IfcSIPrefix.MILLI));
                assignment.Units.Add(SiUnit(IfcUnitEnum.AREAUNIT, IfcSIUnitName.SQUARE_METRE));
                assignment.Units.Add(SiUnit(IfcUnitEnum.VOLUMEUNIT, IfcSIUnitName.CUBIC_METRE));
                assignment.Units.Add(SiUnit(IfcUnitEnum.PLANEANGLEUNIT, IfcSIUnitName.RADIAN));
                assignment.Units.Add(SiUnit(IfcUnitEnum.THERMODYNAMICTEMPERATUREUNIT, IfcSIUnitName.DEGREE_CELSIUS));
                assignment.Units.Add(SiUnit(IfcUnitEnum.POWERUNIT, IfcSIUnitName.WATT));

                // The currency the costs written are in (2026-12-04 audit: IfcMonetaryMeasure written with no currency declared).
                assignment.Units.Add(New<IfcMonetaryUnit>(unit => unit.Currency = CurrencyCodeOf(_document)));
                if (Analytical) AnalyticalUnits(assignment);
            });

            _context = New<IfcGeometricRepresentationContext>(context =>
            {
                context.ContextType = "Model";
                context.CoordinateSpaceDimension = 3;
                context.Precision = Precision;
                context.WorldCoordinateSystem = Placement(Point3D(0, 0, 0));

                // True north as it lies on the plan - two dimensional, as IFC4's North2D rule asks - turned with a linked model put where its link puts it.
                var north = (_document.ProjectInformation.TrueNorth - (Origin is var (_, _, _, turned) ? turned : 0)) * Math.PI / 180;
                context.TrueNorth = New<IfcDirection>(direction => direction.SetXY(Round(Math.Sin(north)), Round(Math.Cos(north))));
            });

            // Where the file is on the map grid: its origin's eastings and northings, the grid's north, the height of its 0 (IFC4 IfcMapConversion).
            if (Origin is null && Georeference.MapConversion(_document.ProjectInformation) is var (eastings, northings, abscissa, ordinate))
            {
                var crs = _document.ProjectInformation.MapCrs;
                var (description, geodetic, vertical, projection, zone) = Georeference.Describe(crs);
                New<IfcMapConversion>(conversion =>
                {
                    conversion.SourceCRS = _context;
                    conversion.TargetCRS = New<IfcProjectedCRS>(target =>
                    {
                        target.Name = Georeference.Named(crs);
                        if (description is not null) target.Description = description;
                        if (geodetic is not null) target.GeodeticDatum = geodetic;
                        if (vertical is not null) target.VerticalDatum = vertical;
                        if (projection is not null) target.MapProjection = projection;
                        if (zone is not null) target.MapZone = zone;
                        target.MapUnit = MapUnitOf(_document.ProjectInformation.MapUnit);
                    });
                    conversion.Eastings = eastings;
                    conversion.Northings = northings;
                    conversion.OrthogonalHeight = _document.ProjectInformation.SiteAltitude / Georeference.MetresPer(_document.ProjectInformation.MapUnit);
                    conversion.XAxisAbscissa = Round(abscissa);
                    conversion.XAxisOrdinate = Round(ordinate);
                    conversion.Scale = Georeference.Scale(_document.ProjectInformation);
                });
            }

            // Everything is placed from here: the origin, or - for a model brought in from a national grid - back where it was set out.
            var survey = _document.ProjectInformation.SurveyOffset;
            _origin = Origin is var (x, y, z, rotation)
                ? New<IfcLocalPlacement>(placement => placement.RelativePlacement = New<IfcAxis2Placement3D>(axis =>
                {
                    axis.Location = Point3D(x, y, z);
                    axis.Axis = Direction(0, 0, 1);
                    axis.RefDirection = Direction(Math.Cos(rotation * Math.PI / 180), Math.Sin(rotation * Math.PI / 180), 0);
                }))
                : New<IfcLocalPlacement>(placement => placement.RelativePlacement = Placement(Point3D(survey.X, survey.Y, 0)));

            var information = _document.ProjectInformation;

            return New<IfcProject>(project =>
            {
                project.GlobalId = Guid.NewGuid().ToIfc();
                project.Name = information.Name;
                project.LongName = information.Number;
                project.Phase = information.BuildingType;
                project.UnitsInContext = units;
                project.RepresentationContexts.Add(_context);
            });
        }

        /// <summary>
        /// Project contains site contains building contains storeys - the containment chain
        /// IFC expects. Elements hang off the storeys, and a storey that is not reachable from
        /// the project is a storey most viewers will not show.
        /// </summary>
        private IfcBuilding CreateSpatialStructure(IfcProject project)
        {
            var information = _document.ProjectInformation;

            var address = PostalAddress(information);
            var site = _site = New<IfcSite>(s =>
            {
                s.Name = string.IsNullOrWhiteSpace(information.Address) ? "Site" : information.Address;
                s.CompositionType = IfcElementCompositionEnum.ELEMENT;
                s.ObjectPlacement = _origin;

                // Where the site is on the earth, and how high its 0 is above the sea.
                if (Georeference.Site(information) is var (latitude, longitude))
                {
                    s.RefLatitude = new IfcCompoundPlaneAngleMeasure(Georeference.Compound(latitude).ToList());
                    s.RefLongitude = new IfcCompoundPlaneAngleMeasure(Georeference.Compound(longitude).ToList());
                }
                s.RefElevation = information.SiteAltitude * 1000;
                if (address is not null) s.SiteAddress = address;
            });

            var building = New<IfcBuilding>(b =>
            {
                b.Name = string.IsNullOrWhiteSpace(information.Name) ? "Building" : information.Name;
                b.CompositionType = IfcElementCompositionEnum.ELEMENT;
                b.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = _origin;
                    placement.RelativePlacement = Placement(Point3D(0, 0, 0));
                });
                b.ElevationOfRefHeight = information.SiteAltitude * 1000;
                if (address is not null) b.BuildingAddress = address;
            });

            Aggregate(project, site);
            Aggregate(site, building);

            foreach (var level in _document.Levels.OrderBy(level => level.Elevation))
            {
                var storey = New<IfcBuildingStorey>(s =>
                {
                    s.GlobalId = level.Id.ToIfc();
                    s.Name = level.Name;
                    s.CompositionType = IfcElementCompositionEnum.ELEMENT;
                    s.Elevation = level.Elevation;

                    // Each storey sits at its own height, and everything on it is placed
                    // relative to that - so moving a storey in IFC moves its contents too.
                    s.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                    {
                        placement.PlacementRelTo = _origin;
                        placement.RelativePlacement = Placement(Point3D(0, 0, level.Elevation));
                    });
                });

                Aggregate(building, storey);
                _storeys[level.Id] = storey;
            }

            return building;
        }

        private IfcBuildingStorey? StoreyOf(Element element) =>
            _storeys.TryGetValue(element.LevelId, out var storey) ? storey : _storeys.Values.FirstOrDefault();

        /// <summary>A map grid's unit: the metre, or a foot by its conversion to it - the international foot 0.3048 m, the US survey foot 1200/3937 m.</summary>
        private IfcNamedUnit MapUnitOf(MapUnit unit) => unit == MapUnit.Metre
            ? SiUnit(IfcUnitEnum.LENGTHUNIT, IfcSIUnitName.METRE)
            : New<IfcConversionBasedUnit>(foot =>
            {
                foot.Name = unit == MapUnit.UsSurveyFoot ? "US SURVEY FOOT" : "FOOT";
                foot.UnitType = IfcUnitEnum.LENGTHUNIT;
                foot.Dimensions = New<IfcDimensionalExponents>(d => (d.LengthExponent, d.MassExponent, d.TimeExponent, d.ElectricCurrentExponent, d.ThermodynamicTemperatureExponent, d.AmountOfSubstanceExponent, d.LuminousIntensityExponent) = (1, 0, 0, 0, 0, 0, 0));
                foot.ConversionFactor = New<IfcMeasureWithUnit>(measure =>
                {
                    measure.ValueComponent = new IfcLengthMeasure(Georeference.MetresPer(unit));
                    measure.UnitComponent = SiUnit(IfcUnitEnum.LENGTHUNIT, IfcSIUnitName.METRE);
                });
            });

        /// <summary>The project's address as IfcPostalAddress: its lines, town, region and postcode, and country - none where it has none.</summary>
        private IfcPostalAddress? PostalAddress(ProjectInformation information)
        {
            if (string.IsNullOrWhiteSpace(information.Address)) return null;
            var (lines, town, region, postcode, country) = Georeference.Postal(information.Address, information.ClearanceStandard.IsUs());
            return New<IfcPostalAddress>(address =>
            {
                address.Purpose = IfcAddressTypeEnum.SITE;
                foreach (var line in lines) address.AddressLines.Add(line);
                if (town is not null) address.Town = town;
                if (region is not null) address.Region = region;
                if (postcode is not null) address.PostalCode = postcode;
                address.Country = country;
            });
        }

        /// <summary>A direction's ratio with the last bits of a sine or cosine's rounding taken off, so a right angle is written 0 and 1.</summary>
        private static double Round(double value) => Math.Abs(value) < 1e-12 ? 0 : Math.Round(value, 12);

        /// <summary>Puts a product on its storey, which is how a viewer's tree is built.</summary>
        // What each element went out as, for the programme's tasks to name what they build.
        private readonly Dictionary<Guid, IfcProduct> _products = new();

        /// <summary>A product contained in its storey - the one given, where it is placed in another's frame than its own level's.</summary>
        private void Contain(Element element, IfcProduct product, IfcBuildingStorey? placedIn = null)
        {
            _products.TryAdd(element.Id, product);
            if ((placedIn ?? StoreyOf(element)) is not { } storey) return;

            New<IfcRelContainedInSpatialStructure>(relation =>
            {
                relation.RelatingStructure = storey;
                relation.RelatedElements.Add(product);
            });
        }

        private readonly Dictionary<IfcObjectDefinition, IfcRelAggregates> _wholes = new();

        /// <summary>The parts of a whole classified by a code of their own: a curtain wall's mullions, panels and anchors.</summary>
        private readonly List<(string Code, IfcObjectDefinition Item)> _partCodes = new();

        /// <summary>The parts of a whole classified as the whole's type is: a roof's faces, a stair's or ramp's flights, landings, strings, kerbs and rails.</summary>
        private readonly List<(string Code, IfcObjectDefinition Item)> _wholeCodes = new();

        /// <summary>A part of a whole coded as its type is, where its type has a code (2026-12-09 audit: the parts had none).</summary>
        private void CodedAs(IfcObjectDefinition part, ElementType? type)
        {
            if (type is { ClassificationCode.Length: > 0 }) _wholeCodes.Add((type.ClassificationCode.Trim(), part));
        }

        /// <summary>A part made of what its whole's is made of: the project's material where one is set, else one of that name.</summary>
        private void MadeOf(IfcProduct part, IfcMaterials.Made made) => MadeOfNamed(part, made.Name, made.Id);

        /// <summary>A part made one of a whole's: one IfcRelAggregates a whole, holding all its parts (2026-12-04 audit: there was one a part).</summary>
        private void Aggregate(IfcObjectDefinition whole, IfcObjectDefinition part) => Aggregate(whole, new[] { part });

        private void Aggregate(IfcObjectDefinition whole, IEnumerable<IfcObjectDefinition> parts)
        {
            if (!_wholes.TryGetValue(whole, out var relation))
                _wholes[whole] = relation = New<IfcRelAggregates>(made => made.RelatingObject = whole);
            relation.RelatedObjects.AddRange(parts);
        }

        // ---- walls ---------------------------------------------------------------

        private void ExportWall(CoreWall wall)
        {
            var type = _document.GetWallType(wall);
            if (type is null || wall.Length <= WallJoins.JoinTolerance) return;

            var height = wall.GetHeight(_document);
            if (height <= 0) return;

            var structure = type.Structure;
            var (bodyStart, _) = wall.GetBodyCentreline(structure);
            var half = structure.TotalWidth / 2;

            if (_document.FindType<CurtainWallType>(wall.TypeId) is { } curtainType)
            {
                ExportCurtainWall(wall, curtainType, bodyStart);
                return;
            }

            // The outline the plan and the 3D view draw, mitres and all, so the exported wall
            // is the wall that was modelled rather than an idealised rectangle.
            var outline = WallJoins.GetBandOutline(_document, wall, type, half, -half);

            var ifcWall = New<IfcWall>(w =>
            {
                w.GlobalId = wall.Id.ToIfc();
                w.Name = $"{_document.FindType<StackedWallType>(wall.TypeId)?.Name ?? type.Name} {wall.Mark}".Trim();
                w.PredefinedType = IfcWallTypeEnum.SOLIDWALL;
                w.Tag = wall.Mark;
                // Relative to its storey: where the wall actually starts, whether that is the
                // base offset or the top of a floor it stands on.
                w.ObjectPlacement = PlacementFor(wall, bodyStart,
                    wall.GetBaseElevation(_document) - (_document.FindLevel(wall.LevelId)?.Elevation ?? 0));
                w.Representation = WallLean.Leans(wall, type) || WallProfile.Of(_document, wall) is not null ||
                                   WallHoles.Of(_document, wall).Count > 0 ||
                                   _document.GetWallTiers(wall).Any(t => t.Type.Sweeps.Any(s => s.Kind == SweepKind.Reveal || s.CutsWall)) ||
                                   WallSweeps.Placed(_document, wall).Any(p => p.Sweep.Kind == SweepKind.Reveal || p.Sweep.CutsWall)
                    ? Tessellated(wall, bodyStart)
                    : ExtrudeTiers(wall, bodyStart, outline, height);
            });

            // Its axis down the middle of its body, as IFC's views ask of a wall: what a receiving
            // application lays it out by, and draws in plan.
            ifcWall.Representation.Representations.Insert(0, WallAxis(wall, structure, bodyStart));

            _walls[wall.Id] = ifcWall;

            Contain(wall, ifcWall);

            // What the voids of what is fixed to it cut out of it (round 231): each an opening voiding it, in the wall's own frame -
            // right through it an opening, part way in a recess.
            var across = wall.Direction.PerpendicularLeft();
            VoidByHostCuts(wall, ifcWall, ifcWall.ObjectPlacement, meshes => Tessellated(wall, bodyStart, meshes), solid =>
            {
                var depths = solid.Positions.Select(point => (new Point2D(point.X, point.Y) - bodyStart).Dot(across)).ToList();
                return depths.Min() <= -half + 1e-3 && depths.Max() >= half - 1e-3;
            });

            // Sweeps go with their wall but are not part of its body: a skirting is its own
            // thing to a receiving application, so it is exported as one.
            if (_document.GetWallTiers(wall).Any(t => t.Type.Sweeps.Any(s => s.Kind == SweepKind.Sweep)) ||
                WallSweeps.Placed(_document, wall).Any(p => p.Sweep.Kind == SweepKind.Sweep))
            {
                var swept = ModelMeshBuilder.BuildWall(_document, wall).Where(mesh => mesh.Kind == MeshKind.Sweep).ToList();
                var sweeps = New<IfcBuildingElementProxy>(p =>
                {
                    p.GlobalId = IfcGloballyUniqueId.ConvertToBase64(SweepId(wall.Id));
                    p.Name = $"Wall sweeps {wall.Mark}".Trim();
                    p.ObjectPlacement = PlacementFor(wall, bodyStart,
                        wall.GetBaseElevation(_document) - (_document.FindLevel(wall.LevelId)?.Elevation ?? 0));
                    p.Representation = Tessellated(wall, bodyStart, swept);
                });

                Contain(wall, sweeps);

                // What they are made of, each its own way - a skirting, a cornice - how much of them there is, and the code of each: a placed
                // one's type's, one its wall's type carries by its profile and material (2026-12-09 audit: the sweeps had none of them).
                var carried = _document.GetWallTiers(wall).SelectMany(tier => tier.Type.Sweeps).Where(sweep => sweep.Kind == SweepKind.Sweep)
                    .Select(sweep => (Sweep: sweep, Code: LibraryClassification.SweepCode(sweep, _document)))
                    .Concat(WallSweeps.Placed(_document, wall).Where(placed => placed.Sweep.Kind == SweepKind.Sweep)
                        .Select(placed => (placed.Sweep, Code: _document.FindElement(placed.ElementId) is { } element
                            && _document.ElementTypes.FirstOrDefault(type => type.Id == element.TypeId) is { ClassificationCode.Length: > 0 } placedType
                                ? placedType.ClassificationCode
                                : LibraryClassification.SweepCode(placed.Sweep, _document))))
                    .ToList();
                MadeOfParts(sweeps, $"Wall sweeps {wall.Mark}".Trim(), carried.Select(each => (EnumText.Humanise(each.Sweep.Profile), new IfcMaterials.Made(each.Sweep.MaterialId, string.Empty))));
                if (swept.Any(mesh => !mesh.IsEmpty)) WriteQuantities(sweeps, BaseQuantities.Proxy(swept.Where(mesh => !mesh.IsEmpty).ToList()));
                foreach (var code in carried.Select(each => each.Code).OfType<string>().Distinct()) _partCodes.Add((code, sweeps));
            }
            AssignType(ifcWall, type, () => CreateWallType(type));
            AssignLayers(ifcWall, type.Id, structure, wall.Flipped);

            AddProperties(ifcWall, wall, "Pset_WallCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = Reference(type.TypeMark),
                ["IsExternal"] = new IfcBoolean(type.Function == WallFunction.Exterior),
                ["LoadBearing"] = new IfcBoolean(wall.StructuralUsage != StructuralUsage.NonBearing),
                ["FireRating"] = Label(type.FireRating),
                ["AcousticRating"] = type.AcousticRating > 0 ? new IfcLabel(type.AcousticRating.ToString("0.#")) : null,
                ["ThermalTransmittance"] = type.HeatTransferCoefficient > 0
                    ? new IfcThermalTransmittanceMeasure(type.HeatTransferCoefficient)
                    : null
            });

            // A wall of CLT panels: the panel, its lay-up and how many stand along it (round 240).
            if (Clts.In(_document, structure) is { } panelled)
            {
                var panel = panelled.Panel;
                WriteSet(ifcWall, "CltPanels", new Dictionary<string, IfcValue?>
                {
                    ["PanelType"] = new IfcLabel(panel.Name),
                    ["LayUp"] = new IfcLabel(panel.LayUp),
                    ["Layers"] = new IfcCountMeasure(panel.Lamellas.Count),
                    ["PanelThickness"] = new IfcPositiveLengthMeasure(panel.Thickness),
                    ["PanelWidth"] = new IfcPositiveLengthMeasure(panel.Width),
                    ["LamellaStrengthClass"] = new IfcLabel(panel.Grade),
                    ["PanelsStanding"] = new IfcCountMeasure(Clts.WallPanels(wall.Length, panel).Count)
                });
            }
        }

        /// <summary>A wall's axis: the middle of its body from end to end, in its own frame - an arc as a run of points along it.</summary>
        private IfcShapeRepresentation WallAxis(CoreWall wall, CompoundStructure structure, Point2D bodyStart)
        {
            var steps = wall.IsCurved ? 24 : 1;
            var points = ToLocal(Enumerable.Range(0, steps + 1).Select(i => wall.PointAt(structure, wall.Length * i / steps, 0)).ToList(), bodyStart, wall.Direction);

            return New<IfcShapeRepresentation>(r =>
            {
                r.ContextOfItems = _context;
                r.RepresentationIdentifier = "Axis";
                r.RepresentationType = "Curve2D";
                r.Items.Add(New<IfcPolyline>(line =>
                {
                    foreach (var point in points) line.Points.Add(Point2Dto(point));
                }));
            });
        }

        private IfcWallType CreateWallType(WallType type) => New<IfcWallType>(t =>
        {
            t.GlobalId = type.Id.ToIfc();
            t.Name = type.Name;
            t.Tag = type.TypeMark;
            t.Description = type.Description;
            t.PredefinedType = IfcWallTypeEnum.SOLIDWALL;
        });

        // ---- slabs ---------------------------------------------------------------

        private void ExportSlab(Slab slab)
        {
            if (slab.Boundary.Count < 3) return;
            if (_document.FindType<SlabType>(slab.TypeId) is not { } type) return;

            var thickness = type.Structure.TotalWidth;
            if (thickness <= 0) return;

            // A roof is an IfcRoof, whatever its shape. IFC keeps a separate entity for it
            // because a roof is not a floor: it weathers the building, it is scheduled by its
            // own covering, and a receiving application groups it with the parts it is made of.
            if (slab is Roof roof)
            {
                ExportRoof(roof, type, thickness);
                return;
            }

            // Levels carry their own height, so a slab is placed relative to its storey.
            var bottom = slab.HeightOffset - thickness;
            var profile = slab.Boundary.Select(point => new Point2D(point.X, point.Y)).ToList();

            var placement = New<IfcLocalPlacement>(p =>
            {
                p.PlacementRelTo = StoreyOf(slab)?.ObjectPlacement;
                p.RelativePlacement = Placement(Point3D(0, 0, bottom));
            });

            IfcElement product = slab is Ceiling
                // A ceiling is a finish, not a structural slab. IFC has a separate entity for
                // it, and a receiving application will schedule the two differently.
                ? New<IfcCovering>(c =>
                {
                    c.GlobalId = slab.Id.ToIfc();
                    c.Name = type.Name;
                    c.PredefinedType = IfcCoveringTypeEnum.CEILING;
                    c.ObjectPlacement = placement;
                    c.Representation = Extrude(profile, thickness);
                })
                : New<IfcSlab>(s =>
                {
                    s.GlobalId = slab.Id.ToIfc();
                    s.Name = type.Name;
                    s.PredefinedType = IfcSlabTypeEnum.FLOOR;
                    s.ObjectPlacement = placement;
                    s.Representation = Extrude(profile, thickness);
                });

            Contain(slab, product);

            // What the voids of what is fixed to it cut out of it (round 231) - a downlight's hole through a ceiling - each an opening voiding it.
            var storey = _document.FindLevel(slab.LevelId)?.Elevation ?? 0;
            var (slabTop, slabBottom) = (slab.GetTopElevation(_document), slab.GetBottomElevation(_document));
            VoidByHostCuts(slab, product, placement,
                meshes => TessellatedBody(meshes, point => new BIMDesigner.Core.Geometry.Point3D(point.X, point.Y, point.Z - storey - bottom)),
                solid => solid.Bounds is { } bounds && bounds.Min.Z <= slabBottom + 1e-3 && bounds.Max.Z >= slabTop - 1e-3);

            // A concrete slab's bars, as parts of it (round 181).
            if (slab is Floor floor)
                ExportBars(floor, product, _document.FindLevel(floor.LevelId)?.Elevation ?? 0, () => New<IfcLocalPlacement>(p =>
                {
                    p.PlacementRelTo = StoreyOf(floor)?.ObjectPlacement;
                    p.RelativePlacement = Placement(Point3D(0, 0, 0));
                }));
            AssignLayers(product, type.Id, type.Structure, flipped: false);
            AddSlabProperties(product, slab, type);

            // A floor on a profiled deck: the deck, its ribs' sizes and the way they run (round 238).
            if (Decks.In(_document, slab) is { } decked)
            {
                var (along, _) = Decks.Ways(slab);
                WriteSet(product, "Deck", new Dictionary<string, IfcValue?>
                {
                    ["DeckType"] = new IfcLabel(decked.Deck.Name),
                    ["DeckUsage"] = new IfcLabel(EnumText.Humanise(decked.Layer.DeckUsage)),
                    ["RibShape"] = new IfcLabel(decked.Deck.ReEntrant ? "Re-entrant" : "Trapezoidal"),
                    ["DeckDepth"] = new IfcPositiveLengthMeasure(decked.Deck.Depth),
                    ["RibSpacing"] = new IfcPositiveLengthMeasure(decked.Deck.Pitch),
                    ["RibWidthAtTop"] = new IfcPositiveLengthMeasure(decked.Deck.RibTop),
                    ["RibWidthAtBottom"] = new IfcPositiveLengthMeasure(decked.Deck.RibBottom),
                    ["SheetThickness"] = new IfcPositiveLengthMeasure(decked.Deck.Thickness),
                    ["SpanDirection"] = new IfcPlaneAngleMeasure(Math.Atan2(along.Y, along.X))
                });
            }

            // A floor of hollowcore units: the unit, its cores and strands, how many are laid, whether a structural topping is cast on them, and the way they span (round 239).
            if (Hollowcores.In(_document, slab) is { } laid)
            {
                var (along, _) = Decks.Ways(slab);
                var unit = laid.Unit;
                WriteSet(product, "HollowcoreUnits", new Dictionary<string, IfcValue?>
                {
                    ["UnitType"] = new IfcLabel(unit.Name),
                    ["UnitDepth"] = new IfcPositiveLengthMeasure(unit.Depth),
                    ["UnitWidth"] = new IfcPositiveLengthMeasure(unit.Width),
                    ["Cores"] = new IfcCountMeasure(unit.Cores),
                    ["CoreDiameter"] = new IfcPositiveLengthMeasure(unit.CoreDiameter),
                    ["Strands"] = new IfcCountMeasure(unit.Strands),
                    ["StrandDiameter"] = new IfcPositiveLengthMeasure(unit.StrandDiameter),
                    ["StrandAxisDistance"] = new IfcPositiveLengthMeasure(unit.StrandHeight),
                    ["ConcreteGrade"] = new IfcLabel(HollowcoreDesign.GradeOf(unit.Strength)),
                    ["UnitsLaid"] = new IfcCountMeasure(Hollowcores.Planks(slab, unit).Sum(plank => plank.Stretches.Count)),
                    ["StructuralTopping"] = new IfcBoolean(Hollowcores.ToppingOf(_document, type.Structure, laid.Index) is not null),
                    ["SpanDirection"] = new IfcPlaneAngleMeasure(Math.Atan2(along.Y, along.X))
                });
            }

            // A floor of CLT panels: the panel, its lay-up, how many are laid and the way they span (round 240).
            if (Clts.In(_document, slab) is { } panelled)
            {
                var (along, _) = Decks.Ways(slab);
                var panel = panelled.Panel;
                WriteSet(product, "CltPanels", new Dictionary<string, IfcValue?>
                {
                    ["PanelType"] = new IfcLabel(panel.Name),
                    ["LayUp"] = new IfcLabel(panel.LayUp),
                    ["Layers"] = new IfcCountMeasure(panel.Lamellas.Count),
                    ["PanelThickness"] = new IfcPositiveLengthMeasure(panel.Thickness),
                    ["PanelWidth"] = new IfcPositiveLengthMeasure(panel.Width),
                    ["LamellaStrengthClass"] = new IfcLabel(panel.Grade),
                    ["PanelsLaid"] = new IfcCountMeasure(Clts.Panels(slab, panel).Sum(plank => plank.Stretches.Count)),
                    ["SpanDirection"] = new IfcPlaneAngleMeasure(Math.Atan2(along.Y, along.X))
                });
            }

            // The holes sketched in it and the shafts through it: the whole slab with a void for
            // each, as IFC keeps a hole, so a receiving application can move it or fill it in.
            foreach (var sketched in slab.Holes)
            {
                var sketchedPlacement = New<IfcLocalPlacement>(p =>
                {
                    p.PlacementRelTo = placement;
                    p.RelativePlacement = Placement(Point3D(0, 0, -1));
                });

                var opening = New<IfcOpeningElement>(o =>
                {
                    o.Name = "Opening";
                    o.PredefinedType = IfcOpeningElementTypeEnum.OPENING;
                    o.ObjectPlacement = sketchedPlacement;
                    o.Representation = Extrude(sketched, thickness + 2);
                });

                New<IfcRelVoidsElement>(relation =>
                {
                    relation.RelatingBuildingElement = product;
                    relation.RelatedOpeningElement = opening;
                });
            }

            foreach (var shaft in Shafts.Through(_document, slab))
            {
                var voidPlacement = New<IfcLocalPlacement>(p =>
                {
                    p.PlacementRelTo = placement;
                    p.RelativePlacement = Placement(Point3D(0, 0, -1));
                });

                var hole = New<IfcOpeningElement>(o =>
                {
                    o.Name = "Shaft opening";
                    o.PredefinedType = IfcOpeningElementTypeEnum.OPENING;
                    o.ObjectPlacement = voidPlacement;
                    o.Representation = Extrude(shaft.Outline, thickness + 2);
                });

                New<IfcRelVoidsElement>(relation =>
                {
                    relation.RelatingBuildingElement = product;
                    relation.RelatedOpeningElement = hole;
                });
            }
        }

        private void AddSlabProperties(IfcElement product, Slab slab, SlabType type) =>
            AddProperties(product, slab, StandardSetFor(slab), new Dictionary<string, IfcValue?>
            {
                ["Reference"] = Reference(type.TypeMark),
                ["IsExternal"] = new IfcBoolean(slab is Roof),
                // Pset_CoveringCommon has no LoadBearing: a ceiling's is not said.
                ["LoadBearing"] = slab is Ceiling ? null : new IfcBoolean(type.Function == SlabFunction.Structural),
                ["FireRating"] = Label(type.FireRating),
                ["AcousticRating"] = type.AcousticRating > 0 ? new IfcLabel(type.AcousticRating.ToString("0.#")) : null,
                ["ThermalTransmittance"] = type.HeatTransferCoefficient > 0
                    ? new IfcThermalTransmittanceMeasure(type.HeatTransferCoefficient)
                    : null
            });

        /// <summary>
        /// A roof as IfcRoof, with the shape it came out as recorded on it.
        ///
        /// IFC lets a roof be either one entity with a shape of its own or an assembly of the
        /// parts it is built from, and this uses both: a flat roof is a single solid, while a
        /// pitched one is an IfcRoof that aggregates one IfcSlab per face. That is what the
        /// standard asks for and what it means - each face is a real piece of construction
        /// with its own plane, and only the whole thing is placed on the storey, because a
        /// part of an aggregate is not separately contained in the building.
        /// </summary>
        private void ExportRoof(Roof roof, SlabType type, double thickness)
        {
            var surface = roof.Surface(_document);
            var storey = StoreyOf(roof);

            // A roof with holes in it, or trimmed by another, is exported face by face as built,
            // even when flat: one solid from its outline would fill the holes back in.
            var cut = roof.Openings.Count > 0 || roof.DormerOpenings.Count > 0 || roof.JoinedTo is not null;
            var flat = surface.Form == RoofForm.Flat && !cut;

            // A flat roof is one solid extruded up from its underside; a pitched one is placed
            // at its storey and each of its faces carries its own frame.
            var placement = New<IfcLocalPlacement>(p =>
            {
                p.PlacementRelTo = storey?.ObjectPlacement;
                p.RelativePlacement = Placement(Point3D(0, 0, flat ? roof.HeightOffset : 0));
            });

            var product = New<IfcRoof>(r =>
            {
                r.GlobalId = roof.Id.ToIfc();
                r.Name = type.Name;
                r.PredefinedType = RoofTypeOf(roof.Form);
                r.ObjectPlacement = placement;

                // A flat roof has one plane and no parts worth naming, so it carries its own
                // body rather than aggregating a single face.
                if (flat) r.Representation = Extrude(roof.Boundary.ToList(), thickness);
            });

            if (flat)
            {
                AssignLayers(product, type.Id, type.Structure, flipped: false);
            }
            else
            {
                var storeyElevation = _document.FindLevel(roof.LevelId)?.Elevation ?? 0;
                AssignLayers(product, type.Id, type.Structure, flipped: false, whole: true);

                foreach (var facet in RoofJoin.CutFacets(_document, roof))
                {
                    var face = ExportRoofFacet(roof, type, facet, thickness, storeyElevation, storey);
                    if (face is not null) Aggregate(product, face);
                }
            }

            Contain(roof, product);
            AddSlabProperties(product, roof, type);
        }

        /// <summary>
        /// One face of a pitched roof: a slab lying in the face's own plane.
        ///
        /// The face is placed in a frame of its own - up the slope, along the eave, and square
        /// out of the surface - and its outline is measured in that frame. Extruding it square
        /// to the plane is what makes the build-up the thickness a roof is actually specified
        /// at, rather than the deeper slice a vertical extrusion would give.
        /// </summary>
        private IfcSlab? ExportRoofFacet(
            Roof roof, SlabType type, RoofFacet facet, double thickness,
            double storeyElevation, IfcBuildingStorey? storey)
        {
            if (facet.Outline.Count < 3) return null;

            var plane = facet.Plane;
            var scale = Math.Sqrt(plane.A * plane.A + plane.B * plane.B + 1);

            // Square out of the surface, pointing up out of the roof.
            var normal = (X: -plane.A / scale, Y: -plane.B / scale, Z: 1 / scale);

            // Along the eave: the level direction in the plane. A flat face has no slope to
            // run along, so it takes the X axis.
            var fall = Math.Sqrt(plane.A * plane.A + plane.B * plane.B);
            var along = fall > 1e-9
                ? (X: -plane.B / fall, Y: plane.A / fall, Z: 0.0)
                : (X: 1.0, Y: 0.0, Z: 0.0);

            // Up the slope, completing the frame: normal × along.
            var up = (
                X: normal.Y * along.Z - normal.Z * along.Y,
                Y: normal.Z * along.X - normal.X * along.Z,
                Z: normal.X * along.Y - normal.Y * along.X);

            // The face's plane is the roof's underside, so the frame starts on it and the
            // extrusion runs up out of it by the build-up.
            var first = facet.Outline[0];
            var origin = (
                X: first.X,
                Y: first.Y,
                Z: plane.HeightAt(first) - storeyElevation);

            var outline = facet.Outline
                .Select(point =>
                {
                    var dx = point.X - origin.X;
                    var dy = point.Y - origin.Y;
                    var dz = plane.HeightAt(point) - storeyElevation - origin.Z;

                    return new Point2D(
                        dx * along.X + dy * along.Y + dz * along.Z,
                        dx * up.X + dy * up.Y + dz * up.Z);
                })
                .ToList();

            var face = New<IfcSlab>(s =>
            {
                s.Name = type.Name;
                s.PredefinedType = IfcSlabTypeEnum.ROOF;
                s.ObjectPlacement = New<IfcLocalPlacement>(p =>
                {
                    p.PlacementRelTo = storey?.ObjectPlacement;
                    p.RelativePlacement = New<IfcAxis2Placement3D>(axis =>
                    {
                        axis.Location = Point3D(origin.X, origin.Y, origin.Z);
                        axis.Axis = Direction(normal.X, normal.Y, normal.Z);
                        axis.RefDirection = Direction(along.X, along.Y, along.Z);
                    });
                });
                s.Representation = Extrude(outline, thickness);
            });

            AssignLayers(face, type.Id, type.Structure, flipped: false);

            // Its quantities measured in its own plane, and its roof's code (2026-12-09 audit: the faces had neither).
            WriteQuantities(face, BaseQuantities.RoofFace(_document, type, outline));
            CodedAs(face, type);
            return face;
        }

        private static IfcRoofTypeEnum RoofTypeOf(RoofForm form) => form switch
        {
            RoofForm.Flat => IfcRoofTypeEnum.FLAT_ROOF,
            RoofForm.Shed => IfcRoofTypeEnum.SHED_ROOF,
            RoofForm.Gable => IfcRoofTypeEnum.GABLE_ROOF,
            RoofForm.Hip => IfcRoofTypeEnum.HIP_ROOF,
            RoofForm.Gambrel => IfcRoofTypeEnum.GAMBREL_ROOF,
            RoofForm.Barrel => IfcRoofTypeEnum.BARREL_ROOF,
            RoofForm.Conical => IfcRoofTypeEnum.FREEFORM,
            _ => IfcRoofTypeEnum.FREEFORM
        };

        /// <summary>
        /// Each void of what is fixed to a wall, floor or ceiling cutting it, as IFC keeps a hole: an opening element of the void's own
        /// solid, voiding the host - an opening where it goes right through, a recess where it goes part way (round 231).
        /// </summary>
        private void VoidByHostCuts(Element host, IfcElement product, IfcObjectPlacement placement,
            Func<IReadOnlyList<Mesh3D>, IfcProductDefinitionShape> shape, Func<BIMDesigner.Core.Geometry.TriangleSolid, bool> through)
        {
            foreach (var cut in HostCuts.Of(_document, host.Id))
            {
                var mesh = new Mesh3D(host.Id, host.LevelId, MeshKind.Wall, new ColourRgb(0x80, 0x80, 0x80), "Void");
                var points = cut.Solid.Positions;
                for (var t = 0; t + 2 < cut.Solid.Triangles.Count; t += 3)
                    mesh.AddTriangle(points[cut.Solid.Triangles[t]], points[cut.Solid.Triangles[t + 1]], points[cut.Solid.Triangles[t + 2]]);
                if (mesh.IsEmpty) continue;

                var name = _document.FindType<ComponentType>(cut.Component.TypeId)?.Name ?? "Component";
                var opening = New<IfcOpeningElement>(o =>
                {
                    o.Name = $"{name} void";
                    o.PredefinedType = through(cut.Solid) ? IfcOpeningElementTypeEnum.OPENING : IfcOpeningElementTypeEnum.RECESS;
                    o.ObjectPlacement = New<IfcLocalPlacement>(p =>
                    {
                        p.PlacementRelTo = placement;
                        p.RelativePlacement = Placement(Point3D(0, 0, 0));
                    });
                    o.Representation = shape(new[] { mesh });
                });

                New<IfcRelVoidsElement>(relation =>
                {
                    relation.RelatingBuildingElement = product;
                    relation.RelatedOpeningElement = opening;
                });
            }
        }

        // ---- doors and windows ---------------------------------------------------

        /// <summary>
        /// An opening is exported as a real hole: an <c>IfcOpeningElement</c> that voids the
        /// wall, with the door or window filling it.
        ///
        /// Our own 3D view cuts the hole out of the wall mesh directly, but IFC wants the
        /// whole wall plus the void, because that is what lets the receiving application move
        /// the door, schedule the reveal, or take the door out and leave the hole.
        /// </summary>
        private void ExportOpening(Opening opening)
        {
            if (_document.Find<Wall>(opening.HostWallId) is not { } wall) return;
            if (!_walls.TryGetValue(wall.Id, out var ifcWall)) return;
            if (_document.FindType<OpeningType>(opening.TypeId) is not { } type) return;
            if (_document.GetWallType(wall) is not { } wallType) return;

            var (from, to) = opening.GetSpan(type);
            var thickness = wallType.Width;
            var (bodyStart, _) = wall.GetBodyCentreline(wallType.Structure);

            // A box through the wall, in the wall's own coordinates: along it, across well beyond
            // both faces, from sill to head. Taken from the wall's frame, so in a curved wall it
            // spans the arc of the opening.
            var structure = wallType.Structure;
            var profile = ToLocal(new[]
            {
                wall.PointAt(structure, from, -thickness),
                wall.PointAt(structure, to, -thickness),
                wall.PointAt(structure, to, thickness),
                wall.PointAt(structure, from, thickness)
            }, bodyStart, wall.Direction);

            // The door or window itself sits square across its opening: on the chord between
            // its jambs, which on a straight wall is the wall itself.
            var jambFrom = wall.PointAt(structure, from, 0);
            var jambTo = wall.PointAt(structure, to, 0);
            var chord = (jambTo - jambFrom).NormalisedOrDefault(wall.Direction);
            var inward = chord.PerpendicularLeft();
            var panelOrigin = ToLocal(new[] { jambFrom - inward * (type.Thickness / 2) }, bodyStart, wall.Direction)[0];
            var panelDirection = ToLocal(new[] { bodyStart + chord }, bodyStart, wall.Direction)[0];

            // Where it actually is: brought inside a wall lower than it, as a dormer's gable is.
            var (placedSill, placedHeight) = opening.Placed(_document, type, wall);
            var sill = wall.BaseOffset + placedSill;

            var voidPlacement = New<IfcLocalPlacement>(p =>
            {
                p.PlacementRelTo = ifcWall.ObjectPlacement;
                p.RelativePlacement = Placement(Point3D(0, 0, placedSill));
            });

            var hole = New<IfcOpeningElement>(o =>
            {
                o.Name = $"{type.Name} opening";
                o.PredefinedType = IfcOpeningElementTypeEnum.OPENING;
                o.ObjectPlacement = voidPlacement;
                o.Representation = Extrude(profile, placedHeight);
            });

            New<IfcRelVoidsElement>(relation =>
            {
                relation.RelatingBuildingElement = ifcWall;
                relation.RelatedOpeningElement = hole;
            });
            WriteQuantities(hole, BaseQuantities.Void(_document, opening));

            var placement = New<IfcLocalPlacement>(p =>
            {
                p.PlacementRelTo = ifcWall.ObjectPlacement;
                p.RelativePlacement = New<IfcAxis2Placement3D>(axis =>
                {
                    axis.Location = Point3D(panelOrigin.X, panelOrigin.Y, placedSill);
                    axis.Axis = Direction(0, 0, 1);
                    axis.RefDirection = Direction(panelDirection.X, panelDirection.Y, 0);
                });
            });

            var width = opening.WidthOf(type);
            var height = placedHeight;

            var panel = new List<Point2D>
            {
                new(0, 0),
                new(width, 0),
                new(width, type.Thickness),
                new(0, type.Thickness)
            };

            IfcElement product = opening is CoreWindow
                ? New<IfcWindow>(w =>
                {
                    w.GlobalId = opening.Id.ToIfc();
                    w.Name = type.Name;
                    w.Tag = opening.Mark;
                    w.OverallWidth = width;
                    w.OverallHeight = height;
                    w.ObjectPlacement = placement;
                    w.Representation = Extrude(panel, height);

                    // How it is divided into lights: across by mullions, up by a transom.
                    if (type is WindowType divided)
                    {
                        var (across, up) = (WindowLights.Divided(divided) ? Math.Max(1, divided.Lights) : 1, WindowLights.TransomAt(divided) is null ? 1 : 2);
                        w.PartitioningType = (across, up) switch
                        {
                            (1, 1) => IfcWindowTypePartitioningEnum.SINGLE_PANEL,
                            (2, 1) => IfcWindowTypePartitioningEnum.DOUBLE_PANEL_VERTICAL,
                            (1, 2) => IfcWindowTypePartitioningEnum.DOUBLE_PANEL_HORIZONTAL,
                            (3, 1) => IfcWindowTypePartitioningEnum.TRIPLE_PANEL_VERTICAL,
                            _ => IfcWindowTypePartitioningEnum.USERDEFINED
                        };
                        if (w.PartitioningType == IfcWindowTypePartitioningEnum.USERDEFINED)
                            w.UserDefinedPartitioningType = $"{across} lights across{(up > 1 ? ", fanlights over a transom" : string.Empty)}";
                    }
                })
                : New<IfcDoor>(d =>
                {
                    d.GlobalId = opening.Id.ToIfc();
                    d.Name = type.Name;
                    d.Tag = opening.Mark;
                    d.OverallWidth = width;
                    d.OverallHeight = height;
                    d.ObjectPlacement = placement;
                    d.Representation = Extrude(panel, height);
                });

            New<IfcRelFillsElement>(relation =>
            {
                relation.RelatingOpeningElement = hole;
                relation.RelatedBuildingElement = product;
            });

            Contain(opening, product);

            // Its frame's material, as it is ordered: the door's own, else its type's.
            MadeOfNamed(product, opening is Door doorOf ? doorOf.FrameMaterialOr(type as DoorType) : type.FrameMaterial);

            AddProperties(product, opening,
                opening is CoreWindow ? "Pset_WindowCommon" : "Pset_DoorCommon",
                new Dictionary<string, IfcValue?>
                {
                    ["Reference"] = Reference(type.TypeMark),
                    ["IsExternal"] = new IfcBoolean(wallType.Function == WallFunction.Exterior),
                    ["FireRating"] = Label(type.FireRating),
                    ["AcousticRating"] = type.AcousticRating > 0 ? new IfcLabel(type.AcousticRating.ToString("0.#")) : null,
                    ["ThermalTransmittance"] = type.HeatTransferCoefficient > 0
                        ? new IfcThermalTransmittanceMeasure(type.HeatTransferCoefficient)
                        : null,
                    ["HasDrive"] = type is DoorType { Automatic: true } ? new IfcBoolean(true) : null,
                    ["SelfClosing"] = type is DoorType doorType ? new IfcBoolean(doorType.SelfClosing) : null
                });
        }

        // ---- rooms ---------------------------------------------------------------

        /// <summary>
        /// A room becomes an <c>IfcSpace</c>, part of the storey's decomposition rather than
        /// something contained in it - a space is a division of the storey, not an object
        /// standing on it.
        ///
        /// An unenclosed room is skipped rather than exported flat: a space with no boundary
        /// would arrive as a zero-area room in someone else's schedule.
        /// </summary>
        private void ExportRoom(Room room)
        {
            var boundary = room.GetBoundary(_document);
            if (!boundary.IsEnclosed || boundary.Polygon.Count < 3) return;

            if (StoreyOf(room) is not { } storey) return;

            var height = room.UpperLimitOffset - room.BaseOffset;
            if (height <= 0) height = Levels.DefaultStoreyHeight;

            var space = _spaces[room.Id] = New<IfcSpace>(s =>
            {
                s.GlobalId = room.Id.ToIfc();
                s.Name = room.Number;
                s.LongName = room.Name;
                s.CompositionType = IfcElementCompositionEnum.ELEMENT;
                s.PredefinedType = IfcSpaceTypeEnum.SPACE;

                s.ObjectPlacement = New<IfcLocalPlacement>(p =>
                {
                    p.PlacementRelTo = storey.ObjectPlacement;
                    p.RelativePlacement = Placement(Point3D(0, 0, room.BaseOffset));
                });

                s.Representation = Extrude(boundary.Polygon.ToList(), height);
            });

            Aggregate(storey, space);

            AddProperties(space, room, "Pset_SpaceCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = Reference(room.Number),
                ["IsExternal"] = new IfcBoolean(false),
                ["GrossPlannedArea"] = new IfcAreaMeasure(boundary.Area / 1e6)
            });

            // Its heating: the temperature it is designed to and what it loses at the design conditions.
            _heatLoss ??= new Lazy<Core.Mep.BuildingHeatLoss?>(() => Core.Mep.HeatLoss.Of(_document));
            if (_heatLoss.Value?.Of(room) is { Heated: true } loss)
                WriteSet(space, "Pset_SpaceThermalDesign", new Dictionary<string, IfcValue?>
                {
                    ["TotalHeatLoss"] = new IfcPowerMeasure(Math.Round(loss.Total, 1)),
                    ["HeatingDryBulb"] = new IfcThermodynamicTemperatureMeasure(loss.Temperature!.Value)
                });
        }

        /// <summary>The building's heat loss, worked out once for every room's space.</summary>
        private Lazy<Core.Mep.BuildingHeatLoss?>? _heatLoss;

        /// <summary>The space each room went out as.</summary>
        private readonly Dictionary<Guid, IfcSpace> _spaces = new();

        /// <summary>
        /// Each dwelling named in the rooms - a flat of a block, a house of a terrace - an <c>IfcZone</c> of its rooms' spaces,
        /// its ObjectType "Dwelling", as a zone groups spaces by what they are for.
        /// </summary>
        private void ExportDwellings()
        {
            foreach (var (name, rooms) in Dwellings.Named(_document))
            {
                var spaces = rooms.Select(room => _spaces.GetValueOrDefault(room.Id)).OfType<IfcSpace>().ToList();
                if (spaces.Count == 0) continue;
                var zone = New<IfcZone>(z =>
                {
                    z.GlobalId = PartId(rooms[0].Id, 0xD3, 0x11).ToIfc();
                    z.Name = name;
                    z.ObjectType = "Dwelling";
                });
                New<IfcRelAssignsToGroup>(relation =>
                {
                    relation.RelatingGroup = zone;
                    relation.RelatedObjects.AddRange(spaces);
                });
            }
        }

        // ---- materials, types and properties -------------------------------------

        private IfcMaterial CreateMaterial(CoreMaterial material) => New<IfcMaterial>(m =>
        {
            m.Name = material.Name;
            m.Category = material.ClassificationCode;
        });

        /// <summary>
        /// Writes a compound structure as an <c>IfcMaterialLayerSet</c>: the layers, in order,
        /// with their thicknesses and materials.
        ///
        /// This is the part most exporters lose. A layered wall flattened into one solid
        /// arrives as an anonymous lump of "wall", and every takeoff, U-value and fire rating
        /// downstream has to be entered again by hand. Our compound structure maps onto IFC's
        /// layer set almost exactly, so it survives the trip.
        /// </summary>
        private void AssignLayers(IfcElement element, Guid typeId, CompoundStructure structure, bool flipped, bool whole = false)
        {
            if (structure.Layers.Count == 0) return;

            if (!_layerSets.TryGetValue(typeId, out var layerSet))
            {
                layerSet = New<IfcMaterialLayerSet>(set =>
                {
                    for (var i = 0; i < structure.Layers.Count; i++)
                    {
                        var layer = structure.Layers[i];
                        var category = LayerCategory(layer.Function, i, structure);

                        set.MaterialLayers.Add(New<IfcMaterialLayer>(l =>
                        {
                            l.Material = _materials.GetValueOrDefault(layer.MaterialId);
                            l.LayerThickness = layer.Thickness;
                            l.Name = LayerFunctions.Label(layer);
                            if (Decks.Of(_document, layer) is { } deck) l.Description = $"{deck.Name}, {(layer.DeckUsage == DeckUsage.BoundLayerAbove ? "its ribs filled by the layer over it" : "standing alone")}";
                            if (Hollowcores.Of(_document, layer) is { } unit) l.Description = $"{unit.Name} precast prestressed hollowcore units, {unit.Cores} cores of {unit.CoreDiameter:0} mm";
                            if (Clts.Of(_document, layer) is { } panel) l.Description = $"{panel.Name}, cross laminated timber of {panel.Grade} lamellas, {panel.LayUp} mm";
                            if (category is not null) l.Category = category;
                        }));
                    }
                });

                _layerSets[typeId] = layerSet;
            }

            // A whole made of parts - a pitched roof of its faces - is made of the build-up itself: it has no body for a usage to be along
            // (2026-12-09 audit: a pitched roof went out made of nothing, only its faces of their layers).
            if (whole)
            {
                New<IfcRelAssociatesMaterial>(relation =>
                {
                    relation.RelatingMaterial = layerSet;
                    relation.RelatedObjects.Add(element);
                });
                return;
            }

            // The usage says which side of the element's own axis the layers start from, which
            // is what lets a receiving application put the brick on the right face.
            var usage = New<IfcMaterialLayerSetUsage>(u =>
            {
                u.ForLayerSet = layerSet;
                u.LayerSetDirection = IfcLayerSetDirectionEnum.AXIS2;
                u.DirectionSense = flipped ? IfcDirectionSenseEnum.NEGATIVE : IfcDirectionSenseEnum.POSITIVE;

                // Measured the positive way to where the layers start; they run on from there the way they are sensed - centred on the axis either way.
                u.OffsetFromReferenceLine = (flipped ? 1 : -1) * structure.TotalWidth / 2;
            });

            New<IfcRelAssociatesMaterial>(relation =>
            {
                relation.RelatingMaterial = usage;
                relation.RelatedObjects.Add(element);
            });
        }

        private void AssignType(IfcObject element, ElementType type, Func<IfcTypeProduct> create)
        {
            if (!_types.TryGetValue(type.Id, out var ifcType))
            {
                ifcType = create();
                _types[type.Id] = ifcType;
            }

            // One relation to a type, holding everything of it: IFC4 lets a type be the relating type of one IfcRelDefinesByType at most.
            if (_typings.TryGetValue(type.Id, out var typing)) typing.RelatedObjects.Add(element);
            else _typings[type.Id] = New<IfcRelDefinesByType>(relation =>
            {
                relation.RelatingType = ifcType;
                relation.RelatedObjects.Add(element);
            });
        }

        private readonly Dictionary<Guid, IfcRelDefinesByType> _typings = new();

        /// <summary>Whether a property's value holds anything: not none, nor a label, text, identifier or date of nothing.</summary>
        internal static bool Holds(IfcValue? value) =>
            value is not null && (value is not IExpressValueType typed || typed.Value is not null && typed.Value is not string { Length: 0 });

        /// <summary>
        /// Writes the standard property set for this kind of element, and alongside it every
        /// instance parameter the element reports.
        ///
        /// The second half comes free: our parameters already know their own name, type and
        /// value, so they map onto IFC properties without a translation table. It is the same
        /// framework that draws the property panel and fills the schedules.
        /// </summary>
        private void AddProperties(
            IfcObject product, Element element, string standardSet, Dictionary<string, IfcValue?> standard)
        {
            WriteSet(product, standardSet, standard);

            var parameters = new Dictionary<string, IfcValue?>();

            foreach (var parameter in element.GetInstanceParameters(_document))
                parameters[parameter.Name] = Measure(parameter);

            WriteSet(product, "BIMDesigner_Parameters", parameters);
        }

        private void WriteSet(IfcObject product, string name, Dictionary<string, IfcValue?> values)
        {
            var properties = values
                .Where(entry => Holds(entry.Value))
                .Select(entry => New<IfcPropertySingleValue>(property =>
                {
                    property.Name = entry.Key;
                    property.NominalValue = entry.Value;
                }))
                .ToList();

            if (properties.Count == 0) return;

            var set = New<IfcPropertySet>(s =>
            {
                s.Name = name;
                foreach (var property in properties) s.HasProperties.Add(property);
            });

            New<IfcRelDefinesByProperties>(relation =>
            {
                relation.RelatingPropertyDefinition = set;
                relation.RelatedObjects.Add(product);
            });
        }

        /// <summary>
        /// A parameter as the IFC measure it actually is.
        ///
        /// The parameter already declares what kind of quantity it holds, so a length goes out
        /// as <c>IfcLengthMeasure</c> and a U-value as <c>IfcThermalTransmittanceMeasure</c>.
        /// Writing every number as a bare <c>IfcReal</c> - which is what this did at first -
        /// hands the receiving application a number with no idea what it measures: it cannot
        /// convert the units, schedule it as a length, or check it against anything.
        /// </summary>
        /// <summary>
        /// The IFC 4 category of a layer: load bearing, insulation, or a finish on the outer or
        /// inner side of the core. Receiving applications use it to tell the structure from
        /// what is fixed to it. Substrates and membranes have no standard category.
        /// </summary>
        private static string? LayerCategory(LayerFunction function, int index, CompoundStructure structure) =>
            function switch
            {
                LayerFunction.Structure => "LoadBearing",
                LayerFunction.ThermalAir => "Insulation",
                LayerFunction.Finish1 or LayerFunction.Finish2 =>
                    structure.CoreStartIndex >= 0 && index > structure.CoreEndIndex ? "InnerFinish" : "OuterFinish",
                _ => null
            };

        private static IfcValue? Measure(ParameterValue parameter)
        {
            var value = parameter.Value;

            return value switch
            {
                null => null,
                string text => string.IsNullOrWhiteSpace(text) ? null : new IfcText(text),
                bool flag => new IfcBoolean(flag),
                int number => new IfcInteger(number),
                decimal money => new IfcMonetaryMeasure((double)money),

                double number => parameter.DataType switch
                {
                    ParameterDataType.Length => new IfcLengthMeasure(number),
                    // mm² and mm³ as the model keeps them, in the file's m² and m³ (2026-12-04 audit: a 20 m² room went out as 20,000,000).
                    ParameterDataType.Area => new IfcAreaMeasure(number / 1e6),
                    ParameterDataType.Volume => new IfcVolumeMeasure(number / 1e9),
                    // Degrees as the model keeps them, in the file's radians (round 187: written as degrees until then).
                    ParameterDataType.Angle => new IfcPlaneAngleMeasure(number * Math.PI / 180),
                    _ => new IfcReal(number)
                },

                _ => new IfcText(value.ToString() ?? string.Empty)
            };
        }

        /// <summary>
        /// The standard property set for a horizontal element. Each kind has its own, and a
        /// ceiling's properties belong to a covering rather than to a slab.
        /// </summary>
        private static string StandardSetFor(Slab slab) => slab switch
        {
            Roof => "Pset_RoofCommon",
            Ceiling => "Pset_CoveringCommon",
            _ => "Pset_SlabCommon"
        };

        /// <summary>A label, or nothing at all when there is no value to write.</summary>
        private static IfcLabel? Label(string? text) =>
            string.IsNullOrWhiteSpace(text) ? null : new IfcLabel(text);

        private static IfcIdentifier? Reference(string? text) =>
            string.IsNullOrWhiteSpace(text) ? null : new IfcIdentifier(text);

        // ---- geometry ------------------------------------------------------------

        /// <summary>
        /// A stable id for a wall's sweeps, made from the wall's: the same wall exports its sweeps
        /// under the same id every time, as it does itself.
        /// </summary>
        private static Guid SweepId(Guid wallId) => PartId(wallId, 0x5A, 0xA5);

        /// <summary>A stable id for one part of a wall, made from the wall's and a salt for the part.</summary>
        private static Guid PartId(Guid wallId, byte salt, byte pepper)
        {
            var bytes = wallId.ToByteArray();
            bytes[15] ^= salt;
            bytes[14] ^= pepper;
            return new Guid(bytes);
        }

        /// <summary>
        /// A curtain wall as IFC has it: an <c>IfcCurtainWall</c> made up of its panels, as one
        /// <c>IfcPlate</c>, and each mullion and transom as an <c>IfcMember</c> of its own - named
        /// for its mullion type, a corner one with the wall that builds it - and each anchor as an
        /// <c>IfcDiscreteAccessory</c> bracket, each with its real shape.
        /// </summary>
        private void ExportCurtainWall(CoreWall wall, CurtainWallType type, Point2D bodyStart)
        {
            var elevation = wall.GetBaseElevation(_document) - (_document.FindLevel(wall.LevelId)?.Elevation ?? 0);

            var curtain = New<IfcCurtainWall>(c =>
            {
                c.GlobalId = wall.Id.ToIfc();
                c.Name = $"{type.Name} {wall.Mark}".Trim();
                c.Tag = wall.Mark;
                c.PredefinedType = IfcCurtainWallTypeEnum.NOTDEFINED;
                c.ObjectPlacement = PlacementFor(wall, bodyStart, elevation);
            });
            Contain(wall, curtain);

            var built = ModelMeshBuilder.BuildWall(_document, wall);
            var panels = New<IfcPlate>(p =>
            {
                p.GlobalId = IfcGloballyUniqueId.ConvertToBase64(PartId(wall.Id, 0x3C, 0xC3));
                p.Name = $"Panels {wall.Mark}".Trim();
                p.PredefinedType = IfcPlateTypeEnum.CURTAIN_PANEL;
                p.ObjectPlacement = PlacementFor(wall, bodyStart, elevation);
                p.Representation = Tessellated(wall, bodyStart, built.Where(mesh => mesh.Kind is MeshKind.Glazing or MeshKind.Wall or MeshKind.DoorLeaf));
            });
            var parts = new List<IfcObjectDefinition> { panels };
            _partCodes.Add((LibraryClassification.CurtainPanels, panels));

            // The panels measured - their glass and their solid infill - and what they are made of: the glass, and the infill's own material
            // where it has one (2026-12-09 audit: they had neither).
            var glazed = built.Any(mesh => mesh.Kind == MeshKind.Glazing);
            var infill = built.Any(mesh => mesh.Kind == MeshKind.Wall) && _document.FindMaterial(type.SolidMaterialId) is not null;
            var panes = built.Where(mesh => mesh.Kind is MeshKind.Glazing or MeshKind.Wall && !mesh.IsEmpty).ToList();
            if (panes.Count > 0) WriteQuantities(panels, BaseQuantities.Panels(wall, type.PanelThickness, panes));
            var filling = new List<(string Part, IfcMaterials.Made Made)>();
            if (glazed) filling.Add(("Glazing", IfcMaterials.Glazing(type)));
            if (infill) filling.Add(("Infill", new IfcMaterials.Made(type.SolidMaterialId, string.Empty)));
            MadeOfParts(panels, $"{type.Name} panels", filling);
            var framing = new List<(string Part, IfcMaterials.Made Made)>();

            // Each mullion and transom of whatever type frames it, a corner one it builds among them;
            // each anchor holding an upright to a floor.
            if (ModelMeshBuilder.CurtainWallParts(_document, wall) is { } pieces)
            {
                var index = 0;
                foreach (var (mullion, made, mesh) in pieces.Mullions)
                {
                    var number = index++;
                    if (mesh.IsEmpty) continue;
                    var length = mullion.IsVertical ? mullion.Top - mullion.Bottom : mullion.To - mullion.From;
                    IfcMember member = null!;
                    parts.Add(member = New<IfcMember>(m =>
                    {
                        m.GlobalId = IfcGloballyUniqueId.ConvertToBase64(Derived(wall.Id, "mullion", number));
                        m.Name = made.Name;
                        m.Description = mullion.IsVertical
                            ? $"{(mullion.IsBorder ? "Border mullion" : "Mullion")} {(mullion.From + mullion.To) / 2:0} along"
                            : $"{(mullion.IsBorder ? "Border transom" : "Transom")} {(mullion.Bottom + mullion.Top) / 2:0} up";
                        m.Tag = wall.Mark;
                        m.PredefinedType = IfcMemberTypeEnum.MULLION;
                        m.ObjectPlacement = PlacementFor(wall, bodyStart, elevation);
                        m.Representation = Tessellated(wall, bodyStart, new[] { mesh });
                    }));
                    WriteQuantities(member, BaseQuantities.Member(length, new[] { mesh }));
                    MadeOf(member, IfcMaterials.Mullion(made));
                    framing.Add(("Framing", IfcMaterials.Mullion(made)));
                    // Its type's code - a curtain wall's own mullions being of a type of its making, the library's code for one of its kind.
                    _partCodes.Add((made.ClassificationCode.Length > 0 ? made.ClassificationCode : LibraryClassification.CodeFor(made, _document) ?? string.Empty, member));
                }

                index = 0;
                var anchors = IfcMaterials.Anchors(_document, type);
                foreach (var (anchor, mesh) in pieces.Anchors)
                {
                    var number = index++;
                    IfcDiscreteAccessory bracket = null!;
                    parts.Add(bracket = New<IfcDiscreteAccessory>(a =>
                    {
                        _partCodes.Add((LibraryClassification.CurtainAnchor, a));
                        a.GlobalId = IfcGloballyUniqueId.ConvertToBase64(Derived(wall.Id, "anchor", number));
                        a.Name = "Mullion anchor";
                        a.Description = $"{anchor.Wind:0.00} kN of wind{(anchor.CarriesWeight ? $", {anchor.Dead:0.00} kN of weight" : ", slotted")}";
                        a.Tag = wall.Mark;
                        a.PredefinedType = IfcDiscreteAccessoryTypeEnum.BRACKET;
                        a.ObjectPlacement = PlacementFor(wall, bodyStart, elevation);
                        a.Representation = Tessellated(wall, bodyStart, new[] { mesh });
                    }));
                    MadeOf(bracket, anchors);
                }
            }

            // One whole of all its parts, as IFC decomposes an object once - and the whole made of its framing, its glazing and its infill.
            Aggregate(curtain, parts);
            MadeOfParts(curtain, type.Name, framing.Concat(filling));

            AddProperties(curtain, wall, "Pset_CurtainWallCommon", new Dictionary<string, IfcValue?>
            {
                ["IsExternal"] = new IfcBoolean(type.Function == WallFunction.Exterior),
                ["Reference"] = new IfcIdentifier(type.Name),
                ["FireRating"] = type is { FireRating.Length: > 0 } ? new IfcLabel(type.FireRating) : null
            });
        }

        /// <summary>A roof window as an IfcWindow of the skylight kind, its frame and pane as one body.</summary>
        private void ExportRoofWindow(RoofWindow window)
        {
            var meshes = RoofWindows.Meshes(_document, window);
            if (meshes.Count == 0) return;

            var type = _document.FindType<RoofWindowType>(window.TypeId) is { } found ? window.Built(found) : null;
            var storey = StoreyOf(window);
            var storeyElevation = _document.FindLevel(window.LevelId)?.Elevation ?? 0;

            var product = New<IfcWindow>(w =>
            {
                w.GlobalId = window.Id.ToIfc();
                w.Name = type?.Name ?? "Roof Window";
                w.ObjectType = "Roof Window";
                w.Tag = window.Mark;
                w.PredefinedType = IfcWindowTypeEnum.SKYLIGHT;
                if (type is not null)
                {
                    w.OverallWidth = type.Width;
                    w.OverallHeight = type.Height;
                }

                w.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = storey?.ObjectPlacement;
                    placement.RelativePlacement = Placement(Point3D(0, 0, 0));
                });

                var representation = New<IfcShapeRepresentation>(r =>
                {
                    r.ContextOfItems = _context;
                    r.RepresentationIdentifier = "Body";
                    r.RepresentationType = "Tessellation";

                    foreach (var mesh in meshes)
                    {
                        var points = New<IfcCartesianPointList3D>(list =>
                        {
                            foreach (var point in mesh.Positions)
                                list.CoordList.GetAt(list.CoordList.Count).AddRange(new IfcLengthMeasure[] { point.X, point.Y, point.Z - storeyElevation });
                        });

                        r.Items.Add(New<IfcTriangulatedFaceSet>(faces =>
                        {
                            faces.Coordinates = points;
                            faces.Closed = mesh.IsClosed();
                            for (var i = 0; i + 2 < mesh.Indices.Count; i += 3)
                                faces.CoordIndex.GetAt(faces.CoordIndex.Count).AddRange(new IfcPositiveInteger[]
                                {
                                    mesh.Indices[i] + 1, mesh.Indices[i + 1] + 1, mesh.Indices[i + 2] + 1
                                });
                        }));
                    }
                });

                w.Representation = New<IfcProductDefinitionShape>(shape => shape.Representations.Add(representation));
            });

            Contain(window, product);
        }

        /// <summary>
        /// A fascia or gutter: its own element to a receiving application, placed on the storey of
        /// the roof it runs along, its body the triangles the 3D view draws.
        /// </summary>
        private void ExportRoofEdgeSweep(RoofEdgeSweep sweep)
        {
            var mesh = RoofEdgeSweeps.Mesh(_document, sweep, sweep.LevelId);
            if (mesh.IsEmpty) return;

            var kind = sweep switch { Gutter => "Gutter", Soffit => "Soffit", Eave => "Eave", _ => "Fascia" };
            var proxy = ExportMeshProxy(sweep, mesh, _document.ElementTypes.FirstOrDefault(type => type.Id == sweep.TypeId)?.Name ?? kind, kind);

            // A soffit's board, and the air it lets into the roof - what eaves ventilation is checked by.
            if (sweep is Soffit && _document.FindType<SoffitType>(sweep.TypeId) is { } soffit)
                WriteSet(proxy, "Soffit", new Dictionary<string, IfcValue?>
                {
                    ["Board"] = new IfcLabel(EnumText.Humanise(soffit.Board)),
                    ["FreeAirAreaPerMetre"] = new IfcReal(soffit.FreeAirArea),
                    ["FreeAirArea"] = new IfcAreaMeasure(soffit.FreeAirArea * sweep.Length(_document) / 1000 / 1e6)
                });

            // An eave's kind, its rafters, the air through it and its fire protection.
            if (sweep is Eave eave && _document.FindType<EaveType>(sweep.TypeId) is { } type)
                WriteSet(proxy, "Eave", new Dictionary<string, IfcValue?>
                {
                    ["Kind"] = new IfcLabel(EnumText.Humanise(type.Kind)),
                    ["RafterTails"] = new IfcInteger(Eaves.RafterCount(_document, eave)),
                    ["RafterSpacing"] = new IfcPositiveLengthMeasure(type.RafterSpacing),
                    ["FreeAirAreaPerMetre"] = new IfcReal(Eaves.Air(_document, eave)),
                    ["UndersideFireProtection"] = new IfcLabel(EnumText.Humanise(type.Underside)),
                    ["FireStoppedAtPartyWalls"] = new IfcBoolean(eave.FireStopped),
                    ["FireblockedAtWall"] = new IfcBoolean(eave.FireBlocked)
                });
        }

        /// <summary>A cavity barrier: a proxy, its body the sheet from the ceiling up to what is over it, with what it is made of and whether it is tested (round 127).</summary>
        private void ExportCavityBarrier(CavityBarrier barrier)
        {
            if (Cavities.Mesh(_document, barrier) is not { } mesh) return;
            var proxy = ExportMeshProxy(barrier, mesh, $"Cavity Barrier - {barrier.Construction}", "Cavity barrier");
            WriteSet(proxy, "Cavity barrier", new Dictionary<string, IfcValue?>
            {
                ["Construction"] = new IfcLabel(barrier.Construction),
                ["Tested E 30 / I 15"] = new IfcBoolean(barrier.Tested),
                ["Length"] = new IfcLengthMeasure(barrier.Length)
            });
        }

        /// <summary>A downpipe: its own element to a receiving application, its body the triangles the 3D view draws.</summary>
        private void ExportDownpipe(Downpipe pipe)
        {
            if (Downpipes.Mesh(_document, pipe) is not { } mesh) return;

            var gutter = _document.Find<Gutter>(pipe.GutterId);
            var type = gutter is null ? null : _document.FindType<GutterType>(gutter.TypeId);
            var proxy = ExportMeshProxy(pipe, mesh, type is null ? "Downpipe" : $"Downpipe {Downpipes.Size(type)}", "Downpipe");

            if (type is not null && Downpipes.Path(_document, pipe) is { } path)
                WriteSet(proxy, "Downpipe", new Dictionary<string, IfcValue?>
                {
                    ["Shape"] = new IfcLabel(EnumText.Humanise(type.DownpipeShape)),
                    ["Size"] = new IfcLabel(Downpipes.Size(type)),
                    ["Length"] = new IfcLengthMeasure(path.Length)
                });
        }

        /// <summary>
        /// What a drawn stair is in IFC, by its turns: none, a straight run; a landing straight on,
        /// two straight runs; one, two or three right angles one way, a quarter, half or
        /// three-quarter turn - winding, on winders; two opposite ways, two quarter turns.
        /// </summary>
        private static IfcStairTypeEnum DrawnStairType(Stair stair)
        {
            var turns = stair.PathTurns.Take(Math.Max(0, stair.PathLengths.Count - 1)).ToList();
            var winding = stair.Corner != StairCorner.Landing;
            if (turns.Count == 0) return IfcStairTypeEnum.STRAIGHT_RUN_STAIR;
            if (turns.All(turn => Math.Abs(turn) < 0.5)) return turns.Count == 1 ? IfcStairTypeEnum.TWO_STRAIGHT_RUN_STAIR : IfcStairTypeEnum.NOTDEFINED;
            if (!turns.All(turn => Math.Abs(Math.Abs(turn) - 90) < 0.5)) return IfcStairTypeEnum.NOTDEFINED;
            if (turns.All(turn => turn > 0) || turns.All(turn => turn < 0))
                return turns.Count switch
                {
                    1 => winding ? IfcStairTypeEnum.QUARTER_WINDING_STAIR : IfcStairTypeEnum.QUARTER_TURN_STAIR,
                    2 => winding ? IfcStairTypeEnum.HALF_WINDING_STAIR : IfcStairTypeEnum.HALF_TURN_STAIR,
                    3 => winding ? IfcStairTypeEnum.THREE_QUARTER_WINDING_STAIR : IfcStairTypeEnum.THREE_QUARTER_TURN_STAIR,
                    _ => IfcStairTypeEnum.NOTDEFINED
                };
            return turns.Count == 2 ? winding ? IfcStairTypeEnum.TWO_QUARTER_WINDING_STAIR : IfcStairTypeEnum.TWO_QUARTER_TURN_STAIR : IfcStairTypeEnum.NOTDEFINED;
        }

        /// <summary>
        /// A stair as IFC has it: an IfcStair made up of its flights - IfcStairFlights, each with
        /// its risers, treads and going - its landings as IfcSlabs, the strings or spine that
        /// carry them as an IfcMember, and its handrails, balustrades and guarding as IfcRailings.
        /// The stair itself is drawn by the line walked up it, its axis; its pieces are its body.
        /// </summary>
        private void ExportStair(Stair stair)
        {
            var parts = StairModel.Parts(_document, stair);
            if (parts.Stair.Count == 0) return;

            var type = Stairs.TypeOf(_document, stair);
            var layout = Stairs.Layout(_document, stair);
            var storey = StoreyOf(stair);
            var storeyElevation = _document.FindLevel(stair.LevelId)?.Elevation ?? 0;
            IfcObjectPlacement OnStorey() => New<IfcLocalPlacement>(placement =>
            {
                placement.PlacementRelTo = storey?.ObjectPlacement;
                placement.RelativePlacement = Placement(Point3D(0, 0, 0));
            });

            var product = New<IfcStair>(s =>
            {
                s.GlobalId = stair.Id.ToIfc();
                s.Name = type.Name;
                s.Tag = stair.Mark;
                s.PredefinedType = stair.Shape switch
                {
                    StairShape.QuarterTurn when stair.Corner != StairCorner.Landing => IfcStairTypeEnum.QUARTER_WINDING_STAIR,
                    StairShape.QuarterTurn => IfcStairTypeEnum.QUARTER_TURN_STAIR,
                    StairShape.HalfTurn when stair.Corner != StairCorner.Landing => IfcStairTypeEnum.HALF_WINDING_STAIR,
                    StairShape.HalfTurn => IfcStairTypeEnum.HALF_TURN_STAIR,
                    StairShape.Spiral => IfcStairTypeEnum.SPIRAL_STAIR,
                    StairShape.Curved => IfcStairTypeEnum.CURVED_RUN_STAIR,
                    StairShape.Bifurcated => IfcStairTypeEnum.DOUBLE_RETURN_STAIR,
                    StairShape.ThreeQuarterTurn when stair.Corner != StairCorner.Landing => IfcStairTypeEnum.THREE_QUARTER_WINDING_STAIR,
                    StairShape.ThreeQuarterTurn => IfcStairTypeEnum.THREE_QUARTER_TURN_STAIR,
                    StairShape.Custom => DrawnStairType(stair),
                    StairShape.AlternatingTread or StairShape.Ladder => IfcStairTypeEnum.USERDEFINED,
                    _ => IfcStairTypeEnum.STRAIGHT_RUN_STAIR
                };
                if (stair.Shape is StairShape.AlternatingTread or StairShape.Ladder) s.ObjectType = stair.Shape == StairShape.Ladder ? "LADDER" : "ALTERNATING_TREAD_STAIR";
                s.ObjectPlacement = OnStorey();
                s.Representation = AxisShape(StairModel.Axis(layout), storeyElevation);
            });
            Contain(stair, product);
            MadeOfNamed(product, type.Construction == StairConstruction.Concrete ? "Concrete" : "Softwood Timber", type.MaterialId);

            // Its flights and landings, one after another up it, and what carries them - each made of what the stair is and coded as it is,
            // the landings measured (2026-12-09 audit: the parts had no material, no code, and the landings no quantities).
            var flights = 0;
            var made = IfcMaterials.Stair(_document, type);
            foreach (var piece in parts.Pieces.Where(piece => piece.Meshes.Count > 0))
            {
                if (piece.Kind == StairPieceKind.Landing)
                {
                    var landing = New<IfcSlab>(slab =>
                    {
                        slab.GlobalId = Guid.NewGuid().ToIfc();
                        slab.Name = $"{type.Name} - landing at step {piece.Steps[0].Number}";
                        slab.PredefinedType = IfcSlabTypeEnum.LANDING;
                        slab.ObjectPlacement = OnStorey();
                        slab.Representation = TessellatedBody(piece.Meshes, storeyElevation);
                    });
                    Aggregate(product, landing);
                    WriteQuantities(landing, BaseQuantities.Landing(piece.Steps.Select(step => step.Outline).ToList(), piece.Meshes));
                    MadeOf(landing, made);
                    CodedAs(landing, type);
                    continue;
                }

                var number = ++flights;
                var flight = New<IfcStairFlight>(f =>
                {
                    f.GlobalId = Guid.NewGuid().ToIfc();
                    f.Name = $"{type.Name} - flight {number}";
                    f.PredefinedType = layout.Shape switch
                    {
                        StairShape.Spiral => IfcStairFlightTypeEnum.SPIRAL,
                        StairShape.Curved => IfcStairFlightTypeEnum.CURVED,
                        _ when piece.Steps.Any(step => step.Kind == StairStepKind.Winder) => IfcStairFlightTypeEnum.WINDER,
                        _ => IfcStairFlightTypeEnum.STRAIGHT
                    };
                    f.ObjectPlacement = OnStorey();
                    f.Representation = TessellatedBody(piece.Meshes, storeyElevation);
                });
                Aggregate(product, flight);
                WriteQuantities(flight, BaseQuantities.StairFlight(piece.Steps.Count, layout.Going, piece.Meshes));
                MadeOf(flight, made);
                CodedAs(flight, type);
                WriteSet(flight, "Pset_StairFlightCommon", new Dictionary<string, IfcValue?>
                {
                    ["NumberOfRiser"] = new IfcCountMeasure(piece.Steps.Count + 1),
                    ["NumberOfTreads"] = new IfcCountMeasure(piece.Steps.Count),
                    ["RiserHeight"] = new IfcPositiveLengthMeasure(layout.Rise),
                    ["TreadLength"] = new IfcPositiveLengthMeasure(layout.Going),
                    ["NosingLength"] = new IfcLengthMeasure(type.Nosing),
                    ["WalkingLineOffset"] = new IfcPositiveLengthMeasure(layout.Width / 2),
                    ["TreadLengthAtInnerSide"] = layout.GoingAt is { } going && going(0) > 0 ? new IfcPositiveLengthMeasure(going(0)) : null,
                    ["WaistThickness"] = type.Construction == StairConstruction.Concrete ? new IfcPositiveLengthMeasure(type.WaistThickness) : null
                });
            }

            if (parts.Stringers.Count > 0)
            {
                var strings = New<IfcMember>(member =>
                {
                    member.GlobalId = Guid.NewGuid().ToIfc();
                    member.Name = $"{type.Name} - {(type.Support == StairSupport.MonoStringer ? "spine" : "strings")}";
                    member.PredefinedType = IfcMemberTypeEnum.STRINGER;
                    member.ObjectPlacement = OnStorey();
                    member.Representation = TessellatedBody(parts.Stringers, storeyElevation);
                });
                Aggregate(product, strings);
                WriteQuantities(strings, BaseQuantities.MemberBody(parts.Stringers));
                MadeOf(strings, IfcMaterials.Strings(_document, type));
                CodedAs(strings, type);
            }

            WriteSet(product, "Pset_StairCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = string.IsNullOrEmpty(type.TypeMark) ? null : new IfcIdentifier(type.TypeMark),
                ["NumberOfRiser"] = new IfcCountMeasure(layout.Risers),
                ["NumberOfTreads"] = new IfcCountMeasure(layout.Steps.Count(step => step.Kind != StairStepKind.Landing)),
                ["RiserHeight"] = new IfcPositiveLengthMeasure(layout.Rise),
                ["TreadLength"] = new IfcPositiveLengthMeasure(layout.Going),
                ["NosingLength"] = new IfcLengthMeasure(type.Nosing),
                ["RequiredHeadroom"] = new IfcPositiveLengthMeasure(Stairs.Headroom(_document.ProjectInformation.ClearanceStandard, stair.Shape)),
                ["IsExternal"] = new IfcBoolean(stair.Outside),
                ["FireRating"] = type is { FireRating.Length: > 0 } ? new IfcLabel(type.FireRating) : null
            });
            WriteSet(product, "Stair", new Dictionary<string, IfcValue?>
            {
                ["Construction"] = new IfcLabel(EnumText.Humanise(type.Construction)),
                ["Support"] = type.Construction == StairConstruction.Timber ? new IfcLabel(EnumText.Humanise(type.Support)) : null,
                ["Balustrade"] = new IfcLabel(EnumText.Humanise(type.Balustrade)),
                ["Corner"] = stair.Shape is StairShape.QuarterTurn or StairShape.HalfTurn ? new IfcLabel(EnumText.Humanise(stair.Corner)) : null,
                ["Use"] = new IfcLabel(EnumText.Humanise(stair.Use)),
                ["LoftConversion"] = new IfcBoolean(stair.LoftConversion),
                ["Width"] = new IfcPositiveLengthMeasure(layout.Width),
                ["Pitch"] = new IfcReal(Math.Round(layout.Pitch, 2)),
                ["Regulations"] = new IfcText(Stairs.Verdict(_document, stair))
            });

            // Its railings as IFC has them: its handrails on walls, its balustrades, and the guarding round its stairwell - each with how long
            // it runs, what it is made of and its stair's code.
            var rails = IfcMaterials.StairRails(_document, type);
            foreach (var (meshes, kind, name, height, length) in new[]
                     {
                         (parts.Handrails, IfcRailingTypeEnum.HANDRAIL, "handrails", type.HandrailHeight, parts.RailLengths.Handrails),
                         (parts.Balustrades, IfcRailingTypeEnum.BALUSTRADE, "balustrades", type.HandrailHeight, parts.RailLengths.Balustrades),
                         (parts.Guarding, IfcRailingTypeEnum.GUARDRAIL, "guarding", type.GuardHeight, parts.RailLengths.Guarding)
                     })
            {
                if (meshes.Count == 0) continue;
                var railing = New<IfcRailing>(r =>
                {
                    r.GlobalId = Guid.NewGuid().ToIfc();
                    r.Name = $"{type.Name} - {name}";
                    r.PredefinedType = kind;
                    r.ObjectPlacement = OnStorey();
                    r.Representation = TessellatedBody(meshes, storeyElevation);
                });
                Aggregate(product, railing);
                if (length > 0) WriteQuantities(railing, BaseQuantities.Railing(length));
                MadeOf(railing, rails);
                CodedAs(railing, type);
                WriteSet(railing, "Pset_RailingCommon", new Dictionary<string, IfcValue?>
                {
                    ["Height"] = new IfcPositiveLengthMeasure(height),
                    ["Diameter"] = type.HandrailProfile == HandrailProfile.Round ? new IfcPositiveLengthMeasure(type.HandrailWidth) : null
                });
            }
        }

        /// <summary>
        /// A ramp as IFC has it: an IfcRamp made up of its flights - IfcRampFlights, each with its
        /// slope and clear width - its landings as IfcSlabs, its kerbs as a member, and its handrails
        /// and guarding as IfcRailings. The ramp itself is drawn by the line walked up it.
        /// </summary>
        private void ExportRamp(Ramp ramp)
        {
            var parts = RampModel.Parts(_document, ramp);
            if (parts.All.Count == 0) return;

            var type = Ramps.TypeOf(_document, ramp);
            var layout = Ramps.Layout(_document, ramp);
            var storey = StoreyOf(ramp);
            var storeyElevation = _document.FindLevel(ramp.LevelId)?.Elevation ?? 0;
            IfcObjectPlacement OnStorey() => New<IfcLocalPlacement>(placement =>
            {
                placement.PlacementRelTo = storey?.ObjectPlacement;
                placement.RelativePlacement = Placement(Point3D(0, 0, 0));
            });

            var flights = layout.FlightCount;
            var product = New<IfcRamp>(r =>
            {
                r.GlobalId = ramp.Id.ToIfc();
                r.Name = type.Name;
                r.Tag = ramp.Mark;
                r.PredefinedType = ramp.Shape switch
                {
                    RampShape.QuarterTurn => IfcRampTypeEnum.QUARTER_TURN_RAMP,
                    RampShape.HalfTurn => IfcRampTypeEnum.HALF_TURN_RAMP,
                    RampShape.Custom => IfcRampTypeEnum.NOTDEFINED,
                    _ when flights >= 2 => IfcRampTypeEnum.TWO_STRAIGHT_RUN_RAMP,
                    _ => IfcRampTypeEnum.STRAIGHT_RUN_RAMP
                };
                r.ObjectPlacement = OnStorey();
                r.Representation = AxisShape(RampModel.Axis(layout), storeyElevation);
            });
            Contain(ramp, product);

            // Its flights and landings, one after another up it - each made of what the ramp is and coded as it is, the landings measured
            // (2026-12-09 audit: the parts had no material, no code, and the landings no quantities).
            var number = 0;
            var made = IfcMaterials.Ramp(_document, type);
            MadeOf(product, made);
            foreach (var (piece, body) in parts.Pieces.Where(piece => !piece.Body.IsEmpty))
            {
                if (piece.Kind == RampPieceKind.Landing)
                {
                    var landing = New<IfcSlab>(slab =>
                    {
                        slab.GlobalId = Guid.NewGuid().ToIfc();
                        slab.Name = $"{type.Name} - landing at {piece.Low:0}";
                        slab.PredefinedType = IfcSlabTypeEnum.LANDING;
                        slab.ObjectPlacement = OnStorey();
                        slab.Representation = TessellatedBody(new[] { body }, storeyElevation);
                    });
                    Aggregate(product, landing);
                    WriteQuantities(landing, BaseQuantities.Landing(new[] { piece.Outline }, new[] { body }));
                    MadeOf(landing, made);
                    CodedAs(landing, type);
                    continue;
                }

                var count = ++number;
                var flight = New<IfcRampFlight>(f =>
                {
                    f.GlobalId = Guid.NewGuid().ToIfc();
                    f.Name = $"{type.Name} - flight {count}";
                    f.PredefinedType = IfcRampFlightTypeEnum.STRAIGHT;
                    f.ObjectPlacement = OnStorey();
                    f.Representation = TessellatedBody(new[] { body }, storeyElevation);
                });
                Aggregate(product, flight);
                WriteQuantities(flight, BaseQuantities.RampFlight(piece.Going, piece.Rise, layout.Width, type.Thickness, body));
                MadeOf(flight, made);
                CodedAs(flight, type);
                WriteSet(flight, "Pset_RampFlightCommon", new Dictionary<string, IfcValue?>
                {
                    ["ClearWidth"] = new IfcPositiveLengthMeasure(layout.Width),
                    ["Slope"] = new IfcPlaneAngleMeasure(Math.Atan2(piece.Rise, piece.Going))
                });
            }

            if (parts.Kerbs.Any(kerb => !kerb.IsEmpty))
            {
                var solid = parts.Kerbs.Where(kerb => !kerb.IsEmpty).ToList();
                var kerbs = New<IfcMember>(member =>
                {
                    member.GlobalId = Guid.NewGuid().ToIfc();
                    member.Name = $"{type.Name} - kerbs";
                    member.PredefinedType = IfcMemberTypeEnum.USERDEFINED;
                    member.ObjectType = "KERB";
                    member.ObjectPlacement = OnStorey();
                    member.Representation = TessellatedBody(solid, storeyElevation);
                });
                Aggregate(product, kerbs);
                WriteQuantities(kerbs, BaseQuantities.MemberBody(solid));
                MadeOf(kerbs, made);
                CodedAs(kerbs, type);
            }

            WriteSet(product, "Pset_RampCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = string.IsNullOrEmpty(type.TypeMark) ? null : new IfcIdentifier(type.TypeMark),
                ["RequiredSlope"] = new IfcPlaneAngleMeasure(Math.Atan(1 / Math.Max(1, ramp.Gradient))),
                ["HandicapAccessible"] = new IfcBoolean(Ramps.Problems(_document, ramp).Count == 0),
                ["IsExternal"] = new IfcBoolean(ramp.Outside),
                ["FireRating"] = type is { FireRating.Length: > 0 } ? new IfcLabel(type.FireRating) : null
            });
            WriteSet(product, "Ramp", new Dictionary<string, IfcValue?>
            {
                ["Construction"] = new IfcLabel(EnumText.Humanise(type.Construction)),
                ["Gradient"] = new IfcLabel($"1:{ramp.Gradient:0.#}"),
                ["Rise"] = new IfcLengthMeasure(layout.Rise),
                ["Flights"] = new IfcCountMeasure(flights),
                ["Width"] = new IfcPositiveLengthMeasure(layout.Width),
                ["Building"] = new IfcLabel(EnumText.Humanise(ramp.Building)),
                ["Regulations"] = new IfcText(Ramps.Verdict(_document, ramp))
            });

            // Its handrails and its guarding, as IFC has them - each with how long it runs, what it is made of and its ramp's code.
            var rails = IfcMaterials.RampRails(_document, type);
            foreach (var (meshes, kind, name, height, length) in new[]
                     {
                         (parts.Handrails, IfcRailingTypeEnum.HANDRAIL, "handrails", type.HandrailHeight, parts.RailLengths.Handrails),
                         (parts.Guarding, IfcRailingTypeEnum.GUARDRAIL, "guarding", Ramps.GuardHeight(_document, ramp, true).Height, parts.RailLengths.Guarding)
                     })
            {
                var solid = meshes.Where(mesh => !mesh.IsEmpty).ToList();
                if (solid.Count == 0) continue;
                var railing = New<IfcRailing>(r =>
                {
                    r.GlobalId = Guid.NewGuid().ToIfc();
                    r.Name = $"{type.Name} - {name}";
                    r.PredefinedType = kind;
                    r.ObjectPlacement = OnStorey();
                    r.Representation = TessellatedBody(solid, storeyElevation);
                });
                Aggregate(product, railing);
                if (length > 0) WriteQuantities(railing, BaseQuantities.Railing(length));
                MadeOf(railing, rails);
                CodedAs(railing, type);
                WriteSet(railing, "Pset_RailingCommon", new Dictionary<string, IfcValue?>
                {
                    ["Height"] = new IfcPositiveLengthMeasure(height),
                    ["Diameter"] = kind == IfcRailingTypeEnum.HANDRAIL ? new IfcPositiveLengthMeasure(type.HandrailDiameter) : null
                });
            }
        }

        /// <summary>
        /// A railing as an IfcRailing guarding a balcony, a terrace or a floor's edge - IFC's
        /// BALUSTRADE, at the edge of a floor, a balcony or a roof; a Juliet balcony across a door
        /// or window, a GUARDRAIL; a fence, user defined as one - with its height, its handrail's
        /// diameter, whether it is outside, the loads it is made for, and whether it meets its rules.
        /// </summary>
        private void ExportRailing(Railing railing)
        {
            var meshes = RailingModel.Meshes(_document, railing);
            if (meshes.Count == 0) return;

            var type = Railings.TypeOf(_document, railing);
            var storey = StoreyOf(railing);
            var storeyElevation = _document.FindLevel(railing.LevelId)?.Elevation ?? 0;
            var product = New<IfcRailing>(r =>
            {
                r.GlobalId = railing.Id.ToIfc();
                r.Name = type.Name;
                r.Tag = railing.Mark;
                r.PredefinedType = type.Use == RailingUse.Fence ? IfcRailingTypeEnum.USERDEFINED
                    : railing.HostOpeningId is not null ? IfcRailingTypeEnum.GUARDRAIL : IfcRailingTypeEnum.BALUSTRADE;
                if (type.Use == RailingUse.Fence) r.ObjectType = "FENCE";
                r.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = storey?.ObjectPlacement;
                    placement.RelativePlacement = Placement(Point3D(0, 0, 0));
                });
                r.Representation = TessellatedBody(meshes, storeyElevation);
            });
            Contain(railing, product);

            // Its own material, else what its type's name says it is made of: steel, timber, glass, aluminium; else what its infill is made of where
            // that says - glass, a stainless cable, a steel mesh (2026-12-04 audit: a railing named for none went out of nothing).
            var named = type.Name.ToLowerInvariant();
            MadeOfNamed(product, named.Contains("glass") ? "Toughened Glass" : named.Contains("stainless") ? "Stainless Steel" : named.Contains("steel") ? "Steel"
                : named.Contains("timber") || named.Contains("wood") ? "Softwood Timber" : named.Contains("aluminium") || named.Contains("aluminum") ? "Aluminium"
                : type.Infill switch
                {
                    RailingInfill.Glass or RailingInfill.FramelessGlass => "Toughened Glass",
                    RailingInfill.Cables => "Stainless Steel",
                    RailingInfill.Mesh => "Steel",
                    _ => string.Empty
                }, type.MaterialId);

            WriteSet(product, "Pset_RailingCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = string.IsNullOrEmpty(type.TypeMark) ? null : new IfcIdentifier(type.TypeMark),
                ["Height"] = new IfcPositiveLengthMeasure(type.Height),
                ["Diameter"] = type.Handrail != RailingHandrail.None ? new IfcPositiveLengthMeasure(type.HandrailDiameter)
                    : type.TopRailProfile == HandrailProfile.Round && Railings.RailDepth(type) > 0 ? new IfcPositiveLengthMeasure(type.TopRailWidth) : null,
                ["IsExternal"] = new IfcBoolean(railing.Outside)
            });
            WriteSet(product, "Railing", new Dictionary<string, IfcValue?>
            {
                ["Length"] = new IfcLengthMeasure(Railings.Length(railing)),
                ["Infill"] = new IfcLabel(EnumText.Humanise(type.Infill)),
                ["Use"] = new IfcLabel(EnumText.Humanise(type.Use)),
                ["Building"] = new IfcLabel(EnumText.Humanise(railing.Building)),
                ["HeightAboveFloorGuarded"] = new IfcLengthMeasure(Railings.EffectiveHeight(_document, railing)),
                ["LineLoad"] = new IfcReal(type.LineLoad),
                ["PointLoad"] = new IfcReal(type.PointLoad),
                ["LaminatedGlass"] = type.Infill is RailingInfill.Glass or RailingInfill.FramelessGlass ? new IfcBoolean(type.GlassLaminated) : null,
                ["Regulations"] = new IfcText(Railings.Verdict(_document, railing))
            });
        }

        /// <summary>
        /// A joist layout as an IfcElementAssembly - a BEAM_GRID - made up of its joists and
        /// trimmers, each an IfcBeam: a JOIST.
        /// </summary>
        private void ExportBeamSystem(BeamSystem system)
        {
            var members = BeamSystems.Members(_document, system);
            if (members.Count == 0) return;

            var type = BeamSystems.TypeOf(_document, system);
            var storey = StoreyOf(system);
            var storeyElevation = _document.FindLevel(system.LevelId)?.Elevation ?? 0;
            IfcObjectPlacement OnStorey() => New<IfcLocalPlacement>(placement =>
            {
                placement.PlacementRelTo = storey?.ObjectPlacement;
                placement.RelativePlacement = Placement(Point3D(0, 0, 0));
            });

            var assembly = New<Xbim.Ifc4.ProductExtension.IfcElementAssembly>(a =>
            {
                a.GlobalId = system.Id.ToIfc();
                a.Name = $"{type.Name} @ {system.Spacing:0}";
                a.Tag = system.Mark;
                a.PredefinedType = Xbim.Ifc4.Interfaces.IfcElementAssemblyTypeEnum.BEAM_GRID;
                a.ObjectPlacement = OnStorey();
            });
            Contain(system, assembly);

            foreach (var member in members)
            {
                if (Beams.Mesh(_document, member, system.Id) is not { } mesh) continue;
                Aggregate(assembly, New<IfcBeam>(b =>
                {
                    b.GlobalId = Guid.NewGuid().ToIfc();
                    b.Name = type.Name;
                    b.PredefinedType = IfcBeamTypeEnum.JOIST;
                    b.ObjectPlacement = OnStorey();
                    b.Representation = TessellatedBody(new[] { mesh }, storeyElevation);
                }));
            }
        }

        /// <summary>
        /// A floor's or roof's timber frame as an IfcElementAssembly (round 251) - a floor's a BEAM_GRID, a roof's one of its own - made up of
        /// its timbers: joists as IfcBeams, JOISTs; rafters, hips, valleys, plates, collars, purlins and strutting as IfcMembers of their kinds;
        /// each its own body, size, grade, length and slope.
        /// </summary>
        private void ExportSlabFraming(SlabFraming framing)
        {
            var meshes = SlabFramings.MemberMeshes(_document, framing);
            if (meshes.Count == 0 || SlabFramings.Host(_document, framing) is not { } host) return;

            var us = _document.ProjectInformation.ClearanceStandard.IsUs();
            var pitched = host is Roof roof && SlabFramings.IsPitched(_document, roof);
            var assembly = Frame(framing, host, SlabFramings.Description(_document, framing), pitched ? "ROOF_FRAME" : null);
            WriteSet(assembly, "Timber Framing", new Dictionary<string, IfcValue?>
            {
                ["Section"] = new IfcLabel(framing.SectionSize.Name),
                ["Spacing"] = new IfcPositiveLengthMeasure(framing.Spacing),
                ["Timbers"] = new IfcCountMeasure(meshes.Count),
                ["LongestClearSpan"] = SlabFramings.LongestSpan(_document, framing) is var longest and > 0 ? new IfcPositiveLengthMeasure(Math.Round(longest)) : null,
                ["RafterTies"] = pitched ? new IfcLabel(EnumText.Humanise(framing.Ties)) : null,
                ["Regulations"] = new IfcText(SlabFramings.Verdict(_document, framing))
            });

            var index = 0;
            foreach (var (member, mesh) in meshes)
            {
                var name = SlabFramings.Name(member.Role, us, pitched);
                var joist = member.Role is FrameRole.Joist or FrameRole.RimJoist or FrameRole.CeilingJoist || !pitched && member.Role is FrameRole.Trimmer or FrameRole.Header;
                Timber(assembly, framing.Id, index++, name, member.Section.Name, joist ? null : member.Role switch
                {
                    FrameRole.Rafter or FrameRole.HipRafter or FrameRole.ValleyRafter or FrameRole.Trimmer => IfcMemberTypeEnum.RAFTER,
                    FrameRole.Purlin => IfcMemberTypeEnum.PURLIN,
                    FrameRole.WallPlate => IfcMemberTypeEnum.PLATE,
                    FrameRole.CollarTie => IfcMemberTypeEnum.COLLAR,
                    FrameRole.Strutting => IfcMemberTypeEnum.STRUT,
                    _ => IfcMemberTypeEnum.MEMBER
                }, member.Role == FrameRole.Header ? IfcBeamTypeEnum.BEAM : IfcBeamTypeEnum.JOIST, mesh, host, member.Length, member.Section.Thickness * member.Section.Depth,
                    member.Level is null ? Math.Acos(Math.Clamp(1 / member.Stretch, -1, 1)) : 0, member.Role != FrameRole.Strutting, "Softwood Timber");
            }
        }

        /// <summary>
        /// A wall's frame as an IfcElementAssembly made up of its members (round 251: until then a frame did not go out at all): studs, plates,
        /// noggings and sills as IfcMembers, the headers over its openings as IfcBeams, LINTELs.
        /// </summary>
        private void ExportWallFraming(WallFraming framing)
        {
            var meshes = WallFramings.MemberMeshes(_document, framing);
            if (meshes.Count == 0 || WallFramings.Host(_document, framing) is not { } wall) return;

            var section = framing.SectionSize;
            var steel = framing.Material == FramingMaterial.Steel;
            var assembly = Frame(framing, wall, $"Studs {section.Name} at {framing.Spacing:0}", "STUD_WALL");
            WriteSet(assembly, steel ? "Steel Framing" : "Timber Framing", new Dictionary<string, IfcValue?>
            {
                ["Section"] = new IfcLabel(section.Name),
                ["Spacing"] = new IfcPositiveLengthMeasure(framing.Spacing),
                ["Studs"] = new IfcCountMeasure(meshes.Count(built => built.Member.IsUpright))
            });

            // Whether the wall carries anything: its studs do, or only stand there.
            var bearing = wall.StructuralUsage != StructuralUsage.NonBearing;
            var index = 0;
            foreach (var (member, mesh) in meshes)
            {
                var header = member.Kind == FramingMemberKind.Header;
                var area = steel ? 0 : section.Thickness * (header ? member.Top - member.Bottom : section.Depth);
                Timber(assembly, framing.Id, index++, EnumText.Humanise(member.Kind), section.Name, header ? null : member.Kind switch
                {
                    FramingMemberKind.BottomPlate or FramingMemberKind.TopPlate => IfcMemberTypeEnum.PLATE,
                    FramingMemberKind.Nogging or FramingMemberKind.Sill => IfcMemberTypeEnum.MEMBER,
                    _ => IfcMemberTypeEnum.STUD
                }, IfcBeamTypeEnum.LINTEL, mesh, wall, member.Length, area, member.IsUpright ? Math.PI / 2 : 0, bearing && member.Kind != FramingMemberKind.Nogging, steel ? "Structural Steel" : "Softwood Timber");
            }
        }

        /// <summary>A frame's assembly, on its host's storey: a grid of joists, or a kind of its own said.</summary>
        private IfcElementAssembly Frame(Element framing, Element host, string name, string? kind)
        {
            var assembly = New<IfcElementAssembly>(a =>
            {
                a.GlobalId = framing.Id.ToIfc();
                a.Name = name;
                a.Tag = framing.Mark;
                a.PredefinedType = kind is null ? IfcElementAssemblyTypeEnum.BEAM_GRID : IfcElementAssemblyTypeEnum.USERDEFINED;
                if (kind is not null) a.ObjectType = kind;
                a.AssemblyPlace = IfcAssemblyPlaceEnum.SITE;
                a.ObjectPlacement = AtStorey(host);
            });
            Contain(framing, assembly, StoreyOf(host));
            return assembly;
        }

        private IfcObjectPlacement AtStorey(Element element) => New<IfcLocalPlacement>(placement =>
        {
            placement.PlacementRelTo = StoreyOf(element)?.ObjectPlacement;
            placement.RelativePlacement = Placement(Point3D(0, 0, 0));
        });

        /// <summary>One member of a frame, part of its assembly: an IfcMember of a kind, or a beam of one where it has none - its body, its material, what it is and how much of it there is.</summary>
        private void Timber(IfcElementAssembly assembly, Guid framing, int index, string name, string section, IfcMemberTypeEnum? member, IfcBeamTypeEnum beam, Mesh3D mesh, Element host,
            double length, double area, double slope, bool bearing, string material)
        {
            var id = IfcGloballyUniqueId.ConvertToBase64(Derived(framing, "member", index));
            var body = TessellatedBody(new[] { mesh }, _document.FindLevel(host.LevelId)?.Elevation ?? 0);
            IfcElement part = member is { } kind
                ? New<IfcMember>(m => { m.GlobalId = id; m.Name = name; m.Description = section; m.PredefinedType = kind; m.ObjectPlacement = AtStorey(host); m.Representation = body; })
                : New<IfcBeam>(b => { b.GlobalId = id; b.Name = name; b.Description = section; b.PredefinedType = beam; b.ObjectPlacement = AtStorey(host); b.Representation = body; });
            Aggregate(assembly, part);
            MadeOfNamed(part, material);
            WriteSet(part, member is null ? "Pset_BeamCommon" : "Pset_MemberCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = new IfcIdentifier(section),
                ["Span"] = new IfcPositiveLengthMeasure(Math.Max(1, Math.Round(length))),
                ["Slope"] = new IfcPlaneAngleMeasure(slope),
                ["LoadBearing"] = new IfcBoolean(bearing),
                ["IsExternal"] = new IfcBoolean(false)
            });
            if (area > 0)
                WriteQuantities(part, member is null ? "Qto_BeamBaseQuantities" : "Qto_MemberBaseQuantities", LengthQuantity("Length", length), AreaQuantity("CrossSectionArea", area / 1e6), VolumeQuantity("GrossVolume", area * length / 1e9));
        }

        /// <summary>
        /// A truss as an IfcElementAssembly, a TRUSS (round 237), made up of its members - each an IfcMember, its chords CHORDs and its webs
        /// MEMBERs - every one its own body, section, material and Pset_MemberCommon; the truss its layout, span, height and weight.
        /// </summary>
        private void ExportTruss(Truss truss)
        {
            var meshes = Trusses.MemberMeshes(_document, truss);
            if (meshes.Count == 0) return;

            var type = Trusses.TypeOf(_document, truss);
            var storey = StoreyOf(truss);
            var storeyElevation = _document.FindLevel(truss.LevelId)?.Elevation ?? 0;
            IfcObjectPlacement OnStorey() => New<IfcLocalPlacement>(placement =>
            {
                placement.PlacementRelTo = storey?.ObjectPlacement;
                placement.RelativePlacement = Placement(Point3D(0, 0, 0));
            });

            var assembly = New<IfcElementAssembly>(a =>
            {
                a.GlobalId = truss.Id.ToIfc();
                a.Name = type.Name;
                a.Tag = truss.Mark;
                a.PredefinedType = IfcElementAssemblyTypeEnum.TRUSS;
                a.AssemblyPlace = IfcAssemblyPlaceEnum.NOTDEFINED;
                a.ObjectPlacement = OnStorey();
            });
            Contain(truss, assembly);
            WriteSet(assembly, "Truss", new Dictionary<string, IfcValue?>
            {
                ["Layout"] = new IfcLabel(EnumText.Humanise(type.Layout)),
                ["Span"] = new IfcPositiveLengthMeasure(Math.Max(1, truss.Length)),
                ["OverallHeight"] = new IfcPositiveLengthMeasure(Math.Max(1, Math.Round(Trusses.OverallHeight(_document, truss)))),
                ["Panels"] = new IfcCountMeasure(Trusses.PanelsOf(type)),
                ["Members"] = new IfcCountMeasure(meshes.Count),
                ["BearingChord"] = new IfcLabel(EnumText.Humanise(type.IsPitched ? TrussBearing.Bottom : truss.Bearing)),
                ["TopChordHeldAt"] = new IfcLabel(EnumText.Humanise(truss.TopChordHeld)),
                ["BottomChordHeldAt"] = new IfcLabel(EnumText.Humanise(truss.BottomChordHeld)),
                ["Mass"] = new IfcReal(Math.Round(Trusses.Mass(_document, truss), 1)),
                ["LoadBearing"] = new IfcBoolean(true)
            });

            var number = 0;
            foreach (var (member, mesh) in meshes)
            {
                var index = number++;
                var length = Core.Architecture.AnalyticalModel.Distance(member.From, member.To);
                var part = New<IfcMember>(m =>
                {
                    m.GlobalId = IfcGloballyUniqueId.ConvertToBase64(Derived(truss.Id, "member", index));
                    m.Name = member.Role switch { TrussRole.TopChord => "Top chord", TrussRole.BottomChord => "Bottom chord", _ => "Web" };
                    m.Description = member.Type.Name;
                    m.PredefinedType = member.Role == TrussRole.Web ? IfcMemberTypeEnum.MEMBER : IfcMemberTypeEnum.CHORD;
                    m.ObjectPlacement = OnStorey();
                    m.Representation = TessellatedBody(new[] { mesh }, storeyElevation);
                });
                Aggregate(assembly, part);
                MadeOfNamed(part, StructuralMaterial(member.Type.Material), member.Type.MaterialId);
                var run = Math.Sqrt(Math.Pow(member.To.X - member.From.X, 2) + Math.Pow(member.To.Y - member.From.Y, 2));
                WriteSet(part, "Pset_MemberCommon", new Dictionary<string, IfcValue?>
                {
                    ["Reference"] = new IfcIdentifier(member.Type.Name),
                    ["Span"] = new IfcPositiveLengthMeasure(Math.Max(1, length)),
                    ["Slope"] = new IfcPlaneAngleMeasure(Math.Atan2(member.To.Z - member.From.Z, Math.Max(1e-6, run))),
                    ["LoadBearing"] = new IfcBoolean(true),
                    ["IsExternal"] = new IfcBoolean(false)
                });
            }
        }

        /// <summary>The ground as an IfcGeographicElement - TERRAIN - its surface and sides as its body; each region on it as one of its own.</summary>
        private void ExportGround(Toposurface ground)
        {
            foreach (var regionMesh in Terrains.Meshes(_document, ground).Where(mesh => mesh.ElementId != ground.Id))
            {
                // A region laid on it, or a pad graded into it: each its own geographic element, named for what it is laid as.
                var laid = _document.FindElement(regionMesh.ElementId);
                var (surface, pad) = laid switch
                {
                    GroundRegion region => (region.Surface, false),
                    SitePad graded => (graded.Surface, true),
                    _ => (GroundSurface.Lawn, false)
                };
                if (laid is not (GroundRegion or SitePad)) continue;
                var regionStorey = StoreyOf(laid);
                var regionElement = New<Xbim.Ifc4.ProductExtension.IfcGeographicElement>(g =>
                {
                    g.GlobalId = laid.Id.ToIfc();
                    g.Name = pad ? $"Pad - {EnumText.Humanise(surface)}" : EnumText.Humanise(surface);
                    g.Tag = laid.Mark;
                    g.PredefinedType = Xbim.Ifc4.Interfaces.IfcGeographicElementTypeEnum.USERDEFINED;
                    g.ObjectType = pad ? "PAD" : surface.ToString().ToUpperInvariant();
                    g.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                    {
                        placement.PlacementRelTo = regionStorey?.ObjectPlacement;
                        placement.RelativePlacement = Placement(Point3D(0, 0, 0));
                    });
                    g.Representation = TessellatedBody(new[] { regionMesh }, _document.FindLevel(laid.LevelId)?.Elevation ?? 0);
                });
                Contain(laid, regionElement);
            }

            if (Terrains.Mesh(_document, ground) is not { } mesh) return;

            var storey = StoreyOf(ground);
            var storeyElevation = _document.FindLevel(ground.LevelId)?.Elevation ?? 0;
            var product = New<Xbim.Ifc4.ProductExtension.IfcGeographicElement>(g =>
            {
                g.GlobalId = ground.Id.ToIfc();
                g.Name = "Terrain";
                g.Tag = ground.Mark;
                g.PredefinedType = Xbim.Ifc4.Interfaces.IfcGeographicElementTypeEnum.TERRAIN;
                g.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = storey?.ObjectPlacement;
                    placement.RelativePlacement = Placement(Point3D(0, 0, 0));
                });
                g.Representation = TessellatedBody(new[] { mesh }, storeyElevation);
            });
            Contain(ground, product);
            WriteSet(product, "Terrain", new Dictionary<string, IfcValue?>
            {
                ["Points"] = new IfcInteger(ground.Points.Count),
                ["ProjectedArea"] = new IfcAreaMeasure(Terrains.Area(ground) / 1e6),
                ["GroundAtTheWalls"] = new IfcText(Terrains.Verdict(_document, ground))
            });
        }

        /// <summary>
        /// A beam as an IfcBeam - a BEAM, a JOIST or a LINTEL, a purlin as one of its own - with its
        /// span and slope, load-bearing, and its section, material and weight.
        /// </summary>
        /// <summary>A column as an IfcColumn - load-bearing where it is a structural one - its body the solid the 3D view draws.</summary>
        private void ExportColumn(Column column)
        {
            var meshes = ModelMeshBuilder.BuildColumn(_document, column);
            if (meshes.Count == 0) return;

            var type = _document.FindType<ColumnType>(column.TypeId);
            var storey = StoreyOf(column);
            var storeyElevation = _document.FindLevel(column.LevelId)?.Elevation ?? 0;
            var product = New<IfcColumn>(c =>
            {
                c.GlobalId = column.Id.ToIfc();
                c.Name = type?.Name ?? "Column";
                c.Tag = column.Mark;
                c.PredefinedType = IfcColumnTypeEnum.COLUMN;
                c.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = storey?.ObjectPlacement;
                    placement.RelativePlacement = Placement(Point3D(0, 0, 0));
                });
                c.Representation = TessellatedBody(meshes, storeyElevation);
            });
            Contain(column, product);
            if (type is not null) MadeOfNamed(product, type.Structural ? StructuralMaterial(type.StructuralMaterial) : string.Empty, type.MaterialId);
            ExportBars(column, product, storeyElevation, () => New<IfcLocalPlacement>(placement =>
            {
                placement.PlacementRelTo = storey?.ObjectPlacement;
                placement.RelativePlacement = Placement(Point3D(0, 0, 0));
            }));

            WriteSet(product, "Pset_ColumnCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = type is null ? null : new IfcIdentifier(type.Name),
                ["LoadBearing"] = new IfcBoolean(column.Structural),
                ["IsExternal"] = new IfcBoolean(false),
                ["FireRating"] = type is { FireRating.Length: > 0 } ? new IfcLabel(type.FireRating) : null
            });
            if (column.Structural)
                WriteSet(product, "StructuralColumn", new Dictionary<string, IfcValue?>
                {
                    ["Material"] = type is null ? null : new IfcLabel(EnumText.Humanise(type.StructuralMaterial)),
                    ["LoadCarried"] = new IfcReal(Math.Round(Loads.OnColumn(_document, column), 1)),
                    ["Regulations"] = new IfcText(StructureRules.Verdict(_document, column))
                });
        }

        /// <summary>
        /// A foundation: a strip or pad as an IfcFooting, a ground beam as an IfcFooting FOOTING_BEAM, a
        /// raft as an IfcSlab BASESLAB, a pile as a bored, cast in place IfcPile - its concrete its body,
        /// every run of a stepped strip in it, and its bars written down; the wall or pier standing on it,
        /// its own IfcWall or IfcColumn, from the footing's id turned over.
        /// </summary>
        private void ExportFooting(Element footing)
        {
            var meshes = footing switch
            {
                RaftFoundation raft => Rafts.Meshes(_document, raft),
                GroundBeam or Pile => Piles.Meshes(_document, footing),
                _ => Footings.Meshes(_document, footing)
            };
            meshes = meshes.Where(mesh => mesh.Description != Piles.VoidFormer).ToList();
            var body = footing is Pile ? meshes.ToList() : meshes.Where(mesh => mesh.Kind != MeshKind.Wall).ToList();
            var stems = footing is Pile ? new List<Mesh3D>() : meshes.Where(mesh => mesh.Kind == MeshKind.Wall).ToList();
            if (body.Count == 0) return;

            var type = _document.FindType<FootingType>(footing.TypeId);
            var levelId = Footings.LevelOf(_document, footing);
            var storey = _storeys.TryGetValue(levelId, out var own) ? own : StoreyOf(footing);
            var storeyElevation = _document.FindLevel(levelId)?.Elevation ?? 0;
            IfcObjectPlacement OnStorey() => New<IfcLocalPlacement>(placement =>
            {
                placement.PlacementRelTo = storey?.ObjectPlacement;
                placement.RelativePlacement = Placement(Point3D(0, 0, 0));
            });

            var name = Footings.MemberName(_document, footing);
            IfcProduct product = footing switch
            {
                RaftFoundation => New<IfcSlab>(slab =>
                {
                    slab.GlobalId = footing.Id.ToIfc();
                    slab.Name = name;
                    slab.Tag = footing.Mark;
                    slab.PredefinedType = IfcSlabTypeEnum.BASESLAB;
                    slab.ObjectPlacement = OnStorey();
                    slab.Representation = TessellatedBody(body, storeyElevation);
                }),
                Pile => New<Xbim.Ifc4.StructuralElementsDomain.IfcPile>(pile =>
                {
                    pile.GlobalId = footing.Id.ToIfc();
                    pile.Name = name;
                    pile.Tag = footing.Mark;
                    pile.PredefinedType = IfcPileTypeEnum.BORED;
                    pile.ConstructionType = IfcPileConstructionEnum.CAST_IN_PLACE;
                    pile.ObjectPlacement = OnStorey();
                    pile.Representation = TessellatedBody(body, storeyElevation);
                }),
                _ => New<Xbim.Ifc4.StructuralElementsDomain.IfcFooting>(f =>
                {
                    f.GlobalId = footing.Id.ToIfc();
                    f.Name = type?.Name ?? name;
                    f.Tag = footing.Mark;
                    f.PredefinedType = footing switch
                    {
                        PadFooting => IfcFootingTypeEnum.PAD_FOOTING,
                        GroundBeam => IfcFootingTypeEnum.FOOTING_BEAM,
                        _ => IfcFootingTypeEnum.STRIP_FOOTING
                    };
                    f.ObjectPlacement = OnStorey();
                    f.Representation = TessellatedBody(body, storeyElevation);
                })
            };
            // In the storey it is placed in: its wall's or column's (2026-12-04 audit: contained in its own level's, placed in another's frame).
            Contain(footing, product, storey);
            ExportBars(footing, product, storeyElevation, OnStorey);
            WriteSet(product, footing switch { RaftFoundation => "Pset_SlabCommon", Pile => "Pset_PileCommon", _ => "Pset_FootingCommon" }, new Dictionary<string, IfcValue?>
            {
                ["Reference"] = type is null ? null : new IfcIdentifier(type.Name),
                ["LoadBearing"] = new IfcBoolean(true)
            });
            WriteSet(product, "Footing", new Dictionary<string, IfcValue?>
            {
                ["DepthBelowGround"] = footing switch
                {
                    WallFooting strip => new IfcLengthMeasure(Math.Round(Footings.DepthBelowGround(_document, strip) ?? 0)),
                    PadFooting pad => new IfcLengthMeasure(Math.Round(Footings.DepthBelowGround(_document, pad) ?? 0)),
                    RaftFoundation raft => new IfcLengthMeasure(Math.Round(Rafts.EdgeBelowGround(_document, raft))),
                    _ => null
                },
                ["Reinforcement"] = Reinforcement.Said(footing) is { Length: > 0 } bars ? new IfcText(bars) : null,
                ["Capacity"] = footing is Pile carried ? new IfcText(Piles.CapacitySaid(_document, carried)) : null,
                ["HeaveVoid"] = footing is GroundBeam { Void: > 0 } voided ? new IfcLengthMeasure(voided.Void) : null,
                ["Regulations"] = new IfcText(StructureRules.Verdict(_document, footing))
            });

            if (stems.Count == 0) return;
            var bytes = footing.Id.ToByteArray();
            bytes[15] ^= 0xFF;
            var stemId = new Guid(bytes);
            IfcProduct stem = footing is PadFooting
                ? New<IfcColumn>(c =>
                {
                    c.GlobalId = stemId.ToIfc();
                    c.Name = "Pier";
                    c.PredefinedType = IfcColumnTypeEnum.COLUMN;
                    c.ObjectPlacement = OnStorey();
                    c.Representation = TessellatedBody(stems, storeyElevation);
                })
                : New<IfcWall>(w =>
                {
                    w.GlobalId = stemId.ToIfc();
                    w.Name = "Foundation Wall";
                    w.PredefinedType = IfcWallTypeEnum.SOLIDWALL;
                    w.ObjectPlacement = OnStorey();
                    w.Representation = TessellatedBody(stems, storeyElevation);
                });
            Contain(footing, stem, storey);

            // Its wall's or pier's own material, where its type sets one; how high it stands and how much of it there is; its footing's code
            // (2026-12-09 audit: the stems had none of them).
            if (type is not null && _document.FindMaterial(type.StemMaterialId) is not null) MadeOfNamed(stem, string.Empty, type.StemMaterialId);
            WriteQuantities(stem, BaseQuantities.Stem(stems, pier: footing is PadFooting));
            CodedAs(stem, type);
        }

        /// <summary>
        /// A member's bars as IfcReinforcingBar, each a circle of its diameter swept along its
        /// centreline - a link round its four corners and closed, a bent bar round its bends - as parts of the member they lie in.
        /// Each bar of a shape - bent, or a link - is of an IfcReinforcingBarType saying its BS 8666 shape code and its bending
        /// dimensions A to E, one type to each size, shape and set of dimensions (round 241).
        /// </summary>
        private void ExportBars(Element member, IfcProduct host, double storeyElevation, Func<IfcObjectPlacement> placement)
        {
            var bars = Reinforcement.Bars(_document, member);
            if (bars.Count == 0) return;
            var us = _document.ProjectInformation.ClearanceStandard.IsUs();
            var grade = us ? "ASTM A615 Grade 60" : "B500B";
            var parts = new List<IfcObjectDefinition>();
            var typed = new Dictionary<(string Size, string Shape, BarDims Dims), (Xbim.Ifc4.StructuralElementsDomain.IfcReinforcingBarType Type, List<IfcObject> Bars)>();
            for (var index = 0; index < bars.Count; index++)
            {
                var (bar, number) = (bars[index], index);
                var points = bar.Link ? bar.Points.Append(bar.Points[0]).ToList() : bar.Points.ToList();
                var length = points.Zip(points.Skip(1), (a, b) => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y) + (b.Z - a.Z) * (b.Z - a.Z))).Sum();
                var shape = bar.Link ? bar.Points.Count == 4 ? "51" : "99" : bar.Shape;
                var dims = bar.Dims.Rounded;
                if (bar.Link && shape == "51") (dims, length) = Reinforcement.LinkShape(bar, us);
                else if (shape is not ("00" or "99")) length = Reinforcement.Scheduled(BarShapes.Length(shape, bar.Diameter, dims, us));
                var line = New<IfcPolyline>(polyline =>
                {
                    foreach (var point in points) polyline.Points.Add(Point3D(point.X, point.Y, point.Z - storeyElevation));
                });
                var representation = New<IfcShapeRepresentation>(r =>
                {
                    r.ContextOfItems = _context;
                    r.RepresentationIdentifier = "Body";
                    r.RepresentationType = "AdvancedSweptSolid";
                    r.Items.Add(New<IfcSweptDiskSolid>(disk =>
                    {
                        disk.Directrix = line;
                        disk.Radius = bar.Diameter / 2;
                    }));
                });
                var made = New<Xbim.Ifc4.StructuralElementsDomain.IfcReinforcingBar>(rebar =>
                {
                    rebar.GlobalId = IfcGloballyUniqueId.ConvertToBase64(Derived(member.Id, "bar", number));
                    rebar.Name = bar.Size;
                    rebar.Tag = member.Mark;
                    rebar.ObjectPlacement = placement();
                    rebar.Representation = New<IfcProductDefinitionShape>(shape => shape.Representations.Add(representation));
                    rebar.SteelGrade = grade;
                    rebar.NominalDiameter = bar.Diameter;
                    rebar.CrossSectionArea = Math.PI * bar.Diameter * bar.Diameter / 4 / 1e6;
                    rebar.BarLength = Math.Round(length);
                    rebar.PredefinedType = bar.Link ? IfcReinforcingBarTypeEnum.LIGATURE : IfcReinforcingBarTypeEnum.MAIN;
                    rebar.BarSurface = IfcReinforcingBarSurfaceEnum.TEXTURED;
                });
                parts.Add(made);
                WriteQuantities(made, BaseQuantities.Bar(bar.Diameter, length));
                if (shape == "00") continue;
                var key = (bar.Size, shape, dims);
                if (!typed.TryGetValue(key, out var kind))
                {
                    var type = New<Xbim.Ifc4.StructuralElementsDomain.IfcReinforcingBarType>(t =>
                    {
                        t.GlobalId = IfcGloballyUniqueId.ConvertToBase64(Derived(member.Id, $"bar type {bar.Size} {shape} {dims.A} {dims.B} {dims.C} {dims.D} {dims.E}", 0));
                        t.Name = $"{bar.Size} shape {shape}";
                        t.PredefinedType = bar.Link ? IfcReinforcingBarTypeEnum.LIGATURE : IfcReinforcingBarTypeEnum.MAIN;
                        t.NominalDiameter = bar.Diameter;
                        t.CrossSectionArea = Math.PI * bar.Diameter * bar.Diameter / 4 / 1e6;
                        t.BarLength = Math.Round(length);
                        t.BarSurface = IfcReinforcingBarSurfaceEnum.TEXTURED;
                        t.BendingShapeCode = shape;
                        foreach (var value in new[] { dims.A, dims.B, dims.C, dims.D, dims.E }.Where(value => value > 0))
                            t.BendingParameters.Add(new IfcLengthMeasure(value));
                    });
                    typed[key] = kind = (type, new List<IfcObject>());
                }

                kind.Bars.Add(made);
            }

            Aggregate(host, parts);
            var typing = 0;
            foreach (var (type, members) in typed.Values)
                New<IfcRelDefinesByType>(relation =>
                {
                    relation.GlobalId = IfcGloballyUniqueId.ConvertToBase64(Derived(member.Id, "bar typing", typing++));
                    relation.RelatingType = type;
                    relation.RelatedObjects.AddRange(members);
                });
        }

        private void ExportBeam(Beam beam)
        {
            if (Beams.Mesh(_document, beam) is not { } mesh) return;
            if (beam.Usage == BeamUsage.Brace)
            {
                ExportBrace(beam, mesh);
                return;
            }

            var type = Beams.TypeOf(_document, beam);
            var storey = StoreyOf(beam);
            var storeyElevation = _document.FindLevel(beam.LevelId)?.Elevation ?? 0;
            var product = New<IfcBeam>(b =>
            {
                b.GlobalId = beam.Id.ToIfc();
                b.Name = type.Name;
                b.Tag = beam.Mark;
                b.PredefinedType = beam.Usage switch
                {
                    BeamUsage.Joist => IfcBeamTypeEnum.JOIST,
                    BeamUsage.Lintel => IfcBeamTypeEnum.LINTEL,
                    BeamUsage.Purlin => IfcBeamTypeEnum.USERDEFINED,
                    _ => IfcBeamTypeEnum.BEAM
                };
                if (beam.Usage == BeamUsage.Purlin) b.ObjectType = "PURLIN";
                b.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = storey?.ObjectPlacement;
                    placement.RelativePlacement = Placement(Point3D(0, 0, 0));
                });
                b.Representation = TessellatedBody(new[] { mesh }, storeyElevation);
            });
            Contain(beam, product);
            MadeOfNamed(product, StructuralMaterial(type.Material), type.MaterialId);
            ExportBars(beam, product, storeyElevation, () => New<IfcLocalPlacement>(placement =>
            {
                placement.PlacementRelTo = storey?.ObjectPlacement;
                placement.RelativePlacement = Placement(Point3D(0, 0, 0));
            }));

            var rise = Beams.Top(_document, beam, 1) - Beams.Top(_document, beam, 0);
            WriteSet(product, "Pset_BeamCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = new IfcIdentifier(type.Name),
                ["Span"] = new IfcPositiveLengthMeasure(Math.Max(1, beam.Length)),
                ["Slope"] = new IfcPlaneAngleMeasure(Math.Atan2(rise, Math.Max(1, beam.Length))),
                ["LoadBearing"] = new IfcBoolean(true),
                ["IsExternal"] = new IfcBoolean(false)
            });
            WriteSet(product, "Beam", new Dictionary<string, IfcValue?>
            {
                ["Section"] = new IfcLabel(EnumText.Humanise(type.Section)),
                ["Material"] = new IfcLabel(EnumText.Humanise(type.Material)),
                ["Depth"] = new IfcPositiveLengthMeasure(type.Depth),
                ["Width"] = new IfcPositiveLengthMeasure(type.Width),
                ["MassPerMetre"] = new IfcReal(Math.Round(type.MassPerMetre, 1)),
                ["Clearances"] = new IfcText(Beams.Verdict(_document, beam))
            });
        }

        /// <summary>
        /// A brace as an IfcMember, a BRACE: load-bearing, its slope and length along it, its section, material and weight, and how slender it is (round 234).
        /// </summary>
        private void ExportBrace(Beam brace, Mesh3D mesh)
        {
            var type = Beams.TypeOf(_document, brace);
            var storey = StoreyOf(brace);
            var storeyElevation = _document.FindLevel(brace.LevelId)?.Elevation ?? 0;
            var product = New<IfcMember>(m =>
            {
                m.GlobalId = brace.Id.ToIfc();
                m.Name = type.Name;
                m.Tag = brace.Mark;
                m.PredefinedType = IfcMemberTypeEnum.BRACE;
                m.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = storey?.ObjectPlacement;
                    placement.RelativePlacement = Placement(Point3D(0, 0, 0));
                });
                m.Representation = TessellatedBody(new[] { mesh }, storeyElevation);
            });
            Contain(brace, product);
            MadeOfNamed(product, StructuralMaterial(type.Material), type.MaterialId);

            var rise = Beams.Line(_document, brace, 1) - Beams.Line(_document, brace, 0);
            WriteSet(product, "Pset_MemberCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = new IfcIdentifier(type.Name),
                ["Span"] = new IfcPositiveLengthMeasure(Math.Max(1, Beams.TrueLength(_document, brace))),
                ["Slope"] = new IfcPlaneAngleMeasure(Math.Atan2(rise, Math.Max(1, brace.Length))),
                ["LoadBearing"] = new IfcBoolean(true),
                ["IsExternal"] = new IfcBoolean(false)
            });
            WriteSet(product, "Brace", new Dictionary<string, IfcValue?>
            {
                ["Section"] = new IfcLabel(EnumText.Humanise(type.Section)),
                ["Material"] = new IfcLabel(EnumText.Humanise(type.Material)),
                ["Width"] = new IfcPositiveLengthMeasure(type.Width),
                ["Depth"] = new IfcPositiveLengthMeasure(type.Depth),
                ["WallThickness"] = type.WallThickness > 0 ? new IfcPositiveLengthMeasure(type.WallThickness) : null,
                ["MassPerMetre"] = new IfcReal(Math.Round(type.MassPerMetre, 1)),
                ["Slenderness"] = new IfcReal(Math.Round(Beams.Slenderness(_document, brace))),
                ["Clearances"] = new IfcText(Beams.Verdict(_document, brace))
            });
        }

        /// <summary>
        /// A chimney as an IfcChimney, all of it as one body, with the height its rule asks for,
        /// how many flues it draws, its fire rating and its EN 1443 designation.
        /// </summary>
        private void ExportChimney(Chimney chimney)
        {
            var meshes = Chimneys.Meshes(_document, chimney);
            if (meshes.Count == 0) return;

            var type = Chimneys.TypeOf(_document, chimney);
            var storey = StoreyOf(chimney);
            var storeyElevation = _document.FindLevel(chimney.LevelId)?.Elevation ?? 0;
            var product = New<IfcChimney>(c =>
            {
                c.GlobalId = chimney.Id.ToIfc();
                c.Name = type.Name;
                c.ObjectType = EnumText.Humanise(type.Construction);
                c.Tag = chimney.Mark;
                c.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = storey?.ObjectPlacement;
                    placement.RelativePlacement = Placement(Point3D(0, 0, 0));
                });
                c.Representation = TessellatedBody(meshes, storeyElevation);
            });
            Contain(chimney, product);

            WriteSet(product, "Pset_ChimneyCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = string.IsNullOrEmpty(type.TypeMark) ? null : new IfcIdentifier(type.TypeMark),
                ["NumberOfDrafts"] = type.HasFlue ? new IfcCountMeasure(chimney.Flues) : null,
                ["FireRating"] = string.IsNullOrEmpty(type.FireRating) ? null : new IfcLabel(type.FireRating),
                ["IsExternal"] = new IfcBoolean(Chimneys.HighestContact(_document, chimney) is not null)
            });
            WriteSet(product, "Chimney", new Dictionary<string, IfcValue?>
            {
                ["Construction"] = new IfcLabel(EnumText.Humanise(type.Construction)),
                ["Flues"] = new IfcInteger(chimney.Flues),
                ["FlueInternalDiameter"] = type.HasFlue ? new IfcPositiveLengthMeasure(type.FlueDiameter) : null,
                ["Designation"] = new IfcLabel(type.Designation),
                ["ClearanceToCombustibles"] = new IfcLengthMeasure(type.ClearanceToCombustibles),
                ["AtItsFoot"] = new IfcLabel(EnumText.Humanise(chimney.Fireplace)),
                ["HeightRule"] = new IfcLabel(chimney.Rule == ChimneyRule.ThreeTwoTen ? "US 3-2-10" : "Approved Document J"),
                ["Height"] = new IfcLengthMeasure(Chimneys.Top(_document, chimney) - Chimneys.Foot(_document, chimney))
            });
        }

        /// <summary>What a component goes out of IFC as.</summary>
        internal enum ComponentClass { Furniture, Sanitary, Appliance, Light, Heater, Outlet, Switch, Planting, Fan, Sensor, Alarm, Board, Control, Boiler, Tank, Valve, Meter, Chamber, AirValve, HeatPump, HeatRecovery, AirTerminal, ExtractUnit, Sprinkler, Gully, Pump, Transport, AudioVisual, Communications, Chiller, FanCoil, CooledBeam, AirHandler, AirTerminalBox, HeatExchanger, Proxy }

        /// <summary>
        /// What a component is in IFC: a fridge, cooker, dishwasher or washing machine an
        /// appliance and a sink a sanitary fitting, whatever category they were put in; otherwise
        /// as its category says.
        /// </summary>
        internal static ComponentClass ClassOf(ComponentType type) => type.Form switch
        {
            ComponentForm.Fridge or ComponentForm.Cooker or ComponentForm.Dishwasher or ComponentForm.WashingMachine
                or ComponentForm.TumbleDryer or ComponentForm.CookerHood or ComponentForm.HandDryer => ComponentClass.Appliance,
            ComponentForm.Sink or ComponentForm.Shower or ComponentForm.Urinal => ComponentClass.Sanitary,
            ComponentForm.Radiator or ComponentForm.TowelRail or ComponentForm.UnderfloorHeating or ComponentForm.GasFire => ComponentClass.Heater,
            ComponentForm.HeatPump => ComponentClass.HeatPump,
            ComponentForm.HeatRecoveryUnit => ComponentClass.HeatRecovery,
            ComponentForm.Chiller => ComponentClass.Chiller,
            ComponentForm.FanCoilUnit => ComponentClass.FanCoil,
            ComponentForm.ChilledBeam => ComponentClass.CooledBeam,
            ComponentForm.AirHandlingUnit => ComponentClass.AirHandler,
            ComponentForm.VavBox => ComponentClass.AirTerminalBox,
            ComponentForm.SupplyTerminal or ComponentForm.ExtractTerminal or ComponentForm.ReturnTerminal or ComponentForm.OutsideTerminal or ComponentForm.BackgroundVentilator or ComponentForm.SmokeOutlet => ComponentClass.AirTerminal,
            ComponentForm.ExtractUnit => ComponentClass.ExtractUnit,
            ComponentForm.DuctSmokeDetector => ComponentClass.Sensor,
            ComponentForm.Socket or ComponentForm.ShaverSocket or ComponentForm.EvChargePoint => ComponentClass.Outlet,
            ComponentForm.Switch => ComponentClass.Switch,
            ComponentForm.ExtractFan => ComponentClass.Fan,
            ComponentForm.SmokeAlarm or ComponentForm.HeatAlarm or ComponentForm.CarbonMonoxideAlarm or ComponentForm.SmokeDetector or ComponentForm.HeatDetector => ComponentClass.Sensor,
            ComponentForm.AssistanceAlarm or ComponentForm.FireAlarmCallPoint or ComponentForm.FireAlarmSounder or ComponentForm.VisualAlarm => ComponentClass.Alarm,
            ComponentForm.FireAlarmPanel => ComponentClass.Control,
            ComponentForm.Lift or ComponentForm.LiftingPlatform => ComponentClass.Transport,
            ComponentForm.HearingLoop => ComponentClass.AudioVisual,
            ComponentForm.NetworkTerminationPoint or ComponentForm.CommsAccessPoint => ComponentClass.Communications,
            ComponentForm.AudienceSeat or ComponentForm.ServiceCounter => ComponentClass.Furniture,
            ComponentForm.ConsumerUnit => ComponentClass.Board,
            ComponentForm.Thermostat => ComponentClass.Control,
            ComponentForm.Boiler => ComponentClass.Boiler,
            ComponentForm.HeatInterfaceUnit => ComponentClass.HeatExchanger,
            ComponentForm.HotWaterCylinder or ComponentForm.OilTank or ComponentForm.LpgTank or ComponentForm.LpgCylinders => ComponentClass.Tank,
            ComponentForm.StopValve or ComponentForm.SprinklerValve => ComponentClass.Valve,
            ComponentForm.Sprinkler or ComponentForm.FireMainInlet or ComponentForm.FireMainOutlet or ComponentForm.FireHydrant => ComponentClass.Sprinkler,
            ComponentForm.GasMeter => ComponentClass.Meter,
            ComponentForm.DrainAccess or ComponentForm.FoulOutfall or ComponentForm.SurfaceWaterOutfall or ComponentForm.Soakaway => ComponentClass.Chamber,
            ComponentForm.AirAdmittanceValve => ComponentClass.AirValve,
            ComponentForm.Gully => ComponentClass.Gully,
            ComponentForm.PumpingStation => ComponentClass.Pump,
            _ => type.Kind switch
            {
                BuiltInCategory.Furniture or BuiltInCategory.Casework => ComponentClass.Furniture,
                BuiltInCategory.PlumbingFixtures => ComponentClass.Sanitary,
                BuiltInCategory.LightingFixtures => ComponentClass.Light,
                BuiltInCategory.Planting => ComponentClass.Planting,
                _ => ComponentClass.Proxy
            }
        };

        /// <summary>
        /// A component as what it is: furniture and kitchen units as IfcFurniture - a chair, a
        /// table, a desk, a bed, a sofa, shelving - sanitary fittings as IfcSanitaryTerminal - a WC
        /// pan, a wash-hand basin, a bath, a sink - kitchen appliances as IfcElectricAppliance - a
        /// fridge or fridge-freezer, a cooker, a dishwasher, a washing machine - and lights as
        /// IfcLightFixture; a tree or a shrub as an IfcGeographicElement, as IFC4 has a tree;
        /// anything else as a proxy. Its body as the 3D view builds it,
        /// its size, and the room it is in.
        /// </summary>
        private void ExportComponent(Component component)
        {
            if (_document.FindType<ComponentType>(component.TypeId) is not { } type) return;

            var meshes = ModelMeshBuilder.BuildComponent(_document, component);
            if (meshes.Count == 0) return;

            var exported = ClassOf(type);
            IfcElement product = exported switch
            {
                ComponentClass.Furniture => ComponentProduct<IfcFurniture>(component, type, meshes, furniture =>
                    furniture.PredefinedType = type.Form switch
                    {
                        ComponentForm.Chair or ComponentForm.Armchair or ComponentForm.AudienceSeat => IfcFurnitureTypeEnum.CHAIR,
                        ComponentForm.Table or ComponentForm.CoffeeTable or ComponentForm.RoundTable => IfcFurnitureTypeEnum.TABLE,
                        ComponentForm.Desk => IfcFurnitureTypeEnum.DESK,
                        ComponentForm.Bed or ComponentForm.BunkBed or ComponentForm.Cot => IfcFurnitureTypeEnum.BED,
                        ComponentForm.Sofa or ComponentForm.CornerSofa => IfcFurnitureTypeEnum.SOFA,
                        ComponentForm.Shelving => IfcFurnitureTypeEnum.SHELF,
                        _ => IfcFurnitureTypeEnum.USERDEFINED
                    }),
                ComponentClass.Sanitary => ComponentProduct<IfcSanitaryTerminal>(component, type, meshes, sanitary =>
                    sanitary.PredefinedType = type.Form switch
                    {
                        ComponentForm.Toilet or ComponentForm.WallHungToilet => IfcSanitaryTerminalTypeEnum.TOILETPAN,
                        ComponentForm.Basin => IfcSanitaryTerminalTypeEnum.WASHHANDBASIN,
                        ComponentForm.Bath => IfcSanitaryTerminalTypeEnum.BATH,
                        ComponentForm.Sink => IfcSanitaryTerminalTypeEnum.SINK,
                        ComponentForm.Shower => IfcSanitaryTerminalTypeEnum.SHOWER,
                        ComponentForm.Urinal => IfcSanitaryTerminalTypeEnum.URINAL,
                        _ => IfcSanitaryTerminalTypeEnum.USERDEFINED
                    }),
                ComponentClass.Appliance => ComponentProduct<IfcElectricAppliance>(component, type, meshes, appliance =>
                {
                    appliance.PredefinedType = type.Form switch
                    {
                        ComponentForm.Fridge => type.Height > 1200 ? IfcElectricApplianceTypeEnum.FRIDGE_FREEZER : IfcElectricApplianceTypeEnum.REFRIGERATOR,
                        ComponentForm.Cooker when !type.BurnsGas => IfcElectricApplianceTypeEnum.ELECTRICCOOKER,
                        ComponentForm.Dishwasher => IfcElectricApplianceTypeEnum.DISHWASHER,
                        ComponentForm.WashingMachine => IfcElectricApplianceTypeEnum.WASHINGMACHINE,
                        ComponentForm.TumbleDryer => IfcElectricApplianceTypeEnum.TUMBLEDRYER,
                        ComponentForm.HandDryer => IfcElectricApplianceTypeEnum.HANDDRYER,
                        _ => IfcElectricApplianceTypeEnum.USERDEFINED
                    };
                    // A gas cooker is no electric cooker, as IFC4 has one: an appliance of its own kind.
                    if (type.Form == ComponentForm.Cooker && type.BurnsGas) appliance.ObjectType = "Gas cooker";
                }),
                ComponentClass.Light => ComponentProduct<IfcLightFixture>(component, type, meshes, light =>
                    light.PredefinedType = type.Form is ComponentForm.EmergencyLight or ComponentForm.ExitSign ? IfcLightFixtureTypeEnum.SECURITYLIGHTING : IfcLightFixtureTypeEnum.POINTSOURCE),
                ComponentClass.Heater => ComponentProduct<IfcSpaceHeater>(component, type, meshes, heater =>
                {
                    heater.PredefinedType = type.Form is ComponentForm.UnderfloorHeating or ComponentForm.GasFire ? IfcSpaceHeaterTypeEnum.USERDEFINED : IfcSpaceHeaterTypeEnum.RADIATOR;
                    if (type.Form == ComponentForm.UnderfloorHeating) heater.ObjectType = "Underfloor heating";
                    if (type.Form == ComponentForm.GasFire) heater.ObjectType = "Gas fire";
                }),
                ComponentClass.HeatPump => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcUnitaryEquipment>(component, type, meshes, unit =>
                {
                    unit.PredefinedType = Xbim.Ifc4.Interfaces.IfcUnitaryEquipmentTypeEnum.USERDEFINED;
                    unit.ObjectType = "Air source heat pump";
                }),
                ComponentClass.HeatRecovery => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcAirToAirHeatRecovery>(component, type, meshes, unit =>
                    unit.PredefinedType = Xbim.Ifc4.Interfaces.IfcAirToAirHeatRecoveryTypeEnum.FIXEDPLATECOUNTERFLOWEXCHANGER),
                // A chiller by how it rejects its heat; an absorption one, which IFC4 has no value for, named.
                ComponentClass.Chiller => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcChiller>(component, type, meshes, chiller =>
                {
                    chiller.PredefinedType = type.ChillerKind switch
                    {
                        ChillerKind.AirCooled => Xbim.Ifc4.Interfaces.IfcChillerTypeEnum.AIRCOOLED,
                        ChillerKind.WaterCooled => Xbim.Ifc4.Interfaces.IfcChillerTypeEnum.WATERCOOLED,
                        _ => Xbim.Ifc4.Interfaces.IfcChillerTypeEnum.USERDEFINED
                    };
                    if (type.ChillerKind == ChillerKind.Absorption) chiller.ObjectType = "Absorption chiller";
                }),
                // IFC4 has no fan coil of its own: a unitary equipment, named.
                ComponentClass.FanCoil => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcUnitaryEquipment>(component, type, meshes, unit =>
                {
                    unit.PredefinedType = Xbim.Ifc4.Interfaces.IfcUnitaryEquipmentTypeEnum.USERDEFINED;
                    unit.ObjectType = "Fan coil unit";
                }),
                ComponentClass.AirHandler => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcUnitaryEquipment>(component, type, meshes, unit =>
                    unit.PredefinedType = Xbim.Ifc4.Interfaces.IfcUnitaryEquipmentTypeEnum.AIRHANDLER),
                // A VAV box: its air varied by its damper, read by its controller whatever the duct's pressure.
                ComponentClass.AirTerminalBox => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcAirTerminalBox>(component, type, meshes, box =>
                    box.PredefinedType = Xbim.Ifc4.Interfaces.IfcAirTerminalBoxTypeEnum.VARIABLEFLOWPRESSUREINDEPENDANT),
                ComponentClass.CooledBeam => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcCooledBeam>(component, type, meshes, beam =>
                    beam.PredefinedType = type.Airflow > 0 ? Xbim.Ifc4.Interfaces.IfcCooledBeamTypeEnum.ACTIVE : Xbim.Ifc4.Interfaces.IfcCooledBeamTypeEnum.PASSIVE),
                ComponentClass.AirTerminal => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcAirTerminal>(component, type, meshes, terminal =>
                {
                    terminal.PredefinedType = type.Form switch
                    {
                        ComponentForm.OutsideTerminal or ComponentForm.SmokeOutlet => Xbim.Ifc4.Interfaces.IfcAirTerminalTypeEnum.LOUVRE,
                        ComponentForm.BackgroundVentilator => Xbim.Ifc4.Interfaces.IfcAirTerminalTypeEnum.USERDEFINED,
                        ComponentForm.ReturnTerminal => Xbim.Ifc4.Interfaces.IfcAirTerminalTypeEnum.GRILLE,
                        _ => Xbim.Ifc4.Interfaces.IfcAirTerminalTypeEnum.DIFFUSER
                    };
                    if (type.Form == ComponentForm.BackgroundVentilator) terminal.ObjectType = "Background ventilator";
                    if (type.Form == ComponentForm.SmokeOutlet) terminal.ObjectType = "Basement smoke outlet";
                }),
                ComponentClass.ExtractUnit => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcUnitaryEquipment>(component, type, meshes, unit =>
                {
                    unit.PredefinedType = Xbim.Ifc4.Interfaces.IfcUnitaryEquipmentTypeEnum.USERDEFINED;
                    unit.ObjectType = "Mechanical extract unit";
                }),
                ComponentClass.Outlet => ComponentProduct<IfcOutlet>(component, type, meshes, outlet =>
                {
                    outlet.PredefinedType = type.Form == ComponentForm.EvChargePoint ? IfcOutletTypeEnum.USERDEFINED : IfcOutletTypeEnum.POWEROUTLET;
                    if (type.Form == ComponentForm.EvChargePoint) outlet.ObjectType = "Electric vehicle charge point";
                }),
                ComponentClass.Switch => ComponentProduct<IfcSwitchingDevice>(component, type, meshes, device =>
                    device.PredefinedType = IfcSwitchingDeviceTypeEnum.TOGGLESWITCH),
                ComponentClass.Planting => ComponentProduct<Xbim.Ifc4.ProductExtension.IfcGeographicElement>(component, type, meshes, planting =>
                    planting.PredefinedType = Xbim.Ifc4.Interfaces.IfcGeographicElementTypeEnum.USERDEFINED),
                ComponentClass.Fan => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcFan>(component, type, meshes, fan =>
                    fan.PredefinedType = Xbim.Ifc4.Interfaces.IfcFanTypeEnum.PROPELLORAXIAL),
                ComponentClass.Sensor => ComponentProduct<Xbim.Ifc4.BuildingControlsDomain.IfcSensor>(component, type, meshes, sensor =>
                    sensor.PredefinedType = type.Form switch
                    {
                        ComponentForm.HeatAlarm or ComponentForm.HeatDetector => Xbim.Ifc4.Interfaces.IfcSensorTypeEnum.HEATSENSOR,
                        ComponentForm.CarbonMonoxideAlarm => Xbim.Ifc4.Interfaces.IfcSensorTypeEnum.COSENSOR,
                        _ => Xbim.Ifc4.Interfaces.IfcSensorTypeEnum.SMOKESENSOR
                    }),
                ComponentClass.Alarm => ComponentProduct<Xbim.Ifc4.BuildingControlsDomain.IfcAlarm>(component, type, meshes, alarm =>
                    alarm.PredefinedType = type.Form switch
                    {
                        ComponentForm.FireAlarmCallPoint => Xbim.Ifc4.Interfaces.IfcAlarmTypeEnum.BREAKGLASSBUTTON,
                        ComponentForm.FireAlarmSounder => Xbim.Ifc4.Interfaces.IfcAlarmTypeEnum.SIREN,
                        ComponentForm.VisualAlarm => Xbim.Ifc4.Interfaces.IfcAlarmTypeEnum.LIGHT,
                        _ => Xbim.Ifc4.Interfaces.IfcAlarmTypeEnum.MANUALPULLBOX
                    }),
                ComponentClass.Board => ComponentProduct<Xbim.Ifc4.ElectricalDomain.IfcElectricDistributionBoard>(component, type, meshes, board =>
                    board.PredefinedType = Xbim.Ifc4.Interfaces.IfcElectricDistributionBoardTypeEnum.CONSUMERUNIT),
                ComponentClass.Control => ComponentProduct<Xbim.Ifc4.BuildingControlsDomain.IfcUnitaryControlElement>(component, type, meshes, control =>
                    control.PredefinedType = type.Form == ComponentForm.FireAlarmPanel
                        ? Xbim.Ifc4.Interfaces.IfcUnitaryControlElementTypeEnum.ALARMPANEL
                        : Xbim.Ifc4.Interfaces.IfcUnitaryControlElementTypeEnum.THERMOSTAT),
                ComponentClass.Boiler => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcBoiler>(component, type, meshes, boiler =>
                    boiler.PredefinedType = Xbim.Ifc4.Interfaces.IfcBoilerTypeEnum.WATER),
                // A heat interface unit: its plate heat exchanger between the network and the home's hot water (round 258).
                ComponentClass.HeatExchanger => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcHeatExchanger>(component, type, meshes, exchanger =>
                {
                    exchanger.PredefinedType = Xbim.Ifc4.Interfaces.IfcHeatExchangerTypeEnum.PLATE;
                    exchanger.ObjectType = "Heat interface unit";
                }),
                ComponentClass.Tank => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcTank>(component, type, meshes, tank =>
                    tank.PredefinedType = type.Form is ComponentForm.LpgTank or ComponentForm.LpgCylinders ? Xbim.Ifc4.Interfaces.IfcTankTypeEnum.PRESSUREVESSEL : Xbim.Ifc4.Interfaces.IfcTankTypeEnum.STORAGE),
                ComponentClass.Valve => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcValve>(component, type, meshes, valve =>
                    valve.PredefinedType = type.Form == ComponentForm.SprinklerValve ? Xbim.Ifc4.Interfaces.IfcValveTypeEnum.ISOLATING : Xbim.Ifc4.Interfaces.IfcValveTypeEnum.STOPCOCK),
                ComponentClass.Sprinkler => ComponentProduct<IfcFireSuppressionTerminal>(component, type, meshes, sprinkler =>
                    sprinkler.PredefinedType = type.Form switch
                    {
                        ComponentForm.FireMainInlet => IfcFireSuppressionTerminalTypeEnum.BREECHINGINLET,
                        ComponentForm.FireMainOutlet or ComponentForm.FireHydrant => IfcFireSuppressionTerminalTypeEnum.FIREHYDRANT,
                        _ => IfcFireSuppressionTerminalTypeEnum.SPRINKLER
                    }),
                ComponentClass.Meter => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcFlowMeter>(component, type, meshes, meter =>
                    meter.PredefinedType = Xbim.Ifc4.Interfaces.IfcFlowMeterTypeEnum.GASMETER),
                ComponentClass.Chamber => ComponentProduct<Xbim.Ifc4.SharedBldgServiceElements.IfcDistributionChamberElement>(component, type, meshes, chamber =>
                {
                    chamber.PredefinedType = type.Form switch
                    {
                        ComponentForm.Soakaway => Xbim.Ifc4.Interfaces.IfcDistributionChamberElementTypeEnum.SUMP,
                        ComponentForm.DrainAccess when type.Access == DrainAccessKind.Manhole => Xbim.Ifc4.Interfaces.IfcDistributionChamberElementTypeEnum.MANHOLE,
                        ComponentForm.DrainAccess when type.Access == DrainAccessKind.InspectionChamber => Xbim.Ifc4.Interfaces.IfcDistributionChamberElementTypeEnum.INSPECTIONCHAMBER,
                        ComponentForm.DrainAccess => Xbim.Ifc4.Interfaces.IfcDistributionChamberElementTypeEnum.INSPECTIONPIT,
                        _ => Xbim.Ifc4.Interfaces.IfcDistributionChamberElementTypeEnum.USERDEFINED
                    };
                    if (chamber.PredefinedType == Xbim.Ifc4.Interfaces.IfcDistributionChamberElementTypeEnum.USERDEFINED) chamber.ObjectType = "Outfall";
                }),
                ComponentClass.AirValve => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcValve>(component, type, meshes, valve =>
                    valve.PredefinedType = Xbim.Ifc4.Interfaces.IfcValveTypeEnum.AIRRELEASE),
                ComponentClass.Gully => ComponentProduct<IfcWasteTerminal>(component, type, meshes, gully =>
                    gully.PredefinedType = Xbim.Ifc4.Interfaces.IfcWasteTerminalTypeEnum.GULLYTRAP),
                ComponentClass.Pump => ComponentProduct<Xbim.Ifc4.HvacDomain.IfcPump>(component, type, meshes, pump =>
                    pump.PredefinedType = Xbim.Ifc4.Interfaces.IfcPumpTypeEnum.SUMPPUMP),
                ComponentClass.AudioVisual => ComponentProduct<Xbim.Ifc4.ElectricalDomain.IfcAudioVisualAppliance>(component, type, meshes, loop =>
                {
                    loop.PredefinedType = Xbim.Ifc4.Interfaces.IfcAudioVisualApplianceTypeEnum.AMPLIFIER;
                    loop.ObjectType = "Hearing enhancement system";
                }),
                ComponentClass.Communications => ComponentProduct<Xbim.Ifc4.ElectricalDomain.IfcCommunicationsAppliance>(component, type, meshes, comms =>
                {
                    comms.PredefinedType = type.Form == ComponentForm.NetworkTerminationPoint ? Xbim.Ifc4.Interfaces.IfcCommunicationsApplianceTypeEnum.MODEM : Xbim.Ifc4.Interfaces.IfcCommunicationsApplianceTypeEnum.USERDEFINED;
                    comms.ObjectType = type.Form == ComponentForm.NetworkTerminationPoint ? "Network termination point" : "Access point for electronic communications networks";
                }),
                ComponentClass.Transport => ComponentProduct<Xbim.Ifc4.ProductExtension.IfcTransportElement>(component, type, meshes, lift =>
                {
                    lift.PredefinedType = type.Form == ComponentForm.Lift ? Xbim.Ifc4.Interfaces.IfcTransportElementTypeEnum.ELEVATOR : Xbim.Ifc4.Interfaces.IfcTransportElementTypeEnum.USERDEFINED;
                    if (type.Form == ComponentForm.LiftingPlatform) lift.ObjectType = "Lifting platform";
                }),
                _ => ComponentProduct<IfcBuildingElementProxy>(component, type, meshes, _ => { })
            };

            // The type's common set, as the IFC property set for its kind names it.
            var common = exported switch
            {
                ComponentClass.Furniture => "Pset_FurnitureTypeCommon",
                ComponentClass.Sanitary => "Pset_SanitaryTerminalTypeCommon",
                ComponentClass.Appliance => "Pset_ElectricApplianceTypeCommon",
                ComponentClass.Light => "Pset_LightFixtureTypeCommon",
                ComponentClass.Heater => "Pset_SpaceHeaterTypeCommon",
                ComponentClass.Outlet => "Pset_OutletTypeCommon",
                ComponentClass.Switch => "Pset_SwitchingDeviceTypeCommon",
                ComponentClass.Planting => "Pset_GeographicElementCommon",
                ComponentClass.Fan => "Pset_FanTypeCommon",
                ComponentClass.Sensor => "Pset_SensorTypeCommon",
                ComponentClass.Alarm => "Pset_AlarmTypeCommon",
                ComponentClass.Board => "Pset_ElectricDistributionBoardTypeCommon",
                ComponentClass.Control => "Pset_UnitaryControlElementTypeCommon",
                ComponentClass.Boiler => "Pset_BoilerTypeCommon",
                ComponentClass.Tank => "Pset_TankTypeCommon",
                ComponentClass.Valve => "Pset_ValveTypeCommon",
                ComponentClass.Meter => "Pset_FlowMeterTypeCommon",
                ComponentClass.Chamber => "Pset_DistributionChamberElementCommon",
                ComponentClass.Transport => "Pset_TransportElementCommon",
                ComponentClass.AudioVisual => "Pset_AudioVisualApplianceTypeCommon",
                ComponentClass.Communications => "Pset_CommunicationsApplianceTypeCommon",
                ComponentClass.AirValve => "Pset_ValveTypeCommon",
                ComponentClass.Gully => "Pset_WasteTerminalTypeCommon",
                ComponentClass.Pump => "Pset_PumpTypeCommon",
                ComponentClass.HeatPump or ComponentClass.ExtractUnit or ComponentClass.FanCoil or ComponentClass.AirHandler => "Pset_UnitaryEquipmentTypeCommon",
                ComponentClass.AirTerminalBox => "Pset_AirTerminalBoxTypeCommon",
                ComponentClass.HeatRecovery => "Pset_AirToAirHeatRecoveryTypeCommon",
                ComponentClass.Chiller => "Pset_ChillerTypeCommon",
                ComponentClass.HeatExchanger => "Pset_HeatExchangerTypeCommon",
                ComponentClass.CooledBeam => "Pset_CooledBeamTypeCommon",
                ComponentClass.AirTerminal => "Pset_AirTerminalTypeCommon",
                ComponentClass.Sprinkler => "Pset_FireSuppressionTerminalTypeCommon",
                _ => "Pset_BuildingElementProxyCommon"
            };
            // Its size in its common set only where the set has one - furniture's; otherwise with its own (2026-12-04 audit: in every
            // common set, where they were names the standard set does not have).
            var furniture = common == "Pset_FurnitureTypeCommon";
            WriteSet((IfcObject)product, common, new Dictionary<string, IfcValue?>
            {
                ["Reference"] = string.IsNullOrEmpty(type.TypeMark) ? null : new IfcIdentifier(type.TypeMark),
                ["NominalLength"] = furniture ? new IfcPositiveLengthMeasure(type.Width) : null,
                ["NominalDepth"] = furniture ? new IfcPositiveLengthMeasure(type.Depth) : null,
                ["NominalHeight"] = furniture ? new IfcPositiveLengthMeasure(type.Height) : null,
                ["IsBuiltIn"] = exported == ComponentClass.Furniture && type.Kind == BuiltInCategory.Casework ? new IfcBoolean(true) : null,
                ["OutputCapacity"] = exported == ComponentClass.Heater && type.HeatOutput > 0 ? new IfcPowerMeasure(type.HeatOutput) : null,
                ["NominalCapacity"] = exported == ComponentClass.Chiller && type.CoolingOutput > 0 ? new IfcPowerMeasure(type.CoolingOutput) : null,
                ["NominalCoolingCapacity"] = exported == ComponentClass.CooledBeam && type.CoolingOutput > 0 ? new IfcPowerMeasure(type.CoolingOutput) : null,
                ["HasFan"] = exported == ComponentClass.AirTerminalBox ? new IfcBoolean(type.SpecificFanPower > 0) : null,
                ["ReheatType"] = exported == ComponentClass.AirTerminalBox ? new IfcLabel(type.HeatOutput > 0 ? "WATERCOILREHEAT" : "NONE") : null
            });

            WriteSet((IfcObject)product, "Component", new Dictionary<string, IfcValue?>
            {
                ["Category"] = new IfcLabel(EnumText.Humanise(type.Kind)),
                ["Width"] = furniture ? null : new IfcPositiveLengthMeasure(type.Width),
                ["Depth"] = furniture ? null : new IfcPositiveLengthMeasure(type.Depth),
                ["Height"] = furniture ? null : new IfcPositiveLengthMeasure(type.Height),
                ["Room"] = RoomsOf.Containing(_document, component.LevelId, component.Location) is { } room ? new IfcLabel(RoomsOf.Label(room)) : null,
                ["Material"] = _document.FindMaterial(type.MaterialId) is { } material ? new IfcLabel(material.Name) : null,
                ["Cost"] = type.Cost > 0 ? new IfcMonetaryMeasure((double)type.Cost) : null
            });
        }

        /// <summary>One component as a product of a kind, placed on its storey with its body - what its kind adds set by the caller.</summary>
        private T ComponentProduct<T>(Component component, ComponentType type, IReadOnlyList<Mesh3D> meshes, Action<T> kind)
            where T : IfcElement, IInstantiableEntity
        {
            var storey = StoreyOf(component);
            var storeyElevation = _document.FindLevel(component.LevelId)?.Elevation ?? 0;

            // Placed where it stands, turned as it is, its shape in its own frame: so a receiving
            // application knows where and which way each one is, not only what it looks like.
            var turn = component.Rotation * Math.PI / 180;
            var (cos, sin) = (Math.Cos(turn), Math.Sin(turn));
            var origin = component.Location;
            var product = New<T>(element =>
            {
                element.GlobalId = component.Id.ToIfc();
                element.Name = type.Name;
                element.ObjectType = EnumText.Humanise(type.Form);
                element.Tag = component.Mark;
                element.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = storey?.ObjectPlacement;
                    placement.RelativePlacement = New<IfcAxis2Placement3D>(axis =>
                    {
                        axis.Location = Point3D(origin.X, origin.Y, 0);
                        axis.Axis = Direction(0, 0, 1);
                        axis.RefDirection = Direction(cos, sin, 0);
                    });
                });
                element.Representation = TessellatedBody(meshes, point =>
                {
                    var (dx, dy) = (point.X - origin.X, point.Y - origin.Y);
                    return new BIMDesigner.Core.Geometry.Point3D(dx * cos + dy * sin, -dx * sin + dy * cos, point.Z - storeyElevation);
                });
                kind(element);
            });

            Contain(component, product);
            MadeOf(product, type);
            return product;
        }

        private readonly Dictionary<string, IfcRelAssociatesMaterial> _madeOf = new();

        /// <summary>
        /// A product associated with what it is made of by name (2026-12-04 audit: beams, columns, doors, windows, stairs, railings and the services' runs
        /// went out with no material): the project's material of that id, or of that name, where it has one; else a material of that name in its
        /// category. One association a material, holding all made of it.
        /// </summary>
        private void MadeOfNamed(IfcProduct product, string name, Guid materialId = default)
        {
            if (MaterialFor(name, materialId) is not { } found) return;
            var (key, material) = found;
            if (_madeOf.TryGetValue(key, out var association))
            {
                association.RelatedObjects.Add(product);
                return;
            }

            _madeOf[key] = New<IfcRelAssociatesMaterial>(relation =>
            {
                relation.RelatingMaterial = material;
                relation.RelatedObjects.Add(product);
            });
        }

        private readonly Dictionary<string, IfcMaterial> _named = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// A material by id or name: the project's of that id, or of that name, where it has one; else one of that name in its category, one a
        /// name. Nothing where neither is given.
        /// </summary>
        private (string Key, IfcMaterial Material)? MaterialFor(string name, Guid materialId)
        {
            var own = materialId != Guid.Empty && _materials.ContainsKey(materialId) ? materialId
                : _document.Materials.FirstOrDefault(material => string.Equals(material.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))?.Id;
            if (own is { } id) return (id.ToString(), _materials[id]);
            if (name.Trim().Length == 0) return null;
            if (!_named.TryGetValue(name.Trim(), out var made))
                _named[name.Trim()] = made = New<IfcMaterial>(m =>
                {
                    m.Name = name.Trim();
                    if (ComponentMaterials.CategoryOf(name) is { } category) m.Category = category;
                });
            return (name.Trim(), made);
        }

        /// <summary>
        /// A whole made of several materials, each in a part of it - a curtain wall's framing, glazing and infill - as one set of them
        /// (2026-12-09 audit: the curtain wall had no material). Just the one material where the parts are all one.
        /// </summary>
        private void MadeOfParts(IfcProduct product, string name, IEnumerable<(string Part, IfcMaterials.Made Made)> parts)
        {
            var found = parts.Where(part => !part.Made.IsNothing)
                .Select(part => (part.Part, part.Made, Material: MaterialFor(part.Made.Name, part.Made.Id)))
                .Where(part => part.Material is not null)
                .GroupBy(part => part.Material!.Value.Key, StringComparer.OrdinalIgnoreCase)
                .Select(group => (Part: string.Join(" and ", group.Select(part => part.Part).Distinct()), group.First().Made, group.First().Material!.Value.Material))
                .ToList();
            if (found.Count == 0) return;
            if (found.Count == 1)
            {
                MadeOf(product, found[0].Made);
                return;
            }

            var set = New<IfcMaterialConstituentSet>(s =>
            {
                s.Name = name;
                foreach (var (part, _, material) in found)
                    s.MaterialConstituents.Add(New<IfcMaterialConstituent>(c =>
                    {
                        c.Name = part;
                        c.Material = material;
                    }));
            });
            New<IfcRelAssociatesMaterial>(relation =>
            {
                relation.RelatingMaterial = set;
                relation.RelatedObjects.Add(product);
            });
        }

        /// <summary>A structural member's material by name where its type names no project material: steel, softwood, glulam or concrete.</summary>
        internal static string StructuralMaterial(BeamMaterial material) => material switch
        {
            BeamMaterial.Steel => "Structural Steel",
            BeamMaterial.Glulam => "Glulam Timber",
            BeamMaterial.Concrete => "Concrete",
            _ => "Softwood Timber"
        };

        /// <summary>
        /// A fitting, piece of furniture or equipment associated with what it is made of (round 184): the project's material set as its type's Material, else
        /// what its type says in Made Of, a material of that name in its category; nothing where its type says nothing. One association a material, holding all made of it.
        /// </summary>
        private void MadeOf(IfcProduct product, ComponentType type)
        {
            var key = type.MaterialId != Guid.Empty && _materials.ContainsKey(type.MaterialId) ? type.MaterialId.ToString() : type.MadeOf.Trim();
            if (key.Length == 0) return;
            if (_madeOf.TryGetValue(key, out var association))
            {
                association.RelatedObjects.Add(product);
                return;
            }

            var material = type.MaterialId != Guid.Empty && _materials.TryGetValue(type.MaterialId, out var own)
                ? own
                : New<IfcMaterial>(m =>
                {
                    m.Name = type.MadeOf.Trim();
                    if (ComponentMaterials.CategoryOf(type.MadeOf) is { } category) m.Category = category;
                });
            _madeOf[key] = New<IfcRelAssociatesMaterial>(relation =>
            {
                relation.RelatingMaterial = material;
                relation.RelatedObjects.Add(product);
            });
        }

        /// <summary>A wall shaped in plan as an IfcWall, its body stood up from its outline, with what it is made of.</summary>
        private void ExportPolygonWall(PolygonWall shaped)
        {
            if (PolygonWalls.Mesh(_document, shaped) is not { } mesh) return;

            var storey = StoreyOf(shaped);
            var storeyElevation = _document.FindLevel(shaped.LevelId)?.Elevation ?? 0;
            var product = New<IfcWall>(w =>
            {
                w.GlobalId = shaped.Id.ToIfc();
                w.Name = shaped.Kind == PolygonWallKind.Trapezoid ? "Trapezoid Wall" : "Polygon Wall";
                w.Tag = shaped.Mark;
                w.PredefinedType = IfcWallTypeEnum.SOLIDWALL;
                w.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = storey?.ObjectPlacement;
                    placement.RelativePlacement = Placement(Point3D(0, 0, 0));
                });
                w.Representation = TessellatedBody(new[] { mesh }, storeyElevation);
            });
            Contain(shaped, product);

            WriteSet(product, "Pset_WallCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = new IfcIdentifier(shaped.Kind.ToString())
            });
            WriteSet(product, "Wall", new Dictionary<string, IfcValue?>
            {
                ["Material"] = _document.FindMaterial(shaped.MaterialId) is { } material ? new IfcLabel(material.Name) : null,
                ["ThicknessAtStart"] = shaped.Kind == PolygonWallKind.Trapezoid ? new IfcPositiveLengthMeasure(shaped.StartThickness) : null,
                ["ThicknessAtEnd"] = shaped.Kind == PolygonWallKind.Trapezoid ? new IfcPositiveLengthMeasure(shaped.EndThickness) : null,
                ["Volume"] = new IfcVolumeMeasure(PolygonWalls.Volume(_document, shaped) / 1e9)
            });
        }

        /// <summary>Meshes as one triangulated body, their heights taken from the storey.</summary>
        /// <summary>A line through points, as an element's axis: its 'Axis' representation, a 3D curve.</summary>
        private IfcProductDefinitionShape AxisShape(IEnumerable<BIMDesigner.Core.Geometry.Point3D> points, double storeyElevation)
        {
            var line = New<IfcPolyline>(polyline =>
            {
                foreach (var point in points) polyline.Points.Add(Point3D(point.X, point.Y, point.Z - storeyElevation));
            });
            var representation = New<IfcShapeRepresentation>(r =>
            {
                r.ContextOfItems = _context;
                r.RepresentationIdentifier = "Axis";
                r.RepresentationType = "Curve3D";
                r.Items.Add(line);
            });
            return New<IfcProductDefinitionShape>(shape => shape.Representations.Add(representation));
        }

        private IfcProductDefinitionShape TessellatedBody(IReadOnlyList<Mesh3D> meshes, double storeyElevation) =>
            TessellatedBody(meshes, point => new BIMDesigner.Core.Geometry.Point3D(point.X, point.Y, point.Z - storeyElevation));

        /// <summary>Meshes as triangulated face sets, each corner taken into the product's own frame.</summary>
        private IfcProductDefinitionShape TessellatedBody(IReadOnlyList<Mesh3D> meshes, Func<BIMDesigner.Core.Geometry.Point3D, BIMDesigner.Core.Geometry.Point3D> local)
        {
            var representation = New<IfcShapeRepresentation>(r =>
            {
                r.ContextOfItems = _context;
                r.RepresentationIdentifier = "Body";
                r.RepresentationType = "Tessellation";
                foreach (var mesh in meshes.Where(mesh => !mesh.IsEmpty))
                {
                    var points = New<IfcCartesianPointList3D>(list =>
                    {
                        foreach (var point in mesh.Positions.Select(local))
                            list.CoordList.GetAt(list.CoordList.Count).AddRange(new IfcLengthMeasure[] { point.X, point.Y, point.Z });
                    });
                    r.Items.Add(New<IfcTriangulatedFaceSet>(faces =>
                    {
                        faces.Coordinates = points;
                        faces.Closed = mesh.IsClosed();
                        for (var i = 0; i + 2 < mesh.Indices.Count; i += 3)
                            faces.CoordIndex.GetAt(faces.CoordIndex.Count).AddRange(new IfcPositiveInteger[]
                            {
                                mesh.Indices[i] + 1, mesh.Indices[i + 1] + 1, mesh.Indices[i + 2] + 1
                            });
                    }));
                }
            });

            return New<IfcProductDefinitionShape>(shape => shape.Representations.Add(representation));
        }

        /// <summary>A roof drain: its own element, with its outlet size and the roof it takes the water from.</summary>
        private void ExportRoofDrain(RoofDrain drain)
        {
            if (RoofDrainage.Mesh(_document, drain) is not { } mesh) return;

            var proxy = ExportMeshProxy(drain, mesh, $"Roof Drain {drain.OutletDiameter:0}", "Roof Drain");
            var roof = _document.Find<Roof>(drain.RoofId);
            WriteSet(proxy, "RoofDrain", new Dictionary<string, IfcValue?>
            {
                ["OutletDiameter"] = new IfcLengthMeasure(drain.OutletDiameter),
                ["CatchmentArea"] = roof is null ? null : new IfcAreaMeasure(RoofDrainage.CatchmentArea(_document, roof, drain) / 1e6)
            });
        }

        /// <summary>An element as a building element proxy, on its storey, its body a triangulated face set.</summary>
        private IfcBuildingElementProxy ExportMeshProxy(Element element, Mesh3D mesh, string name, string kind)
        {
            var storey = StoreyOf(element);
            var storeyElevation = _document.FindLevel(element.LevelId)?.Elevation ?? 0;

            var proxy = New<IfcBuildingElementProxy>(p =>
            {
                p.GlobalId = element.Id.ToIfc();
                p.Name = name;
                p.ObjectType = kind;
                p.Tag = element.Mark;
                p.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = storey?.ObjectPlacement;
                    placement.RelativePlacement = Placement(Point3D(0, 0, 0));
                });

                var representation = New<IfcShapeRepresentation>(r =>
                {
                    r.ContextOfItems = _context;
                    r.RepresentationIdentifier = "Body";
                    r.RepresentationType = "Tessellation";

                    var points = New<IfcCartesianPointList3D>(list =>
                    {
                        foreach (var point in mesh.Positions)
                            list.CoordList.GetAt(list.CoordList.Count).AddRange(new IfcLengthMeasure[] { point.X, point.Y, point.Z - storeyElevation });
                    });

                    r.Items.Add(New<IfcTriangulatedFaceSet>(faces =>
                    {
                        faces.Coordinates = points;
                        faces.Closed = mesh.IsClosed();
                        for (var i = 0; i + 2 < mesh.Indices.Count; i += 3)
                            faces.CoordIndex.GetAt(faces.CoordIndex.Count).AddRange(new IfcPositiveInteger[]
                            {
                                mesh.Indices[i] + 1, mesh.Indices[i + 1] + 1, mesh.Indices[i + 2] + 1
                            });
                    }));
                });

                p.Representation = New<IfcProductDefinitionShape>(shape => shape.Representations.Add(representation));
            });

            Contain(element, proxy);
            return proxy;
        }

        /// <summary>
        /// A leaning wall's body. A slanted or tapered wall is not an upright extrusion of one
        /// outline, so it is written as the triangles of its solids - the same ones the 3D view
        /// draws - in the wall's own coordinates.
        /// </summary>
        /// <summary>A part's id, the same each time it is exported: its wall's, what it is and which.</summary>
        private static Guid Derived(Guid wallId, string what, int index)
        {
            var hash = System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes($"{wallId:N}/{what}/{index}"));
            return new Guid(hash);
        }

        private IfcProductDefinitionShape Tessellated(CoreWall wall, Point2D bodyStart, params MeshKind[] kinds) =>
            Tessellated(wall, bodyStart, ModelMeshBuilder.BuildWall(_document, wall).Where(m => kinds.Length == 0 ? m.Kind == MeshKind.Wall : kinds.Contains(m.Kind)));

        private IfcProductDefinitionShape Tessellated(CoreWall wall, Point2D bodyStart, IEnumerable<Mesh3D> meshes)
        {
            var baseElevation = wall.GetBaseElevation(_document);
            var direction = wall.Direction;
            var across = direction.PerpendicularLeft();

            var representation = New<IfcShapeRepresentation>(r =>
            {
                r.ContextOfItems = _context;
                r.RepresentationIdentifier = "Body";
                r.RepresentationType = "Tessellation";

                foreach (var mesh in meshes)
                {
                    var points = New<IfcCartesianPointList3D>(list =>
                    {
                        foreach (var p in mesh.Positions)
                        {
                            var offset = new Point2D(p.X, p.Y) - bodyStart;
                            list.CoordList.GetAt(list.CoordList.Count).AddRange(new IfcLengthMeasure[]
                            {
                                offset.Dot(direction), offset.Dot(across), p.Z - baseElevation
                            });
                        }
                    });

                    r.Items.Add(New<IfcTriangulatedFaceSet>(faces =>
                    {
                        faces.Coordinates = points;
                        faces.Closed = mesh.IsClosed();

                        // IFC counts points from one.
                        for (var i = 0; i + 2 < mesh.Indices.Count; i += 3)
                        {
                            faces.CoordIndex.GetAt(faces.CoordIndex.Count).AddRange(new IfcPositiveInteger[]
                            {
                                mesh.Indices[i] + 1, mesh.Indices[i + 1] + 1, mesh.Indices[i + 2] + 1
                            });
                        }
                    }));
                }
            });

            return New<IfcProductDefinitionShape>(shape => shape.Representations.Add(representation));
        }

        /// <summary>
        /// A wall's body: one extrusion for an ordinary wall, one per tier for a stacked wall,
        /// each its own construction's outline between its own heights. Still one wall to
        /// whoever receives it - which is what it is.
        /// </summary>
        private IfcProductDefinitionShape ExtrudeTiers(CoreWall wall, Point2D bodyStart, IReadOnlyList<Point2D> planOutline, double height)
        {
            var tiers = _document.GetWallTiers(wall);
            if (tiers.Count <= 1) return Extrude(ToLocal(planOutline, bodyStart, wall.Direction), height);

            var baseElevation = wall.GetBaseElevation(_document);

            var representation = New<IfcShapeRepresentation>(r =>
            {
                r.ContextOfItems = _context;
                r.RepresentationIdentifier = "Body";
                r.RepresentationType = "SweptSolid";

                foreach (var (type, bottom, top) in tiers)
                {
                    var outline = WallJoins.GetBandOutline(_document, wall, type, type.Width / 2, -type.Width / 2);

                    r.Items.Add(New<IfcExtrudedAreaSolid>(s =>
                    {
                        s.SweptArea = Profile(ToLocal(outline, bodyStart, wall.Direction));
                        s.Position = Placement(Point3D(0, 0, bottom - baseElevation));
                        s.ExtrudedDirection = Direction(0, 0, 1);
                        s.Depth = top - bottom;
                    }));
                }
            });

            return New<IfcProductDefinitionShape>(shape => shape.Representations.Add(representation));
        }

        private IfcProductDefinitionShape Extrude(IReadOnlyList<Point2D> outline, double depth)
        {
            var solid = New<IfcExtrudedAreaSolid>(s =>
            {
                s.SweptArea = Profile(outline);
                s.Position = Placement(Point3D(0, 0, 0));
                s.ExtrudedDirection = Direction(0, 0, 1);
                s.Depth = depth;
            });

            var representation = New<IfcShapeRepresentation>(r =>
            {
                r.ContextOfItems = _context;
                r.RepresentationIdentifier = "Body";
                r.RepresentationType = "SweptSolid";
                r.Items.Add(solid);
            });

            return New<IfcProductDefinitionShape>(shape => shape.Representations.Add(representation));
        }

        private IfcArbitraryClosedProfileDef Profile(IReadOnlyList<Point2D> outline)
        {
            // Anticlockwise, and closed by repeating the first point: an IFC profile curve that
            // does not come back to where it started is not a profile.
            var ring = Polygon2D.SignedArea(outline) >= 0 ? outline : outline.Reverse().ToList();

            var polyline = New<IfcPolyline>(line =>
            {
                foreach (var point in ring) line.Points.Add(Point2Dto(point));
                line.Points.Add(Point2Dto(ring[0]));
            });

            return New<IfcArbitraryClosedProfileDef>(profile =>
            {
                profile.ProfileType = IfcProfileTypeEnum.AREA;
                profile.OuterCurve = polyline;
            });
        }

        /// <summary>
        /// A plan outline expressed in an element's own coordinates: along it, and across it.
        /// IFC places an object and then describes its shape relative to that placement, which
        /// is what makes the shape reusable and the object movable.
        /// </summary>
        private static List<Point2D> ToLocal(IReadOnlyList<Point2D> outline, Point2D origin, Vector2D direction)
        {
            var across = direction.PerpendicularLeft();

            return outline
                .Select(point => new Point2D((point - origin).Dot(direction), (point - origin).Dot(across)))
                .ToList();
        }

        private IfcLocalPlacement PlacementFor(CoreWall wall, Point2D origin, double elevation) =>
            New<IfcLocalPlacement>(placement =>
            {
                placement.PlacementRelTo = StoreyOf(wall)?.ObjectPlacement;
                placement.RelativePlacement = New<IfcAxis2Placement3D>(axis =>
                {
                    axis.Location = Point3D(origin.X, origin.Y, elevation);
                    axis.Axis = Direction(0, 0, 1);
                    axis.RefDirection = Direction(wall.Direction.X, wall.Direction.Y, 0);
                });
            });

        private IfcAxis2Placement3D Placement(IfcCartesianPoint location) =>
            New<IfcAxis2Placement3D>(axis => axis.Location = location);

        private IfcCartesianPoint Point3D(double x, double y, double z) =>
            New<IfcCartesianPoint>(point => point.SetXYZ(x, y, z));

        private IfcCartesianPoint Point2Dto(Point2D point) =>
            New<IfcCartesianPoint>(p => p.SetXY(point.X, point.Y));

        private IfcDirection Direction(double x, double y, double z) =>
            New<IfcDirection>(direction => direction.SetXYZ(x, y, z));

        private IfcSIUnit SiUnit(IfcUnitEnum type, IfcSIUnitName name, IfcSIPrefix? prefix = null) =>
            New<IfcSIUnit>(unit =>
            {
                unit.UnitType = type;
                unit.Name = name;
                unit.Prefix = prefix;
            });
    }
}

internal static class IfcGuidExtensions
{
    /// <summary>
    /// Our element id as IFC's own 22-character identifier.
    ///
    /// Deriving it from the element's own id rather than making a fresh one means exporting
    /// the same project twice produces the same identifiers - which is what lets the
    /// receiving end tell an edited wall from a new one.
    /// </summary>
    public static IfcGloballyUniqueId ToIfc(this Guid id) => IfcGloballyUniqueId.ConvertToBase64(id);
}
