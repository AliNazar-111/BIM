using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Views;
using Xbim.Common;
using Xbim.Common.Step21;
using Xbim.Ifc;
using Xbim.Ifc2x3.ActorResource;
using Xbim.Ifc2x3.GeometricConstraintResource;
using Xbim.Ifc2x3.GeometricModelResource;
using Xbim.Ifc2x3.GeometryResource;
using Xbim.Ifc2x3.Kernel;
using Xbim.Ifc2x3.MaterialResource;
using Xbim.Ifc2x3.MeasureResource;
using Xbim.Ifc2x3.ProductExtension;
using Xbim.Ifc2x3.ProfileResource;
using Xbim.Ifc2x3.PropertyResource;
using Xbim.Ifc2x3.QuantityResource;
using BIMDesigner.Core.Schedules;
using Xbim.Ifc2x3.RepresentationResource;
using Xbim.Ifc2x3.SharedBldgElements;
using Xbim.Ifc2x3.TopologyResource;
using Xbim.Ifc2x3.UtilityResource;
using Xbim.IO;

using CoreMaterial = BIMDesigner.Core.Materials.Material;
using CoreWall = BIMDesigner.Core.Architecture.Wall;
using CoreWindow = BIMDesigner.Core.Architecture.Window;
using Point3D = BIMDesigner.Core.Geometry.Point3D;

namespace BIMDesigner.Infrastructure.Interoperability;

/// <summary>
/// The model as IFC2x3 (specification section 8), Coordination View 2.0, for whoever is still on
/// it - older viewers, checkers and authoring tools that do not yet read IFC4.
///
/// Walls that stand straight up go out as <c>IfcWallStandardCase</c> - their axis, their body
/// extruded from their outline, their material layer set and which side it starts - floors as
/// slabs, ceilings as coverings, doors and windows in the openings they fill, rooms as spaces
/// and gridlines as a grid, each with its common property set and every parameter it has.
/// Everything else - a stair, a railing, a chimney, a pitched roof, furniture - goes out as what
/// it is, its body the faces the 3D view draws as a faceted solid, since IFC2x3 has no
/// triangulated face set.
/// </summary>
public static class Ifc2x3Export
{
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

        var model = IfcStore.Create(credentials, XbimSchemaVersion.Ifc2X3, XbimStoreType.InMemoryModel);
        model.Header.FileDescription.Description.Clear();
        model.Header.FileDescription.Description.Add("ViewDefinition [CoordinationView_V2.0]");
        model.Header.FileName.Name = document.ProjectInformation.Name;
        model.Header.FileName.OriginatingSystem = $"{options.ApplicationName} {options.ApplicationVersion}";

        // What is asked of the model again and again - each wall's joins and openings, each storey's outline - worked out once for
        // the export: the model does not change while it is written.
        using (ModelCache.Begin(document))
        using (var transaction = model.BeginTransaction("Export IFC2x3"))
        {
            new Exporter(model, document) { Progress = options.Progress, Cancel = options.Cancel }.Run();
            transaction.Commit();
        }

        return model;
    }

    private sealed class Exporter
    {
        private readonly IfcStore _model;
        private readonly BimDocument _document;
        private readonly Dictionary<Guid, IfcBuildingStorey> _storeys = new();
        private readonly Dictionary<Guid, IfcMaterial> _materials = new();
        private readonly Dictionary<Guid, IfcMaterialLayerSet> _layerSets = new();
        private readonly Dictionary<Guid, IfcWallStandardCase> _walls = new();
        private readonly HashSet<Guid> _done = new();
        private IfcGeometricRepresentationContext _context = null!;
        private IfcLocalPlacement _origin = null!;

        public Exporter(IfcStore model, BimDocument document) => (_model, _document) = (model, document);

        private T New<T>(Action<T>? initialise = null) where T : IInstantiableEntity, IPersistEntity => _model.Instances.New(initialise ?? (_ => { }));

        public void Run()
        {
            using var rooms = new RoomsOf.Outlines();
            using var cache = ModelCache.Begin(_document);
            CreateProject();
            foreach (var material in _document.Materials) _materials[material.Id] = New<IfcMaterial>(m => m.Name = material.Name);

            Step("Walls", 0.05);
            foreach (var wall in _document.Walls) ExportWall(wall);
            Step("Floors", 0.2);
            foreach (var slab in _document.All<Slab>().Where(slab => slab is not Roof)) ExportSlab(slab);
            Step("Doors, windows and openings", 0.3);
            foreach (var opening in _document.Openings) ExportOpening(opening);
            Step("Rooms", 0.4);
            foreach (var room in _document.All<Room>()) ExportRoom(room);
            ExportGrids();

            // The services as IFC2x3 has them - flow segments, fittings and controllers of their types - not proxies (2026-12-04 audit).
            Step("Services", 0.45);
            ExportServices();

            // Everything else as the 3D view draws it, a faceted solid to each.
            Step("Everything else, as the 3D view draws it", 0.55);
            foreach (var group in ModelMeshBuilder.Build(_document).Where(mesh => !mesh.IsEmpty).GroupBy(mesh => mesh.OwnerId))
                if (!_done.Contains(group.Key) && _document.FindElement(group.Key) is { } element)
                    ExportShape(element, group.ToList());

            // What each element still with no material is made of (2026-12-09 audit: only the fittings and furniture had one).
            ExportMaterials();

            Step("Classification", 0.75);
            ExportClassifications();

            // Each element's base quantities (round 177); the site, the building and its storeys measured; then the levels that are only
            // references folded into their storeys.
            Step("Quantities", 0.82);
            ExportBaseQuantities();
            DescribeSpatialStructure();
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

        /// <summary>
        /// Each element's base quantities as IFC2x3 keeps them - an IfcElementQuantity named BaseQuantities, the quantities as IFC4's
        /// sets name them - on the wall, slab, ceiling, roof, door, window or space it went out as.
        /// </summary>
        private void ExportBaseQuantities()
        {
            var products = _model.Instances.OfType<IfcProduct>().GroupBy(product => product.GlobalId.ToString()).ToDictionary(group => group.Key, group => group.First());
            foreach (var element in _document.Elements)
            {
                if (!products.TryGetValue(element.Id.ToIfc2x3().ToString(), out var product)) continue;
                var set = element is Room room ? BaseQuantities.Space(_document, room) : BaseQuantities.Of(_document, element);
                if (set is null) continue;
                var fits = set.Name switch
                {
                    "Qto_WallBaseQuantities" or "Qto_CurtainWallQuantities" => product is IfcWall or IfcCurtainWall,
                    "Qto_SlabBaseQuantities" => product is IfcSlab,
                    "Qto_RoofBaseQuantities" => product is IfcRoof,
                    "Qto_CoveringBaseQuantities" => product is IfcCovering,
                    "Qto_DoorBaseQuantities" => product is IfcDoor,
                    "Qto_WindowBaseQuantities" => product is IfcWindow,
                    "Qto_SpaceBaseQuantities" => product is IfcSpace,
                    "Qto_ColumnBaseQuantities" => product is IfcColumn,
                    "Qto_BeamBaseQuantities" => product is IfcBeam,
                    "Qto_MemberBaseQuantities" => product is IfcMember member && member.ObjectType?.ToString() == "BRACE",
                    // 2026-12-09 audit: railings, footings and piles went out with none.
                    "Qto_RailingBaseQuantities" => product is IfcRailing,
                    "Qto_FootingBaseQuantities" => product is Xbim.Ifc2x3.StructuralElementsDomain.IfcFooting,
                    "Qto_PileBaseQuantities" => product is Xbim.Ifc2x3.StructuralElementsDomain.IfcPile,
                    _ => false
                };
                if (!fits) continue;
                Quantities(product, set.Quantities.Where(quantity => double.IsFinite(quantity.Value) && quantity.Value >= 0 && quantity.Kind is not QuantityKind.Count)
                    .Select(quantity => quantity.Kind switch
                    {
                        QuantityKind.Length => (quantity.Name, quantity.Value, 'L'),
                        QuantityKind.Area => (quantity.Name, quantity.Value / 1e6, 'A'),
                        QuantityKind.Volume => (quantity.Name, quantity.Value / 1e9, 'V'),
                        _ => (quantity.Name, quantity.Value, 'W')
                    }).ToArray());
            }
        }

        private IfcSite _site = null!;
        private IfcBuilding _building = null!;

        /// <summary>
        /// The site, the building and each storey as IFC2x3 describes them: Pset_SiteCommon, Pset_BuildingCommon and
        /// Pset_BuildingStoreyCommon, and each one's measures as the quantity set IFC2x3 names BaseQuantities.
        /// </summary>
        private void DescribeSpatialStructure()
        {
            var information = _document.ProjectInformation;
            var sprinklered = information.Sprinklered;
            foreach (var level in BuildingStoreys.Storeys(_document))
            {
                if (!_storeys.TryGetValue(level.Id, out var storey)) continue;
                var figures = BuildingStoreys.Figures(_document, level);
                Set(storey, "Pset_BuildingStoreyCommon", new Dictionary<string, IfcValue?>
                {
                    ["EntranceLevel"] = new IfcBoolean(figures.Entrance),
                    ["AboveGround"] = new IfcLogical(figures.AboveGround),
                    ["SprinklerProtection"] = new IfcBoolean(sprinklered),
                    ["SprinklerProtectionAutomatic"] = sprinklered ? new IfcBoolean(true) : null,
                    ["GrossAreaPlanned"] = new IfcAreaMeasure(Math.Round(figures.GrossArea / 1e6, 3)),
                    ["NetAreaPlanned"] = new IfcAreaMeasure(Math.Round(figures.NetArea / 1e6, 3))
                });
                Quantities(storey, ("GrossHeight", figures.GrossHeight, 'L'), ("NetHeight", figures.NetHeight ?? double.NaN, 'L'),
                    ("GrossFloorArea", figures.GrossArea / 1e6, 'A'), ("NetFloorArea", figures.NetArea / 1e6, 'A'), ("GrossVolume", figures.GrossVolume / 1e9, 'V'));
            }

            var whole = BuildingStoreys.Building(_document);
            Set(_building, "Pset_BuildingCommon", new Dictionary<string, IfcValue?>
            {
                ["NumberOfStoreys"] = new IfcInteger(whole.Storeys),
                ["OccupancyType"] = string.IsNullOrWhiteSpace(information.BuildingType) ? null : new IfcLabel(information.BuildingType),
                ["SprinklerProtection"] = new IfcBoolean(sprinklered),
                ["SprinklerProtectionAutomatic"] = sprinklered ? new IfcBoolean(true) : null,
                ["GrossPlannedArea"] = new IfcAreaMeasure(Math.Round(whole.GrossArea / 1e6, 3)),
                ["YearOfConstruction"] = information.YearOfConstruction is { } year ? new IfcLabel(year.ToString(System.Globalization.CultureInfo.InvariantCulture)) : null,
                ["IsLandmarked"] = new IfcLogical(information.Listed)
            });
            Quantities(_building, ("Height", whole.Height, 'L'), ("EavesHeight", whole.EaveHeight ?? double.NaN, 'L'), ("FootprintArea", whole.Footprint / 1e6, 'A'), ("GrossFloorArea", whole.GrossArea / 1e6, 'A'),
                ("NetFloorArea", whole.NetArea / 1e6, 'A'), ("GrossVolume", whole.GrossVolume / 1e9, 'V'));

            if (BuildingStoreys.Site(_document, whole) is { } land)
            {
                Set(_site, "Pset_SiteCommon", new Dictionary<string, IfcValue?>
                {
                    ["TotalArea"] = new IfcAreaMeasure(Math.Round(land.Area / 1e6, 3)),
                    ["BuildableArea"] = land.Buildable is { } buildable ? new IfcAreaMeasure(Math.Round(buildable / 1e6, 3)) : null
                });
                Quantities(_site, ("GrossPerimeter", land.Perimeter, 'L'), ("GrossArea", land.Area / 1e6, 'A'));
            }
        }

        /// <summary>An object's base quantities, as IFC2x3 names them: lengths (L, mm), areas (A, m²), volumes (V, m³) and weights (W, kg) - none not a number.</summary>
        private void Quantities(IfcObject product, params (string Name, double Value, char Kind)[] values)
        {
            var given = values.Where(value => double.IsFinite(value.Value)).ToList();
            if (given.Count == 0) return;
            var set = New<IfcElementQuantity>(quantity =>
            {
                quantity.Name = "BaseQuantities";
                foreach (var (name, value, kind) in given)
                    quantity.Quantities.Add(kind switch
                    {
                        'L' => New<IfcQuantityLength>(q => { q.Name = name; q.LengthValue = Math.Round(value, 1); }),
                        // To the mm² and mm³, as the IFC4 file is (2026-12-04 audit).
                        'A' => New<IfcQuantityArea>(q => { q.Name = name; q.AreaValue = Math.Round(value, 6); }),
                        'W' => New<IfcQuantityWeight>(q => { q.Name = name; q.WeightValue = Math.Round(value, 2); }),
                        _ => (IfcPhysicalSimpleQuantity)New<IfcQuantityVolume>(q => { q.Name = name; q.VolumeValue = Math.Round(value, 9); })
                    });
            });
            New<IfcRelDefinesByProperties>(r => { r.RelatingPropertyDefinition = set; r.RelatedObjects.Add(product); });
        }

        /// <summary>A level that is only a reference is no storey: what stands on it goes in the storey under it, placed on that storey's at its height over it.</summary>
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
                // IFC2x3 lets a placement place one product, no more and no fewer: what was placed on the level's is put on the storey's,
                // raised by the level's height over it, and the level's placement goes with it.
                if (reference.ObjectPlacement is IfcLocalPlacement placement)
                {
                    var rise = level.Elevation - hostLevel.Elevation;
                    foreach (var child in _model.Instances.OfType<IfcLocalPlacement>().Where(each => each.PlacementRelTo == placement).ToList())
                    {
                        child.PlacementRelTo = host.ObjectPlacement;
                        if (child.RelativePlacement is IfcAxis2Placement3D axis)
                        {
                            var at = axis.Location;
                            axis.Location = Point(at.X, at.Y, (double.IsNaN(at.Z) ? 0 : at.Z) + rise);
                        }
                    }
                    reference.ObjectPlacement = null;
                    _model.Delete(placement);
                }
                _model.Delete(reference);
                _storeys[level.Id] = host;
            }
        }

        /// <summary>Each element's classification, its type's or a room's own, as IFC2x3 keeps one: a reference to its code.</summary>
        private void ExportClassifications()
        {
            var table = _document.Classification;
            var products = _model.Instances.OfType<IfcRoot>().OfType<IfcObjectDefinition>()
                .GroupBy(item => item.GlobalId.ToString()).ToDictionary(group => group.Key, group => group.First());
            var coded = new Dictionary<string, List<IfcObjectDefinition>>(StringComparer.OrdinalIgnoreCase);
            void Code(string? code, Guid id)
            {
                if (string.IsNullOrWhiteSpace(code) || !products.TryGetValue(id.ToIfc2x3().ToString(), out var item)) return;
                if (!coded.TryGetValue(code.Trim(), out var list)) coded[code.Trim()] = list = new List<IfcObjectDefinition>();
                if (!list.Contains(item)) list.Add(item);
            }

            foreach (var element in _document.Elements)
                Code(element is Room room ? room.ClassificationCode : LibraryClassification.CodeOf(_document, element), element.Id);

            // The pipe and duct fittings, as their runs' types' fittings are - as the IFC4 file has them (2026-12-09 audit: they had none here).
            foreach (var fitting in _fittings)
                Code(LibraryClassification.FittingCode(_document.ElementTypes.FirstOrDefault(type => type.Id == fitting.Owner.TypeId)?.ClassificationCode), fitting.Id);
            foreach (var fitting in _joints) Code(LibraryClassification.FittingCode(_document, fitting), fitting.Id);

            // The downpipes, by what their gutters are made of - in Uniclass, whose codes these are.
            var uniclass = table.System.StartsWith("Uniclass", StringComparison.OrdinalIgnoreCase);
            if (uniclass)
                foreach (var pipe in _document.All<Downpipe>())
                    if (_document.Find<Gutter>(pipe.GutterId) is { } gutter && _document.FindType<GutterType>(gutter.TypeId) is { } gutterType)
                        Code(LibraryClassification.DownpipeCode(gutterType, _document), pipe.Id);

            if (coded.Count == 0) return;
            var system = New<Xbim.Ifc2x3.ExternalReferenceResource.IfcClassification>(c =>
            {
                c.Name = table.System;
                c.Source = table.System.StartsWith("Uniclass", StringComparison.OrdinalIgnoreCase) ? "NBS" : "-";
                c.Edition = string.IsNullOrWhiteSpace(table.Edition) ? "-" : table.Edition;
            });

            foreach (var (code, items) in coded.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                var reference = New<Xbim.Ifc2x3.ExternalReferenceResource.IfcClassificationReference>(r =>
                {
                    r.ItemReference = code;
                    r.Name = table.Find(code)?.Title ?? (uniclass ? LibraryClassification.TitleOf(code) : null);
                    r.ReferencedSource = system;
                });
                New<IfcRelAssociatesClassification>(relation =>
                {
                    relation.RelatingClassification = reference;
                    foreach (var item in items) relation.RelatedObjects.Add(item);
                });
            }
        }

        // ---- project and storeys --------------------------------------------------------

        private void CreateProject()
        {
            var units = New<IfcUnitAssignment>(assignment =>
            {
                assignment.Units.Add(New<IfcSIUnit>(u => { u.UnitType = IfcUnitEnum.LENGTHUNIT; u.Name = IfcSIUnitName.METRE; u.Prefix = IfcSIPrefix.MILLI; }));
                assignment.Units.Add(New<IfcSIUnit>(u => { u.UnitType = IfcUnitEnum.AREAUNIT; u.Name = IfcSIUnitName.SQUARE_METRE; }));
                assignment.Units.Add(New<IfcSIUnit>(u => { u.UnitType = IfcUnitEnum.VOLUMEUNIT; u.Name = IfcSIUnitName.CUBIC_METRE; }));
                assignment.Units.Add(New<IfcSIUnit>(u => { u.UnitType = IfcUnitEnum.PLANEANGLEUNIT; u.Name = IfcSIUnitName.RADIAN; }));
                assignment.Units.Add(New<IfcMonetaryUnit>(u => u.Currency = Enum.TryParse<IfcCurrencyEnum>(IfcExport.CurrencyCodeOf(_document), out var currency) ? currency : IfcCurrencyEnum.GBP));
            });

            _context = New<IfcGeometricRepresentationContext>(context =>
            {
                context.ContextType = "Model";
                context.CoordinateSpaceDimension = 3;
                context.Precision = 1e-5;
                context.WorldCoordinateSystem = Placement(0, 0, 0);
                var north = _document.ProjectInformation.TrueNorth * Math.PI / 180;
                context.TrueNorth = New<IfcDirection>(direction => direction.SetXY(Round(Math.Sin(north)), Round(Math.Cos(north))));
            });
            var survey = _document.ProjectInformation.SurveyOffset;
            _origin = New<IfcLocalPlacement>(p => p.RelativePlacement = Placement(survey.X, survey.Y, 0));

            var information = _document.ProjectInformation;
            var project = New<IfcProject>(p =>
            {
                p.GlobalId = Guid.NewGuid().ToIfc2x3();
                p.Name = information.Name;
                p.LongName = information.Number;
                p.UnitsInContext = units;
                p.RepresentationContexts.Add(_context);
            });

            var address = PostalAddress(information);
            var site = _site = New<IfcSite>(s =>
            {
                s.Name = string.IsNullOrWhiteSpace(information.Address) ? "Site" : information.Address;
                s.CompositionType = IfcElementCompositionEnum.ELEMENT;
                s.ObjectPlacement = _origin;
                if (Georeference.Site(information) is var (latitude, longitude))
                {
                    s.RefLatitude = new IfcCompoundPlaneAngleMeasure(Georeference.Compound(latitude).ToList());
                    s.RefLongitude = new IfcCompoundPlaneAngleMeasure(Georeference.Compound(longitude).ToList());
                }
                s.RefElevation = information.SiteAltitude * 1000;
                if (address is not null) s.SiteAddress = address;
            });
            var building = _building = New<IfcBuilding>(b =>
            {
                b.Name = string.IsNullOrWhiteSpace(information.Name) ? "Building" : information.Name;
                b.CompositionType = IfcElementCompositionEnum.ELEMENT;
                b.ObjectPlacement = New<IfcLocalPlacement>(p => { p.PlacementRelTo = _origin; p.RelativePlacement = Placement(0, 0, 0); });
                b.ElevationOfRefHeight = information.SiteAltitude * 1000;
                if (address is not null) b.BuildingAddress = address;
            });

            // IFC2x3 has no IfcMapConversion: the map grid and the file's place on it go on the site as the property sets
            // buildingSMART's georeferencing guidance gives for it, read as IFC4's entities would be.
            if (Georeference.MapConversion(information) is var (eastings, northings, abscissa, ordinate))
            {
                var (description, geodetic, vertical, projection, zone) = Georeference.Describe(information.MapCrs);
                Set(site, "ePSet_ProjectedCRS", new Dictionary<string, IfcValue?>
                {
                    ["Name"] = new IfcLabel(Georeference.Named(information.MapCrs)),
                    ["Description"] = description is null ? null : new IfcText(description),
                    ["GeodeticDatum"] = geodetic is null ? null : new IfcIdentifier(geodetic),
                    ["VerticalDatum"] = vertical is null ? null : new IfcIdentifier(vertical),
                    ["MapProjection"] = projection is null ? null : new IfcIdentifier(projection),
                    ["MapZone"] = zone is null ? null : new IfcIdentifier(zone),
                    ["MapUnit"] = new IfcLabel(information.MapUnit switch { MapUnit.UsSurveyFoot => "US SURVEY FOOT", MapUnit.Foot => "FOOT", _ => "METRE" })
                });
                Set(site, "ePSet_MapConversion", new Dictionary<string, IfcValue?>
                {
                    ["Eastings"] = new IfcLengthMeasure(eastings),
                    ["Northings"] = new IfcLengthMeasure(northings),
                    ["OrthogonalHeight"] = new IfcLengthMeasure(information.SiteAltitude / Georeference.MetresPer(information.MapUnit)),
                    ["XAxisAbscissa"] = new IfcReal(Round(abscissa)),
                    ["XAxisOrdinate"] = new IfcReal(Round(ordinate)),
                    ["Scale"] = new IfcReal(Georeference.Scale(information))
                });
            }
            Aggregate(project, site);
            Aggregate(site, building);

            foreach (var level in _document.Levels.OrderBy(level => level.Elevation))
            {
                var storey = New<IfcBuildingStorey>(s =>
                {
                    s.GlobalId = level.Id.ToIfc2x3();
                    s.Name = level.Name;
                    s.CompositionType = IfcElementCompositionEnum.ELEMENT;
                    s.Elevation = level.Elevation;
                    s.ObjectPlacement = New<IfcLocalPlacement>(p => { p.PlacementRelTo = _origin; p.RelativePlacement = Placement(0, 0, level.Elevation); });
                });
                Aggregate(building, storey);
                _storeys[level.Id] = storey;
            }
        }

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

        private static double Round(double value) => Math.Abs(value) < 1e-12 ? 0 : Math.Round(value, 12);

        private readonly Dictionary<IfcObjectDefinition, IfcRelAggregates> _wholes = new();

        /// <summary>A part made one of a whole's: one IfcRelAggregates a whole, holding all its parts (2026-12-04 audit).</summary>
        private void Aggregate(IfcObjectDefinition whole, IfcObjectDefinition part)
        {
            if (!_wholes.TryGetValue(whole, out var relation))
                _wholes[whole] = relation = New<IfcRelAggregates>(r => r.RelatingObject = whole);
            relation.RelatedObjects.Add(part);
        }

        private IfcBuildingStorey? StoreyOf(Element element) =>
            _storeys.TryGetValue(element.LevelId, out var storey) ? storey : _storeys.Values.FirstOrDefault();

        private double StoreyElevation(Element element) => _document.FindLevel(element.LevelId)?.Elevation ?? 0;

        private void Contain(Element element, IfcProduct product)
        {
            if (StoreyOf(element) is not { } storey) return;
            New<IfcRelContainedInSpatialStructure>(r => { r.RelatingStructure = storey; r.RelatedElements.Add(product); });
        }

        // ---- walls --------------------------------------------------------------------

        private void ExportWall(CoreWall wall)
        {
            var type = _document.GetWallType(wall);
            if (type is null || wall.Length <= WallJoins.JoinTolerance || _document.FindType<CurtainWallType>(wall.TypeId) is not null) return;
            if (WallLean.Leans(wall, type) || WallProfile.Of(_document, wall) is not null || WallHoles.Of(_document, wall).Count > 0 || _document.GetWallTiers(wall).Count > 1) return;

            // One the voids of what is fixed to it cut (round 231) goes as the 3D view draws it, cut.
            if (HostCuts.Of(_document, wall.Id).Count > 0) return;
            var height = wall.GetHeight(_document);
            if (height <= 0) return;

            var structure = type.Structure;
            var (bodyStart, _) = wall.GetBodyCentreline(structure);
            var outline = WallJoins.GetBandOutline(_document, wall, type, structure.TotalWidth / 2, -structure.TotalWidth / 2);
            var steps = wall.IsCurved ? 24 : 1;
            var axis = ToLocal(Enumerable.Range(0, steps + 1).Select(i => wall.PointAt(structure, wall.Length * i / steps, 0)).ToList(), bodyStart, wall.Direction);

            var product = New<IfcWallStandardCase>(w =>
            {
                w.GlobalId = wall.Id.ToIfc2x3();
                w.Name = $"{type.Name} {wall.Mark}".Trim();
                w.Tag = wall.Mark;
                w.ObjectPlacement = New<IfcLocalPlacement>(p =>
                {
                    p.PlacementRelTo = StoreyOf(wall)?.ObjectPlacement;
                    p.RelativePlacement = New<IfcAxis2Placement3D>(a =>
                    {
                        a.Location = Point(bodyStart.X, bodyStart.Y, wall.GetBaseElevation(_document) - StoreyElevation(wall));
                        a.Axis = Direction(0, 0, 1);
                        a.RefDirection = Direction(wall.Direction.X, wall.Direction.Y, 0);
                    });
                });
                w.Representation = New<IfcProductDefinitionShape>(shape =>
                {
                    shape.Representations.Add(New<IfcShapeRepresentation>(r =>
                    {
                        r.ContextOfItems = _context;
                        r.RepresentationIdentifier = "Axis";
                        r.RepresentationType = "Curve2D";
                        r.Items.Add(New<IfcPolyline>(line => { foreach (var p in axis) line.Points.Add(Point(p.X, p.Y)); }));
                    }));
                    shape.Representations.Add(Body(ToLocal(outline, bodyStart, wall.Direction), height));
                });
            });

            _walls[wall.Id] = product;
            _done.Add(wall.Id);
            Contain(wall, product);
            AssignLayers(product, type.Id, structure, wall.Flipped);
            Properties(product, wall, "Pset_WallCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = Label(type.TypeMark),
                ["IsExternal"] = new IfcBoolean(type.Function == WallFunction.Exterior),
                ["LoadBearing"] = new IfcBoolean(wall.StructuralUsage != StructuralUsage.NonBearing),
                ["FireRating"] = Label(type.FireRating),
                ["ThermalTransmittance"] = type.HeatTransferCoefficient > 0 ? new IfcThermalTransmittanceMeasure(type.HeatTransferCoefficient) : null
            });
        }

        // ---- floors and ceilings -----------------------------------------------------------

        private void ExportSlab(Slab slab)
        {
            if (slab.Boundary.Count < 3 || _document.FindType<SlabType>(slab.TypeId) is not { } type) return;
            if (HostCuts.Of(_document, slab.Id).Count > 0) return;
            var thickness = type.Structure.TotalWidth;
            if (thickness <= 0) return;

            var placement = New<IfcLocalPlacement>(p => { p.PlacementRelTo = StoreyOf(slab)?.ObjectPlacement; p.RelativePlacement = Placement(0, 0, slab.HeightOffset - thickness); });
            var shape = New<IfcProductDefinitionShape>(s => s.Representations.Add(Body(slab.Boundary.ToList(), thickness, slab.Holes)));

            IfcBuildingElement product = slab is Ceiling
                ? New<IfcCovering>(c => { c.GlobalId = slab.Id.ToIfc2x3(); c.Name = type.Name; c.PredefinedType = IfcCoveringTypeEnum.CEILING; c.ObjectPlacement = placement; c.Representation = shape; })
                : New<IfcSlab>(s => { s.GlobalId = slab.Id.ToIfc2x3(); s.Name = type.Name; s.PredefinedType = IfcSlabTypeEnum.FLOOR; s.ObjectPlacement = placement; s.Representation = shape; });

            _done.Add(slab.Id);
            Contain(slab, product);
            AssignLayers(product, type.Id, type.Structure, flipped: false, LayerDirection.Axis3);
            Properties(product, slab, slab is Ceiling ? "Pset_CoveringCommon" : "Pset_SlabCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = Label(type.TypeMark),
                ["IsExternal"] = new IfcBoolean(false),
                ["LoadBearing"] = new IfcBoolean(type.Function == SlabFunction.Structural),
                ["FireRating"] = Label(type.FireRating)
            });
        }

        // ---- doors and windows ------------------------------------------------------------

        private void ExportOpening(Opening opening)
        {
            if (_document.Find<Wall>(opening.HostWallId) is not { } wall || !_walls.TryGetValue(wall.Id, out var ifcWall)) return;
            if (_document.FindType<OpeningType>(opening.TypeId) is not { } type || _document.GetWallType(wall) is not { } wallType) return;

            var structure = wallType.Structure;
            var (from, to) = opening.GetSpan(type);
            var thickness = wallType.Width;
            var (bodyStart, _) = wall.GetBodyCentreline(structure);
            var profile = ToLocal(new[] { wall.PointAt(structure, from, -thickness), wall.PointAt(structure, to, -thickness), wall.PointAt(structure, to, thickness), wall.PointAt(structure, from, thickness) }, bodyStart, wall.Direction);
            var (sill, height) = opening.Placed(_document, type, wall);
            var width = opening.WidthOf(type);

            var hole = New<IfcOpeningElement>(o =>
            {
                o.Name = $"{type.Name} opening";
                o.ObjectPlacement = New<IfcLocalPlacement>(p => { p.PlacementRelTo = ifcWall.ObjectPlacement; p.RelativePlacement = Placement(0, 0, sill); });
                o.Representation = New<IfcProductDefinitionShape>(s => s.Representations.Add(Body(profile, height)));
            });
            New<IfcRelVoidsElement>(r => { r.RelatingBuildingElement = ifcWall; r.RelatedOpeningElement = hole; });

            var jamb = wall.PointAt(structure, from, 0);
            var chord = (wall.PointAt(structure, to, 0) - jamb).NormalisedOrDefault(wall.Direction);
            var origin = ToLocal(new[] { jamb - chord.PerpendicularLeft() * (type.Thickness / 2) }, bodyStart, wall.Direction)[0];
            var facing = ToLocal(new[] { bodyStart + chord }, bodyStart, wall.Direction)[0];
            var placement = New<IfcLocalPlacement>(p =>
            {
                p.PlacementRelTo = ifcWall.ObjectPlacement;
                p.RelativePlacement = New<IfcAxis2Placement3D>(a => { a.Location = Point(origin.X, origin.Y, sill); a.Axis = Direction(0, 0, 1); a.RefDirection = Direction(facing.X, facing.Y, 0); });
            });
            var panel = New<IfcProductDefinitionShape>(s => s.Representations.Add(Body(new List<Point2D> { new(0, 0), new(width, 0), new(width, type.Thickness), new(0, type.Thickness) }, height)));

            IfcBuildingElement product = opening is CoreWindow
                ? New<IfcWindow>(w => { w.GlobalId = opening.Id.ToIfc2x3(); w.Name = type.Name; w.Tag = opening.Mark; w.OverallWidth = width; w.OverallHeight = height; w.ObjectPlacement = placement; w.Representation = panel; })
                : New<IfcDoor>(d => { d.GlobalId = opening.Id.ToIfc2x3(); d.Name = type.Name; d.Tag = opening.Mark; d.OverallWidth = width; d.OverallHeight = height; d.ObjectPlacement = placement; d.Representation = panel; });
            New<IfcRelFillsElement>(r => { r.RelatingOpeningElement = hole; r.RelatedBuildingElement = product; });

            _done.Add(opening.Id);
            Contain(opening, product);
            Properties(product, opening, opening is CoreWindow ? "Pset_WindowCommon" : "Pset_DoorCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = Label(type.TypeMark),
                ["IsExternal"] = new IfcBoolean(wallType.Function == WallFunction.Exterior),
                ["FireRating"] = Label(type.FireRating)
            });
        }

        // ---- spaces and grids ------------------------------------------------------------------

        private void ExportRoom(Room room)
        {
            var boundary = room.GetBoundary(_document);
            if (!boundary.IsEnclosed || boundary.Polygon.Count < 3 || StoreyOf(room) is not { } storey) return;
            var height = room.UpperLimitOffset - room.BaseOffset;
            if (height <= 0) height = Levels.DefaultStoreyHeight;

            var space = New<IfcSpace>(s =>
            {
                s.GlobalId = room.Id.ToIfc2x3();
                s.Name = room.Number;
                s.LongName = room.Name;
                s.CompositionType = IfcElementCompositionEnum.ELEMENT;
                s.InteriorOrExteriorSpace = IfcInternalOrExternalEnum.INTERNAL;
                s.ObjectPlacement = New<IfcLocalPlacement>(p => { p.PlacementRelTo = storey.ObjectPlacement; p.RelativePlacement = Placement(0, 0, room.BaseOffset); });
                s.Representation = New<IfcProductDefinitionShape>(shape => shape.Representations.Add(Body(boundary.Polygon.ToList(), height)));
            });
            Aggregate(storey, space);
            _done.Add(room.Id);
            Properties(space, room, "Pset_SpaceCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = Label(room.Number),
                ["GrossPlannedArea"] = new IfcAreaMeasure(boundary.Area / 1e6)
            });
        }

        private void ExportGrids()
        {
            var grids = _document.All<Grid>().Where(grid => grid.Start.DistanceTo(grid.End) > 1).ToList();
            if (grids.Count == 0 || _storeys.Count == 0) return;
            var storey = _storeys[_document.Levels.OrderBy(level => level.Elevation).First().Id];
            var first = (grids[0].End - grids[0].Start).NormalisedOrDefault(Vector2D.UnitX);

            // A single gridline is no grid - two rows of axes at least - and goes out as an annotation of it, its ObjectType GRID.
            if (grids.Count == 1)
            {
                var lone = grids[0];
                var note = New<Xbim.Ifc2x3.ProductExtension.IfcAnnotation>(annotation =>
                {
                    annotation.GlobalId = lone.Id.ToIfc2x3();
                    annotation.Name = lone.Name;
                    annotation.ObjectType = "GRID";
                    annotation.ObjectPlacement = New<IfcLocalPlacement>(p => { p.PlacementRelTo = storey.ObjectPlacement; p.RelativePlacement = Placement(0, 0, 0); });
                    annotation.Representation = New<IfcProductDefinitionShape>(shape => shape.Representations.Add(New<IfcShapeRepresentation>(r =>
                    {
                        r.ContextOfItems = _context;
                        r.RepresentationIdentifier = "FootPrint";
                        r.RepresentationType = "GeometricCurveSet";
                        r.Items.Add(New<Xbim.Ifc2x3.GeometricModelResource.IfcGeometricCurveSet>(set => set.Elements.Add(New<IfcPolyline>(line =>
                        {
                            line.Points.Add(Point(lone.Start.X, lone.Start.Y));
                            line.Points.Add(Point(lone.End.X, lone.End.Y));
                        }))));
                    })));
                });
                _done.Add(lone.Id);
                New<IfcRelContainedInSpatialStructure>(r => { r.RelatingStructure = storey; r.RelatedElements.Add(note); });
                return;
            }

            var axes = grids.Select(grid => (Grid: grid, Axis: New<IfcGridAxis>(axis =>
            {
                axis.AxisTag = grid.Name;
                axis.SameSense = true;
                axis.AxisCurve = New<IfcPolyline>(line => { line.Points.Add(Point(grid.Start.X, grid.Start.Y)); line.Points.Add(Point(grid.End.X, grid.End.Y)); });
            }))).ToList();

            var ifcGrid = New<IfcGrid>(g =>
            {
                g.GlobalId = Guid.NewGuid().ToIfc2x3();
                g.Name = "Grid";
                g.ObjectPlacement = New<IfcLocalPlacement>(p => { p.PlacementRelTo = storey.ObjectPlacement; p.RelativePlacement = Placement(0, 0, 0); });
                foreach (var (grid, axis) in axes)
                {
                    if (Math.Abs((grid.End - grid.Start).NormalisedOrDefault(Vector2D.UnitX).Dot(first)) >= Math.Cos(Math.PI / 4)) g.UAxes.Add(axis);
                    else g.VAxes.Add(axis);
                }

                // Gridlines all one way: the first the U row, the rest the V - both rows as IFC asks, every line where it is drawn.
                if (g.VAxes.Count == 0 && g.UAxes.Count > 1)
                {
                    var rest = g.UAxes.Skip(1).ToList();
                    foreach (var axis in rest) g.UAxes.Remove(axis);
                    g.VAxes.AddRange(rest);
                }
            });
            foreach (var grid in grids) _done.Add(grid.Id);
            New<IfcRelContainedInSpatialStructure>(r => { r.RelatingStructure = storey; r.RelatedElements.Add(ifcGrid); });
        }

        // ---- everything else -------------------------------------------------------------------

        private void ExportShape(Element element, List<Mesh3D> meshes)
        {
            var elevation = StoreyElevation(element);
            var shape = New<IfcProductDefinitionShape>(s => s.Representations.Add(New<IfcShapeRepresentation>(r =>
            {
                r.ContextOfItems = _context;
                r.RepresentationIdentifier = "Body";
                Body(r, meshes, elevation);
            })));
            var placement = New<IfcLocalPlacement>(p => { p.PlacementRelTo = StoreyOf(element)?.ObjectPlacement; p.RelativePlacement = Placement(0, 0, 0); });
            // Its type's name - a stair's, ramp's, railing's or chimney's the one it is built as, set or not - else what it is, in words
            // (2026-12-09 audit: one with no type of its own went out named for the class it is in the code).
            var name = _document.ElementTypes.FirstOrDefault(type => type.Id == element.TypeId)?.Name ?? element switch
            {
                Stair stair => Stairs.TypeOf(_document, stair).Name,
                Ramp ramp => Ramps.TypeOf(_document, ramp).Name,
                Railing railing => Railings.TypeOf(_document, railing).Name,
                Chimney chimney => Chimneys.TypeOf(_document, chimney).Name,
                SlabFraming framing => SlabFramings.Description(_document, framing),
                WallFraming framing => $"Studs {framing.Section} at {framing.Spacing:0}",
                _ => System.Text.RegularExpressions.Regex.Replace(element.GetType().Name, "(?<=[a-z])(?=[A-Z])", " ")
            };

            void Set(IfcProduct product)
            {
                product.GlobalId = element.Id.ToIfc2x3();
                product.Name = name;
                product.ObjectPlacement = placement;
                product.Representation = shape;
            }

            IfcProduct made = element switch
            {
                Stair => New<IfcStair>(Set),
                Ramp => New<IfcRamp>(Set),
                Railing => New<IfcRailing>(Set),
                // A brace as a member: IFC2x3's IfcMember takes what it is by its object type (round 234).
                Beam { Usage: BeamUsage.Brace } => New<IfcMember>(member => { Set(member); member.ObjectType = "BRACE"; }),
                Beam => New<IfcBeam>(Set),
                // A truss as an assembly, a TRUSS, its members one body (round 237).
                Truss => New<Xbim.Ifc2x3.ProductExtension.IfcElementAssembly>(assembly =>
                {
                    Set(assembly);
                    assembly.PredefinedType = Xbim.Ifc2x3.ProductExtension.IfcElementAssemblyTypeEnum.TRUSS;
                    assembly.AssemblyPlace = Xbim.Ifc2x3.ProductExtension.IfcAssemblyPlaceEnum.NOTDEFINED;
                }),
                // A joist layout or a floor's, roof's or wall's frame the same, its timbers one body: a grid of joists, or a kind of its own (round 251).
                BeamSystem or SlabFraming or WallFraming => New<Xbim.Ifc2x3.ProductExtension.IfcElementAssembly>(assembly =>
                {
                    Set(assembly);
                    var kind = element switch
                    {
                        WallFraming => "STUD_WALL",
                        SlabFraming framing when SlabFramings.Host(_document, framing) is Roof roof && SlabFramings.IsPitched(_document, roof) => "ROOF_FRAME",
                        _ => null
                    };
                    assembly.PredefinedType = kind is null ? Xbim.Ifc2x3.ProductExtension.IfcElementAssemblyTypeEnum.BEAM_GRID : Xbim.Ifc2x3.ProductExtension.IfcElementAssemblyTypeEnum.USERDEFINED;
                    if (kind is not null) assembly.ObjectType = kind;
                    assembly.AssemblyPlace = Xbim.Ifc2x3.ProductExtension.IfcAssemblyPlaceEnum.SITE;
                }),
                Column => New<IfcColumn>(Set),
                Roof => New<IfcRoof>(Set),
                CoreWall or PolygonWall => New<IfcWall>(Set),
                // A roof window as the window it is, and the foundations as IFC2x3 has them (2026-12-09 audit: proxies, so with no quantities of their kind).
                RoofWindow => New<IfcWindow>(Set),
                RaftFoundation => New<IfcSlab>(slab => { Set(slab); slab.PredefinedType = IfcSlabTypeEnum.BASESLAB; }),
                Pile => New<Xbim.Ifc2x3.StructuralElementsDomain.IfcPile>(pile =>
                {
                    Set(pile);
                    pile.PredefinedType = Xbim.Ifc2x3.StructuralElementsDomain.IfcPileTypeEnum.NOTDEFINED;
                    pile.ConstructionType = Xbim.Ifc2x3.StructuralElementsDomain.IfcPileConstructionEnum.CAST_IN_PLACE;
                }),
                PadFooting or WallFooting or GroundBeam => New<Xbim.Ifc2x3.StructuralElementsDomain.IfcFooting>(footing =>
                {
                    Set(footing);
                    footing.PredefinedType = element switch
                    {
                        PadFooting => Xbim.Ifc2x3.StructuralElementsDomain.IfcFootingTypeEnum.PAD_FOOTING,
                        GroundBeam => Xbim.Ifc2x3.StructuralElementsDomain.IfcFootingTypeEnum.FOOTING_BEAM,
                        _ => Xbim.Ifc2x3.StructuralElementsDomain.IfcFootingTypeEnum.STRIP_FOOTING
                    };
                }),
                Component component when _document.FindType<ComponentType>(component.TypeId) is { Kind: BuiltInCategory.Furniture or BuiltInCategory.Casework } => New<IfcFurnishingElement>(Set),
                Component component when _document.FindType<ComponentType>(component.TypeId) is { Kind: BuiltInCategory.PlumbingFixtures or BuiltInCategory.LightingFixtures or BuiltInCategory.MechanicalEquipment or BuiltInCategory.ElectricalFixtures } => New<Xbim.Ifc2x3.SharedBldgServiceElements.IfcFlowTerminal>(Set),
                _ => New<IfcBuildingElementProxy>(Set)
            };

            if (made is IfcElement placed)
            {
                Contain(element, placed);
                Properties(placed, element, null, new Dictionary<string, IfcValue?>());
                if (element is Component fitted && _document.FindType<ComponentType>(fitted.TypeId) is { } fittedType) MadeOf(placed, fittedType);
            }

            // What goes out as a proxy, measured by the surface and volume of its body, as the IFC4 file has it (2026-12-09 audit: none here).
            if (made is IfcBuildingElementProxy && element is not CoreWall) WriteQuantities(made, BaseQuantities.Proxy(meshes));
        }

        // ---- the services (2026-12-04 audit: pipes, ducts, trays and fittings went out as proxies) -----------------

        private readonly Dictionary<Guid, IfcRelDefinesByType> _typed = new();

        /// <summary>A product given its type - one IfcRelDefinesByType a type, holding every product of it.</summary>
        private void Typed(IfcObject product, Guid key, Func<IfcTypeObject> make)
        {
            if (_typed.TryGetValue(key, out var relation))
            {
                relation.RelatedObjects.Add(product);
                return;
            }

            var type = make();
            _typed[key] = New<IfcRelDefinesByType>(r =>
            {
                r.RelatingType = type;
                r.RelatedObjects.Add(product);
            });
        }

        /// <summary>A key and GlobalId for a type made of another thing's id - a fitting type of a run's type - salted, so it is the same each export.</summary>
        private static Guid Salted(Guid id, byte salt, byte pepper)
        {
            var bytes = id.ToByteArray();
            bytes[15] ^= salt;
            bytes[14] ^= pepper;
            return new Guid(bytes);
        }

        /// <summary>One service element as a product of a kind: its body as drawn, on its storey, with its parameters; done, so not drawn again as a proxy.</summary>
        private T Service<T>(Element element, IReadOnlyList<Mesh3D> meshes, string name) where T : IfcElement, IInstantiableEntity, IPersistEntity
        {
            var elevation = StoreyElevation(element);
            var product = New<T>(p =>
            {
                p.GlobalId = element.Id.ToIfc2x3();
                p.Name = name;
                p.ObjectPlacement = New<IfcLocalPlacement>(l => { l.PlacementRelTo = StoreyOf(element)?.ObjectPlacement; l.RelativePlacement = Placement(0, 0, 0); });
                p.Representation = New<IfcProductDefinitionShape>(shape => shape.Representations.Add(New<IfcShapeRepresentation>(r =>
                {
                    r.ContextOfItems = _context;
                    r.RepresentationIdentifier = "Body";
                    Body(r, meshes, elevation);
                })));
            });
            Contain(element, product);
            Properties(product, element, null, new Dictionary<string, IfcValue?>());
            _done.Add(element.Id);
            return product;
        }

        /// <summary>
        /// The pipes, ducts and cable trays as IfcFlowSegments of their types - IfcPipeSegmentType, IfcDuctSegmentType, IfcCableCarrierSegmentType - each
        /// stopping where its fittings take it; the fittings where runs meet as IfcFlowFittings of IfcPipeFittingType or IfcDuctFittingType - bend, junction or
        /// transition; the valves as IfcFlowControllers of IfcValveType; each with its base quantities.
        /// </summary>
        private void ExportServices()
        {
            var fittings = Core.Mep.ServiceFittings.Of(_document);
            var trims = Core.Mep.ServiceFittings.Trims(fittings);
            foreach (var pipe in _document.All<Core.Mep.Pipe>())
            {
                if (Core.Mep.PipeModel.Mesh(_document, pipe, trims.GetValueOrDefault(pipe.Id)) is not { } mesh) continue;
                var type = _document.FindType<Core.Mep.PipeType>(pipe.TypeId);
                var segment = Service<Xbim.Ifc2x3.SharedBldgServiceElements.IfcFlowSegment>(pipe, new[] { mesh }, $"{type?.Name ?? "Pipe"} {pipe.SizeName(type)}");
                if (type is not null)
                    Typed(segment, type.Id, () => New<Xbim.Ifc2x3.HVACDomain.IfcPipeSegmentType>(t =>
                    {
                        t.GlobalId = type.Id.ToIfc2x3();
                        t.Name = type.Name;
                        t.PredefinedType = type.Material.Like() == Core.Mep.PipeMaterial.PeX ? Xbim.Ifc2x3.HVACDomain.IfcPipeSegmentTypeEnum.FLEXIBLESEGMENT : Xbim.Ifc2x3.HVACDomain.IfcPipeSegmentTypeEnum.RIGIDSEGMENT;
                    }));
                WriteQuantities(segment, BaseQuantities.Pipe(_document, pipe));
            }

            foreach (var duct in _document.All<Core.Mep.Duct>())
            {
                if (Core.Mep.DuctModel.Mesh(_document, duct, trims.GetValueOrDefault(duct.Id)) is not { } mesh) continue;
                var type = _document.FindType<Core.Mep.DuctType>(duct.TypeId);
                var segment = Service<Xbim.Ifc2x3.SharedBldgServiceElements.IfcFlowSegment>(duct, new[] { mesh }, $"{type?.Name ?? "Duct"} {duct.Size(_document).Name}");
                if (type is not null)
                    Typed(segment, type.Id, () => New<Xbim.Ifc2x3.HVACDomain.IfcDuctSegmentType>(t =>
                    {
                        t.GlobalId = type.Id.ToIfc2x3();
                        t.Name = type.Name;
                        t.PredefinedType = type.Material == Core.Mep.DuctMaterial.Flexible ? Xbim.Ifc2x3.HVACDomain.IfcDuctSegmentTypeEnum.FLEXIBLESEGMENT : Xbim.Ifc2x3.HVACDomain.IfcDuctSegmentTypeEnum.RIGIDSEGMENT;
                    }));
                WriteQuantities(segment, BaseQuantities.Duct(_document, duct));
            }

            var joints = Core.Mep.CarrierFittings.Of(_document);
            var cuts = Core.Mep.CarrierFittings.Trims(joints);
            ExportElectrical(joints, cuts);
            foreach (var tray in _document.All<Core.Mep.CableTray>())
            {
                if (Core.Mep.CableTrayModel.Mesh(_document, tray, cuts.GetValueOrDefault(tray.Id)) is not { } mesh) continue;
                var type = _document.FindType<Core.Mep.CableTrayType>(tray.TypeId);
                var segment = Service<Xbim.Ifc2x3.SharedBldgServiceElements.IfcFlowSegment>(tray, new[] { mesh }, $"{type?.Name ?? "Cable tray"} {tray.Size(_document).Name}");
                if (type is not null)
                    Typed(segment, type.Id, () => New<Xbim.Ifc2x3.ElectricalDomain.IfcCableCarrierSegmentType>(t =>
                    {
                        t.GlobalId = type.Id.ToIfc2x3();
                        t.Name = type.Name;
                        t.PredefinedType = type.Kind switch
                        {
                            Core.Mep.CarrierKind.Ladder => Xbim.Ifc2x3.ElectricalDomain.IfcCableCarrierSegmentTypeEnum.CABLELADDERSEGMENT,
                            Core.Mep.CarrierKind.Trunking => Xbim.Ifc2x3.ElectricalDomain.IfcCableCarrierSegmentTypeEnum.CABLETRUNKINGSEGMENT,
                            _ => Xbim.Ifc2x3.ElectricalDomain.IfcCableCarrierSegmentTypeEnum.CABLETRAYSEGMENT
                        };
                    }));
                WriteQuantities(segment, BaseQuantities.CableTray(_document, tray));
            }

            foreach (var fitting in fittings)
            {
                if (Core.Mep.ServiceFittings.Mesh(fitting) is not { } mesh) continue;
                _fittings.Add(fitting);
                var product = Service<Xbim.Ifc2x3.SharedBldgServiceElements.IfcFlowFitting>(fitting, new[] { mesh }, $"{fitting.Name} {fitting.SizeName}");

                // Made of what its run is, as the IFC4 file has it (2026-12-09 audit: none here).
                if (IfcMaterials.Of(_document, fitting.Owner) is { } made) MadeOfNamed(product, made.Name, made.Id);
                var runType = _document.ElementTypes.FirstOrDefault(type => type.Id == fitting.Owner.TypeId);
                var kind = fitting.Kind switch
                {
                    Core.Mep.FittingKind.Bend => "BEND",
                    Core.Mep.FittingKind.Reducer or Core.Mep.FittingKind.Transition => "TRANSITION",
                    _ => "JUNCTION"
                };
                var key = Salted(fitting.Owner.TypeId, (byte)(0x20 + (int)fitting.Kind), 0xB7);
                var name = $"{runType?.Name ?? (fitting.Ducted ? "Duct" : "Pipe")} - {fitting.Kind.ToString().ToLowerInvariant()}";
                Typed(product, key, () => fitting.Ducted
                    ? New<Xbim.Ifc2x3.HVACDomain.IfcDuctFittingType>(t => { t.GlobalId = key.ToIfc2x3(); t.Name = name; t.PredefinedType = Enum.Parse<Xbim.Ifc2x3.HVACDomain.IfcDuctFittingTypeEnum>(kind); })
                    : New<Xbim.Ifc2x3.HVACDomain.IfcPipeFittingType>(t => { t.GlobalId = key.ToIfc2x3(); t.Name = name; t.PredefinedType = Enum.Parse<Xbim.Ifc2x3.HVACDomain.IfcPipeFittingTypeEnum>(kind); }));
                WriteQuantities(product, BaseQuantities.Fitting(fitting));
            }

            foreach (var valve in _document.All<Core.Mep.PipeValve>())
            {
                if (Core.Mep.PipeValves.Mesh(_document, valve) is not { } mesh || _document.Find<Core.Mep.Pipe>(valve.PipeId) is not { } pipe) continue;
                var product = Service<Xbim.Ifc2x3.SharedBldgServiceElements.IfcFlowController>(valve, new[] { mesh }, $"{valve.Kind.Title()} {pipe.SizeName(_document.FindType<Core.Mep.PipeType>(pipe.TypeId))}");
                var key = Salted(Guid.Empty, (byte)(0x50 + (int)valve.Kind), 0xC7);
                Typed(product, key, () => New<Xbim.Ifc2x3.HVACDomain.IfcValveType>(t =>
                {
                    t.GlobalId = key.ToIfc2x3();
                    t.Name = valve.Kind.Title();
                    t.PredefinedType = valve.Kind switch
                    {
                        Core.Mep.ValveKind.Stop => Xbim.Ifc2x3.HVACDomain.IfcValveTypeEnum.STOPCOCK,
                        Core.Mep.ValveKind.DoubleCheck => Xbim.Ifc2x3.HVACDomain.IfcValveTypeEnum.DOUBLECHECK,
                        Core.Mep.ValveKind.DrainOff => Xbim.Ifc2x3.HVACDomain.IfcValveTypeEnum.DRAWOFFCOCK,
                        Core.Mep.ValveKind.AntiFlooding => Xbim.Ifc2x3.HVACDomain.IfcValveTypeEnum.CHECK,
                        Core.Mep.ValveKind.ThermostaticMixing => Xbim.Ifc2x3.HVACDomain.IfcValveTypeEnum.MIXING,
                        _ => Xbim.Ifc2x3.HVACDomain.IfcValveTypeEnum.ISOLATING
                    };
                }));
            }
        }

        /// <summary>The fittings written, to be classified as their runs are.</summary>
        private readonly List<Core.Mep.ServiceFitting> _fittings = new();

        /// <summary>Those of the cable trays, conduits and busways (round 245).</summary>
        private readonly List<Core.Mep.CarrierFitting> _joints = new();

        /// <summary>The conduits as IfcFlowSegments of IfcCableCarrierSegmentType, the busways of IfcCableSegmentType, and the fittings of these and the trays (round 245).</summary>
        private void ExportElectrical(IReadOnlyList<Core.Mep.CarrierFitting> joints, IReadOnlyDictionary<Guid, (double Start, double End)> cuts)
        {
            foreach (var conduit in _document.All<Core.Mep.Conduit>())
            {
                if (Core.Mep.ConduitModel.Mesh(_document, conduit, cuts.GetValueOrDefault(conduit.Id)) is not { } mesh) continue;
                var type = _document.FindType<Core.Mep.ConduitType>(conduit.TypeId);
                var segment = Service<Xbim.Ifc2x3.SharedBldgServiceElements.IfcFlowSegment>(conduit, new[] { mesh }, $"{type?.Name ?? "Conduit"} {conduit.SizeSaid(_document)}");
                if (type is not null)
                    Typed(segment, type.Id, () => New<Xbim.Ifc2x3.ElectricalDomain.IfcCableCarrierSegmentType>(t =>
                    {
                        t.GlobalId = type.Id.ToIfc2x3();
                        t.Name = type.Name;
                        t.PredefinedType = Xbim.Ifc2x3.ElectricalDomain.IfcCableCarrierSegmentTypeEnum.CONDUITSEGMENT;
                    }));
                WriteQuantities(segment, BaseQuantities.Conduit(_document, conduit));
            }

            foreach (var busway in _document.All<Core.Mep.Busway>())
            {
                if (Core.Mep.BuswayModel.Mesh(_document, busway, cuts.GetValueOrDefault(busway.Id)) is not { } mesh) continue;
                var type = _document.FindType<Core.Mep.BuswayType>(busway.TypeId);
                var segment = Service<Xbim.Ifc2x3.SharedBldgServiceElements.IfcFlowSegment>(busway, new[] { mesh }, $"{type?.Name ?? "Busway"} {busway.SizeSaid(_document)}");
                if (type is not null)

                    // IFC2x3 has cable and conductor segments and no busbars: one of its user's own kind, said.
                    Typed(segment, type.Id, () => New<Xbim.Ifc2x3.ElectricalDomain.IfcCableSegmentType>(t =>
                    {
                        t.GlobalId = type.Id.ToIfc2x3();
                        t.Name = type.Name;
                        t.ElementType = "Busbar trunking";
                        t.PredefinedType = Xbim.Ifc2x3.ElectricalDomain.IfcCableSegmentTypeEnum.USERDEFINED;
                    }));
                WriteQuantities(segment, BaseQuantities.Busway(_document, busway));
            }

            foreach (var joint in joints)
            {
                if (Core.Mep.CarrierFittings.Mesh(_document, joint) is not { } mesh) continue;
                _joints.Add(joint);
                var product = Service<Xbim.Ifc2x3.SharedBldgServiceElements.IfcFlowFitting>(joint, new[] { mesh }, $"{joint.Name} {joint.SizeName}");
                if (IfcMaterials.Of(_document, joint.Owner) is { } made) MadeOfNamed(product, made.Name, made.Id);
                var key = Salted(joint.Owner.TypeId, (byte)(0x80 + (int)joint.Kind), 0xB8);
                var name = $"{_document.ElementTypes.FirstOrDefault(type => type.Id == joint.Owner.TypeId)?.Name ?? "Cable tray"} - {joint.Kind.ToString().ToLowerInvariant()}";
                Typed(product, key, () => joint.Kind == Core.Mep.CarrierFittingKind.Box || joint.Owner is Core.Mep.Busway
                    ? New<Xbim.Ifc2x3.ElectricalDomain.IfcJunctionBoxType>(t =>
                    {
                        t.GlobalId = key.ToIfc2x3();
                        t.Name = name;
                        if (joint.Kind != Core.Mep.CarrierFittingKind.Box) t.ElementType = joint.Name;
                        t.PredefinedType = joint.Kind == Core.Mep.CarrierFittingKind.Box ? Xbim.Ifc2x3.ElectricalDomain.IfcJunctionBoxTypeEnum.NOTDEFINED : Xbim.Ifc2x3.ElectricalDomain.IfcJunctionBoxTypeEnum.USERDEFINED;
                    })
                    : New<Xbim.Ifc2x3.ElectricalDomain.IfcCableCarrierFittingType>(t =>
                    {
                        t.GlobalId = key.ToIfc2x3();
                        t.Name = name;
                        t.PredefinedType = joint.Kind switch
                        {
                            Core.Mep.CarrierFittingKind.Bend => Xbim.Ifc2x3.ElectricalDomain.IfcCableCarrierFittingTypeEnum.BEND,
                            Core.Mep.CarrierFittingKind.Tee => Xbim.Ifc2x3.ElectricalDomain.IfcCableCarrierFittingTypeEnum.TEE,
                            Core.Mep.CarrierFittingKind.Cross => Xbim.Ifc2x3.ElectricalDomain.IfcCableCarrierFittingTypeEnum.CROSS,
                            Core.Mep.CarrierFittingKind.Reducer => Xbim.Ifc2x3.ElectricalDomain.IfcCableCarrierFittingTypeEnum.REDUCER,
                            _ => Xbim.Ifc2x3.ElectricalDomain.IfcCableCarrierFittingTypeEnum.NOTDEFINED
                        };
                    }));
            }
        }

        /// <summary>A base quantity set as IFC2x3 keeps them: an IfcElementQuantity named BaseQuantities, in the file's mm, m², m³ and kg.</summary>
        private void WriteQuantities(IfcObject product, QuantitySet set) =>
            Quantities(product, set.Quantities.Where(quantity => double.IsFinite(quantity.Value) && quantity.Value >= 0 && quantity.Kind is not QuantityKind.Count)
                .Select(quantity => quantity.Kind switch
                {
                    QuantityKind.Length => (quantity.Name, quantity.Value, 'L'),
                    QuantityKind.Area => (quantity.Name, quantity.Value / 1e6, 'A'),
                    QuantityKind.Volume => (quantity.Name, quantity.Value / 1e9, 'V'),
                    _ => (quantity.Name, quantity.Value, 'W')
                }).ToArray());

        private readonly Dictionary<string, IfcRelAssociatesMaterial> _madeOf = new();

        /// <summary>A fitting, piece of furniture or equipment associated with what it is made of (round 184): its type's Material, else its Made Of by name.</summary>
        /// <summary>
        /// What each element still with no material is made of: a roof's or a shaped wall's build-up of layers, a curtain wall's framing,
        /// glass and infill, else what <see cref="IfcMaterials"/> says it is made of - as the IFC4 file has them.
        /// </summary>
        private void ExportMaterials()
        {
            var products = _model.Instances.OfType<IfcProduct>().GroupBy(product => product.GlobalId.ToString()).ToDictionary(group => group.Key, group => group.First());
            var made = _model.Instances.OfType<IfcRelAssociatesMaterial>().SelectMany(relation => relation.RelatedObjects).OfType<IfcProduct>().ToHashSet();
            foreach (var element in _document.Elements)
            {
                if (element is Room || !products.TryGetValue(element.Id.ToIfc2x3().ToString(), out var product) || made.Contains(product)) continue;
                if (element is CoreWall curtain && _document.FindType<CurtainWallType>(curtain.TypeId) is { } curtainType)
                {
                    MadeOfAll(product, CurtainMaterials(curtain, curtainType));
                    continue;
                }

                var layered = element switch
                {
                    Roof roof when _document.FindType<SlabType>(roof.TypeId) is { } roofType => (roofType.Id, roofType.Structure),
                    CoreWall wall when _document.GetWallType(wall) is { } wallType => (wallType.Id, wallType.Structure),
                    _ => ((Guid, CompoundStructure)?)null
                };
                if (layered is var (typeId, structure) && structure.Layers.Count > 0 && product is IfcBuildingElement built)
                {
                    // Its body a solid of triangles, not a sweep its layers could be set out along: the set itself, with no usage.
                    var set = LayerSet(typeId, structure);
                    New<IfcRelAssociatesMaterial>(relation => { relation.RelatingMaterial = set; relation.RelatedObjects.Add(built); });
                    continue;
                }

                if (IfcMaterials.Of(_document, element) is { } material) MadeOfNamed(product, material.Name, material.Id);
            }
        }

        /// <summary>A curtain wall's framing - each kind of mullion's - its glazing, and its infill where that has a material of its own.</summary>
        private List<IfcMaterials.Made> CurtainMaterials(CoreWall wall, CurtainWallType type)
        {
            var found = new List<IfcMaterials.Made>();
            if (ModelMeshBuilder.CurtainWallParts(_document, wall) is { } parts)
                found.AddRange(parts.Mullions.Where(mullion => !mullion.Mesh.IsEmpty).Select(mullion => IfcMaterials.Mullion(mullion.Type)));
            var built = ModelMeshBuilder.BuildWall(_document, wall);
            if (built.Any(mesh => mesh.Kind == MeshKind.Glazing)) found.Add(IfcMaterials.Glazing(type));
            if (built.Any(mesh => mesh.Kind == MeshKind.Wall) && _document.FindMaterial(type.SolidMaterialId) is not null) found.Add(new IfcMaterials.Made(type.SolidMaterialId, string.Empty));
            return found;
        }

        private readonly Dictionary<string, IfcMaterial> _named = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>A material by id or name: the project's of that id, or of that name, where it has one; else one of that name, one a name.</summary>
        private (string Key, IfcMaterial Material)? MaterialFor(string name, Guid materialId)
        {
            var own = materialId != Guid.Empty && _materials.ContainsKey(materialId) ? materialId
                : _document.Materials.FirstOrDefault(material => string.Equals(material.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))?.Id;
            if (own is { } id && _materials.ContainsKey(id)) return (id.ToString(), _materials[id]);
            if (name.Trim().Length == 0) return null;
            if (!_named.TryGetValue(name.Trim(), out var made)) _named[name.Trim()] = made = New<IfcMaterial>(m => m.Name = name.Trim());
            return (name.Trim(), made);
        }

        /// <summary>A product made of one material by id or name: one association a material, holding all made of it.</summary>
        private void MadeOfNamed(IfcProduct product, string name, Guid materialId)
        {
            if (MaterialFor(name, materialId) is not { } found) return;
            if (_madeOf.TryGetValue(found.Key, out var association))
            {
                association.RelatedObjects.Add(product);
                return;
            }

            _madeOf[found.Key] = New<IfcRelAssociatesMaterial>(relation =>
            {
                relation.RelatingMaterial = found.Material;
                relation.RelatedObjects.Add(product);
            });
        }

        /// <summary>A product made of several materials, as IFC2x3 lists them; just the one where they are all one.</summary>
        private void MadeOfAll(IfcProduct product, IEnumerable<IfcMaterials.Made> materials)
        {
            var found = materials.Where(made => !made.IsNothing).Select(made => (Made: made, Found: MaterialFor(made.Name, made.Id)))
                .Where(each => each.Found is not null).GroupBy(each => each.Found!.Value.Key, StringComparer.OrdinalIgnoreCase).Select(group => group.First()).ToList();
            if (found.Count == 0) return;
            if (found.Count == 1)
            {
                MadeOfNamed(product, found[0].Made.Name, found[0].Made.Id);
                return;
            }

            var list = New<IfcMaterialList>(l => { foreach (var each in found) l.Materials.Add(each.Found!.Value.Material); });
            New<IfcRelAssociatesMaterial>(relation => { relation.RelatingMaterial = list; relation.RelatedObjects.Add(product); });
        }

        private void MadeOf(IfcProduct product, ComponentType type)
        {
            var own = type.MaterialId != Guid.Empty ? _materials.GetValueOrDefault(type.MaterialId) : null;
            var key = own is not null ? type.MaterialId.ToString() : type.MadeOf.Trim();
            if (key.Length == 0) return;
            if (_madeOf.TryGetValue(key, out var association))
            {
                association.RelatedObjects.Add(product);
                return;
            }

            var material = own ?? New<IfcMaterial>(m => m.Name = type.MadeOf.Trim());
            _madeOf[key] = New<IfcRelAssociatesMaterial>(relation =>
            {
                relation.RelatingMaterial = material;
                relation.RelatedObjects.Add(product);
            });
        }

        /// <summary>
        /// Meshes as a body: each closed one a faceted solid, a closed shell of its triangles; each open one - a sheet, as a pane of glass is
        /// drawn, or a piece of a solid left open where the next lies on it, as a roof's layer is - a surface model of an open shell, which is
        /// all it is. The representation is a surface model where any is (2026-12-10: every one went out as a closed shell, closed or not).
        /// </summary>
        private void Body(IfcShapeRepresentation r, IReadOnlyList<Mesh3D> meshes, double elevation)
        {
            var closed = meshes.Select(mesh => mesh.IsClosed()).ToList();
            r.RepresentationType = closed.All(each => each) ? "Brep" : "SurfaceModel";
            for (var m = 0; m < meshes.Count; m++)
            {
                var faces = Faces(meshes[m], elevation);
                if (closed[m]) r.Items.Add(New<IfcFacetedBrep>(brep => brep.Outer = New<IfcClosedShell>(shell => shell.CfsFaces.AddRange(faces))));
                else r.Items.Add(New<IfcShellBasedSurfaceModel>(model => model.SbsmBoundary.Add(New<IfcOpenShell>(shell => shell.CfsFaces.AddRange(faces)))));
            }
        }

        /// <summary>A mesh's triangles, each a face of three corners.</summary>
        private List<IfcFace> Faces(Mesh3D mesh, double elevation)
        {
            var points = mesh.Positions.Select(p => Point(p.X, p.Y, p.Z - elevation)).ToList();
            var faces = new List<IfcFace>();
            for (var i = 0; i + 2 < mesh.Indices.Count; i += 3)
            {
                var (a, b, c) = (mesh.Indices[i], mesh.Indices[i + 1], mesh.Indices[i + 2]);
                if (a == b || b == c || a == c) continue;
                faces.Add(New<IfcFace>(face => face.Bounds.Add(New<IfcFaceOuterBound>(bound =>
                {
                    bound.Orientation = true;
                    bound.Bound = New<IfcPolyLoop>(loop => { loop.Polygon.Add(points[a]); loop.Polygon.Add(points[b]); loop.Polygon.Add(points[c]); });
                }))));
            }
            return faces;
        }

        // ---- materials and properties ------------------------------------------------------------

        private enum LayerDirection { Axis2, Axis3 }

        private void AssignLayers(IfcBuildingElement element, Guid typeId, CompoundStructure structure, bool flipped, LayerDirection direction = LayerDirection.Axis2)
        {
            if (structure.Layers.Count == 0) return;
            var set = LayerSet(typeId, structure);
            var usage = New<IfcMaterialLayerSetUsage>(u =>
            {
                u.ForLayerSet = set;
                u.LayerSetDirection = direction == LayerDirection.Axis2 ? IfcLayerSetDirectionEnum.AXIS2 : IfcLayerSetDirectionEnum.AXIS3;
                u.DirectionSense = flipped ? IfcDirectionSenseEnum.NEGATIVE : IfcDirectionSenseEnum.POSITIVE;
                u.OffsetFromReferenceLine = direction == LayerDirection.Axis2 ? (flipped ? 1 : -1) * structure.TotalWidth / 2 : 0;
            });
            New<IfcRelAssociatesMaterial>(r => { r.RelatingMaterial = usage; r.RelatedObjects.Add(element); });
        }

        /// <summary>A type's build-up of layers, one set a type.</summary>
        private IfcMaterialLayerSet LayerSet(Guid typeId, CompoundStructure structure)
        {
            if (_layerSets.TryGetValue(typeId, out var set)) return set;
            set = New<IfcMaterialLayerSet>(s =>
            {
                s.LayerSetName = _document.ElementTypes.FirstOrDefault(type => type.Id == typeId)?.Name;
                foreach (var layer in structure.Layers)
                    s.MaterialLayers.Add(New<IfcMaterialLayer>(l =>
                    {
                        l.Material = _materials.GetValueOrDefault(layer.MaterialId);
                        l.LayerThickness = layer.Thickness;
                    }));
            });
            return _layerSets[typeId] = set;
        }

        private void Properties(IfcObject product, Element element, string? standardSet, Dictionary<string, IfcValue?> standard)
        {
            if (standardSet is not null) Set(product, standardSet, standard);
            var parameters = new Dictionary<string, IfcValue?>();
            foreach (var parameter in element.GetInstanceParameters(_document)) parameters[parameter.Name] = Measure(parameter);
            Set(product, "BIMDesigner_Parameters", parameters);
        }

        private void Set(IfcObject product, string name, Dictionary<string, IfcValue?> values)
        {
            var properties = values.Where(entry => entry.Value is not null && (entry.Value is not IExpressValueType typed || typed.Value is not null && typed.Value is not string { Length: 0 }))
                .Select(entry => New<IfcPropertySingleValue>(p => { p.Name = entry.Key; p.NominalValue = entry.Value; }))
                .ToList();
            if (properties.Count == 0) return;
            var set = New<IfcPropertySet>(s => { s.Name = name; foreach (var property in properties) s.HasProperties.Add(property); });
            New<IfcRelDefinesByProperties>(r => { r.RelatingPropertyDefinition = set; r.RelatedObjects.Add(product); });
        }

        private static IfcValue? Measure(ParameterValue parameter) => parameter.Value switch
        {
            null => null,
            string text => string.IsNullOrWhiteSpace(text) ? null : new IfcText(text),
            bool flag => new IfcBoolean(flag),
            int number => new IfcInteger(number),
            decimal money => new IfcMonetaryMeasure((double)money),
            double number => parameter.DataType switch
            {
                ParameterDataType.Length => new IfcLengthMeasure(number),
                // mm² and mm³ as the model keeps them, in the file's m² and m³ (2026-12-04 audit).
                ParameterDataType.Area => new IfcAreaMeasure(number / 1e6),
                ParameterDataType.Volume => new IfcVolumeMeasure(number / 1e9),
                // Degrees as the model keeps them, in the file's radians (round 187: written as degrees until then).
                ParameterDataType.Angle => new IfcPlaneAngleMeasure(number * Math.PI / 180),
                _ => new IfcReal(number)
            },
            var other => new IfcText(other.ToString() ?? string.Empty)
        };

        private static IfcLabel? Label(string? text) => string.IsNullOrWhiteSpace(text) ? null : new IfcLabel(text);

        // ---- geometry ----------------------------------------------------------------------------

        private IfcShapeRepresentation Body(IReadOnlyList<Point2D> outline, double depth, IReadOnlyList<IReadOnlyList<Point2D>>? holes = null) =>
            New<IfcShapeRepresentation>(r =>
            {
                r.ContextOfItems = _context;
                r.RepresentationIdentifier = "Body";
                r.RepresentationType = "SweptSolid";
                r.Items.Add(New<IfcExtrudedAreaSolid>(s =>
                {
                    s.SweptArea = holes is { Count: > 0 }
                        ? New<IfcArbitraryProfileDefWithVoids>(p =>
                        {
                            p.ProfileType = IfcProfileTypeEnum.AREA;
                            p.OuterCurve = Ring(outline, anticlockwise: true);
                            foreach (var hole in holes) p.InnerCurves.Add(Ring(hole, anticlockwise: false));
                        })
                        : New<IfcArbitraryClosedProfileDef>(p => { p.ProfileType = IfcProfileTypeEnum.AREA; p.OuterCurve = Ring(outline, anticlockwise: true); });
                    s.Position = Placement(0, 0, 0);
                    s.ExtrudedDirection = Direction(0, 0, 1);
                    s.Depth = depth;
                }));
            });

        private IfcPolyline Ring(IReadOnlyList<Point2D> outline, bool anticlockwise)
        {
            var ring = (Polygon2D.SignedArea(outline) >= 0) == anticlockwise ? outline : outline.Reverse().ToList();
            return New<IfcPolyline>(line =>
            {
                foreach (var point in ring) line.Points.Add(Point(point.X, point.Y));
                line.Points.Add(Point(ring[0].X, ring[0].Y));
            });
        }

        private static List<Point2D> ToLocal(IReadOnlyList<Point2D> outline, Point2D origin, Vector2D direction)
        {
            var across = direction.PerpendicularLeft();
            return outline.Select(point => new Point2D((point - origin).Dot(direction), (point - origin).Dot(across))).ToList();
        }

        private IfcAxis2Placement3D Placement(double x, double y, double z) => New<IfcAxis2Placement3D>(a => a.Location = Point(x, y, z));

        private IfcCartesianPoint Point(double x, double y, double z) => New<IfcCartesianPoint>(p => p.SetXYZ(x, y, z));

        private IfcCartesianPoint Point(double x, double y) => New<IfcCartesianPoint>(p => p.SetXY(x, y));

        private IfcDirection Direction(double x, double y, double z) => New<IfcDirection>(d => d.SetXYZ(x, y, z));
    }
}

internal static class Ifc2x3GuidExtensions
{
    public static IfcGloballyUniqueId ToIfc2x3(this Guid id) => IfcGloballyUniqueId.ConvertToBase64(id);
}
